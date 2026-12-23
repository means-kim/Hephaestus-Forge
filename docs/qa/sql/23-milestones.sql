, targets(level, goal_pct, goal_seconds) as (
    values (5,100,15),(15,95,60),(30,90,120),(50,75,300),
           (75,55,540),(99,40,840),(100,35,960)
), crossings as (
    -- 판매·교체 뒤의 현재 장비 대신 판정 직후 통과한 단계를 본다.
    select h.run_id, t.level, min(h.elapsed_ms) as first_ms
    from public.enhancement_logs h
    join targets t on h.level_before < t.level and h.level_after >= t.level
    where h.event_source = 'server' and h.final_result <> 'destroy'
    group by h.run_id, t.level
), markers as (
    select e.run_id,t.level,min(e.elapsed_ms) as marker_ms
    from public.game_events e join targets t on e.content_id=t.level::text
    where e.event_source='server' and e.event_type='milestone_reached'
    group by e.run_id,t.level
), hits as (
    -- 한 판정과 그 통과 이벤트를 한 회차·한 단계로 묶는다.
    select run_id,level,coalesce(first_ms,marker_ms) as first_ms, marker_ms,
           first_ms is distinct from marker_ms as mismatch
    from crossings full join markers using(run_id,level)
), summary as (
    select r.cohort, t.level, goal_pct, goal_seconds,
           count(*) filter (where is_first) as starters,
           count(first_ms) filter (where is_first) as reached_first,
           count(*) as runs, count(distinct aid) as people,
           count(first_ms) as reached_runs,
           count(marker_ms) as marked_runs, count(*) filter (where mismatch) as mismatched_runs,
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
