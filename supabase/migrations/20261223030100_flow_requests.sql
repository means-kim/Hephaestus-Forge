-- FLW-19~21: 회생 판정의 요청 연결, 게임 오버와 포기
--
--   강화 가능성이 달라지는 요청은 처리 함수가 끝난 뒤 같은 거래에서 _flow_after_request를 한 번 거친다.
--     응답의 state_changes.flow: {"status", "gold", "cost", "shortage", "is_chance", "first_action"}
--     exhausted면 게임 오버로 마감하고 result.run_result를 함께 보낸다. payload에 "play_time"이 있으면 그 시간까지 센다.
--   check_recovery {"action"}: action이 null이면 판정만, 구매나 갱신이면 result.is_last_chance도 돌려준다.
--     {"type": "purchase_relic", "slot_index", "relic_id", "replace_relic_slot"} 또는 {"type": "refresh_shop"}
--   finish_run {"play_time"}: 회생 안내(recoverable)에서만 포기한다.

-- 구매나 갱신을 한 뒤의 값. 갱신은 살 수 있는 상품이 하나도 나오지 않은 최악의 결과로 본다.
create function public._flow_apply(p_ctx jsonb, p_action jsonb) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_ctx jsonb := p_ctx;
  v_id text := p_action ->> 'relic_id';
  v_slot integer := (p_action ->> 'replace_relic_slot')::integer;
  v_product jsonb;
  v_ether integer := p_ctx ->> 'ether';
begin
  if p_action ->> 'type' = 'refresh_shop' then
    if (v_ctx ->> 'free_refresh')::integer > 0 then
      v_ctx := v_ctx || jsonb_build_object('free_refresh', (v_ctx ->> 'free_refresh')::integer - 1);
    else
      v_ether := v_ether - (v_ctx ->> 'refresh_cost')::integer;
    end if;
    v_ctx := v_ctx || '{"shop": []}';
  elsif p_action ->> 'type' = 'purchase_relic' then
    select p into v_product from jsonb_array_elements(v_ctx -> 'shop') p where p -> 'slot_index' = p_action -> 'slot_index' and p ->> 'relic_id' = v_id;
    if v_product is null then
      raise exception 'SHOP_CHANGED';
    end if;
    if v_slot is null then
      v_slot := array_position(array(select jsonb_array_elements_text(v_ctx -> 'slots')), '') - 1;
    end if;
    if v_slot is null or v_ctx -> 'slots' -> v_slot is null then
      raise exception 'INVALID_RELIC';
    end if;
    v_ether := v_ether - (v_ctx -> 'prices' ->> v_id)::integer + coalesce((v_ctx -> 'refunds' ->> (v_ctx -> 'slots' ->> v_slot))::integer, 0);
    v_ctx := v_ctx || jsonb_build_object('slots', jsonb_set(v_ctx -> 'slots', array[v_slot::text], to_jsonb(v_id)),
      'consumed', (v_ctx -> 'consumed') - v_id, 'refunds', (v_ctx -> 'refunds') || jsonb_build_object(v_id, public._flow_refund(v_ctx, jsonb_build_array(v_id), v_id)),
      'shop', (select coalesce(jsonb_agg(p), '[]') from jsonb_array_elements(v_ctx -> 'shop') p where p <> v_product));
  else
    raise exception 'INVALID_REQUEST';
  end if;
  if v_ether < 0 then
    raise exception 'INSUFFICIENT_ETHER';
  end if;
  return v_ctx || jsonb_build_object('ether', v_ether);
end $$;

-- 처리 함수가 끝난 최상위 거래에서 한 번만 부른다. 모든 경로가 소진됐으면 게임 오버로 마감한다.
create function public._flow_after_request(p_type text, p_user uuid, p_payload jsonb, p_output jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid;
  v_flow jsonb;
  v_output jsonb := p_output;
begin
  if p_type not in ('start_game', 'load_game', 'enhance_equipment', 'enhance_final', 'sell_equipment', 'sell_equipment_batch', 'store_equipment', 'swap_equipment',
      'purchase_relic', 'refresh_shop', 'toggle_shop_lock', 'move_relic') then
    return p_output;
  end if;
  if p_type = 'load_game' and p_payload ->> 'mode' = 'check' then
    return p_output;
  end if;
  select r.run_id into v_run_id from public.game_saves g join public.game_runs r on r.run_id = g.run_id where g.player_id = p_user and r.status = 'in_progress';
  -- 이번 요청에서 클리어했다.
  if v_run_id is null then
    return p_output;
  end if;
  v_flow := public._flow_evaluate(p_user);
  if v_flow ->> 'status' = 'exhausted' then
    if nullif(p_payload -> 'play_time', 'null') is not null then
      perform public._play_save_time(p_user, v_run_id, p_payload -> 'play_time');
    end if;
    perform public._run_finish(p_user, 'game_over');
    v_output := jsonb_build_object('result', (v_output -> 'result') || jsonb_build_object('run_result', public._run_report(p_user)),
      'state_changes', (v_output -> 'state_changes') || jsonb_build_object('synergy', public._synergy_active(p_user),
        'buffs', public._buff_snapshot(p_user), 'enhance', public._enhance_state(p_user)));
  end if;
  return jsonb_set(v_output, '{state_changes,flow}', v_flow);
end $$;

create function public._handle_check_recovery(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_ctx constant jsonb := public._flow_context(p_player_id);
  v_action constant jsonb := nullif(p_payload -> 'action', 'null');
begin
  return jsonb_build_object('state_changes', jsonb_build_object('flow', public._flow_judge(v_ctx)), 'result', jsonb_build_object('is_last_chance',
    v_action is not null and public._flow_judge(public._flow_apply(v_ctx, v_action)) ->> 'status' = 'exhausted'));
end $$;

create function public._handle_finish_run(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
begin
  if public._flow_evaluate(p_player_id) ->> 'status' <> 'recoverable' then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if nullif(p_payload -> 'play_time', 'null') is not null then
    perform public._play_save_time(p_player_id, p_run_id, p_payload -> 'play_time');
  end if;
  perform public._run_finish(p_player_id, 'abandoned');
  return jsonb_build_object('result', public._run_result(p_player_id));
end $$;

create function public.check_recovery(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('check_recovery', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

create function public.finish_run(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language sql security definer set search_path = '' as $$
  select public._run_request('finish_run', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;

-- 공통 처리의 4단계 끝에서 회생 판정을 부른다. 나머지는 20261222080000_run_request.sql과 같다.
create or replace function public._run_request(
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
      v_output := public._flow_after_request(p_type, v_player_id, p_payload, v_output);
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

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace
      and (p.proname like '\_flow\_%' or p.proname in ('_handle_check_recovery', '_handle_finish_run', 'check_recovery', 'finish_run')) loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
grant execute on function public.check_recovery(uuid, uuid, uuid, bigint, jsonb) to authenticated;
grant execute on function public.finish_run(uuid, uuid, uuid, bigint, jsonb) to authenticated;
