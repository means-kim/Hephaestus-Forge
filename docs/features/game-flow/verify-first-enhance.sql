-- 계정의 첫 강화(T01) 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 FIRST_OK rollback이다.
do $t$
declare
  u uuid := gen_random_uuid(); sid uuid := gen_random_uuid(); req uuid := gen_random_uuid(); run_key uuid;
  v jsonb; again jsonb; p jsonb; eq jsonb; ver bigint; i int; n int := 0; st public.player_statistics;
begin
  -- 거래 안에만 있는 임시 계정을 쓴다.
  insert into auth.users (id, email) values (u, 'rollback@hephaestus.invalid');
  insert into public.profiles (player_id, login_id) values (u, 'Rollback1');
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  insert into public.player_progress (player_id, tutorial_state) values (u, '{"seen": 1}') on conflict (player_id) do update set tutorial_state = excluded.tutorial_state;
  insert into auth.sessions (id, user_id, created_at, updated_at) values (sid, u, now(), now());
  insert into public.active_sessions (player_id, session_id) values (u, sid);
  perform set_config('request.jwt.claims', jsonb_build_object('sub', u, 'session_id', sid, 'role', 'authenticated')::text, true);

  v := public._handle_start_game(u, null, jsonb_build_object('execution_id', gen_random_uuid()));
  run_key := v #>> '{result,run,run_id}';
  p := v #> '{state_changes,enhance,preview}';
  if p @> '{"is_free": true, "free_source": "T01", "is_affordable": true, "cost": 10, "probabilities": {"success": 1, "great_success": 0, "destroy": 0, "failure": 0}}' is not true
    or jsonb_array_length(p -> 'steps') <> 4 then raise exception 'FAIL PREVIEW %', p; end if;

  -- 골드가 없어도 회생 안내나 게임 오버로 가지 않는다.
  update public.game_saves set current_gold = 0 where player_id = u;
  if public._flow_evaluate(u) ->> 'status' <> 'ready' then raise exception 'FAIL FLOW %', public._flow_evaluate(u); end if;
  update public.game_saves set current_gold = 1000 where player_id = u;
  select save_version, equipment_state -> 'instance_id' into ver, eq from public.game_saves where player_id = u;

  -- 거절한 입력은 기회를 쓰지 않는다.
  v := public.enhance_equipment(gen_random_uuid(), run_key, sid, ver, jsonb_build_object('equipment_id', gen_random_uuid(), 'buff_timer', null));
  if v ->> 'error_code' <> 'INVALID_EQUIPMENT' or not public._enhance_is_first(u) then raise exception 'FAIL REJECT %', v; end if;

  -- 첫 강화와 같은 요청의 재전송
  v := public.enhance_equipment(req, run_key, sid, ver, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
  again := public.enhance_equipment(req, run_key, sid, ver, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
  if v -> 'result' @> '{"initial_result": "success", "level_after": 1, "actual_cost": 0, "free_source": "T01", "new_combo": 1, "is_tutorial_adjusted": true}' is not true
    or v <> again then raise exception 'FAIL FIRST % %', v, again; end if;
  if v #> '{state_changes,enhance}' @> '{"attempt_count": 1, "preview": {"is_free": false, "level": 1}}' is not true
    or v #> '{state_changes,currency,gold}' <> '1000' or v #>> '{state_changes,flow,status}' <> 'ready' then raise exception 'FAIL STATE %', v -> 'state_changes'; end if;
  select * into st from public.player_statistics where player_id = u;
  if st.total_attempts <> 1 or (select run_statistics ->> 'success_count' from public.game_runs where run_id = run_key) <> '1' then raise exception 'FAIL STATISTICS'; end if;
  if (select tutorial_state from public.player_progress where player_id = u) <> '{"seen": 1, "completed": ["T01"]}' then raise exception 'FAIL PROGRESS'; end if;

  -- 다시 접속해도 무료가 아니고, 두 번째 강화는 비용을 낸다.
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'resume', 'execution_id', gen_random_uuid()));
  if v #> '{state_changes,enhance,preview,is_free}' <> 'false' then raise exception 'FAIL RELOAD'; end if;
  select save_version into ver from public.game_saves where player_id = u;
  v := public.enhance_equipment(gen_random_uuid(), run_key, sid, ver, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
  if v -> 'result' @> '{"is_free": false, "is_tutorial_adjusted": false}' is not true or (v #>> '{result,actual_cost}')::int <= 0 then raise exception 'FAIL SECOND %', v; end if;

  -- 새 회차의 첫 강화에도 일반 규칙을 쓴다.
  v := public._handle_start_game(u, run_key, jsonb_build_object('execution_id', gen_random_uuid(), 'replace_run_id', run_key));
  p := v #> '{state_changes,enhance,preview}';
  if p @> '{"is_free": false, "cost": 10}' is not true or (p #>> '{probabilities,success}')::numeric = 1 then raise exception 'FAIL NEW_RUN %', p; end if;

  if has_function_privilege('authenticated', 'public._enhance_is_first(uuid)', 'execute') or has_function_privilege('authenticated', 'public._enhance_plan(uuid,boolean)', 'execute')
    or has_function_privilege('anon', 'public._handle_enhance_equipment(uuid,uuid,jsonb)', 'execute') then raise exception 'FAIL GRANTS'; end if;
  raise exception 'FIRST_OK rollback';
end $t$;
