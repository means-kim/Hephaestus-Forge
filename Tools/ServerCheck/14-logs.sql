-- 14-logs.mjs가 출력한 WINDOW를 spans에 넣어 읽기 전용으로 실행한다. bad가 모두 0이면 통과다.
-- 기록은 서버가 클라이언트에 돌려준 확정 응답(processed_requests)과 비교한다. 같은 거래의 now()라서 시각이 정확히 같다.
with spans as (
  select p.player_id, p.analytics_player_id aid, (w->>'from')::bigint v_from, (w->>'to')::bigint v_to, w->'windows' windows
    from jsonb_array_elements('[/* WINDOW들을 쉼표로 이어 넣는다 */]'::jsonb) w join public.profiles p on lower(p.login_id) = lower(w->>'login')
), q as (
  select s.aid, r.player_id, r.run_id, r.request_id, r.request_type kind, r.processed_at at, r.save_version v, r.response_data->'result' res, r.response_data->'state_changes' st,
      r.response_data->'success' = 'true' ok, exists (select from jsonb_array_elements(s.windows) w where r.save_version > (w->>0)::bigint and r.save_version <= (w->>1)::bigint) shown, s.v_from
    from spans s join public.processed_requests r on r.player_id = s.player_id and r.save_version between s.v_from - 40 and s.v_to
), done as (
  -- 판매 내역은 응답마다 자리가 다르다
  select *, coalesce(res->'auto_action'->'sale', nullif(res->'sale', 'null'), case when res ? 'sold' then res end) sale from q where ok
), chain as (
  select d.*, prev.st->'currency' money_before, pv.st->'enhance'->'preview' preview, ps.st->'shop' shop_before
    from done d
    left join lateral (select st from done x where x.player_id = d.player_id and x.v < d.v and x.st->'currency' is not null order by x.v desc limit 1) prev on true
    left join lateral (select st from done x where x.player_id = d.player_id and x.v < d.v and x.st->'enhance' ? 'preview' order by x.v desc limit 1) pv on true
    left join lateral (select st from done x where x.player_id = d.player_id and x.v < d.v and x.st->'shop' is not null order by x.v desc limit 1) ps on true
    where d.v > d.v_from
), logs as (
  select analytics_player_id aid, run_id, request_id, occurred_at at, event_sequence seq, 'event:' || event_type kind, content_id item, event_data data from public.game_events where event_source = 'server'
  union all select analytics_player_id, run_id, request_id, occurred_at, event_sequence, 'enhance', null, to_jsonb(e) from public.enhancement_logs e
  union all select analytics_player_id, run_id, null, occurred_at, event_sequence, 'sale', null, to_jsonb(e) from public.sale_logs e
  union all select analytics_player_id, run_id, null, occurred_at, event_sequence, 'money', currency_type, to_jsonb(e) from public.currency_logs e
  union all select analytics_player_id, run_id, null, occurred_at, event_sequence, 'destroy', null, to_jsonb(e) from public.destruction_logs e
), counted as (
  -- 행동마다 있어야 하는 기록 수
  select c.*, x.kind log, x.want, (select count(*) from logs l where l.aid = c.aid and l.at = c.at and l.kind = x.kind) got
    from chain c cross join lateral (values
      ('enhance', (c.kind like 'enhance_%')::int),
      ('destroy', coalesce((res->>'is_destroyed')::boolean, false)::int),
      ('sale', coalesce(jsonb_array_length(sale->'sold'), 0)),
      ('event:equipment_batch_sell', (c.kind = 'sell_equipment_batch')::int),
      ('event:equipment_store', (c.kind = 'store_equipment')::int),
      ('event:target_auto_store', coalesce((res->'auto_action'->>'type' = 'stored')::int, 0)),
      ('event:equipment_swap', (c.kind = 'swap_equipment')::int),
      ('event:target_set', (c.kind = 'update_target_level')::int),
      ('event:relic_purchase', (c.kind = 'purchase_relic')::int),
      ('event:relic_remove', coalesce((c.kind = 'purchase_relic' and res->>'replaced_relic_id' is not null)::int, 0)),
      ('event:relic_move', case when c.kind = 'move_relic' then 1 + (res->>'is_swapped')::boolean::int else 0 end),
      ('event:shop_refresh', (c.kind = 'refresh_shop' and st->'currency'->'ether' is distinct from money_before->'ether')::int),
      ('event:shop_free_refresh', (c.kind = 'refresh_shop' and st->'currency'->'ether' is not distinct from money_before->'ether')::int),
      ('event:shop_generated', case when c.kind = 'start_game' then 1 when c.kind = 'load_game' or st->'shop' is null then 0
        else (st->'shop'->'shop_version' is distinct from shop_before->'shop_version')::int end),
      ('event:shop_lock', case when c.kind = 'toggle_shop_lock' then (select count(*) from jsonb_array_elements(st->'shop'->'slots') z where z->>'is_locked' = 'true')::int else 0 end),
      ('event:run_start', (c.kind = 'start_game')::int),
      ('event:run_abandon', (c.kind = 'finish_run')::int),
      ('event:run_end', case when c.kind = 'finish_run' then 1 when c.kind = 'start_game' then (select count(*) from public.game_runs g
        where g.player_id = c.player_id and g.status = 'replaced' and g.ended_at = c.at)::int else 0 end),
      ('event:synergy_activated', case when c.kind = 'purchase_relic' then jsonb_array_length(res->'synergy'->'activated') else 0 end),
      ('event:synergy_deactivated', case when c.kind = 'purchase_relic' then jsonb_array_length(res->'synergy'->'deactivated') else 0 end),
      ('event:buff_acquired', (select count(*) from jsonb_array_elements(coalesce(res->'buff_events', '[]') || coalesce(res->'auto_action'->'buff_events', '[]')) z where z->>'type' = 'acquire')::int)
    ) x (kind, want)
), money as (
  -- 재화마다 이어진 변동의 처음과 끝
  select c.kind, c.at, c.shown, u.unit, (c.money_before->>u.unit)::bigint before, (coalesce(c.st->'currency', c.money_before)->>u.unit)::bigint after,
      m.n, m.first, m.last, m.total, m.broken
    from chain c cross join (values ('gold'), ('ether')) u (unit)
    cross join lateral (select count(*) n, min(b) filter (where i = 1) first, (array_agg(a order by i desc))[1] last, sum(d) total, count(*) filter (where p is distinct from b and i > 1) broken
      from (select (l.data->>'amount_before')::bigint b, (l.data->>'amount_after')::bigint a, (l.data->>'delta_amount')::bigint d,
          row_number() over (order by l.seq) i, lag((l.data->>'amount_after')::bigint) over (order by l.seq) p
        from logs l where l.aid = c.aid and l.at = c.at and l.kind = 'money' and l.item = u.unit) z) m
    where c.kind not in ('load_game', 'start_game', 'finish_run')
)
select '참여하지 않은 구간의 행동에 남은 기록' item, count(*) n, count(*) filter (where exists (select from logs l where l.aid = c.aid and l.at = c.at)) bad, null::text sample from chain c where not shown
union all select '거절된 요청에 남은 기록', count(*), count(*) filter (where exists (select from logs l where l.aid = q.aid and (l.at = q.at or l.request_id = q.request_id))), null from q where not ok
union all select '어느 확정 응답과도 맞지 않는 기록(추정 중단 제외)', count(*), count(*) filter (where not exists (select from public.processed_requests r
    where r.player_id = s.player_id and r.processed_at = l.at and r.run_id is not null and r.response_data->'success' = 'true')), string_agg(distinct l.kind, ',') filter (where l.kind = 'event:run_interrupted')
  from logs l join spans s using (aid) where l.kind not in ('event:run_interrupted', 'event:run_suspend')
