-- CORE-13, FLW-28: 플레이 시간, B02 경과, 도감 확인의 주기 저장
--
--   update_play_state {"play_time": {"elapsed_ms", "active_ms"}, "buff_timer": {"instance_id", "elapsed_ms"}, "codex": {"seen", "last_category", "cover_seen"}}
--     세 항목은 모두 생략할 수 있다. 시간은 회차가 시작된 뒤의 누계다.
--   재화·장비처럼 저장 버전으로 지키는 값은 바꾸지 않는다. 그래서 _run_request를 거치지 않고, 저장 버전도 비교하거나 올리지 않는다.
--   강화 요청과 겹쳐도 서로를 거절하지 않으며, 순서는 계정 잠금으로 정한다.
--   누계는 커질 때만 받으므로 다시 보내거나 순서가 바뀌어도 두 번 더해지지 않는다. 요청 기록(processed_requests)도 남기지 않는다.

-- 클라이언트가 이어서 잴 수 있게 저장한 시간을 함께 돌려준다.
create or replace function public._run_summary(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('run_id', r.run_id, 'status', r.status, 'balance_version_id', r.balance_version_id,
      'resume_count', r.resume_count, 'highest_level', g.highest_level, 'forge_stage', g.forge_stage,
      'elapsed_ms', r.elapsed_ms, 'active_ms', r.active_ms)
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
    where g.player_id = p_user;
$$;

-- 0 이상의 정수만 받는다. 소수는 버린다.
create function public._play_read_ms(p_value jsonb) returns bigint
language plpgsql immutable set search_path = '' as $$
begin
  if (jsonb_typeof(p_value) = 'number' and (p_value #>> '{}')::numeric between 0 and 1e15) is not true then
    raise exception 'INVALID_REQUEST';
  end if;
  return floor((p_value #>> '{}')::numeric)::bigint;
end $$;

create function public._play_save_time(p_user uuid, p_run_id uuid, p_time jsonb) returns void
language plpgsql set search_path = '' as $$
declare
  v_run public.game_runs;
  v_elapsed bigint := public._play_read_ms(p_time -> 'elapsed_ms');
  v_active bigint := public._play_read_ms(p_time -> 'active_ms');
begin
  select * into strict v_run from public.game_runs r where r.run_id = p_run_id for update;
  -- 회차를 시작한 뒤 실제로 흐른 시간보다 길 수는 없다.
  v_elapsed := greatest(v_run.elapsed_ms, least(v_elapsed, floor(extract(epoch from now() - v_run.started_at) * 1000)::bigint));
  v_active := greatest(v_run.active_ms, least(v_active, v_elapsed));
  update public.game_runs r set elapsed_ms = v_elapsed, active_ms = v_active where r.run_id = p_run_id;
  update public.player_statistics s set total_play_ms = s.total_play_ms + v_elapsed - v_run.elapsed_ms where s.player_id = p_user;
end $$;

-- 다 쓴 B02도 여기서 지우지 않고 1ms를 남긴다. 만료는 다음 강화가 자기 표본으로 판정한다.
-- 여기서 지우면 이미 보낸 강화 요청의 표본이 가리키는 버프가 없어져 거절된다.
create function public._play_save_buff_timer(p_user uuid, p_sample jsonb) returns void
language plpgsql set search_path = '' as $$
declare
  v_id uuid := (public._sell_read_ids(jsonb_build_array(p_sample -> 'instance_id')))[1];
  v_elapsed bigint := public._play_read_ms(p_sample -> 'elapsed_ms');
begin
  -- 이미 바뀐 버프의 표본이나 늦게 도착한 작은 값은 무시한다.
  update public.game_saves g set destruction_buffs = (
      select jsonb_agg(case when (b ->> 'instance_id')::uuid = v_id
          then b || jsonb_build_object('elapsed_ms', least(v_elapsed, (b ->> 'duration_ms')::bigint - 1)) else b end order by i)
        from jsonb_array_elements(g.destruction_buffs) with ordinality e (b, i))
    where g.player_id = p_user and exists (
      select 1 from jsonb_array_elements(g.destruction_buffs) b
        where (b ->> 'instance_id')::uuid = v_id and (b ->> 'elapsed_ms')::bigint < v_elapsed);
end $$;

create function public._play_save_codex(p_user uuid, p_codex jsonb) returns void
language plpgsql set search_path = '' as $$
begin
  if (jsonb_typeof(p_codex -> 'seen') = 'array' and jsonb_typeof(p_codex -> 'cover_seen') = 'boolean') is not true then
    raise exception 'INVALID_REQUEST';
  end if;
  perform public._codex_apply_progress(p_user, array(select jsonb_array_elements_text(p_codex -> 'seen')),
    p_codex ->> 'last_category', (p_codex ->> 'cover_seen')::boolean);
end $$;

create function public._handle_update_play_state(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
begin
  perform 1 from public.game_saves g where g.player_id = p_player_id for update;
  -- 이미 끝났거나 교체된 회차의 늦은 저장은 받지 않는다.
  if public._run_assert_in_progress(p_player_id) is distinct from p_run_id then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if nullif(p_payload -> 'play_time', 'null') is not null then
    perform public._play_save_time(p_player_id, p_run_id, p_payload -> 'play_time');
  end if;
  if nullif(p_payload -> 'buff_timer', 'null') is not null then
    perform public._play_save_buff_timer(p_player_id, p_payload -> 'buff_timer');
  end if;
  if nullif(p_payload -> 'codex', 'null') is not null then
    perform public._play_save_codex(p_player_id, p_payload -> 'codex');
  end if;
  return '{}';
end $$;

create function public.update_play_state(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_code text;
  v_version bigint;
begin
  perform 1 from public.profiles p where p.player_id = v_player_id for update;
  v_code := public._session_error(p_session_id);
  if v_code is not null then
    return public._error_response(p_request_id, v_code, null);
  end if;

  begin
    if num_nulls(p_request_id, p_run_id, p_payload) > 0 then
      raise exception 'INVALID_REQUEST';
    end if;
    perform public._handle_update_play_state(v_player_id, p_run_id, p_payload);
  exception when sqlstate 'P0001' then
    v_code := sqlerrm;
    -- 공개 코드가 아니면 예상하지 못한 오류다.
    if public._error_message(v_code) is null then
      raise;
    end if;
  end;

  select g.save_version into v_version from public.game_saves g where g.player_id = v_player_id;
  update public.active_sessions a set last_active_at = now() where a.player_id = v_player_id;
  if v_code is not null then
    return public._error_response(p_request_id, v_code, v_version);
  end if;
  return jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', v_version,
    'result', '{}'::jsonb, 'state_changes', '{}'::jsonb, 'error_code', null, 'message', null);
end $$;

revoke all on function public._run_summary(uuid) from public, anon, authenticated;
revoke all on function public._play_read_ms(jsonb) from public, anon, authenticated;
revoke all on function public._play_save_time(uuid, uuid, jsonb) from public, anon, authenticated;
revoke all on function public._play_save_buff_timer(uuid, jsonb) from public, anon, authenticated;
revoke all on function public._play_save_codex(uuid, jsonb) from public, anon, authenticated;
revoke all on function public._handle_update_play_state(uuid, uuid, jsonb) from public, anon, authenticated;
revoke all on function public.update_play_state(uuid, uuid, uuid, bigint, jsonb) from public, anon;
grant execute on function public.update_play_state(uuid, uuid, uuid, bigint, jsonb) to authenticated;
