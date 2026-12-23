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
  if (select count(*) from public.game_events where run_id=r and event_type='shop_generated'
    and jsonb_array_length(event_data->'products')=3 and event_data->'weights' ? 'rare')<>1
    or not exists(select from public.game_events where run_id=r and event_type='codex_registered' and content_id='EQ-001') then raise exception 'FAIL BOOK'; end if;
  perform public.load_game(gen_random_uuid(),null,s,null,p||'{"mode":"sync"}');
  update public.game_saves set current_ether=100 where player_id=u returning save_version,
    jsonb_build_object('shop_version',shop_state->'shop_version','slot_index',0,'relic_id',shop_state#>'{products,0,relic_id}') into ver,p;
  v:=public.toggle_shop_lock(gen_random_uuid(),r,s,ver,p);
  if v->>'success' is distinct from 'true' then raise exception 'FAIL LOCK RPC'; end if;
  req:=gen_random_uuid();
  v:=public.purchase_relic(req,r,s,ver+1,p);
  if public.purchase_relic(req,r,s,ver+1,p) is distinct from v then raise exception 'FAIL REPLAY'; end if;
  if (select count(*) from public.game_events where run_id=r and event_type in ('shop_lock','shop_unlock','relic_purchase','shop_generated'))<>4 then raise exception 'FAIL BUY %',v->'error_code'; end if;
  if (select count(*) from public.game_events where run_id=r and event_type='codex_registered' and content_id=p->>'relic_id')<>1 then raise exception 'FAIL REGISTER'; end if;
  v:=public.move_relic(gen_random_uuid(),r,s,ver+2,'{"from_slot":0,"to_slot":1}');
  if not exists(select from public.game_events where run_id=r and event_type='relic_move') then raise exception 'FAIL MOVE %',v->'error_code'; end if;
  update public.game_saves set shop_state=shop_state||'{"free_refresh_remaining":1,"free_refresh_granted_max":1}' where player_id=u;
  for i in 1..2 loop
    select save_version,jsonb_build_object('shop_version',shop_state->'shop_version') into ver,p from public.game_saves where player_id=u;
    v:=public.refresh_shop(gen_random_uuid(),r,s,ver,p);
    if v->>'success' is distinct from 'true' then raise exception 'FAIL REFRESH %',v->'error_code'; end if;
  end loop;
  perform public.refresh_shop(gen_random_uuid(),r,s,ver+1,p);
  if (select count(*) from public.game_events where run_id=r and event_type='shop_generated')<>3
    or (select count(*) from public.game_events where run_id=r and event_type in ('shop_free_refresh','shop_refresh'))<>2 then raise exception 'FAIL PRODUCTS'; end if;
  update public.game_saves set destruction_buffs=jsonb_build_array(jsonb_build_object('instance_id',gen_random_uuid(),
    'buff_id','B05','level',1,'acquired_order',1,'granted_uses',1,'remaining_uses',1)) where player_id=u;
  perform public.load_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',gen_random_uuid(),'mode','resume'));
  if not exists(select from public.game_events where run_id=r and event_type='buff_removed' and event_data->>'reason'='restarted')
    or exists(select from public.game_events where run_id=r and event_type in ('buff_consumed','buff_triggered')) then raise exception 'FAIL RESTART'; end if;
  -- 상품만 고정하고 실제 구매로 S01을 만들고 교체한다.
  update public.game_saves set relic_state='[]',current_ether=200,
    shop_state=jsonb_set(jsonb_set(shop_state,'{products,1,relic_id}','"R19"'),'{products,2,relic_id}','"R20"') where player_id=u;
  for i in 1..6 loop
    declare id text:=(array['R01','R06','R07','R02','R03','R04'])[i];
    begin
      update public.game_saves set shop_state=jsonb_set(shop_state,'{products,0}',
        jsonb_build_object('slot_index',0,'relic_id',id,'is_purchased',false,'is_locked',false,'is_new_slot',true))
        where player_id=u returning save_version,jsonb_build_object('shop_version',shop_state->'shop_version',
          'slot_index',0,'relic_id',id,'replace_relic_slot',case when i=6 then 0 end) into ver,p;
      if i=6 then
        req:=gen_random_uuid();
        v:=public.purchase_relic(req,r,s,ver,p||'{"replace_relic_slot":9}');
        if v->>'success'<>'false' or exists(select from public.game_events where request_id=req) then raise exception 'FAIL REJECTED'; end if;
      end if;
      v:=public.purchase_relic(gen_random_uuid(),r,s,ver,p);
      if v->>'success' is distinct from 'true' then raise exception 'FAIL PURCHASE % %',id,v->>'error_code'; end if;
    end;
  end loop;
  if (select count(*) from public.game_events where run_id=r and content_id='S01' and event_type='synergy_activated')<>1
    or (select count(*) from public.game_events where run_id=r and content_id='S01' and event_type='synergy_deactivated')<>1
    or (select count(*) from public.game_events where run_id=r and event_type='relic_remove')<>1 then raise exception 'FAIL SYNERGY'; end if;
  -- +99 파괴의 신규 지급, 레벨 등록 및 중복 구분
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
  update public.game_saves set current_level=99,highest_level=99,relic_state='[]',
    play_state=play_state||jsonb_build_object('paused_equipment_id',eq),
    equipment_state=equipment_state||'{"current_level":99,"highest_level":99,"equipment_id":"EQ-020"}'
    where player_id=u returning save_version into ver;
  for i in 1..1000 loop
    perform setseed(i/1000.0);
    if random()>.95 then perform setseed(i/1000.0); exit; end if;
  end loop;
  req:=gen_random_uuid();
  p:=jsonb_build_object('equipment_id',eq,'attempt_id',gen_random_uuid(),'buff_timer',null);
  v:=public.enhance_final(req,r,s,ver,p);
  perform public.enhance_final(req,r,s,ver,p);
  if (select count(*) from public.game_events where request_id=req and event_type='buff_acquired')<>4
    or (select count(*) from public.game_events where request_id=req and event_type='buff_level_recorded')<>4 then raise exception 'FAIL BUFF % %',v->'error_code',v#>>'{result,initial_result}'; end if;
  update public.game_saves set destruction_buffs=jsonb_build_array(jsonb_build_object('instance_id',gen_random_uuid(),
    'buff_id','B05','level',1,'acquired_order',1,'granted_uses',1,'remaining_uses',1)) where player_id=u
    returning save_version,(equipment_state->>'instance_id')::uuid into ver,eq;
  req:=gen_random_uuid();
  v:=public.enhance_equipment(req,r,s,ver,jsonb_build_object('equipment_id',eq,'buff_timer',null));
  if (select count(*) from public.game_events where request_id=req and content_id='B05'
      and event_type in ('buff_triggered','buff_consumed','buff_expired'))<>3 then raise exception 'FAIL USED %',v->'error_code'; end if;
  -- S01, R02의 증폭과 B02 시간 표본. 도감 읽음 재전송은 성장 사건을 만들지 않는다.
  for i in 0..4 loop
    perform public._relic_equip(u,(array['R01','R06','R07','R02','R15'])[i+1],i,1);
  end loop;
  ex:=gen_random_uuid();
  update public.game_saves set current_level=60,current_gold=500000,highest_level=99,
    equipment_state=equipment_state||'{"current_level":60,"highest_level":60,"equipment_id":"EQ-013"}',
    destruction_buffs=jsonb_build_array(jsonb_build_object('instance_id',ex,'buff_id','B02','level',1,
      'duration_ms',5000,'elapsed_ms',0,'acquired_order',2)) where player_id=u returning save_version into ver;
  for i in 1..100 loop
    perform setseed(i/100.0);
    if random()<0.3 then perform setseed(i/100.0); exit; end if;
  end loop;
  req:=gen_random_uuid();
  p:=jsonb_build_object('equipment_id',eq,'buff_timer',jsonb_build_object('instance_id',ex,'elapsed_ms',700));
  v:=public.enhance_equipment(req,r,s,ver,p);
  if not exists(select from public.game_events where request_id=req and event_type='buff_triggered' and content_id='B02')
    or not exists(select from public.game_events where request_id=req and event_type='relic_amplified' and content_id='R02')
    or not exists(select from public.game_events where request_id=req and event_type='synergy_triggered' and content_id='S01')
    then raise exception 'FAIL PASSIVE %',v->>'error_code'; end if;
  req:=gen_random_uuid();
  v:=public.enhance_equipment(req,r,s,ver+1,jsonb_set(p,'{buff_timer,elapsed_ms}','5000'));
  if not exists(select from public.game_events where request_id=req and event_type='buff_expired' and content_id='B02')
    or exists(select from public.game_events where request_id=req and event_type='buff_triggered' and content_id='B02')
    then raise exception 'FAIL EXPIRY'; end if;
  select count(*) into i from public.game_events where run_id=r;
  req:=gen_random_uuid();
  p:='{"codex":{"seen":["EQ-001"],"cover_seen":true,"last_category":"equipment"}}';
  v:=public.update_play_state(req,r,s,null,p);
  perform public.update_play_state(req,r,s,null,p);
  if v->>'success' is distinct from 'true' or i<>(select count(*) from public.game_events where run_id=r)
    then raise exception 'FAIL SEEN %',v->>'error_code'; end if;
  raise exception 'LOG_CONTENT_OK rollback';
end $test$;
