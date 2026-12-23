-- 24-recovery.mjs의 EXPECT와 파괴 기록을 비교한다. 읽기 전용이고 bad가 모두 0이면 통과다. EXPECT들을 쉼표로 이어 넣는다.
with input as (
  select x from jsonb_array_elements('[/* EXPECT */]'::jsonb) x
), want as (
  select (r->>0)::uuid req, r from input, jsonb_array_elements(x->'rows') r
), got as (
  select w.r, d.*, count(d.log_id) over (partition by w.req) n from want w join public.processed_requests q on q.request_id = w.req join public.profiles p using (player_id)
    left join public.destruction_logs d on d.analytics_player_id = p.analytics_player_id and d.occurred_at = q.processed_at
), rowed as (
  select *, (r->>1)::int = 0 is_zero, jsonb_build_array(destroyed_level, new_initial_level, first_retry_ms, recovery_attempts, recovery_gold_cost, repeated_destructions, recovery_status,
      recovery_details->'50', recovery_details->'80', recovery_details->'100') actual, r - 0 expected from got
)
select case when is_zero then '+0 파괴의 복구 기록' else '다른 단계의 복구 기록' end item, count(*) n, count(*) filter (where n <> 1 or actual is distinct from expected) bad,
    (array_agg(actual::text || ' / ' || expected::text) filter (where actual is distinct from expected))[1] sample from rowed group by 1
union all select '시간 열과 상세가 같다', count(*), count(*) filter (where (recovery_50_ms, recovery_80_ms, recovery_100_ms) is distinct from
    ((recovery_details#>>'{50,ms}')::bigint, (recovery_details#>>'{80,ms}')::bigint, (recovery_details#>>'{100,ms}')::bigint)), null from rowed
union all select '강화하지 않고 끝난 파괴', count(*), count(*) filter (where recovery_status <> case when is_zero then 'recovered' else 'ended' end), string_agg('+' || destroyed_level || ' ' || recovery_status, ', ') from rowed where first_retry_ms is null
union all select '거절 상태의 파괴는 기록 0건', count(*), count(*) filter (where exists (select from public.destruction_logs d join public.profiles p using (analytics_player_id) where p.player_id = q.player_id and d.occurred_at = q.processed_at)), null
  from input, jsonb_array_elements_text(x->'hidden') h join public.processed_requests q on q.request_id = h::uuid
order by 1;
