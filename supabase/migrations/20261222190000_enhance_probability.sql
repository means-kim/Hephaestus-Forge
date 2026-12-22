-- ENH-05~10: 강화 확률, 비용과 무료 원천, 미리보기
--
-- 미리보기와 실제 판정은 모두 _enhance_plan의 결과를 쓴다. 그래서 표시한 확률과 판정하는 확률이 같다.
--   _enhance_plan(p_user, p_is_timed_active): 강화 한 번의 입력. 난수·차감·효과 소비가 없다. 강화할 수 없으면 null이다.
--     p_is_timed_active: B02를 적용할지. 강화 RPC는 입력 시점의 표본으로 판단해 넘긴다.
--   _enhance_preview(p_user): 응답의 state_changes.enhance.preview
-- 최초 강화(T01)의 무료 일반 성공은 게임 진행 작업에서 연결한다.

-- 다음 강화에 쓸 수 있는 파괴 버프를 {"B01": {"instance_id", "value"}} 모양으로 돌려준다. 기여 여부와 소모는 강화가 정한다.
create function public._buff_modifiers(p_user uuid, p_is_final boolean, p_is_timed_active boolean) returns jsonb
language sql stable security definer set search_path = '' as $$
  select coalesce(jsonb_object_agg(b.item ->> 'buff_id', jsonb_build_object('instance_id', b.item -> 'instance_id', 'value', l.item -> 'effect_value')), '{}')
    from public.game_saves g cross join lateral jsonb_array_elements(g.destruction_buffs) b (item)
      join public._buff_rules(p_user, 'buff_definitions') d (item) on d.item -> 'buff_id' = b.item -> 'buff_id'
      join public._buff_rules(p_user, 'buff_levels') l (item) on l.item -> 'buff_id' = b.item -> 'buff_id' and l.item -> 'level' = b.item -> 'level'
    where g.player_id = p_user and (not p_is_final or (d.item ->> 'applies_final')::boolean)
      and (p_is_timed_active or b.item ->> 'duration_ms' is null);
$$;

-- 회차 버전의 강화 규칙
create function public._enhance_rule(p_user uuid, p_content_id text, p_rule_level integer) returns jsonb
language sql stable set search_path = '' as $$
  select b.rule_data from public.game_saves g join public.game_runs r on r.run_id = g.run_id
      join public.balance_rules b on b.balance_version_id = r.balance_version_id
    where g.player_id = p_user and b.system_type = 'enhancement' and b.content_id = p_content_id and b.rule_level = p_rule_level;
$$;

-- 상대 감소를 모두 적용한 뒤 남는 비율. 감소가 없으면 1이다.
create function public._enhance_keep_ratio(p_reductions jsonb) returns numeric
language plpgsql immutable set search_path = '' as $$
declare
  v_keep numeric := 1;
  v_value numeric;
begin
  for v_value in select e::numeric from jsonb_array_elements_text(p_reductions) e loop
    v_keep := v_keep * (1 - v_value);
  end loop;
  return v_keep;
end $$;

-- 원천별 보정 목록을 하나로 합친다. 증가는 더하고 감소는 목록으로 잇는다.
create function public._enhance_merge_mods(p_mods jsonb) returns jsonb
language sql immutable set search_path = '' as $$
  select jsonb_build_object(
      'success_add', coalesce(sum((m ->> 'success_add')::numeric), 0),
      'great_success_add', coalesce(sum((m ->> 'great_success_add')::numeric), 0),
      'break_add', coalesce(sum((m ->> 'break_add')::numeric), 0),
      'success_cap', max((m ->> 'max_success_rate_override')::numeric),
      'is_guaranteed_great', coalesce(bool_or((m ->> 'is_guaranteed_great')::boolean), false),
      'is_guaranteed_full', coalesce(bool_or((m ->> 'is_guaranteed_full')::boolean), false),
      'is_guaranteed_success', coalesce(bool_or((m ->> 'guaranteed_success')::boolean), false))
    || (select jsonb_object_agg(k, coalesce((select jsonb_agg(v) from jsonb_array_elements(p_mods) s, jsonb_array_elements(s -> k) v), '[]'))
      from unnest(array['slip_reductions', 'great_fail_reductions', 'break_reductions']) k)
    from jsonb_array_elements(p_mods) m;
