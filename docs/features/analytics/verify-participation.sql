-- 분석 참여 저장의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 PARTICIPATION_OK rollback이다.
do $t$
declare
  u uuid; other uuid; s uuid := gen_random_uuid(); s2 uuid := gen_random_uuid();
  v jsonb; bad jsonb; p public.analytics_preferences; first_at timestamptz; save_before jsonb; other_before jsonb;
begin
  -- 거래 안에만 있는 임시 계정을 쓴다. 다른 세션이 쓰는 테스트 계정이나 실제 유저의 행을 건드리지 않는다.
  u := gen_random_uuid(); other := gen_random_uuid();
  insert into auth.users (id, email) values (u, 'rollback1@hephaestus.invalid'), (other, 'rollback2@hephaestus.invalid');
  insert into public.profiles (player_id, login_id) values (u, 'Rollback1'), (other, 'Rollback2');
  insert into public.player_progress (player_id) values (u) on conflict do nothing;
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  insert into public.analytics_preferences (player_id) values (u), (other) on conflict do nothing;
  perform public._handle_start_game(u, null, jsonb_build_object('execution_id', gen_random_uuid()));
  select to_jsonb(a) into other_before from public.analytics_preferences a where a.player_id = other;
  select to_jsonb(g) into save_before from public.game_saves g where g.player_id = u;
  update public.analytics_preferences set participation_status = 'pending', notice_version = null, selected_at = null,
    last_session_id = null, last_sequence = 0 where player_id = u;

  -- 로그인하지 않으면 거절한다.
  perform set_config('request.jwt.claims', '{}', true);
  v := public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":1}');
  if v ->> 'error_code' is distinct from 'AUTH_REQUIRED' then raise exception 'FAIL AUTH %', v; end if;

  -- 시험용 로그인 세션
  insert into auth.sessions (id, user_id, created_at) values (s, u, now()), (s2, u, now());
  insert into public.active_sessions (player_id, session_id) values (u, s)
    on conflict (player_id) do update set session_id = excluded.session_id;
  perform set_config('request.jwt.claims', jsonb_build_object('sub', u, 'session_id', s, 'role', 'authenticated')::text, true);

  -- 잘못된 요청은 선택 대기를 바꾸지 않는다.
  foreach bad in array array['{}', 'null', '[]', '{"status":"pending","notice_version":"2026-12-23","sequence":1}',
      '{"status":"accepted","sequence":1}', '{"status":"accepted","notice_version":"x","sequence":1}',
      '{"status":"accepted","notice_version":"2026-12-23"}', '{"status":"accepted","notice_version":"2026-12-23","sequence":0}',
      '{"status":"accepted","notice_version":"2026-12-23","sequence":1.5}', '{"status":"accepted","notice_version":"2026-12-23","sequence":"1"}']::jsonb[] loop
    v := public.update_analytics_participation(gen_random_uuid(), null, s, null, bad);
    if v ->> 'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'FAIL ACCEPTED % %', bad, v; end if;
  end loop;
  v := public.update_analytics_participation(null, null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":1}');
  if v ->> 'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'FAIL NO_REQUEST_ID %', v; end if;
  v := public.update_analytics_participation(gen_random_uuid(), null, s, null, null);
  if v ->> 'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'FAIL NO_PAYLOAD %', v; end if;
  v := public.update_analytics_participation(gen_random_uuid(), null, s2, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":1}');
  if v ->> 'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'FAIL OTHER_SESSION_ID %', v; end if;
  select * into p from public.analytics_preferences where player_id = u;
  if p.participation_status <> 'pending' or p.selected_at is not null then raise exception 'FAIL PENDING %', to_jsonb(p); end if;

  -- 참여하면 안내문 버전과 시각이 남고, 같은 요청을 다시 보내도 시각이 그대로다.
  v := public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":1}');
  if v @> '{"success":true,"save_version":null,"result":{"participation_status":"accepted","notice_version":"2026-12-23"}}' is not true then raise exception 'FAIL ACCEPT %', v; end if;
  first_at := now() - interval '1 hour';
  update public.analytics_preferences set selected_at = first_at where player_id = u;
  perform public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":1}');
  perform public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":2}');
  if (select selected_at from public.analytics_preferences where player_id = u) <> first_at then raise exception 'FAIL SELECTED_AT'; end if;

  -- 철회한 뒤 늦게 도착한 참여 요청은 무시하고 지금 상태를 돌려준다.
  v := public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"declined","notice_version":"2026-12-23","sequence":4}');
  if v #>> '{result,participation_status}' is distinct from 'declined' then raise exception 'FAIL DECLINE %', v; end if;
  if (select selected_at from public.analytics_preferences where player_id = u) = first_at then raise exception 'FAIL DECLINED_AT'; end if;
  v := public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":3}');
  if v @> '{"success":true,"result":{"participation_status":"declined"}}' is not true then raise exception 'FAIL LATE_ACCEPT %', v; end if;

  -- 다른 곳에서 로그인하면 이전 세션은 거절하고, 새 로그인은 순번을 1부터 다시 센다.
  update public.active_sessions set session_id = s2 where player_id = u;
  v := public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":9}');
  if v ->> 'error_code' is distinct from 'SESSION_REPLACED' then raise exception 'FAIL REPLACED %', v; end if;
  perform set_config('request.jwt.claims', jsonb_build_object('sub', u, 'session_id', s2, 'role', 'authenticated')::text, true);
  v := public.update_analytics_participation(gen_random_uuid(), null, s2, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":1}');
  if v #>> '{result,participation_status}' is distinct from 'accepted' then raise exception 'FAIL REJOIN %', v; end if;

  -- 게임 저장과 다른 계정은 바뀌지 않는다.
  if (select to_jsonb(g) from public.game_saves g where g.player_id = u) is distinct from save_before then raise exception 'FAIL SAVE_TOUCHED'; end if;
  if (select to_jsonb(a) from public.analytics_preferences a where a.player_id = other) is distinct from other_before then raise exception 'FAIL OTHER_TOUCHED'; end if;

  if has_function_privilege('anon', 'public.update_analytics_participation(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or not has_function_privilege('authenticated', 'public.update_analytics_participation(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or has_table_privilege('authenticated', 'public.analytics_preferences', 'insert, update, delete') then raise exception 'FAIL PRIVILEGE'; end if;
  raise exception 'PARTICIPATION_OK rollback';
end $t$;
