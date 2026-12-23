-- 회생 판정, 게임 오버와 포기의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 RECOVERY_OK rollback이다.
do $t$
declare
  u uuid; ex jsonb := jsonb_build_object('execution_id', gen_random_uuid()); run_key uuid; c jsonb; f jsonb; v jsonb; before jsonb; act jsonb;
  s0 public.player_statistics; s1 public.player_statistics; plan jsonb; t0 timestamptz;
  -- shop에 없는 칸은 구매 완료로 둔다. 기본값: 골드·에테르·무료 갱신 0, 활성 장비 +0
  cases constant jsonb := '[
    {"n": "GOLD", "gold": 10, "want": "ready"},
    {"n": "FINAL", "level": 99, "want": "ready"},
    {"n": "R12", "relics": [["R12", 0]], "stock": 1, "want": "ready"},
    {"n": "SB02", "sb02": true, "want": "ready"},
    {"n": "R08", "relics": [["R08", 0]], "want": "ready"},
    {"n": "BROKE", "want": "exhausted"},
    {"n": "ZERO_SALE", "gold": 10, "level": 40, "initial": 40, "want": "recoverable", "type": "sell_equipment"},
    {"n": "STORE", "gold": 10, "level": 12, "want": "recoverable", "type": "store_equipment"},
    {"n": "SELL_ACTIVE", "level": 1, "want": "recoverable", "type": "sell_equipment"},
    {"n": "SELL_STORED", "stored": [1], "want": "recoverable", "type": "sell_equipment"},
    {"n": "SWAP_FINAL", "level": 5, "stored": [99], "want": "recoverable", "type": "swap_equipment"},
    {"n": "MOVE", "gold": 7, "relics": [["R02", 0], ["R15", 4]], "want": "recoverable", "type": "move_relic"},
    {"n": "MOVED", "gold": 7, "relics": [["R02", 0], ["R15", 1]], "want": "ready"},
    {"n": "R19", "gold": 10, "relics": [["R19", 0]], "want": "exhausted"},
    {"n": "REPLACE_R19", "gold": 10, "relics": [["R19", 0]], "shop": ["R01"], "want": "recoverable", "type": "purchase_relic"},
    {"n": "BUY_R08", "ether": 1, "shop": ["R08"], "want": "recoverable", "type": "purchase_relic"},
    {"n": "USELESS_SHOP", "ether": 1, "shop": ["R01", "R04", "R05"], "want": "exhausted"},
    {"n": "PAID_REFRESH", "ether": 2, "shop": ["R01", "R04", "R05"], "want": "recoverable", "type": "refresh_shop", "chance": true},
    {"n": "FREE_REFRESH", "ether": 1, "free": 1, "want": "recoverable", "type": "refresh_shop", "chance": true},
    {"n": "FREE_NO_ETHER", "free": 1, "want": "exhausted"},
    {"n": "FREE_REPLACE", "free": 1, "relics": [["R11", 0]], "want": "recoverable", "type": "refresh_shop", "chance": true},
    {"n": "REFUND_ONLY", "relics": [["R17", 0]], "want": "exhausted"},
    {"n": "REPLACE_THEN_REFRESH", "relics": [["R17", 0]], "shop": ["R01"], "want": "recoverable", "type": "purchase_relic", "chance": true},
    {"n": "SALE_CHANCE", "level": 1, "relics": [["R19", 0], ["R09", 3]], "want": "recoverable", "type": "sell_equipment", "chance": true},
    {"n": "CERTAIN_FIRST", "ether": 2, "shop": ["R08"], "want": "recoverable", "type": "purchase_relic"}
  ]';
