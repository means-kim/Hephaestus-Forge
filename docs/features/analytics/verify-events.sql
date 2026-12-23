-- 클라이언트 이벤트 수신의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 EVENTS_OK rollback이다.
do $t$
declare
  u uuid; other uuid; s uuid := gen_random_uuid(); s2 uuid := gen_random_uuid(); run_key uuid; other_run uuid;
  v jsonb; base jsonb; batch jsonb; bad record; save_before jsonb; play_before jsonb; logs_before bigint; requests_before bigint;
  g public.game_events; n public.network_logs; x public.error_logs; analytics_id uuid; i integer;
begin
  -- 실제 유저는 고르지 않는다. 테스트 계정이거나 플레이 기록이 없는 계정만 쓴다. 진행 중인 회차가 있으면 교체한다.
  select p.player_id, cur.run_id into u, run_key from public.profiles p join public.player_progress a using (player_id) join public.player_statistics b using (player_id)
    join public.analytics_preferences c using (player_id)
    left join public.game_runs cur on cur.player_id = p.player_id and cur.status = 'in_progress'
    where p.login_id ilike 'coretest%' or not exists (select from public.game_runs r where r.player_id = p.player_id) limit 1;
  select p.player_id, cur.run_id into other, other_run from public.profiles p
    left join public.game_runs cur on cur.player_id = p.player_id and cur.status = 'in_progress'
    where p.player_id <> u and (p.login_id ilike 'coretest%' or not exists (select from public.game_runs r where r.player_id = p.player_id)) limit 1;
  if u is null or other is null then raise exception 'NEED_TWO_TEST_PROFILES'; end if;
  run_key := public._handle_start_game(u, run_key, jsonb_build_object('execution_id', gen_random_uuid())) #>> '{result,run,run_id}';
  if other_run is null then
    insert into public.game_runs (player_id, game_version_id, balance_version_id, initial_state)
      select other, r.game_version_id, r.balance_version_id, '{}' from public.game_runs r where r.run_id = run_key returning run_id into other_run;
  end if;
  update public.game_runs r set is_test = true where r.run_id = run_key;
  insert into auth.sessions (id, user_id, created_at) values (s, u, now()), (s2, u, now());
  insert into public.active_sessions (player_id, session_id) values (u, s) on conflict (player_id) do update set session_id = excluded.session_id;
  update public.analytics_preferences set participation_status = 'pending', notice_version = null, selected_at = null,
    last_session_id = null, last_sequence = 0 where player_id = u;
  select p.analytics_player_id into analytics_id from public.profiles p where p.player_id = u;
  select to_jsonb(a) into save_before from public.game_saves a where a.player_id = u;
  select to_jsonb(a) into play_before from public.game_runs a where a.run_id = run_key;
  select count(*) into requests_before from public.processed_requests;
  select (select count(*) from public.game_events) + (select count(*) from public.network_logs) + (select count(*) from public.error_logs) into logs_before;
  base := jsonb_build_object('event_type', 'inventory_close', 'event_sequence', 1, 'occurred_at', '2026-12-23T01:02:03.456Z', 'run_id', run_key,
    'elapsed_ms', 9000, 'active_ms', 8000, 'content_id', null, 'request_id', null, 'data', '{"duration_ms":1500}'::jsonb);
  batch := jsonb_build_object('participation_sequence', 0, 'events', jsonb_build_array(base || jsonb_build_object('event_id', gen_random_uuid())));

  -- 로그인 전, 선택 대기, 거절에는 저장하지 않는다.
  perform set_config('request.jwt.claims', '{}', true);
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v ->> 'error_code' is distinct from 'AUTH_REQUIRED' then raise exception 'FAIL AUTH %', v; end if;
  perform set_config('request.jwt.claims', jsonb_build_object('sub', u, 'session_id', s, 'role', 'authenticated')::text, true);
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v ->> 'error_code' is distinct from 'ACCESS_DENIED' then raise exception 'FAIL PENDING %', v; end if;
  update public.analytics_preferences set participation_status = 'declined', notice_version = '2026-12-23', selected_at = now() where player_id = u;
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v ->> 'error_code' is distinct from 'ACCESS_DENIED' then raise exception 'FAIL DECLINED %', v; end if;
  if (select count(*) from public.game_events) + (select count(*) from public.network_logs) + (select count(*) from public.error_logs) <> logs_before then raise exception 'FAIL SAVED_WITHOUT_CONSENT'; end if;

  -- 참여하면 한 번만 저장하고, 분석용 ID와 테스트 여부는 서버 값으로 채운다. 클라이언트 출처로 남긴다.
  update public.analytics_preferences set participation_status = 'accepted' where player_id = u;
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v #>> '{result,events,0,status}' is distinct from 'saved' or v -> 'save_version' <> 'null' then raise exception 'FAIL SAVE %', v; end if;
  select * into g from public.game_events e where e.event_id = (batch #>> '{events,0,event_id}')::uuid;
  if (g.analytics_player_id, g.run_id, g.event_source, g.is_test, g.system_type, g.elapsed_ms, g.active_ms, g.event_data, g.occurred_at)
    is distinct from (analytics_id, run_key, 'client', true, 'storage', 9000::bigint, 8000::bigint, '{"duration_ms":1500}'::jsonb, '2026-12-23T01:02:03.456Z'::timestamptz) then raise exception 'FAIL ROW %', to_jsonb(g); end if;
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v #>> '{result,events,0,status}' is distinct from 'duplicate' then raise exception 'FAIL DUPLICATE %', v; end if;
  if (select count(*) from public.game_events e where e.event_id = g.event_id) <> 1 then raise exception 'FAIL TWICE'; end if;

  -- 통신과 오류는 전용 테이블에 남긴다. 응답이 없는 시도는 수신 시각과 코드가 null이다.
  v := public.submit_events(gen_random_uuid(), null, s, null, jsonb_build_object('participation_sequence', 0, 'events', jsonb_build_array(
    jsonb_build_object('event_id', gen_random_uuid(), 'event_type', 'network_request', 'event_sequence', 2, 'occurred_at', '2026-12-23T10:00:00+09:00', 'request_id', s2,
      'data', '{"request_type":"enhance_equipment","attempt_index":1,"sent_at":"2026-12-23T01:00:00Z","is_success":false,"is_timeout":true,"retry_count":0}'::jsonb),
    jsonb_build_object('event_id', gen_random_uuid(), 'event_type', 'game_error', 'event_sequence', 3, 'occurred_at', '2026-12-23T01:00:00Z',
      'data', '{"error_system":"shop","error_type":"NullReference","current_level":13}'::jsonb))));
  if jsonb_path_query_array(v, '$.result.events[*].status') <> '["saved","saved"]' then raise exception 'FAIL LOGS %', v; end if;
  select * into n from public.network_logs a where a.request_id = s2;
  if n.received_at is not null or n.response_code is not null or not n.is_timeout or n.run_id is not null then raise exception 'FAIL NETWORK %', to_jsonb(n); end if;
  select * into x from public.error_logs a where a.event_id = (v #>> '{result,events,1,event_id}')::uuid;
  if x.system_type <> 'shop' or x.current_level <> 13 or x.error_message is not null or x.stack_trace is not null then raise exception 'FAIL ERROR %', to_jsonb(x); end if;

  -- 확정 거절: 서버 판정 위조, 다른 계정의 회차, 모르는 필드, 형식 오류
  for bad in select * from (values
      ('{"event_type":"enhance_attempt"}'::jsonb, 'UNKNOWN_TYPE'), ('{"event_type":"run_clear"}', 'UNKNOWN_TYPE'), ('{"event_type":null}', 'UNKNOWN_TYPE'),
      ('{"event_source":"server"}', 'UNKNOWN_FIELD'), ('{"is_test":false}', 'UNKNOWN_FIELD'), ('{"analytics_player_id":"x"}', 'UNKNOWN_FIELD'),
      ('{"data":{"duration_ms":1,"login_id":"tester"}}', 'UNKNOWN_FIELD'), ('{"data":{}}', 'INVALID_FIELD'), ('{"data":[]}', 'INVALID_FIELD'),
      ('{"data":{"duration_ms":-1}}', 'INVALID_FIELD'), ('{"data":{"duration_ms":"5"}}', 'INVALID_FIELD'), ('{"data":{"duration_ms":1.5}}', 'INVALID_FIELD'),
      ('{"content_id":"a@b.c"}', 'INVALID_FIELD'), ('{"content_id":"123e4567-e89b-12d3-a456-426614174000"}', 'INVALID_FIELD'),
      ('{"content_id":"two words"}', 'INVALID_FIELD'), ('{"occurred_at":"yesterday"}', 'INVALID_FIELD'), ('{"occurred_at":"2026-13-40T00:00:00Z"}', 'INVALID_FIELD'),
      ('{"event_sequence":null}', 'INVALID_FIELD'), ('{"elapsed_ms":null}', 'INVALID_FIELD'), ('{"run_id":"x"}', 'INVALID_FIELD'),
      ('{"event_type":"input_blocked","data":{"reason":null}}', 'INVALID_FIELD'), ('{"event_type":"screen_open","data":{}}', 'INVALID_FIELD'),
      (jsonb_build_object('run_id', other_run), 'INVALID_RUN'), (jsonb_build_object('run_id', gen_random_uuid()), 'INVALID_RUN'),
      ('{"event_type":"game_error","data":{"error_system":"x","error_type":"x","current_level":99999}}', 'INVALID_FIELD'),
      (jsonb_build_object('event_type', 'network_request', 'request_id', s2, 'data',
        '{"request_type":"submit_events","attempt_index":1,"sent_at":"2026-12-23T01:00:00Z","is_success":true,"is_timeout":false,"retry_count":0}'::jsonb), 'UNKNOWN_TYPE')
    ) c (change, reason) loop
    v := public.submit_events(gen_random_uuid(), null, s, null, jsonb_build_object('participation_sequence', 0,
      'events', jsonb_build_array(base || bad.change || jsonb_build_object('event_id', gen_random_uuid()))));
    if v #>> '{result,events,0,status}' is distinct from 'rejected' or v #>> '{result,events,0,reason}' is distinct from bad.reason then raise exception 'FAIL REJECT % %', bad, v; end if;
  end loop;

  -- 30건 중 1건만 일시 실패하면 29건은 남고, 그 1건만 다시 보내면 저장된다. 순서대로 응답한다.
  create function public._analytics_test_fail() returns trigger language plpgsql as 'begin if new.event_sequence = 107 then raise exception ''busy''; end if; return new; end';
  create trigger analytics_test_fail before insert on public.game_events for each row execute function public._analytics_test_fail();
  select jsonb_build_object('participation_sequence', 0, 'events', jsonb_agg(base || jsonb_build_object('event_id', gen_random_uuid(), 'event_sequence', 100 + k) order by k))
    into batch from generate_series(1, 30) k;
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if (select count(*) from jsonb_array_elements(v #> '{result,events}') e where e ->> 'status' = 'saved') <> 29 or v #>> '{result,events,6,status}' <> 'retry'
    or v #>> '{result,events,6,event_id}' <> batch #>> '{events,6,event_id}' then raise exception 'FAIL PARTIAL %', v; end if;
  alter table public.game_events disable trigger analytics_test_fail;
  v := public.submit_events(gen_random_uuid(), null, s, null, jsonb_build_object('participation_sequence', 0, 'events', jsonb_build_array(batch #> '{events,6}')));
  if v #>> '{result,events,0,status}' <> 'saved' then raise exception 'FAIL RETRY %', v; end if;

  -- 묶음 형식
  for bad in select * from (values ('{}'::jsonb), ('{"participation_sequence":0,"events":[]}'), ('{"participation_sequence":0,"events":{}}'), ('{"participation_sequence":0,"events":[{}]}'),
      ('{"participation_sequence":0,"events":["x"]}'), (batch - 'participation_sequence'),
      (jsonb_set(batch, '{events}', (batch -> 'events') || jsonb_build_array(batch #> '{events,0}')))) c (payload) loop
    v := public.submit_events(gen_random_uuid(), null, s, null, bad.payload);
    if v ->> 'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'FAIL BATCH % %', bad, v; end if;
  end loop;

  -- 철회한 뒤에 도착한 묶음과, 철회하고 다시 참여한 뒤에 도착한 이전 묶음은 받지 않는다.
  batch := jsonb_build_object('participation_sequence', 0, 'events', jsonb_build_array(base || jsonb_build_object('event_id', gen_random_uuid())));
  perform public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"declined","notice_version":"2026-12-23","sequence":1}');
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v ->> 'error_code' is distinct from 'ACCESS_DENIED' then raise exception 'FAIL WITHDRAWN %', v; end if;
  perform public.update_analytics_participation(gen_random_uuid(), null, s, null, '{"status":"accepted","notice_version":"2026-12-23","sequence":2}');
  v := public.submit_events(gen_random_uuid(), null, s, null, batch);
  if v ->> 'error_code' is distinct from 'ACCESS_DENIED' then raise exception 'FAIL REJOINED %', v; end if;
  v := public.submit_events(gen_random_uuid(), null, s, null, batch || '{"participation_sequence":2}');
  if v #>> '{result,events,0,status}' is distinct from 'saved' then raise exception 'FAIL CURRENT %', v; end if;
  -- 철회해도 이미 저장한 원본은 그대로다.
  if not exists (select from public.game_events e where e.event_id = g.event_id and e.created_at = g.created_at) then raise exception 'FAIL ORIGINAL'; end if;

  -- 다른 곳에서 로그인하면 이전 세션의 묶음은 거절하고, 새 로그인은 순번 0으로 보낸다.
  update public.active_sessions set session_id = s2 where player_id = u;
  v := public.submit_events(gen_random_uuid(), null, s, null, batch || '{"participation_sequence":2}');
  if v ->> 'error_code' is distinct from 'SESSION_REPLACED' then raise exception 'FAIL REPLACED %', v; end if;
  perform set_config('request.jwt.claims', jsonb_build_object('sub', u, 'session_id', s2, 'role', 'authenticated')::text, true);
  v := public.submit_events(gen_random_uuid(), null, s2, null, batch);
  if v #>> '{result,events,0,status}' is distinct from 'duplicate' then raise exception 'FAIL NEW_SESSION %', v; end if;

  -- 게임 저장, 회차, 요청 기록은 바뀌지 않는다.
  if (select to_jsonb(a) from public.game_saves a where a.player_id = u) <> save_before or (select to_jsonb(a) from public.game_runs a where a.run_id = run_key) <> play_before
    or (select count(*) from public.processed_requests) <> requests_before then raise exception 'FAIL GAME_TOUCHED'; end if;

  -- 원본은 직접 읽거나 고칠 수 없고, 외부에서는 공개 RPC만 부를 수 있다.
  if exists (select from unnest(array['enhancement_logs', 'sale_logs', 'currency_logs', 'destruction_logs', 'game_events', 'network_logs', 'error_logs']) t, unnest(array['anon', 'authenticated']) r
      where has_table_privilege(r, 'public.' || t, 'select, insert, update, delete')) then raise exception 'FAIL TABLE_PRIVILEGE'; end if;
  if has_function_privilege('anon', 'public.submit_events(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or not has_function_privilege('authenticated', 'public.submit_events(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or exists (select from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace and p.proname like '\_analytics\_%' and p.proname <> '_analytics_test_fail'
      and (has_function_privilege('anon', p.oid, 'execute') or has_function_privilege('authenticated', p.oid, 'execute'))) then raise exception 'FAIL PRIVILEGE'; end if;
  raise exception 'EVENTS_OK rollback';
end $t$;
