do $$
declare
  u uuid;
  run_key uuid := gen_random_uuid();
  a uuid;
  b uuid;
  target uuid;
  res jsonb;
  req jsonb;
  before_save public.game_saves;
  after_save public.game_saves;
  entries jsonb;
  rejected boolean;
  i integer;
begin
  -- 시너지 기록과 진행 회차가 없는 시험 프로필을 사용한다.
  select p.player_id into u from public.profiles p
    where not exists (select from public.game_saves s where s.player_id=p.player_id)
      and not exists (select from public.game_runs r where r.player_id=p.player_id and r.status='in_progress')
      and not exists (select from public.codex_entries c where c.player_id=p.player_id and c.category='synergy')
    limit 1 for update skip locked;
  if u is null then raise exception 'NEED_UNUSED_TEST_PROFILE'; end if;
  insert into public.game_versions(version_id,schema_version,description) values (run_key::text,1,'storage test');
  insert into public.game_runs(player_id,run_id,game_version_id,balance_version_id,initial_state,is_test)
    values (u,run_key,run_key::text,'0.1.0','{}',true);
  insert into public.game_saves(player_id,run_id,schema_version,game_state,current_gold,current_ether,
    current_level,highest_level,equipment_state,shop_state) values(u,run_key,1,'playing',1000,10,0,0,'{}','{}');
  perform public._equipment_create(u);
  perform public._enhance_init_run(u);

  perform public._shop_generate(u,'initial',true);
  select jsonb_agg(to_jsonb(c) order by to_jsonb(c)::text) into entries from public.codex_entries c where player_id=u and c.category<>'relic';
  if exists (select from pg_catalog.pg_proc p where p.pronamespace='public'::regnamespace
      and (left(p.proname,9)='_storage_' or p.proname in ('_handle_store_equipment','_handle_swap_equipment'))
      and (has_function_privilege('anon',p.oid,'execute') or has_function_privilege('authenticated',p.oid,'execute')))
    or (select count(*) from pg_catalog.pg_proc p where p.pronamespace='public'::regnamespace
      and p.proname in ('store_equipment','swap_equipment')
      and has_function_privilege('authenticated',p.oid,'execute') and not has_function_privilege('anon',p.oid,'execute'))<>2
    then raise exception 'GRANTS'; end if;

  a := (public._equipment_snapshot(u)#>>'{active_equipment,instance_id}')::uuid;
  foreach i in array array[0,10,100] loop
    update public.game_saves set equipment_state=equipment_state||jsonb_build_object('initial_level',least(i,10),'current_level',i),
      current_level=i,highest_level=i where player_id=u;
    begin
      perform public._storage_store_active(u,0);
      raise exception 'BAD_ELIGIBILITY %',i;
    exception when raise_exception then
      if sqlerrm<>'NOT_STORABLE' then raise; end if;
    end;
  end loop;

  update public.game_saves set current_level=99, highest_level=99,current_combo=4,
    equipment_state=equipment_state||'{"initial_level":0,"current_level":99,"highest_level":99,"used_effects":["R19"]}',
    destruction_buffs=jsonb_build_array(jsonb_build_object('buff_id','B04','instance_id',gen_random_uuid(),'level',1,
      'equipment_instance_id',a),jsonb_build_object('buff_id','B07','instance_id',gen_random_uuid(),'level',1,'equipment_instance_id',a))
    where player_id=u;
  perform public._enhance_reset_combo(u);
  res := public._handle_store_equipment(u,run_key,jsonb_build_object('slot_index',4,'equipment_id',a));
  b := (res#>>'{result,new_equipment_id}')::uuid;
  if b is null or b=a or res#>>'{state_changes,active_equipment,instance_id}' is distinct from b::text
    or res#>>'{state_changes,storage,4,instance_id}' is distinct from a::text
    or res#>'{state_changes,storage,0}' is distinct from 'null'::jsonb
    or jsonb_array_length(res#>'{result,buff_events}') is distinct from 2
    or public._storage_first_empty_slot(u) is distinct from 0 then raise exception 'STORE %',res; end if;

  update public.game_saves set equipment_state=equipment_state||'{"current_level":15,"highest_level":15}',
    current_level=15,current_combo=3 where player_id=u;
  before_save := public._storage_lock(u);
  begin
    perform public._handle_swap_equipment(u,run_key,jsonb_build_object('slot_index',4,'equipment_id',b));
    raise exception 'TARGET_NOT_CHECKED';
  exception when raise_exception then
    if sqlerrm<>'EQUIPMENT_CHANGED' then raise; end if;
  end;
  if public._storage_lock(u) is distinct from before_save then raise exception 'TARGET_CHANGED'; end if;
  res := public._handle_swap_equipment(u,run_key,jsonb_build_object('slot_index',4,'equipment_id',a));
  if res#>>'{state_changes,enhance,paused_equipment_id}' is distinct from a::text
    or res#>>'{state_changes,enhance,combo}' is distinct from '0'
    or res#>'{state_changes,active_equipment,used_effects}' is distinct from '["R19"]'::jsonb
    or res#>'{state_changes,buffs}' is distinct from '[]'::jsonb
    or res#>>'{state_changes,storage,4,instance_id}' is distinct from b::text then raise exception 'SWAP99 %',res; end if;
  res := public._handle_swap_equipment(u,run_key,jsonb_build_object('slot_index',4,'equipment_id',b));
  if res#>'{state_changes,enhance,paused_equipment_id}' is distinct from 'null'::jsonb
    then raise exception 'UNPAUSE'; end if;

  -- 중간 빈칸, 점유 슬롯 교환, 보관 순서와 콤보 보존.
  perform public._storage_store_active(u,0);
  update public.game_saves set current_combo=7 where player_id=u;
  before_save := public._storage_lock(u);
  perform public._storage_move_slot(u,0,2,b,null);
  perform public._storage_move_slot(u,4,2,a,b);
  after_save := public._storage_lock(u);
  if after_save.current_combo<>7 or after_save.equipment_state<>before_save.equipment_state
    or public._storage_slot_id(after_save,2) is distinct from a or public._storage_slot_id(after_save,4) is distinct from b
    or public._equipment_find(after_save,a)-'slot_index' <> public._equipment_find(before_save,a)-'slot_index'
    then raise exception 'MOVE'; end if;
  foreach i in array array[-1,0,2,5] loop
    rejected := false;
    begin
      perform public._storage_move_slot(u,i,2,a,a);
    exception when raise_exception then
      rejected := sqlerrm in ('SAME_SLOT','INVALID_SLOT_INDEX','EQUIPMENT_CHANGED');
    end;
    if not rejected then raise exception 'BAD_FROM %',i; end if;
  end loop;
  begin
    update public.game_saves set inventory_state=inventory_state||jsonb_build_array(inventory_state->0) where player_id=u;
    perform public._storage_lock(u);
    raise exception 'DUPLICATE_SLOT';
  exception when raise_exception then
    if sqlerrm<>'INVALID_GAME_STATE' then raise; end if;
  end;

  -- 만석과 판매 후 보관. 나머지 장비의 순서가 정수 한계이면 선판매 뒤 위치 변경에서 실패한다.
  for i in 1..3 loop
    update public.game_saves set current_level=5,equipment_state=equipment_state||'{"current_level":5,"highest_level":5}' where player_id=u;
    perform public._storage_store_active(u,public._storage_first_empty_slot(u));
  end loop;
  if public._storage_first_empty_slot(u) is not null then raise exception 'FULL'; end if;
  update public.game_saves set current_level=7,equipment_state=equipment_state||'{"current_level":7,"highest_level":7}',
    destruction_buffs=jsonb_build_array(jsonb_build_object('buff_id','B04','instance_id',gen_random_uuid(),'level',1,
      'remaining_uses',1,'equipment_instance_id',equipment_state->'instance_id')) where player_id=u;
  before_save := public._storage_lock(u);
  target := (before_save.equipment_state->>'instance_id')::uuid;
  req := jsonb_build_object('equipment_id',target,'slot_index',2);
  begin
    perform public._handle_store_equipment(u,run_key,req);
    raise exception 'OVERWRITE';
  exception when raise_exception then
    if sqlerrm<>'SLOT_OCCUPIED' then raise; end if;
  end;
  begin
    perform public._handle_store_equipment(u,run_key,req||jsonb_build_object('sell_equipment_id',b));
    raise exception 'WRONG_SALE';
  exception when raise_exception then
    if sqlerrm<>'EQUIPMENT_CHANGED' then raise; end if;
  end;
  req := req||jsonb_build_object('sell_equipment_id',a);
  begin
    update public.game_saves set inventory_state=jsonb_set(inventory_state,'{0,stored_order}','2147483647') where player_id=u;
    perform public._handle_store_equipment(u,run_key,req);
    raise exception 'NO_OVERFLOW';
  exception when numeric_value_out_of_range then
    null;
  end;
  if public._storage_lock(u) is distinct from before_save then raise exception 'ROLLBACK'; end if;
  res := public._handle_store_equipment(u,run_key,req);
  if res#>>'{result,action}' is distinct from 'sell_and_store' or res#>>'{result,sale,sale_type}' is distinct from 'stored'
    or res#>>'{state_changes,storage,2,instance_id}' is distinct from target::text
    or res#>>'{state_changes,active_equipment,instance_id}' is distinct from res#>>'{result,new_equipment_id}'
    or res#>'{state_changes,currency}' is distinct from public._currency_snapshot(u)
    or res#>'{state_changes,shop}' is distinct from public._shop_snapshot(u)
    then raise exception 'SALE %',res; end if;
  if entries is distinct from (select jsonb_agg(to_jsonb(c) order by to_jsonb(c)::text) from public.codex_entries c where player_id=u and c.category<>'relic')
    then raise exception 'CODEX_CHANGED'; end if;
  raise exception 'STORAGE_OK rollback';
end $$;
