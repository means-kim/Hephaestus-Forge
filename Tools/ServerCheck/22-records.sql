-- 14-logs.sql이 보지 않는 값의 비교. 읽기 전용이고 bad가 모두 0이면 통과다.
-- 값 비교는 테스트 계정이 남긴 기록 전부를, 건수와 플레이 시간 비교는 22-records.mjs의 WINDOW 구간만 본다. WINDOW들을 쉼표로 이어 넣는다.
with w as (
  select p.player_id, (x->>'from')::bigint v_from, (x->>'to')::bigint v_to, x->'times' times
    from jsonb_array_elements('[/* WINDOW */]'::jsonb) x join public.profiles p on lower(p.login_id) = lower(x->>'login')
), who as (
  select player_id, analytics_player_id aid from public.profiles where lower(login_id) like 'coretest_'
), raw as (
  select who.aid, q.player_id u, q.run_id run, q.request_id req, q.request_type kind, q.processed_at at, q.save_version v,
      q.response_data->'result' res, q.response_data->'state_changes' st, r.balance_version_id bal
    from who join public.processed_requests q using (player_id) join public.game_runs r on r.run_id = q.run_id
    where q.response_data->'success' = 'true' and q.save_version is not null and q.run_id in (select run_id from public.game_events where event_source = 'server')
), seen as (
  -- 요청 직전에 화면에 있던 상태의 위치
  select *, max(v) filter (where st ? 'relics') over prior v_relics, max(v) filter (where st ? 'buffs') over prior v_buffs, max(v) filter (where st ? 'currency') over prior v_money,
      max(v) filter (where st ? 'codex') over prior v_codex, max(v) filter (where st ? 'shop') over prior v_shop, max(v) filter (where st ? 'storage') over prior v_storage,
      max(v) filter (where st ? 'active_equipment') over prior v_active, max(v) filter (where st->'enhance' ? 'combo') over prior v_combo,
      max(v) filter (where st ? 'synergy') over prior v_synergy, max(v) filter (where st->'run' ? 'highest_level') over prior v_run
    from raw window prior as (partition by u order by v rows between unbounded preceding and 1 preceding)
), a as materialized (
  select s.*, relics.st->'relics' b_relics, buffs.st->'buffs' b_buffs, money.st->'currency' b_money, codex.st->'codex' b_codex, shop.st->'shop' b_shop, storage.st->'storage' b_storage,
      active.st->'active_equipment' b_active, combo.st->'enhance'->'combo' b_combo, syn.st->'synergy' b_synergy, (run.st->'run'->>'highest_level')::int b_highest,
      coalesce(s.res->'auto_action'->'sale', nullif(s.res->'sale', 'null'), case when s.res ? 'sold' then s.res end) sale,
      coalesce(s.res->'buff_events', '[]') || coalesce(s.res->'auto_action'->'buff_events', '[]') buff_events
    from seen s
    left join raw relics on relics.u = s.u and relics.v = s.v_relics left join raw buffs on buffs.u = s.u and buffs.v = s.v_buffs left join raw money on money.u = s.u and money.v = s.v_money
    left join raw codex on codex.u = s.u and codex.v = s.v_codex left join raw shop on shop.u = s.u and shop.v = s.v_shop left join raw storage on storage.u = s.u and storage.v = s.v_storage
    left join raw active on active.u = s.u and active.v = s.v_active left join raw combo on combo.u = s.u and combo.v = s.v_combo
    left join raw syn on syn.u = s.u and syn.v = s.v_synergy left join raw run on run.u = s.u and run.v = s.v_run
), win as (
  select a.* from a join w on w.player_id = a.u and a.v > w.v_from and a.v <= w.v_to
), timed as (
  -- effects 구간은 플레이 시간을 모으지 않아 times가 비어 있다
  select win.* from win join w on w.player_id = win.u and win.v > w.v_from and win.v <= w.v_to where jsonb_array_length(w.times) > 0
), ev as (
  select e.* from public.game_events e join who on who.aid = e.analytics_player_id where e.event_source = 'server'
), rule as (
  select balance_version_id bal, content_id, rule_level lv, rule_data d from public.balance_rules
), en as (
  select a.*, l.event_id, to_jsonb(l) l, l.level_before lb, l.level_after la from public.enhancement_logs l join a on a.req = l.request_id
), money as (
  select a.*, l.event_id, l.source_event_id src, l.currency_type unit, l.change_type why, l.delta_amount delta, l.lost_amount lost, l.source_system, l.source_content_id item
    from public.currency_logs l join a on a.aid = l.analytics_player_id and a.at = l.occurred_at
), sold as (
  select a.*, l.event_id, to_jsonb(l) l, x.value x, l.equipment_instance_id eq from public.sale_logs l join a on a.aid = l.analytics_player_id and a.at = l.occurred_at
    join lateral (select value from jsonb_array_elements(a.sale->'sold') where value->>'equipment_id' = l.equipment_instance_id::text) x on true
), expect as (
  -- 응답과 앞의 상태에서 계산한 이벤트. (종류, 대상)마다 같은 수가 있어야 한다.
  select win.u, win.req, win.v, win.kind, 'equipment_evolved' type, g::text item from win, lateral generate_series(((res->>'level_before')::int / 5 + 1) * 5, (res->>'level_after')::int, 5) g where kind like 'enhance%' and (res->>'level_after')::int > (res->>'level_before')::int
  union all select u, req, v, kind, 'milestone_reached', g::text from win, unnest(array[5, 15, 30, 50, 75, 99, 100]) g where kind like 'enhance%' and g > b_highest and g <= (res->>'level_after')::int and (res->>'level_after')::int > (res->>'level_before')::int
  union all select u, req, v, kind, 'relic_trigger', x from win, lateral (select distinct e->>'relic_id' x from jsonb_array_elements(res->'relic_changes'->'events') e) z where kind like 'enhance%'
  union all select u, req, v, kind, 'relic_trigger', 'R09' from win, jsonb_array_elements(sale->'sold') x where x->'extra_triggered' = 'true'
  union all select u, req, v, kind, case x->>'type' when 'acquire' then 'buff_acquired' when 'consume' then 'buff_consumed' else case when x->>'reason' in ('expired', 'target_reached', 'used_up') then 'buff_expired' else 'buff_removed' end end, x->>'buff_id' from win, jsonb_array_elements(buff_events) x where kind not in ('start_game', 'finish_run')
  union all select u, req, v, kind, 'codex_' || (e->>'status'), e->>'content_id' from win, jsonb_array_elements(st->'codex'->'entries') e
      where kind <> 'load_game' and b_codex is not null and not exists (select from jsonb_array_elements(b_codex->'entries') p where p->'content_id' = e->'content_id' and p->'status' = e->'status')
  union all select u, req, v, kind, 'permanent_bonus_updated', null from win where kind <> 'load_game' and st->'codex'->'growth'->'registered' <> b_codex->'growth'->'registered'
  union all select u, req, v, kind, 'codex_category_completed', c from win, jsonb_array_elements_text(st->'codex'->'growth'->'completed_categories') c where kind <> 'load_game' and not (b_codex->'growth'->'completed_categories') ? c
  union all select u, req, v, kind, 'synergy_discovered', c from win, jsonb_array_elements_text(res->'synergy'->'discovered') c
  union all select u, req, v, kind, 'gold_insufficient', null from win where kind not in ('load_game', 'start_game', 'check_recovery', 'finish_run') and st->'flow'->>'status' in ('recoverable', 'exhausted') and (st->'flow'->>'shortage')::bigint > 0
  union all select u, req, v, kind, 'recovery_available', null from win where kind not in ('load_game', 'start_game', 'check_recovery', 'finish_run') and st->'flow'->>'status' = 'recoverable' and (st->'flow'->>'shortage')::bigint > 0
  union all select u, req, v, kind, 'inventory_full', null from win where kind in ('enhance_equipment', 'store_equipment') and st ? 'storage'
      and not jsonb_path_exists(st->'storage', '$[*] ? (@ == null)') and jsonb_path_exists(b_storage, '$[*] ? (@ == null)')
  union all select u, req, v, kind, 'target_reached', null from win where kind = 'enhance_equipment' and res->'auto_action'->>'type' in ('stored', 'sold')
  union all select u, req, v, kind, case when s->'is_locked' = 'true' then 'shop_lock' else 'shop_unlock' end, s->>'relic_id' from win, jsonb_array_elements(st->'shop'->'slots') s
      where kind in ('toggle_shop_lock', 'purchase_relic') and s->'is_locked' <> (select p->'is_locked' from jsonb_array_elements(b_shop->'slots') p where p->'slot_index' = s->'slot_index')
  union all select u, req, v, kind, 'relic_charge_changed', x->>'relic_id' from win, jsonb_array_elements(b_relics) x where kind like 'enhance%' and st ? 'relics' and exists (
      select from jsonb_array_elements(st->'relics') y where y->'relic_id' = x->'relic_id' and (y->'current_charges', y->'free_stock') is distinct from (x->'current_charges', x->'free_stock'))
), types as (
  select unnest(array['equipment_evolved', 'milestone_reached', 'relic_trigger', 'relic_charge_changed', 'buff_acquired', 'buff_consumed', 'buff_expired', 'buff_removed', 'codex_discovered', 'codex_registered', 'permanent_bonus_updated',
    'codex_category_completed', 'synergy_discovered', 'gold_insufficient', 'recovery_available', 'inventory_full', 'target_reached', 'shop_lock', 'shop_unlock']) type
), counted as (
  select coalesce(x.type, y.type) type, x.v, x.kind, coalesce(x.item, y.item) item, coalesce(x.n, 0) want, coalesce(y.n, 0) got
    from (select u, req, v, kind, type, item, count(*) n from expect group by 1, 2, 3, 4, 5, 6) x
    full join (select w2.u, e.request_id req, e.event_type type, case when e.event_type in ('inventory_full', 'target_reached') then null else e.content_id end item, count(*) n
        from ev e join win w2 on w2.req = e.request_id where (e.event_type in (select type from types) or e.event_type in (select type from expect))
          -- 유물의 횟수 외 효과(R02 절약, R10·R17·R20 단계)는 아래에서 따로 센다
          and not (e.event_type = 'relic_trigger' and e.event_data->'effects' is null and e.content_id <> 'R09')
          and not (e.event_type = 'buff_removed' and e.event_data->>'reason' = 'run_ended') group by 1, 2, 3, 4) y
      on y.req = x.req and y.type = x.type and coalesce(y.item, '-') = coalesce(x.item, '-')
), destroyed as (
  -- 파괴 뒤의 강화를 응답만으로 다시 따라간다
  select d.*, a.v, a.req, (a.res->>'level_before')::int lv, a.b_relics, a.buff_events, a.b_synergy, a.st->'currency' money, (a.st->'active_equipment'->>'initial_level')::int initial from public.destruction_logs d join a on a.aid = d.analytics_player_id and a.at = d.occurred_at
), chase as (
  select d.log_id, t.pct, (select jsonb_build_object('attempts', z.n, 'gold', z.gold, 'ms', greatest(0, z.elapsed - d.elapsed_ms)) from (
        select (n.res->>'level_after')::int la, coalesce((n.res->>'is_destroyed')::boolean, false) broken, l.elapsed_ms elapsed, row_number() over (order by n.v) n, sum((n.res->>'actual_cost')::bigint) over (order by n.v) gold
          from a n join public.enhancement_logs l on l.request_id = n.req where n.aid = d.analytics_player_id and n.run = d.run_id and n.v > d.v and n.kind like 'enhance%') z
      where z.la >= d.lv * t.pct / 100 and not z.broken order by z.n limit 1) want, d.recovery_details->t.pct::text got, d.initial >= d.lv * t.pct / 100 given
    from destroyed d cross join (values (50), (80), (100)) t (pct)
)
select '강화: 장비·기본 비용·기본 확률·최고 단계·정산 뒤 골드' item, count(*) n, count(*) filter (where (l->>'equipment_id', (l->>'initial_level')::int, (l->>'base_cost')::int, (l->>'highest_level')::int, (l->>'gold_after')::bigint)
    is distinct from (b_active->>'equipment_id', (b_active->>'initial_level')::int, (select (d->>'cost')::int from rule where rule.bal = en.bal and content_id = 'enhance_costs' and lv = lb), greatest(b_highest, la), (b_money->>'gold')::bigint - (res->>'actual_cost')::bigint + (res->>'refund_gold')::bigint)
    or exists (select from jsonb_each_text(l->'base_probabilities') p where p.value::numeric is distinct from (select (d->>p.key)::numeric from rule where rule.bal = en.bal and content_id = 'enhance_probabilities' and lv = lb))) bad,
  (array_agg(v || ' ' || (l->>'equipment_id') || ' ' || (l->>'base_cost') || ' ' || (l->>'highest_level') || '/' || b_highest order by v) filter (where (l->>'equipment_id', (l->>'initial_level')::int, (l->>'highest_level')::int) is distinct from (b_active->>'equipment_id', (b_active->>'initial_level')::int, greatest(b_highest, la))))[1] sample from en
