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
  update public.analytics_preferences set participation_status='accepted',notice_version='2026-12-23',selected_at=now() where player_id=u;
  v:=public.start_game(req,null,s,null,p);
  select run_id,save_version,(equipment_state->>'instance_id')::uuid into strict r,ver,eq from public.game_saves where player_id=u;
  if not exists(select from public.game_events where run_id=r and analytics_player_id=aid and event_type='run_start') then raise exception 'FAIL START %',v->'error_code'; end if;
  p:=jsonb_build_object('equipment_id',eq,'buff_timer',null);
  req:=gen_random_uuid();
  v:=public.enhance_equipment(req,r,s,ver,p);
  if public.enhance_equipment(req,r,s,ver,p) is distinct from v then raise exception 'FAIL REPLAY'; end if;
  if (select count(*) from public.enhancement_logs where run_id=r and request_id=req and level_before=0
    and actual_cost=(v#>>'{result,actual_cost}')::int and final_result=v#>>'{result,final_result}'
    and final_probabilities ?& array['success','great_success','destroy','slip','great_failure','failure'])<>1 then raise exception 'FAIL ATTEMPT'; end if;
  perform public.enhance_equipment(gen_random_uuid(),r,s,ver,p);
  if (select count(*) from public.enhancement_logs where run_id=r)<>1 then raise exception 'FAIL BLOCK'; end if;
  -- 0.95 이상이면 기본 최종 파괴. 같은 시드를 찾아 각 시도 직전에 재설정한다.
  for k in 1..1000 loop
    i:=k;
    perform setseed(i/1000.0);
    exit when random()>.95;
  end loop;
  for j in 1..3 loop
    eq:=gen_random_uuid();
    update public.game_saves set current_level=99,highest_level=99,relic_state='[]',destruction_buffs='[]',
      play_state=play_state||jsonb_build_object('paused_equipment_id',eq),
      equipment_state=equipment_state||jsonb_build_object('instance_id',eq,'current_level',99,'highest_level',99,'equipment_id','EQ-020')
      where player_id=u returning save_version into ver;
    if j=1 then perform public._relic_equip(u,'R11',0,1); end if;
    perform setseed(i/1000.0);
    v:=public.enhance_final(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'attempt_id',gen_random_uuid(),'buff_timer',null));
    if v#>>'{result,initial_result}' is distinct from 'destroy' or (select count(*) from public.destruction_logs where run_id=r)<>j-1 then raise exception 'FAIL BREAK % %',j,jsonb_build_array(v->'error_code',v#>'{result,initial_result}'); end if;
  end loop;
  if (select count(*) from public.enhancement_logs where run_id=r and destruction_protected and is_final)<>1 then raise exception 'FAIL PROTECTION'; end if;
  if not exists(select from public.destruction_logs where run_id=r and repeated_destructions=1 and first_retry_ms=0
    and recovery_50_ms is null and recovery_100_ms is null) then raise exception 'FAIL REPEAT'; end if;
  perform public._log_suspend(u,r,gen_random_uuid(),'{"suspend":true}');
  if (select count(*) from public.destruction_logs where run_id=r and recovery_details @> '{"interrupted":true}')<>2 then raise exception 'FAIL PAUSE'; end if;
  -- 독립 비교용 확정 응답 모형. 자동 판매 뒤 활성 장비가 +0이어도 판정 직후 +26을 쓴다.
  declare c public.game_events; b public.game_saves; a public.game_saves; hit jsonb;
  begin
    select * into a from public.game_saves where player_id=u;
    b:=a;
    b.current_level:=13; b.highest_level:=13;
    c:=public._log_context(u,r,gen_random_uuid(),'enhance_equipment');
    c.event_data:=public._log_plan(c.event_type,b,'{}');
    hit:='{"level_after":26,"applied_delta":13,"initial_result":"great_success","final_result":"great_success",
      "actual_cost":100,"refund_gold":30,"new_combo":1,"is_free":false,"is_final":false,"is_destroyed":false,"auto_action":{"type":"sold"}}';
    perform public._log_enhance(c,b,a,hit,'{}');
    if not exists(select from public.game_events where request_id=c.request_id and event_type='milestone_reached'
      and event_data @> '{"level":15,"level_after":26}') then raise exception 'FAIL CROSS'; end if;
    foreach i in array array[48,49,79,99] loop
      c.elapsed_ms:=i*100;
      perform public._log_recovery(c,jsonb_build_object('level_after',i,'actual_cost',10),false);
    end loop;
    if (select count(*) from public.destruction_logs where run_id=r and recovery_50_ms=4900 and recovery_80_ms=7900
      and recovery_100_ms=9900 and recovery_gold_cost=140 and recovery_status='recovered')<>2 then raise exception 'FAIL GOALS'; end if;
  end;
  raise exception 'LOG_ENHANCE_OK rollback';
end $test$;
