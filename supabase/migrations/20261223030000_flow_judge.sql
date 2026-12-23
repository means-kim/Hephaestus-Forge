-- FLW-13~19: 회생 판정
--
--   _flow_evaluate(p_user): {"status": "ready" | "recoverable" | "exhausted", "gold", "cost", "shortage", "is_chance", "first_action"}
--
-- 판정은 _flow_context가 읽은 값으로만 계산한다. 저장을 바꾸거나 난수를 뽑지 않는다.
-- 장비는 몇 개든 팔 수 있고, 활성 장비를 팔면 가장 싼 단계로 돌아온다. 그래서 "모두 판 골드 ≥ 새 장비의 비용"이면 장비만으로 회생한다.
-- 에테르를 주는 판매가는 새 장비의 비용보다 훨씬 비싸다. 유물과 상점을 검사할 때는 판매로 얻는 에테르와 자동 갱신이 없다.
-- 구매할 때마다 에테르와 환급액의 합이 줄고 갱신 횟수도 유한하므로 탐색은 항상 끝난다.

-- 판정에 필요한 값
--   slots: 슬롯 순서의 유물 ID(빈칸은 ''), effects: 비용·판매·R08에 관여하는 유물의 효과, amplifiers: 인접 증폭 유물과 증가율
--   items: 팔거나 바꿀 수 있는 장비. 활성 장비는 slot_index가 null이고, 무상 판매면 price가 0이다.
create function public._flow_context(p_user uuid) returns jsonb
language plpgsql stable security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_version text;
  v_context jsonb;
  v_growth jsonb := public._codex_growth(p_user);
  v_new_level integer := public._equipment_initial_level(p_user);
