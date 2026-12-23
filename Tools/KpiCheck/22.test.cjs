module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'game_over',10,5);
        call play(2,1,'cleared',20,13);
        call play(3,2,'abandoned');
        call play(4,3,'replaced');
        call play(5,4,'in_progress',0,0);
        call play(6,5,'game_over');
        delete from game_events where run_id=md5('run6')::uuid and event_type='run_end';
        insert into game_events(event_id,run_id,analytics_player_id,event_source,event_sequence,
                                occurred_at,event_type,system_type)
        select gen_random_uuid(),run_id,analytics_player_id,'server',2,occurred_at,'run_suspend','run'
        from game_events where run_id=md5('run5')::uuid;
    `)
    const rows = await query('22-play.sql')
    const row = (reason, phase='all') => rows.find(r => r.reason === reason && r.phase === phase)
    const t = row('completed')
    // (10+20)/2=15, (5+13)/2=9, 18/30=60%. 회차별 비율 평균은 57.5%.
    assert.deepEqual([t.people,t.runs,+t.mean_minutes,t.median_minutes,
        +t.mean_active_minutes,t.median_active_minutes,+t.core_pct], [1,2,15,15,9,9,60])
    assert.equal(row('game_over','first').runs, 1)
    assert.equal(row('cleared','repeat').runs, 1)
    assert.equal(row('abandoned').runs, 1)
    assert.equal(row('replaced').runs, 1)
    assert.equal(row('in_progress').suspended_runs, 1)
    assert.equal(row('in_progress').core_pct, null)
    // 저장의 통신 기록이 없으면 관측하지 못한 구간이 있는지 알 수 없다.
    assert.deepEqual([t.measured_runs,t.gap_runs,t.gap_minutes,t.observed_mean_minutes], [0,0,null,null])

    // 1회차는 10분을 15초마다, 2회차는 8분부터 11분까지를 빼고 기록했다. 15초 간격은 정상이다.
    await db.exec(`
        insert into network_logs(event_id,run_id,analytics_player_id,event_source,event_sequence,occurred_at,
            request_id,request_type,attempt_index,sent_at,is_success,is_timeout,elapsed_ms,active_ms)
        select gen_random_uuid(),run_id,analytics_player_id,'client',s,occurred_at,gen_random_uuid(),
            'update_play_state',1,occurred_at,true,false,s*1000,s*500
        from game_events cross join generate_series(0,1200,15) s
        where event_type='run_start' and (run_id=md5('run1')::uuid and s<=600
            or run_id=md5('run2')::uuid and s not between 481 and 659);
    `)
    const split=(await query('22-play.sql')).find(r=>r.reason==='completed' && r.phase==='all')
    // 관측 10+17=27분, 핵심 5+(13-1.5)=16.5분. 원래 합계는 바뀌지 않는다.
    assert.deepEqual([split.measured_runs,split.gap_runs,+split.gap_minutes,+split.observed_mean_minutes,
        +split.mean_minutes], [2,1,3,13.5,15])
    assert(Math.abs(split.observed_core_pct-1650/27)<1e-8)
}
