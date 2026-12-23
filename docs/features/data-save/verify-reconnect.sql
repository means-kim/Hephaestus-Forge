-- SAV-10·29. 빈 PGlite에서 CaseCheck/auth.sql → 마이그레이션 → CaseCheck/player.sql 후 실행한다.
-- 홀드 미완료는 최종 요청이 접수되지 않은 상태다. 실제 버튼 시간은 HoldButtonViewTests에서 검사한다.
do $test$
declare
  u uuid := auth.uid();
  s uuid := (auth.jwt()->>'session_id')::uuid;
  eq uuid := gen_random_uuid();
  req uuid := gen_random_uuid();
  payload jsonb := jsonb_build_object('equipment_id',eq,'attempt_id',gen_random_uuid(),'buff_timer',null);
  g public.game_saves;
  before_hit public.game_saves;
  win jsonb;
  response jsonb;
  phase text;
  expected text;
  totals public.player_statistics;
  book jsonb;
  report jsonb;
  seed integer;
begin
  if not exists(select from auth.users where id=u and email='case01@example.invalid') then
    raise exception 'FAIL LOCAL FIXTURE';
  end if;
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
  response := public.start_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',gen_random_uuid()));
  if response->>'success' is distinct from 'true' then raise exception 'FAIL START %',response->>'error_code'; end if;
  update public.game_saves set current_level=99,highest_level=99,
    play_state=play_state||jsonb_build_object('paused_equipment_id',eq),
    equipment_state=equipment_state||jsonb_build_object('instance_id',eq,'current_level',99,
      'highest_level',99,'initial_level',0,'equipment_id','EQ-020')
    where player_id=u returning * into strict g;

  foreach phase in array array['hold','birth','ending','credits','result','confirmed'] loop
    if phase not in ('hold','birth') then
      response := public.update_ending_phase(gen_random_uuid(),null,s,null,
        jsonb_build_object('run_id',g.run_id,'phase',phase));
      if response->>'success' is distinct from 'true' then raise exception 'FAIL ADVANCE %',phase; end if;
    end if;

    -- 로그아웃 직후의 낡은 요청은 처리 이력이 있더라도 결과를 읽을 수 없다.
    delete from auth.sessions where id=s and user_id=u;
    response := public.enhance_final(req,g.run_id,s,g.save_version,payload);
    if response->>'error_code' is distinct from 'AUTH_REQUIRED' then raise exception 'FAIL LOGOUT %',phase; end if;
    s := gen_random_uuid();
    insert into auth.sessions values(s,u,now(),now());
    perform set_config('request.jwt.claims',(auth.jwt()||jsonb_build_object('session_id',s))::text,true);
    response := public.initialize_player(gen_random_uuid());
    if response#>>'{result,session_id}' is distinct from s::text then raise exception 'FAIL LOGIN %',phase; end if;
    response := public.load_game(gen_random_uuid(),null,s,null,jsonb_build_object(
      'mode',case when phase='hold' then 'resume' else 'check' end,'execution_id',gen_random_uuid()));
    if response->>'success' is distinct from 'true' or response#>>'{result,run,run_id}' is distinct from g.run_id::text
      then raise exception 'FAIL LOAD % %',phase,response->>'error_code'; end if;

    if phase='hold' then
      select * into strict before_hit from public.game_saves where player_id=u;
      if before_hit.current_level<>99 or before_hit.current_gold<>g.current_gold
        or before_hit.equipment_state is distinct from g.equipment_state
        or response#>>'{state_changes,enhance,paused_equipment_id}' is distinct from eq::text
        or exists(select from public.processed_requests where request_id=req) then raise exception 'FAIL HOLD'; end if;
      select n into strict seed from generate_series(1,1000) n
        where (select random() from setseed(n/1000.0)) between 0.18 and 0.22 limit 1;
      perform setseed(seed/1000.0);
      win := public.enhance_final(req,g.run_id,s,before_hit.save_version,payload);
      if win#>>'{result,level_after}' is distinct from '100' then raise exception 'FAIL FINAL %',win->>'error_code'; end if;
      select * into strict totals from public.player_statistics where player_id=u;
      select jsonb_agg(c order by content_id) into book from public.codex_entries c where player_id=u;
      if totals.total_clears<>1 or totals.total_attempts<>1 or not exists(select from public.codex_entries
        where player_id=u and content_id='EQ-021' and status='registered') then raise exception 'FAIL REWARD'; end if;
      continue;
    end if;

    expected := case when phase in ('birth','confirmed') then null else phase end;
    report := response#>'{result,run_result}';
    if report->>'ending_phase' is distinct from expected then raise exception 'FAIL PHASE %',phase; end if;
    if expected is null and report is distinct from 'null'::jsonb then raise exception 'FAIL HIDDEN %',phase; end if;
    if expected is not null and report-'ending_phase' is distinct from (win#>'{result,run_result}')-'ending_phase'
      then raise exception 'FAIL REPORT %',phase; end if;
    if public.enhance_final(req,g.run_id,s,before_hit.save_version,payload) is distinct from win
      or (select x from public.player_statistics x where player_id=u) is distinct from totals
      or (select jsonb_agg(c order by content_id) from public.codex_entries c where player_id=u) is distinct from book
      or not exists(select from public.game_saves where player_id=u and run_id=g.run_id and current_level=100
        and current_gold=g.current_gold and current_ether=g.current_ether and ending_phase=phase)
      then raise exception 'FAIL REPLAY %',phase; end if;
  end loop;
  raise exception 'RECONNECT_OK rollback';
end $test$;
