-- ANA-05(클라이언트 이벤트), 14, 17, 18: 클라이언트 이벤트 묶음 수신
--
--   submit_events {"participation_sequence": 0, "events": [최대 30건]}
--     이벤트: {"event_id", "event_type", "event_sequence", "occurred_at", "run_id", "elapsed_ms", "active_ms", "content_id", "request_id", "data"}
--     run_id, content_id, request_id는 없으면 null이다. 시간은 run_id가 있을 때만 필수다.
--     participation_sequence는 이번 로그인에서 마지막으로 저장한 참여 선택의 순번이고, 고른 적이 없으면 0이다.
--   result는 {"events": [{"event_id", "status", "reason"}]}이고 보낸 순서와 같다.
--     saved: 저장함, duplicate: 이미 받음, rejected: 다시 보내도 받지 않음(reason 참고), retry: 일시 실패
--   참여 중이 아니면 묶음 전체를 ACCESS_DENIED로 거절한다.
--   게임 요청을 기다리게 하지 않도록 계정 행은 잠그지 않는다. 저장 버전과 processed_requests도 건드리지 않는다. 중복은 event_id로 막는다.

-- 클라이언트가 보낼 수 있는 이벤트와 필드. 없는 종류와 필드는 거절하므로 서버 판정은 등록할 수 없다.
-- 필드 형식: ms(0 이상의 정수), int(0 이상의 정수), code(짧은 식별자), bool, time(시각). !가 붙으면 필수다.
create function public._analytics_event_rule(p_type text) returns jsonb
language sql immutable set search_path = '' as $$
  select r.rule from (values
    ('enhance_blocked', '{"system":"enhancement","fields":{"reason":"code!"}}'::jsonb),
    ('mouse_enhance', '{"system":"enhancement","fields":{"interval_ms":"ms"}}'),
    ('keyboard_enhance', '{"system":"enhancement","fields":{"interval_ms":"ms"}}'),
    ('final_charge_start', '{"system":"enhancement","fields":{}}'),
    ('final_charge_cancel', '{"system":"enhancement","fields":{"duration_ms":"ms!"}}'),
    ('inventory_open', '{"system":"storage","fields":{}}'),
    ('inventory_close', '{"system":"storage","fields":{"duration_ms":"ms!"}}'),
    ('shop_open', '{"system":"shop","fields":{"ether":"int"}}'),
    ('shop_close', '{"system":"shop","fields":{"duration_ms":"ms!","ether":"int"}}'),
    ('shop_exit_without_purchase', '{"system":"shop","fields":{"duration_ms":"ms!"}}'),
    ('codex_open', '{"system":"codex","fields":{}}'),
    ('codex_close', '{"system":"codex","fields":{"duration_ms":"ms!"}}'),
    ('codex_content_viewed', '{"system":"codex","content":true,"fields":{"duration_ms":"ms"}}'),
    ('tutorial_start', '{"system":"tutorial","fields":{}}'),
    ('tutorial_step_shown', '{"system":"tutorial","content":true,"fields":{}}'),
    ('tutorial_step_completed', '{"system":"tutorial","content":true,"fields":{"duration_ms":"ms!"}}'),
    ('tutorial_skip', '{"system":"tutorial","content":true,"fields":{}}'),
    ('tutorial_completed', '{"system":"tutorial","fields":{"duration_ms":"ms!"}}'),
    ('tutorial_help_open', '{"system":"tutorial","fields":{}}'),
    ('tutorial_invalid_input', '{"system":"tutorial","content":true,"fields":{"reason":"code"}}'),
    ('screen_open', '{"system":"ui","content":true,"fields":{}}'),
    ('screen_close', '{"system":"ui","content":true,"fields":{"duration_ms":"ms!"}}'),
    ('shortcut_used', '{"system":"ui","content":true,"fields":{}}'),
    ('input_blocked', '{"system":"ui","fields":{"reason":"code!"}}'),
    ('pause', '{"system":"ui","fields":{"reason":"code"}}'),
    ('resume', '{"system":"ui","fields":{"duration_ms":"ms"}}'),
    ('return_title', '{"system":"ui","fields":{}}'),
    ('presentation_skip', '{"system":"ui","content":true,"fields":{}}'),
    ('browser_inactive', '{"system":"ui","fields":{}}'),
    ('browser_active', '{"system":"ui","fields":{"duration_ms":"ms"}}'),
    ('session_refreshed', '{"system":"network","fields":{}}'),
    ('save_version_conflict', '{"system":"network","fields":{"request_type":"code!"}}'),
    ('state_resynchronized', '{"system":"network","fields":{}}'),
    ('connection_lost', '{"system":"network","fields":{}}'),
    ('connection_restored', '{"system":"network","fields":{"duration_ms":"ms"}}'),
    -- 통신 시도 하나에 한 건. request_sent·completed·failed·timeout·retried는 network_logs에서 파생한다.
    ('network_request', '{"system":"network","request":true,"fields":{"request_type":"code!","attempt_index":"int!","sent_at":"time!","received_at":"time",
      "latency_ms":"ms","response_code":"int","is_success":"bool!","is_timeout":"bool!","retry_count":"int!","input_block_ms":"ms","error_type":"code"}}'),
    -- 오류 문구와 호출 스택은 받지 않는다.
    ('game_error', '{"system":"error","fields":{"error_system":"code!","error_type":"code!","game_state":"code","current_level":"int","response_code":"int",
      "network_state":"code","previous_action":"code","build_type":"code"}}')
  ) r (event_type, rule) where r.event_type = p_type;
