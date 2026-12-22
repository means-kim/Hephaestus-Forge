-- SEL-04~10: 판매 거래
--
--   sell_equipment {"equipment_id"}: 활성 또는 보관 장비 한 개
--   sell_equipment_batch {"equipment_ids": [...]}: 보관 장비 1~5개
--   _sell_core(p_user, 'active' | 'stored' | 'bulk' | 'auto', 장비 ID 배열): {"result", "state_changes"}를 돌려준다.
--     'auto'는 강화 RPC, 'stored'는 판매 후 보관도 부른다. 호출한 기능이 그 뒤에 상태를 더 바꾸면 스냅샷을 다시 만들어 합친다.
-- 회생 판정, 도감 발견, sale_logs는 해당 기능을 만들 때 더한다.

-- 정상 판매 장비의 가격을 정한다. 저장은 바꾸지 않는다.
--   p_items: [{equipment_id, level, base_price, base_ether}], p_modifiers: _relic_modifiers(..., 'sell')의 결과
--   consumable_sales의 원소는 {relic_id, value, remaining_uses}다. 현재 해당하는 유물은 없다.
create function public._sell_prices(p_items jsonb, p_modifiers jsonb, p_max_multiplier numeric) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_consumables jsonb := p_modifiers -> 'consumable_sales';
  v_common numeric := 1;
  v_bonus numeric;
  v_extra numeric;
  v_used jsonb;
  v_sold jsonb := '[]';
  v_value numeric;
  v_chance jsonb;
  v_item record;
begin
  for v_value in select e.value::numeric from jsonb_array_elements_text(p_modifiers -> 'sale_bonuses') e loop
    v_common := v_common * (1 + v_value);
  end loop;

  -- 소모성과 확률형을 뺀 배율은 모든 장비가 같으므로 기본 판매가 순서가 곧 가격 순서다.
  for v_item in select i.equipment_id, i.level, i.base_price, i.base_ether
      from jsonb_to_recordset(p_items) i (equipment_id uuid, level integer, base_price bigint, base_ether integer)
      order by i.base_price desc, i.level desc, i.equipment_id loop
    v_bonus := v_common;
    for v_value in select (c.item ->> 'value')::numeric from jsonb_array_elements(v_consumables) c (item)
        where (c.item ->> 'remaining_uses')::integer > 0 loop
      v_bonus := v_bonus * (1 + v_value);
    end loop;
    select coalesce(jsonb_agg(c.item -> 'relic_id') filter (where (c.item ->> 'remaining_uses')::integer > 0), '[]'),
        coalesce(jsonb_agg(c.item || jsonb_build_object('remaining_uses', greatest(0, (c.item ->> 'remaining_uses')::integer - 1))), '[]')
      into v_used, v_consumables from jsonb_array_elements(v_consumables) c (item);
    v_bonus := least(p_max_multiplier, v_bonus);

    v_extra := 1;
    for v_chance in select e.item from jsonb_array_elements(p_modifiers -> 'extra_chances') e (item) loop
      if random() < (v_chance ->> 'chance')::numeric then
        v_extra := v_extra * (1 + (v_chance ->> 'amount')::numeric);
      end if;
    end loop;

    v_sold := v_sold || jsonb_build_object('equipment_id', v_item.equipment_id, 'level', v_item.level, 'kind', 'normal',
      'base_price', v_item.base_price, 'bonus_multiplier', v_bonus, 'extra_triggered', v_extra > 1,
      'gold', round(v_item.base_price * v_bonus * v_extra)::bigint,
      'ether', case when v_item.base_ether > 0 then v_item.base_ether + (p_modifiers ->> 'extra_ether')::integer else 0 end,
      'consumed_relic_ids', v_used);
  end loop;
  return v_sold;
end $$;

-- 대상을 검사한다. 하나라도 문제가 있으면 전부 거절한다.
create function public._sell_check(p_save public.game_saves, p_config jsonb, p_sale_type text, p_equipment_ids uuid[]) returns void
language plpgsql set search_path = '' as $$
declare
  v_count integer := coalesce(cardinality(p_equipment_ids), 0);
  v_equipment jsonb;
  v_level integer;
  v_id uuid;
