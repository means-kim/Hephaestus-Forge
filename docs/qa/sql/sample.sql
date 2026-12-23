-- 아래 WITH 절에 번호별 보고서 하나를 이어 붙인다. 실행 방법은 README 참조.
with raw_events as (
    select 'game_events' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, event_type as event_type
    from public.game_events
    union all
    select 'enhancement_logs' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, null as event_type
    from public.enhancement_logs
    union all
    select 'sale_logs' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, null as event_type
    from public.sale_logs
    union all
    select 'currency_logs' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, null as event_type
    from public.currency_logs
    union all
    select 'destruction_logs' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, null as event_type
    from public.destruction_logs
    union all
    select 'network_logs' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, null as event_type
    from public.network_logs
    union all
    select 'error_logs' as src, event_id, run_id, analytics_player_id, is_test, event_source,
           occurred_at, event_sequence, elapsed_ms, active_ms, null as event_type
    from public.error_logs
), checked as (
    -- 같은 테이블의 재전송은 UNIQUE(event_id)가 막는다. 서로 다른 원본에서
    -- UUID가 충돌하면 어느 쪽이 맞는지 알 수 없으므로 해당 회차를 격리한다.
    select *, count(*) over (partition by event_id) > 1 as collision
    from raw_events
), observed as (
    select run_id, count(distinct event_id) as events, count(*) - count(distinct event_id) as duplicates,
           bool_or(is_test) as test_event,
           bool_or(collision or active_ms > elapsed_ms) as invalid,
           count(distinct analytics_player_id) as identities,
           min(analytics_player_id::text)::uuid as aid,
           count(*) filter (where analytics_player_id is null) as unidentified,
           -- 같은 시각의 회차는 서버 순번으로 정렬한다. 시작이 빠진 부분 관측은 남은 서버 기록을 쓴다.
           coalesce(min(event_sequence) filter (where event_source='server' and event_type='run_start'),
                    min(event_sequence) filter (where event_source='server')) as start_seq,
           count(*) filter (where event_source = 'server' and event_type = 'run_start') as starts,
           count(*) filter (where event_source = 'server' and event_type = 'run_end') as ends,
           count(*) filter (where event_source = 'server' and event_type = 'run_resume') as resumes,
           count(*) filter (where event_source = 'server' and event_type = 'run_suspend') as suspensions,
           count(*) filter (where event_source = 'server' and event_type = 'run_interrupted') as interruptions,
           count(*) filter (where event_source = 'server' and src = 'destruction_logs') as breaks_logged
    from checked where run_id is not null
    group by run_id
), attempts_logged as (
    -- 요청 ID와 시도 번호는 강화 원본 안에서만 유일해야 한다. 재화 행과는 공유한다.
    select run_id, count(*) as hits, count(distinct request_id) as requests_logged,
           count(distinct attempt_number) as numbers, min(attempt_number) as first_no, max(attempt_number) as last_no
    from public.enhancement_logs where event_source='server' group by run_id
), classified as (
    -- 현재 동의 상태로 과거의 참여 여부를 재구성하지 않는다.
    select o.*, r.status, r.started_at, r.ended_at, r.elapsed_ms, r.active_ms,
           jsonb_build_object('game', r.game_version_id, 'balance', r.balance_version_id,
                              'round', r.test_round, 'group', r.test_group) as cohort,
           case
             when r.is_test or o.test_event then 'developer'
             when r.run_id is null or o.invalid or o.identities <> 1 or o.unidentified > 0
               or p.analytics_player_id is distinct from o.aid or r.ended_at < r.started_at
               or starts > 1 or ends > 1 or (r.ended_at is null and ends > 0)
               or resumes > r.resume_count or hits <> requests_logged or hits <> numbers
               or first_no < 1 or last_no > saved_hits or breaks_logged > saved_breaks then 'invalid'
             when starts = 0 or (r.ended_at is not null and ends = 0)
               or resumes < r.resume_count or coalesce(hits,0) < saved_hits
               or last_no > hits or breaks_logged < saved_breaks then 'partial'
             else 'observed'
           end as sample
    from observed o
    left join attempts_logged using (run_id)
    left join public.game_runs r using (run_id)
    left join public.profiles p using (player_id)
    cross join lateral (select (r.run_statistics->>'attempt_count')::bigint as saved_hits,
                               (r.run_statistics->>'destruction_count')::bigint as saved_breaks) stats
), ranked as (
    -- 부분 관측도 참여 이력이다. 버전이 바뀌어도 최초가 되지 않는다.
    select *, case when sample in ('partial','observed') then
        count(*) filter (where sample in ('partial','observed'))
        over (partition by aid order by started_at, start_seq, run_id) = 1 end as is_first
    from classified
), eligible as (
    select * from ranked where sample = 'observed'
), gaps as (
    -- 참여 중에는 5초마다 보내는 저장의 통신 기록이 남는다. 저장 간격 5초와 제한 시간 10초를 더한 15초보다
    -- 누계가 더 벌어지면 관측하지 못한 구간이다. 저장 기록이 없는 회차는 잴 수 없으므로 행이 없다.
    select run_id, coalesce(sum(step) filter (where step > 15000),0) as gap_ms,
           coalesce(sum(greatest(active_step,0)) filter (where step > 15000),0) as gap_active_ms
    from (
        select run_id, elapsed_ms - lag(elapsed_ms) over passed as step,
               active_ms - lag(active_ms) over passed as active_step
        from checked where run_id is not null and elapsed_ms is not null
        window passed as (partition by run_id order by elapsed_ms, active_ms)
    ) steps
    where run_id in (select run_id from public.network_logs
                     where request_type = 'update_play_state' and elapsed_ms is not null)
    group by run_id
)
