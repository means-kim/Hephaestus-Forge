, runs as (
    select *, lead(started_at) over (partition by cohort,aid order by started_at,run_id) as next_start
    from scoped where sample='observed'
), actions as (
    select run_id, occurred_at from public.game_events
    where event_type in (
        'run_start','run_resume','shop_open','shop_close','shop_refresh','shop_free_refresh','shop_lock','shop_unlock',
        'relic_purchase','relic_move','inventory_open','inventory_close','equipment_store','equipment_swap','target_set',
        'tutorial_start','tutorial_step_completed','tutorial_skip','tutorial_completed','tutorial_help_open','tutorial_invalid_input',
        'screen_open','screen_close','mouse_enhance','keyboard_enhance','shortcut_used','input_blocked','enhance_blocked',
        'final_charge_start','final_charge_cancel','pause','resume','return_title','presentation_skip',
        'codex_open','codex_close','codex_content_viewed')
    union all select run_id,occurred_at from public.enhancement_logs where event_source='server'
    union all select run_id,occurred_at from public.sale_logs where event_source='server' and not is_auto
), players as (
    select cohort,aid,max(a.occurred_at) as last_action,
           bool_or(outcome='game_over') as lost, bool_or(outcome='cleared') as won,
           bool_or(outcome='game_over' and next_start >= ended_at) as after_loss,
           bool_or(outcome='cleared' and next_start >= ended_at) as after_clear
    from runs r cross join period
    left join actions a on a.run_id=r.run_id and a.occurred_at between started_at and until_at
    group by cohort,aid
), breaks as (
    select r.cohort,r.aid,d.run_id,d.occurred_at,d.event_sequence,d.destroyed_level,
           row_number() over (partition by cohort,aid order by d.occurred_at,d.event_sequence,d.event_id) as seq,
           -- 과거 기준일 조회 시 이후에 갱신된 복구 결과를 앞당겨 쓰지 않는다.
           case when r.ended_at <= until_at then d.first_retry_ms is not null
                else next_hit.retried end as retried,
           case when r.ended_at <= until_at then d.recovery_100_ms is not null
                else next_hit.reached end as reached
    from runs r join public.destruction_logs d using(run_id) cross join period
    cross join lateral (
        select count(*)>0 as retried, count(*) filter (where level_after>=99 and final_result<>'destroy')>0 as reached
        from public.enhancement_logs h
        where h.run_id=d.run_id and h.event_source='server'
          and (h.occurred_at,h.event_sequence)>(d.occurred_at,d.event_sequence) and h.occurred_at<=until_at
    ) next_hit
    where d.event_source='server' and d.occurred_at between r.started_at and until_at
), first_break as (
    select cohort,aid,case when confirmed then true
        when not estimated and until_at>=b.occurred_at+interval '30 seconds' then false end as stopped,
        estimated and not confirmed as estimate_only
    from breaks b cross join period
    cross join lateral (
        select count(*) filter (where not approx)>0 as confirmed, count(*) filter (where approx)>0 as estimated
        from (
            select e.event_type='run_interrupted' and e.event_data @> '{"estimated":true}' as approx
            from public.game_events e where e.run_id=b.run_id
              and e.event_source='server' and e.event_type in ('run_suspend','run_interrupted','run_abandon')
              and (e.occurred_at>b.occurred_at or e.event_sequence>b.event_sequence)
              and e.occurred_at between b.occurred_at and least(b.occurred_at+interval '30 seconds',until_at)
              and (e.event_type<>'run_interrupted' or not (e.event_data @> '{"estimated":true}') or e.created_at<=until_at)
        ) x
    ) stop_events where seq=1
), final_breaks as (
    select cohort,count(*) as broken99,count(*) filter (where retried) as retries99,
           count(*) filter (where reached) as recovered99
    from breaks where destroyed_level=99 group by cohort
), counts as (
    select cohort,count(*) as people,count(last_action) as active_base,
           count(*) filter (where until_at-last_action >= interval '5 minutes') as idle5,
           count(*) filter (where until_at-last_action >= interval '24 hours') as absent24,
           count(*) filter (where lost) as lost_people,count(*) filter (where after_loss) as restarted,
           count(*) filter (where won) as winners,count(*) filter (where after_clear) as continued,
           count(f.aid) filter (where stopped is null and not estimate_only) as pending30,
           count(*) filter (where estimate_only) as estimated30, count(stopped) as base30,
           count(*) filter (where stopped) as stopped30
    from players left join first_break f using(cohort,aid) cross join period
    group by cohort
)
select c.*, p.*, case when as_of>=test_end then idle5 end as final_absent,
       100.0*idle5/nullif(active_base,0) as idle5_pct, 100.0*absent24/nullif(active_base,0) as absent24_pct,
       100.0*stopped30/nullif(base30,0) as stopped_pct,
       100.0*restarted/nullif(lost_people,0) as restart_pct,
       100.0*continued/nullif(winners,0) as continue_pct,
       coalesce(broken99,0) as broken99, coalesce(retries99,0) as retries99, coalesce(recovered99,0) as recovered99,
       100.0*retries99/nullif(broken99,0) as retry99_pct,
       100.0*recovered99/nullif(broken99,0) as recovery99_pct
from counts c left join final_breaks using(cohort) cross join period p;
