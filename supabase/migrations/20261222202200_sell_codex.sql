-- SEL-09: 판매로 상점이 갱신되면 새로 발견한 유물을 state_changes.codex에 담는다
--
-- 강화 상태는 _enhance_state로 통일한다. 나머지 처리는 20261222200100_sell_transactions.sql과 같다.

create or replace function public._sell_core(p_user uuid, p_sale_type text, p_equipment_ids uuid[]) returns jsonb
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

  v_state := public._equipment_snapshot(p_user) || jsonb_build_object('currency', public._currency_snapshot(p_user), 'buffs', public._buff_snapshot(p_user),
    'synergy', public._synergy_active(p_user), 'enhance', public._enhance_state(p_user));
  if v_shop is not null then
    v_state := v_state || jsonb_build_object('shop', public._shop_snapshot(p_user), 'codex', public._codex_snapshot(p_user));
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

revoke all on function public._sell_core(uuid, text, uuid[]) from public, anon, authenticated;
