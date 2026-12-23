-- ANA-07. #74 tutorial_history의 _handle_update_play_state에 기존과 동일한 payload를 전달한다.
-- 기존 공개 RPC(20261223000000)의 서명과 실행 권한은 유지한다. _log_suspend 내부에서 분석 오류를 격리한다.
create or replace function public.update_play_state(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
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
  -- 중단 표시는 저장 성공 뒤에만 본다. 요청 ID는 내부 저장 함수에 전달되지 않는다.
  if p_payload -> 'suspend' = 'true'::jsonb then
    perform public._log_suspend(v_player_id, p_run_id, p_request_id, p_payload);
  end if;
  return jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', v_version,
    'result', '{}'::jsonb, 'state_changes', '{}'::jsonb, 'error_code', null, 'message', null);
end $$;