union all select '강화: 직전 유물·시너지·버프 목록', count(*), count(*) filter (where (select jsonb_agg(x order by x) from jsonb_array_elements(l->'active_effects'->'relics') x) is distinct from (select jsonb_agg(x->'relic_id' order by x->'relic_id') from jsonb_array_elements(b_relics) x)
    or (select jsonb_agg(x order by x) from jsonb_array_elements(l->'active_effects'->'synergies') x) is distinct from (select jsonb_agg(x order by x) from jsonb_array_elements(b_synergy->'active_ids') x)
    or (select jsonb_agg(x->'buff_id' order by x->'buff_id') from jsonb_array_elements(l->'active_effects'->'buffs') x) is distinct from (select jsonb_agg(x->'source_id' order by x->'source_id') from jsonb_array_elements(b_buffs) x where x->>'source_type' = 'destruction')),
  count(*) filter (where b_relics <> '[]') || '건은 유물 보유' from en
union all select '강화: 방어 표시와 최종 확률 합계 1', count(*), count(*) filter (where (l->'destruction_protected', l->'drop_protected') is distinct from (to_jsonb(coalesce(res->'protection'->>'source_id' is not null and res->>'initial_result' = 'destroy', false)),
      to_jsonb(coalesce(res->'protection'->>'source_id' is not null and res->>'initial_result' in ('slip', 'great_failure'), false))) or (select abs(sum(value::numeric) - 1) > 1e-9 from jsonb_each_text(l->'final_probabilities'))),
  '방어 ' || count(*) filter (where res->'protection'->>'source_id' is not null) || '건' from en
