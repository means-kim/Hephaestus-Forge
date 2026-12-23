-- 회차 마감과 결과 확인의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 FINISH_OK rollback이다.
do $t$
declare
  u uuid; ex jsonb := jsonb_build_object('execution_id', gen_random_uuid()); run_key uuid; eq uuid; tries int := 0; kind text;
  v jsonb; rep jsonb; st jsonb; s0 public.player_statistics; s1 public.player_statistics; r public.game_runs; g public.game_saves;
begin
  -- 실제 유저는 고르지 않는다. 테스트 계정이거나 플레이 기록이 없는 계정만 쓴다.
  select p.player_id, cur.run_id into u, run_key from public.profiles p join public.player_progress x using (player_id) join public.player_statistics s using (player_id)
    left join public.game_runs cur on cur.player_id = p.player_id and cur.status = 'in_progress'
    where p.login_id ilike 'coretest%' or not exists (select from public.game_runs a where a.player_id = p.player_id) limit 1;
  if u is null then raise exception 'NEED_TEST_PROFILE'; end if;
  v := public._handle_start_game(u, run_key, ex); run_key := v #>> '{result,run,run_id}';
  if v #> '{result,run_result}' <> 'null' then raise exception 'FAIL START %', v -> 'result'; end if;
  select * into s0 from public.player_statistics where player_id = u;
  update public.game_runs a set started_at = now() - interval '600 seconds' where a.run_id = run_key;

  -- 클리어: 확률이 있으므로 성공할 때까지 99강을 다시 만든다.
  loop
    tries := tries + 1; eq := gen_random_uuid();
    if tries > 60 then raise exception 'FAIL NEVER_CLEARED'; end if;
    update public.game_saves set current_level = 99, highest_level = 99, relic_state = '[]', pending_effects = '[]',
      play_state = play_state || jsonb_build_object('paused_equipment_id', eq),
      equipment_state = equipment_state || jsonb_build_object('instance_id', eq, 'current_level', 99, 'initial_level', 0, 'highest_level', 99, 'equipment_id', 'EQ-020', 'used_effects', '[]'::jsonb),
      destruction_buffs = jsonb_build_array(jsonb_build_object('instance_id', gen_random_uuid(), 'buff_id', 'B06', 'level', 1, 'acquired_order', 1, 'granted_uses', 2, 'remaining_uses', 2))
      where player_id = u;
    v := public._handle_enhance_final(u, run_key, jsonb_build_object('equipment_id', eq, 'attempt_id', gen_random_uuid(), 'buff_timer', null,
      'play_time', jsonb_build_object('elapsed_ms', 300000, 'active_ms', 200000)));
    exit when (v #>> '{result,is_cleared}')::boolean;
    if v -> 'result' ? 'run_result' or (select status from public.game_runs where run_id = run_key) <> 'in_progress' then raise exception 'FAIL DESTROY_FINISHED'; end if;
  end loop;
  set constraints all immediate; set constraints all deferred;
  rep := v #> '{result,run_result}'; st := v -> 'state_changes';
  select * into r from public.game_runs where run_id = run_key; select * into g from public.game_saves where player_id = u;
  select * into s1 from public.player_statistics where player_id = u;
  if (r.status, r.end_reason, r.clear_ms, r.elapsed_ms) is distinct from ('cleared', 'cleared', 300000::bigint, 300000::bigint) or r.ended_at is null then raise exception 'FAIL CLEAR_RUN %', to_jsonb(r); end if;
  if s1.total_clears <> s0.total_clears + 1 or s1.fastest_clear_ms <> 300000 or s1.total_game_overs <> s0.total_game_overs or s1.total_play_ms <> s0.total_play_ms + 300000 then raise exception 'FAIL CLEAR_STATS %', to_jsonb(s1); end if;
  if g.ending_phase <> 'birth' or g.destruction_buffs <> '[]' or g.pending_effects <> '[]' then raise exception 'FAIL CLEAR_SAVE %', to_jsonb(g); end if;
  if rep @> jsonb_build_object('run_id', run_key, 'status', 'cleared', 'ending_phase', 'birth', 'clear_ms', 300000) is not true
    or rep -> 'final_state' @> '{"level":100,"equipment_id":"EQ-021","new_records":["highest_level","fastest_clear_ms"]}' is not true
    or (rep #>> '{statistics,final_attempt_count}')::int <> tries or (rep #>> '{statistics,final_destruction_count}')::int <> tries - 1 then raise exception 'FAIL REPORT %', rep; end if;
  -- 초심을 등록한 성장까지 들어간다.
  if (rep #>> '{final_state,codex_growth,gold_bonus}')::int < (rep #>> '{initial_growth,gold_bonus}')::int + 300
    or not exists (select from public.codex_entries where player_id = u and content_id = 'EQ-021' and status = 'registered') then raise exception 'FAIL GROWTH %', rep; end if;
  if st -> 'buffs' <> '[]' or st #> '{enhance,preview}' <> 'null' or st #>> '{active_equipment,current_level}' <> '100' then raise exception 'FAIL CLEAR_STATE %', st; end if;

  -- 끝난 회차는 다시 마감하거나 진행할 수 없다.
  foreach kind in array array['finish', 'time', 'resume', 'enhance'] loop
    begin
      if kind = 'finish' then perform public._run_finish(u, 'game_over');
      elsif kind = 'time' then perform public._handle_update_play_state(u, run_key, '{"play_time":{"elapsed_ms":400000,"active_ms":1}}');
      elsif kind = 'resume' then perform public._handle_load_game(u, null, ex || '{"mode":"resume"}');
      else perform public._handle_enhance_equipment(u, run_key, jsonb_build_object('equipment_id', eq, 'buff_timer', null)); end if;
      raise exception 'FAIL ENDED_%', kind;
    exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;
  end loop;

  -- 탄생과 상세 화면에서 꺼지면 타이틀에서 새로 시작한다. 결과를 돌려주지 않지만 클리어 기록은 남는다.
  v := public._handle_load_game(u, null, ex || '{"mode":"check"}');
  if v #> '{result,run_result}' <> 'null' or v #>> '{result,run,status}' <> 'cleared' then raise exception 'FAIL BIRTH %', v; end if;
  begin
    perform public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'credits')); raise exception 'FAIL BIRTH_SKIPPED';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;
  v := public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'ending'));
  if v #>> '{result,run_result,ending_phase}' <> 'ending' then raise exception 'FAIL ENDING %', v; end if;

  -- 엔딩 단계: 건너뛰지 못하고, 지난 단계를 다시 보내도 되돌아가지 않는다. 확인하기 전에는 언제든 결과를 받는다.
  begin
    perform public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'result')); raise exception 'FAIL SKIPPED';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;
  perform public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'credits'));
  perform public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'ending'));
  if public._handle_load_game(u, null, ex || '{"mode":"check"}') #>> '{result,run_result,ending_phase}' <> 'credits' then raise exception 'FAIL CREDITS'; end if;
  perform public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'result'));
  v := public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'confirmed'));
  if v #> '{result,run_result}' <> 'null' or v #>> '{result,run,status}' <> 'cleared' then raise exception 'FAIL CONFIRM %', v; end if;
  foreach v in array array['{"phase":"result"}', jsonb_build_object('run_id', run_key, 'phase', 'x'), jsonb_build_object('run_id', run_key)]::jsonb[] loop
    begin perform public._handle_update_ending_phase(u, null, v); raise exception 'FAIL ACCEPTED %', v;
    exception when raise_exception then if sqlerrm like 'FAIL%' then raise; end if; end;
  end loop;

  -- 게임 오버와 포기: 결과 화면부터 시작하고, 확인하지 않아도 다시 도전할 수 있다. 느린 기록과 낮은 단계는 신기록이 아니다.
  foreach kind in array array['game_over', 'abandoned'] loop
    v := public._handle_start_game(u, null, ex); run_key := v #>> '{result,run,run_id}';
    if v #> '{result,run_result}' <> 'null' or v #>> '{result,run,status}' <> 'in_progress' then raise exception 'FAIL RETRY %', v -> 'result'; end if;
    if (v #>> '{state_changes,currency,gold}')::int < 1300 then raise exception 'FAIL NEXT_GOLD %', v #> '{state_changes,currency}'; end if;
    update public.game_saves set pending_effects = '[{"effect_id":"SB02","owner_type":"player","remaining_uses":1,"acquired_order":1}]' where player_id = u;
    begin perform public._handle_update_ending_phase(u, null, jsonb_build_object('run_id', run_key, 'phase', 'confirmed')); raise exception 'FAIL CONFIRM_PLAYING';
    exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;
    perform public._run_finish(u, kind);
    rep := public._handle_load_game(u, null, ex || '{"mode":"check"}') #> '{result,run_result}';
    if rep @> jsonb_build_object('run_id', run_key, 'status', kind, 'ending_phase', 'result', 'clear_ms', null) is not true or rep #> '{final_state,new_records}' <> '[]'
      or (select pending_effects from public.game_saves where player_id = u) <> '[]' then raise exception 'FAIL % %', kind, rep; end if;
  end loop;

  -- 교체는 종료 횟수에 넣지 않는다.
  v := public._handle_start_game(u, null, ex);
  perform public._handle_start_game(u, (v #>> '{result,run,run_id}')::uuid, ex);
  select * into s1 from public.player_statistics where player_id = u;
  if (s1.total_clears, s1.total_game_overs, s1.total_abandons, s1.total_runs, s1.fastest_clear_ms)
    is distinct from (s0.total_clears + 1, s0.total_game_overs + 1, s0.total_abandons + 1, s0.total_runs + 4, 300000::bigint) then raise exception 'FAIL COUNTS %', to_jsonb(s1); end if;
  begin perform public._run_finish(u, 'suspended'); raise exception 'FAIL STATUS';
  exception when raise_exception then if sqlerrm not like 'UNSUPPORTED_RUN_STATUS%' then raise; end if; end;

  -- 로그인하지 않으면 거절하고, 외부에서는 공개 RPC만 부를 수 있다.
  v := public.update_ending_phase(gen_random_uuid(), null, gen_random_uuid(), null, '{}');
  if v ->> 'error_code' <> 'AUTH_REQUIRED' then raise exception 'FAIL AUTH %', v; end if;
  if has_function_privilege('anon', 'public.update_ending_phase(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or not has_function_privilege('authenticated', 'public.update_ending_phase(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or exists (select from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace and (p.proname like '\_run\_%' or p.proname in ('_handle_update_ending_phase', '_handle_enhance_final'))
      and (has_function_privilege('anon', p.oid, 'execute') or has_function_privilege('authenticated', p.oid, 'execute'))) then raise exception 'FAIL PRIVILEGE'; end if;
  raise exception 'FINISH_OK rollback';
end $t$;