begin
  -- 실제 유저는 고르지 않는다. 테스트 계정이거나 플레이 기록이 없는 계정만 쓴다.
  select p.player_id, cur.run_id into u, run_key from public.profiles p join public.player_progress x using (player_id) join public.player_statistics s using (player_id)
    left join public.game_runs cur on cur.player_id = p.player_id and cur.status = 'in_progress'
    where p.login_id ilike 'coretest%' or not exists (select from public.game_runs a where a.player_id = p.player_id) limit 1;
  if u is null then raise exception 'NEED_TEST_PROFILE'; end if;
  v := public._flow_after_request('start_game', u, ex, public._handle_start_game(u, run_key, ex)); run_key := v #>> '{result,run,run_id}';
  if v #>> '{state_changes,flow,status}' <> 'ready' then raise exception 'FAIL START %', v #> '{state_changes,flow}'; end if;

  for c in select * from jsonb_array_elements(cases) loop
    update public.game_saves g set current_gold = coalesce((c ->> 'gold')::int, 0), current_ether = coalesce((c ->> 'ether')::int, 0),
      current_level = coalesce((c ->> 'level')::int, 0), highest_level = 99,
      equipment_state = g.equipment_state || jsonb_build_object('current_level', coalesce((c ->> 'level')::int, 0), 'initial_level', coalesce((c ->> 'initial')::int, 0),
        'highest_level', 99, 'equipment_id', 'EQ-' || lpad((coalesce((c ->> 'level')::int, 0) / 5 + 1)::text, 3, '0')),
      inventory_state = (select coalesce(jsonb_agg(g.equipment_state || jsonb_build_object('instance_id', gen_random_uuid(), 'current_level', x::int, 'initial_level', 0,
        'highest_level', 99, 'equipment_id', 'EQ-' || lpad((x::int / 5 + 1)::text, 3, '0'), 'slot_index', i - 1, 'stored_order', i)), '[]')
        from jsonb_array_elements_text(c -> 'stored') with ordinality e (x, i)),
      relic_state = (select coalesce(jsonb_agg(jsonb_build_object('instance_id', gen_random_uuid(), 'relic_id', x -> 0, 'slot_index', x -> 1, 'consumed_uses', 0, 'current_charges', 0,
        'trigger_progress', 0, 'growth_count', 0, 'free_stock', coalesce((c ->> 'stock')::int, 0), 'free_stock_order', c -> 'stock', 'acquired_at', now(),
        'purchase_price', (select r -> 'price' from public._relic_rules(u, 'relics') r where r -> 'relic_id' = x -> 0))), '[]') from jsonb_array_elements(c -> 'relics') x),
      pending_effects = case when c ? 'sb02' then jsonb_build_array(jsonb_build_object('effect_id', 'SB02', 'source_synergy_id', 'S03', 'effect_type', 'next_free_enhance', 'value', 1,
        'remaining_uses', 1, 'owner_type', 'player', 'equipment_instance_id', null, 'granted_at', now(), 'acquired_order', 1)) else '[]' end,
      shop_state = g.shop_state || jsonb_build_object('free_refresh_remaining', coalesce((c ->> 'free')::int, 0), 'free_refresh_granted_max', 2,
        'products', (select jsonb_agg(jsonb_build_object('slot_index', i, 'relic_id', coalesce(c -> 'shop' ->> i, 'R0' || (i + 3)), 'is_locked', false, 'is_new_slot', true,
          'is_purchased', c -> 'shop' ->> i is null)) from generate_series(0, 2) i))
      where g.player_id = u;
    select to_jsonb(g) into before from public.game_saves g where g.player_id = u;
    f := public._flow_evaluate(u); plan := public._enhance_plan(u, true);
    if f ->> 'status' <> c ->> 'want' or f #>> '{first_action,type}' is distinct from c ->> 'type' or (f ->> 'is_chance')::boolean <> coalesce((c ->> 'chance')::boolean, false)
      then raise exception 'FAIL % %', c ->> 'n', f; end if;
    if (f ->> 'status' = 'ready') <> (plan ->> 'is_affordable')::boolean or (f ->> 'cost')::int <> (plan ->> 'cost')::int then raise exception 'FAIL PLAN % % %', c ->> 'n', f, plan; end if;
    if before <> (select to_jsonb(g) from public.game_saves g where g.player_id = u) then raise exception 'FAIL SIDE_EFFECT %', c ->> 'n'; end if;
    -- 안내한 행동을 실제로 하면 강화할 수 있거나 다음 안내가 이어진다. 확률 경로는 빗나갈 수 있어 확정 경로만 본다.
    act := f -> 'first_action';
    if c ->> 'want' = 'recoverable' and not (f ->> 'is_chance')::boolean and act ->> 'type' <> 'move_relic' then
      v := case act ->> 'type'
        when 'sell_equipment' then public._handle_sell_equipment(u, run_key, act)
        when 'store_equipment' then public._handle_store_equipment(u, run_key, act)
        when 'swap_equipment' then public._handle_swap_equipment(u, run_key, act)
        else public._handle_purchase_relic(u, run_key, act || jsonb_build_object('shop_version', (select shop_state -> 'shop_version' from public.game_saves where player_id = u))) end;
      if public._flow_evaluate(u) ->> 'status' <> 'ready' then raise exception 'FAIL FOLLOW % %', c ->> 'n', public._flow_evaluate(u); end if;
    end if;
  end loop;

  -- 마지막 기회 경고: 에테르 1개로 R08이 아닌 것을 사거나 갱신하면 끝난다.
  update public.game_saves g set current_gold = 0, current_ether = 1, current_level = 0, relic_state = '[]', inventory_state = '[]',
    equipment_state = g.equipment_state || '{"current_level": 0, "initial_level": 0, "equipment_id": "EQ-001"}',
    shop_state = g.shop_state || '{"free_refresh_remaining": 0, "products": [
      {"slot_index": 0, "relic_id": "R08", "is_locked": false, "is_new_slot": true, "is_purchased": false},
      {"slot_index": 1, "relic_id": "R01", "is_locked": false, "is_new_slot": true, "is_purchased": false},
      {"slot_index": 2, "relic_id": "R11", "is_locked": false, "is_new_slot": true, "is_purchased": false}]}' where g.player_id = u;
  foreach v in array array['[null, false]', '[{"type": "purchase_relic", "slot_index": 0, "relic_id": "R08"}, false]',
      '[{"type": "purchase_relic", "slot_index": 1, "relic_id": "R01", "replace_relic_slot": null}, true]', '[{"type": "refresh_shop"}, true]']::jsonb[] loop
    f := public._handle_check_recovery(u, run_key, jsonb_build_object('action', v -> 0));
    if f #> '{result,is_last_chance}' <> v -> 1 or f #>> '{state_changes,flow,status}' <> 'recoverable' then raise exception 'FAIL LAST_CHANCE % %', v, f; end if;
  end loop;
  foreach v in array array['{"type": "x"}', '{"type": "purchase_relic", "slot_index": 1, "relic_id": "R02"}', '{"type": "purchase_relic", "slot_index": 2, "relic_id": "R11"}']::jsonb[] loop
    begin perform public._handle_check_recovery(u, run_key, jsonb_build_object('action', v)); raise exception 'FAIL ACCEPTED %', v;
    exception when raise_exception then if sqlerrm not in ('INVALID_REQUEST', 'SHOP_CHANGED', 'INSUFFICIENT_ETHER') then raise; end if; end;
  end loop;

  -- 포기: 회생 안내에서만 할 수 있고 마지막 시간까지 센다.
  select * into s0 from public.player_statistics where player_id = u;
  update public.game_runs set started_at = now() - interval '600 seconds' where run_id = run_key;
  update public.game_saves set current_gold = 10 where player_id = u;
  begin perform public._handle_finish_run(u, run_key, '{}'); raise exception 'FAIL ABANDON_READY';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if; end;
  update public.game_saves set current_gold = 0 where player_id = u;
  v := public._handle_finish_run(u, run_key, '{"play_time": {"elapsed_ms": 20000, "active_ms": 10000}}');
  if v #> '{result,run_result}' @> jsonb_build_object('run_id', run_key, 'status', 'abandoned', 'ending_phase', 'result', 'elapsed_ms', 20000) is not true then raise exception 'FAIL ABANDON %', v; end if;

  -- 게임 오버: 요청의 결과는 그대로 두고 판정과 회차 결과를 더한다. 조회와 시간 저장은 다시 판정하지 않는다.
  v := public._handle_start_game(u, null, ex); run_key := v #>> '{result,run,run_id}';
  update public.game_runs set started_at = now() - interval '600 seconds' where run_id = run_key;
  update public.game_saves g set current_gold = 0, current_ether = 0, shop_state = g.shop_state || '{"free_refresh_remaining": 0}' where g.player_id = u;
  v := '{"result": {"a": 1}, "state_changes": {"b": 2}}';
  if public._flow_after_request('update_play_state', u, '{}', v) <> v or public._flow_after_request('load_game', u, '{"mode": "check"}', v) <> v
    or (select status from public.game_runs where run_id = run_key) <> 'in_progress' then raise exception 'FAIL SKIPPED'; end if;
  v := public._flow_after_request('refresh_shop', u, '{"play_time": {"elapsed_ms": 30000, "active_ms": 1000}}', v);
  if v @> '{"result": {"a": 1}, "state_changes": {"b": 2, "flow": {"status": "exhausted"}, "enhance": {"preview": null}}}' is not true
    or v #> '{result,run_result}' @> jsonb_build_object('run_id', run_key, 'status', 'game_over', 'ending_phase', 'result', 'elapsed_ms', 30000) is not true then raise exception 'FAIL GAME_OVER %', v; end if;
  if public._flow_after_request('refresh_shop', u, '{}', v) <> v then raise exception 'FAIL TWICE'; end if;
  select * into s1 from public.player_statistics where player_id = u;
  if (s1.total_abandons, s1.total_game_overs, s1.total_play_ms) is distinct from (s0.total_abandons + 1, s0.total_game_overs + 1, s0.total_play_ms + 50000) then raise exception 'FAIL COUNTS %', to_jsonb(s1); end if;

  if has_function_privilege('anon', 'public.check_recovery(uuid,uuid,uuid,bigint,jsonb)', 'execute') or has_function_privilege('anon', 'public.finish_run(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or not has_function_privilege('authenticated', 'public.check_recovery(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or not has_function_privilege('authenticated', 'public.finish_run(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    or exists (select from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace
      and (p.proname like '\_flow\_%' or p.proname in ('_run_request', '_handle_check_recovery', '_handle_finish_run'))
      and has_function_privilege('authenticated', p.oid, 'execute')) then raise exception 'FAIL PRIVILEGE'; end if;
  raise exception 'RECOVERY_OK rollback';
end $t$;