union all select '판매: 단계 등급·재화·앞뒤 골드·종류·묶음', count(*), count(*) filter (where ((l->>'ether_earned')::int, (l->>'gold_before')::bigint, (l->>'gold_after')::bigint, l->>'sale_source', l->'is_auto', l->'is_batch', l->'has_reward', l->>'equipment_grade')
    is distinct from ((x->>'ether')::int, (st->'currency'->>'gold')::bigint - (sale->>'total_gold')::bigint, (st->'currency'->>'gold')::bigint, sale->>'sale_type', to_jsonb(sale->>'sale_type' = 'auto'), to_jsonb(sale->>'sale_type' = 'bulk'), to_jsonb(x->>'kind' = 'normal'),
      (select d->>'grade' from rule where rule.bal = sold.bal and content_id = 'equipment_grades' and (x->>'level')::int between (d->>'min_level')::int and (d->>'max_level')::int))
    or (l->>'batch_id') is distinct from (select event_id::text from ev where ev.request_id = sold.req and event_type = 'equipment_batch_sell')), string_agg(distinct sale->>'sale_type', ',') from sold
union all select '판매: 장비의 관측된 강화 횟수와 비용', count(*), count(*) filter (where jsonb_build_array(l->'equipment_attempts', l->'equipment_total_cost') is distinct from (
    select jsonb_build_array(count(*), coalesce(sum((p.res->>'actual_cost')::bigint), 0)) from a p where p.run = sold.run and p.v <= sold.v and p.res->>'equipment_id' = sold.eq::text and exists (select from public.enhancement_logs k where k.request_id = p.req))
    or (l->>'equipment_lifetime_ms')::bigint < 0), null from sold