$$;

-- 0.0001 단위로 반올림하고 합계 오차를 실패에서 맞춘다. 실패로 모자라면 다른 실패 계열에서 뺀다.
create function public._enhance_round_rates(p_great numeric, p_success numeric, p_slip numeric, p_great_failure numeric, p_destroy numeric) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_great numeric := round(p_great, 4);
  -- 성공 계열의 상한과 하한을 지키도록 합계를 먼저 반올림한다.
  v_success numeric := round(p_great + p_success, 4) - round(p_great, 4);
  v_destroy numeric := least(round(p_destroy, 4), 1 - v_great - v_success);
  v_slip numeric := least(round(p_slip, 4), 1 - v_great - v_success - v_destroy);
  v_great_failure numeric := least(round(p_great_failure, 4), 1 - v_great - v_success - v_destroy - v_slip);
begin
  return jsonb_build_object('great_success', v_great, 'success', v_success,
    'failure', 1 - v_great - v_success - v_slip - v_great_failure - v_destroy,
    'slip', v_slip, 'great_failure', v_great_failure, 'destroy', v_destroy);
end $$;

-- 0~98강의 확률 분포
create function public._enhance_normal_rates(p_base jsonb, p_config jsonb, p_mods jsonb) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  m jsonb := public._enhance_merge_mods(p_mods);
  v_great numeric := p_base ->> 'great_success';
  v_success numeric := p_base ->> 'success';
  v_failure numeric := p_base ->> 'failure';
  v_slip numeric := p_base ->> 'slip';
  v_great_failure numeric := p_base ->> 'great_failure';
  v_destroy numeric := p_base ->> 'destroy';
  v_normal_cap numeric := p_config ->> 'max_success_rate';
  v_cap numeric := coalesce((m ->> 'success_cap')::numeric, v_normal_cap);
  v_add numeric := m ->> 'success_add';
  v_total numeric;
  v_amount numeric;
  v_ratio numeric;
