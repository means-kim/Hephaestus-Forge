, targets(level, goal_pct, goal_seconds) as (
    values (5,100,15),(15,95,60),(30,90,120),(50,75,300),
           (75,55,540),(99,40,840),(100,35,960)
), hits as (
    -- 판매·교체 뒤의 현재 장비 대신 판정 직후 통과한 단계를 본다.
    select h.run_id, t.level, min(h.elapsed_ms) as first_ms
    from public.enhancement_logs h
    join targets t on h.level_before < t.level and h.level_after >= t.level
    where h.event_source = 'server'
    group by h.run_id, t.level
), summary as (
    select r.cohort, t.level, goal_pct, goal_seconds,
           count(*) filter (where is_first) as starters,
           count(first_ms) filter (where is_first) as reached_first,
           count(*) as runs, count(distinct aid) as people,
           count(first_ms) as reached_runs,
           avg(first_ms)/1000 as mean_seconds,
           percentile_cont(0.5) within group (order by first_ms)/1000 as median_seconds,
           count(*) filter (where status='cleared') as clear_runs,
           count(first_ms) filter (where status='cleared') as reached_clears,
           avg(first_ms) filter (where status='cleared')/1000 as clear_mean_seconds,
           percentile_cont(0.5) within group (order by first_ms)
               filter (where status='cleared')/1000 as clear_median_seconds
    from eligible r cross join targets t
    left join hits h on h.run_id=r.run_id and h.level=t.level
    group by cohort, t.level, goal_pct, goal_seconds
)
select *, 100.0*reached_first/nullif(starters,0) as reached_pct,
       100.0*reached_first/nullif(starters,0) <= goal_pct-10 as review_rate,
       clear_median_seconds >= goal_seconds*1.30 as review_time
from summary order by cohort, level;
