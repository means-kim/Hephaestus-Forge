do $$
declare
  u uuid;
  run uuid := gen_random_uuid();
  answer jsonb;
  snap jsonb;
  src text;
  protection jsonb;
  paid jsonb := '{"result":"great_success","paid_gold":100}';
  rejected boolean := false;
  first_id uuid := gen_random_uuid();
  second_id uuid := gen_random_uuid();
  first_item jsonb;
  second_item jsonb;
begin
  -- 진행 중인 회차와 저장이 없는 기존 시험 프로필 한 건만 사용한다.
  select p.player_id into u from public.profiles p
    where not exists (select from public.game_saves s where s.player_id = p.player_id)
      and not exists (select from public.game_runs r where r.player_id = p.player_id and r.status = 'in_progress')
    limit 1 for update skip locked;
  if u is null then raise exception 'NEED_UNUSED_TEST_PROFILE'; end if;
  insert into public.game_versions(version_id,schema_version,description) values (run::text,1,'relic test');
  insert into public.game_runs(player_id,run_id,game_version_id,balance_version_id,initial_state,is_test)
    values (u,run,run::text,'0.1.0','{}',true);
  insert into public.game_saves(player_id,run_id,schema_version,game_state,current_gold,current_ether,
    current_level,highest_level,equipment_state,shop_state) values(u,run,1,'playing',1000,10,50,50,'{}','{}');

  if (select count(*) from public._relic_rules(u,'relics')) <> 20
    or (select count(*) from public._relic_rules(u,'relic_effects')) <> 26 then raise exception 'catalog'; end if;
  if has_function_privilege('authenticated','public._relic_store(uuid,jsonb)','execute')
    or has_function_privilege('anon','public.move_relic(uuid,uuid,uuid,bigint,jsonb)','execute')
    or not has_function_privilege('authenticated','public.move_relic(uuid,uuid,uuid,bigint,jsonb)','execute')
    then raise exception 'grants'; end if;

  perform public._relic_equip(u,'R11',null,4);
  perform public._relic_equip(u,'R15',1,4);
  perform public._relic_equip(u,'R12',2,4);
  perform public._relic_equip(u,'R19',4,10);
  begin
    perform public._relic_equip(u,'R11',3,4);
  exception when sqlstate 'P0001' then rejected := sqlerrm = 'INVALID_RELIC';
  end;
  if not rejected then raise exception 'duplicate'; end if;
  foreach src in array array['{"from_slot":0,"to_slot":5}','{"from_slot":1,"to_slot":1}',
      '{"from_slot":0,"to_slot":"1"}','{"from_slot":3,"to_slot":1}'] loop
    rejected := false;
    begin
      perform public._handle_move_relic(u,run,src::jsonb);
    exception when sqlstate 'P0001' then rejected := sqlerrm in ('INVALID_REQUEST','INVALID_RELIC');
    end;
    if not rejected then raise exception 'accepted %',src; end if;
  end loop;
  snap := public._relic_snapshot(u);
  if not snap @> '[{"slot_index":0,"max_uses":9},{"relic_id":"R12","interval":2}]' then
    raise exception 'amplification %',snap;
  end if;
  protection := public._relic_protect(u,'break',gen_random_uuid(),99,true);
  if protection->>'relic_id' is distinct from 'R11' then raise exception 'final protection'; end if;
  for i in 1..6 loop
    perform public._relic_after_action(u,'enhance',jsonb_build_object('is_final',true,'protection',protection));
  end loop;
  answer := public._handle_move_relic(u,run,'{"from_slot":1,"to_slot":3}');
  if not answer @> '{"result":{"is_swapped":false},"state_changes":{"relics":[{"relic_id":"R11","consumed_uses":6,"max_uses":5},{"relic_id":"R19","interval":6,"max_charges":2,"current_charges":1}]}}'
    or public._relic_refund_amount(u,0) <> 0 then raise exception 'move %',answer; end if;
  if not public._relic_modifiers(u,'enhance') @> '{"cost_increases":[0.7875]}' then raise exception 'contract'; end if;
  perform public._relic_after_action(u,'enhance',paid);
  foreach src in array array['final_enhance','SB02'] loop
    perform public._relic_after_action(u,'enhance',jsonb_build_object('is_final',src='final_enhance','free_source',src,'paid_gold',0));
  end loop;
  perform public._relic_equip(u,'R08',1,1);
  for i in 1..3 loop
    answer := public._relic_after_action(u,'enhance','{"free_source":"R08","paid_gold":0}');
  end loop;
  if not answer @> '{"removed":[{"relic_id":"R08"}]}' or not public._relic_snapshot(u)
    @> '[{"relic_id":"R12","trigger_progress":1,"free_stock":0}]' then raise exception 'free sources'; end if;
  perform public._relic_after_action(u,'enhance',paid);
  perform public._relic_after_action(u,'enhance','{"free_source":"R12","paid_gold":0}');
  if not public._relic_snapshot(u) @> '[{"relic_id":"R12","trigger_progress":0,"free_stock":1,"free_stock_order":1}]'
    then raise exception 'stock'; end if;
  perform public._handle_move_relic(u,run,'{"from_slot":3,"to_slot":1}');
  for i in 1..3 loop
    answer := public._relic_after_action(u,'enhance',jsonb_build_object('is_final',true,'protection',protection));
  end loop;
  if not answer @> '{"removed":[{"relic_id":"R11"}]}' then raise exception 'last shield'; end if;

  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R18',0,8);
  perform public._relic_equip(u,'R11',1,4);
  protection := public._relic_protect(u,'break',gen_random_uuid(),50,false);
  if protection->>'relic_id' is distinct from 'R18' then raise exception 'priority'; end if;
  perform public._relic_after_action(u,'enhance',jsonb_build_object('protection',protection,'preserve_protection',true));
  for i in 1..4 loop perform public._relic_after_action(u,'enhance',paid); end loop;
  if not public._relic_snapshot(u) @> '[{"relic_id":"R18","current_charges":3,"trigger_progress":0}]'
    then raise exception 'preserve/charge'; end if;
  answer := public._handle_move_relic(u,run,'{"from_slot":0,"to_slot":1}');
  if not answer @> '{"result":{"is_swapped":true}}' then raise exception 'swap'; end if;

  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R15',1,4);
  perform public._relic_equip(u,'R16',0,4);
  perform public._relic_equip(u,'R18',2,8);
  if not public._relic_protect(u,'drop',gen_random_uuid(),50,false) @> '{"protected":true,"type":"drop_nullify"}'
    or not public._relic_snapshot(u) @> '[{"relic_id":"R18","current_charges":4,"max_charges":5}]'
    then raise exception 'drop protection or initial charge'; end if;
  perform public._handle_move_relic(u,run,'{"from_slot":1,"to_slot":4}');
  perform public._handle_move_relic(u,run,'{"from_slot":4,"to_slot":1}');
  if not public._relic_snapshot(u) @> '[{"relic_id":"R18","current_charges":3,"max_charges":5}]'
    then raise exception 'clamp'; end if;
  perform public._relic_remove(u,2,'replace');
  perform public._relic_equip(u,'R01',2,1);
  perform public._relic_equip(u,'R05',3,1);
  perform public._relic_equip(u,'R06',4,1);
  if not public._relic_modifiers(u,'enhance') @> '{"success_add":0.0875,"slip_reductions":[0.25],"great_fail_reductions":[0.25],"break_reductions":[0.25]}'
    then raise exception 'relative rates'; end if;
  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R07',0,1);
  perform public._relic_equip(u,'R14',1,4);
  perform public._relic_equip(u,'R17',2,8);
  perform public._relic_equip(u,'R15',3,4);
  perform public._relic_equip(u,'R20',4,8);
  perform public._relic_after_action(u,'enhance','{"result":"slip","drop_prevented":true}');
  perform public._relic_after_action(u,'enhance','{"result":"destroy","is_real_break":true}');
  if not public._relic_snapshot(u) @> '[{"relic_id":"R07","growth_count":0},{"relic_id":"R14","growth_count":1}]'
    then raise exception 'growth'; end if;
  answer := public._relic_modifiers(u,'enhance',20);
  if not answer @> '{"great_success_add":0.905,"break_add":0.13125,"additional_level":29}'
    then raise exception 'combo %',answer; end if;
  if not public._relic_modifiers(u,'final_enhance',20) @> '{"great_success_add":0,"break_add":0,"additional_level":0}'
    then raise exception 'final'; end if;

  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R03',0,1);
  perform public._relic_equip(u,'R09',1,1);
  perform public._relic_equip(u,'R15',2,4);
  perform public._relic_equip(u,'R13',3,4);
  answer := public._relic_modifiers(u,'sell');
  if not answer @> '{"sale_bonuses":[0.25,1.3125],"extra_chances":[{"chance":0.35,"amount":0.875}],"extra_ether":4}'
    then raise exception 'sale %',answer; end if;

  -- REL-04·15: EditMode의 교체 미리보기와 같은 배치에서 성장 손실과 반환 기준을 대조한다.
  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R07',0,1);
  perform public._relic_equip(u,'R15',1,4);
  perform public._relic_equip(u,'R11',2,4);
  for i in 1..14 loop
    perform public._relic_after_action(u,'enhance','{"result":"failure","paid_gold":100}');
  end loop;
  protection := public._relic_protect(u,'break',gen_random_uuid(),50,false);
  for i in 1..2 loop
    perform public._relic_after_action(u,'enhance',jsonb_build_object('protection',protection));
  end loop;
  snap := public._relic_snapshot(u);
  if not public._relic_modifiers(u,'enhance') @> '{"success_add":0.035}'
    or public._relic_refund_amount(u,0) <> 0 or public._relic_refund_amount(u,2) <> 1
    or public._relic_refund_amount(u,4) <> 0 or snap is distinct from public._relic_snapshot(u)
    then raise exception 'preview %',snap; end if;
  answer := public._relic_remove(u,0,'replace');
  perform public._relic_equip(u,'R01',0,1);
  if not answer @> '{"relic_id":"R07","growth_count":14}'
    or not public._relic_snapshot(u) @> '[{"relic_id":"R01","growth_count":0}]'
    or not public._relic_modifiers(u,'enhance') @> '{"success_add":0.0875}'
    then raise exception 'growth replacement %',answer; end if;

  -- 시험 구매가 7, 누적 3회. 증폭 최대 9 대신 기본 최대 5를 쓰면 반환액은 1이다.
  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R12',0,4);
  perform public._relic_equip(u,'R15',1,4);
  perform public._relic_equip(u,'R11',2,7);
  for i in 1..3 loop
    protection := public._relic_protect(u,'break',gen_random_uuid(),50,false);
    perform public._relic_after_action(u,'enhance',jsonb_build_object('protection',protection));
  end loop;
  for i in 1..3 loop perform public._relic_after_action(u,'enhance',paid); end loop;
  if public._relic_refund_amount(u,2) <> 1 or public._relic_refund_amount(u,0) <> 2
    then raise exception 'paid price refund'; end if;
  answer := public._relic_remove(u,0,'replace');
  perform public._relic_equip(u,'R04',0,1);
  if not answer @> '{"relic_id":"R12","free_stock":2,"trigger_progress":1}'
    or not public._relic_snapshot(u) @> '[{"relic_id":"R04","free_stock":0,"free_stock_order":null,"trigger_progress":0}]'
    or not public._relic_modifiers(u,'enhance') @> '{"great_success_add":0.0525}'
    then raise exception 'stock replacement %',answer; end if;
  perform public._relic_reset_run(u);
  perform public._relic_equip(u,'R02',0,1);
  perform public._relic_equip(u,'R19',1,10);
  perform public._relic_equip(u,'R15',2,4);
  perform public._relic_equip(u,'R10',3,4);
  if not public._relic_modifiers(u,'enhance') @> '{"cost_reductions":[0.15],"cost_increases":[0.7875],"additional_level":9}'
    or not public._relic_modifiers(u,'equipment_create') @> '{"initial_level_bonus":0}'
    then raise exception 'costs and level'; end if;

  -- v3: 장비별 계약, 충전, 교체와 보관. 표시 이력과 다른 효과는 그대로 둔다.
  perform public._relic_reset_run(u);
  first_item := jsonb_build_object('instance_id',first_id,'equipment_id','EQ-011',
    'initial_level',0,'current_level',50,'highest_level',50,'created_at',now(),'updated_at',now(),
    'evolution_history','[]'::jsonb,'special_attempt_history','[]'::jsonb,
    'protection_history','["R11"]'::jsonb,'used_effects','["other"]'::jsonb);
  second_item := first_item || jsonb_build_object('instance_id',second_id,'used_effects','[]'::jsonb);
  update public.game_saves set equipment_state=first_item where player_id=u;
  perform public._relic_equip(u,'R19',0,10);
  snap := public._relic_snapshot(u);
  protection := public._relic_protect(u,'break',first_id,50,false);
  if not snap @> '[{"relic_id":"R19","current_charges":1,"max_charges":1,"interval":10}]'
    or not protection @> '{"protected":true,"relic_id":"R19","type":"replace_drop","drop_level":10}'
    or not public._relic_protect(u,'break',first_id,1,false) @> '{"drop_level":1}'
    or not public._relic_protect(u,'break',first_id,99,true) @> '{"protected":false}'
    or not public._relic_protect(u,'break',first_id,99,false) @> '{"protected":false}'
    or not public._relic_protect(u,'break',second_id,50,false) @> '{"protected":false}'
    or not public._relic_protect(u,'drop',first_id,50,false) @> '{"protected":false}'
    or snap is distinct from public._relic_snapshot(u)
    or first_item is distinct from (select equipment_state from public.game_saves where player_id=u)
    then raise exception 'contract preview %',protection; end if;

  rejected := false;
  begin
    perform public._relic_after_action(u,'enhance',jsonb_build_object('equipment_id',second_id,'protection',protection));
  exception when sqlstate 'P0001' then rejected := sqlerrm = 'INVALID_EQUIPMENT';
  end;
  if not rejected or snap is distinct from public._relic_snapshot(u) then raise exception 'wrong equipment'; end if;
  answer := public._relic_after_action(u,'enhance',jsonb_build_object('equipment_id',first_id,
    'result','destroy','is_real_break',false,'preserve_protection',true,'protection',protection));
  if not answer @> '{"events":[{"relic_id":"R19","type":"protect"},{"relic_id":"R19","type":"consume"}],
       "changed":[{"relic_id":"R19","current_charges":0,"trigger_progress":1}]}'
    or (select equipment_state from public.game_saves where player_id=u)
      is distinct from (first_item || '{"used_effects":["other","R19"]}'::jsonb)
    then raise exception 'contract settlement %',answer; end if;
  perform public._relic_after_action(u,'enhance','{"is_final":true}');
  for i in 1..8 loop perform public._relic_after_action(u,'enhance',paid); end loop;
  if not public._relic_snapshot(u) @> '[{"relic_id":"R19","current_charges":0,"trigger_progress":9}]'
    then raise exception 'contract final progress'; end if;
  perform public._relic_after_action(u,'enhance',paid);
  if not public._relic_snapshot(u) @> '[{"relic_id":"R19","current_charges":1,"trigger_progress":0}]'
    or not public._relic_protect(u,'break',first_id,50,false) @> '{"protected":false}'
    then raise exception 'contract recharge'; end if;

  perform public._relic_remove(u,0,'replace');
  perform public._relic_equip(u,'R15',1,4);
  perform public._relic_equip(u,'R19',0,10);
  perform public._relic_equip(u,'R11',2,4);
  snap := public._relic_snapshot(u);
  if not snap @> '[{"relic_id":"R19","current_charges":2,"max_charges":2,"interval":6}]'
    or not public._relic_protect(u,'break',first_id,50,false) @> '{"relic_id":"R11"}'
    then raise exception 'contract repurchase'; end if;
  rejected := false;
  begin
    perform public._relic_after_action(u,'enhance',jsonb_build_object('equipment_id',first_id,'protection',protection));
  exception when sqlstate 'P0001' then rejected := sqlerrm = 'INVALID_EQUIPMENT';
  end;
  if not rejected or snap is distinct from public._relic_snapshot(u) then raise exception 'contract replay'; end if;

  update public.game_saves set inventory_state=jsonb_build_array(equipment_state || '{"slot_index":0,"stored_order":1}'::jsonb),
    equipment_state=second_item where player_id=u;
  protection := public._relic_protect(u,'break',second_id,50,false);
  if not protection @> '{"relic_id":"R19","drop_level":10,"type":"replace_drop"}'
    or not public._relic_protect(u,'break',second_id,99,true) @> '{"relic_id":"R11"}'
    then raise exception 'amplified contract %',protection; end if;
  perform public._relic_after_action(u,'enhance',jsonb_build_object('equipment_id',second_id,'protection',protection));
  update public.game_saves set equipment_state=(inventory_state->0) - 'slot_index' - 'stored_order',
    inventory_state=jsonb_build_array(equipment_state || '{"slot_index":0,"stored_order":2}'::jsonb) where player_id=u;
  if not public._relic_protect(u,'break',first_id,50,false) @> '{"relic_id":"R11"}'
    or not public._relic_snapshot(u) @> '[{"relic_id":"R19","current_charges":1}]'
    or not (select inventory_state @> '[{"used_effects":["R19"]}]' from public.game_saves where player_id=u)
    then raise exception 'contract storage'; end if;
  set constraints public.check_equipment immediate;
  if (select save_version from public.game_saves where player_id=u) <> 1 then raise exception 'version'; end if;
  raise exception 'RELIC_OK rollback (v3)';
end $$;
