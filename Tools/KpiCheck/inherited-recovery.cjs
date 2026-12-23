// ANA-12. 파괴 직전 단계 대신 새 장비의 계승 단계로 기존 행의 최초 도달을 독립 계산한다.
const assert=require('node:assert/strict')
const {sql}=require('./check.cjs')
module.exports=({exec,rows,request,save,level,reconnect,equip,enhance})=>{
    async function scenario(prior){
        await level(51,1000000)
        const equipment_id=(await save()).equipment_state.instance_id
        await request('store_equipment',{slot_index:0,equipment_id})
        await level(prior,1000000)
        await enhance('destroy')
        await reconnect()
        await enhance('success')
        await request('swap_equipment',{slot_index:0,equipment_id})
        for(const [slot,relic] of ['R08','R14','R17'].entries()) await equip(relic,slot,1)
        await exec("update game_runs set started_at=now()-interval '10 seconds'")
        const clock=ms=>request('update_play_state',{play_time:{elapsed_ms:ms,active_ms:ms}})
        await clock(2000)
        const again=await enhance('destroy')
        assert.equal(again.result.inherited_level,25)
        const read=()=>rows(`select destroyed_level,new_initial_level,elapsed_ms,recovery_attempts,
            recovery_gold_cost,repeated_destructions,recovery_50_ms,recovery_80_ms,recovery_100_ms
            from destruction_logs order by event_sequence`)
        const [a,b]=await read()
        assert.deepEqual([a.destroyed_level,b.destroyed_level,a.recovery_attempts,a.repeated_destructions,
            b.new_initial_level,b.elapsed_ms-a.elapsed_ms,b.recovery_50_ms],[prior,51,2,1,25,2000,0])
        const due=b.new_initial_level>=Math.floor(a.destroyed_level/2)
        const report=async(level)=>{
            const all=(await rows(sql('24-recovery.sql'))).filter(x=>x.scope==='all')
            assert.equal(all.length,3)
            for(const row of all){
                assert.equal(row.destructions,2)
                if(row.pct!==50) assert.equal(row.recovered,
                    [prior,51].filter(lv=>level>=Math.floor(lv*row.pct/100)).length)
            }
            return all.find(r=>r.pct===50)
        }
        const early=await report(b.new_initial_level)
        const gap=due && a.recovery_50_ms===null
        const counted=due && !gap
        assert.deepEqual([a.recovery_50_ms,early.recovered,+early.mean_seconds],
            counted?[2000,2,1]:[null,1,0])
        await reconnect()
        await clock(5000)
        const hit=await request('enhance_equipment',{equipment_id:(await save()).equipment_state.instance_id,
            buff_timer:null},{replay:true})
        assert.equal(hit.result.final_result,'great_success')
        assert(hit.result.level_after>=26)
        const late=await report(hit.result.level_after)
        const after=await read()
        assert.deepEqual(after.map(d=>d.recovery_50_ms),[counted?2000:5000,0])
        const measure=r=>[r.recovered,+r.mean_seconds,+r.mean_attempts,+r.mean_gold]
        const inherited=[2,1,a.recovery_attempts/2,a.recovery_gold_cost/2]
        const later=[2,2.5,1.5,(a.recovery_gold_cost+hit.result.actual_cost)/2]
        assert.deepEqual(measure(early),counted?inherited:[1,0,0,0])
        assert.deepEqual(measure(late),counted?inherited:later)
        // 새 행의 즉시 도달은 0초·0회·0G다. 앞 행의 도달 시점만 바꾼 비교값을 별도로 표시한다.
        console.log(gap?'GAP open':'matched',prior,{early:measure(early),late:measure(late),
            expectedEarly:due?inherited:[1,0,0,0],expectedLate:due?inherited:later})
    }
    return [
        function inheritedHit(){return scenario(51)},
        function inheritedBelow(){return scenario(52)}
    ]
}
