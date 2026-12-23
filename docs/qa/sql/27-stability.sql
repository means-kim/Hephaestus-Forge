, errors as (
    select run_id,count(*) as events from public.error_logs group by run_id
), saves as (
    select run_id,count(*) as saves,count(*) filter (where succeeded) as successes
    from requests where request_type='update_play_state' group by run_id
), totals as (
    select cohort,count(*) as runs,count(distinct aid) as people,
           count(e.events) as affected,coalesce(sum(e.events),0) as errors,
           coalesce(sum(s.saves),0) as saves,coalesce(sum(s.successes),0) as saved
    from eligible r left join errors e using(run_id) left join saves s using(run_id)
    group by cohort
)
select *,100.0*affected/runs as error_pct,100*saved/nullif(saves,0) as save_pct,
       null::numeric as prelogin_error_pct,'unobservable' as prelogin_status
from totals;
