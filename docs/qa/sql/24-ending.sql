, ordered as (
    select *, row_number() over (partition by cohort, aid order by started_at,run_id) as attempt
    from scoped where aid is not null
), players as (
    select cohort, aid, count(*) as plays,
           min(attempt) filter (where outcome='cleared') as first_clear,
           min(attempt) filter (where sample <> 'observed') as gap
    from ordered group by cohort, aid
), results as (
    select *, gap is null or coalesce(first_clear < gap,false) as included
    from players
), summary as (
    select cohort, count(*) filter (where not included) as excluded,
           count(*) filter (where included) as people,
           count(*) filter (where included and first_clear is null) as uncleared,
           avg(first_clear) filter (where included) as mean_runs,
           percentile_cont(0.5) within group (order by first_clear) filter (where included) as median_runs,
           greatest(3,max(plays) filter (where included)) as last_n
    from results group by cohort
)
select s.cohort, p.*, people, excluded, uncleared, mean_runs, median_runs,
       n, base, cleared, 100.0*cleared/nullif(base,0) as cleared_by_n_pct
from summary s cross join period p cross join lateral generate_series(1,last_n) n
cross join lateral (
    select count(*) filter (where plays >= n or first_clear <= n) as base,
           count(*) filter (where first_clear <= n) as cleared
    from results r where r.cohort=s.cohort and included
) counts
order by s.cohort,n;
