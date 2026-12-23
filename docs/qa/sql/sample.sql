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
           count(*) filter (where event_source = 'server' and event_type = 'run_start') as starts,
           count(*) filter (where event_source = 'server' and event_type = 'run_end') as ends,
           count(*) filter (where event_type = 'run_resume') as resumes,
           count(*) filter (where event_type = 'run_suspend') as suspensions,
           count(*) filter (where event_type = 'run_interrupted') as interruptions
    from checked where run_id is not null
    group by run_id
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
               or resumes > r.resume_count then 'invalid'
             when starts = 0 or (r.ended_at is not null and ends = 0)
               or resumes < r.resume_count then 'partial'
             else 'observed'
           end as sample
    from observed o
    left join public.game_runs r using (run_id)
    left join public.profiles p using (player_id)
), ranked as (
    -- 부분 관측도 참여 이력이다. 버전이 바뀌어도 최초가 되지 않는다.
    select *, case when sample in ('partial','observed') then
        count(*) filter (where sample in ('partial','observed'))
        over (partition by aid order by started_at, run_id) = 1 end as is_first
    from classified
), eligible as (
    select * from ranked where sample = 'observed'
)
