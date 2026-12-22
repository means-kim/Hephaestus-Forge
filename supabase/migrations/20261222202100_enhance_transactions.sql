-- ENH-11~21: 강화 거래
--
--   enhance_equipment {"equipment_id", "buff_timer"}: 0~98강. buff_timer는 _buff_sync_timer의 표본이고 B02가 없으면 null이다.
--   enhance_final {"equipment_id", "attempt_id", "buff_timer"}: 99강. 1.5초 홀드를 끝냈을 때만 부른다.
--   update_target_level {"target_level", "is_enabled"}
--   _enhance_state(p_user): 강화 상태가 바뀐 모든 응답의 state_changes.enhance
-- 회생 판정, 회차 마감, 최초 무료 성공(T01)은 게임 진행 작업에서, 분석 로그는 ANA-08에서 더한다.
-- 안전 구간을 주는 유물은 아직 없으므로 하락 하한은 0이다.

create function public._enhance_state(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('combo', g.current_combo, 'paused_equipment_id', g.play_state -> 'paused_equipment_id',
      'consecutive_failure_count', coalesce((g.play_state ->> 'consecutive_failure_count')::integer, 0),
      'attempt_count', coalesce((r.run_statistics ->> 'attempt_count')::bigint, 0),
      'free_attempt_count', coalesce((r.run_statistics ->> 'free_attempt_count')::bigint, 0),
      'target_level', p.target_level, 'target_enabled', coalesce(p.target_enabled, false), 'preview', public._enhance_preview(p_user))
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
      left join public.player_progress p on p.player_id = g.player_id
    where g.player_id = p_user;
$$;

-- 강화할 수 있는 상태인지 검사한다. 문제가 있으면 거절한다.
create function public._enhance_check(p_save public.game_saves, p_payload jsonb, p_is_final boolean) returns void
language plpgsql set search_path = '' as $$
declare
  v_id uuid := (public._sell_read_ids(jsonb_build_array(p_payload -> 'equipment_id')))[1];
  v_level integer := p_save.equipment_state ->> 'current_level';
  v_paused_id uuid := p_save.play_state ->> 'paused_equipment_id';
begin
  if p_save.ending_phase is not null then
    raise exception using errcode = 'P0001', message = 'INVALID_GAME_STATE';
  end if;
  if v_level is null then
    raise exception using errcode = 'P0001', message = 'NO_ACTIVE_EQUIPMENT', hint = 'INVALID_EQUIPMENT';
  end if;
  if (p_save.equipment_state ->> 'instance_id')::uuid <> v_id then
    raise exception using errcode = 'P0001', message = 'NOT_ACTIVE_EQUIPMENT', hint = 'INVALID_EQUIPMENT';
  end if;
  if v_level = 100 then
    raise exception using errcode = 'P0001', message = 'MAX_LEVEL_REACHED', hint = 'INVALID_GAME_STATE';
  end if;
  if p_is_final then
    -- 시도 ID의 모양을 검사한다.
    perform public._sell_read_ids(jsonb_build_array(p_payload -> 'attempt_id'));
    if (v_level = 99 and v_paused_id = v_id) is not true then
      raise exception using errcode = 'P0001', message = 'NOT_READY_FOR_FINAL', hint = 'INVALID_GAME_STATE';
    end if;
  elsif v_level = 99 or v_paused_id = v_id then
    raise exception using errcode = 'P0001', message = 'ENHANCE_PAUSED', hint = 'INVALID_GAME_STATE';
  end if;
  -- 정상 화면은 0.2초 간격을 지킨다. 통신 지연의 차이를 감안해 절반보다 짧을 때만 막는다.
  if exists (select 1 from public.processed_requests q where q.player_id = p_save.player_id and q.processed_at > now() - interval '0.1 seconds'
      and q.request_type in ('enhance_equipment', 'enhance_final') and (q.response_data ->> 'success')::boolean) then
    raise exception using errcode = 'P0001', message = 'ENHANCE_COOLDOWN';
  end if;
end $$;

-- 확률대로 결과 하나를 뽑는다. 확정 대성공은 확률이 100%이므로 따로 다루지 않는다.
create function public._enhance_roll(p_rates jsonb) returns text
language plpgsql set search_path = '' as $$
declare
  v_roll numeric := random();
  v_rate numeric;
  v_key text;
  v_result text;
begin
  foreach v_key in array array['great_success', 'success', 'failure', 'slip', 'great_failure', 'destroy'] loop
    v_rate := p_rates ->> v_key;
    continue when v_rate = 0;
    v_result := v_key;
    v_roll := v_roll - v_rate;
    exit when v_roll < 0;
  end loop;
  return v_result;
end $$;

-- 결과의 단계 변동량. 대성공과 대실패는 가중치로 뽑는다.
create function public._enhance_roll_delta(p_user uuid, p_result text) returns integer
language plpgsql set search_path = '' as $$
declare
  v_delta integer;
begin
  if p_result not in ('great_success', 'great_failure') then
    return case p_result when 'success' then 1 when 'slip' then -1 else 0 end;
  end if;
  select d ->> 'level_delta' into strict v_delta
    from generate_series(0, 7) i cross join lateral public._enhance_rule(p_user, 'enhance_level_deltas', i) d
    where d ->> 'result_type' = p_result
    order by -ln(1 - random()) / (d ->> 'weight')::float8 limit 1;
  return v_delta;
end $$;

-- 결과를 뽑고 보호까지 적용한다. 저장은 바꾸지 않는다.
--   result(최초 판정), rolled_delta, level_after(실제 파괴면 파괴 직전 단계), is_broken, used_buff_ids,
--   protection(_relic_protect), source_id(방어한 유물, 시너지 또는 버프. 없으면 null), resolution(시너지 resolve)
create function public._enhance_judge(p_user uuid, p_plan jsonb, p_combo integer) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_id constant uuid := p_plan ->> 'equipment_id';
  v_level constant integer := p_plan ->> 'level';
  v_is_final constant boolean := p_plan ->> 'is_final';
  v_buffs constant jsonb := p_plan -> 'buffs';
  v_result constant text := public._enhance_roll(p_plan #> '{probabilities,final}');
  v_delta constant integer := public._enhance_roll_delta(p_user, v_result);
  v_after integer := v_level;
  v_used jsonb := p_plan #> '{probabilities,used_buff_ids}';
  v_protection jsonb := '{"protected": false}';
  v_drop_source text;
  v_is_broken boolean := false;
  v_resolution jsonb;
begin
  case v_result
    when 'great_success' then
      v_after := least(99, v_level + v_delta + (p_plan #>> '{relic,additional_level}')::numeric::integer
        + coalesce((v_buffs #>> '{B06,value}')::integer, 0));
      if v_buffs ? 'B06' then
        v_used := v_used || jsonb_build_array(v_buffs #> '{B06,instance_id}');
      end if;
    when 'success' then
      -- 100강은 최종 강화로만 도달한다.
      v_after := case when v_is_final then 100 else least(99, v_level + 1 + coalesce((v_buffs #>> '{B07,value}')::integer, 0)) end;
    when 'destroy' then
      v_protection := public._relic_protect(p_user, 'break', v_id, v_level, v_is_final);
      v_is_broken := not (v_protection ->> 'protected')::boolean;
      if v_protection ->> 'type' = 'replace_drop' then
        v_after := greatest(0, v_level - (v_protection ->> 'drop_level')::integer);
      end if;
    else
      v_after := greatest(0, v_level + v_delta);
  end case;

  -- 하락은 S04, R16, B08 순서로 처음 방어한 하나만 쓴다. S04는 resolve가 처리한다.
  if v_result in ('slip', 'great_failure') and v_after < v_level then
    if not (p_plan #> '{relic,synergy,modifiers}') @> '[{"effect_type": "prevent_drop"}]' then
      v_protection := public._relic_protect(p_user, 'drop', v_id, v_level, false);
      if not (v_protection ->> 'protected')::boolean and v_buffs ? 'B08' then
        v_drop_source := 'B08';
        v_used := v_used || jsonb_build_array(v_buffs #> '{B08,instance_id}');
      end if;
    end if;
  end if;

  v_resolution := public._synergy_apply(p_user, 'resolve', jsonb_build_object('synergy', p_plan #> '{relic,synergy}', 'is_final', v_is_final,
    'result', v_result, 'combo_before', p_combo, 'protection', v_protection, 'drop_source', v_drop_source, 'is_real_break', v_is_broken,
    'level_before', v_level, 'base_initial_level', public._equipment_initial_level(p_user)));
  if (v_resolution ->> 'drop_prevented')::boolean then
    v_after := v_level;
    v_drop_source := coalesce(v_drop_source, v_protection ->> 'relic_id', 'S04');
  end if;
  return jsonb_build_object('result', v_result, 'rolled_delta', v_delta, 'level_after', v_after, 'is_broken', v_is_broken, 'used_buff_ids', v_used,
    'protection', v_protection, 'source_id', coalesce(v_drop_source, v_protection ->> 'relic_id'), 'resolution', v_resolution);
end $$;

-- 파괴된 장비를 새 장비로 바꾸고 파괴 보상을 준다. {"buff_events", "codex_events", "new_equipment_id"}를 돌려준다.
create function public._enhance_replace_broken(p_user uuid, p_equipment jsonb, p_inherited_level integer, p_is_s04_active boolean) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_id constant uuid := p_equipment ->> 'instance_id';
  v_events jsonb := public._buff_clear_destruction(p_user, 'destroyed');
  v_new_id jsonb;
  v_reward jsonb;
begin
  perform public._synergy_remove_equipment(p_user, v_id);
  perform public._equipment_delete(p_user, array[v_id]);
  v_new_id := public._equipment_create(p_user, p_inherited_level) #> '{active_equipment,instance_id}';
  v_reward := public._buff_generate(p_user, (p_equipment ->> 'current_level')::integer, (p_equipment ->> 'initial_level')::integer, p_is_s04_active);
  return jsonb_build_object('buff_events', v_events || (v_reward -> 'events'), 'codex_events', v_reward -> 'codex_events', 'new_equipment_id', v_new_id);
end $$;

-- 목표 단계를 직접 통과한 장비를 보관한다. 보관함이 가득 찼으면 판다. 해당하지 않으면 null이다.
create function public._enhance_auto_action(p_user uuid, p_equipment_id uuid, p_from integer, p_to integer) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_slot integer;
  v_sale jsonb;
begin
  -- 99강은 목표와 관계없이 최종 강화를 기다린다.
  if p_to >= 99 or not exists (select 1 from public.player_progress p
      where p.player_id = p_user and p.target_enabled and p.target_level between p_from + 1 and p_to) then
    return null;
  end if;
  if not public._equipment_is_profitable(p_user, p_equipment_id) then
    return null;
  end if;
  v_slot := public._storage_first_empty_slot(p_user);
  if v_slot is not null then
    return jsonb_build_object('type', 'stored') || public._storage_store_active(p_user, v_slot);
  end if;
  v_sale := public._sell_core(p_user, 'auto', array[p_equipment_id]) -> 'result';
  return jsonb_build_object('type', 'sold', 'sale', v_sale, 'new_equipment_id', v_sale -> 'new_equipment_id', 'buff_events', v_sale -> 'buff_events');
end $$;

-- 강화 한 번을 처리한다. 응답의 자세한 모양은 강화 ADR의 "구현 계약 (강화 거래)"에 있다.
create function public._enhance_attempt(p_user uuid, p_payload jsonb, p_is_final boolean) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_save constant public.game_saves := public._equipment_lock(p_user);
  v_equipment constant jsonb := v_save.equipment_state;
  v_level constant integer := v_equipment ->> 'current_level';
  v_id constant uuid := v_equipment ->> 'instance_id';
  v_plan jsonb;
  v_judged jsonb;
  v_result text;
  v_after integer;
  v_is_broken boolean;
  v_combo integer;
  v_cost bigint;
  v_refund bigint := 0;
  v_used_ids uuid[];
  v_buff_events jsonb;
  v_codex_ids text[];
  v_codex_events jsonb := '[]';
  v_change jsonb := '{}';
  v_synergy jsonb;
  v_relics jsonb;
  v_auto jsonb;
  v_special jsonb;
  v_state jsonb;
begin
  -- 1. 입력 시점의 조건을 고정한다.
  perform public._enhance_check(v_save, p_payload, p_is_final);
  v_buff_events := public._buff_sync_timer(p_user, p_payload -> 'buff_timer');
  v_plan := public._enhance_plan(p_user, true);
  if not (v_plan ->> 'is_affordable')::boolean then
    raise exception using errcode = 'P0001', message = 'INSUFFICIENT_GOLD';
  end if;
  v_judged := public._enhance_judge(p_user, v_plan, v_save.current_combo);
  v_result := v_judged ->> 'result';
  v_after := v_judged ->> 'level_after';
  v_is_broken := v_judged ->> 'is_broken';
  v_combo := v_judged #>> '{resolution,combo_after}';
  v_used_ids := array(select u::uuid from jsonb_array_elements_text(v_judged -> 'used_buff_ids') u);

  -- 2. 비용을 내고, 돈을 낸 대성공이면 일부를 돌려받는다.
  v_cost := v_plan ->> 'actual_cost';
  if v_cost > 0 then
    perform public._currency_spend(p_user, 'gold', v_cost, 'enhancement_cost');
    if v_result = 'great_success' then
      v_refund := public._currency_earn(p_user, 'gold',
        round(v_cost * (public._enhance_rule(p_user, 'enhance_config', 0) ->> 'great_success_refund_rate')::numeric)::bigint, 'great_success_refund') ->> 'actual';
    end if;
  end if;

  -- 3. 장비와 버프를 정산한다.
  v_special := case when (v_level + 1) % 10 = 0 and not v_equipment -> 'special_attempt_history' @> to_jsonb(v_level + 1)
    then jsonb_build_array(v_level + 1) else '[]' end;
  if v_is_broken then
    v_buff_events := v_buff_events || public._buff_consume(p_user, v_used_ids, null);
    v_change := public._enhance_replace_broken(p_user, v_equipment, (v_judged #>> '{resolution,inherited_level}')::integer,
      (v_plan #> '{relic,synergy,modifiers}') @> '[{"effect_type": "prevent_drop"}]');
    v_buff_events := v_buff_events || (v_change -> 'buff_events');
    v_codex_events := v_change -> 'codex_events';
  else
    v_change := public._equipment_apply_enhance(p_user, v_id, v_level, v_after, v_judged #>> '{protection,relic_id}');
    v_special := v_change -> 'special_boundaries';
    v_buff_events := v_buff_events || public._buff_consume(p_user, v_used_ids, v_after);
    -- 자동 보관과 판매보다 먼저 등록한다.
    v_codex_ids := public._codex_register_equipment(p_user, v_level, (v_equipment ->> 'initial_level')::integer, v_after, false);
    if cardinality(v_codex_ids) > 0 then
      v_codex_events := public._codex_finalize(p_user, v_codex_ids) -> 'codex_events';
    end if;
  end if;

  -- 4. 시너지 대기 효과와 유물을 정산한다. 시작 시점의 값을 쓴다.
  v_synergy := public._synergy_apply(p_user, 'commit', jsonb_build_object('synergy', v_plan #> '{relic,synergy}', 'is_final', p_is_final,
    'b05_available', (v_plan -> 'buffs') ? 'B05', 'combo_before', v_save.current_combo, 'has_r12', (v_plan #> '{relic,free_sources}') ? 'R12',
    'cost', v_plan -> 'cost', 'resolution', v_judged -> 'resolution', 'new_equipment_id', v_change -> 'new_equipment_id'));
  v_relics := public._relic_after_action(p_user, 'enhance', jsonb_build_object('is_final', p_is_final, 'result', v_result, 'is_real_break', v_is_broken,
    'equipment_id', v_id, 'protection', v_judged -> 'protection', 'drop_prevented', v_judged #> '{resolution,drop_prevented}',
    'preserve_protection', v_judged #> '{resolution,preserve_protection}', 'free_source', v_plan -> 'free_source', 'paid_gold', v_cost));

  -- 5. 자동 처리 전에 기록한다. 방어한 결과는 연속 실패를 바꾸지 않는다.
  perform public._run_record_enhance(p_user, v_after, v_combo, v_result, v_is_broken, p_is_final);
  update public.game_saves g set play_state = g.play_state || jsonb_build_object(
      'paused_equipment_id', case when (g.equipment_state ->> 'current_level')::integer = 99 then g.equipment_state -> 'instance_id' end,
      'consecutive_failure_count', case when v_is_broken or v_result in ('success', 'great_success') then 0
        else coalesce((g.play_state ->> 'consecutive_failure_count')::integer, 0) + (v_judged ->> 'source_id' is null)::integer end)
    where g.player_id = p_user;
  perform public._currency_add_statistic(v_save.run_id, 'attempt_count', 1);
  if v_plan ->> 'free_source' is not null then
    perform public._currency_add_statistic(v_save.run_id, 'free_attempt_count', 1);
  end if;
  if not v_is_broken then
    v_auto := public._enhance_auto_action(p_user, v_id, v_level, v_after);
    v_buff_events := v_buff_events || coalesce(v_auto -> 'buff_events', '[]');
  end if;

  -- 6. 모든 처리가 끝난 상태로 응답을 만든다.
  select public._equipment_snapshot(p_user) || jsonb_build_object('currency', public._currency_snapshot(p_user), 'relics', public._relic_snapshot(p_user),
      'synergy', public._synergy_active(p_user), 'buffs', public._buff_snapshot(p_user), 'enhance', public._enhance_state(p_user),
      'run', jsonb_build_object('highest_level', g.highest_level, 'forge_stage', g.forge_stage))
    into v_state from public.game_saves g where g.player_id = p_user;
  if v_codex_events <> '[]' or coalesce((v_auto #>> '{sale,is_shop_refreshed}')::boolean, false) then
    v_state := v_state || jsonb_build_object('shop', public._shop_snapshot(p_user));
  end if;
  -- 이미 등록한 버프도 새 레벨을 얻을 수 있으므로 파괴되면 도감을 항상 보낸다.
  if v_state ? 'shop' or v_is_broken then
    v_state := v_state || jsonb_build_object('codex', public._codex_snapshot(p_user));
  end if;

  return jsonb_build_object('state_changes', v_state, 'result', jsonb_build_object(
    'equipment_id', v_id, 'attempt_id', p_payload -> 'attempt_id', 'is_final', p_is_final, 'is_cleared', v_after = 100,
    'initial_result', v_result, 'final_result', case when v_judged ->> 'source_id' is null then v_result
      when v_judged #>> '{protection,type}' = 'replace_drop' then 'replaced_drop' else 'protected' end,
    'level_before', v_level, 'level_after', v_after, 'rolled_delta', v_judged -> 'rolled_delta', 'applied_delta', v_after - v_level,
    'actual_cost', v_cost, 'refund_gold', v_refund, 'is_free', v_plan ->> 'free_source' is not null, 'free_source', v_plan -> 'free_source',
    'previous_combo', v_save.current_combo, 'new_combo', v_combo,
    'protection', case when v_judged ->> 'source_id' is not null then jsonb_build_object('source_id', v_judged -> 'source_id',
      'type', coalesce(v_judged #>> '{protection,type}', 'drop_nullify'), 'relic_id', v_judged #> '{protection,relic_id}',
      'slot_index', v_judged #> '{protection,slot_index}', 'drop_level', coalesce((v_judged #>> '{protection,drop_level}')::integer, 0)) end,
    'is_destroyed', v_is_broken, 'new_equipment_id', coalesce(v_change -> 'new_equipment_id', v_auto -> 'new_equipment_id'),
    'inherited_level', v_judged #> '{resolution,inherited_level}',
    'evolution', jsonb_build_object('is_evolution', coalesce((v_change ->> 'appearance_changed')::boolean, false),
      'first_reached_indices', coalesce(v_change -> 'first_reached_indices', '[]'), 'is_grade_changed', coalesce((v_change ->> 'grade_changed')::boolean, false)),
    -- 99강의 최종 도전은 전용 연출을 쓴다.
    'special', jsonb_build_object('boundaries', v_special, 'is_pre_strike', not p_is_final and v_special @> to_jsonb(v_level + 1)),
    'auto_action', coalesce(v_auto, case when v_after = 99 and not v_is_broken then '{"type": "paused"}'::jsonb end),
    'relic_changes', v_relics, 'synergy_changes', jsonb_build_object('consumed', v_synergy -> 'consumed', 'granted', v_synergy -> 'granted'),
    'buff_events', v_buff_events, 'codex_events', v_codex_events));
end $$;

create function public._handle_enhance_equipment(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language sql set search_path = '' as $$
  select public._enhance_attempt(p_player_id, p_payload, false);
$$;

create function public._handle_enhance_final(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language sql set search_path = '' as $$
  select public._enhance_attempt(p_player_id, p_payload, true);
$$;

-- 목표를 저장한다. 이미 목표를 넘은 장비를 옮기거나 99강의 정지를 풀지 않는다.
create function public._handle_update_target_level(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_config constant jsonb := public._enhance_rule(p_player_id, 'enhance_config', 0);
  v_target numeric;
  v_is_enabled boolean;
begin
  if jsonb_typeof(p_payload -> 'is_enabled') is distinct from 'boolean' or jsonb_typeof(p_payload -> 'target_level') not in ('number', 'null') then
    raise exception using errcode = 'P0001', message = 'INVALID_REQUEST';
  end if;
  v_target := p_payload ->> 'target_level';
  v_is_enabled := p_payload ->> 'is_enabled';
  -- 끌 때만 목표를 비울 수 있다.
  if (v_target = trunc(v_target) and v_target between (v_config ->> 'min_target_level')::integer and (v_config ->> 'max_target_level')::integer) is not true
      and (v_is_enabled or v_target is not null) then
    raise exception using errcode = 'P0001', message = 'INVALID_TARGET_LEVEL', hint = 'INVALID_REQUEST';
  end if;
  insert into public.player_progress (player_id, target_level, target_enabled) values (p_player_id, v_target, v_is_enabled)
    on conflict (player_id) do update set target_level = excluded.target_level, target_enabled = excluded.target_enabled;
  return jsonb_build_object('result', '{}'::jsonb, 'state_changes', jsonb_build_object('enhance', public._enhance_state(p_player_id)));
end $$;

create function public.enhance_equipment(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('enhance_equipment', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

create function public.enhance_final(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('enhance_final', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

create function public.update_target_level(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('update_target_level', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace
      and (p.proname like '\_enhance\_%' or p.proname in ('_handle_enhance_equipment', '_handle_enhance_final', '_handle_update_target_level',
        'enhance_equipment', 'enhance_final', 'update_target_level')) loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
grant execute on function public.enhance_equipment(uuid, uuid, uuid, bigint, jsonb) to authenticated;
grant execute on function public.enhance_final(uuid, uuid, uuid, bigint, jsonb) to authenticated;
grant execute on function public.update_target_level(uuid, uuid, uuid, bigint, jsonb) to authenticated;
