module.exports = async ({ db, query, assert }) => {
    // 한 사람의 세 회차가 같은 시각에 시작했다. 서버 순서는 1→2→3이고 UUID 순서는 2→3→1이다.
    await db.exec(`
        call play(1,1,'game_over',2,1);
        call play(2,1,'game_over',4,2);
        call play(3,1,'cleared',6,3);
        call event_at(1,1,'tutorial_completed');
        call event_at(1,5,'codex_registered','A');
        call event_at(3,10,'codex_registered','B');
        call event_at(3,10,'codex_completed');
        call event_at(2,1,'shop_open');
        call hit(1,1,0,1,200);
        call hit(2,1,0,1,200);
        call hit(3,1,0,1,200);
        update enhancement_logs set request_id=md5('shared')::uuid,
            final_probabilities='{"great_success":0,"success":0.8,"failure":0,"slip":0,"great_failure":0,"destroy":0.2}';
        call send_attempt(1,md5('shared')::uuid,'enhance_equipment',1,0,null);
        call send_attempt(1,md5('shared')::uuid,'enhance_equipment',2,800,900);
        call send_attempt(2,md5('shared')::uuid,'enhance_equipment',1,0,null);
        call send_attempt(3,md5('shared')::uuid,'enhance_equipment',1,0,100);
        call send_attempt(2,md5('save')::uuid,'update_play_state',1,0,null);
        update game_runs set started_at='2026-01-01 01:00Z';
        update game_runs set balance_version_id='0.1.0' where run_id=md5('run2')::uuid;
        update game_events set occurred_at='2026-01-01 01:00Z',event_sequence=event_sequence+1000*n
        from generate_series(1,3) n where run_id=md5('run'||n)::uuid and event_source='server';
        update enhancement_logs set occurred_at='2026-01-01 01:00Z',event_sequence=event_sequence+1000*n
        from generate_series(1,3) n where run_id=md5('run'||n)::uuid;
    `)
    const samples=await query('21-samples.sql')
    const total=samples.find(r=>r.scope==='total')
    assert.deepEqual([total.people,total.runs],[1,3])
    const byVersion=rows=>['qa','0.1.0'].map(v=>rows.find(r=>r.cohort.balance===v))
    const versions=byVersion(samples.filter(r=>r.scope==='cohort'))
    assert.deepEqual(versions.map(r=>[r.people,r.runs]),[[1,2],[1,1]])

    const net=byVersion(await query('26-network.sql'))
    // qa의 두 요청은 900ms와 100ms, 다른 버전의 한 요청은 무응답이다.
    assert.deepEqual(net.map(r=>[r.requests,+r.sends,+r.retries,r.responses,r.median_ms]),
        [[2,3,1,2,500],[1,1,0,0,null]])
    const prob=byVersion((await query('26-probability.sql')).filter(r=>r.result==='success'))
    assert.deepEqual(prob.map(r=>[r.attempts,r.linked_requests,+r.sends,+r.expected]),[[2,2,3,1.6],[1,1,1,0.8]])
    const [a,b]=byVersion(await query('27-actions.sql'))
    assert.deepEqual([a.visits,a.conversion_pct,b.visits,b.conversion_pct===null,+b.conversion_pct],
        [0,null,1,false,0])
    const [x,y]=byVersion(await query('27-stability.sql'))
    assert.deepEqual([+x.saves,x.save_pct,+y.saves,y.save_pct===null,+y.save_pct],[0,null,1,false,0])

    const [book,other]=byVersion(await query('27-codex.sql',['{"qa":{"qa":2,"0.1.0":2}}']))
    // qa의 첫 회차 120초 + 세 번째 회차에서 완성까지 10초. 다른 버전의 240초는 제외한다.
    assert.deepEqual([book.timed_completions,book.median_seconds,other.timed_completions,other.median_seconds],
        [1,130,0,null])
    assert.equal(samples.find(r=>r.is_first).cohort.balance,'qa')
    assert.deepEqual([a.first_runs,+a.tutorial_pct,b.first_runs,b.tutorial_pct],[1,100,0,null])

    // 첫 시작만 빠져도 당시 서버 기록이 남아 있으면 재참여를 새 사람으로 세지 않는다.
    await db.exec("delete from game_events where run_id=md5('run1')::uuid and event_type='run_start'")
    const earliest=(await query('21-samples.sql')).find(r=>r.is_first)
    assert.deepEqual([earliest.cohort.balance,earliest.sample],['qa','partial'])
    const repeated=await query('27-actions.sql')
    assert.deepEqual(repeated.map(r=>r.tutorial_pct),[null,null])
}
