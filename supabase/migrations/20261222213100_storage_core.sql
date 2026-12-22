-- STO-01~03. 슬롯 수는 장비 스냅샷의 고정 폭과 일치해야 한다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_data)
values ('0.1.0', 'equipment', 'storage_config', '{"id":1,"slot_count":5,"store_duration":0.2,"swap_duration":0.3,
  "drag_return_duration":0.15,"drag_threshold_px":8,"is_placeholder":true}');

-- 저장 배열은 장비만 담는다. 빈칸을 채운 응답은 _equipment_snapshot에서 만든다.
create function public._storage_lock(p_user uuid) returns public.game_saves
language plpgsql set search_path = '' as $$
declare
  v_save public.game_saves := public._equipment_lock(p_user);
  v_count integer;
  v_active uuid := (v_save.equipment_state ->> 'instance_id')::uuid;
begin
  select (b.rule_data ->> 'slot_count')::integer into v_count
    from public.game_runs r join public.balance_rules b using (balance_version_id)
    where r.run_id = v_save.run_id and r.status = 'in_progress'
      and b.system_type = 'equipment' and b.content_id = 'storage_config' and b.rule_level = 0;
  if v_count is distinct from 5 or v_save.ending_phase is not null
      or v_active is null or v_save.equipment_state ? 'slot_index'
      or jsonb_typeof(v_save.inventory_state) is distinct from 'array' then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if exists (
    select 1 from jsonb_array_elements(v_save.inventory_state) e(item)
    having count(*) > v_count or count(*) <> count(distinct (item ->> 'instance_id')::uuid)
      or count(*) <> count(distinct (item ->> 'slot_index')::integer)
      or count(*) <> count(distinct (item ->> 'stored_order')::integer)
      or bool_or((item ->> 'instance_id')::uuid = v_active)
      or bool_or(jsonb_typeof(item -> 'slot_index') <> 'number' or item ->> 'slot_index' !~ '^[0-4]$'
              or jsonb_typeof(item -> 'stored_order') <> 'number' or item ->> 'stored_order' !~ '^[0-9]+$')
  ) then
    raise exception 'INVALID_GAME_STATE';
  end if;
  return v_save;
exception when invalid_text_representation or numeric_value_out_of_range then
  raise exception 'INVALID_GAME_STATE';
end $$;
revoke all on function public._storage_lock(uuid) from public, anon, authenticated;

create function public._storage_slot_id(p_save public.game_saves, p_slot integer) returns uuid
language plpgsql immutable set search_path = '' as $$
begin
  if (p_slot between 0 and 4) is not true then
    raise exception using message = 'INVALID_SLOT_INDEX', hint = 'INVALID_REQUEST';
  end if;
  return (select (item ->> 'instance_id')::uuid from jsonb_array_elements(p_save.inventory_state) e(item)
    where (item ->> 'slot_index')::integer = p_slot);
end $$;
revoke all on function public._storage_slot_id(public.game_saves, integer) from public, anon, authenticated;

create function public._storage_first_empty_slot(p_user uuid) returns integer
language plpgsql set search_path = '' as $$
declare
  v_save public.game_saves := public._storage_lock(p_user);
begin
  return (select min(i) from generate_series(0, 4) s(i) where public._storage_slot_id(v_save, i) is null);
end $$;
revoke all on function public._storage_first_empty_slot(uuid) from public, anon, authenticated;

-- 수동·자동 보관과 교체 모두 같은 자격을 확인한다. 목표 통과와 +99 자동 처리 제외는 강화 RPC가 판정한다.
create function public._storage_check_active(p_user uuid, p_active uuid) returns void
language plpgsql set search_path = '' as $$
begin
  if public._equipment_is_profitable(p_user, p_active) is not true then
    raise exception using message = 'NOT_STORABLE', hint = 'INVALID_EQUIPMENT';
  end if;
end $$;
revoke all on function public._storage_check_active(uuid, uuid) from public, anon, authenticated;

create function public._storage_store_active(p_user uuid, p_slot_index integer) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_save public.game_saves := public._storage_lock(p_user);
  v_id uuid := (v_save.equipment_state ->> 'instance_id')::uuid;
  v_events jsonb;
  v_new jsonb;
begin
  perform public._storage_check_active(p_user, v_id);
  if public._storage_slot_id(v_save, p_slot_index) is not null then
    raise exception using message = 'SLOT_OCCUPIED', hint = 'INVALID_EQUIPMENT';
  end if;
  v_events := public._buff_on_equipment_left(p_user, v_id);
  perform public._equipment_move(p_user, v_id, 'storage', p_slot_index);
  v_new := public._equipment_create(p_user, null);
  perform public._enhance_reset_combo(p_user);
  return jsonb_build_object('stored_equipment_id', v_id, 'slot_index', p_slot_index, 'is_combo_reset', true,
    'new_equipment_id', v_new #> '{active_equipment,instance_id}', 'buff_events', v_events);
end $$;
revoke all on function public._storage_store_active(uuid, integer) from public, anon, authenticated;

-- STO-06. 공개 요청은 API-01 확정 후 연결한다. 빈 도착지는 null로 확인한다.
create function public._storage_move_slot(p_user uuid, p_from integer, p_to integer, p_source uuid, p_target uuid) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_save public.game_saves := public._storage_lock(p_user);
  v_source uuid := public._storage_slot_id(v_save, p_from);
  v_target uuid := public._storage_slot_id(v_save, p_to);
begin
  if p_from = p_to then
    raise exception using message = 'SAME_SLOT', hint = 'INVALID_REQUEST';
  end if;
  if v_source is null or v_source is distinct from p_source or v_target is distinct from p_target then
    raise exception using message = 'EQUIPMENT_CHANGED', hint = 'INVALID_EQUIPMENT';
  end if;
  perform public._equipment_move(p_user, v_source, 'storage', p_to);
  return jsonb_build_object('state_changes', public._equipment_snapshot(p_user), 'result',
    jsonb_build_object('action', 'move', 'stored_equipment_id', v_source, 'slot_index', p_to, 'is_combo_reset', false));
end $$;
revoke all on function public._storage_move_slot(uuid, integer, integer, uuid, uuid) from public, anon, authenticated;
