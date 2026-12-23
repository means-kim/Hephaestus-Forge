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
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
  if not exists(select from public.currency_logs where run_id=r and delta_amount=1000 and change_type='initial') then raise exception 'FAIL INITIAL'; end if;
  for i in 0..2 loop
    update public.game_saves set current_level=20,highest_level=20,
      equipment_state=equipment_state||'{"current_level":20,"highest_level":20,"equipment_id":"EQ-005"}'
      where player_id=u returning save_version,(equipment_state->>'instance_id')::uuid into ver,eq;
    v:=public.store_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('slot_index',i,'equipment_id',eq));
    if v->>'success' is distinct from 'true' then raise exception 'FAIL STORE %',v->'error_code'; end if;
  end loop;
  if (select count(*) from public.game_events where run_id=r and event_type='equipment_store')<>3 then raise exception 'FAIL STORAGE'; end if;
  update public.game_saves set current_ether=999 where player_id=u returning save_version,
    jsonb_build_object('equipment_ids',jsonb_path_query_array(inventory_state,'$[*].instance_id')) into ver,p;
  req:=gen_random_uuid();
  v:=public.sell_equipment_batch(req,r,s,ver,p);
  if public.sell_equipment_batch(req,r,s,ver,p) is distinct from v then raise exception 'FAIL REPLAY'; end if;
  if (select count(*) from public.sale_logs where run_id=r and is_batch)<>3 or
    (select count(distinct batch_id) from public.sale_logs where run_id=r)<>1 then raise exception 'FAIL BATCH %',v->'error_code'; end if;
  if not exists(select from public.currency_logs where run_id=r and amount_before=999 and delta_amount=0 and lost_amount=6) then raise exception 'FAIL CAP'; end if;
  if (select sum(delta_amount) from public.currency_logs where run_id=r and currency_type='gold' and change_type='sale')
    is distinct from (v#>>'{result,total_gold}')::bigint then raise exception 'FAIL TOTAL'; end if;
  -- 서버 응답 모형으로 지불과 환급을 따로 확인한다.
  declare c public.game_events; b public.game_saves;
  begin
    c:=public._log_context(u,r,gen_random_uuid(),'enhance_equipment');
    select * into b from public.game_saves where player_id=u;
    perform public._log_economy(c,b,b,'{"actual_cost":100,"refund_gold":30}','{}');
    if (select array_agg(delta_amount order by event_sequence) from public.currency_logs where source_event_id=c.event_id)
       is distinct from array[-100,30]::bigint[] then raise exception 'FAIL REFUND'; end if;
  end;
  -- 목표 자동 보관, 만석 시 자동 판매, 최종 직전 자동 처리 금지
  update public.player_progress set target_enabled=true,target_level=1 where player_id=u;
  for i in 0..4 loop
    update public.game_saves set current_level=1,equipment_state=equipment_state||'{"current_level":1,"highest_level":1}'
      where player_id=u returning save_version,(equipment_state->>'instance_id')::uuid into ver,eq;
    if i=0 then
      update public.game_saves set current_level=0,equipment_state=equipment_state||'{"current_level":0}' where player_id=u;
      perform setseed(0.31);
      v:=public.enhance_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'buff_timer',null));
    else
      v:=public.store_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'slot_index',i));
    end if;
  end loop;
  if (select count(*) from public.game_events where run_id=r and event_type in ('target_auto_store','inventory_full'))<>2 then raise exception 'FAIL FULL'; end if;
  select save_version,(equipment_state->>'instance_id')::uuid into ver,eq from public.game_saves where player_id=u;
  perform setseed(0.31);
  v:=public.enhance_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'buff_timer',null));
  if not exists(select from public.sale_logs where run_id=r and is_auto and equipment_total_cost=10 and equipment_attempts=1
    and gold_after-gold_before=final_price) then raise exception 'FAIL AUTO %',v#>'{result,auto_action}'; end if;
  update public.player_progress set target_level=99 where player_id=u;
  update public.game_saves set current_level=98,highest_level=98,current_gold=1000000,
    equipment_state=equipment_state||'{"current_level":98,"highest_level":98,"equipment_id":"EQ-020"}'
    where player_id=u returning save_version,(equipment_state->>'instance_id')::uuid into ver,eq;
  for i in 1..100 loop
    perform setseed(i/100.0);
    if random()<0.3 then perform setseed(i/100.0); exit; end if;
  end loop;
  v:=public.enhance_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'buff_timer',null));
  if not exists(select from public.game_events where run_id=r and event_type='target_99_protected'
    and event_data->>'equipment_id'=eq::text) then raise exception 'FAIL 99 %',v#>'{result,level_after}'; end if;
  select save_version,jsonb_build_object('shop_version',shop_state->'shop_version',
    'slot_index',0,'relic_id',shop_state#>'{products,0,relic_id}') into ver,p from public.game_saves where player_id=u;
  req:=gen_random_uuid();
  v:=public.purchase_relic(req,r,s,ver,p);
  if not exists(select from public.game_events e join public.currency_logs l on e.event_id=l.source_event_id
    where e.request_id=req and e.event_type='relic_purchase' and e.event_data->>'grade' is not null
    and l.delta_amount=-(v#>>'{result,price}')::int) then raise exception 'FAIL BUY %',v->'error_code'; end if;
  raise exception 'LOG_ECONOMY_OK rollback';
end $test$;
