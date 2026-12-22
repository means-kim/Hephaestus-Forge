do $$
declare
  u uuid;
  run_key uuid := gen_random_uuid();
  st jsonb;
  res jsonb;
  req jsonb;
  before_state jsonb;
  held text;
  sample record;
begin
  -- 시너지 기록과 진행 회차가 없는 시험 프로필을 사용한다.
  select p.player_id into u from public.profiles p
    where not exists (select from public.game_saves s where s.player_id=p.player_id)
      and not exists (select from public.game_runs r where r.player_id=p.player_id and r.status='in_progress')
      and not exists (select from public.codex_entries c where c.player_id=p.player_id and c.category='synergy')
    limit 1 for update skip locked;
  if u is null then raise exception 'NEED_UNUSED_TEST_PROFILE'; end if;
  insert into public.game_versions(version_id,schema_version,description) values (run_key::text,1,'shop test');
  insert into public.game_runs(player_id,run_id,game_version_id,balance_version_id,initial_state,is_test)
    values (u,run_key,run_key::text,'0.1.0','{}',true);
  insert into public.game_saves(player_id,run_id,schema_version,game_state,current_gold,current_ether,
    current_level,highest_level,equipment_state,shop_state) values(u,run_key,1,'playing',1000,10,0,0,'{}','{}');
  perform public._equipment_create(u);
  perform public._enhance_init_run(u);

  if exists (select from pg_catalog.pg_proc p where p.pronamespace='public'::regnamespace
      and (left(p.proname,6)='_shop_' or p.proname in ('_handle_purchase_relic','_handle_toggle_shop_lock','_handle_refresh_shop'))
      and (has_function_privilege('anon',p.oid,'execute') or has_function_privilege('authenticated',p.oid,'execute')))
    or (select count(*) from pg_catalog.pg_proc p where p.pronamespace='public'::regnamespace
      and p.proname in ('purchase_relic','refresh_shop','toggle_shop_lock')
      and has_function_privilege('authenticated',p.oid,'execute') and not has_function_privilege('anon',p.oid,'execute'))<>3
    then raise exception 'GRANTS'; end if;

  for sample in select * from (values (0,14,70,25,5),(15,29,65,28,7),(30,49,55,35,10),
      (50,74,45,40,15),(75,98,35,40,25),(99,99,30,40,30)) t(lo,hi,c,r,l)
  loop
    for i in sample.lo..sample.hi loop
      update public.game_saves set highest_level=i where player_id=u;
      if public._shop_weights(public._shop_rules(u,'shop_probability_table'),0,0) is distinct from
        jsonb_build_object('common',sample.c,'rare',sample.r,'legendary',sample.l) then raise exception 'LEVEL %',i; end if;
    end loop;
  end loop;
  if public._shop_weights(public._shop_rules(u,'shop_probability_table'),0.10,0.05)
    is distinct from '{"common":15,"rare":50,"legendary":35}'::jsonb then raise exception 'BONUS'; end if;
  if public._shop_draw('[{"grade":"rare"}]','{"common":70,"rare":25,"legendary":5}')->>'grade'
    is distinct from 'rare' then raise exception 'REDISTRIBUTION'; end if;
  if public._shop_unlocked_ids('[{"is_locked":false,"relic_id":"R04","is_purchased":true},
      {"is_locked":true,"relic_id":"R01"},{"is_locked":false,"relic_id":"R02"}]')
    is distinct from array['R02','R04'] then raise exception 'SET'; end if;

  res := public._shop_generate(u,'initial',true);
  st := public._shop_snapshot(u);
  if not st @> '{"has_new":false,"shop_version":1,"purchase_count":0,"refresh_count":0,"spent_ether":0}'
    or jsonb_array_length(st->'slots')<>3 or not exists (select from public._relic_rules(u,'relics') r
      join jsonb_array_elements(st->'slots') x on x->>'relic_id'=r->>'relic_id' where r->>'grade'='common')
    then raise exception 'INITIAL'; end if;
  for i in 0..1 loop
    req := (st->'slots'->i) || '{"shop_version":1}'::jsonb;
    res := public._handle_toggle_shop_lock(u,run_key,req);
  end loop;
  held := req->>'relic_id';
  res := public._shop_auto_refresh(u,true);
  st := public._shop_snapshot(u);
  if st#>>'{slots,1,relic_id}' is distinct from held or not st @> '{"shop_version":2,"has_new":true,"refresh_count":0,
      "slots":[{"slot_index":1,"is_locked":true,"is_new_slot":false}]}'
    or (res->>'new_legendary_count')::int>2 or not exists (select from public._relic_rules(u,'relics') r
      join jsonb_array_elements(st->'slots') x on x->>'relic_id'=r->>'relic_id' where r->>'grade'='common')
    then raise exception 'AUTO'; end if;
  perform public._shop_mark_seen(u,run_key,1);
  if not public._shop_snapshot(u) @> '{"has_new":true}' then raise exception 'STALE_SEEN'; end if;
  perform public._shop_mark_seen(u,run_key,2);
  perform public._shop_mark_seen(u,run_key,2);
  if not public._shop_snapshot(u) @> '{"has_new":false}' then raise exception 'SEEN'; end if;

  update public.game_saves set shop_state=shop_state || '{"free_refresh_remaining":1,"free_refresh_granted_max":1}'::jsonb
    where player_id=u;
  begin
    perform public._handle_refresh_shop(u,run_key,'{"shop_version":1}');
    raise exception 'STALE_ACCEPTED';
  exception when raise_exception then if sqlerrm<>'SHOP_CHANGED' then raise; end if; end;
  res := public._handle_refresh_shop(u,run_key,'{"shop_version":2}');
  if not res @> '{"state_changes":{"currency":{"ether":10},"shop":{"free_refresh_remaining":0,"refresh_count":1}}}'
    then raise exception 'FREE'; end if;
  res := public._handle_refresh_shop(u,run_key,'{"shop_version":3}');
  if not res @> '{"state_changes":{"currency":{"ether":9},"shop":{"shop_version":4,"spent_ether":1,"refresh_count":2}}}'
    or res#>>'{state_changes,shop,slots,1,relic_id}' is distinct from held then raise exception 'PAID'; end if;

  -- 시험용 비활성 버전에 유물을 한 종류만 넣어 후보 부족을 재현한다.
  insert into public.balance_versions(balance_version_id,change_reason) values(run_key::text,'shop rollback test');
  insert into public.balance_rules(balance_version_id,system_type,content_id,rule_level,rule_data)
    select run_key::text,system_type,content_id,rule_level,rule_data from public.balance_rules
      where balance_version_id='0.1.0' and (system_type='shop' or (system_type='relic' and content_id='relics' and rule_level=1));
  update public.game_runs set balance_version_id=run_key::text where run_id=run_key;
  select to_jsonb(s) into before_state from public.game_saves s where player_id=u;
  begin
    perform public._handle_refresh_shop(u,run_key,'{"shop_version":4}');
    raise exception 'SHORT_POOL_ACCEPTED';
  exception when raise_exception then if sqlerrm<>'SHOP_GENERATION_FAILED' then raise; end if; end;
  if before_state is distinct from (select to_jsonb(s) from public.game_saves s where player_id=u)
    then raise exception 'SHORT_POOL_CHANGED'; end if;
  update public.game_runs set balance_version_id='0.1.0' where run_id=run_key;

  select shop_state into st from public.game_saves where player_id=u;
  st := st || '{"products":[
    {"slot_index":0,"relic_id":"R01","is_locked":true,"is_purchased":false},
    {"slot_index":1,"relic_id":"R07","is_locked":false,"is_purchased":false},
    {"slot_index":2,"relic_id":"R19","is_locked":false,"is_purchased":false}]}'::jsonb;
  perform public._shop_store(u,st);
  begin
    perform public._shop_store(u,jsonb_set(st,'{products,1,is_locked}','true'));
    raise exception 'TWO_LOCKS';
  exception when raise_exception then if sqlerrm<>'INVALID_GAME_STATE' then raise; end if; end;
  begin
    perform public._shop_store(u,jsonb_set(st,'{products,1,slot_index}','0'));
    raise exception 'DUPLICATE_INDEX';
  exception when raise_exception then if sqlerrm<>'INVALID_GAME_STATE' then raise; end if; end;
  req := '{"shop_version":4,"slot_index":0,"relic_id":"R01","price":0}';
  res := public._handle_purchase_relic(u,run_key,req);
  if not res @> '{"result":{"relic_slot":0,"price":1},"state_changes":{"currency":{"ether":8},
      "shop":{"purchase_count":1,"spent_ether":2,"slots":[{"slot_index":0,"relic_id":"R01","is_locked":false,"is_purchased":true}]}}}'
    then raise exception 'NORMAL'; end if;
  begin
    perform public._handle_toggle_shop_lock(u,run_key,req);
    raise exception 'PURCHASED_LOCK';
  exception when raise_exception then if sqlerrm<>'CANNOT_LOCK_PURCHASED' then raise; end if; end;
  begin
    perform public._handle_purchase_relic(u,run_key,req);
    raise exception 'DUPLICATE_PURCHASE';
  exception when raise_exception then if sqlerrm<>'ALREADY_PURCHASED' then raise; end if; end;
  begin
    perform public._handle_purchase_relic(u,run_key,'{"shop_version":4,"slot_index":2,"relic_id":"R19","replace_relic_slot":0}');
    raise exception 'INSUFFICIENT_ACCEPTED';
  exception when raise_exception then if sqlerrm<>'INSUFFICIENT_ETHER' then raise; end if; end;
  req := '{"shop_version":4,"slot_index":1,"relic_id":"R07","replace_relic_slot":2}';
  perform public._relic_equip(u,'R06',1,1);
  perform public._relic_equip(u,'R17',2,8);
  begin
    perform public._handle_purchase_relic(u,run_key,req);
    raise exception 'EARLY_REPLACE';
  exception when raise_exception then if sqlerrm<>'REPLACE_NOT_ALLOWED' then raise; end if; end;
  perform public._relic_equip(u,'R02',3,1);
  perform public._relic_equip(u,'R03',4,1);
  update public.game_saves set current_ether=10 where player_id=u;
  select shop_state into st from public.game_saves where player_id=u;

  -- 시험 회차의 마지막 상품을 손상시켜 장착과 시너지 기록 후 저장 실패를 유도한다.
  update public.game_saves set shop_state=jsonb_set(st,'{products,2,slot_index}','1') where player_id=u;
  select jsonb_build_array(to_jsonb(s),r.run_statistics,public._currency_snapshot(u))
    into before_state from public.game_saves s join public.game_runs r using(run_id) where s.player_id=u;
  begin
    perform public._handle_purchase_relic(u,run_key,req);
    raise exception 'BAD_STATE_ACCEPTED';
  exception when raise_exception then if sqlerrm<>'INVALID_GAME_STATE' then raise; end if; end;
  if before_state is distinct from (select jsonb_build_array(to_jsonb(s),r.run_statistics,public._currency_snapshot(u))
      from public.game_saves s join public.game_runs r using(run_id) where s.player_id=u)
    or exists (select from public.codex_entries where player_id=u and content_id='S01' and status='registered')
    then raise exception 'PARTIAL_PURCHASE'; end if;
  perform public._shop_store(u,st);
  update public.game_saves set current_ether=999 where player_id=u;
  res := public._handle_purchase_relic(u,run_key,req);
  if not res @> '{"result":{"replaced_relic_id":"R17","relic_slot":2,"refund":4,"price":1,"ether_overflow":3,
      "synergy":{"activated":[{"synergy_id":"S01","tier":"first_completion"}]}},
      "state_changes":{"currency":{"ether":999},"shop":{"purchase_count":2,"spent_ether":2},
      "relics":[{"slot_index":2,"relic_id":"R07"}],"synergy":{"active_ids":["S01"]}}}'
    or jsonb_typeof(res#>'{state_changes,buffs}') is distinct from 'array'
    or jsonb_typeof(res#>'{state_changes,enhance,preview}') is distinct from 'object'
    then raise exception 'REPLACE %',res->'result'; end if;
  res := public._shop_auto_refresh(u,false);
  if res->'slots' @> '[{"is_purchased":true}]' or exists (select from jsonb_array_elements(res->'slots') x
      where x->>'relic_id' in ('R01','R06','R07','R02','R03')) then raise exception 'OWNED'; end if;

  -- S01 해제 뒤에도 미소모 효과와 버프 표시가 유지되어야 한다.
  update public.game_saves set pending_effects='[{"effect_id":"SB01","owner_type":"player","remaining_uses":1,
    "effect_type":"next_great_success_bonus","source_synergy_id":"S02","value":0.2,"acquired_order":1}]' where player_id=u;
  req := (res#>'{slots,0}') || '{"shop_version":5,"replace_relic_slot":0}'::jsonb;
  res := public._handle_purchase_relic(u,run_key,req);
  if not res @> '{"result":{"synergy":{"deactivated":["S01"]}},"state_changes":{"buffs":[{"source_id":"SB01"}]}}'
    or not public._synergy_active(u) @> '{"pending":[{"effect_id":"SB01","remaining_uses":1}]}'
    then raise exception 'PENDING_LOST'; end if;
  raise exception 'SHOP_OK rollback';
end $$;