begin
  select * into strict v_save from public.game_saves g where g.player_id = p_user;
  select r.balance_version_id into strict v_version from public.game_runs r where r.run_id = v_save.run_id;
  with rules as (
    select b.content_id, b.rule_level, b.rule_data as d from public.balance_rules b where b.balance_version_id = v_version
  ), equipment as (
    select e.item, (e.item ->> 'current_level')::integer as level
      from jsonb_array_elements(jsonb_build_array(v_save.equipment_state) || v_save.inventory_state) e (item) where e.item ? 'instance_id'
  ), registered as (
    select c.content_id from public.codex_entries c where c.player_id = p_user and c.status = 'registered'
  )
  select jsonb_build_object('gold', v_save.current_gold, 'ether', v_save.current_ether,
      'has_synergy_free', v_save.pending_effects @> '[{"effect_id": "SB02"}]',
      'slots', (select jsonb_agg(coalesce(x ->> 'relic_id', '') order by i)
        from generate_series(0, (config.d ->> 'slot_count')::integer - 1) i left join jsonb_array_elements(v_save.relic_state) x on (x ->> 'slot_index')::integer = i),
      'consumed', (select coalesce(jsonb_object_agg(x ->> 'relic_id', x -> 'consumed_uses'), '{}') from jsonb_array_elements(v_save.relic_state) x),
      'refunds', (select coalesce(jsonb_object_agg(x ->> 'relic_id', public._relic_refund_amount(p_user, (x ->> 'slot_index')::integer)), '{}')
        from jsonb_array_elements(v_save.relic_state) x),
      'stocked', (select coalesce(jsonb_agg(x -> 'relic_id'), '[]') from jsonb_array_elements(v_save.relic_state) x where (x ->> 'free_stock')::integer > 0),
      'refund_rate', config.d -> 'refund_rate', 'max_amplify', config.d -> 'max_amplify_multiplier',
      'effects', (select jsonb_object_agg(d ->> 'relic_id', d) from rules where content_id = 'relic_effects'
        and d ->> 'effect_type' in ('cost_reduction', 'cost_increase', 'sale_bonus', 'sale_extra_chance', 'emergency_free_enhance')),
      'amplifiers', (select jsonb_object_agg(d ->> 'relic_id', d -> 'value') from rules where content_id = 'relic_effects' and d ->> 'effect_type' = 'adjacent_amplification'),
      'prices', (select jsonb_object_agg(d ->> 'relic_id', d -> 'price') from rules where content_id = 'relics'),
      'shop', (select coalesce(jsonb_agg(p order by p -> 'slot_index'), '[]') from jsonb_array_elements(v_save.shop_state -> 'products') p
        where not (p ->> 'is_purchased')::boolean and not v_save.relic_state @> jsonb_build_array(jsonb_build_object('relic_id', p -> 'relic_id'))),
      'free_refresh', v_save.shop_state -> 'free_refresh_remaining', 'refresh_cost', shop.d -> 'refresh_cost', 'shop_slots', shop.d -> 'slot_count',
      'max_sale_multiplier', sale.d -> 'max_sale_multiplier',
      'storage_slots', (select d -> 'slot_count' from rules where content_id = 'storage_config'),
      'new_cost', (select d -> 'cost' from rules where content_id = 'enhance_costs' and rule_level = v_new_level),
      'items', (select coalesce(jsonb_agg(jsonb_build_object('equipment_id', q.item -> 'instance_id', 'slot_index', q.item -> 'slot_index', 'level', q.level,
          'cost', c.d -> 'cost', 'price', case when q.level > (q.item ->> 'initial_level')::integer then s.d -> 'base_sell_price' else '0' end)), '[]')
        from equipment q left join rules c on c.content_id = 'enhance_costs' and c.rule_level = q.level
          left join rules s on s.content_id = 'sell_price_table' and s.rule_level = q.level),
      -- 구매로 도감을 완성하면 무료 갱신을 바로 받는다.
      'missing_relics', (select coalesce(jsonb_agg(d -> 'relic_id' order by rule_level), '[]') from rules
        where content_id = 'relics' and d ->> 'relic_id' not in (select content_id from registered)),
      'missing_synergies', (select coalesce(jsonb_object_agg(d ->> 'synergy_id', d -> 'required_relic_ids'), '{}') from rules
        where content_id = 'synergies' and d ->> 'synergy_id' not in (select content_id from registered)),
      'can_complete', v_growth -> 'completed_categories' @> '["equipment", "buff"]',
      'relic_refresh', codex.d -> 'relic_refresh', 'complete_refresh', codex.d -> 'complete_refresh')
    into strict v_context
    from rules config, rules shop, rules sale, rules codex
    where config.content_id = 'relic_config' and shop.content_id = 'shop_config' and sale.content_id = 'sell_config' and codex.content_id = 'codex_config';
  return v_context;
end $$;

-- 유물 하나의 증폭 배율. p_is_best면 증폭 유물 옆으로 옮겼다고 본다.
create function public._flow_multiplier(p_ctx jsonb, p_slots text[], p_id text, p_is_best boolean) returns numeric
language plpgsql immutable set search_path = '' as $$
declare
  v_index integer := array_position(p_slots, p_id);
  v_bonus numeric := 0;
begin
  if p_is_best then
    select coalesce(sum(a.value::numeric), 0) into v_bonus from jsonb_each_text(p_ctx -> 'amplifiers') a where a.key = any (p_slots);
  else
    v_bonus := coalesce((p_ctx -> 'amplifiers' ->> p_slots[v_index - 1])::numeric, 0) + coalesce((p_ctx -> 'amplifiers' ->> p_slots[v_index + 1])::numeric, 0);
  end if;
  return least((p_ctx ->> 'max_amplify')::numeric, 1 + v_bonus);
end $$;

-- 강화 비용. 가장 좋은 배치는 감소 유물만 증폭하고 증가 유물은 떼어 놓는다.
create function public._flow_cost(p_ctx jsonb, p_base_cost bigint, p_slots text[], p_is_best boolean) returns bigint
language sql immutable set search_path = '' as $$
  select public._enhance_cost(p_base_cost, jsonb_build_object(
      'cost_reductions', coalesce(jsonb_agg(v.value) filter (where v.type = 'cost_reduction'), '[]'),
      'cost_increases', coalesce(jsonb_agg(v.value) filter (where v.type = 'cost_increase'), '[]')))
    from (select e ->> 'effect_type' as type, (e ->> 'value')::numeric * case when p_is_best and e ->> 'effect_type' = 'cost_increase' then 1
          else public._flow_multiplier(p_ctx, p_slots, s, p_is_best) end as value
        from unnest(p_slots) s cross join lateral (select p_ctx -> 'effects' -> s) x (e) where e ->> 'effect_type' in ('cost_reduction', 'cost_increase')) v;