union all select '재화: 원인 이벤트가 같은 거래에 있다', count(*), count(*) filter (where not exists (select from ev where ev.event_id = src and ev.occurred_at = at) and not exists (select from public.enhancement_logs k where k.event_id = src and k.request_id = req)
    and not exists (select from public.sale_logs k where k.event_id = src and k.occurred_at = at)), string_agg(distinct why, ',') from money
union all select '재화: 원인별 금액', count(*), count(*) filter (where delta is distinct from case why when 'enhance' then -(res->>'actual_cost')::bigint when 'great_success_refund' then (res->>'refund_gold')::bigint
    when 'initial' then (st->'currency'->>unit)::bigint when 'sale' then (sale->>('total_' || unit))::bigint - (case unit when 'gold' then 0 else (sale->>'ether_overflow')::bigint end)
    when 'relic_purchase' then (res->>'ether_delta')::bigint when 'relic_refund' then (res->>'ether_delta')::bigint - (res->>'ether_overflow')::bigint when 'shop_refresh' then (st->'currency'->>'ether')::bigint - (b_money->>'ether')::bigint end),
  (array_agg(why || ' ' || unit || ' ' || delta || ' ' || coalesce(sale::text, res::text)) filter (where why = 'sale' and delta is distinct from (sale->>('total_' || unit))::bigint))[1] from money