$$;

-- 형식에 맞는지 확인한다. 32자까지만 받아 UUID, 토큰, 이메일, 문장이 들어오지 못한다.
create function public._analytics_is_valid(p_kind text, p_value jsonb) returns boolean
language plpgsql stable set search_path = '' as $$
declare
  v_text text := p_value #>> '{}';
begin
  case rtrim(p_kind, '!')
    when 'code' then return jsonb_typeof(p_value) = 'string' and v_text ~ '^[A-Za-z][A-Za-z0-9_-]{0,31}$';
    when 'bool' then return jsonb_typeof(p_value) = 'boolean';
    when 'int' then return jsonb_typeof(p_value) = 'number' and v_text ~ '^\d{1,9}$';
    when 'ms' then return jsonb_typeof(p_value) = 'number' and v_text ~ '^\d{1,15}$';
    when 'time' then return jsonb_typeof(p_value) = 'string' and v_text ~ '^\d{4}-\d{2}-\d{2}T[0-9:.]+(Z|[+-]\d{2}:\d{2})$'
      and pg_catalog.pg_input_is_valid(v_text, 'timestamptz');
    when 'uuid' then return jsonb_typeof(p_value) = 'string' and pg_catalog.pg_input_is_valid(v_text, 'uuid');
  end case;
end $$;

-- 거절 이유를 돌려준다. 문제가 없으면 null이다.
create function public._analytics_event_error(p_user uuid, p_event jsonb) returns text
language plpgsql stable set search_path = '' as $$
declare
  v_rule jsonb := public._analytics_event_rule(p_event ->> 'event_type');
  v_data jsonb := coalesce(nullif(p_event -> 'data', 'null'), '{}');
  v_key text;
  v_kind text;
begin
  if v_rule is null then
    return 'UNKNOWN_TYPE';
  end if;
  if exists (select from jsonb_object_keys(p_event) k where k not in ('event_id', 'event_type', 'event_sequence', 'occurred_at',
      'run_id', 'elapsed_ms', 'active_ms', 'content_id', 'request_id', 'data')) then
    return 'UNKNOWN_FIELD';
  end if;

  -- 공통 필드
  for v_key, v_kind in select * from (values ('event_sequence', 'ms!'), ('occurred_at', 'time!'), ('run_id', 'uuid'),
      ('elapsed_ms', case when p_event ->> 'run_id' is null then 'ms' else 'ms!' end),
      ('active_ms', case when p_event ->> 'run_id' is null then 'ms' else 'ms!' end),
      ('content_id', case when v_rule ? 'content' then 'code!' else 'code' end),
      ('request_id', case when v_rule ? 'request' then 'uuid!' else 'uuid' end)) f loop
    if p_event ->> v_key is null then
      if v_kind like '%!' then
        return 'INVALID_FIELD';
      end if;
    elsif public._analytics_is_valid(v_kind, p_event -> v_key) is not true then
      return 'INVALID_FIELD';
    end if;
  end loop;

  -- 종류별 필드
  if jsonb_typeof(v_data) <> 'object' then
    return 'INVALID_FIELD';
  end if;
  if exists (select from jsonb_object_keys(v_data) k where not (v_rule -> 'fields') ? k) then
    return 'UNKNOWN_FIELD';
  end if;
  for v_key, v_kind in select * from jsonb_each_text(v_rule -> 'fields') loop
    if v_data ->> v_key is null then
      if v_kind like '%!' then
        return 'INVALID_FIELD';
      end if;
    elsif public._analytics_is_valid(v_kind, v_data -> v_key) is not true then
      return 'INVALID_FIELD';
    end if;
  end loop;

  -- 분석 전송 자체는 기록하지 않는다.
  if v_data ->> 'request_type' in ('submit_events', 'update_analytics_participation') then
    return 'UNKNOWN_TYPE';
  end if;
  if p_event ->> 'run_id' is not null and not exists (
      select from public.game_runs r where r.run_id = (p_event ->> 'run_id')::uuid and r.player_id = p_user) then
    return 'INVALID_RUN';
  end if;
  return null;