begin
  if (m ->> 'is_guaranteed_great')::boolean then
    return public._enhance_round_rates(1, 0, 0, 0, 0);
  end if;

  -- 1. 상대 감소분은 미끄러짐·대실패에서 실패로, 파괴에서 일반 성공으로 옮긴다.
  v_ratio := public._enhance_keep_ratio(m -> 'slip_reductions');
  v_failure := v_failure + v_slip * (1 - v_ratio);
  v_slip := v_slip * v_ratio;
  v_ratio := public._enhance_keep_ratio(m -> 'great_fail_reductions');
  v_failure := v_failure + v_great_failure * (1 - v_ratio);
  v_great_failure := v_great_failure * v_ratio;
  v_ratio := public._enhance_keep_ratio(m -> 'break_reductions');
  v_success := v_success + v_destroy * (1 - v_ratio);
  v_destroy := v_destroy * v_ratio;

  -- 2. 파괴 증가분은 일반 성공에서 뺀다.
  v_amount := least((m ->> 'break_add')::numeric, v_success);
  v_success := v_success - v_amount;
  v_destroy := v_destroy + v_amount;

  -- 3. 대성공 증가분은 실패·미끄러짐·대실패에서 비례해 뺀다.
  v_total := v_failure + v_slip + v_great_failure;
  v_amount := least((m ->> 'great_success_add')::numeric, v_total);
  v_ratio := case when v_total > 0 then 1 - v_amount / v_total else 1 end;
  v_failure := v_failure * v_ratio;
  v_slip := v_slip * v_ratio;
  v_great_failure := v_great_failure * v_ratio;
  v_great := v_great + v_amount;

  -- B05는 이 대성공 확률을 유지하고 나머지를 모두 일반 성공으로 바꾼다. 95% 제한을 받지 않는다.
  if (m ->> 'is_guaranteed_full')::boolean then
    return public._enhance_round_rates(v_great, 1 - v_great, 0, 0, 0);
  end if;

  -- 4. 일반 성공 증가분은 95%까지 실패·미끄러짐·대실패에서 비례해 뺀다.
  v_total := v_failure + v_slip + v_great_failure;
  v_amount := greatest(0, least(v_add, v_total, v_normal_cap - v_great - v_success));
  v_ratio := case when v_total > 0 then 1 - v_amount / v_total else 1 end;
  v_failure := v_failure * v_ratio;
  v_slip := v_slip * v_ratio;
  v_great_failure := v_great_failure * v_ratio;
  v_success := v_success + v_amount;
  v_add := v_add - v_amount;

  -- 5. S01이 있으면 95%를 넘는 몫을 파괴까지 포함해 비례해 빼거나(증가), 98%를 넘긴 몫을 비례해 돌려준다(초과).
  if v_cap > v_normal_cap and v_great + v_success >= v_normal_cap then
    v_total := v_failure + v_slip + v_great_failure + v_destroy;
    v_amount := least(v_add, v_total, v_cap - v_great - v_success);
    if v_total > 0 then
      v_ratio := 1 - v_amount / v_total;
      v_failure := v_failure * v_ratio;
      v_slip := v_slip * v_ratio;
      v_great_failure := v_great_failure * v_ratio;
      v_destroy := v_destroy * v_ratio;
      v_success := v_success + v_amount;
    end if;
  end if;

  -- 6. 그래도 상한을 넘으면 일반 성공부터 빼서 실패로 옮긴다.
  v_amount := greatest(0, v_great + v_success - v_cap);
  v_failure := v_failure + v_amount;
  v_ratio := least(v_amount, v_success);
  v_success := v_success - v_ratio;
  v_great := v_great - (v_amount - v_ratio);

  -- 7. 파괴 상한을 넘긴 몫도 실패로 옮긴다.
  v_amount := greatest(0, v_destroy - (p_config ->> 'max_destroy_rate')::numeric);
  v_destroy := v_destroy - v_amount;
  v_failure := v_failure + v_amount;

  -- 8. 성공 계열이 40%보다 낮으면 세 실패 결과에서 비례해 채우고, 모자라면 파괴에서 뺀다.
  v_amount := greatest(0, (p_config ->> 'min_success_rate')::numeric - v_great - v_success);
  v_total := v_failure + v_slip + v_great_failure;
  v_ratio := case when v_total > 0 then 1 - least(v_amount, v_total) / v_total else 1 end;
  v_failure := v_failure * v_ratio;
  v_slip := v_slip * v_ratio;
  v_great_failure := v_great_failure * v_ratio;
  v_destroy := v_destroy - greatest(0, v_amount - v_total);
  v_success := v_success + v_amount;

  -- 9. B05가 아닌 확정 성공은 95%로 제한한다. 지금은 이 효과를 가진 유물이 없다.
  if (m ->> 'is_guaranteed_success')::boolean then
    v_great := least(v_great, v_normal_cap);
    return public._enhance_round_rates(v_great, v_normal_cap - v_great, 0, 0, 0);
  end if;
  return public._enhance_round_rates(v_great, v_success, v_slip, v_great_failure, v_destroy);
end $$;

-- 99강의 확률 분포. 일반 성공과 파괴만 있다.
create function public._enhance_final_rates(p_config jsonb, p_mods jsonb) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  m jsonb := public._enhance_merge_mods(p_mods);
  v_min_destroy numeric := p_config ->> 'final_min_destroy_rate';
  v_destroy numeric := p_config ->> 'final_destroy_rate';
begin
  -- 성공 증가분을 파괴에서 먼저 빼고, 남은 파괴에 상대 감소를 적용한다.
  v_destroy := greatest(v_min_destroy, v_destroy - (m ->> 'success_add')::numeric);
  v_destroy := greatest(v_min_destroy, v_destroy * public._enhance_keep_ratio(m -> 'break_reductions'));
  if (m ->> 'is_guaranteed_success')::boolean then
    v_destroy := v_min_destroy;
  end if;
  return public._enhance_round_rates(0, 1 - v_destroy, 0, 0, v_destroy);
end $$;

create function public._enhance_rates(p_base jsonb, p_config jsonb, p_mods jsonb) returns jsonb
language sql immutable set search_path = '' as $$
  select case when (p_base ->> 'level')::integer = 99 then public._enhance_final_rates(p_config, p_mods)
    else public._enhance_normal_rates(p_base, p_config, p_mods) end;
$$;