union all select '재화: 대성공 환급은 비용의 30%', count(*), count(*) filter (where delta <> round((res->>'actual_cost')::numeric * 0.3) or res->>'initial_result' <> 'great_success'), null from money where why = 'great_success_refund'
union all select '이벤트 수: ' || type, sum(want)::bigint, count(*) filter (where want <> got), (array_agg(coalesce(kind, '?') || ' v' || coalesce(v::text, '?') || ' ' || coalesce(item, '-') || ' 기대 ' || want || ' 실제 ' || got) filter (where want <> got))[1] from counted group by type
union all select '이벤트 중복(같은 요청·종류·대상·내용)', count(*), count(*) - count(distinct (request_id, event_type, content_id, event_data)), null from ev
union all select '유물 충전 기록이 앞뒤 상태와 같다', count(*), count(*) filter (where (e.event_data->'before', e.event_data->'after') is distinct from ((select x->'current_charges' from jsonb_array_elements(a.b_relics) x where x->>'relic_id' = e.content_id),
    (select x->'current_charges' from jsonb_array_elements(a.st->'relics') x where x->>'relic_id' = e.content_id))), string_agg(distinct e.content_id, ',') from ev e join a on a.req = e.request_id where e.event_type = 'relic_charge_changed'
union all select 'R02가 아낀 골드', count(*), count(*) filter (where (e.event_data->>'saved_gold')::int <= 0 or (e.event_data->>'saved_gold')::int >= (en.l->>'base_cost')::int), min(e.event_data->>'saved_gold') || '~' || max(e.event_data->>'saved_gold') from ev e join en on en.req = e.request_id where e.event_type = 'relic_trigger' and e.content_id = 'R02'
union all select '무료 강화가 아낀 골드', count(*), count(*) filter (where (en.res->>'actual_cost')::int <> 0 or coalesce((e.event_data->>'saved_gold')::int not between 1 and (en.l->>'base_cost')::int, true)), null
  from ev e join en on en.req = e.request_id where e.event_type = 'relic_trigger' and e.event_data->'effects' ? 'free_enhance'
