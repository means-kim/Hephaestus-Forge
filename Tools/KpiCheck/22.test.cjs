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
}
