module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'game_over');
        call play(2,1,'game_over');
        call play(3,1,'cleared');
        call play(4,1,'in_progress');
        call play(5,2,'cleared');
        call play(6,2,'game_over');
        update game_runs set test_group='B' where run_id=md5('run6')::uuid;
        call broken(1,10,99,500,50000,80000);
        call broken(1,130,99,500,null,null);
        call broken(5,10,99,null,null,null);
        call event_at(1,40,'run_suspend');
        call event_at(5,41,'run_interrupted');
        call event_at(5,60,'shop_open');
        call event_at(5,65,'gold_earned');
    `)
    async function report(asOf) {
        return query('25-return.sql',['2026-01-01T00:00Z',asOf,'2026-01-02T05:01Z'])
    }
    const a = rows => rows.find(r => r.cohort.group === 'A')
    const early = a(await report('2026-01-01T05:00:20Z'))
    assert.deepEqual([early.pending30,early.base30,early.final_absent], [1,1,null])
    const t = a(await report('2026-01-01T05:06Z'))
    // 30초 포함, 31초 제외. 두 사람, 파괴 3건. 다른 그룹의 새 게임은 제외.
    assert.deepEqual([t.people,t.base30,t.stopped30,+t.stopped_pct,t.idle5,t.absent24],[2,2,1,50,2,0])
    assert.deepEqual([t.broken99,t.retries99,t.recovered99],[3,2,1])
    assert.deepEqual([t.lost_people,t.restarted,t.winners,t.continued],[1,1,1,1])
    const rows = await report('2026-01-03T00:00Z')
    assert.deepEqual([a(rows).winners,a(rows).continued],[2,1])
    assert.deepEqual([a(rows).absent24,a(rows).final_absent],[2,2])
    const b = rows.find(r => r.cohort.group === 'B')
    assert.deepEqual([b.absent24,b.retry99_pct,b.stopped_pct,b.continue_pct],[0,null,null,null])
    await db.exec(`
        call event_at(5,40,'run_interrupted');
        update game_events set event_data='{"estimated":true}',created_at='2026-01-01T05:07Z'
          where event_type='run_interrupted' and event_sequence=40;
    `)
    assert.equal(a(await report('2026-01-01T05:06Z')).estimated30,0)
    const later = a(await report('2026-01-01T05:08Z'))
    assert.deepEqual([later.estimated30,later.stopped30,later.base30,later.pending30],[1,1,1,0])
    await db.exec("call event_at(5,39,'run_abandon')")
    const both = a(await report('2026-01-01T05:08Z'))
    assert.deepEqual([both.estimated30,both.stopped30,both.base30],[0,2,2])
    // 같은 거래 시각의 서버 순번을 비교한다. 파괴 판정의 +99는 재도달이 아니다.
    await db.exec(`
        call broken(4,10,99,null,null,null);
        call hit(4,1,98,99,10000);
        call hit(4,2,99,99,10000);
        update enhancement_logs set event_sequence=case attempt_number when 1 then 9 else 11 end,
            final_result=case attempt_number when 1 then 'success' else 'destroy' end;
        call event_at(5,10,'run_suspend');
        update game_events set event_sequence=9 where event_type='run_suspend' and event_sequence=10;
    `)
    const live=a(await report('2026-01-01T05:08Z'))
    assert.deepEqual([live.broken99,live.retries99,live.recovered99],[4,3,1])
    assert.equal(a(await report('2026-01-01T05:00:20Z')).pending30,1)
}
