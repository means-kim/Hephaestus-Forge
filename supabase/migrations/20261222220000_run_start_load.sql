-- CORE-09·10: 새 회차 시작과 불러오기
--
--   start_game {"execution_id"}: 진행 중인 회차가 없으면 요청의 run_id를 비운다. 교체를 확인했으면 그 회차의 run_id와 버전을 보낸다.
--   load_game {"mode", "execution_id"}: 요청의 run_id를 항상 비운다.
--     check  타이틀 메뉴에 필요한 회차 요약만 돌려준다.
--     sync   화면이 어긋났을 때 진행 중인 상태를 그대로 돌려준다.
--     resume 이어하기. 실행 ID가 바뀌었으면 파괴 버프를 지우고 이어하기 횟수를 올린다.
--   두 RPC의 result는 {"run", "is_codex_complete", "buff_events"}이고 run이 없으면 null이다.
--   _run_state(p_user): 화면을 처음부터 그릴 때 쓰는 state_changes 전체
-- 회생 판정(_flow_evaluate)과 게임 오버·포기·클리어 마감은 게임 진행의 다음 작업에서 더한다.

insert into public.game_versions (version_id, schema_version, description, is_active)
  values ('0.1.0', 1, '개발 버전', true) on conflict (version_id) do nothing;

