, breaks as (
    select r.cohort, r.aid, d.*,
           case when destroyed_level=99 then 120 when destroyed_level between 75 and 98 then 90
                when destroyed_level between 50 and 74 then 60 when destroyed_level between 30 and 49 then 40
                when destroyed_level between 15 and 29 then 20 end as goal80_seconds
    from eligible r join public.destruction_logs d using(run_id)
    where d.event_source='server'
), targets as (
    select b.*, t.*, recovery_details->pct::text as detail
    from breaks b cross join lateral (values
        (50, recovery_50_ms),(80, recovery_80_ms),(100, recovery_100_ms)
    ) t(pct,ms)
)
select cohort, pct, case grouping(destroyed_level,goal80_seconds)
                        when 3 then 'all' when 2 then 'band' else 'detail' end as scope,
       goal80_seconds, destroyed_level, destroyed_level*pct/100 as target_level,
       inherited, reward_buffs, recovery_status,
       count(distinct aid) as people, count(distinct run_id) as runs,
       count(*) as destructions, count(ms) as recovered,
       100.0*count(ms)/count(*) as recovery_pct, 100.0*(count(*)-count(ms))/count(*) as unrecovered_pct,
       avg(ms)/1000 as mean_seconds, percentile_cont(0.5) within group (order by ms)/1000 as median_seconds,
       count(detail->>'attempts') filter (where ms is not null) as attempt_samples,
       avg((detail->>'attempts')::bigint) filter (where ms is not null) as mean_attempts,
       count(detail->>'gold') filter (where ms is not null) as gold_samples,
       avg((detail->>'gold')::bigint) filter (where ms is not null) as mean_gold,
       sum(repeated_destructions) as repeat_count, count(first_retry_ms) as retried,
       avg(first_retry_ms)/1000 as mean_retry_seconds,
       count(*) filter (where recovery_details @> '{"interrupted":true}') as interrupted
from targets
group by cohort,pct,grouping sets ((),(goal80_seconds),
    (goal80_seconds,destroyed_level,inherited,reward_buffs,recovery_status));
