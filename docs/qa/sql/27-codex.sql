-- $1은 게임 버전, 밸런스 버전 순서로 지정한 수집 대상 콘텐츠 총수다.
, cumulative as (
    select cohort,aid,run_id,
           coalesce(sum(elapsed_ms) over (partition by cohort,aid order by started_at,start_seq,run_id
               rows between unbounded preceding and 1 preceding),0) as prior_ms
    from eligible
), contents as (
    select cohort,aid,count(distinct content_id) filter (where event_type='codex_registered') as registered,
           count(*) filter (where event_type='codex_registered' and content_id is null) as missing_id,
           (array_agg(prior_ms+elapsed_ms order by occurred_at,event_sequence,event_id)
                filter (where event_type='codex_completed'))[1] as complete_ms
    from cumulative join public.game_events using(run_id) where event_source='server'
    group by cohort,aid
), sized as (
    select *, ($1::jsonb -> (cohort->>'game') ->> (cohort->>'balance'))::int as catalogue_size
    from contents
)
select cohort, count(*) as people, catalogue_size, sum(registered) as registrations,
       sum(missing_id) as missing_id,avg(registered) as mean_registered,
       percentile_cont(0.5) within group (order by registered) as median_registered,
       case when catalogue_size>0 and max(registered)<=catalogue_size and sum(missing_id)=0
            then 100*avg(registered)/catalogue_size end as mean_collection_pct,
       count(complete_ms) as timed_completions,avg(complete_ms)/1000 as mean_seconds,
       percentile_cont(0.5) within group (order by complete_ms)/1000 as median_seconds
from sized group by cohort,catalogue_size;
