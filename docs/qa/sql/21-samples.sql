-- 상세 행의 인원을 합치면 반복 참여자가 중복되므로 별도로 합계를 계산한다.
select case when grouping(cohort) = 1 then 'total'
            when grouping(status) = 1 then 'cohort' else 'detail' end as scope,
       cohort, sample, is_first, status,
       count(distinct aid) as people, count(*) as runs, sum(events) as events,
       sum(duplicates) as duplicates, sum(resumes) as resumes,
       sum(suspensions) as suspensions, sum(interruptions) as interruptions
from ranked
group by grouping sets ((sample), (cohort,sample), (cohort,sample,is_first,status))
union all
select 'unlinked', null, 'no_run', null, null, null, 0, count(distinct event_id),
       count(*) - count(distinct event_id), null, null, null
from checked where run_id is null;
