module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'game_over');
        call play(2,1,'cleared');
        call play(3,2,'cleared');
        call play(4,3,'game_over');
        call play(5,4,'game_over');
        call play(6,4,'cleared');
        call play(7,2,'game_over');
        call play(8,5,'game_over');
        call play(9,6,'cleared');
        delete from game_events where event_type='run_end' and
            run_id in (md5('run5')::uuid,md5('run7')::uuid,md5('run8')::uuid);
        call broken(1,10,99,500,30000,55000);
        call broken(1,80,99,500,50000,null);
        call broken(2,10,99,null,null,null);
        update destruction_logs set inherited=true, recovery_50_ms=0, new_initial_level=49,
            repeated_destructions=1 where event_sequence=80;
    `)
    const rows = await query('24-recovery.sql')
    const t = rows.find(r => r.scope === 'all' && r.pct === 80)
    // 30초, 50초, 미도달. 평균 40초, 3건 중 2건.
    assert.deepEqual([t.destructions,t.recovered,+t.mean_seconds,t.median_seconds,+t.repeat_count],[3,2,40,40,1])
    assert(Math.abs(+t.recovery_pct-200/3)<1e-8)
    const details = rows.filter(r => r.scope === 'detail' && r.inherited).sort((a,b) => a.pct-b.pct)
    assert.deepEqual(details.map(r => r.target_level), [49,79,99])
    assert.equal(+details[0].mean_seconds, 0)
    assert.equal(details[2].mean_seconds, null)
    assert.deepEqual([t.attempt_samples,t.gold_samples,t.mean_attempts,t.mean_gold],[0,0,null,null])
    await db.exec(`update destruction_logs set recovery_details=
        '{"50":{"attempts":0,"gold":0,"ms":0},"interrupted":true}' where inherited`)
    const inherited=(await query('24-recovery.sql')).find(r=>r.scope==='detail' && r.inherited && r.pct===50)
    assert.deepEqual([inherited.attempt_samples,inherited.gold_samples,+inherited.mean_attempts,
        +inherited.mean_gold,inherited.interrupted],[1,1,0,0,1])
    const period = ['2026-01-01T00:00Z','2026-01-01T10:00Z','2026-01-01T08:30Z']
    const e = await query('24-ending.sql',period)
    // 1번은 2회, 2번은 1회, 3번 미달. 4·5번 누락, 6번 기간 밖.
    assert.deepEqual([e[0].people,e[0].excluded,e[0].uncleared,+e[0].mean_runs,e[0].median_runs],[3,2,1,1.5,1.5])
    assert.deepEqual(e.map(r => [r.n,r.base,r.cleared]), [[1,3,1],[2,2,2],[3,2,2]])
}
