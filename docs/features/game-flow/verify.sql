-- 회차 시작과 불러오기의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 RUN_OK rollback이다.
-- 공통 처리(_run_request)의 세션·버전·중복 요청은 여기서 다루지 않는다.
do $t$
declare
  u uuid; e1 text := gen_random_uuid(); e2 text := gen_random_uuid(); first_id uuid; second_id uuid;
  v jsonb; before_save jsonb; b02 jsonb; n bigint; stats public.player_statistics; r public.game_runs; g public.game_saves;
begin
  -- 거래 안에만 있는 임시 계정을 쓴다. 다른 세션이 쓰는 테스트 계정이나 실제 유저의 행을 건드리지 않는다.
  u := gen_random_uuid();
  insert into auth.users (id, email) values (u, 'rollback@hephaestus.invalid');
  insert into public.profiles (player_id, login_id) values (u, 'Rollback1');
  insert into public.player_progress (player_id) values (u) on conflict do nothing;
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  select total_runs into n from public.player_statistics where player_id = u;

  -- 저장이 없는 계정
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'check', 'execution_id', e1));
  if v #> '{result,run}' <> 'null' then raise exception 'FAIL EMPTY_CHECK %', v; end if;
  begin
    perform public._handle_load_game(u, null, jsonb_build_object('mode', 'resume', 'execution_id', e1)); raise exception 'FAIL EMPTY_RESUME';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;
  begin
    perform public._handle_start_game(u, null, '{}'); raise exception 'FAIL NO_EXECUTION';
  exception when raise_exception then if sqlerrm <> 'INVALID_REQUEST' then raise; end if; end;

  -- 첫 회차
  v := public._handle_start_game(u, null, jsonb_build_object('execution_id', e1));
  set constraints all immediate; set constraints all deferred;
  first_id := v #>> '{result,run,run_id}';
  if v #> '{result,run}' @> '{"status":"in_progress","resume_count":0,"highest_level":0,"forge_stage":1}' is not true
    or v #>> '{result,run,balance_version_id}' is distinct from (select balance_version_id from public.balance_versions where is_active)
    then raise exception 'FAIL RUN %', v -> 'result'; end if;
  if v #> '{state_changes,active_equipment}' @> '{"equipment_id":"EQ-001","current_level":0,"initial_level":0}' is not true then raise exception 'FAIL EQUIPMENT %', v; end if;
  if v #> '{state_changes,currency}' @> '{"gold":1000,"ether":0}' is not true then raise exception 'FAIL CURRENCY %', v #> '{state_changes,currency}'; end if;
  if jsonb_array_length(v #> '{state_changes,shop,slots}') <> 3 then raise exception 'FAIL SHOP'; end if;
  if not v #> '{state_changes,codex,entries}' @> '[{"content_id":"EQ-001","status":"registered"}]' then raise exception 'FAIL CODEX'; end if;
  if not v -> 'state_changes' ?& array['storage','relics','synergy','synergy_records','buffs','enhance','run'] then raise exception 'FAIL KEYS'; end if;
  if v #> '{state_changes,enhance,preview}' is null or v #> '{state_changes,enhance}' @> '{"combo":0,"paused_equipment_id":null}' is not true then raise exception 'FAIL ENHANCE'; end if;
  if (select total_runs from public.player_statistics where player_id = u) <> n + 1 then raise exception 'FAIL TOTAL_RUNS'; end if;
  begin
    perform public._handle_start_game(u, null, jsonb_build_object('execution_id', e1)); raise exception 'FAIL IN_PROGRESS';
  exception when raise_exception then if sqlerrm <> 'RUN_IN_PROGRESS' then raise; end if; end;

  -- 조회만으로는 저장이 바뀌지 않는다.
  select to_jsonb(s) into before_save from public.game_saves s where player_id = u;
  perform public._handle_load_game(u, null, jsonb_build_object('mode', 'check', 'execution_id', e2));
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'sync', 'execution_id', e2));
  if (select to_jsonb(s) from public.game_saves s where player_id = u) <> before_save then raise exception 'FAIL READ_ONLY'; end if;
  if (select resume_count from public.game_runs where run_id = first_id) <> 0 then raise exception 'FAIL READ_RESUME'; end if;

  -- 진행하던 상태: 99강, 파괴 버프, SB02, R12 적립, 잠근 상품
  perform public._relic_equip(u, 'R12', 0, 1);
  b02 := jsonb_build_object('instance_id', gen_random_uuid(), 'buff_id', 'B01', 'level', 1, 'acquired_order', 1, 'granted_uses', 2, 'remaining_uses', 2);
  update public.game_saves s set current_level = 99, highest_level = 99, forge_stage = 7, current_combo = 7, current_gold = 77, current_ether = 5,
      equipment_state = s.equipment_state || '{"current_level":99,"highest_level":99,"equipment_id":"EQ-020"}', destruction_buffs = jsonb_build_array(b02),
      relic_state = jsonb_set(s.relic_state, '{0,free_stock}', '1'),
      pending_effects = '[{"effect_id":"SB02","owner_type":"player","remaining_uses":1,"acquired_order":2}]',
      shop_state = jsonb_set(s.shop_state, '{products,1,is_locked}', 'true'), play_state = s.play_state || '{"paused_equipment_id":null}'
    where player_id = u;
  set constraints all immediate; set constraints all deferred;
  update public.player_progress set target_level = 30, target_enabled = true where player_id = u;
  perform public._codex_register_equipment(u, 0, 0, 5, false);

  -- 같은 실행에서 이어하면 버프를 유지하고, 새 실행이면 파괴 버프만 지운다.
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'resume', 'execution_id', e1));
  if jsonb_array_length((select destruction_buffs from public.game_saves where player_id = u)) <> 1 or v #> '{result,buff_events}' <> '[]' then raise exception 'FAIL SAME_EXECUTION'; end if;
  if v #> '{state_changes,enhance,paused_equipment_id}' <> v #> '{state_changes,active_equipment,instance_id}' then raise exception 'FAIL PAUSE'; end if;
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'resume', 'execution_id', e2));
  select * into g from public.game_saves where player_id = u;
  if g.destruction_buffs <> '[]' or v #> '{result,buff_events,0,reason}' <> '"restarted"' then raise exception 'FAIL RESTART %', v -> 'result'; end if;
  if g.pending_effects not in ('[{"effect_id":"SB02","owner_type":"player","remaining_uses":1,"acquired_order":2}]') or g.current_combo <> 7 or g.current_gold <> 77
    or not g.relic_state @> '[{"relic_id":"R12","free_stock":1}]' or not g.shop_state #> '{products,1}' @> '{"is_locked":true}' then raise exception 'FAIL KEEP %', to_jsonb(g); end if;
  if v #> '{result,run}' @> jsonb_build_object('run_id', first_id, 'resume_count', 2) is not true then raise exception 'FAIL RESUME_COUNT'; end if;
  v := public._handle_load_game(u, null, jsonb_build_object('mode', 'resume', 'execution_id', e2));
  if v #> '{result,buff_events}' <> '[]' then raise exception 'FAIL CLEAR_TWICE'; end if;

  -- 교체 도중 실패하면 이전 회차가 그대로 남는다.
  select to_jsonb(s) into before_save from public.game_saves s where player_id = u;
  begin
    update public.balance_versions set is_active = false;
    perform public._handle_start_game(u, first_id, jsonb_build_object('execution_id', e2)); raise exception 'FAIL NO_VERSION';
  exception when raise_exception then if sqlerrm <> 'ACTIVE_VERSION_MISSING' then raise; end if; end;
  if (select to_jsonb(s) from public.game_saves s where player_id = u) <> before_save
    or (select status from public.game_runs where run_id = first_id) <> 'in_progress' then raise exception 'FAIL REPLACE_ROLLBACK'; end if;

  -- 교체
  v := public._handle_start_game(u, first_id, jsonb_build_object('execution_id', e2));
  set constraints all immediate; set constraints all deferred;
  second_id := v #>> '{result,run,run_id}';
  select * into r from public.game_runs where run_id = first_id;
  if second_id = first_id or r.status <> 'replaced' or r.ended_at is null or r.final_state @> '{"gold":77,"level":99,"highest_level":99}' is not true then raise exception 'FAIL REPLACED %', to_jsonb(r); end if;
  select * into g from public.game_saves where player_id = u;
  if g.run_id <> second_id or g.current_combo <> 0 or g.forge_stage <> 1 or g.relic_state <> '[]' or g.pending_effects <> '[]' or g.inventory_state <> '[]'
    or g.shop_state #> '{products}' @> '[{"is_locked":true}]' then raise exception 'FAIL RESET %', to_jsonb(g); end if;
  -- 첫 회차에서 등록한 +5 장비의 보상 20골드가 두 번째 회차의 시작 골드에 반영된다.
  if g.current_gold <> 1020 then raise exception 'FAIL GROWTH_GOLD %', g.current_gold; end if;
  if v #> '{state_changes,enhance}' @> '{"target_level":30,"target_enabled":true}' is not true then raise exception 'FAIL TARGET_KEPT'; end if;
  select * into stats from public.player_statistics where player_id = u;
  if stats.total_runs <> n + 2 or stats.total_game_overs + stats.total_abandons + stats.total_clears <> 0 then raise exception 'FAIL COUNTS %', to_jsonb(stats); end if;

  -- 외부에서는 공개 RPC만 부를 수 있다.
  if has_function_privilege('anon', 'public.start_game(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or has_function_privilege('authenticated', 'public._handle_start_game(uuid,uuid,jsonb)', 'execute')
    or has_function_privilege('authenticated', 'public._run_finish(uuid,text)', 'execute')
    or not has_function_privilege('authenticated', 'public.load_game(uuid,uuid,uuid,bigint,jsonb)', 'execute') then raise exception 'FAIL PRIVILEGE'; end if;
  raise exception 'RUN_OK rollback';
end $t$;
