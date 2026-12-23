select cohort, request_type, count(distinct aid) as people, count(distinct run_id) as runs,
       count(*) as requests, sum(transmissions) as sends, sum(transmissions-1) as retries,
       sum(timeouts) as timeout_sends, 100*sum(timeouts)/sum(transmissions) as timeout_send_pct,
       count(*) filter (where timeouts>0) as timed_out_requests,
       100.0*count(*) filter (where timeouts>0)/count(*) as timeout_request_pct,
       count(response_ms) filter (where response_ms>=0) as responses,
       count(*) filter (where response_ms<0) as invalid_times,
       avg(response_ms) filter (where response_ms>=0) as mean_ms,
       percentile_cont(0.5) within group (order by response_ms) filter (where response_ms>=0) as median_ms,
       percentile_cont(0.95) within group (order by response_ms) filter (where response_ms>=0) as p95_ms
from requests where request_type in ('enhance_equipment','enhance_final')
group by cohort,request_type;
