-- CORE-04: 게임 상태를 바꾸는 모든 공개 RPC가 거치는 공통 처리
--
-- 기능에서 쓰는 방법
--   1. 처리 함수 _handle_<요청 종류>(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb 를 만든다.
--      game_saves를 직접 고치고 {"result": {...}, "state_changes": {...}} 를 돌려준다. save_version은 건드리지 않는다.
--   2. 공개 RPC <요청 종류>(p_request_id, p_run_id, p_session_id, p_expected_version, p_payload)는 security definer로 만들고
--      public._run_request('<요청 종류>', true, ...) 만 호출한다.
--   3. 거절은 raise exception using errcode = 'P0001', message = '<API-01 §8 코드>' 로 던진다.
--      message에 내부 사유를 적을 때는 hint에 공개 코드를 적는다. detail에는 화면에 필요한 값을 JSON으로 적을 수 있다.
-- 분석 전송(submit_events)은 저장 버전과 무관하므로 _run_request 대신 _session_error만 쓴다.

create function public._error_message(p_code text) returns text
language sql immutable set search_path = '' as $$
  select case p_code
    when 'AUTH_REQUIRED' then '다시 로그인해 주세요.'
    when 'SESSION_REPLACED' then '다른 곳에서 로그인했습니다.'
    when 'INVALID_REQUEST' then '요청이 올바르지 않습니다.'
    when 'VERSION_CONFLICT' then '최신 상태를 다시 불러옵니다.'
    when 'REQUEST_CONFLICT' then '이미 사용한 요청입니다.'
    when 'INSUFFICIENT_GOLD' then '골드가 부족합니다.'
    when 'INSUFFICIENT_ETHER' then '에테르가 부족합니다.'
    when 'INVALID_EQUIPMENT' then '장비 정보가 바뀌었습니다.'
    when 'INVALID_RELIC' then '유물 정보가 바뀌었습니다.'
    when 'INVENTORY_FULL' then '보관함이 가득 찼습니다.'
    when 'INVALID_GAME_STATE' then '지금은 할 수 없는 행동입니다.'
    when 'SHOP_CHANGED' then '상점 상품이 바뀌었습니다.'
    when 'ENHANCE_COOLDOWN' then '잠시 후 다시 시도해 주세요.'
    when 'ACCESS_DENIED' then '권한이 없습니다.'
  end;
$$;

create function public._error_response(p_request_id uuid, p_code text, p_save_version bigint, p_state jsonb default '{}') returns jsonb
language sql immutable set search_path = '' as $$
  select jsonb_build_object('success', false, 'request_id', p_request_id, 'save_version', p_save_version, 'result', null,
    'state_changes', p_state, 'error_code', p_code, 'message', public._error_message(p_code));
$$;

-- 로그인 상태와 활성 세션을 검사한다. 문제가 없으면 null이다.
create function public._session_error(p_session_id uuid) returns text
language plpgsql set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_token_session uuid := (auth.jwt() ->> 'session_id')::uuid;
begin
  if not exists (select 1 from auth.sessions s where s.id = v_token_session and s.user_id = v_player_id) then
    return 'AUTH_REQUIRED';
  end if;
  -- 토큰의 세션으로 판단한다. 새 세션 ID를 알아내 적어 보내도 이전 접속은 통과하지 못한다.
  if not exists (select 1 from public.active_sessions a where a.player_id = v_player_id and a.session_id = v_token_session) then
    return 'SESSION_REPLACED';
  end if;
  if p_session_id is distinct from v_token_session then
    return 'INVALID_REQUEST';
  end if;
  return null;
end $$;

create function public._run_request(
  p_type text, p_requires_run boolean,
  p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb
) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_fingerprint text;
  v_previous public.processed_requests;
  v_before public.game_saves;
  v_code text;
  v_reason text;
  v_hint text;
  v_detail text;
  v_state jsonb := '{}';
  v_output jsonb;
  v_response jsonb;
  v_version bigint;
  v_run_id uuid;
begin
  -- 1. 계정별로 요청을 줄 세운다. 기다리는 동안 세션이 바뀔 수 있어 잠근 뒤에 검사한다.
  perform 1 from public.profiles p where p.player_id = v_player_id for update;
  v_code := public._session_error(p_session_id);
  if v_code is null and num_nulls(p_request_id, p_payload) > 0 then
    v_code := 'INVALID_REQUEST';
  end if;
  if v_code is not null then
    return public._error_response(p_request_id, v_code, null);
  end if;

  -- 2. 같은 요청이면 버전을 비교하기 전에 확정된 응답을 돌려준다.
  -- 재로그인 뒤의 재전송도 같은 요청이므로 세션 ID는 지문에 넣지 않는다.
  v_fingerprint := encode(sha256(convert_to(
    jsonb_build_array(p_type, p_run_id, p_expected_version, p_payload)::text, 'utf8')), 'hex');
  select * into v_previous from public.processed_requests r where r.request_id = p_request_id;
  if found then
    if v_previous.player_id = v_player_id and v_previous.request_fingerprint = v_fingerprint then
      return v_previous.response_data;
    end if;
    return public._error_response(p_request_id, 'REQUEST_CONFLICT', null);
  end if;

  -- 3. 현재 저장을 잠그고 회차와 버전을 확인한다.
  select * into v_before from public.game_saves g where g.player_id = v_player_id for update;
  if p_run_id is null then
    if p_requires_run then
      v_code := 'INVALID_REQUEST';
    end if;
  elsif p_expected_version is null then
    v_code := 'INVALID_REQUEST';
  elsif v_before.run_id is distinct from p_run_id then
    v_code := 'INVALID_GAME_STATE';
  elsif v_before.save_version <> p_expected_version then
    v_code := 'VERSION_CONFLICT';
  elsif not exists (select 1 from public.game_runs r where r.run_id = p_run_id and r.status = 'in_progress') then
    v_code := 'INVALID_GAME_STATE';
  end if;

  -- 4. 기능의 처리 함수를 실행한다. 거절하면 이 블록에서 바꾼 것만 되돌아간다.
  if v_code is null then
    begin
      execute format('select public.%I($1, $2, $3)', '_handle_' || p_type)
        into v_output using v_player_id, p_run_id, p_payload;
    exception when sqlstate 'P0001' then
      get stacked diagnostics v_reason = message_text, v_hint = pg_exception_hint, v_detail = pg_exception_detail;
      v_code := case when public._error_message(v_reason) is not null then v_reason else v_hint end;
      -- 공개 코드로 바꿀 수 없으면 예상하지 못한 오류다. 거래 전체를 취소한다.
      if public._error_message(v_code) is null then
        raise;
      end if;
      v_state := coalesce(nullif(v_detail, '')::jsonb, '{}');
    end;
  end if;

  -- 5. 성공이면 직전 상태를 백업하고 버전을 올린다. 회차가 바뀌어도 버전은 계속 커진다.
  if v_code is null then
    update public.game_saves g set save_version = coalesce(v_before.save_version, 0) + 1
      where g.player_id = v_player_id
      returning g.save_version, g.run_id into v_version, v_run_id;
    -- 다른 회차의 상태는 복구에 쓸 수 없으므로 같은 회차일 때만 백업한다.
    if v_before.run_id = v_run_id then
      insert into public.save_backups (player_id, run_id, save_version, snapshot)
        values (v_player_id, v_run_id, v_before.save_version, to_jsonb(v_before))
        on conflict (player_id) do update set run_id = excluded.run_id, save_version = excluded.save_version,
          snapshot = excluded.snapshot, created_at = now();
    end if;
    v_response := jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', v_version,
      'result', coalesce(v_output -> 'result', '{}'), 'state_changes', coalesce(v_output -> 'state_changes', '{}'),
      'error_code', null, 'message', null);
  else
    v_run_id := v_before.run_id;
    v_version := v_before.save_version;
    v_response := public._error_response(p_request_id, v_code, v_version, v_state);
  end if;

  -- 6. 변경과 확정 응답을 같은 거래에 남긴다.
  insert into public.processed_requests (request_id, player_id, run_id, request_type, request_fingerprint, response_data, save_version)
    values (p_request_id, v_player_id, v_run_id, p_type, v_fingerprint, v_response, v_version);
  update public.active_sessions a set last_active_at = now() where a.player_id = v_player_id;
  return v_response;
end $$;

revoke all on function public._error_message(text) from public, anon, authenticated;
revoke all on function public._error_response(uuid, text, bigint, jsonb) from public, anon, authenticated;
revoke all on function public._session_error(uuid) from public, anon, authenticated;
revoke all on function public._run_request(text, boolean, uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