$$;

-- 장비를 모두 팔았을 때의 골드. 추가 골드 확률은 p_allows_chance일 때만 당첨으로 본다.
create function public._flow_sale(p_ctx jsonb, p_prices bigint[], p_slots text[], p_is_best boolean, p_allows_chance boolean) returns bigint
language plpgsql immutable set search_path = '' as $$
declare
  v_ids text[] := array(select s from unnest(p_slots) s where p_ctx #>> array['effects', s, 'effect_type']
    in ('sale_bonus', case when p_allows_chance then 'sale_extra_chance' end));
  v_id text;
  v_skipped text;
  v_effect jsonb;
  v_multiplier numeric;
  v_bonus numeric;
  v_extra numeric;
  v_best bigint := 0;
begin
  -- 증폭 유물 옆에는 두 개까지만 둘 수 있다. 셋이면 하나씩 빼 보고 가장 좋은 값을 쓴다.
  foreach v_skipped in array case when p_is_best and cardinality(v_ids) > 2 then v_ids else array[''] end loop
    v_bonus := 1;
    v_extra := 1;
    foreach v_id in array v_ids loop
      v_effect := p_ctx -> 'effects' -> v_id;
      v_multiplier := case when v_id = v_skipped then 1 else public._flow_multiplier(p_ctx, p_slots, v_id, p_is_best) end;
      if v_effect ->> 'effect_type' = 'sale_bonus' then
        v_bonus := v_bonus * (1 + (v_effect ->> 'value')::numeric * v_multiplier);
      else
        v_extra := v_extra * (1 + (v_effect ->> 'amount')::numeric * v_multiplier);
      end if;
    end loop;
    v_bonus := least((p_ctx ->> 'max_sale_multiplier')::numeric, v_bonus);
    v_best := greatest(v_best, (select coalesce(sum(round(p * v_bonus * v_extra)), 0)::bigint from unnest(p_prices) p));
  end loop;
  return v_best;
end $$;

