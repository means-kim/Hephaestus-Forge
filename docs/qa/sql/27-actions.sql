, activity as (
    select cohort,aid,r.run_id,is_first,
           bool_or(event_type='shop_open') as visited,
           count(*) filter (where event_type='relic_purchase') as bought,
           count(*) filter (where event_type='relic_remove') as removed,
           bool_or(event_type='synergy_activated') as activated,
           count(*) filter (where event_type='buff_acquired') as acquired,
           count(*) filter (where event_type='buff_consumed') as consumed,
           bool_or(event_type='tutorial_completed') as completed,
           bool_or(event_type='tutorial_skip') as skipped,
           count(*) filter (where event_type in ('mouse_enhance','keyboard_enhance')) as inputs,
           count(*) filter (where event_type='enhance_blocked') as blocked
    from eligible r join public.game_events using(run_id)
    group by cohort,aid,r.run_id,is_first
), totals as (
    select cohort,count(distinct aid) as people,count(*) as runs,
           count(*) filter (where visited) as visits,count(*) filter (where visited and bought>0) as buying_runs,
           sum(bought) as purchases,sum(removed) as removals,count(*) filter (where activated) as activations,
           sum(acquired) as acquisitions,sum(consumed) as uses,
           count(*) filter (where is_first) as first_runs,
           count(*) filter (where is_first and completed) as completions,
           count(*) filter (where is_first and skipped) as skips,
           sum(inputs) as inputs,sum(blocked) as blocked
    from activity group by cohort
), transitions as (
    select cohort,content_id,event_type,e.elapsed_ms as start_ms,
           lead(event_type) over w as next_kind,lead(e.elapsed_ms) over w as next_ms,
           case when r.ended_at is not null then r.elapsed_ms end as end_ms
    from eligible r join public.game_events e using(run_id)
    where event_type in ('synergy_activated','synergy_deactivated')
    window w as (partition by r.run_id,content_id order by e.occurred_at,e.event_sequence,e.event_id)
), durations as (
    select cohort,case when content_id is not null then
           case when next_kind='synergy_deactivated' then next_ms-start_ms
                when next_kind is null then end_ms-start_ms end end as duration_ms
    from transitions where event_type='synergy_activated'
), synergy as (
    select cohort,count(*) as periods,count(*) filter (where duration_ms>=0) as measured,
           avg(duration_ms) filter (where duration_ms>=0)/1000 as mean_seconds,
           percentile_cont(0.5) within group (order by duration_ms) filter (where duration_ms>=0)/1000 as median_seconds
    from durations group by cohort
)
select t.*,100.0*buying_runs/nullif(visits,0) as conversion_pct,
       100*removals/nullif(purchases,0) as removal_pct,
       100.0*activations/runs as activation_pct,coalesce(periods,0) as periods,coalesce(measured,0) as measured,
       mean_seconds,median_seconds,100*uses/nullif(acquisitions,0) as buff_event_pct,
       null::numeric as buff_quantity_pct,
       100.0*completions/nullif(first_runs,0) as tutorial_pct,100.0*skips/nullif(first_runs,0) as skip_pct,
       100*blocked/nullif(inputs,0) as blocked_pct
from totals t left join synergy using(cohort);
