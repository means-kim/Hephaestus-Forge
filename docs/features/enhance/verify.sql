-- 강화 거래의 서버 시험. 마지막에 항상 오류를 던져 모든 변경을 되돌린다. 성공하면 메시지가 ENHANCE_OK rollback이다.
-- 기대와 다른 항목은 모아 두었다가 마지막에 FAIL로 한꺼번에 알린다.
create function pg_temp.ok(p_is_ok boolean, p_name text, p_detail jsonb default null) returns void language plpgsql as $f$
begin
  if p_is_ok is not true then
    perform set_config('test.failures', concat(current_setting('test.failures', true), E'\n', p_name, ' ', left(coalesce(p_detail -> 'result', p_detail)::text, 1500)), true);
  end if;
end $f$;

create function pg_temp.buff(p_id text, p_level int, p_extra jsonb default '{}') returns jsonb language sql as $f$
  select jsonb_build_object('instance_id', gen_random_uuid(), 'buff_id', p_id, 'level', p_level, 'acquired_order', 1)
    || case when p_id in ('B01', 'B03', 'B05', 'B06', 'B08') then '{"granted_uses": 2, "remaining_uses": 2}'::jsonb else '{}' end || p_extra;
$f$;

-- 활성 장비의 단계와 효과를 원하는 상태로 만든다.
create function pg_temp.prep(u uuid, p_level int, p_initial int, p_relics text[], p_buffs jsonb, p_combo int default 4, p_gold bigint default 1000000) returns void
language plpgsql as $f$
declare
  v_id uuid := gen_random_uuid();
  r text;
begin
  -- 지급 단계보다 하락한 장비도 지급 당시의 최고 단계는 유지한다.
  update public.game_saves set relic_state = '[]', pending_effects = '[]', current_gold = p_gold, current_combo = p_combo, current_level = p_level, highest_level = greatest(highest_level, p_initial, p_level),
    play_state = play_state || jsonb_build_object('paused_equipment_id', case when p_level = 99 then v_id end, 'consecutive_failure_count', 1),
    equipment_state = equipment_state || jsonb_build_object('instance_id', v_id, 'current_level', p_level, 'initial_level', p_initial, 'highest_level', greatest(p_initial, p_level),
      'equipment_id', 'EQ-' || lpad((p_level / 5 + 1)::text, 3, '0'), 'used_effects', '[]'::jsonb, 'special_attempt_history', '[]'::jsonb, 'evolution_history', '[]'::jsonb),
    destruction_buffs = (select coalesce(jsonb_agg(case when b ->> 'buff_id' in ('B04', 'B07') then b || jsonb_build_object('equipment_instance_id', v_id) else b end), '[]') from jsonb_array_elements(p_buffs) b)
    where player_id = u;
  for i in 1..coalesce(cardinality(p_relics), 0) loop
    perform public._relic_equip(u, p_relics[i], i - 1, 1);
  end loop;
end $f$;

create function pg_temp.go(u uuid, p_result text, p_delta int default null, p_is_final boolean default false, p_timer jsonb default null) returns jsonb language plpgsql as $f$
declare
  v jsonb;
begin
  perform set_config('test.result', p_result, true), set_config('test.delta', coalesce(p_delta, case p_result when 'success' then 1 when 'slip' then -1 else 0 end)::text, true);
  v := public._enhance_attempt(u, jsonb_build_object('equipment_id', (select equipment_state -> 'instance_id' from public.game_saves where player_id = u),
    'attempt_id', gen_random_uuid(), 'buff_timer', p_timer), p_is_final);
  set constraints all immediate;
  set constraints all deferred;
  return v;
end $f$;

create function pg_temp.err(u uuid, p_is_final boolean, p_timer jsonb default null) returns text language plpgsql as $f$
begin
  perform pg_temp.go(u, 'success', null, p_is_final, p_timer);
  return 'NONE';
exception when raise_exception then return sqlerrm;
end $f$;

