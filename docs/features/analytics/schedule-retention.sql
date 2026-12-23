-- ANA-31. 사용자 승인 후 claude-stage2만 실행한다. 테스트용 SQL과 자동 적용 경로에서 분리한다.
-- pg_cron 사용 가능 여부와 cron.timezone = GMT 또는 UTC를 먼저 확인한다.
-- QA-02의 실제 일정을 public.analytics_test_periods(test_round, starts_at, ended_at)에 등록한다.
-- 시작 시 ended_at은 null로 두고 실제 테스트 종료 후 확정한다. 겹치는 일정도 빠짐없이 등록한다.
-- 매일 UTC 18시(한국 시각 다음 날 03시). 같은 이름으로 다시 예약해도 중복 실행하지 않는다.
select cron.schedule('ana-31-retention', '0 18 * * *', 'select public._purge_expired_analytics()');

-- 실패 시 거래 전체가 취소된다. 원인을 해소한 뒤 같은 함수를 다시 호출하거나 다음 실행을 기다린다.
select d.start_time, d.end_time, d.status, d.return_message
from cron.job_run_details d join cron.job j using (jobid)
where j.jobname = 'ana-31-retention'
order by d.start_time desc limit 10;

select test_round, log_type, deleted_count from public.analytics_retention_counts order by test_round, log_type;