union all select '행동별 기록 수: ' || log, sum(want), count(*) filter (where got <> want), (array_agg(kind || ' v' || v || ' 기대 ' || want || ' 실제 ' || got) filter (where got <> want))[1]
  from counted where shown group by log
union all select '강화 기록의 값이 응답과 같다', count(*), count(*) filter (where (l.data->'level_before', l.data->'level_after', l.data->'level_delta', l.data->'actual_cost', l.data->'is_free', l.data->'free_source', l.data->'combo_before',
      l.data->'combo_after', l.data->'initial_result', l.data->'final_result', l.data->'is_final', l.data->'attempt_number', l.data->'equipment_instance_id', l.data->'gold_before', l.data->>'run_id')
    is distinct from (res->'level_before', res->'level_after', res->'applied_delta', res->'actual_cost', res->'is_free', res->'free_source', res->'previous_combo',
      res->'new_combo', res->'initial_result', res->'final_result', res->'is_final', st->'enhance'->'attempt_count', res->'equipment_id', money_before->'gold', c.run_id::text)), min(l.data->>'initial_result')
  from chain c join logs l on l.aid = c.aid and l.at = c.at and l.kind = 'enhance' where shown
union all select '강화 기록의 확률이 직전에 보여 준 미리보기와 같다', count(*), count(*) filter (where exists (select from jsonb_each_text(preview->'probabilities') z
    where z.value::numeric is distinct from (l.data->'final_probabilities'->>z.key)::numeric)), (array_agg('v' || v || ' ' || (preview->>'probabilities') || ' / ' || (l.data->>'final_probabilities')) filter (where exists (select from jsonb_each_text(preview->'probabilities') z
    where z.value::numeric is distinct from (l.data->'final_probabilities'->>z.key)::numeric)))[1]
  from chain c join logs l on l.aid = c.aid and l.at = c.at and l.kind = 'enhance' where shown
