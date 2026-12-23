// 서로 다른 회차의 요청과 재전송, 관찰 시간이 부족한 분모를 독립된 표본으로 대조한다.
module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'in_progress',0,0);
        call play(2,2,'in_progress',0,0);
        call hit(1,1,0,1,0);
        call hit(2,1,0,1,0);
        update enhancement_logs set request_id=md5('same')::uuid;
        -- 두 사람의 모의 통신 행에 같은 ID를 넣고, 재시도 행을 먼저 넣는다.
        call send_attempt(1,md5('same')::uuid,'enhance_equipment',2,900,1000);
        call send_attempt(1,md5('same')::uuid,'enhance_equipment',1,0,null);
        call send_attempt(2,md5('same')::uuid,'enhance_equipment',1,0,200);
        -- 실패 응답 후 재전송이 무응답이면 앞선 응답을 대신 쓰지 않는다.
        call send_attempt(2,md5('lost')::uuid,'enhance_final',2,300,null);
        call send_attempt(2,md5('lost')::uuid,'enhance_final',1,0,100);
        update network_logs set is_success=false where request_id=md5('lost')::uuid and attempt_index=1;
    `)
    const net=await query('26-network.sql')
    const normal=net.find(r=>r.request_type==='enhance_equipment')
    // 최초 발송부터 최종 응답까지 1000·200ms. 평균 600, P95 960, 시간 초과 경험 1/2.
    assert.deepEqual([normal.people,normal.runs,normal.requests,+normal.sends,normal.responses,
        +normal.mean_ms,normal.p95_ms,+normal.timeout_request_pct],[2,2,2,3,2,600,960,50])
    const attempts=(await query('26-probability.sql')).find(r=>r.result==='success')
    assert.deepEqual([attempts.attempts,attempts.linked_requests,+attempts.sends],[2,2,3])
    const lost=net.find(r=>r.request_type==='enhance_final')
    assert.deepEqual([lost.requests,+lost.sends,lost.responses,lost.mean_ms,lost.median_ms,lost.p95_ms],
        [1,2,0,null,null,null])

    // 경과 시간이 0이어도 시작은 관측됐다. 핵심 비율과 클리어 시간은 계산할 수 없다.
    const time=(await query('22-play.sql')).find(r=>r.phase==='all')
    assert.deepEqual([time.runs,time.median_minutes,time.core_pct],[2,0,null])
    const target=(await query('23-milestones.sql')).find(r=>r.level===5)
    assert.deepEqual([target.starters,target.reached_first,target.review_rate,target.clear_median_seconds,
        target.review_time],[2,0,true,null,null])
    assert.notEqual(target.reached_pct,null)
    assert.equal(+target.reached_pct,0)

    // 두 사람 모두 한 회차만 진행했다. 1회 이내는 0/2, 2·3회 이내는 0/0이다.
    const since='2026-01-01T00:00Z'
    const end='2026-01-01T02:05Z'
    const ending=await query('24-ending.sql',[since,end,end])
    assert.deepEqual(ending.map(r=>[r.n,r.base,r.cleared,r.cleared_by_n_pct===null]),
        [[1,2,0,false],[2,0,0,true],[3,0,0,true]])
    assert.equal(+ending[0].cleared_by_n_pct,0)
    assert.deepEqual([ending[0].mean_runs,ending[0].median_runs],[null,null])
    const [empty]=await query('27-stability.sql')
    assert.deepEqual([+empty.saves,empty.save_pct,empty.affected],[0,null,0])
    assert.notEqual(empty.error_pct,null)
    assert.equal(+empty.error_pct,0)
    // 마지막 전송이 먼저 도착해도 요청별 최종 순번을 쓴다. 두 요청 중 하나만 성공한다.
    await db.exec(`
        call send_attempt(1,md5('saved')::uuid,'update_play_state',2,900,1000);
        call send_attempt(1,md5('saved')::uuid,'update_play_state',1,0,null);
        call send_attempt(2,md5('failed')::uuid,'update_play_state',2,900,null);
        call send_attempt(2,md5('failed')::uuid,'update_play_state',1,0,null);
    `)
    const [saved]=await query('27-stability.sql')
    assert.deepEqual([+saved.saves,+saved.saved,+saved.save_pct],[2,1,50])

    // 마지막 활동이 각각 01:00·02:00이다. 테스트 종료를 지나도 관찰 상한은 02:05다.
    const back=async (at,limit)=>(await query('25-return.sql',[since,at,limit]))[0]
    const early=await back('2026-01-01T02:04:59.999Z',end)
    const exact=await back(end,end)
    const capped=await back('2026-01-02T02:00Z',end)
    assert.deepEqual([early.idle5,early.final_absent,exact.idle5,exact.final_absent],[1,null,2,2])
    assert.deepEqual([capped.idle5,capped.absent24,capped.final_absent],[2,0,2])
    const beforeDay=await back('2026-01-02T01:59:59.999Z',null)
    const day=await back('2026-01-02T02:00Z',null)
    assert.deepEqual([beforeDay.absent24,day.absent24,day.final_absent],[1,2,null])

    // 같은 회차에 다른 요청으로 시도 번호만 재사용하면 그 회차만 격리한다.
    await db.exec('call hit(1,1,1,2,0)')
    const totals=(await query('21-samples.sql')).filter(r=>r.scope==='total')
    assert.equal(totals.find(r=>r.sample==='invalid').runs,1)
    assert.equal(totals.find(r=>r.sample==='observed').runs,1)
    const remaining=(await query('26-network.sql')).find(r=>r.request_type==='enhance_equipment')
    assert.deepEqual([remaining.requests,+remaining.sends,+remaining.mean_ms],[1,1,200])
}
