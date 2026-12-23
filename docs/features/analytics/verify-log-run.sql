-- 새 임시 계정으로 실행한다. 성공 표식도 예외로 발생시켜 전부 롤백한다.
do $test$
declare
  u uuid:=gen_random_uuid(); s uuid:=gen_random_uuid(); req uuid:=gen_random_uuid();
  ex uuid:=gen_random_uuid(); r uuid; aid uuid; eq uuid; ver bigint; v jsonb; p jsonb; i int;
begin
  insert into auth.users(id,email) values(u,u::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(s,u,now());
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  insert into public.profiles(player_id,login_id) values(u,'Log'||left(replace(u::text,'-',''),10)) returning analytics_player_id into aid;
  insert into public.active_sessions(player_id,session_id) values(u,s);
  insert into public.player_progress(player_id) values(u);
  insert into public.player_statistics(player_id) values(u);
  insert into public.analytics_preferences(player_id) values(u);
  p:=jsonb_build_object('execution_id',ex);
  v:=public.start_game(gen_random_uuid(),null,s,null,p);
  if v->>'success' is distinct from 'true' then raise exception 'FAIL PENDING'; end if;
  update public.analytics_preferences set participation_status='declined',notice_version='2026-12-23',selected_at=now() where player_id=u;
  select run_id,save_version into r,ver from public.game_saves where player_id=u;
  v:=public.start_game(gen_random_uuid(),r,s,ver,p);
  if v->>'success' is distinct from 'true' or exists(select from public.game_events where analytics_player_id=aid) then raise exception 'FAIL DECLINED'; end if;
  select run_id,save_version into r,ver from public.game_saves where player_id=u;
  update public.analytics_preferences set participation_status='accepted',notice_version='2026-12-23',selected_at=now() where player_id=u;
  v:=public.start_game(req,r,s,ver,p);
  select run_id,save_version,(equipment_state->>'instance_id')::uuid into strict r,ver,eq from public.game_saves where player_id=u;
  if not exists(select from public.game_events where run_id=r and analytics_player_id=aid and event_type='run_start') then raise exception 'FAIL START %',v->'error_code'; end if;
  if (select count(*) from public.game_events where request_id=req and event_type='run_end' and event_data->>'reason'='replaced')<>1 then raise exception 'FAIL REPLACE'; end if;
  p:=jsonb_build_object('execution_id',ex,'mode','resume');
  for i in 1..2 loop
    req:=gen_random_uuid();
    v:=public.load_game(req,null,s,null,p);
    if public.load_game(req,null,s,null,p) is distinct from v then raise exception 'FAIL REPLAY'; end if;
  end loop;
  if (select count(*) from public.game_events where run_id=r and event_type='run_resume')<>2 then raise exception 'FAIL RESUME'; end if;
  req:=gen_random_uuid();
  perform public._log_suspend(u,r,req,'{}');
  perform public._log_suspend(u,r,req,'{"suspend":"true"}');
  if exists(select from public.game_events where request_id=req) then raise exception 'FAIL PERIODIC'; end if;
  v:=public.update_play_state(req,r,s,null,'{"suspend":true}');
  if v->>'success' is distinct from 'true' then raise exception 'FAIL SAVE'; end if;
  perform public._log_suspend(u,r,req,'{"suspend":true}');
  perform public._log_suspend(u,r,req,'{"suspend":true}');
  p:=jsonb_build_object('execution_id',gen_random_uuid(),'mode','resume');
  perform public.load_game(gen_random_uuid(),null,s,null,p);
  if (select count(*) from public.game_events where run_id=r and event_type='run_suspend')<>1
    or exists(select from public.game_events where run_id=r and event_type='run_interrupted') then raise exception 'FAIL SUSPEND'; end if;
  p:=jsonb_build_object('execution_id',gen_random_uuid(),'mode','check');
  perform public.load_game(gen_random_uuid(),null,s,null,p);
  perform public.load_game(gen_random_uuid(),null,s,null,p||'{"mode":"resume"}');
  if (select count(*) from public.game_events where run_id=r and event_type='run_interrupted'
    and event_data @> '{"estimated":true}' and occurred_at=now())<>1 then raise exception 'FAIL INTERRUPT'; end if;
  begin
    perform public.load_game(gen_random_uuid(),null,s,null,p||'{"mode":"resume"}');
    raise exception 'CANCEL';
  exception when raise_exception then if sqlerrm<>'CANCEL' then raise; end if; end;
  if (select count(*) from public.game_events where run_id=r and event_type='run_resume')<>4 then raise exception 'FAIL ROLLBACK'; end if;
  if exists(select from public.game_events e where analytics_player_id=aid and
    (to_jsonb(e)::text like '%'||u::text||'%' or to_jsonb(e)::text like '%'||s::text||'%')) then raise exception 'FAIL PRIVATE'; end if;
  if exists(select from pg_proc f where f.pronamespace='public'::regnamespace and f.proname like '\_log\_%'
    and (has_function_privilege('anon',f.oid,'execute') or has_function_privilege('authenticated',f.oid,'execute'))) then raise exception 'FAIL GRANT'; end if;
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
  update public.game_saves set current_gold=0,current_ether=0 where player_id=u;
  perform public.load_game(gen_random_uuid(),null,s,null,p||'{"mode":"sync"}');
  if (select count(*) from public.game_events where run_id=r and event_type in ('run_game_over','run_end'))<>2 then raise exception 'FAIL END'; end if;
  perform public.start_game(gen_random_uuid(),null,s,null,p);
  if not exists(select from public.game_events where analytics_player_id=aid and event_type='run_restarted'
    and event_data->>'previous_run_id'=r::text) then raise exception 'FAIL RESTART'; end if;
  update public.game_saves set current_gold=0,current_ether=0,current_level=10,highest_level=10,
    equipment_state=equipment_state||'{"current_level":10,"highest_level":10,"equipment_id":"EQ-003"}' where player_id=u returning run_id,save_version into r,ver;
  v:=public.finish_run(gen_random_uuid(),r,s,ver,'{}');
  if (select count(*) from public.game_events where run_id=r and event_type in ('run_abandon','run_end'))<>2 then raise exception 'FAIL ABANDON %',v->'error_code'; end if;
  perform public.start_game(gen_random_uuid(),null,s,null,p);
  perform setseed(0.31);
  for i in 1..5 loop
    eq:=gen_random_uuid();
    update public.game_saves set current_level=99,highest_level=99,
      play_state=play_state||jsonb_build_object('paused_equipment_id',eq),
      equipment_state=equipment_state||jsonb_build_object('instance_id',eq,'current_level',99,'highest_level',99,'equipment_id','EQ-020')
      where player_id=u returning run_id,save_version into r,ver;
    v:=public.enhance_final(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'attempt_id',gen_random_uuid(),'buff_timer',null));
    exit when v#>>'{result,is_cleared}'='true';
  end loop;
  if (select count(*) from public.game_events where run_id=r and event_type in ('run_clear','run_end'))<>2 then raise exception 'FAIL CLEAR %',v->'error_code'; end if;
  raise exception 'LOG_RUN_OK rollback';
end $test$;
