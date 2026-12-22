-- ENH-01~04: 강화 규칙과 회차 상태 초기화 함수
--
-- 0~98강의 확률과 비용 배율은 임시값(is_placeholder)이다. 99강의 확률과 무료 비용은 확정값이다.
--   _enhance_init_run(p_user): start_game에서 회차 시작 때 부른다. player_progress의 목표 설정은 바꾸지 않는다.
--   _enhance_reset_combo(p_user): 활성 장비가 판매·보관·교체로 바뀐 뒤에 부른다. 새 활성 장비가 99강이면 그 장비로 다시 정지한다.

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_data) values ('0.1.0', 'enhancement', 'enhance_config',
  '{"min_level": 0, "max_level": 100, "base_cost": 10, "cost_growth_rate": 1.1, "cost_section_interval": 10, "great_success_refund_rate": 0.3,
    "min_success_rate": 0.40, "max_success_rate": 0.95, "synergy_max_success_rate": 0.98, "max_destroy_rate": 0.20,
    "final_success_rate": 0.80, "final_destroy_rate": 0.20, "final_max_success_rate": 0.95, "final_min_destroy_rate": 0.05,
    "min_target_level": 1, "max_target_level": 99, "input_cooldown": 0.2, "evolution_cooldown": 0.5, "hammer_strike_time": 0.08,
    "special_interval": 10, "special_effect_duration": 0.8}');

-- 기준점 사이는 직선으로 잇고 0.0001 단위로 반올림한다. 합계 오차는 실패에서 맞춘다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  with anchors (level, great_success, success, slip, great_failure, destroy) as (values
    (0, 0.05, 0.90, 0.00, 0.00, 0.00), (20, 0.05, 0.70, 0.06, 0.01, 0.01), (30, 0.05, 0.65, 0.08, 0.02, 0.02), (50, 0.05, 0.55, 0.12, 0.05, 0.03),
    (60, 0.05, 0.50, 0.12, 0.04, 0.05), (80, 0.05, 0.40, 0.15, 0.06, 0.08), (98, 0.05, 0.35, 0.15, 0.08, 0.12)),
  sections as (select a.*, lead(a.level) over w as next_level, lead(a.great_success) over w as next_great_success, lead(a.success) over w as next_success,
      lead(a.slip) over w as next_slip, lead(a.great_failure) over w as next_great_failure, lead(a.destroy) over w as next_destroy
    from anchors a window w as (order by a.level)),
  rates as (select l as level, round(s.great_success + (s.next_great_success - s.great_success) * t, 4) as great_success,
      round(s.success + (s.next_success - s.success) * t, 4) as success, round(s.slip + (s.next_slip - s.slip) * t, 4) as slip,
      round(s.great_failure + (s.next_great_failure - s.great_failure) * t, 4) as great_failure, round(s.destroy + (s.next_destroy - s.destroy) * t, 4) as destroy
    from sections s cross join lateral generate_series(s.level, case s.next_level when 98 then 98 else s.next_level - 1 end) l
      cross join lateral (select (l - s.level)::numeric / (s.next_level - s.level)) p (t)
    where s.next_level is not null
    union all select 99, 0, 0.80, 0, 0, 0.20)
  select '0.1.0', 'enhancement', 'enhance_probabilities', r.level, jsonb_build_object('level', r.level, 'great_success', r.great_success, 'success', r.success,
    'failure', 1 - r.great_success - r.success - r.slip - r.great_failure - r.destroy, 'slip', r.slip, 'great_failure', r.great_failure,
    'destroy', r.destroy, 'is_placeholder', r.level < 99) from rates r;

-- 비용은 round(10 × 1.1^단계 × 구간 배율)이다. 누적 비용은 그 단계에 오기까지의 합이며 판매가 같은 값을 쓴다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'enhancement', 'enhance_costs', c.level, jsonb_build_object('level', c.level, 'section_multiplier', 1.0, 'cost', c.cost,
      'cumulative_cost', coalesce(sum(c.cost) over (order by c.level rows between unbounded preceding and 1 preceding), 0), 'is_placeholder', c.level < 99)
    from (select l as level, case l when 99 then 0 else round(10 * 1.1::numeric ^ l)::bigint end as cost from generate_series(0, 99) l) c;

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'enhancement', 'enhance_level_deltas', d.i, jsonb_build_object('result_type', d.result_type, 'level_delta', d.delta, 'weight', d.weight)
  from (values (0, 'great_success', 2, 0.25), (1, 'great_success', 3, 0.25), (2, 'great_success', 4, 0.25), (3, 'great_success', 5, 0.25),
    (4, 'great_failure', -2, 0.50), (5, 'great_failure', -3, 0.30), (6, 'great_failure', -4, 0.15), (7, 'great_failure', -5, 0.05)) d (i, result_type, delta, weight);

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'enhancement', 'enhance_combo_tiers', t.tier, jsonb_build_object('min_combo', t.min_combo, 'tier', t.tier, 'is_placeholder', true)
  from (values (0, 0), (1, 3), (2, 5), (3, 7), (4, 10)) t (tier, min_combo);

create function public._enhance_init_run(p_user uuid) returns void
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid := public._run_assert_in_progress(p_user);
begin
  update public.game_saves g set current_combo = 0,
      play_state = g.play_state || '{"paused_equipment_id": null, "consecutive_failure_count": 0}'
    where g.player_id = p_user;
  update public.game_runs r set run_statistics = r.run_statistics || '{"attempt_count": 0, "free_attempt_count": 0}'
    where r.run_id = v_run_id;
end $$;

create function public._enhance_reset_combo(p_user uuid) returns void
language plpgsql security definer set search_path = '' as $$
begin
  update public.game_saves g set current_combo = 0, play_state = g.play_state || jsonb_build_object('paused_equipment_id',
      case when (g.equipment_state ->> 'current_level')::integer = 99 then g.equipment_state -> 'instance_id' end)
    where g.player_id = p_user;
  if not found then
    raise exception using errcode = 'P0001', message = 'ENHANCE_NOT_INITIALIZED', hint = 'INVALID_GAME_STATE';
  end if;
end $$;

revoke all on function public._enhance_init_run(uuid) from public, anon, authenticated;
revoke all on function public._enhance_reset_combo(uuid) from public, anon, authenticated;
