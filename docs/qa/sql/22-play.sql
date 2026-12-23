-- 완료 합계와 사유별 행을 따로 낸다. 중단 후 재개한 회차도 한 번만 센다.
-- observed_로 시작하는 값은 간격을 잴 수 있는 회차에서 관측하지 못한 구간을 뺀 것이다.
, times as (
    select cohort, is_first, aid, elapsed_ms, active_ms, suspensions, interruptions, reason,
           gap_ms, elapsed_ms - gap_ms as observed_ms, active_ms - gap_active_ms as observed_active_ms
    from eligible
    left join gaps using (run_id)
    cross join lateral (
        select status as reason
        union all select 'completed' where status in ('game_over','cleared')
    ) categories
)
select cohort, case when grouping(is_first)=1 then 'all'
                    when is_first then 'first' else 'repeat' end as phase,
       reason, count(distinct aid) as people, count(*) as runs,
       count(*) filter (where suspensions > 0) as suspended_runs,
       count(*) filter (where interruptions > 0) as interrupted_runs,
       avg(elapsed_ms)/60000 as mean_minutes,
       percentile_cont(0.5) within group (order by elapsed_ms)/60000 as median_minutes,
       avg(active_ms)/60000 as mean_active_minutes,
       percentile_cont(0.5) within group (order by active_ms)/60000 as median_active_minutes,
       100 * sum(active_ms)/nullif(sum(elapsed_ms),0) as core_pct,
       count(gap_ms) as measured_runs,
       count(*) filter (where gap_ms > 0) as gap_runs,
       sum(gap_ms)/60000 as gap_minutes,
       avg(observed_ms)/60000 as observed_mean_minutes,
       100 * sum(observed_active_ms)/nullif(sum(observed_ms),0) as observed_core_pct
from times
group by cohort, reason, rollup(is_first);