union all select '시너지 지급·사용이 응답과 같다', (select count(*) from win where kind like 'enhance%'), count(*) filter (where (select count(*) from ev where ev.request_id = win.req and event_type = 'synergy_triggered' and (event_data ? 'granted' or event_data ? 'consumed')) <> jsonb_array_length(res->'synergy_changes'->'granted') + jsonb_array_length(res->'synergy_changes'->'consumed')),
  sum(jsonb_array_length(res->'synergy_changes'->'granted') + jsonb_array_length(res->'synergy_changes'->'consumed')) || '건' from win where kind like 'enhance%'
union all select '버프 지급·사용의 단계와 횟수', count(*), count(*) filter (where not exists (select from jsonb_array_elements(a.buff_events) x where x->'instance_id' = e.event_data->'instance_id' and x->'level' = e.event_data->'level' and x->'before_uses' = e.event_data->'before_uses' and x->'after_uses' = e.event_data->'after_uses' and x->'reason' = e.event_data->'reason')), null
  from ev e join a on a.req = e.request_id where e.event_type in ('buff_acquired', 'buff_consumed') and a.kind not in ('start_game', 'finish_run')
union all select '도감 성장 값', count(*), count(*) filter (where (e.event_data->'gold', e.event_data->'ether', e.event_data->'rare', e.event_data->'legendary', e.event_data->'buff', e.event_data->'free_refresh')
    is distinct from (g->'gold_bonus', g->'ether_bonus', g->'rare_bonus', g->'legendary_bonus', g->'buff_bonus', g->'free_refresh_max')), null from ev e join a on a.req = e.request_id cross join lateral (select a.st->'codex'->'growth' g) z where e.event_type = 'permanent_bonus_updated'
union all select '부족한 금액', count(*), count(*) filter (where (e.event_data->'shortage', e.event_data->'gold', e.event_data->'cost') is distinct from (a.st->'flow'->'shortage', a.st->'flow'->'gold', a.st->'flow'->'cost')), null from ev e join a on a.req = e.request_id where e.event_type = 'gold_insufficient'
union all select '회생 성공은 회생 안내 뒤 첫 강화에서 한 번', count(*), count(*) filter (where not exists (select from ev p where p.run_id = e.run_id and p.event_type = 'recovery_available' and p.event_sequence < e.event_sequence
    and not exists (select from ev m where m.run_id = e.run_id and m.event_type = 'recovery_success' and m.event_sequence between p.event_sequence and e.event_sequence - 1)
    and not exists (select from public.enhancement_logs m where m.run_id = e.run_id and m.event_sequence > p.event_sequence and m.event_sequence < e.event_sequence and m.request_id <> e.request_id))), null from ev e where e.event_type = 'recovery_success'
union all select '파괴: 직전 유물·보상 버프·남은 재화·최고 단계', count(*), count(*) filter (where (select jsonb_agg(x order by x) from jsonb_array_elements(active_relics) x) is distinct from (select jsonb_agg(x->'relic_id' order by x->'relic_id') from jsonb_array_elements(b_relics) x)
    or (select jsonb_agg(x order by x->>'buff_id') from jsonb_array_elements(reward_buffs) x) is distinct from (select jsonb_agg(jsonb_build_object('buff_id', x->'buff_id', 'level', x->'level') order by x->>'buff_id') from jsonb_array_elements(buff_events) x where x->>'type' = 'acquire')
    or (gold_at_destruction, ether_at_destruction) is distinct from ((money->>'gold')::bigint, (money->>'ether')::int) or highest_level < destroyed_level or destroyed_level <> lv), null from destroyed
