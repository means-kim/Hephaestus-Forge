module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'cleared');
        call play(2,2,'game_over');
        call play(3,1,'cleared');
        call play(4,1,'cleared');
        call play(5,1,'game_over');
        update game_runs set test_group='B' where run_id=md5('run5')::uuid;
        call hit(1,1,13,26,78000);
        call hit(1,2,14,15,90000);
        call hit(2,1,4,5,10000);
        call hit(3,1,14,15,10000);
        call hit(4,1,14,15,80000);
        call hit(5,1,4,5,0);
    `)
    const rows = await query('23-milestones.sql')
    assert.equal(rows.length, 14)
    const a = rows.filter(r => r.cohort.group === 'A')
    assert.deepEqual(a.map(r => r.level), [5,15,30,50,75,99,100])
    const t = a[1]
    // 최초 1/2, 도달 3회. 10,78,80초의 평균 56초, 중앙값 78초는 정확히 +30%.
    assert.deepEqual([t.starters,t.reached_first,+t.reached_pct,t.reached_runs,
        +t.mean_seconds,t.clear_median_seconds,t.review_rate,t.review_time], [2,1,50,3,56,78,true,true])
    assert.equal(a[0].reached_clears, 0)
    assert.equal(a[0].median_seconds, 10)
    assert.equal(a[0].review_time, null)
    assert.equal(a[2].mean_seconds, null)
    const b = rows.find(r => r.cohort.group === 'B' && r.level === 5)
    assert.equal(b.reached_pct, null)
    assert.equal(b.review_rate, null)
    assert.equal(b.median_seconds, 0)
    // 판정과 통과가 함께 있어도 한 건이다. 시각 불일치는 따로 보인다.
    await db.exec(`
        call event_at(1,78,'milestone_reached','15');
        call event_at(3,11,'milestone_reached','15');
    `)
    const matched=(await query('23-milestones.sql')).find(r=>r.cohort.group==='A' && r.level===15)
    assert.deepEqual([matched.reached_runs,matched.marked_runs,matched.mismatched_runs,+matched.mean_seconds],
        [3,2,2,56])
    // +5 목표 100%에서 9/10은 검토, 10/10은 정상이다.
    for (let n = 6; n <= 13; n++) {
        await db.exec(`call play(${n},${n},'game_over'); call hit(${n},1,4,5,10000);`)
    }
    const firstGoal = async () => (await query('23-milestones.sql')).find(
        r => r.cohort.group === 'A' && r.level === 5)
    assert.equal((await firstGoal()).review_rate, true)
    await db.exec('call hit(1,3,4,5,5000)')
    assert.equal((await firstGoal()).review_rate, false)
}
