-- ANA-12. 임시 계정의 +0 파괴에서 종료와 유료 재강화를 분기한다. 성공 예외로도 전부 롤백한다.
do $test$
declare
  u uuid:=gen_random_uuid(); s uuid:=gen_random_uuid(); ex uuid:=gen_random_uuid();
  r uuid; req uuid; ver bigint; p jsonb; v jsonb; d public.destruction_logs;
  zero_detail constant jsonb:='{"attempts":0,"gold":0,"ms":0}';
begin
  insert into auth.users(id,email) values(u,u::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(s,u,now());
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  insert into public.profiles(player_id,login_id) values(u,'Log'||left(replace(u::text,'-',''),10));
  insert into public.active_sessions(player_id,session_id) values(u,s);
  insert into public.player_progress(player_id,tutorial_state) values(u,'{"completed":["T01"]}');
  insert into public.player_statistics(player_id) values(u);
  insert into public.analytics_preferences(player_id,participation_status,notice_version,selected_at)
    values(u,'accepted','2026-12-23',now());
  v:=public.start_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',ex));
  if v->>'success' is distinct from 'true' then raise exception 'FAIL START %',v->>'error_code'; end if;
  select run_id into strict r from public.game_saves where player_id=u;
  update public.game_runs set started_at=now()-interval '2 minutes' where run_id=r;
  -- R17이 +0에서도 파괴 확률을 만든다. 판정 함수와 실제 지급 경로를 그대로 쓴다.
  perform public._relic_equip(u,'R17',0,1);
  select save_version,jsonb_build_object('equipment_id',equipment_state->'instance_id','buff_timer',null)
    into strict ver,p from public.game_saves where player_id=u;
  req:=gen_random_uuid();
  for i in 1..1000 loop
    perform setseed(i/1000.0);
    if random()>.99 then perform setseed(i/1000.0); exit; end if;
  end loop;
  v:=public.enhance_equipment(req,r,s,ver,p);
  if v#>>'{result,final_result}' is distinct from 'destroy' then raise exception 'FAIL BREAK %',v->>'error_code'; end if;
  if public.enhance_equipment(req,r,s,ver,p) is distinct from v then raise exception 'FAIL REPLAY'; end if;
  select * into strict d from public.destruction_logs where run_id=r;
  if d.destroyed_level<>0 or d.new_initial_level<>0 or d.recovery_status<>'recovered'
    or d.first_retry_ms is not null or d.repeated_destructions<>0 or d.recovery_attempts<>0 or d.recovery_gold_cost<>0
    or d.recovery_50_ms is distinct from 0 or d.recovery_80_ms is distinct from 0 or d.recovery_100_ms is distinct from 0
    or d.recovery_details->'50' is distinct from zero_detail or d.recovery_details->'80' is distinct from zero_detail
    or d.recovery_details->'100' is distinct from zero_detail then raise exception 'FAIL ZERO'; end if;

  -- 재시도 없이 게임 오버가 되어도 미도달로 바뀌지 않는다.
  begin
    update public.game_saves set current_gold=0,current_ether=0 where player_id=u;
    v:=public.load_game(gen_random_uuid(),null,s,null,jsonb_build_object('mode','sync','execution_id',ex));
    if not exists(select from public.game_runs where run_id=r and status='game_over')
      or (select x from public.destruction_logs x where run_id=r) is distinct from d then raise exception 'FAIL END'; end if;
    raise exception 'RESTORE';
  exception when raise_exception then if sqlerrm<>'RESTORE' then raise; end if; end;

  -- 다음 강화와 재전송은 첫 재강화 시각만 채운다. 이미 복구된 목표에 비용을 더하지 않는다.
  v:=public.update_play_state(gen_random_uuid(),r,s,null,'{"play_time":{"elapsed_ms":5000,"active_ms":3000}}');
  if v->>'success' is distinct from 'true' then raise exception 'FAIL TIME'; end if;
  select save_version,jsonb_build_object('equipment_id',equipment_state->'instance_id','buff_timer',null)
    into strict ver,p from public.game_saves where player_id=u;
  req:=gen_random_uuid();
  for i in 1..1000 loop
    perform setseed(i/1000.0);
    if random() between .18 and .22 then perform setseed(i/1000.0); exit; end if;
  end loop;
  v:=public.enhance_equipment(req,r,s,ver,p);
  if v#>>'{result,final_result}' is distinct from 'success' or v#>>'{result,actual_cost}' is distinct from '10'
    then raise exception 'FAIL PAID %',v->>'error_code'; end if;
  if public.enhance_equipment(req,r,s,ver,p) is distinct from v then raise exception 'FAIL PAID REPLAY'; end if;
  d.first_retry_ms:=5000;
  if (select x from public.destruction_logs x where run_id=r) is distinct from d
    or (select count(*) from public.enhancement_logs where run_id=r)<>2 then raise exception 'FAIL RETRY'; end if;
  raise exception 'LOG_RECOVERY_OK rollback';
end $test$;