end $$;

-- 검사를 통과한 이벤트를 저장한다. 이미 받은 이벤트면 false다.
create function public._analytics_save_event(p_user uuid, p_event jsonb) returns boolean
language plpgsql set search_path = '' as $$
declare
  v_event_id uuid := (p_event ->> 'event_id')::uuid;
  v_type text := p_event ->> 'event_type';
  v_run_id uuid := (p_event ->> 'run_id')::uuid;
  v_request_id uuid := (p_event ->> 'request_id')::uuid;
  v_data jsonb := jsonb_strip_nulls(coalesce(nullif(p_event -> 'data', 'null'), '{}'));
  v_player uuid;
  v_is_test boolean;
  v_rows integer;
begin
  -- 분석용 ID와 개발자 테스트 여부는 서버의 값만 쓴다.
  select p.analytics_player_id, coalesce(r.is_test, p.is_developer) into strict v_player, v_is_test
    from public.profiles p left join public.game_runs r on r.run_id = v_run_id where p.player_id = p_user;

  if v_type = 'network_request' then
    insert into public.network_logs (event_id, analytics_player_id, run_id, event_sequence, event_source, occurred_at, elapsed_ms, active_ms, is_test,
        request_id, request_type, attempt_index, sent_at, received_at, latency_ms, response_code, is_success, is_timeout, retry_count, input_block_ms, error_type)
      values (v_event_id, v_player, v_run_id, (p_event ->> 'event_sequence')::bigint, 'client', (p_event ->> 'occurred_at')::timestamptz,
        (p_event ->> 'elapsed_ms')::bigint, (p_event ->> 'active_ms')::bigint, v_is_test,
        v_request_id, v_data ->> 'request_type', (v_data ->> 'attempt_index')::integer, (v_data ->> 'sent_at')::timestamptz,
        (v_data ->> 'received_at')::timestamptz, (v_data ->> 'latency_ms')::bigint, (v_data ->> 'response_code')::integer,
        (v_data ->> 'is_success')::boolean, (v_data ->> 'is_timeout')::boolean, (v_data ->> 'retry_count')::integer,
        (v_data ->> 'input_block_ms')::bigint, v_data ->> 'error_type')
      on conflict (event_id) do nothing;
  elsif v_type = 'game_error' then
    insert into public.error_logs (event_id, analytics_player_id, run_id, event_sequence, event_source, occurred_at, elapsed_ms, active_ms, is_test,
        request_id, system_type, game_state, current_level, error_type, response_code, network_state, previous_action, build_type)
      values (v_event_id, v_player, v_run_id, (p_event ->> 'event_sequence')::bigint, 'client', (p_event ->> 'occurred_at')::timestamptz,
        (p_event ->> 'elapsed_ms')::bigint, (p_event ->> 'active_ms')::bigint, v_is_test,
        v_request_id, v_data ->> 'error_system', v_data ->> 'game_state', (v_data ->> 'current_level')::smallint, v_data ->> 'error_type',
        (v_data ->> 'response_code')::integer, v_data ->> 'network_state', v_data ->> 'previous_action', v_data ->> 'build_type')
      on conflict (event_id) do nothing;
  else
    insert into public.game_events (event_id, analytics_player_id, run_id, event_sequence, event_source, occurred_at, elapsed_ms, active_ms, is_test,
        event_type, system_type, content_id, request_id, event_data)
      values (v_event_id, v_player, v_run_id, (p_event ->> 'event_sequence')::bigint, 'client', (p_event ->> 'occurred_at')::timestamptz,
        (p_event ->> 'elapsed_ms')::bigint, (p_event ->> 'active_ms')::bigint, v_is_test,
        v_type, public._analytics_event_rule(v_type) ->> 'system', p_event ->> 'content_id', v_request_id, v_data)
      on conflict (event_id) do nothing;
  end if;
  get diagnostics v_rows = row_count;
  return v_rows = 1;