do $t$
declare
  u uuid; run_key uuid := gen_random_uuid(); sid uuid := gen_random_uuid(); req uuid := gen_random_uuid();
  v jsonb; r jsonb; s public.game_saves; b jsonb; n int; ver bigint; eq jsonb; again jsonb;
begin
  -- 거래 안에만 있는 임시 계정을 쓴다. 다른 세션이 쓰는 테스트 계정이나 실제 유저의 행을 건드리지 않는다.
  u := gen_random_uuid();
  insert into auth.users (id, email) values (u, 'rollback@hephaestus.invalid');
  insert into public.profiles (player_id, login_id) values (u, 'Rollback1');
  insert into public.player_progress (player_id) values (u) on conflict do nothing;
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  delete from public.codex_entries where player_id = u;
  delete from public.player_progress where player_id = u;
  insert into public.player_progress (player_id, tutorial_state) values (u, '{"completed": ["T01"]}');
  insert into public.game_versions (version_id, schema_version, description) values (run_key::text, 1, 'enhance test');
  insert into public.game_runs (player_id, run_id, game_version_id, balance_version_id, initial_state, is_test) values (u, run_key, run_key::text, '0.1.0', '{}', true);
  insert into public.game_saves (player_id, run_id, schema_version, game_state, current_gold, current_ether, current_level, highest_level, equipment_state, shop_state, play_state)
    values (u, run_key, 1, 'playing', 1000, 0, 0, 0, '{}', '{}', jsonb_build_object('execution_id', gen_random_uuid()));
  perform public._equipment_create(u); perform public._enhance_init_run(u); perform public._shop_generate(u, 'initial', true);

  -- 실제 추첨의 분포
  select count(*) filter (where public._enhance_roll('{"great_success":0.05,"success":0.5,"failure":0.2,"slip":0.1,"great_failure":0.05,"destroy":0.1}') = 'success') into n from generate_series(1, 4000);
  perform pg_temp.ok(n between 1850 and 2150, 'ROLL', to_jsonb(n));
  select count(*) filter (where d = -2) into n from (select public._enhance_roll_delta(u, 'great_failure') d from generate_series(1, 1000)) x;
  perform pg_temp.ok(n between 430 and 570, 'DELTA', to_jsonb(n));
  perform pg_temp.ok(public._enhance_roll('{"great_success":1,"success":0,"failure":0,"slip":0,"great_failure":0,"destroy":0}') = 'great_success', 'ROLL_ONE');

  -- 여기부터 결과를 정해 놓고 시험한다.
  create or replace function public._enhance_roll(p_rates jsonb) returns text language sql set search_path = '' as 'select current_setting(''test.result'')';
  create or replace function public._enhance_roll_delta(p_user uuid, p_result text) returns integer language sql set search_path = '' as 'select current_setting(''test.delta'')::integer';

  v := pg_temp.go(u, 'success'); r := v -> 'result';
  perform pg_temp.ok(r @> '{"level_before":0,"level_after":1,"actual_cost":10,"new_combo":1,"is_free":false,"refund_gold":0,"is_destroyed":false}' and r ->> 'protection' is null
    and v #> '{state_changes,currency,gold}' = '990' and v #>> '{state_changes,enhance,attempt_count}' = '1' and v #> '{state_changes,enhance,preview,level}' = '1', 'SUCCESS', v);

  -- 유료 대성공은 30%를 돌려주고, B06은 이때만 쓴다.
  perform pg_temp.prep(u, 50, 0, null, jsonb_build_array(pg_temp.buff('B06', 3)));
  v := pg_temp.go(u, 'great_success', 2);
  perform pg_temp.ok(v -> 'result' @> '{"level_after":55,"actual_cost":1174,"refund_gold":352,"new_combo":6}' and v #> '{state_changes,buffs,0,remaining_uses}' = '1'
    and v #>> '{state_changes,enhance,consecutive_failure_count}' = '0', 'GREAT', v);
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #> '{state_changes,buffs,0,remaining_uses}' = '1', 'B06_KEEP', v);

  -- B07은 일반 성공에 더하고 목표에 닿으면 끝난다.
  perform pg_temp.prep(u, 60, 0, null, jsonb_build_array(pg_temp.buff('B07', 5, '{"target_level": 64}')));
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v -> 'result' @> '{"level_after":64,"buff_events":[{"type":"end","reason":"target_reached"}]}' and v #> '{state_changes,buffs}' = '[]', 'B07', v);

  -- 하락과 방어
  perform pg_temp.prep(u, 60, 0, null, '[]');
  v := pg_temp.go(u, 'great_failure', -3);
  perform pg_temp.ok(v -> 'result' @> '{"level_after":57,"new_combo":0,"final_result":"great_failure"}' and v #>> '{state_changes,enhance,consecutive_failure_count}' = '2', 'DROP', v);
  perform pg_temp.prep(u, 60, 0, null, jsonb_build_array(pg_temp.buff('B08', 3)));
  v := pg_temp.go(u, 'slip');
  perform pg_temp.ok(v -> 'result' @> '{"level_after":60,"new_combo":4,"final_result":"protected","protection":{"source_id":"B08","type":"drop_nullify"}}'
    and v #> '{state_changes,buffs,0,remaining_uses}' = '1' and v #>> '{state_changes,enhance,consecutive_failure_count}' = '1', 'B08', v);
  perform pg_temp.prep(u, 60, 0, array['R05', 'R07', 'R16'], jsonb_build_array(pg_temp.buff('B08', 3)));
  v := pg_temp.go(u, 'slip');
  perform pg_temp.ok(v -> 'result' @> '{"level_after":60,"new_combo":4,"protection":{"source_id":"S04"},"synergy_changes":{"granted":[{"effect_id":"SB03"}]}}'
    and v #> '{state_changes,buffs,0,remaining_uses}' = '2' and (select x -> 'growth_count' from jsonb_array_elements(v #> '{state_changes,relics}') x where x ->> 'relic_id' = 'R07') = '0', 'S04', v);
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #> '{result,synergy_changes,consumed}' = '["SB03"]', 'SB03_USED', v);

  -- R19는 장비마다 한 번만 하락으로 바꾼다.
  perform pg_temp.prep(u, 60, 0, array['R19'], '[]');
  v := pg_temp.go(u, 'destroy');
  perform pg_temp.ok(v -> 'result' @> '{"level_after":48,"new_combo":0,"final_result":"replaced_drop","is_destroyed":false,"protection":{"source_id":"R19","type":"replace_drop","drop_level":12}}', 'R19', v);
  -- 버프 기획 §3.3: +30~+49 파괴는 Lv.3 버프 1개를 준다.
  v := pg_temp.go(u, 'destroy');
  perform pg_temp.ok(v #> '{result,is_destroyed}' = 'true' and v #> '{state_changes,active_equipment,current_level}' = '0' and jsonb_array_length(v #> '{state_changes,buffs}') = 1 and v #> '{state_changes,buffs,0,level}' = '3'
    and v #> '{result,new_equipment_id}' = v #> '{state_changes,active_equipment,instance_id}' and v #> '{state_changes,codex}' is not null, 'BREAK', v);
  -- 최초 지급 단계에서는 보상이 없고, 이전 버프는 지운다.
  perform pg_temp.prep(u, 40, 40, null, jsonb_build_array(pg_temp.buff('B03', 5)));
  v := pg_temp.go(u, 'destroy');
  perform pg_temp.ok(v #> '{state_changes,buffs}' = '[]' and v #>> '{result,buff_events}' like '%destroyed%', 'NO_REWARD', v);

  -- S03: R11 보호 뒤 SB02로 다음 강화가 무료다. 무료 대성공은 반환이 없다.
  perform pg_temp.prep(u, 60, 0, array['R06', 'R11', 'R18'], '[]');
  v := pg_temp.go(u, 'destroy');
  perform pg_temp.ok(v -> 'result' @> '{"level_after":60,"new_combo":4,"final_result":"protected","protection":{"source_id":"R11","type":"full"},"synergy_changes":{"granted":[{"effect_id":"SB02"}]}}', 'S03', v);
  v := pg_temp.go(u, 'great_success', 2);
  perform pg_temp.ok(v -> 'result' @> '{"free_source":"SB02","actual_cost":0,"refund_gold":0,"is_free":true}' and v #>> '{state_changes,enhance,free_attempt_count}' = '1', 'SB02', v);

  -- S05: +80 파괴는 +40을 계승하고 SB04를 준다. 다음 강화는 확정 대성공이며 B05와 SB04를 함께 쓰지 않는다.
  perform pg_temp.prep(u, 80, 0, array['R08', 'R14', 'R17'], '[]');
  v := pg_temp.go(u, 'destroy');
  perform pg_temp.ok(v -> 'result' @> '{"is_destroyed":true,"inherited_level":40,"synergy_changes":{"granted":[{"effect_id":"SB04"}]}}' and v #> '{state_changes,active_equipment,initial_level}' = '40'
    and v #> '{state_changes,enhance,preview,probabilities,great_success}' = '1', 'S05', v);
  for b in select x from jsonb_array_elements(v #> '{state_changes,buffs}') x where x ->> 'source_id' = 'B07' loop
    perform pg_temp.ok(b -> 'target_level' = '64', 'B07_TARGET', b);
  end loop;
  b := (select destruction_buffs from public.game_saves where player_id = u);
  v := pg_temp.go(u, 'great_success', 3, false, (select jsonb_build_object('instance_id', x -> 'instance_id', 'elapsed_ms', 0) from jsonb_array_elements(b) x where x ->> 'buff_id' = 'B02'));
  perform pg_temp.ok(v #> '{result,synergy_changes,consumed}' = '["SB04"]' and v #> '{result,level_after}' >= '53', 'SB04', v);

  -- 비용: R12 적립분, 골드 부족, R08
  perform pg_temp.prep(u, 60, 0, array['R08'], '[]', 0, 0);
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #>> '{result,free_source}' = 'R08' and v #> '{state_changes,currency,gold}' = '0', 'R08', v);
  perform pg_temp.prep(u, 60, 0, null, '[]', 0, 0);
  perform pg_temp.ok(pg_temp.err(u, false) = 'INSUFFICIENT_GOLD', 'POOR');
  perform pg_temp.prep(u, 60, 0, array['R12'], '[]');
  update public.game_saves set relic_state = jsonb_set(jsonb_set(relic_state, '{0,free_stock}', '1'), '{0,free_stock_order}', '1') where player_id = u;
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #>> '{result,free_source}' = 'R12' and v #> '{state_changes,relics,0,free_stock}' = '0' and v #> '{state_changes,relics,0,trigger_progress}' = '0', 'R12', v);

  -- S06: 일반 실패에서 콤보 절반
  perform pg_temp.prep(u, 60, 0, array['R01', 'R16', 'R20'], '[]', 7);
  v := pg_temp.go(u, 'failure');
  perform pg_temp.ok(v #> '{result,new_combo}' = '3', 'S06', v);

  -- B02 표본
  perform pg_temp.prep(u, 60, 0, null, jsonb_build_array(pg_temp.buff('B02', 1, '{"duration_ms": 5000, "elapsed_ms": 1000}')));
  b := (select destruction_buffs #> '{0,instance_id}' from public.game_saves where player_id = u);
  perform pg_temp.ok(pg_temp.err(u, false) = 'BUFF_TIMER_MISMATCH', 'B02_NULL');
  perform pg_temp.ok(pg_temp.err(u, false, jsonb_build_object('instance_id', gen_random_uuid(), 'elapsed_ms', 2000)) = 'BUFF_TIMER_MISMATCH', 'B02_OTHER');
  perform pg_temp.ok(pg_temp.err(u, false, jsonb_build_object('instance_id', b, 'elapsed_ms', 999)) = 'BUFF_TIMER_REVERSED', 'B02_REVERSED');
  v := pg_temp.go(u, 'success', null, false, jsonb_build_object('instance_id', b, 'elapsed_ms', 2000.7));
  perform pg_temp.ok(v #> '{state_changes,buffs,0,remaining_ms}' = '3000' and v #>> '{state_changes,enhance,preview,without_timed}' is not null, 'B02_SAVE', v);
  v := pg_temp.go(u, 'success', null, false, jsonb_build_object('instance_id', b, 'elapsed_ms', 99999999999));
  perform pg_temp.ok(v #> '{state_changes,buffs}' = '[]' and v #>> '{result,buff_events,0,reason}' = 'expired', 'B02_END', v);

  -- 도감: +13 → +26은 세 종류, 최초 +40 장비의 +38 → +46은 +45만
  delete from public.codex_entries where player_id = u;
  perform pg_temp.prep(u, 13, 0, array['R10'], jsonb_build_array(pg_temp.buff('B06', 5)));
  v := pg_temp.go(u, 'great_success', 0);
  perform pg_temp.ok(v -> 'result' @> '{"level_after":26,"codex_events":[{"registered_ids":["EQ-004","EQ-005","EQ-006"]}],"special":{"boundaries":[20],"is_pre_strike":false},"evolution":{"is_evolution":true}}', 'CODEX_26', v);
  perform pg_temp.prep(u, 38, 40, null, jsonb_build_array(pg_temp.buff('B06', 3)));
  v := pg_temp.go(u, 'great_success', 5);
  perform pg_temp.ok(v #> '{result,codex_events,0,registered_ids}' = '["EQ-010"]', 'CODEX_45', v);
  perform pg_temp.prep(u, 59, 0, null, '[]');
  v := pg_temp.go(u, 'failure');
  perform pg_temp.ok(v #> '{result,special}' = '{"boundaries":[60],"is_pre_strike":true}', 'SPECIAL', v);

  -- 목표: 검증, 빈 슬롯 보관, 만석 자동 판매
  begin
    perform public._handle_update_target_level(u, run_key, '{"target_level":100,"is_enabled":true}'); raise exception 'FAIL TARGET_100';
  exception when raise_exception then if sqlerrm <> 'INVALID_TARGET_LEVEL' then raise; end if; end;
  begin
    perform public._handle_update_target_level(u, run_key, '{"target_level":null,"is_enabled":true}'); raise exception 'FAIL TARGET_NULL';
  exception when raise_exception then if sqlerrm <> 'INVALID_TARGET_LEVEL' then raise; end if; end;
  v := public._handle_update_target_level(u, run_key, '{"target_level":15,"is_enabled":true}');
  perform pg_temp.ok(v #> '{state_changes,enhance}' @> '{"target_level":15,"target_enabled":true}', 'TARGET', v);
  -- 보관함 함수가 아직 없으면 ADR의 계약대로 만든 시험용 함수를 쓴다.
  if to_regprocedure('public._storage_first_empty_slot(uuid)') is null then
    create function public._storage_first_empty_slot(p_user uuid) returns integer language sql set search_path = '' as
      'select min(i) from public.game_saves g, generate_series(0, 4) i where g.player_id = p_user and not g.inventory_state @> jsonb_build_array(jsonb_build_object(''slot_index'', i))';
    create function public._storage_store_active(p_user uuid, p_slot_index integer) returns jsonb language plpgsql set search_path = '' as $s$
      declare v_id uuid := (select equipment_state ->> 'instance_id' from public.game_saves where player_id = p_user); v_new jsonb;
      begin
        perform public._buff_on_equipment_left(p_user, v_id); perform public._equipment_move(p_user, v_id, 'storage', p_slot_index);
        v_new := public._equipment_create(p_user) #> '{active_equipment,instance_id}'; perform public._enhance_reset_combo(p_user);
        return jsonb_build_object('stored_equipment_id', v_id, 'slot_index', p_slot_index, 'new_equipment_id', v_new);
      end $s$;
  end if;
  for i in 0..4 loop
    perform pg_temp.prep(u, 14, 0, null, '[]');
    v := pg_temp.go(u, 'success');
    perform pg_temp.ok(v #> '{result,auto_action}' @> jsonb_build_object('type', 'stored', 'slot_index', i) and v #> '{state_changes,enhance,combo}' = '0'
      and v #> '{state_changes,active_equipment,current_level}' = '0' and v #> array['state_changes', 'storage', i::text, 'current_level'] = '15', 'STORE', v);
  end loop;
  perform pg_temp.prep(u, 14, 0, null, jsonb_build_array(pg_temp.buff('B04', 1)));
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #>> '{result,auto_action,type}' = 'sold' and v #>> '{result,auto_action,sale,total_gold}' <> '0' and v #> '{state_changes,buffs}' = '[]'
    and v #> '{result,new_equipment_id}' = v #> '{state_changes,active_equipment,instance_id}'
    and (v #> '{result,auto_action,sale,is_shop_refreshed}' = 'true') = (v -> 'state_changes' ? 'codex'), 'AUTO_SELL', v);
  -- 자동 판매로 상점이 갱신되면 발견한 유물을 함께 보낸다.
  update public.player_progress set target_level = 60 where player_id = u;
  perform pg_temp.prep(u, 59, 0, null, '[]');
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #> '{result,auto_action,sale,is_shop_refreshed}' = 'true' and v -> 'state_changes' ? 'shop' and v -> 'state_changes' ? 'codex', 'AUTO_SHOP', v);
  -- 목표를 지나지 않은 장비는 그대로 둔다.
  perform pg_temp.prep(u, 60, 0, null, '[]');
  v := pg_temp.go(u, 'success');
  perform pg_temp.ok(v #>> '{result,auto_action}' is null, 'NO_AUTO', v);

  -- 99강: 목표와 관계없이 멈추고 최종 강화로만 진행한다.
  update public.player_progress set target_level = 99 where player_id = u;
  perform pg_temp.prep(u, 97, 0, null, '[]');
  v := pg_temp.go(u, 'great_success', 5);
  perform pg_temp.ok(v -> 'result' @> '{"level_after":99,"auto_action":{"type":"paused"}}' and v #> '{state_changes,enhance,paused_equipment_id}' = v #> '{result,equipment_id}', 'PAUSE', v);
  perform pg_temp.ok(pg_temp.err(u, false) = 'ENHANCE_PAUSED', 'PAUSED_REJECT');
  -- R11은 5회까지 막으므로 한 번 막은 뒤에는 1회만 소모하고 남는다.
  perform pg_temp.prep(u, 99, 0, array['R11'], '[]', 4, 0);
  v := pg_temp.go(u, 'destroy', null, true);
  perform pg_temp.ok(v -> 'result' @> '{"level_after":99,"free_source":"final_enhance","protection":{"source_id":"R11"},"auto_action":{"type":"paused"},"new_combo":4}' and jsonb_array_length(v #> '{state_changes,relics}') = 1 and v #> '{state_changes,relics,0,consumed_uses}' = '1', 'FINAL_PROTECT', v);
  perform pg_temp.prep(u, 99, 0, array['R08', 'R14', 'R17'], jsonb_build_array(pg_temp.buff('B05', 1)));
  v := pg_temp.go(u, 'destroy', null, true);
  perform pg_temp.ok(v #> '{result,inherited_level}' = '49' and (select count(*) from jsonb_array_elements(v #> '{state_changes,buffs}') x where x ->> 'source_type' = 'destruction') = 4
    and v #>> '{state_changes,enhance,paused_equipment_id}' is null and v #> '{state_changes,run}' = '{"highest_level":99,"forge_stage":7}', 'FINAL_BREAK', v);
  perform pg_temp.ok(pg_temp.err(u, true) in ('NOT_READY_FOR_FINAL'), 'FINAL_REJECT');
  perform pg_temp.prep(u, 99, 0, null, '[]');
  v := pg_temp.go(u, 'success', null, true);
  perform pg_temp.ok(v -> 'result' @> '{"level_after":100,"is_cleared":true,"new_combo":5,"actual_cost":0}' and v #>> '{state_changes,enhance,preview}' is null and v #>> '{result,auto_action}' is null, 'CLEAR', v);
  perform pg_temp.ok(pg_temp.err(u, true) = 'MAX_LEVEL_REACHED', 'MAX');

  -- 공개 RPC: 같은 요청은 한 번만 적용하고, 너무 빠른 새 요청은 거절한다.
  perform pg_temp.prep(u, 10, 0, null, '[]');
  update public.player_progress set target_enabled = false where player_id = u;
  insert into auth.sessions (id, user_id, created_at, updated_at) values (sid, u, now(), now());
  insert into public.active_sessions (player_id, session_id) values (u, sid) on conflict (player_id) do update set session_id = excluded.session_id;
  perform set_config('request.jwt.claims', jsonb_build_object('sub', u, 'session_id', sid, 'role', 'authenticated')::text, true), set_config('test.result', 'success', true), set_config('test.delta', '1', true);
  select save_version, equipment_state -> 'instance_id' into ver, eq from public.game_saves where player_id = u;
  v := public.enhance_equipment(req, run_key, sid, ver, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
  again := public.enhance_equipment(req, run_key, sid, ver, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
  select * into s from public.game_saves where player_id = u;
  perform pg_temp.ok(v ->> 'success' = 'true' and v = again and s.current_level = 11 and s.save_version = ver + 1, 'IDEMPOTENT', v);
  -- 통신 지연으로 바로 붙어 도착한 다음 요청은 받는다. 0.5초 안의 성공이 5회면 막는다.
  for n in 1..4 loop
    again := public.enhance_equipment(gen_random_uuid(), run_key, sid, ver + n, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
    perform pg_temp.ok(again ->> 'success' = 'true', 'NEAR' || n, again);
  end loop;
  perform pg_temp.ok(again #> '{state_changes,flow}' = public._flow_evaluate(u), 'FLOW_SHORTCUT', again #> '{state_changes,flow}');
  again := public.enhance_equipment(gen_random_uuid(), run_key, sid, ver + 5, jsonb_build_object('equipment_id', eq, 'buff_timer', null));
  perform pg_temp.ok(again ->> 'error_code' = 'ENHANCE_COOLDOWN', 'COOLDOWN', again);
  again := public.enhance_equipment(gen_random_uuid(), run_key, sid, ver + 5, '{"equipment_id":"x"}');
  perform pg_temp.ok(again ->> 'error_code' = 'INVALID_REQUEST', 'BAD_ID', again);

  perform pg_temp.ok(not exists (select from pg_catalog.pg_proc p where p.pronamespace = 'public'::regnamespace and (p.proname like '\_enhance\_%' or p.proname like '\_handle\_%' or p.proname like '\_buff\_%')
    and (has_function_privilege('anon', p.oid, 'execute') or has_function_privilege('authenticated', p.oid, 'execute'))), 'GRANTS');
  perform pg_temp.ok(not has_function_privilege('anon', 'public.enhance_equipment(uuid,uuid,uuid,bigint,jsonb)', 'execute')
    and has_function_privilege('authenticated', 'public.enhance_final(uuid,uuid,uuid,bigint,jsonb)', 'execute'), 'GRANTS_PUBLIC');
  if current_setting('test.failures', true) <> '' then raise exception 'FAIL %', current_setting('test.failures'); end if;
  raise exception 'ENHANCE_OK rollback';
end $t$;
