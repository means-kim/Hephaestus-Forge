-- 새 임시 계정으로 실행한다. 성공 표식도 예외로 발생시켜 전부 롤백한다.
do $test$
declare
  u uuid:=gen_random_uuid(); s uuid:=gen_random_uuid(); req uuid:=gen_random_uuid();
  ex uuid:=gen_random_uuid(); r uuid; aid uuid; ver bigint; v jsonb; p jsonb;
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
  update public.analytics_preferences set participation_status='accepted',notice_version='2026-12-23',selected_at=now() where player_id=u;
  v:=public.start_game(req,null,s,null,p);
  select run_id,save_version into strict r,ver from public.game_saves where player_id=u;
  if not exists(select from public.game_events where run_id=r and analytics_player_id=aid and event_type='run_start') then raise exception 'FAIL START %',v->'error_code'; end if;
  update public.game_runs set started_at=now()-interval '1 minute' where run_id=r;
  for p in select value from jsonb_array_elements('[{},{"suspend":false},{"suspend":null},{"suspend":"true"},{"suspend":1}]') loop
    v:=public.update_play_state(gen_random_uuid(),r,s,null,p);
    if v->>'success' is distinct from 'true' then raise exception 'FAIL PERIODIC'; end if;
  end loop;
  v:=public.update_play_state(gen_random_uuid(),r,s,null,'{"suspend":true,"play_time":{"elapsed_ms":-1,"active_ms":0}}');
  if v->>'success' is distinct from 'false' then raise exception 'FAIL INVALID'; end if;
  v:=public.update_play_state(gen_random_uuid(),gen_random_uuid(),s,null,'{"suspend":true}');
  if v->>'success' is distinct from 'false' then raise exception 'FAIL RUN'; end if;
  v:=public.update_play_state(gen_random_uuid(),r,gen_random_uuid(),null,'{"suspend":true}');
  if v->>'success' is distinct from 'false' then raise exception 'FAIL SESSION'; end if;
  update public.analytics_preferences set participation_status='declined' where player_id=u;
  v:=public.update_play_state(gen_random_uuid(),r,s,null,'{"suspend":true,"play_time":{"elapsed_ms":500,"active_ms":200}}');
  if v->>'success' is distinct from 'true' or (select elapsed_ms from public.game_runs where run_id=r)<>500
    then raise exception 'FAIL REQUIRED SAVE'; end if;
  update public.analytics_preferences set participation_status='accepted' where player_id=u;
  if exists(select from public.game_events where analytics_player_id=aid and event_type='run_suspend')
    then raise exception 'FAIL UNWANTED'; end if;

  req:=gen_random_uuid();
  p:='{"suspend":true,"play_time":{"elapsed_ms":1000,"active_ms":600}}';
  -- #74가 적용된 경우 T01 변경 거절과 정상 안내 저장도 같은 경로에서 검사한다.
  if to_regprocedure('public._save_tutorial(uuid,jsonb)') is not null then
    update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
    v:=public.update_play_state(gen_random_uuid(),r,s,null,p||'{"tutorial":{"completed":["T01"],"pending":[],"skipped":false}}');
    if v->>'success' is distinct from 'false' or (select elapsed_ms from public.game_runs where run_id=r)<>500
      then raise exception 'FAIL TUTORIAL REJECT'; end if;
    p:=p||'{"tutorial":{"completed":["T02"],"pending":[],"skipped":false}}';
  end if;
  begin
    v:=public.update_play_state(req,r,s,null,p);
    if not exists(select from public.game_events where request_id=req and event_type='run_suspend')
      then raise exception 'FAIL INSIDE'; end if;
    raise exception 'UNDO';
  exception when raise_exception then if sqlerrm<>'UNDO' then raise; end if; end;
  if exists(select from public.game_events where request_id=req)
    or (select elapsed_ms from public.game_runs where run_id=r)<>500 then raise exception 'FAIL ROLLBACK'; end if;
  v:=public.update_play_state(req,r,s,null,p);
  if v->>'success' is distinct from 'true' or (v->>'save_version')::bigint<>ver
    or public.update_play_state(req,r,s,null,p) is distinct from v then raise exception 'FAIL REPLAY'; end if;
  if p ? 'tutorial' and not exists(select from public.player_progress where player_id=u
    and tutorial_state @> '{"completed":["T01","T02"]}') then raise exception 'FAIL TUTORIAL SAVE'; end if;
  if not exists(select from public.game_events where request_id=req and run_id=r and event_source='server'
      and analytics_player_id=aid and event_type='run_suspend' and elapsed_ms=1000 and active_ms=600)
    or exists(select from public.processed_requests where request_id=req) then raise exception 'FAIL SAVED STATE'; end if;
  v:=public.load_game(gen_random_uuid(),null,s,null,jsonb_build_object('mode','resume','execution_id',gen_random_uuid()));
  if v->>'success' is distinct from 'true' then raise exception 'FAIL RESUME'; end if;
  perform public.update_play_state(req,r,s,null,p);
  if (select count(*) from public.game_events where run_id=r and event_type='run_suspend')<>1
    or exists(select from public.game_events where run_id=r and event_type='run_interrupted') then raise exception 'FAIL DOUBLE'; end if;
  raise exception 'LOG_SUSPEND_OK rollback';
end $test$;