begin
  if p_save.ending_phase is not null then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if (p_sale_type in ('active', 'stored', 'bulk', 'auto')) is not true then
    raise exception using message = 'INVALID_SALE_TYPE', hint = 'INVALID_REQUEST';
  end if;
  if v_count = 0 then
    raise exception using message = 'EMPTY_SELECTION', hint = 'INVALID_REQUEST';
  end if;
  if v_count > (case p_sale_type when 'bulk' then (p_config ->> 'max_bulk_sale_count')::integer else 1 end) then
    raise exception using message = 'BULK_LIMIT_EXCEEDED', hint = 'INVALID_REQUEST';
  end if;
  if v_count <> (select count(distinct i.id) from unnest(p_equipment_ids) i (id)) then
    raise exception using message = 'DUPLICATE_EQUIPMENT', hint = 'INVALID_REQUEST';
  end if;

  foreach v_id in array p_equipment_ids loop
    v_equipment := public._equipment_find(p_save, v_id);
    v_level := (v_equipment ->> 'current_level')::integer;
    if v_level > (p_config ->> 'max_sell_level')::integer then
      raise exception using message = 'LEVEL_NOT_SELLABLE', hint = 'INVALID_EQUIPMENT';
    end if;
    if (v_equipment ? 'slot_index') <> (p_sale_type in ('stored', 'bulk')) then
      raise exception using message = 'INVALID_EQUIPMENT_LOCATION', hint = 'INVALID_EQUIPMENT';
    end if;
    -- 99강은 직접 고른 한 개만 팔 수 있다.
    if p_sale_type in ('bulk', 'auto') and v_level >= (p_config ->> 'special_confirm_level')::integer then
      raise exception using message = 'BULK_CONTAINS_MAX_LEVEL', hint = 'INVALID_EQUIPMENT';
    end if;
  end loop;
end $$;

create function public._sell_core(p_user uuid, p_sale_type text, p_equipment_ids uuid[]) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves := public._equipment_lock(p_user);
  v_reason constant text := case p_sale_type when 'auto' then 'auto_sale' when 'bulk' then 'bulk_sale' else 'equipment_sale' end;
  v_is_active constant boolean := coalesce(p_sale_type in ('active', 'auto'), false);
  v_version text;
  v_config jsonb;
  v_normal jsonb;
  v_zero jsonb;
  v_sold jsonb := '[]';
  v_relic_changes jsonb := '{}';
  v_events jsonb := '[]';
  v_gold jsonb := '{}';
  v_ether jsonb := '{}';
  v_amount bigint;
  v_shop jsonb;
  v_new_id uuid;
  v_state jsonb;
  v_id uuid;
