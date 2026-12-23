module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'game_over');
        call play(2,1,'cleared');
        call play(3,2,'in_progress');
        call play(4,3,'abandoned');
        call play(5,4,'replaced');
        call play(6,5,'game_over');
        call play(7,6,'game_over');
        call play(8,7,'game_over');
        call play(9,5,'cleared');
        call play(10,8,'game_over');
        call play(11,9,'game_over');
        update game_runs set resume_count=2 where run_id=md5('run1')::uuid;
        update game_runs set game_version_id='qa2',balance_version_id='0.1.0',test_group='B',test_round=2
            where run_id=md5('run2')::uuid;
        update game_runs set is_test=true where run_id=md5('run4')::uuid;
        update game_events set is_test=true where run_id=md5('run5')::uuid and event_type='run_end';
        delete from game_events where run_id=md5('run6')::uuid and event_type='run_start'
            or run_id=md5('run7')::uuid and event_type='run_end' or run_id=md5('run8')::uuid;
        update game_events set active_ms=1 where run_id=md5('run10')::uuid and event_type='run_start';
        insert into error_logs(event_id,run_id,event_source,occurred_at,analytics_player_id,system_type,error_type)
        select event_id,run_id,event_source,occurred_at,analytics_player_id,'run','test'
        from game_events where run_id=md5('run11')::uuid and event_type='run_start';
        insert into error_logs(event_id,event_source,occurred_at,system_type,error_type)
        values(gen_random_uuid(),'client',now(),'test','test');
        insert into game_events(event_id,run_id,analytics_player_id,event_source,event_sequence,
                                occurred_at,event_type,system_type,request_id)
        select gen_random_uuid(),run_id,analytics_player_id,'server',2,occurred_at,k,'run',md5('shared')::uuid
        from game_events cross join unnest(array['run_resume','run_resume','run_suspend','run_interrupted']) k
        where run_id=md5('run1')::uuid and event_type='run_start';
        insert into game_events(event_id,run_id,analytics_player_id,event_source,event_sequence,
                                occurred_at,event_type,system_type)
        select event_id,run_id,analytics_player_id,event_source,event_sequence,occurred_at,event_type,system_type
        from game_events on conflict(event_id) do nothing;
    `)
    const rows = await query('21-samples.sql')
    const total = sample => rows.find(r => r.scope === 'total' && r.sample === sample)
    const ok = total('observed')
    // 1·2·3·9회차, 최초 2명. 시작 4 + 종료 3 + 재개 2 + 중단 2.
    assert.deepEqual([ok.people,ok.runs,ok.events,ok.resumes,ok.suspensions,ok.interruptions].map(Number), [3,4,11,2,1,1])
    assert.equal(total('developer').runs, 2)
    assert.equal(total('partial').runs, 2)
    assert.equal(total('invalid').runs, 2)
    assert.equal(Number(total('invalid').duplicates), 1)
    assert.equal(Number(rows.find(r => r.scope === 'unlinked').events), 1)
    const clears = rows.filter(r => r.status === 'cleared')
    assert.equal(clears.length, 2)
    assert(clears.every(r => r.is_first === false))
    assert.deepEqual(clears.find(r => r.cohort.game === 'qa2').cohort,
        {game:'qa2',balance:'0.1.0',round:2,group:'B'})
    await db.exec(`
        call hit(1,1,0,1,200);
        call hit(1,2,1,2,400);
        update enhancement_logs set request_id=md5('repeated')::uuid;
        call hit(2,2,1,2,400);
        update game_runs set run_statistics='{"attempt_count":1}' where run_id=md5('run3')::uuid;
    `)
    const changed=(await query('21-samples.sql')).filter(r=>r.scope==='total')
    assert.equal(changed.find(r=>r.sample==='invalid').runs,3)
    assert.equal(changed.find(r=>r.sample==='partial').runs,4)
}
