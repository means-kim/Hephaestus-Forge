-- 플레이 시간 저장의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 PLAY_OK rollback이다.
do $t$
declare
  u uuid; e1 text := gen_random_uuid(); run_key uuid; b02 uuid := gen_random_uuid();
  v jsonb; before_save jsonb; total bigint; bad jsonb; r public.game_runs; g public.game_saves;
begin
  -- 거래 안에만 있는 임시 계정을 쓴다. 다른 세션이 쓰는 테스트 계정이나 실제 유저의 행을 건드리지 않는다.
  u := gen_random_uuid();
  insert into auth.users (id, email) values (u, 'rollback@hephaestus.invalid');
  insert into public.profiles (player_id, login_id) values (u, 'Rollback1');
  insert into public.player_progress (player_id, tutorial_state) values (u, '{"completed": ["T01"]}') on conflict do nothing;
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  select total_play_ms into total from public.player_statistics where player_id = u;
  v := public._handle_start_game(u, null, jsonb_build_object('execution_id', e1));
  run_key := v #>> '{result,run,run_id}';
  if v #> '{result,run}' @> '{"elapsed_ms":0,"active_ms":0}' is not true then raise exception 'FAIL START %', v -> 'result'; end if;
  update public.game_runs a set started_at = now() - interval '60 seconds' where a.run_id = run_key;
  update public.game_saves s set destruction_buffs = jsonb_build_array(
      jsonb_build_object('instance_id', gen_random_uuid(), 'buff_id', 'B01', 'level', 1, 'acquired_order', 1, 'granted_uses', 2, 'remaining_uses', 2),
      jsonb_build_object('instance_id', b02, 'buff_id', 'B02', 'level', 1, 'acquired_order', 2, 'duration_ms', 5000, 'elapsed_ms', 1000))
    where player_id = u;
  set constraints all immediate; set constraints all deferred;
  select to_jsonb(s) - 'updated_at' into before_save from public.game_saves s where player_id = u;

  -- 누계의 차이만 더한다. 같은 표본과 늦은 표본은 시간을 바꾸지 않는다.
  perform public._handle_update_play_state(u, run_key, '{"play_time":{"elapsed_ms":20000,"active_ms":10000.7}}');
  perform public._handle_update_play_state(u, run_key, '{"play_time":{"elapsed_ms":20000,"active_ms":10000}}');
  perform public._handle_update_play_state(u, run_key, '{"play_time":{"elapsed_ms":15000,"active_ms":9000},"buff_timer":null}');
  select * into r from public.game_runs a where a.run_id = run_key;
  if r.elapsed_ms <> 20000 or r.active_ms <> 10000 then raise exception 'FAIL TIME %', to_jsonb(r); end if;
  if (select total_play_ms from public.player_statistics where player_id = u) <> total + 20000 then raise exception 'FAIL TOTAL'; end if;
  if (select to_jsonb(s) - 'updated_at' from public.game_saves s where player_id = u) <> before_save then raise exception 'FAIL SAVE_TOUCHED'; end if;

  -- 실제로 흐른 시간을 넘지 못하고, 실제 시간은 전체 시간을 넘지 못한다.
  perform public._handle_update_play_state(u, run_key, '{"play_time":{"elapsed_ms":999999999,"active_ms":999999999}}');
  select * into r from public.game_runs a where a.run_id = run_key;
  if r.elapsed_ms <> 60000 or r.active_ms <> 60000 then raise exception 'FAIL WALL_CLOCK %', to_jsonb(r); end if;

  -- B02: 커질 때만 받고, 다 써도 지우지 않는다. 다른 인스턴스는 무시한다.
  perform public._handle_update_play_state(u, run_key, jsonb_build_object('buff_timer', jsonb_build_object('instance_id', b02, 'elapsed_ms', 3000)));
  perform public._handle_update_play_state(u, run_key, jsonb_build_object('buff_timer', jsonb_build_object('instance_id', b02, 'elapsed_ms', 2000)));
  perform public._handle_update_play_state(u, run_key, jsonb_build_object('buff_timer', jsonb_build_object('instance_id', gen_random_uuid(), 'elapsed_ms', 4000)));
  select * into g from public.game_saves where player_id = u;
  if g.destruction_buffs #> '{1,elapsed_ms}' <> '3000' or g.destruction_buffs -> 0 <> before_save #> '{destruction_buffs,0}' then raise exception 'FAIL B02 %', g.destruction_buffs; end if;
  perform public._handle_update_play_state(u, run_key, jsonb_build_object('buff_timer', jsonb_build_object('instance_id', b02, 'elapsed_ms', 9000)));
  set constraints all immediate; set constraints all deferred;
  select * into g from public.game_saves where player_id = u;
  if g.destruction_buffs #> '{1,elapsed_ms}' <> '4999' then raise exception 'FAIL B02_END %', g.destruction_buffs; end if;
  -- 이어지는 강화의 표본은 그대로 만료로 판정된다.
  if public._buff_sync_timer(u, jsonb_build_object('instance_id', b02, 'elapsed_ms', 5000)) #> '{0,reason}' <> '"expired"' then raise exception 'FAIL B02_EXPIRE'; end if;

  -- 도감: 보낸 항목만 확인한 것으로 바꾸고, 그 사이 새로 등록한 항목의 NEW는 남긴다.
  perform public._codex_register_equipment(u, 0, 0, 5, false);
  perform public._handle_update_play_state(u, run_key, '{"codex":{"seen":["EQ-001"],"last_category":"relic","cover_seen":true}}');
  if (select is_new from public.codex_entries where player_id = u and content_id = 'EQ-001')
    or not exists (select from public.codex_entries where player_id = u and content_id = 'EQ-002' and is_new) then raise exception 'FAIL CODEX_SEEN'; end if;
  if not exists (select from public.player_progress where player_id = u and last_codex_category = 'relic' and presentation_state @> '{"codex_cover_seen":true}') then raise exception 'FAIL CODEX_STATE'; end if;

  -- 잘못된 값
  foreach bad in array array['{"play_time":{"elapsed_ms":-1,"active_ms":0}}', '{"play_time":{"elapsed_ms":"5","active_ms":0}}', '{"play_time":{"elapsed_ms":5}}', '{"play_time":[]}',
      '{"buff_timer":{"instance_id":"x","elapsed_ms":1}}', '{"codex":{"seen":"EQ-001","cover_seen":true}}', '{"codex":{"seen":[],"last_category":"x","cover_seen":false}}']::jsonb[] loop
    begin
      perform public._handle_update_play_state(u, run_key, bad); raise exception 'FAIL ACCEPTED %', bad;
    exception when raise_exception then if sqlerrm <> 'INVALID_REQUEST' then raise; end if; end;
  end loop;

  -- 이어하면 저장한 시간에서 시작하고, 교체한 뒤에 도착한 저장은 받지 않는다.
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'resume', 'execution_id', e1));
  if v #> '{result,run}' @> '{"elapsed_ms":60000,"active_ms":60000}' is not true then raise exception 'FAIL RESUME %', v -> 'result'; end if;
  perform public._handle_start_game(u, run_key, jsonb_build_object('execution_id', e1));
  begin
    perform public._handle_update_play_state(u, run_key, '{"play_time":{"elapsed_ms":1,"active_ms":1}}'); raise exception 'FAIL REPLACED';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;

  -- 로그인하지 않으면 거절하고, 외부에서는 공개 RPC만 부를 수 있다.
  v := public.update_play_state(gen_random_uuid(), run_key, gen_random_uuid(), null, '{}');
  if v ->> 'error_code' <> 'AUTH_REQUIRED' then raise exception 'FAIL AUTH %', v; end if;
  if has_function_privilege('anon', 'public.update_play_state(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or not has_function_privilege('authenticated', 'public.update_play_state(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or exists (select from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace and (p.proname like '\_play\_%' or p.proname in ('_handle_update_play_state', '_run_summary'))
      and (has_function_privilege('anon', p.oid, 'execute') or has_function_privilege('authenticated', p.oid, 'execute'))) then raise exception 'FAIL PRIVILEGE'; end if;
  raise exception 'PLAY_OK rollback';
end $t$;
