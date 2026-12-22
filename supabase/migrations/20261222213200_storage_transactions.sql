-- 보관과 교체는 _run_request의 세션·회차·버전 확인 및 재시도 처리를 공유한다.
create function public._storage_read_slot(p_payload jsonb) returns integer
language plpgsql immutable set search_path = '' as $$
begin
  if (jsonb_typeof(p_payload -> 'slot_index') = 'number' and p_payload ->> 'slot_index' ~ '^[0-4]$') is not true then
    raise exception using message = 'INVALID_SLOT_INDEX', hint = 'INVALID_REQUEST';
  end if;
  return (p_payload ->> 'slot_index')::integer;
end $$;
revoke all on function public._storage_read_slot(jsonb) from public, anon, authenticated;

-- 선판매 응답 중 장비·버프·강화 값은 보관까지 마친 시점의 값으로 교체한다.
create function public._storage_response(p_user uuid, p_result jsonb, p_sale jsonb) returns jsonb
language sql stable set search_path = '' as $$
  select jsonb_build_object('result', p_result, 'state_changes',
    coalesce(p_sale -> 'state_changes', '{}') || public._equipment_snapshot(p_user) ||
    jsonb_build_object('buffs', public._buff_snapshot(p_user), 'synergy', public._synergy_active(p_user),
      'enhance', jsonb_build_object('combo', g.current_combo, 'paused_equipment_id', g.play_state -> 'paused_equipment_id',
        'preview', public._enhance_preview(p_user))))
    from public.game_saves g where g.player_id = p_user;
$$;
revoke all on function public._storage_response(uuid, jsonb, jsonb) from public, anon, authenticated;

create function public._handle_store_equipment(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_slot integer := public._storage_read_slot(p_payload);
  v_save public.game_saves := public._storage_lock(p_player_id);
  v_id uuid := (v_save.equipment_state ->> 'instance_id')::uuid;
  v_sell uuid;
  v_sale jsonb;
  v_result jsonb;
begin
  if v_id <> (public._sell_read_ids(jsonb_build_array(p_payload -> 'equipment_id')))[1] then
    raise exception using message = 'EQUIPMENT_CHANGED', hint = 'INVALID_EQUIPMENT';
  end if;
  if p_payload ->> 'sell_equipment_id' is not null then
    v_sell := (public._sell_read_ids(jsonb_build_array(p_payload -> 'sell_equipment_id')))[1];
    if public._storage_slot_id(v_save, v_slot) is distinct from v_sell then
      raise exception using message = 'EQUIPMENT_CHANGED', hint = 'INVALID_EQUIPMENT';
    end if;
    perform public._storage_check_active(p_player_id, v_id);
    v_sale := public._sell_core(p_player_id, 'stored', array[v_sell]);
  end if;
  v_result := public._storage_store_active(p_player_id, v_slot);
  return public._storage_response(p_player_id, v_result || jsonb_build_object(
    'action', case when v_sale is null then 'store' else 'sell_and_store' end, 'sale', v_sale -> 'result'), v_sale);
end $$;
revoke all on function public._handle_store_equipment(uuid, uuid, jsonb) from public, anon, authenticated;

create function public._handle_swap_equipment(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_slot integer := public._storage_read_slot(p_payload);
  v_save public.game_saves := public._storage_lock(p_player_id);
  v_active uuid := (v_save.equipment_state ->> 'instance_id')::uuid;
  v_target uuid := public._storage_slot_id(v_save, v_slot);
  v_events jsonb;
begin
  if v_target is distinct from (public._sell_read_ids(jsonb_build_array(p_payload -> 'equipment_id')))[1] then
    raise exception using message = 'EQUIPMENT_CHANGED', hint = 'INVALID_EQUIPMENT';
  end if;
  perform public._storage_check_active(p_player_id, v_active);
  v_events := public._buff_on_equipment_left(p_player_id, v_active);
  -- 장비 함수가 점유된 목적지와 출발지를 원자적으로 맞바꾼다.
  perform public._equipment_move(p_player_id, v_active, 'storage', v_slot);
  perform public._enhance_reset_combo(p_player_id);
  return public._storage_response(p_player_id, jsonb_build_object('action', 'swap', 'stored_equipment_id', v_active,
    'slot_index', v_slot, 'new_equipment_id', null, 'is_combo_reset', true, 'buff_events', v_events), null);
end $$;
revoke all on function public._handle_swap_equipment(uuid, uuid, jsonb) from public, anon, authenticated;

create function public.store_equipment(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('store_equipment', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;
revoke all on function public.store_equipment(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.store_equipment(uuid, uuid, uuid, bigint, jsonb) to authenticated;

create function public.swap_equipment(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('swap_equipment', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;
revoke all on function public.swap_equipment(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.swap_equipment(uuid, uuid, uuid, bigint, jsonb) to authenticated;
