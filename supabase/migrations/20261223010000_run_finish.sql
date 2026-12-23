-- FLW-10·11·26: 회차 마감, 클리어, 결과 확인
--
--   _run_finish(p_user, p_status): 진행 중인 회차를 game_over, abandoned, cleared, replaced 중 하나로 한 번만 마감한다.
--   _run_report(p_user): 아직 확인하지 않은 결과. start_game과 load_game의 result.run_result, 클리어한 enhance_final의 result.run_result로 나간다.
--   enhance_final의 payload에 "play_time": {"elapsed_ms", "active_ms"}를 함께 받는다. +100을 확정하는 순간의 엔딩 시간을 재기 위해서다.
--   update_ending_phase {"run_id", "phase"}: 요청의 run_id는 비운다. 끝난 회차라 공통 처리의 진행 중 검사를 통과하지 못하기 때문이다.
--     ending(엔딩 본편) → credits(크레딧) → result(결과 화면) → confirmed(타이틀로). 게임 오버와 포기는 result에서 시작한다.
--     다시 도전은 start_game이 저장을 새 회차로 바꾸면서 확인까지 끝낸다.
-- 게임 오버와 포기를 정하는 회생 판정은 다음 작업에서 이 함수를 부른다.

create or replace function public._run_finish(p_user uuid, p_status text) returns void
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid := public._run_assert_in_progress(p_user);
  v_run public.game_runs;
  v_before jsonb;
  v_after jsonb;
  v_records jsonb;
begin
  if (p_status in ('game_over', 'abandoned', 'cleared', 'replaced')) is not true then
    raise exception 'UNSUPPORTED_RUN_STATUS: %', p_status;
  end if;
  select * into strict v_run from public.game_runs r where r.run_id = v_run_id for update;
  v_before := v_run.initial_state -> 'statistics';

  -- 다른 누적 기록은 발생한 거래에서 이미 더했다. 교체는 어느 종료 횟수에도 넣지 않는다.
  update public.player_statistics s set
      total_game_overs = s.total_game_overs + (p_status = 'game_over')::integer,
      total_abandons = s.total_abandons + (p_status = 'abandoned')::integer,
      total_clears = s.total_clears + (p_status = 'cleared')::integer,
      -- 시작 연출이 생기면 그 시간을 뺀다. least는 null을 무시한다.
      fastest_clear_ms = case when p_status = 'cleared' then least(s.fastest_clear_ms, v_run.elapsed_ms) else s.fastest_clear_ms end,
      updated_at = now()
    where s.player_id = p_user returning to_jsonb(s) - 'player_id' - 'updated_at' into v_after;
  select coalesce(jsonb_agg(k order by i), '[]') into v_records
    from unnest(array['highest_level', 'max_combo', 'highest_sale_price']) with ordinality e (k, i)
    where (v_after ->> k)::bigint > coalesce((v_before ->> k)::bigint, 0);
  if p_status = 'cleared' and ((v_before ->> 'fastest_clear_ms')::bigint <= v_run.elapsed_ms) is not true then
    v_records := v_records || '["fastest_clear_ms"]';
  end if;

  update public.game_runs r set status = p_status, end_reason = p_status, ended_at = now(), statistics_applied = true,
      clear_ms = case when p_status = 'cleared' then r.elapsed_ms end,
      final_state = jsonb_build_object('gold', g.current_gold, 'ether', g.current_ether, 'level', g.current_level, 'highest_level', g.highest_level,
        'equipment_id', g.equipment_state -> 'equipment_id', 'forge_stage', g.forge_stage, 'relics', g.relic_state,
        'active_synergies', public._synergy_active(p_user) -> 'active_ids', 'codex_growth', public._codex_growth(p_user),
        'statistics', v_after, 'new_records', v_records)
    from public.game_saves g where g.player_id = p_user and r.run_id = v_run_id;
  -- 교체는 같은 거래에서 새 회차가 저장을 덮어쓴다.
  if p_status <> 'replaced' then
    perform public._buff_clear_destruction(p_user, 'run_ended');
    perform public._synergy_end_run(p_user);
    update public.game_saves g set ending_phase = case when p_status = 'cleared' then 'ending' else 'result' end where g.player_id = p_user;
  end if;
end $$;

-- 결과를 확인했거나 진행 중이면 null이다.
create function public._run_report(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('run_id', r.run_id, 'status', r.status, 'ending_phase', g.ending_phase, 'elapsed_ms', r.elapsed_ms, 'clear_ms', r.clear_ms,
      'statistics', r.run_statistics, 'initial_growth', r.initial_state -> 'codex_growth', 'final_state', r.final_state)
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
    where g.player_id = p_user and g.ending_phase in ('ending', 'credits', 'result');
$$;

create or replace function public._run_result(p_user uuid, p_buff_events jsonb default '[]') returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('run', public._run_summary(p_user), 'is_codex_complete', p.is_codex_complete, 'buff_events', p_buff_events,
      'run_result', public._run_report(p_user))
    from public.player_progress p where p.player_id = p_user;
$$;

create or replace function public._handle_enhance_final(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_output jsonb;
begin
  if nullif(p_payload -> 'play_time', 'null') is not null then
    perform public._play_save_time(p_player_id, p_run_id, p_payload -> 'play_time');
  end if;
  v_output := public._enhance_attempt(p_player_id, p_payload, true);
  if not (v_output #>> '{result,is_cleared}')::boolean then
    return v_output;
  end if;
  -- 도감과 성장까지 반영한 뒤 마감하고, 마감으로 바뀐 상태만 응답에서 바꾼다.
  perform public._run_finish(p_player_id, 'cleared');
  return jsonb_build_object('result', (v_output -> 'result') || jsonb_build_object('run_result', public._run_report(p_player_id)),
    'state_changes', (v_output -> 'state_changes') || jsonb_build_object('synergy', public._synergy_active(p_player_id),
      'buffs', public._buff_snapshot(p_player_id), 'enhance', public._enhance_state(p_player_id)));
end $$;

create function public._handle_update_ending_phase(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_phases constant text[] := array['ending', 'credits', 'result', 'confirmed'];
  v_run_id uuid := (public._sell_read_ids(jsonb_build_array(p_payload -> 'run_id')))[1];
  v_next integer := array_position(v_phases, p_payload ->> 'phase');
  v_current integer;
begin
  if p_run_id is not null or v_next is null then
    raise exception 'INVALID_REQUEST';
  end if;
  select array_position(v_phases, g.ending_phase) into v_current
    from public.game_saves g where g.player_id = p_player_id and g.run_id = v_run_id;
  -- 단계를 건너뛸 수 없다. 이미 지난 단계는 그대로 두고 지금 상태를 돌려준다.
  if v_current is null or v_next > v_current + 1 then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if v_next > v_current then
    update public.game_saves g set ending_phase = v_phases[v_next] where g.player_id = p_player_id;
  end if;
  return jsonb_build_object('result', public._run_result(p_player_id));
end $$;

create function public.update_ending_phase(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('update_ending_phase', false, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

revoke all on function public._run_report(uuid) from public, anon, authenticated;
revoke all on function public._handle_update_ending_phase(uuid, uuid, jsonb) from public, anon, authenticated;
revoke all on function public.update_ending_phase(uuid, uuid, uuid, bigint, jsonb) from public, anon;
grant execute on function public.update_ending_phase(uuid, uuid, uuid, bigint, jsonb) to authenticated;
