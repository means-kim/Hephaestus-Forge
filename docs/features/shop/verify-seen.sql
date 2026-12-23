-- 임시 계정과 회차를 포함해 마지막 예외로 전부 되돌린다.
do $test$
declare
  u uuid := gen_random_uuid();
  other uuid := gen_random_uuid();
  s uuid := gen_random_uuid();
  r uuid;
  other_run uuid;
  ver bigint;
  before public.game_saves;
  v jsonb;
  bad jsonb;
  f regprocedure;
begin
  insert into auth.users (id,email) values (u,'shop-seen@hephaestus.invalid'),(other,'shop-seen-other@hephaestus.invalid');
  insert into public.profiles (player_id,login_id) values (u,'Rollback1'),(other,'Rollback2');
  insert into public.player_progress (player_id) values (u),(other) on conflict (player_id) do update set tutorial_state = '{}';
  insert into public.player_statistics (player_id) values (u),(other) on conflict do nothing;
  v := public._handle_start_game(u,null,jsonb_build_object('execution_id',gen_random_uuid()));
  r := v #>> '{result,run,run_id}';
  v := public._handle_start_game(other,null,jsonb_build_object('execution_id',gen_random_uuid()));
  other_run := v #>> '{result,run,run_id}';
  perform public._shop_auto_refresh(u,false);
  perform public._shop_auto_refresh(other,false);
  select * into before from public.game_saves where player_id = u;
  ver := before.shop_state ->> 'shop_version';
  if ver is distinct from 2 or before.shop_state -> 'has_new' is distinct from 'true' then raise exception 'FAIL SETUP'; end if;

  -- 확인을 보내지 않은 저장과 이전 상품의 확인은 NEW를 끄지 않는다.
  perform public._handle_update_play_state(u,r,'{}');
  perform public._handle_update_play_state(u,r,'{"shop":null}');
  perform public._handle_update_play_state(u,r,jsonb_build_object('shop',jsonb_build_object('seen_version',ver-1)));
  perform public._handle_update_play_state(u,r,jsonb_build_object('shop',jsonb_build_object('seen_version',ver+1)));
  if public._shop_snapshot(u) -> 'has_new' is distinct from 'true' then raise exception 'FAIL STALE'; end if;

  -- 다른 회차의 확인은 거절한다.
  begin
    perform public._handle_update_play_state(u,other_run,jsonb_build_object('shop',jsonb_build_object('seen_version',ver)));
    raise exception 'FAIL RUN';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;

  foreach bad in array array['[]','{}','{"seen_version":null}','{"seen_version":"2"}','{"seen_version":2.9}','{"seen_version":-2}']::jsonb[] loop
    begin
      perform public._handle_update_play_state(u,r,jsonb_build_object('shop',bad));
      raise exception 'FAIL FORMAT %', bad;
    exception when raise_exception then if sqlerrm <> 'INVALID_REQUEST' then raise; end if; end;
  end loop;

  -- 같은 확인을 다시 보내도 NEW만 꺼지고 상품과 저장 버전은 그대로다.
  for i in 1..2 loop
    perform public._handle_update_play_state(u,r,jsonb_build_object('shop',jsonb_build_object('seen_version',ver)));
    if (select g.shop_state from public.game_saves g where g.player_id = u)
        is distinct from before.shop_state || '{"has_new":false}' then raise exception 'FAIL SEEN'; end if;
  end loop;
  if (select g.save_version from public.game_saves g where g.player_id = u) is distinct from before.save_version then raise exception 'FAIL VERSION'; end if;
  if public._run_state(u) #> '{shop,has_new}' is distinct from 'false' then raise exception 'FAIL RESUME'; end if;
  if public._shop_snapshot(other) -> 'has_new' is distinct from 'true' then raise exception 'FAIL OTHER'; end if;

  -- 확인한 뒤 다시 바뀐 상품은 늦게 온 이전 확인으로 끄지 않는다.
  perform public._shop_auto_refresh(u,false);
  perform public._handle_update_play_state(u,r,jsonb_build_object('shop',jsonb_build_object('seen_version',ver)));
  if public._shop_snapshot(u) -> 'has_new' is distinct from 'true' then raise exception 'FAIL NEXT'; end if;

  -- 로그인한 계정의 공개 요청으로도 꺼진다.
  insert into auth.sessions (id,user_id,created_at,updated_at) values (s,u,now(),now());
  insert into public.active_sessions (player_id,session_id) values (u,s) on conflict (player_id) do update set session_id = excluded.session_id;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  v := public.update_play_state(gen_random_uuid(),r,s,null,jsonb_build_object('shop',jsonb_build_object('seen_version',ver+1)));
  if v -> 'success' is distinct from 'true' or public._shop_snapshot(u) -> 'has_new' is distinct from 'false' then raise exception 'FAIL RPC %', v; end if;

  foreach f in array array['public._play_save_shop(uuid,uuid,jsonb)','public._handle_update_play_state(uuid,uuid,jsonb)','public._shop_mark_seen(uuid,uuid,bigint)']::regprocedure[] loop
    if has_function_privilege('anon',f,'execute') or has_function_privilege('authenticated',f,'execute') then raise exception 'FAIL GRANT %', f; end if;
    if (select 'search_path=""' = any(p.proconfig) from pg_catalog.pg_proc p where p.oid = f) is not true then raise exception 'FAIL SEARCH_PATH %', f; end if;
  end loop;
  raise exception 'SHOP_SEEN_OK rollback';
end $test$;