-- 골드가 모자랄 때 쓰는 무료 강화(R08)가 남았는지
create function public._flow_has_emergency(p_ctx jsonb, p_slots text[], p_is_best boolean) returns boolean
language sql immutable set search_path = '' as $$
  select exists (select 1 from unnest(p_slots) s where p_ctx #>> array['effects', s, 'effect_type'] = 'emergency_free_enhance'
    and coalesce((p_ctx -> 'consumed' ->> s)::integer, 0)
      < round((p_ctx #>> array['effects', s, 'amount'])::numeric * public._flow_multiplier(p_ctx, p_slots, s, p_is_best)));
$$;

-- 지금 배치 그대로 장비만으로 강화할 수 있는 첫 행동. 없으면 null이다.
create function public._flow_equipment_action(p_ctx jsonb, p_slots text[], p_cost bigint, p_allows_chance boolean) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_gold constant bigint := p_ctx ->> 'gold';
  v_new_cost constant bigint := public._flow_cost(p_ctx, (p_ctx ->> 'new_cost')::bigint, p_slots, false);
  v_active constant jsonb := (select i from jsonb_array_elements(p_ctx -> 'items') i where i ->> 'slot_index' is null);
  v_stored constant jsonb := (select coalesce(jsonb_agg(i || jsonb_build_object('gain', public._flow_sale(p_ctx, array[(i ->> 'price')::bigint], p_slots, false, p_allows_chance))
    order by (i ->> 'price')::bigint, i -> 'slot_index'), '[]') from jsonb_array_elements(p_ctx -> 'items') i where i ->> 'slot_index' is not null);
  v_gain constant bigint := public._flow_sale(p_ctx, array[(v_active ->> 'price')::bigint], p_slots, false, p_allows_chance);
  v_empty integer;
  v_item jsonb;
begin
  -- 1. 활성 장비를 잃지 않는 보관과 교체. 최초 지급 단계를 넘은 장비만 옮길 수 있다.
  if (v_active ->> 'price')::bigint > 0 and not p_allows_chance then
    select min(i) into v_empty from generate_series(0, (p_ctx ->> 'storage_slots')::integer - 1) i
      where not v_stored @> jsonb_build_array(jsonb_build_object('slot_index', i));
    if v_empty is not null and v_gold >= v_new_cost then
      return jsonb_build_object('type', 'store_equipment', 'equipment_id', v_active -> 'equipment_id', 'slot_index', v_empty);
    end if;
    select i into v_item from jsonb_array_elements(v_stored) i
      where (i ->> 'level')::integer = 99 or v_gold >= public._flow_cost(p_ctx, (i ->> 'cost')::bigint, p_slots, false)
      order by (i ->> 'level')::integer desc limit 1;
    if v_item is not null then
      return jsonb_build_object('type', 'swap_equipment', 'equipment_id', v_item -> 'equipment_id', 'slot_index', v_item -> 'slot_index');
    end if;
  end if;

  -- 2. 판매. 한 개로 되면 가장 싼 보관 장비, 그다음 활성 장비, 그래도 모자라면 비싼 것부터 판다.
  select i into v_item from jsonb_array_elements(v_stored) with ordinality e (i, n) where v_gold + (i ->> 'gain')::bigint >= p_cost order by n limit 1;
  if v_item is null and v_gold + v_gain >= v_new_cost then
    v_item := v_active || jsonb_build_object('gain', v_gain);
  end if;
  if v_item is null and v_gold + v_gain + (select coalesce(sum((i ->> 'gain')::bigint), 0) from jsonb_array_elements(v_stored) i) >= v_new_cost then
    v_item := v_stored -> -1;
  end if;
  return case when v_item is not null then jsonb_build_object('type', 'sell_equipment', 'equipment_id', v_item -> 'equipment_id',
    'slot_index', v_item -> 'slot_index', 'gold_gain', v_item -> 'gain') end;
end $$;

-- 유물 배치, 구매·교체, 갱신을 이어 강화할 수 있는 첫 행동을 가까운 순서로 찾는다. 없으면 null이다.
--   상태: gold(모두 판 골드), ether, free(무료 갱신), relics(가진 유물), bought(이번 탐색에서 산 유물), shop(살 수 있는 상품),
--     wild(갱신 뒤 아무 상품이나 될 수 있는 칸), excluded(그 칸에 나올 수 없는 유물), missing·synergies(미등록 도감)
create function public._flow_search(p_ctx jsonb, p_allows_chance boolean) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_slots constant text[] := array(select jsonb_array_elements_text(p_ctx -> 'slots'));
  v_slot_count constant integer := cardinality(v_slots);
  v_prices constant bigint[] := array(select (i ->> 'price')::bigint from jsonb_array_elements(p_ctx -> 'items') i);
  v_emergency constant text := (select e.key from jsonb_each(p_ctx -> 'effects') e where e.value ->> 'effect_type' = 'emergency_free_enhance');
  v_new_cost constant bigint := p_ctx ->> 'new_cost';
  v_amplifiers constant text[] := array(select jsonb_object_keys(p_ctx -> 'amplifiers'));
  -- 미등록 유물이 많으면 이번 탐색에서 완성할 수 없으므로 추적하지 않는다.
  v_is_tracking constant boolean := jsonb_array_length(p_ctx -> 'missing_relics') <= 5;
  -- 얻으면 결과를 바꿀 수 있는 유물. 팔 장비가 없으면 판매 유물은 쓸모없다. 나머지는 가격과 환급액이 같으면 서로 같다고 본다.
  v_useful text[] := v_amplifiers || array(select e.key from jsonb_each(p_ctx -> 'effects') e
    where case when 0 < any (v_prices) then e.value ->> 'effect_type' <> 'cost_increase' else e.value ->> 'effect_type' in ('cost_reduction', 'emergency_free_enhance') end);
  -- 버리면 비용이 내려가는 유물
  v_harmful text[] := array(select e.key from jsonb_each(p_ctx -> 'effects') e where e.value ->> 'effect_type' = 'cost_increase');
  v_queue jsonb[];
  v_firsts jsonb[] := array[null]::jsonb[];
  v_seen jsonb := '{}';
  v_state jsonb;
  v_next jsonb;
  v_action jsonb;
  v_relics text[];
  v_owned text[];
  v_missing jsonb;
  v_synergies jsonb;
  v_ether integer;
  v_after integer;
  v_free integer;
  v_gold bigint;
  v_step record;
begin
  v_owned := array(select s from unnest(v_slots) s where s <> '' order by s);
  v_gold := (p_ctx ->> 'gold')::bigint + public._flow_sale(p_ctx, v_prices, v_owned, true, p_allows_chance);
  if v_gold >= public._flow_cost(p_ctx, v_new_cost, v_owned, true) or public._flow_has_emergency(p_ctx, v_owned, true) then
    return jsonb_build_object('type', 'move_relic', 'relic_id', (select s from unnest(v_owned) s where p_ctx -> 'amplifiers' ? s limit 1));
  end if;
  -- 모든 판매·비용 유물이 있어도 골드가 모자라면 무료 강화만 남는다.
  if (p_ctx ->> 'gold')::bigint + public._flow_sale(p_ctx, v_prices, v_useful, true, p_allows_chance) < public._flow_cost(p_ctx, v_new_cost, v_useful, true) then
    v_useful := v_amplifiers || v_emergency;
    v_harmful := '{}';
    if not p_allows_chance and v_emergency <> all (v_owned) and not p_ctx -> 'shop' @> jsonb_build_array(jsonb_build_object('relic_id', v_emergency)) then
      return null;
    end if;
  end if;
  v_queue := array[jsonb_build_object('gold', v_gold, 'ether', p_ctx -> 'ether', 'free', p_ctx -> 'free_refresh', 'relics', to_jsonb(v_owned), 'bought', '[]'::jsonb,
    'shop', (select coalesce(jsonb_agg(p -> 'relic_id'), '[]') from jsonb_array_elements(p_ctx -> 'shop') p), 'wild', 0, 'excluded', '[]'::jsonb,
    'missing', case when v_is_tracking then p_ctx -> 'missing_relics' else '[]' end,
    'synergies', case when v_is_tracking and (p_ctx ->> 'can_complete')::boolean then p_ctx -> 'missing_synergies' else '{}' end)];

  for v_index in 1..200 loop
    v_state := v_queue[v_index];
    if v_state is null then
      return null;
    end if;
    v_relics := array(select jsonb_array_elements_text(v_state -> 'relics'));
    v_ether := v_state ->> 'ether';
    v_free := v_state ->> 'free';

    -- 갱신. 무료 횟수를 먼저 쓴다.
    v_after := v_ether - case when v_free > 0 then 0 else (p_ctx ->> 'refresh_cost')::integer end;
    if p_allows_chance and v_after >= 0 then
      v_action := coalesce(v_firsts[v_index], jsonb_build_object('type', 'refresh_shop', 'ether_cost', v_ether - v_after));
      -- 갱신 뒤에 살 수 있는 유물이 하나라도 있으면 가장 싼 R08도 살 수 있다. 등장 확률은 항상 0보다 크다.
      if v_emergency <> all (v_relics) then
        if v_after >= (p_ctx -> 'prices' ->> v_emergency)::integer or exists (select 1 from unnest(v_relics) t
            where v_after + public._flow_refund(p_ctx, v_state -> 'bought', t) >= (p_ctx -> 'prices' ->> v_emergency)::integer) then
          return v_action;
        end if;
      -- 다 쓴 R08이 증폭 유물을 잃어 남은 드문 경우. 가장 싼 유물로 빈칸을 채우고 R08을 바꾼 뒤 다시 살 수 있으면 더 찾지 않는다.
      elsif v_after >= v_slot_count - cardinality(v_relics) + 2 + ceil((v_slot_count - cardinality(v_relics) + 1) / (p_ctx ->> 'shop_slots')::numeric) then
        return v_action;
      else
        v_next := v_state || jsonb_build_object('ether', v_after, 'free', greatest(0, v_free - 1), 'shop', '[]'::jsonb, 'wild', p_ctx -> 'shop_slots', 'excluded', v_state -> 'relics');
        if not v_seen ? v_next::text then
          v_seen := v_seen || jsonb_build_object(v_next::text, 1);
          v_queue := v_queue || v_next;
          v_firsts := v_firsts || v_action;
        end if;
      end if;
    end if;

    -- 구매와 교체. 슬롯이 가득 찼거나 에테르가 모자랄 때만 바꾼다.
    for v_step in
      with offers as (
        select p.id, false as is_wild from jsonb_array_elements_text(v_state -> 'shop') p (id)
        union all
        -- 갱신한 칸에서는 결과를 바꾸는 유물과, 가격마다 하나씩의 나머지 유물만 본다.
        select w.id, true from (select c.key as id, c.key = any (v_useful) or v_state -> 'missing' ? c.key as is_needed, v_state -> 'synergies' <> '{}' as is_tracked,
              row_number() over (partition by c.value, c.key = any (v_useful) order by c.key) as n
            from jsonb_each_text(p_ctx -> 'prices') c where not v_state -> 'excluded' ? c.key and c.key <> all (v_relics)) w
          where (v_state ->> 'wild')::integer > 0 and true in (w.is_needed, w.is_tracked, w.n = 1)
      ), priced as (
        select o.*, (p_ctx -> 'prices' ->> o.id)::integer as price from offers o
      )
      select p.*, t.id as target, v_ether + t.refund - p.price as ether from priced p cross join lateral (
          select null::text as id, 0 as refund where cardinality(v_relics) < v_slot_count
          union all select x.id, x.refund from (select r as id, f.refund, r = any (v_useful || v_harmful) or v_state -> 'synergies' <> '{}' as is_needed,
                row_number() over (partition by f.refund, r = any (v_useful || v_harmful) order by r) as n
              from unnest(v_relics) r cross join lateral public._flow_refund(p_ctx, v_state -> 'bought', r) f (refund)) x
            where true in (cardinality(v_relics) >= v_slot_count, v_ether < p.price) and true in (x.is_needed, x.n = 1)) t
        where v_ether + t.refund >= p.price order by p.price, t.id nulls first
    loop
      v_owned := array(select s from unnest(v_relics || v_step.id) s where s is distinct from v_step.target order by s);
      v_missing := (v_state -> 'missing') - v_step.id;
      select coalesce(jsonb_object_agg(y.key, y.value), '{}') into v_synergies from jsonb_each(v_state -> 'synergies') y where not to_jsonb(v_owned) @> y.value;
      v_gold := greatest((v_state ->> 'gold')::bigint, (p_ctx ->> 'gold')::bigint + public._flow_sale(p_ctx, v_prices, v_owned, true, p_allows_chance));
      v_action := coalesce(v_firsts[v_index], jsonb_build_object('type', 'purchase_relic', 'relic_id', v_step.id, 'ether_cost', v_ether - v_step.ether,
        'slot_index', (select p -> 'slot_index' from jsonb_array_elements(p_ctx -> 'shop') p where p ->> 'relic_id' = v_step.id),
        'replace_relic_slot', array_position(v_slots, v_step.target) - 1));
      if true in (v_step.id = v_emergency, v_gold >= public._flow_cost(p_ctx, v_new_cost, v_owned, true), public._flow_has_emergency(p_ctx, v_owned, true)) then
        return v_action;
      end if;

      -- 도감을 완성한 구매는 무료 갱신을 바로 준다.
      v_next := v_state || jsonb_build_object('gold', v_gold, 'ether', v_step.ether, 'relics', to_jsonb(v_owned),
        'bought', ((v_state -> 'bought') - coalesce(v_step.target, '')) || to_jsonb(v_step.id),
        'shop', (v_state -> 'shop') - v_step.id, 'wild', (v_state ->> 'wild')::integer - v_step.is_wild::integer, 'missing', v_missing, 'synergies', v_synergies,
        'free', v_free + case when v_missing = '[]' and v_state -> 'missing' <> '[]' then (p_ctx ->> 'relic_refresh')::integer else 0 end
          + case when jsonb_build_array(p_ctx -> 'can_complete', v_missing, v_synergies) = '[true, [], {}]'
            and jsonb_build_array(v_state -> 'missing', v_state -> 'synergies') <> '[[], {}]' then (p_ctx ->> 'complete_refresh')::integer else 0 end);
      if not v_seen ? v_next::text then
        v_seen := v_seen || jsonb_build_object(v_next::text, 1);
        v_queue := v_queue || v_next;
        v_firsts := v_firsts || v_action;
      end if;
    end loop;
  end loop;
  -- 다 쓴 R08이 남고 도감 완성까지 가까운 드문 상태는 끝까지 검사하지 못할 수 있다. 게임 오버로 정하지 않고 첫 행동을 안내한다.
  -- 행동할수록 상태가 작아지므로 다음 판정에서 결론이 난다. 여기서 오류를 내면 같은 요청이 계속 실패해 진행이 막힌다.
  return case when p_allows_chance then v_firsts[2] end;
end $$;

-- 교체할 때 돌려받는 에테르. 이번 탐색에서 산 유물은 새 상품의 환급액이다.
create function public._flow_refund(p_ctx jsonb, p_bought jsonb, p_relic_id text) returns integer
language sql immutable set search_path = '' as $$
  select case when p_bought ? p_relic_id then floor((p_ctx -> 'prices' ->> p_relic_id)::numeric * (p_ctx ->> 'refund_rate')::numeric)::integer
    else (p_ctx -> 'refunds' ->> p_relic_id)::integer end;
$$;

-- ready(바로 강화) | recoverable(첫 행동이 남음) | exhausted(모든 경로 소진)
create function public._flow_judge(p_ctx jsonb) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_slots constant text[] := array(select jsonb_array_elements_text(p_ctx -> 'slots'));
  v_active constant jsonb := (select i from jsonb_array_elements(p_ctx -> 'items') i where i ->> 'slot_index' is null);
  v_gold constant bigint := p_ctx ->> 'gold';
  v_is_final constant boolean := (v_active ->> 'level')::integer = 99;
  v_cost constant bigint := case when v_is_final then 0 else public._flow_cost(p_ctx, (v_active ->> 'cost')::bigint, v_slots, false) end;
  v_result jsonb := jsonb_build_object('status', 'ready', 'gold', v_gold, 'cost', v_cost, 'shortage', greatest(0, v_cost - v_gold), 'is_chance', false, 'first_action', null);
  v_action jsonb;
  v_is_chance boolean;
begin
  if v_active is null then
    raise exception 'ACTIVE_EQUIPMENT_MISSING';
  end if;
  -- 최종 강화 → R12 → SB02 → 골드 → R08. 하나라도 되면 강화할 수 있다.
  if v_gold >= v_cost or (p_ctx ->> 'has_synergy_free')::boolean then
    return v_result;
  end if;
  if p_ctx -> 'stocked' ?| v_slots or public._flow_has_emergency(p_ctx, v_slots, false) then
    return v_result;
  end if;
  -- 확정 경로를 모두 찾은 뒤에 확률 경로를 찾는다.
  foreach v_is_chance in array array[false, true] loop
    v_action := coalesce(public._flow_equipment_action(p_ctx, v_slots, v_cost, v_is_chance), public._flow_search(p_ctx, v_is_chance));
    if v_action is not null then
      return v_result || jsonb_build_object('status', 'recoverable', 'is_chance', v_is_chance, 'first_action', v_action);
    end if;
  end loop;
  return v_result || '{"status": "exhausted"}';
end $$;

create function public._flow_evaluate(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select public._flow_judge(public._flow_context(p_user));
$$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace and p.proname like '\_flow\_%' loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