begin
  select r.balance_version_id into v_version from public.game_runs r where r.run_id = v_save.run_id;
  select b.rule_data into v_config from public.balance_rules b
    where b.balance_version_id = v_version and b.system_type = 'sale' and b.content_id = 'sell_config';
  if v_config is null then
    raise exception 'SELL_CONFIG_MISSING';
  end if;
  perform public._sell_check(v_save, v_config, p_sale_type, p_equipment_ids);

  -- 최초 지급 단계 그대로인 장비는 무상 판매다. 보상, 유물 효과와 난수가 없다.
  select coalesce(jsonb_agg(jsonb_build_object('equipment_id', i.id, 'level', p.rule_level, 'base_price', p.rule_data -> 'base_sell_price',
        'base_ether', p.rule_data -> 'base_ether_reward')) filter (where i.is_normal), '[]'),
      coalesce(jsonb_agg(jsonb_build_object('equipment_id', i.id, 'level', p.rule_level, 'kind', 'zero_value', 'base_price', 0, 'bonus_multiplier', 1,
        'extra_triggered', false, 'gold', 0, 'ether', 0, 'consumed_relic_ids', '[]'::jsonb) order by p.rule_level desc, i.id) filter (where not i.is_normal), '[]')
    into v_normal, v_zero
    from (select t.id, public._equipment_is_profitable(p_user, t.id) as is_normal,
        (public._equipment_find(v_save, t.id) ->> 'current_level')::integer as level from unnest(p_equipment_ids) t (id)) i
      join public.balance_rules p on p.rule_level = i.level
    where p.balance_version_id = v_version and p.system_type = 'sale' and p.content_id = 'sell_price_table';
  if jsonb_array_length(v_normal) + jsonb_array_length(v_zero) <> cardinality(p_equipment_ids) then
    raise exception 'SELL_PRICE_MISSING';
  end if;
  if v_normal <> '[]' then
    v_sold := public._sell_prices(v_normal, public._relic_modifiers(p_user, 'sell'), (v_config ->> 'max_sale_multiplier')::numeric);
    v_relic_changes := public._relic_after_action(p_user, 'sell', v_sold);
  end if;

  -- 귀속 효과를 먼저 끝낸 뒤 장비를 지운다. 보관 장비에는 파괴 버프가 묶이지 않는다.
  if v_is_active then
    v_events := public._buff_on_equipment_left(p_user, p_equipment_ids[1]);
  end if;
  foreach v_id in array p_equipment_ids loop
    perform public._synergy_remove_equipment(p_user, v_id);
  end loop;
  perform public._equipment_delete(p_user, p_equipment_ids);

  -- 여러 개를 팔아도 재화마다 합계를 한 번만 지급한다.
  select coalesce(sum((s.item ->> 'gold')::bigint), 0) into v_amount from jsonb_array_elements(v_sold) s (item);
  if v_amount > 0 then
    v_gold := public._currency_earn(p_user, 'gold', v_amount, v_reason);
  end if;
  select coalesce(sum((s.item ->> 'ether')::bigint), 0) into v_amount from jsonb_array_elements(v_sold) s (item);
  if v_amount > 0 then
    v_ether := public._currency_earn(p_user, 'ether', v_amount, v_reason);
    -- 상한에 걸려 한 개도 받지 못해도 지급 자격이 있으면 갱신한다.
    v_shop := public._shop_auto_refresh(p_user, (v_ether ->> 'is_first_sale_ether')::boolean);
  end if;

  if v_is_active then
    v_new_id := (public._equipment_create(p_user) #>> '{active_equipment,instance_id}')::uuid;
    perform public._enhance_reset_combo(p_user);
  end if;

  select public._equipment_snapshot(p_user) || jsonb_build_object('currency', public._currency_snapshot(p_user), 'buffs', public._buff_snapshot(p_user),
      'synergy', public._synergy_active(p_user), 'enhance', jsonb_build_object('combo', g.current_combo,
        'paused_equipment_id', g.play_state -> 'paused_equipment_id', 'preview', public._enhance_preview(p_user)))
    into v_state from public.game_saves g where g.player_id = p_user;
  if v_shop is not null then
    v_state := v_state || jsonb_build_object('shop', public._shop_snapshot(p_user));
  end if;
  if jsonb_array_length(v_relic_changes -> 'changed') > 0 then
    v_state := v_state || jsonb_build_object('relics', public._relic_snapshot(p_user));
  end if;

  return jsonb_build_object('state_changes', v_state, 'result', jsonb_build_object('sale_type', p_sale_type, 'sold', v_sold || v_zero,
    'total_gold', coalesce((v_gold ->> 'actual')::bigint, 0), 'gold_overflow', coalesce((v_gold ->> 'overflow')::bigint, 0),
    'total_ether', coalesce((v_ether ->> 'actual')::bigint, 0), 'ether_overflow', coalesce((v_ether ->> 'overflow')::bigint, 0),
    'is_shop_refreshed', v_shop is not null, 'new_legendary_count', coalesce((v_shop ->> 'new_legendary_count')::integer, 0),
    'new_equipment_id', v_new_id, 'is_combo_reset', v_is_active, 'buff_events', v_events));
end $$;

-- 요청에서 장비 ID를 읽는다. UUID가 아닌 값은 거절한다.
create function public._sell_read_ids(p_ids jsonb) returns uuid[]
language plpgsql immutable set search_path = '' as $$
begin
  if jsonb_typeof(p_ids) is distinct from 'array' then
    raise exception 'INVALID_REQUEST';
  end if;
  if exists (select 1 from jsonb_array_elements(p_ids) e (item)
      where (jsonb_typeof(e.item) = 'string' and e.item #>> '{}' ~* '^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$') is not true) then
    raise exception 'INVALID_REQUEST';
  end if;
  return array(select e.id::uuid from jsonb_array_elements_text(p_ids) with ordinality e (id, n) order by e.n);
end $$;

create function public._handle_sell_equipment(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_ids uuid[] := public._sell_read_ids(jsonb_build_array(p_payload -> 'equipment_id'));
begin
  -- 활성 장비인지 보관 장비인지는 서버가 정한다.
  return public._sell_core(p_player_id,
    case when public._equipment_find(public._equipment_lock(p_player_id), v_ids[1]) ? 'slot_index' then 'stored' else 'active' end, v_ids);
end $$;

create function public._handle_sell_equipment_batch(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language sql set search_path = '' as $$
  select public._sell_core(p_player_id, 'bulk', public._sell_read_ids(p_payload -> 'equipment_ids'));
$$;

create function public.sell_equipment(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('sell_equipment', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

create function public.sell_equipment_batch(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('sell_equipment_batch', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace
      and (p.proname like '\_sell\_%' or p.proname like '\_handle\_sell\_%' or p.proname like 'sell\_equipment%') loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
grant execute on function public.sell_equipment(uuid, uuid, uuid, bigint, jsonb) to authenticated;
grant execute on function public.sell_equipment_batch(uuid, uuid, uuid, bigint, jsonb) to authenticated;