-- 확률의 단계별 변화와 이번 시도에 쓰는 버프를 구한다.
--   p_buffs: _buff_modifiers의 결과
--   반환: final(6개 확률), steps(base → relic → synergy → buff의 누적 확률), used_buff_ids(B01·B03·B05 가운데 쓰는 것)
create function public._enhance_probabilities(p_base jsonb, p_config jsonb, p_relic jsonb, p_synergy jsonb, p_buffs jsonb) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_is_final boolean := (p_base ->> 'level')::integer = 99;
  v_is_b05 boolean := p_buffs ? 'B05' and not (p_synergy ->> 'is_guaranteed_great')::boolean;
  v_mods jsonb := jsonb_build_array(p_relic, p_synergy);
  v_synergy_rates jsonb := public._enhance_rates(p_base, p_config, v_mods);
  v_rates jsonb;
  v_next jsonb;
  v_used jsonb := '[]';
  v_id text;
begin
  v_mods := v_mods || jsonb_build_object('great_success_add', p_buffs #> '{B02,value}', 'is_guaranteed_full', v_is_b05,
    'slip_reductions', case when p_buffs ? 'B04' then jsonb_build_array(p_buffs #> '{B04,value}') else '[]' end,
    'great_fail_reductions', case when p_buffs ? 'B04' then jsonb_build_array(p_buffs #> '{B04,value}') else '[]' end);
  if v_is_b05 then
    v_used := v_used || jsonb_build_array(p_buffs #> '{B05,instance_id}');
  end if;

  -- B01과 B03은 하나씩 더해 제한과 반올림까지 끝낸 분포가 달라질 때만 쓴다.
  v_rates := public._enhance_rates(p_base, p_config, v_mods);
  foreach v_id in array case when v_is_final then array['B01', 'B03'] else array['B03', 'B01'] end loop
    continue when not p_buffs ? v_id;
    v_mods := v_mods || case v_id when 'B01' then jsonb_build_object('success_add', p_buffs #> '{B01,value}')
      else jsonb_build_object('break_reductions', jsonb_build_array(p_buffs #> '{B03,value}')) end;
    v_next := public._enhance_rates(p_base, p_config, v_mods);
    if v_next <> v_rates then
      v_used := v_used || jsonb_build_array(p_buffs #> array[v_id, 'instance_id']);
    end if;
    v_rates := v_next;
  end loop;

  return jsonb_build_object('final', v_rates, 'used_buff_ids', v_used, 'steps', jsonb_build_array(
    jsonb_build_object('stage', 'base') || public._enhance_rates(p_base, p_config, '[]'),
    jsonb_build_object('stage', 'relic') || public._enhance_rates(p_base, p_config, jsonb_build_array(p_relic)),
    jsonb_build_object('stage', 'synergy') || v_synergy_rates,
    jsonb_build_object('stage', 'buff') || v_rates));
end $$;

-- 비용 감소는 최대 80%다. 증가까지 적용한 뒤 한 번만 반올림한다.
create function public._enhance_cost(p_base_cost bigint, p_relic jsonb) returns bigint
language plpgsql immutable set search_path = '' as $$
declare
  v_cost numeric := p_base_cost * greatest(0.2, public._enhance_keep_ratio(p_relic -> 'cost_reductions'));
  v_increase numeric;
begin
  for v_increase in select e::numeric from jsonb_array_elements_text(p_relic -> 'cost_increases') e loop
    v_cost := v_cost * (1 + v_increase);
  end loop;
  return round(v_cost);
end $$;

-- 무료 원천을 하나만 고른다. 최종 강화 → R12 → SB02 → 골드 → 골드가 모자랄 때 R08 순서다. null이면 유료다.
create function public._enhance_free_source(p_is_final boolean, p_free_relics jsonb, p_is_synergy_free boolean, p_gold bigint, p_cost bigint) returns text
language sql immutable set search_path = '' as $$
  select case when p_is_final then 'final_enhance' when p_free_relics ? 'R12' then 'R12' when p_is_synergy_free then 'SB02'
    when p_gold >= p_cost then null when p_free_relics ? 'R08' then 'R08' end;
$$;

-- 강화 한 번에 쓸 입력을 모두 정한다. 활성 장비가 없거나 100강이면 null이다.
--   equipment_id, level, is_final, relic(_relic_modifiers), synergy(pre_roll), buffs(_buff_modifiers), probabilities,
--   cost(원래 비용), actual_cost(이번에 낼 골드), free_source, is_affordable
create function public._enhance_plan(p_user uuid, p_is_timed_active boolean) returns jsonb
language plpgsql stable security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_level integer;
  v_is_final boolean;
  v_relic jsonb;
  v_synergy jsonb;
  v_buffs jsonb;
  v_cost bigint;
  v_free_source text;
begin
  select * into v_save from public.game_saves g where g.player_id = p_user;
  v_level := v_save.equipment_state ->> 'current_level';
  if (v_level < 100) is not true then
    return null;
  end if;

  v_is_final := v_level = 99;
  v_relic := public._relic_modifiers(p_user, case when v_is_final then 'final_enhance' else 'enhance' end, v_save.current_combo);
  v_buffs := public._buff_modifiers(p_user, v_is_final, p_is_timed_active);
  v_cost := public._enhance_cost((public._enhance_rule(p_user, 'enhance_costs', v_level) ->> 'cost')::bigint, v_relic);
  v_synergy := public._synergy_apply(p_user, 'pre_roll', jsonb_build_object('synergy', v_relic -> 'synergy', 'is_final', v_is_final,
    'b05_available', v_buffs ? 'B05', 'combo_before', v_save.current_combo, 'has_r12', (v_relic -> 'free_sources') ? 'R12', 'cost', v_cost));
  v_free_source := public._enhance_free_source(v_is_final, v_relic -> 'free_sources', (v_synergy ->> 'is_free')::boolean, v_save.current_gold, v_cost);

  return jsonb_build_object('equipment_id', v_save.equipment_state -> 'instance_id', 'level', v_level, 'is_final', v_is_final,
    'relic', v_relic, 'synergy', v_synergy, 'buffs', v_buffs,
    'probabilities', public._enhance_probabilities(public._enhance_rule(p_user, 'enhance_probabilities', v_level),
      public._enhance_rule(p_user, 'enhance_config', 0), v_relic, v_synergy, v_buffs),
    'cost', v_cost, 'actual_cost', case when v_free_source is null then v_cost else 0 end, 'free_source', v_free_source,
    'is_affordable', v_free_source is not null or v_save.current_gold >= v_cost);
end $$;

-- 다음 강화의 확률과 비용. 회차가 끝났거나 강화할 장비가 없으면 null이다.
create function public._enhance_preview(p_user uuid) returns jsonb
language plpgsql stable security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_plan jsonb;
begin
  select g.* into v_save from public.game_saves g join public.game_runs r on r.run_id = g.run_id
    where g.player_id = p_user and r.status = 'in_progress';
  v_plan := public._enhance_plan(p_user, true);
  if v_save.player_id is null or v_plan is null then
    return null;
  end if;
  return jsonb_build_object('equipment_id', v_plan -> 'equipment_id', 'level', v_plan -> 'level', 'is_final', v_plan -> 'is_final',
    'probabilities', v_plan #> '{probabilities,final}', 'steps', v_plan #> '{probabilities,steps}',
    'cost', v_plan -> 'cost', 'is_free', v_plan ->> 'free_source' is not null, 'free_source', v_plan -> 'free_source',
    'is_affordable', v_plan -> 'is_affordable', 'emergency_free_available', (v_plan #> '{relic,free_sources}') ? 'R08',
    -- 10단위 단계에 처음 도전하면 타격 전에 특수 연출을 보인다. 99강은 전용 연출을 쓴다.
    'is_special_attempt', ((v_plan ->> 'level')::integer + 1) % 10 = 0 and not (v_plan ->> 'is_final')::boolean
      and not v_save.equipment_state -> 'special_attempt_history' @> to_jsonb((v_plan ->> 'level')::integer + 1),
    -- B02가 만료되면 화면이 서버에 묻지 않고 이 값으로 바꾼다. B02가 없으면 null이다.
    'without_timed', case when (v_plan -> 'buffs') ? 'B02' then (select jsonb_build_object('probabilities', p #> '{probabilities,final}',
      'steps', p #> '{probabilities,steps}') from public._enhance_plan(p_user, false) p) end);
end $$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p
    where p.pronamespace = 'public'::regnamespace and (p.proname like '\_enhance\_%' or p.proname = '_buff_modifiers') loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
