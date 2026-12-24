// remaining.cjs 전용. 화면에 보낸 미리보기와 실제 판정, +99 정지와 최종 요청을 공개 RPC로 대조한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=({exec,rows,one,request,save,snapshot,level,reconnect,login,equip,pause,draw,lost})=>{
    const plan=timed=>one("select _enhance_plan(auth.uid(),$1)->'probabilities'",[timed])
    // 응답의 미리보기 두 벌이 저장 상태로 다시 계산한 판정 입력과 같은지 본다.
    async function match(state,timed){
        const preview=state.enhance.preview
        const now=await plan(true)
        assert.deepEqual([preview.probabilities,preview.steps],[now.final,now.steps])
        const without=timed?await plan(false):null
        assert.deepEqual(preview.without_timed,without&&{probabilities:without.final,steps:without.steps})
        return preview
    }
    async function timerMove(){
        await level(30,100000000)
        await equip('R15',0,1)
        await equip('R04',1,1)
        const instance_id=id()
        await rows('update game_saves set destruction_buffs=$1::jsonb',[JSON.stringify([
            {buff_id:'B02',level:1,instance_id,duration_ms:5000,elapsed_ms:1000,acquired_order:1}])])
        const {play_state:{execution_id},equipment_state:{instance_id:equipment_id}}=await save()
        const load=async mode=>(await request('load_game',{mode,execution_id},{load:true})).state_changes
        const move=async(from_slot,to_slot)=>
            (await request('move_relic',{from_slot,to_slot},{replay:true})).state_changes
        const sample=elapsed_ms=>({instance_id,elapsed_ms})

        const before=await match(await load('sync'),true)
        // R04가 R15 옆에서 벗어나면 대성공 확률이 내려간다.
        const moved=await match(await move(1,3),true)
        const rates=[moved.probabilities,moved.without_timed.probabilities]
        assert(rates[0].great_success<before.probabilities.great_success)
        assert(rates[1].great_success<before.without_timed.probabilities.great_success)
        assert(rates[0].great_success>rates[1].great_success)
        await request('update_play_state',{buff_timer:sample(3000)})
        assert.deepEqual(await match(await load('resume'),true),moved)

        // 같은 난수라도 만료 1ms 전에는 대성공, 만료 시점에는 일반 성공이어야 한다.
        for(const [i,elapsed,result] of [[0,4999,'great_success'],[1,5000,'success']]){
            await exec('savepoint timer_edge')
            await draw(rates[1].great_success,rates[0].great_success)
            const hit=await request('enhance_equipment',{equipment_id,buff_timer:sample(elapsed)},{replay:true})
            assert.equal(hit.result.initial_result,result)
            assert.deepEqual(await one('select final_probabilities from enhancement_logs'),rates[i])
            assert.equal((await save()).destruction_buffs.length,1-i)
            await match(hit.state_changes,i===0)
            await exec('rollback to timer_edge; release timer_edge')
        }

        // 새 실행은 파괴 버프를 지운다. 만료 때 화면이 바꿔 보일 값과 같아야 한다.
        const fresh=await match(await reconnect(),false)
        assert.deepEqual([fresh.probabilities,fresh.steps],[rates[1],moved.without_timed.steps])
        const state=await save()
        const late=await request('enhance_equipment',{equipment_id,buff_timer:sample(5000)},{success:false})
        assert.equal(late.error_code,'INVALID_REQUEST')
        assert.deepEqual(await save(),state)
        const back=await match(await move(3,1),false)
        assert.deepEqual(back.probabilities,before.without_timed.probabilities)
        await draw(.5,.6)
        await request('enhance_equipment',{equipment_id,buff_timer:null},{replay:true})
        assert.deepEqual(await one('select final_probabilities from enhancement_logs'),back.probabilities)
    }
    async function finalOnce(){
        const target=(target_level,is_enabled)=>request('update_target_level',{target_level,is_enabled},{replay:true})
        await target(15,true)
        await pause()
        const {play_state:{paused_equipment_id:eq}}=await save()
        const held=state=>assert.deepEqual([state.enhance.paused_equipment_id,state.enhance.preview.is_final],[eq,true])
        const off=(await target(null,false)).state_changes
        held(off)
        assert.deepEqual([off.enhance.target_level,off.enhance.target_enabled],[null,false])
        // 홀드 취소는 요청을 보내지 않는다. 재접속 뒤에도 같은 검에서 멈춰 있고 일반 강화는 거절된다.
        const resumed=await reconnect()
        held(resumed)
        assert.equal(resumed.enhance.target_enabled,false)
        const ready=await save()
        const denied=await request('enhance_equipment',{equipment_id:eq,buff_timer:null},{success:false})
        assert.equal(denied.error_code,'INVALID_GAME_STATE')
        assert.deepEqual(await save(),ready)
        const finals=()=>one('select count(*)::int from enhancement_logs where is_final')
        assert.equal(await finals(),0)

        // 방어한 홀드와 새 홀드는 각자 한 번만 확정된다.
        await equip('R11',0,4)
        const attempts=[]
        for(const [range,after] of [[[.96,.99],99],[[.18,.22],100]]){
            const attempt_id=id()
            attempts.push(attempt_id)
            await draw(...range)
            const retry=await lost('enhance_final',{equipment_id:eq,attempt_id,buff_timer:null})
            assert.equal((await save()).current_level,after)
            assert.equal(await finals(),attempts.length)
            // 클리어한 회차는 이어하기 대상이 아니므로 다시 로그인만 한다.
            if(after===99) held(await reconnect())
            else await login()
            await retry()
            assert.equal(await finals(),attempts.length)
        }
        const done=await rows(`select response_data#>>'{result,attempt_id}' as attempt from processed_requests
            where request_type='enhance_final'`)
        assert.deepEqual(done.map(r=>r.attempt).sort(),attempts.sort())
        assert.equal(await one('select total_clears from player_statistics'),1)
        const closed=await snapshot()
        const again=await request('enhance_final',{equipment_id:eq,attempt_id:id(),buff_timer:null},{success:false})
        assert.equal(again.error_code,'INVALID_GAME_STATE')
        assert.deepEqual((await snapshot()).game_saves,closed.game_saves)
    }
    async function releasedPause(){
        for(let slot_index=0;slot_index<5;slot_index++){
            await level(10,1000)
            await request('store_equipment',{slot_index,equipment_id:(await save()).equipment_state.instance_id})
        }
        await level(97,100000000)
        await request('update_target_level',{target_level:null,is_enabled:false})
        const before=await save()
        const equipment_id=before.equipment_state.instance_id
        const {great_success}=(await plan(true)).final
        await draw(great_success*.2,great_success*.8)
        const hit=await request('enhance_equipment',{equipment_id,buff_timer:null},{replay:true})
        assert.deepEqual([hit.result.initial_result,hit.result.level_after,hit.result.auto_action.type],['great_success',99,'paused'])
        const after=await save()
        assert.deepEqual([after.equipment_state.instance_id,after.play_state.paused_equipment_id],[equipment_id,equipment_id])
        assert.deepEqual(after.inventory_state,before.inventory_state)
        assert.equal(await one('select count(*)::int from sale_logs'),0)
    }
    return [timerMove,finalOnce,releasedPause]
}
