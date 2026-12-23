-- 강화 SQL의 최종 6종 분포를 검사한다. 누락·비수치·합계 오류를 0%로 채우지 않는다.
, outcomes(result) as (
    values ('great_success'),('success'),('failure'),('slip'),('great_failure'),('destroy')
), inputs as (
    -- 서버 시도에 요청 ID로 하나만 대응할 때 사용한다. 인접한 시각으로 추측하지 않는다.
    select run_id,request_id,min((event_data->>'interval_ms')::bigint) as interval_ms
    from public.game_events
    where event_source='client' and event_type in ('mouse_enhance','keyboard_enhance')
      and request_id is not null
    group by run_id,request_id having count(*)=1
), attempts as (
    select r.cohort,r.aid,h.run_id,h.event_id,h.is_final,h.is_tutorial,h.initial_result,h.final_result,
           coalesce(h.input_interval_ms,i.interval_ms) as input_interval_ms,n.transmissions,h.final_probabilities as rates
    from eligible r join public.enhancement_logs h using(run_id)
    left join inputs i on i.run_id=h.run_id and i.request_id=h.request_id
    left join requests n on n.run_id=h.run_id and n.request_id=h.request_id
       and n.request_type=case when h.is_final then 'enhance_final' else 'enhance_equipment' end
    where h.event_source='server'
), expanded as (
    select a.*,result,case when jsonb_typeof(rates->result)='number'
                           then (rates->>result)::numeric end as probability
    from attempts a cross join outcomes
), distributions as (
    select *, count(probability) over w=6 and min(probability) over w>=0 and sum(probability) over w=1
              and bool_or(result=initial_result) over w as valid
    from expanded window w as (partition by event_id)
), labelled as (
    select *,case when not valid then 'invalid'
                  when rates @> '{"great_success":1}' then 'great_100'
                  when (rates->>'great_success')::numeric+(rates->>'success')::numeric=1 then 'success_100'
                  else 'regular' end as distribution
    from distributions
)
select cohort,is_final,is_tutorial,distribution,result,
       count(distinct aid) as people,count(distinct run_id) as runs,count(*) as attempts,
       count(transmissions) as linked_requests,sum(transmissions) as sends,
       sum(probability) filter (where valid) as expected,
       count(*) filter (where initial_result=result) as actual,
       count(*) filter (where final_result=result) as after_protection,
       100*avg((initial_result=result)::int) as initial_pct,
       100*avg((final_result=result)::int) as final_pct,
       100*(avg((initial_result=result)::int)-avg(probability) filter (where valid)) as difference_pp,
       count(input_interval_ms) as input_samples,avg(input_interval_ms) as mean_input_ms,
       percentile_cont(0.5) within group (order by input_interval_ms) as median_input_ms,
       count(*) filter (where input_interval_ms<200) as below_200ms
from labelled group by cohort,is_final,is_tutorial,distribution,result;
