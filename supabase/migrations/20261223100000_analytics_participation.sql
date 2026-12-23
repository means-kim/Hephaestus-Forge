-- ANA-01, 02, 19: 분석 참여 선택과 철회의 저장
--
--   update_analytics_participation {"status": "accepted" | "declined", "notice_version": "YYYY-MM-DD", "sequence": 1}
--     sequence는 이번 로그인에서 몇 번째 선택인지다. 응답을 못 받아 다시 보낼 때는 같은 값을 쓴다.
--     result는 {"participation_status", "notice_version"}이고, 요청이 늦게 도착해 무시했더라도 지금 저장된 값을 돌려준다.
--   게임 저장과 무관하므로 _run_request를 거치지 않고, 저장 버전을 비교하거나 올리지 않는다.
--   게임 요청과 서로 기다리지 않도록 계정 행 대신 참여 설정 행을 잠근다.

-- 마지막으로 반영한 선택. 먼저 보낸 참여 요청이 철회보다 늦게 도착해도 참여로 되돌아가지 않게 한다.
alter table public.analytics_preferences
  add last_session_id uuid,
  add last_sequence integer not null default 0 check (last_sequence >= 0);

create function public.update_analytics_participation(
  p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb
) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_status text := p_payload ->> 'status';
  v_notice text := p_payload ->> 'notice_version';
  v_sequence integer;
  v_saved public.analytics_preferences;
  v_code text;
begin
  select * into v_saved from public.analytics_preferences a where a.player_id = v_player_id for update;
  v_code := public._session_error(p_session_id);
  if v_code is not null then
    return public._error_response(p_request_id, v_code, null);
  end if;

  if (p_request_id is not null and v_status in ('accepted', 'declined') and v_notice ~ '^\d{4}-\d{2}-\d{2}$'
      and jsonb_typeof(p_payload -> 'sequence') = 'number' and p_payload ->> 'sequence' ~ '^[1-9]\d{0,8}$') is not true then
    return public._error_response(p_request_id, 'INVALID_REQUEST', null);
  end if;
  v_sequence := (p_payload ->> 'sequence')::integer;

  -- 이전 로그인의 요청은 위의 세션 검사에서 거절되므로 같은 로그인 안의 순서만 비교한다.
  if v_saved.last_session_id is distinct from p_session_id or v_sequence > v_saved.last_sequence then
    update public.analytics_preferences a set
        participation_status = v_status,
        notice_version = v_notice,
        -- 이미 저장된 선택을 다시 고르면 처음 고른 시각을 유지한다.
        selected_at = case when (a.participation_status, a.notice_version) is not distinct from (v_status, v_notice)
          then a.selected_at else now() end,
        last_session_id = p_session_id,
        last_sequence = v_sequence
      where a.player_id = v_player_id
      returning * into v_saved;
  end if;

  return jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', null,
    'result', jsonb_build_object('participation_status', v_saved.participation_status, 'notice_version', v_saved.notice_version),
    'state_changes', '{}'::jsonb, 'error_code', null, 'message', null);
end $$;

revoke all on function public.update_analytics_participation(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.update_analytics_participation(uuid, uuid, uuid, bigint, jsonb) to authenticated;
