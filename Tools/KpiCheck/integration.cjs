// 로컬 메모리 전용. 진행 상태·시각·상점·난수를 고정하고 RPC가 남긴 행을 읽는다.
const { PGlite } = require('@electric-sql/pglite')
const { randomUUID } = require('node:crypto')
const assert = require('node:assert/strict')
const { readdirSync } = require('node:fs')
const { sql, read, reports } = require('./check.cjs')
const db = new PGlite()
const rows = async (q, p=[]) => (await db.query(q,p)).rows
const first = async (q, p) => (await rows(q,p))[0]
const tested = new Set()
function report(file, p) {
    tested.add(file)
    return rows(sql(file),p)
}
const session = "(auth.jwt()->>'session_id')::uuid"
const execution_id = randomUUID()
async function callRpc(name, payload, req=randomUUID(), state={}) {
    const { response } = await first(`select public.${name}($1,$2,${session},$3,$4) as response`,
        [req,state.run_id??null,state.save_version??null,JSON.stringify(payload)])
    return response
}
async function rpc(name, payload, req, state) {
    const response=await callRpc(name,payload,req,state)
    assert(response.success,name+' '+response.error_code)
    return response
}
async function start(minutesAgo) {
    await rpc('start_game',{execution_id})
    const state = await first('select run_id from game_saves')
    await rows("update game_runs set started_at=now()-$1*interval '1 minute' where run_id=$2",[minutesAgo,state.run_id])
    return state
}
async function save(state,seconds,active,req) {
    await rpc('update_play_state',{play_time:{elapsed_ms:seconds*1000,active_ms:active*1000}},req,state)
}
async function hit(level, destroy=false) {
    const equipment_id=randomUUID()
    const equipment={instance_id:equipment_id,current_level:level,highest_level:level,
        equipment_id:'EQ-'+String(1+Math.floor(level/5)).padStart(3,'0')}
    const state=await first(`update game_saves set current_level=$1,highest_level=greatest(highest_level,$1),
        equipment_state=equipment_state||$2::jsonb, destruction_buffs=case when $1=48 then
            jsonb_path_query_array(destruction_buffs,'$[*] ? (@.buff_id == "B05")') else '[]'::jsonb end,current_combo=0,
        play_state=play_state||jsonb_build_object('paused_equipment_id',$3::uuid)
        returning run_id,save_version`,[level,JSON.stringify(equipment),level===99?equipment_id:null])
    // 다음 난수가 일반 성공 구간 또는 최종 파괴 구간에 들어가는 시드를 사용한다.
    const seed=await first(`select n from generate_series(1,1000) n
        where (select random() from setseed(n/1000.0)) between $1 and $2 limit 1`,destroy?[.96,.99]:[.18,.22])
    await rows('select setseed($1)',[seed.n/1000])
    const name=level===99?'enhance_final':'enhance_equipment'
    const payload={equipment_id,buff_timer:null}
    if(level===99) payload.attempt_id=randomUUID()
    const id=randomUUID()
    const response=await rpc(name,payload,id,state)
    assert.equal(response.result.final_result,destroy?'destroy':'success')
    assert.deepEqual(await rpc(name,payload,id,state),response)
    return id
}
async function client(run_id,request,saveId,participation_sequence=0) {
    // 전송과 입력은 가상 표본이다. 같은 묶음을 재전송한다.
    const t=ms=>new Date(Date.UTC(2026,11,23)+ms).toISOString()
    const events=[]
    function push(event_type,request_id,data) {
        events.push({event_id:randomUUID(),event_sequence:events.length+1,event_type,run_id,
            occurred_at:t(0),elapsed_ms:0,active_ms:0,request_id,data})
    }
    push('mouse_enhance',request,{interval_ms:220})
    function send(id,request_type,attempt_index,sent,received) {
        push('network_request',id,{request_type,attempt_index,retry_count:attempt_index-1,
            sent_at:t(sent),received_at:received===null?null:t(received),
            is_success:received!==null,is_timeout:received===null})
    }
    send(request,'enhance_equipment',1,0,null)
    send(request,'enhance_equipment',2,1900,2000)
    send(saveId,'update_play_state',1,3000,3100)
    for(const status of ['saved','duplicate']) {
        const {result}=await rpc('submit_events',{participation_sequence,events})
        assert.deepEqual(result.events.map(e=>e.status),events.map(()=>status))
    }
}
async function gameOver() {
    await db.exec(`update game_saves set current_gold=0,current_ether=0,current_level=0,
        equipment_state=equipment_state||'{"current_level":0}'`)
    await rpc('load_game',{execution_id,mode:'sync'})
}
async function reconnect(period) {
    const next=randomUUID()
    const check={mode:'check',execution_id:next}
    const resume={mode:'resume',execution_id:next}
    const checkId=randomUUID()
    const resumeId=randomUUID()
    const checked=await rpc('load_game',check,checkId)
    // 같은 ID로 확인을 재개로 바꾸면 거절해야 한다. 아직 정상 재개는 없다.
    const conflict=await callRpc('load_game',resume,checkId)
    assert.deepEqual([conflict.success,conflict.error_code],[false,'REQUEST_CONFLICT'])
    const sample=async ()=>(await report('21-samples.sql')).find(r=>r.scope==='total' && r.sample==='observed')
    const before=await sample()
    assert.deepEqual([before.runs,+before.resumes,+before.interruptions],[2,0,1])
    const resumed=await rpc('load_game',resume,resumeId)
    const once=await sample()
    assert.deepEqual([once.people,once.runs,+once.resumes,+once.interruptions],[1,2,1,1])
    // 재개 후 늦게 도착한 확인과 재개 재전송은 기존 응답만 반환한다.
    assert.deepEqual(await rpc('load_game',check,checkId),checked)
    assert.deepEqual(await rpc('load_game',resume,resumeId),resumed)
    assert.deepEqual(await sample(),once)
    const [stop]=await report('25-return.sql',period)
    assert.deepEqual([stop.estimated30,stop.stopped30,stop.base30,stop.pending30,stop.stopped_pct],
        [1,0,0,0,null])
    const recovery=(await report('24-recovery.sql')).find(r=>r.scope==='all' && r.pct===100)
    assert.deepEqual([recovery.destructions,recovery.interrupted,recovery.retried],[1,1,0])
}
async function play() {
    const {since,until}=await first("select now()-interval '1 hour' as since,now()+interval '5 minutes' as until")
    const period=[since,until,until]
    const a=await start(40)
    const req=await hit(0)
    const saveId=randomUUID()
    await save(a,600,300,saveId)
    await client(a.run_id,req,saveId)
    await gameOver()
    assert.equal((await first('select status from game_runs')).status,'game_over')
    // 한 거래 안에서 두 회차를 재현하므로 첫 회차의 종료 시각을 앞당긴다.
    await rows("update game_runs set ended_at=now()-interval '30 minutes' where run_id=$1",[a.run_id])
    const b=await start(20)
    await db.exec('update game_saves set current_gold=100000')
    await save(b,60,30)
    await hit(99,true)
    // 재접속으로 감지한 중단은 확정 30초 분모에 넣지 않는다. 복구 시험은 재접속 이전부터 계속한다.
    await db.exec('savepoint reconnect')
    await rpc('load_game',{mode:'resume',execution_id:randomUUID()})
    const [direct]=await report('25-return.sql',period)
    assert.deepEqual([direct.estimated30,direct.stopped30,direct.base30,direct.pending30],[1,0,0,0])
    await db.exec('rollback to reconnect')
    await reconnect(period)
    await db.exec('rollback to reconnect; release reconnect')
    const [restored]=await report('25-return.sql',period)
    assert.deepEqual([restored.estimated30,restored.stopped30,restored.base30],[0,0,1])
    assert.notEqual(restored.stopped_pct,null)
    assert.equal(+restored.stopped_pct,0)
    await save(b,70,40)
    await hit(48)
    await save(b,90,50)
    await hit(78)
    await save(b,1200,780)
    await hit(99)
    const samples=await report('21-samples.sql')
    const total=samples.find(r=>r.scope==='total' && r.sample==='observed')
    assert.deepEqual([total?.people,total?.runs],[1,2])
    const time=(await report('22-play.sql')).find(r=>r.reason==='completed' && r.phase==='all')
    assert.deepEqual([+time.mean_minutes,+time.mean_active_minutes,+time.core_pct],[15,9,60])
    const top=(await report('23-milestones.sql')).find(r=>r.level===100)
    assert.deepEqual([top.reached_runs,top.marked_runs,top.mismatched_runs,top.clear_median_seconds],[1,1,0,1200])
    const recovery=(await report('24-recovery.sql')).filter(r=>r.scope==='all').sort((a,b)=>a.pct-b.pct)
    // +99 파괴 후 49,79,100 도달. 비용은 +48에서 970, +78에서 16929, 최종 0.
    assert.deepEqual(recovery.map(r=>[r.pct,+r.mean_seconds,+r.mean_attempts,+r.mean_gold]),
        [[50,10,1,970],[80,30,2,17899],[100,1140,3,17899]])
    const ending=await report('24-ending.sql',period)
    assert.deepEqual(ending.map(r=>[r.n,r.base,r.cleared]),[[1,1,0],[2,1,1],[3,1,1]])
    const [back]=await report('25-return.sql',period)
    assert.deepEqual([back.restarted,back.broken99,back.retries99,back.recovered99,back.final_absent],[1,1,1,1,1])
    const prob=(await report('26-probability.sql')).filter(r=>r.result==='destroy')
    const f=prob.find(r=>r.is_final)
    assert.deepEqual([f.attempts,+f.expected,f.actual,f.after_protection],[2,0.4,1,1])
    const linked=prob.find(r=>r.linked_requests===1)
    assert.deepEqual([+linked.sends,linked.input_samples,+linked.mean_input_ms],[2,1,220])
    const [net]=await report('26-network.sql')
    assert.deepEqual([net.requests,+net.sends,+net.mean_ms,+net.timeout_send_pct],[1,2,2000,50])
    const [money]=await report('27-economy.sql')
    assert.deepEqual([+money.gained,+money.spent],[2000,17909])
    const [actions]=await report('27-actions.sql')
    assert.deepEqual([actions.first_runs,+actions.inputs,actions.conversion_pct],[1,1,null])
    // 고정 시드의 B05 8회, B08 9회, B01 22회. B02는 시간형이다. +48에서 B05만 남겼다.
    assert.deepEqual([+actions.acquisitions,+actions.uses,actions.measured_buffs,+actions.granted_uses,
        +actions.consumed_uses,+actions.buff_event_pct],[4,1,3,39,1,25])
    assert(Math.abs(+actions.buff_quantity_pct-100/39)<1e-8)
    const [book]=await report('27-codex.sql',[null])
    assert.equal(book.mean_collection_pct,null)
    const [saves]=await report('27-stability.sql')
    assert.deepEqual([+saves.saves,+saves.save_pct],[1,100])
    await rows('delete from destruction_logs where run_id=$1',[b.run_id])
    const incomplete=await report('24-ending.sql',period)
    assert.equal(incomplete[0].excluded,1)
    await rows('delete from enhancement_logs where run_id=$1',[a.run_id])
    assert.equal((await report('21-samples.sql')).find(r=>r.sample==='partial' && r.scope==='total').runs,2)
}
async function trade() {
    const state=await start(10)
    await db.exec("update game_saves set current_ether=200")
    await rpc('submit_events',{participation_sequence:0,events:[{event_id:randomUUID(),event_sequence:1,
        event_type:'shop_open',run_id:state.run_id,occurred_at:new Date().toISOString(),
        elapsed_ms:0,active_ms:0,data:{ether:200}}]})
    // 상품만 고정해 S01을 만들고 30초 뒤 첫 슬롯을 교체한다.
    const ids=['R01','R06','R07','R02','R03','R04']
    for(const [i,relic_id] of ids.entries()) {
        if(i===2) await save(state,10,5)
        if(i===5) await save(state,40,20)
        const slot={slot_index:0,relic_id,is_purchased:false,is_locked:false,is_new_slot:true}
        const before=await first(`update game_saves set shop_state=jsonb_set(jsonb_set(jsonb_set(shop_state,
            '{products,1,relic_id}','"R19"'),'{products,2,relic_id}','"R20"'),'{products,0}',$1::jsonb)
            returning run_id,save_version,shop_state->'shop_version' as shop_version`,[JSON.stringify(slot)])
        await rpc('purchase_relic',{slot_index:0,relic_id,shop_version:before.shop_version,
            replace_relic_slot:i===5?0:null},randomUUID(),before)
    }
    const [a]=await report('27-actions.sql')
    assert.deepEqual([a.visits,+a.purchases,+a.removals,+a.conversion_pct,a.activations,a.measured,+a.mean_seconds],
        [1,6,1,100,1,1,30])
    const [c]=await report('27-codex.sql',[null])
    assert.equal(+c.registrations,8) // 최초 장비, 유물 6종, S01
    await db.exec("update game_saves set relic_state='[]'")
    for(let slot_index=0;slot_index<3;slot_index++) {
        const before=await first(`update game_saves set current_level=20,highest_level=20,
            equipment_state=equipment_state||'{"current_level":20,"highest_level":20,"equipment_id":"EQ-005"}'
            returning run_id,save_version,equipment_state->>'instance_id' as id`)
        await rpc('store_equipment',{slot_index,equipment_id:before.id},randomUUID(),before)
    }
    const before=await first(`select run_id,save_version,jsonb_path_query_array(inventory_state,'$[*].instance_id') as ids
        from game_saves`)
    await rpc('sell_equipment_batch',{equipment_ids:before.ids},randomUUID(),before)
    const [m]=await report('27-economy.sql')
    assert.deepEqual([m.items,m.batch_items,m.roi_items,m.roi_pct,m.by_change.sale.gained],[3,3,0,null,4500])
}
async function main() {
    const startTime=performance.now()
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    const dir='supabase/migrations/'
    const files=readdirSync(dir).filter(f=>f.endsWith('.sql')).sort()
    for(const file of files) await db.exec(read(dir+file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    await db.exec(`update player_progress set tutorial_state='{"completed":["T01"]}'`)
    await db.exec('begin')
    await require('./participation.cjs')({db,first,rows,rpc,callRpc,start,hit,save,client,gameOver,report})
    await db.exec('rollback')
    console.log('participation RPC OK')
    await db.exec("update analytics_preferences set participation_status='accepted',selected_at=now(),notice_version='2026-12-23'")
    await db.exec('begin')
    await play()
    await db.exec('rollback')
    await db.exec('begin')
    await trade()
    await db.exec('rollback')
    assert.deepEqual([...tested].sort(),reports.sort())
    const ms=performance.now()-startTime
    console.log(tested.size,'RPC reports OK',Math.round(ms),'ms')
    assert(ms<60000)
}
main().catch(e=>{
    console.error(e.message,e.where??'',e.position??'',e.stack?.split('\n').filter(l=>l.includes('integration.cjs')))
    process.exitCode=1
}).finally(()=>db.close())
