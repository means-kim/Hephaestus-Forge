-- SAV-10. 빈 PGlite에서 CaseCheck/auth.sql → 마이그레이션 → CaseCheck/player.sql 후 실행한다.
-- 보관함이 찬 상태에서 +59 → +60 성공으로 상점까지 갱신한 뒤 동일 요청을 재전송한다.
do $test$
declare
  u uuid := auth.uid();
  s uuid := (auth.jwt()->>'session_id')::uuid;
  req uuid := gen_random_uuid();
  g public.game_saves;
  sold public.game_saves;
  backup public.save_backups;
  stats public.player_statistics;
  reply jsonb;
  payload jsonb;
  rates jsonb;
  seed integer;
  duplicate uuid;
begin
  if not exists(select from auth.users where id=u and email='case01@example.invalid') then
    raise exception 'FAIL LOCAL FIXTURE';
  end if;
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
  reply := public.start_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',gen_random_uuid()));
  if reply->>'success' is distinct from 'true' then raise exception 'FAIL START'; end if;
  for i in 0..4 loop
    update public.game_saves set current_level=20,highest_level=20,
      equipment_state=equipment_state||'{"current_level":20,"highest_level":20,"equipment_id":"EQ-005"}'
      where player_id=u returning * into strict g;
    reply := public.store_equipment(gen_random_uuid(),g.run_id,s,g.save_version,
      jsonb_build_object('equipment_id',g.equipment_state->>'instance_id','slot_index',i));
    if reply->>'success' is distinct from 'true' then raise exception 'FAIL STORE % %',i,reply->>'error_code'; end if;
  end loop;
  select * into strict g from public.game_saves where player_id=u;
  select * into strict backup from public.save_backups where player_id=u;
  duplicate := g.inventory_state#>>'{0,instance_id}';
  payload := jsonb_build_object('equipment_ids',jsonb_build_array(duplicate,duplicate));
  reply := public.sell_equipment_batch(req,g.run_id,s,g.save_version,payload);
  if reply->>'success' is distinct from 'false'
    or public.sell_equipment_batch(req,g.run_id,s,g.save_version,payload) is distinct from reply
    or (select response_data from public.processed_requests where request_id=req) is distinct from reply
    or (select x from public.game_saves x where player_id=u) is distinct from g
    or (select b from public.save_backups b where player_id=u) is distinct from backup
    then raise exception 'FAIL DUPLICATE %',reply->>'error_code'; end if;

  reply := public.update_target_level(gen_random_uuid(),g.run_id,s,g.save_version,'{"target_level":60,"is_enabled":true}');
  if reply->>'success' is distinct from 'true' then raise exception 'FAIL TARGET'; end if;
  update public.game_saves set current_level=59,highest_level=59,current_gold=100000000,
    equipment_state=equipment_state||'{"current_level":59,"highest_level":59,"equipment_id":"EQ-012"}'
    where player_id=u returning * into strict g;
  rates := public._enhance_plan(u,true)#>'{probabilities,final}';
  select n into strict seed from generate_series(1,10000) n
    where (select random() from setseed(n/10000.0)) between
      (rates->>'great_success')::numeric+0.2*(rates->>'success')::numeric and
      (rates->>'great_success')::numeric+0.8*(rates->>'success')::numeric limit 1;
  perform setseed(seed/10000.0);
  req := gen_random_uuid();
  payload := jsonb_build_object('equipment_id',g.equipment_state->>'instance_id','buff_timer',null);
  reply := public.enhance_equipment(req,g.run_id,s,g.save_version,payload);
  if reply#>>'{result,auto_action,type}' is distinct from 'sold'
    or reply#>>'{result,auto_action,sale,is_shop_refreshed}' is distinct from 'true'
    then raise exception 'FAIL AUTO % %',reply->>'error_code',reply#>>'{result,level_after}'; end if;
  select * into strict sold from public.game_saves where player_id=u;
  select * into strict stats from public.player_statistics where player_id=u;
  select * into strict backup from public.save_backups where player_id=u;
  if sold.save_version<>g.save_version+1 or backup.snapshot is distinct from to_jsonb(g)
    or sold.highest_level<>60 or sold.current_level<>0 or sold.inventory_state is distinct from g.inventory_state
    or stats.highest_level<>60 or stats.total_attempts<>1
    or sold.current_gold is distinct from g.current_gold-(reply#>>'{result,actual_cost}')::bigint
      +(reply#>>'{result,auto_action,sale,total_gold}')::bigint
    or sold.current_ether is distinct from g.current_ether+(reply#>>'{result,auto_action,sale,total_ether}')::int
    or sold.shop_state->'shop_version' is not distinct from g.shop_state->'shop_version'
    or not exists(select from public.codex_entries where player_id=u and content_id='EQ-013' and status='registered')
    then raise exception 'FAIL SETTLEMENT'; end if;
  if public.enhance_equipment(req,g.run_id,s,g.save_version,payload) is distinct from reply
    or (select x from public.game_saves x where player_id=u) is distinct from sold
    or (select x from public.player_statistics x where player_id=u) is distinct from stats
    or (select x from public.save_backups x where player_id=u) is distinct from backup
    then raise exception 'FAIL REPLAY'; end if;
  raise exception 'AUTOSALE_OK rollback';
end $test$;
