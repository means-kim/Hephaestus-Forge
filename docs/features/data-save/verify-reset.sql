-- CORE-14. 임시 계정 두 개만 사용하고 마지막 예외로 전체를 취소한다.
do $test$
declare
  u uuid := gen_random_uuid(); other_u uuid := gen_random_uuid();
  s uuid := gen_random_uuid(); old_s uuid := gen_random_uuid(); fresh_s uuid := gen_random_uuid();
  other_s uuid := gen_random_uuid(); who uuid; sid uuid;
  start_id uuid := gen_random_uuid(); req uuid := gen_random_uuid(); r uuid; ver bigint;
  payload jsonb := jsonb_build_object('execution_id',gen_random_uuid());
  yes jsonb := '{"confirm":true}'; bad jsonb; v jsonb; answer jsonb;
  saved public.game_saves; other_saved public.game_saves; backup public.save_backups;
  pref public.analytics_preferences; events bigint;
begin
  if has_function_privilege('anon','public.reset_game_data(uuid,uuid,uuid,bigint,jsonb)','execute')
    or not has_function_privilege('authenticated','public.reset_game_data(uuid,uuid,uuid,bigint,jsonb)','execute')
    or has_function_privilege('authenticated','public._save_version_floor()','execute')
    or has_column_privilege('authenticated','public.profiles','save_reset_at','select')
    or exists (select from pg_proc where pronamespace='public'::regnamespace
      and proname in ('initialize_player','reset_game_data','_save_version_floor')
      and not coalesce(proconfig @> array['search_path=""'],false)) then raise exception 'FAIL ACL'; end if;

  foreach who in array array[other_u,u] loop
    sid := case when who=u then s else other_s end;
    insert into auth.users(id,email) values(who,left(replace(who::text,'-',''),14)||'@rollback.invalid');
    insert into auth.sessions(id,user_id,created_at) values(sid,who,now());
    perform set_config('request.jwt.claims',jsonb_build_object('sub',who,'session_id',sid,'role','authenticated')::text,true);
    v := public.initialize_player(gen_random_uuid());
    if v->>'success' is distinct from 'true' then raise exception 'FAIL INIT'; end if;
    update public.analytics_preferences set participation_status='accepted', notice_version='2026-12-23', selected_at=now()
      where player_id=who;
    v := public.start_game(case when who=u then start_id else gen_random_uuid() end,null,sid,null,payload);
    if v->>'success' is distinct from 'true' then raise exception 'FAIL START %',v; end if;
    v := public.load_game(gen_random_uuid(),null,sid,null,payload||'{"mode":"sync"}');
    if v->>'success' is distinct from 'true' then raise exception 'FAIL SYNC'; end if;
  end loop;
  insert into auth.sessions(id,user_id,created_at) values(old_s,u,now()-interval '1 hour');
  update public.player_progress set tutorial_state='{"done":true}', presentation_state='{"seen":true}' where player_id=u;
  update public.player_statistics set total_attempts=99 where player_id=u;
  insert into public.codex_entries(player_id,category,content_id,status) values(u,'equipment','QA','registered');
  select * into strict saved from public.game_saves where player_id=u;
  select * into strict backup from public.save_backups where player_id=u;
  select * into strict other_saved from public.game_saves where player_id=other_u;
  select * into strict pref from public.analytics_preferences where player_id=u;
  r := saved.run_id; ver := saved.save_version;
  select count(*) into events from public.game_events where run_id=r;
  if events=0 then raise exception 'FAIL FIXTURE'; end if;
  foreach bad in array array[null::jsonb,'{}','{"confirm":false}','{"confirm":"true"}','{"confirm":1}',
    yes||jsonb_build_object('player_id',other_u)] loop
    v := public.reset_game_data(req,r,s,ver,bad);
    if v->>'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'FAIL CONFIRM %',bad; end if;
  end loop;
  if public.reset_game_data(req,other_saved.run_id,s,ver,yes)->>'error_code' is distinct from 'VERSION_CONFLICT'
    or public.reset_game_data(req,r,s,ver-1,yes)->>'error_code' is distinct from 'VERSION_CONFLICT'
    or public.reset_game_data(req,null,s,null,yes)->>'error_code' is distinct from 'VERSION_CONFLICT'
    or public.reset_game_data(req,r,other_s,ver,yes)->>'error_code' is distinct from 'INVALID_REQUEST'
    or public.reset_game_data(start_id,r,s,ver,yes)->>'error_code' is distinct from 'REQUEST_CONFLICT'
    then raise exception 'FAIL REJECT'; end if;

  begin
    v := public.reset_game_data(req,r,s,ver,yes);
    if v#>>'{result,reset}' is distinct from 'true' then raise exception 'FAIL RESET'; end if;
    raise exception 'UNDO';
  exception when raise_exception then if sqlerrm <> 'UNDO' then raise; end if;
  end;
  if (select g from public.game_saves g where player_id=u) is distinct from saved
    or (select b from public.save_backups b where player_id=u) is distinct from backup
    or not exists(select from public.player_statistics where player_id=u and total_attempts=99)
    or not exists(select from public.codex_entries where player_id=u and content_id='QA')
    then raise exception 'FAIL UNDO'; end if;

  answer := public.reset_game_data(req,r,s,ver,yes);
  if answer#>>'{result,reset}' is distinct from 'true' or (answer->>'save_version')::bigint<>ver+1
    or exists(select from public.game_runs where player_id=u)
    or exists(select from public.game_saves where player_id=u)
    or exists(select from public.save_backups where player_id=u)
    or exists(select from public.active_sessions where player_id=u)
    or exists(select from public.codex_entries where player_id=u)
    or not exists(select from public.player_statistics where player_id=u and total_attempts=0)
    or not exists(select from public.player_progress where player_id=u and tutorial_state='{}' and presentation_state='{}')
    or (select x from public.analytics_preferences x where player_id=u) is distinct from pref
    or (select count(*) from public.game_events where run_id=r) <> events
    or (select g from public.game_saves g where player_id=other_u) is distinct from other_saved
    or not exists(select from public.save_backups where player_id=other_u)
    or not exists(select from public.active_sessions where session_id=other_s)
    then raise exception 'FAIL SCOPE'; end if;
  foreach sid in array array[s,old_s] loop
    perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',sid,'role','authenticated')::text,true);
    if public.initialize_player(gen_random_uuid())->>'error_code' is distinct from 'SESSION_REPLACED'
      or public.start_game(start_id,null,sid,null,payload)->>'error_code' is distinct from 'SESSION_REPLACED'
      then raise exception 'FAIL OLD SESSION'; end if;
  end loop;
  insert into auth.sessions(id,user_id,created_at) values(fresh_s,u,clock_timestamp()+interval '1 second');
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',fresh_s,'role','authenticated')::text,true);
  if public.initialize_player(gen_random_uuid())#>>'{result,has_save}' is distinct from 'false'
    or public.start_game(start_id,null,fresh_s,null,payload)->>'error_code' is distinct from 'REQUEST_CONFLICT'
    then raise exception 'FAIL OLD START'; end if;
  begin
    v := public.reset_game_data(gen_random_uuid(),null,fresh_s,null,yes);
    if v#>>'{result,reset}' is distinct from 'true' then raise exception 'FAIL EMPTY'; end if;
    raise exception 'UNDO';
  exception when raise_exception then if sqlerrm <> 'UNDO' then raise; end if;
  end;
  v := public.start_game(gen_random_uuid(),null,fresh_s,null,payload);
  if v->>'success' is distinct from 'true' or (v->>'save_version')::bigint is distinct from ver+2
    or public.reset_game_data(req,r,fresh_s,ver,yes) is distinct from answer
    or not exists(select from public.game_saves where player_id=u and run_id<>r and save_version=ver+2)
    then raise exception 'FAIL REPLAY %',v->>'save_version'; end if;
  raise exception 'SAVE_RESET_OK rollback';
end $test$;
