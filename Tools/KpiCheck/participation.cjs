const assert=require('node:assert/strict')
const {randomUUID}=require('node:crypto')

// 한 거래 안에서 같은 계정으로 네 회차를 실행한다. 필수 저장과 선택 로그를 각각 확인한다.
module.exports=async ({db,first,rows,rpc,callRpc,start,hit,save,client,gameOver,report})=>{
    async function consent(status,sequence) {
        const {result}=await rpc('update_analytics_participation',{status,sequence,notice_version:'2026-12-23'})
        assert.equal(result.participation_status,status)
    }
    const rejected=async payload=>{
        const response=await callRpc('submit_events',payload)
        assert.deepEqual([response.success,response.error_code],[false,'ACCESS_DENIED'])
    }
    await consent('accepted',1)
    const a=await start(0)
    const request=await hit(0)
    const saveId=randomUUID()
    await save(a,0,0,saveId)
    await client(a.run_id,request,saveId,1)
    await gameOver()
    const totals=async ()=>(await report('21-samples.sql')).filter(r=>r.scope==='total')
    const original=await totals()
    const late={participation_sequence:1,events:[{event_id:randomUUID(),event_type:'mouse_enhance',
        event_sequence:5,run_id:a.run_id,elapsed_ms:0,active_ms:0,occurred_at:new Date().toISOString(),
        data:{interval_ms:300}}]}

    await consent('declined',2)
    await rejected(late)
    const hidden=await start(0)
    await hit(0)
    await gameOver()
    // 철회 전 회차는 유지한다. 철회 중 강화는 필수 통계에만 들어간다.
    const counts=await first(`select status,run_statistics->>'attempt_count' as hits
        from game_runs where run_id=$1`,[hidden.run_id])
    assert.deepEqual(counts,{status:'game_over',hits:'1'})
    assert.deepEqual(await totals(),original)

    await consent('accepted',3)
    await rejected(late)
    const partial=await start(0)
    await consent('declined',4)
    await hit(0)
    await consent('accepted',5)
    await gameOver()
    const d=await start(0)
    await hit(0)
    await gameOver()

    // RPC가 끝난 뒤 집계용 가상 버전 이름만 분리한다. 활성 규칙표는 그대로 둔다.
    await db.exec("insert into balance_versions(balance_version_id,change_reason) values ('qa-return','fixture')")
    await rows("update game_runs set balance_version_id='qa-return' where run_id in ($1,$2)",[partial.run_id,d.run_id])
    const samples=await report('21-samples.sql')
    const summary=samples.filter(r=>r.scope==='total')
    assert.equal(summary.length,2)
    assert.equal(summary.find(r=>r.sample==='observed').runs,2)
    assert.equal(summary.find(r=>r.sample==='partial').runs,1)
    assert.equal(samples.find(r=>r.status && r.sample==='partial').cohort.balance,'qa-return')
    assert.equal(samples.find(r=>r.is_first).cohort.balance,'0.1.0')
    assert.deepEqual(await first(`select count(*) as runs,count(distinct started_at) as starts,
        count(distinct player_id) as people from game_runs`),{runs:4,starts:1,people:1})

    const byVersion=async file=>{
        const result=await report(file)
        assert.equal(result.length,2)
        return ['0.1.0','qa-return'].map(v=>result.find(r=>r.cohort.balance===v))
    }
    // 네 번의 확정 강화 중 A와 D만 관측했다. 모의 전송은 A의 요청 1건·발송 2건이다.
    const attempts=(await report('26-probability.sql')).filter(r=>r.result==='success')
    assert.equal(attempts.length,2)
    const linked=attempts.find(r=>r.cohort.balance==='0.1.0')
    const unlinked=attempts.find(r=>r.cohort.balance==='qa-return')
    assert.deepEqual([linked.attempts,linked.linked_requests,+linked.sends],[1,1,2])
    assert.deepEqual([unlinked.attempts,unlinked.linked_requests,unlinked.sends],[1,0,null])
    const net=await report('26-network.sql')
    assert.equal(net.length,1)
    assert.deepEqual([net[0].cohort.balance,net[0].requests,+net[0].sends,+net[0].mean_ms],
        ['0.1.0',1,2,2000])
    const money=await byVersion('27-economy.sql')
    assert.deepEqual(money.map(r=>[r.people,r.runs,+r.spent]),[[1,1,10],[1,1,10]])
    const [before,after]=await byVersion('27-stability.sql')
    assert.deepEqual([+before.saves,+before.save_pct,+after.saves,after.save_pct],[1,100,0,null])
    assert.notEqual(after.error_pct,null)
    assert.equal(+after.error_pct,0)
    const activity=await byVersion('27-actions.sql')
    assert.deepEqual(activity.map(r=>[r.first_runs,+r.inputs,r.blocked_pct===null]),[[1,1,false],[0,0,true]])
}
