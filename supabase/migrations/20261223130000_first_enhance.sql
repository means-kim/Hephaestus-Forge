-- FLW-22: 계정의 첫 유효 강화(T01)는 0G 일반 성공이다.
--
-- 완료는 player_progress.tutorial_state의 {"completed": ["T01"]}에 강화 RPC만 기록한다. 다른 안내의 완료를 저장하는 함수는 T01을 더하거나 지우지 않는다.

-- 이 규칙이 생기기 전에 이미 강화한 계정은 첫 강화를 마친 것으로 본다.
insert into public.player_progress (player_id, tutorial_state)
  select s.player_id, '{"completed": ["T01"]}' from public.player_statistics s where s.total_attempts > 0
  on conflict (player_id) do update set tutorial_state = player_progress.tutorial_state || excluded.tutorial_state;

create function public._enhance_is_first(p_user uuid) returns boolean
language sql stable set search_path = '' as $$
  select not exists (select 1 from public.player_progress p where p.player_id = p_user and p.tutorial_state -> 'completed' @> '["T01"]');
$$;
revoke all on function public._enhance_is_first(uuid) from public, anon, authenticated;

-- 첫 강화의 예외를 더했다. 나머지는 20261222190000_enhance_probability.sql과 같다.
create or replace function public._enhance_plan(p_user uuid, p_is_timed_active boolean) returns jsonb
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
  v_plan jsonb;
  v_rates jsonb;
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

  v_plan := jsonb_build_object('equipment_id', v_save.equipment_state -> 'instance_id', 'level', v_level, 'is_final', v_is_final,
    'relic', v_relic, 'synergy', v_synergy, 'buffs', v_buffs,
    'probabilities', public._enhance_probabilities(public._enhance_rule(p_user, 'enhance_probabilities', v_level),
      public._enhance_rule(p_user, 'enhance_config', 0), v_relic, v_synergy, v_buffs),
    'cost', v_cost, 'actual_cost', case when v_free_source is null then v_cost else 0 end, 'free_source', v_free_source,
    'is_affordable', v_free_source is not null or v_save.current_gold >= v_cost);
  -- T01은 비용과 판정 규칙보다 먼저 적용한다. 버프와 다른 무료 강화를 쓰지 않는다.
  if not v_is_final and public._enhance_is_first(p_user) then
    v_rates := public._enhance_round_rates(0, 1, 0, 0, 0);
    return v_plan || jsonb_build_object('buffs', '{}'::jsonb, 'actual_cost', 0, 'free_source', 'T01', 'is_affordable', true,
      'probabilities', jsonb_build_object('final', v_rates, 'used_buff_ids', '[]'::jsonb,
        'steps', (select jsonb_agg(s || v_rates) from jsonb_array_elements(v_plan #> '{probabilities,steps}') s)));
  end if;
  return v_plan;
end $$;

-- 첫 강화가 확정되면 같은 거래에서 T01을 완료하고, 다음 강화의 비용과 확률을 다시 보낸다.
create or replace function public._handle_enhance_equipment(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_output jsonb := public._enhance_attempt(p_player_id, p_payload, false);
  v_is_first constant boolean := coalesce(v_output #>> '{result,free_source}' = 'T01', false);
begin
  if v_is_first then
    insert into public.player_progress (player_id, tutorial_state) values (p_player_id, '{"completed": ["T01"]}')
      on conflict (player_id) do update set tutorial_state = player_progress.tutorial_state
        || jsonb_build_object('completed', coalesce(player_progress.tutorial_state -> 'completed', '[]') || '["T01"]');
    v_output := jsonb_set(v_output, '{state_changes,enhance}', public._enhance_state(p_player_id));
  end if;
  return jsonb_set(v_output, '{result,is_tutorial_adjusted}', to_jsonb(v_is_first));
end $$;

-- 첫 강화가 남아 있으면 골드와 관계없이 강화할 수 있다. 판정에는 무료 강화가 하나 있는 것(SB02)과 같으므로 그 값을 쓴다.
create or replace function public._flow_evaluate(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select public._flow_judge(case when c.is_first then c.context || '{"has_synergy_free": true}' else c.context end)
    from (select public._flow_context(p_user) as context, public._enhance_is_first(p_user) as is_first) c;
$$;