end $$;

-- 이벤트 하나의 처리 결과. 한 건의 오류가 다른 건을 취소하지 않는다.
create function public._analytics_receive_event(p_user uuid, p_event jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_reason text;
  v_status text;
begin
  begin
    v_reason := public._analytics_event_error(p_user, p_event);
    v_status := case when v_reason is not null then 'rejected'
      when public._analytics_save_event(p_user, p_event) then 'saved' else 'duplicate' end;
  exception
    -- 값의 범위나 제약이 맞지 않으면 다시 보내도 같다.
    when data_exception or integrity_constraint_violation then
      v_status := 'rejected';
      v_reason := 'INVALID_FIELD';
    when others then
      v_status := 'retry';
      v_reason := 'TEMPORARY';
  end;
  return jsonb_build_object('event_id', p_event ->> 'event_id', 'status', v_status, 'reason', v_reason);
end $$;

create function public.submit_events(
  p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb
) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_events jsonb := p_payload -> 'events';
  v_preference public.analytics_preferences;
  v_code text;
  v_results jsonb;
begin
  -- 저장하는 동안 철회가 끼어들지 않게 한다. 철회가 먼저 확정됐으면 아래에서 거절된다.
  select * into v_preference from public.analytics_preferences a where a.player_id = v_player_id for share;
  v_code := public._session_error(p_session_id);
  if v_code is not null then
    return public._error_response(p_request_id, v_code, null);
  end if;

  if (p_request_id is not null and jsonb_typeof(v_events) = 'array'
      and p_payload ->> 'participation_sequence' ~ '^\d{1,9}$') is not true then
    return public._error_response(p_request_id, 'INVALID_REQUEST', null);
  end if;
  -- 이벤트 ID가 없으면 결과를 연결할 수 없으므로 묶음 전체를 거절한다.
  if jsonb_array_length(v_events) not between 1 and 30
    or exists (select from jsonb_array_elements(v_events) e
      where (jsonb_typeof(e) = 'object' and public._analytics_is_valid('uuid', e -> 'event_id')) is not true) then
    return public._error_response(p_request_id, 'INVALID_REQUEST', null);
  end if;

  -- 순번이 다르면 철회하기 전에 모은 묶음이다. 그 사이 다시 참여했더라도 받지 않는다.
  if v_preference.participation_status <> 'accepted'
    or (p_payload ->> 'participation_sequence')::integer
      <> (case when v_preference.last_session_id = p_session_id then v_preference.last_sequence else 0 end) then
    return public._error_response(p_request_id, 'ACCESS_DENIED', null);
  end if;

  select jsonb_agg(public._analytics_receive_event(v_player_id, e) order by i) into v_results
    from jsonb_array_elements(v_events) with ordinality x (e, i);
  return jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', null,
    'result', jsonb_build_object('events', v_results), 'state_changes', '{}'::jsonb, 'error_code', null, 'message', null);
end $$;

revoke all on function public._analytics_event_rule(text) from public, anon, authenticated;
revoke all on function public._analytics_is_valid(text, jsonb) from public, anon, authenticated;
revoke all on function public._analytics_event_error(uuid, jsonb) from public, anon, authenticated;
revoke all on function public._analytics_save_event(uuid, jsonb) from public, anon, authenticated;
revoke all on function public._analytics_receive_event(uuid, jsonb) from public, anon, authenticated;
revoke all on function public.submit_events(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.submit_events(uuid, uuid, uuid, bigint, jsonb) to authenticated;