create function public._run_summary(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('run_id', r.run_id, 'status', r.status, 'balance_version_id', r.balance_version_id,
      'resume_count', r.resume_count, 'highest_level', g.highest_level, 'forge_stage', g.forge_stage)
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
    where g.player_id = p_user;
$$;

create function public._run_state(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select public._equipment_snapshot(p_user) || jsonb_build_object('currency', public._currency_snapshot(p_user), 'relics', public._relic_snapshot(p_user),
      'synergy', public._synergy_active(p_user), 'synergy_records', (
        select coalesce(jsonb_agg(jsonb_build_object('category', c.category, 'content_id', c.content_id, 'status', c.status, 'is_new', c.is_new)
            order by c.content_id), '[]')
          from public.codex_entries c where c.player_id = p_user and c.category = 'synergy'),
      'buffs', public._buff_snapshot(p_user), 'shop', public._shop_snapshot(p_user), 'codex', public._codex_snapshot(p_user),
      'enhance', public._enhance_state(p_user),
      'run', jsonb_build_object('highest_level', g.highest_level, 'forge_stage', g.forge_stage))
    from public.game_saves g where g.player_id = p_user;
$$;

create function public._run_result(p_user uuid, p_buff_events jsonb default '[]') returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('run', public._run_summary(p_user), 'is_codex_complete', p.is_codex_complete, 'buff_events', p_buff_events)
    from public.player_progress p where p.player_id = p_user;
$$;

-- 진행 중인 회차를 한 번만 마감하고 종료 당시의 요약을 남긴다. 지금은 새 게임으로 교체할 때만 쓴다.
-- 종료 횟수와 최단 시간은 게임 오버·포기·클리어를 만들 때(FLW-10) 여기에 더한다. 교체는 어느 횟수에도 넣지 않는다.
create function public._run_finish(p_user uuid, p_status text) returns void
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid := public._run_assert_in_progress(p_user);
begin
  if p_status is distinct from 'replaced' then
    raise exception 'UNSUPPORTED_RUN_STATUS: %', p_status;
  end if;
  update public.game_runs r set status = p_status, end_reason = p_status, ended_at = now(), statistics_applied = true,
      final_state = jsonb_build_object('gold', g.current_gold, 'ether', g.current_ether, 'level', g.current_level, 'highest_level', g.highest_level,
        'forge_stage', g.forge_stage, 'relics', g.relic_state, 'active_synergies', public._synergy_active(p_user) -> 'active_ids',
        'codex_growth', public._codex_growth(p_user))
    from public.game_saves g where g.player_id = p_user and r.run_id = v_run_id;
end $$;

create function public._handle_start_game(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_execution_id uuid := (public._sell_read_ids(jsonb_build_array(p_payload -> 'execution_id')))[1];
  v_run_id uuid := gen_random_uuid();
  v_version public.game_versions;
  v_balance_id text;
begin
  -- p_run_id가 있으면 공통 처리에서 진행 중인 회차인지와 버전을 이미 확인했다.
  if p_run_id is not null then
    perform public._run_finish(p_player_id, 'replaced');
  elsif exists (select 1 from public.game_runs r where r.player_id = p_player_id and r.status = 'in_progress') then
    raise exception using errcode = 'P0001', message = 'RUN_IN_PROGRESS', hint = 'INVALID_GAME_STATE';
  end if;

  select * into v_version from public.game_versions v where v.is_active order by v.released_at desc limit 1;
  select b.balance_version_id into v_balance_id from public.balance_versions b where b.is_active;
  if num_nulls(v_version.version_id, v_balance_id) > 0 then
    raise exception 'ACTIVE_VERSION_MISSING';
  end if;

  insert into public.game_runs (player_id, run_id, game_version_id, balance_version_id, initial_state)
    select p_player_id, v_run_id, v_version.version_id, v_balance_id,
        jsonb_build_object('statistics', to_jsonb(s) - 'player_id' - 'updated_at')
      from public.player_statistics s where s.player_id = p_player_id;
  -- 저장 버전은 공통 처리에서 이어서 올린다. 나머지 열은 표의 기본값으로 되돌린다.
  insert into public.game_saves as g (player_id, run_id, schema_version, game_state, current_gold, current_ether,
      current_level, highest_level, equipment_state, shop_state, play_state)
    values (p_player_id, v_run_id, v_version.schema_version, 'playing', 0, 0, 0, 0, '{}', '{}',
      jsonb_build_object('execution_id', v_execution_id))
    on conflict (player_id) do update set run_id = excluded.run_id, schema_version = excluded.schema_version, game_state = excluded.game_state,
      current_gold = 0, current_ether = 0, current_level = 0, highest_level = 0, current_combo = default, forge_stage = default,
      equipment_state = '{}', inventory_state = default, relic_state = default, destruction_buffs = default, pending_effects = default,
      shop_state = '{}', play_state = excluded.play_state, ending_phase = null;
  -- 이번 회차에 적용되는 성장. 결과 화면에서 종료 시점과 비교한다.
  update public.game_runs r set initial_state = r.initial_state || jsonb_build_object('codex_growth', public._codex_growth(p_player_id))
    where r.run_id = v_run_id;

  perform public._buff_init_run(p_player_id);
  perform public._synergy_init_run(p_player_id);
  perform public._relic_reset_run(p_player_id);
  perform public._codex_init_currency(p_player_id);
  perform public._enhance_init_run(p_player_id);
  perform public._equipment_init_run(p_player_id);
  perform public._codex_register_equipment(p_player_id, 0, 0, 0, true);
  perform public._shop_generate(p_player_id, 'initial', false);
  -- 첫 등록과 상품 발견까지 끝난 뒤의 완성 여부를 반영한다. 시작 화면에는 도감 완성 연출이 없다.
  perform public._codex_finalize(p_player_id, '{}');
  update public.player_statistics s set total_runs = s.total_runs + 1 where s.player_id = p_player_id;

  return jsonb_build_object('result', public._run_result(p_player_id), 'state_changes', public._run_state(p_player_id));
end $$;

create function public._handle_load_game(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_mode text := p_payload ->> 'mode';
  v_execution_id uuid := (public._sell_read_ids(jsonb_build_array(p_payload -> 'execution_id')))[1];
  v_events jsonb := '[]';
  v_is_same_execution boolean;
begin
  if (p_run_id is null and v_mode in ('check', 'sync', 'resume')) is not true then
    raise exception 'INVALID_REQUEST';
  end if;
  if v_mode = 'check' then
    return jsonb_build_object('result', public._run_result(p_player_id));
  end if;

  perform public._run_assert_in_progress(p_player_id);
  if v_mode = 'resume' then
    select coalesce(g.play_state ->> 'execution_id' = v_execution_id::text, false) into v_is_same_execution
      from public.game_saves g where g.player_id = p_player_id;
    if not v_is_same_execution then
      v_events := public._buff_clear_destruction(p_player_id, 'restarted');
    end if;
    perform public._relic_recalculate(p_player_id);
    -- 99강이면 입력 정지를 다시 건다.
    update public.game_saves g set play_state = g.play_state || jsonb_build_object('execution_id', v_execution_id,
        'paused_equipment_id', case when g.current_level = 99 then g.equipment_state -> 'instance_id' end)
      where g.player_id = p_player_id;
    update public.game_runs r set resume_count = r.resume_count + 1 where r.player_id = p_player_id and r.status = 'in_progress';
  end if;
  return jsonb_build_object('result', public._run_result(p_player_id, v_events), 'state_changes', public._run_state(p_player_id));
end $$;

create function public.start_game(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('start_game', false, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

create function public.load_game(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('load_game', false, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

revoke all on function public._run_summary(uuid) from public, anon, authenticated;
revoke all on function public._run_state(uuid) from public, anon, authenticated;
revoke all on function public._run_result(uuid, jsonb) from public, anon, authenticated;
revoke all on function public._run_finish(uuid, text) from public, anon, authenticated;
revoke all on function public._handle_start_game(uuid, uuid, jsonb) from public, anon, authenticated;
revoke all on function public._handle_load_game(uuid, uuid, jsonb) from public, anon, authenticated;
revoke all on function public.start_game(uuid, uuid, uuid, bigint, jsonb) from public, anon;
revoke all on function public.load_game(uuid, uuid, uuid, bigint, jsonb) from public, anon;
grant execute on function public.start_game(uuid, uuid, uuid, bigint, jsonb) to authenticated;
grant execute on function public.load_game(uuid, uuid, uuid, bigint, jsonb) to authenticated;