union all select '파괴: ' || pct || '% 복구까지의 횟수·비용·시간', count(*), count(*) filter (where case when given then got->'attempts' <> '0' else got is distinct from want end), (array_agg(coalesce(got::text, '-') || ' / ' || coalesce(want::text, '-')) filter (where not given and got is distinct from want))[1] from chase group by pct
union all select '파괴: 한 번에 한 행이고 판정과 연결된다', count(*), count(*) filter (where not exists (select from public.enhancement_logs k where k.event_id::text = recovery_details->>'attempt_event_id' and k.request_id = req)) + count(*) - count(distinct req), null from destroyed
union all select '포기·종료의 값이 결과와 같다', count(*), count(*) filter (where (e.event_data->'level', e.event_data->'gold', e.event_data->'ether') is distinct from (r.final_state->'level', r.final_state->'gold', r.final_state->'ether') or e.elapsed_ms is distinct from r.elapsed_ms
    or (e.event_type = 'run_end' and (e.event_data->'statistics', e.event_data->>'reason', e.event_data->'highest_level') is distinct from (r.run_statistics, r.end_reason, r.final_state->'highest_level'))), string_agg(distinct e.event_data->>'reason', ',') from ev e join public.game_runs r on r.run_id = e.run_id where e.event_type in ('run_abandon', 'run_end')
union all select '플레이 시간: 마지막으로 저장한 값', count(*), count(*) filter (where (l.e, l.act) is distinct from (coalesce(t.e, 0), coalesce(t.act, 0))), (array_agg(l.k || ' v' || l.v || ' ' || l.e || ' / ' || coalesce(t.e, 0)) filter (where l.e is distinct from coalesce(t.e, 0)))[1]
  from (select z.u, z.v, z.run, 'enhance' k, e.elapsed_ms e, e.active_ms act from timed z join public.enhancement_logs e on e.request_id = z.req
      union all select z.u, z.v, z.run, 'event ' || e.event_type, e.elapsed_ms, e.active_ms from timed z join ev e on e.request_id = z.req and e.run_id = z.run
      union all select z.u, z.v, z.run, 'money', e.elapsed_ms, e.active_ms from timed z join public.currency_logs e on e.analytics_player_id = z.aid and e.occurred_at = z.at
      union all select z.u, z.v, z.run, 'sale', e.elapsed_ms, e.active_ms from timed z join public.sale_logs e on e.analytics_player_id = z.aid and e.occurred_at = z.at) l
  left join lateral (select (x->>2)::bigint e, (x->>3)::bigint act from w, jsonb_array_elements(w.times) x where w.player_id = l.u and x->>0 = l.run::text and (x->>1)::bigint < l.v and x->>2 is not null order by (x->>1)::bigint desc limit 1) t on true
union all select '로그인 ID·이메일·계정·세션 ID가 남지 않는다', count(*), count(*) filter (where exists (select from public.profiles p left join public.active_sessions s using (player_id) join auth.users u on u.id = p.player_id
    where position(lower(p.login_id) in lower(t.body)) > 0 or position(p.player_id::text in t.body) > 0 or position(u.email in t.body) > 0 or position(s.session_id::text in t.body) > 0) or t.body ~ 'eyJ|sb_|@'), null
  from (select to_jsonb(x)::text body from public.game_events x union all select to_jsonb(x)::text from public.enhancement_logs x union all select to_jsonb(x)::text from public.sale_logs x union all select to_jsonb(x)::text from public.currency_logs x
    union all select to_jsonb(x)::text from public.destruction_logs x union all select to_jsonb(x)::text from public.network_logs x union all select to_jsonb(x)::text from public.error_logs x) t
order by 1;
