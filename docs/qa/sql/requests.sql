-- 재시도는 같은 요청 안에서만 묶는다. 마지막 시도가 무응답이면 지연은 NULL이다.
, sends as (
    select r.cohort,r.aid,n.*,
           row_number() over (partition by n.run_id,n.request_id order by attempt_index desc,sent_at desc,log_id desc) as pos
    from eligible r join public.network_logs n using(run_id)
), requests as (
    select cohort,aid,run_id,request_id,request_type,count(*) as transmissions,
           count(*) filter (where is_timeout) as timeouts,
           bool_or(is_success) filter (where pos=1) as succeeded,
           extract(epoch from (max(received_at) filter (where pos=1) - min(sent_at)))*1000 as response_ms
    from sends
    group by cohort,aid,run_id,request_id,request_type
)