union all select '판매 기록의 값이 응답과 같다', count(*), count(*) filter (where not exists (select from logs l where l.aid = c.aid and l.at = c.at and l.kind = 'sale' and l.data->>'equipment_instance_id' = x->>'equipment_id'
    and l.data->'sale_level' = x->'level' and l.data->'final_price' = x->'gold' and l.data->'ether_earned' = x->'ether' and l.data->'base_price' = x->'base_price')), null
  from chain c cross join jsonb_array_elements(sale->'sold') x where shown
union all select '재화 기록이 끊기지 않고 응답의 잔액으로 끝난다: ' || unit, sum(n)::bigint, count(*) filter (where broken > 0 or coalesce(total, 0) <> after - before or (n > 0 and (first, last) is distinct from (before, after))),
    (array_agg(kind || ' ' || before || '→' || after || ' 기록 ' || n || '건 ' || coalesce(first::text, '-') || '→' || coalesce(last::text, '-')) filter (where broken > 0 or coalesce(total, 0) <> after - before or (n > 0 and (first, last) is distinct from (before, after))))[1]
  from money where shown group by unit
union all select '구매 기록의 값이 응답과 같다', count(*), count(*) filter (where (l.item, l.data->'price', l.data->'refund', l.data->'slot_index') is distinct from (res->>'relic_id', res->'price', res->'refund', res->'relic_slot')), null
  from chain c join logs l on l.aid = c.aid and l.at = c.at and l.kind = 'event:relic_purchase' where shown
union all select '상점 기록의 상품이 응답과 같다', count(*), count(*) filter (where (select jsonb_agg(z->'relic_id' order by z->'slot') from jsonb_array_elements(l.data->'products') z)
    is distinct from (select jsonb_agg(z->'relic_id' order by z->'slot_index') from jsonb_array_elements(st->'shop'->'slots') z)), null
  from chain c join logs l on l.aid = c.aid and l.at = c.at and l.kind = 'event:shop_generated' where shown
union all select '파괴 기록의 값이 응답과 같다', count(*), count(*) filter (where (l.data->'destroyed_level', l.data->'new_initial_level', l.data->'gold_at_destruction', l.data->>'equipment_instance_id')
    is distinct from (res->'level_before', st->'active_equipment'->'initial_level', st->'currency'->'gold', res->>'equipment_id')), string_agg((l.data->>'recovery_status') || ' 시도 ' || (l.data->>'recovery_attempts'), ' | ')
  from chain c join logs l on l.aid = c.aid and l.at = c.at and l.kind = 'destroy' where shown
union all select '추정 중단', count(*), 0, string_agg((l.data->>'estimated') || ' ' || l.at || ' 감지 ' || (l.data->>'detected_at'), ' | ') from logs l join spans s using (aid)
    where l.kind = 'event:run_interrupted' and l.run_id in (select run_id from chain where shown)
order by 1;
