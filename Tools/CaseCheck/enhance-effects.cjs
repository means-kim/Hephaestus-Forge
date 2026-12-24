// ENH-08. 획득 순서와 적용 순서를 반대로 두고 공개 RPC 재전송 뒤의 잔량을 검사한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=({rows,one,save,level,equip,enhance,request,reconnect,login,draw,pause})=>{
    async function setFinal(){
        await level(99,1000000)
        await rows("update game_saves set play_state=play_state||jsonb_build_object('paused_equipment_id',equipment_state->'instance_id')")
    }
    async function checkOrder(final){
        if(final) await setFinal()
        else await level(60,1000000)
        const equipment=(await save()).equipment_state.instance_id
        const pending=[]
        if(final){
            await equip('R11',0,4)
            const rules=await rows(`select rule_data from balance_rules join game_runs using(balance_version_id)
                where system_type='synergy' and content_id='synergy_effects'
                and rule_data->>'pending_effect_id' in ('SB01','SB02','SB03','SB04')
                order by rule_data->>'pending_effect_id'`)
            for(const {rule_data:r} of rules){
                const bound=r.pending_effect_id==='SB04'
                pending.push({effect_id:r.pending_effect_id,source_synergy_id:r.synergy_id,
                    effect_type:r.effect_type,value:r.value,remaining_uses:1,acquired_order:pending.length+1,
                    owner_type:bound?'equipment':'player',equipment_instance_id:bound?equipment:null,
                    granted_at:new Date().toISOString()})
            }
            assert.deepEqual(pending.map(p=>p.effect_id),['SB01','SB02','SB03','SB04'])
        }
        const order=final?['B01','B03']:['B03','B01']
        const buffs=order.slice().reverse().map((buff_id,i)=>({buff_id,instance_id:id(),level:1,
            granted_uses:5,remaining_uses:5,elapsed_ms:0,acquired_order:pending.length+i+1,
            granted_at:new Date().toISOString()}))
        await rows(`update game_saves set destruction_buffs=$1,pending_effects=$2,
            play_state=play_state||$3::jsonb`,[JSON.stringify(buffs),JSON.stringify(pending),
            JSON.stringify({effect_order:pending.length+2})])
        const active=()=>one("select _synergy_active(auth.uid())->'pending'")
        assert.deepEqual(await active(),pending)
        const before=await save()
        const used=buffs.map(b=>b.instance_id).reverse()
        await one('select setseed(0.625)')
        const nextRoll=await one('select random()')
        await one('select setseed(0.625)')
        await one('select _enhance_preview(auth.uid())')
        assert.deepEqual(await one("select _enhance_plan(auth.uid(),true)#>'{probabilities,used_buff_ids}'"),used)
        assert.equal(await one('select random()'),nextRoll)
        assert.deepEqual(await save(),before)
        const hit=await enhance(final?'destroy':'success',final)
        if(final) assert.equal(hit.result.protection.source_id,'R11')
        const after=await save()
        assert.equal(after.save_version,before.save_version+1)
        assert.deepEqual(after.pending_effects,pending)
        assert.deepEqual(await active(),pending)
        assert.deepEqual(after.destruction_buffs.map(b=>[b.instance_id,b.remaining_uses]),
            buffs.map(b=>[b.instance_id,4]))
        assert.deepEqual(await one("select triggered_effects->'buffs' from enhancement_logs"),used)
        if(final){
            const stats=()=>one('select run_statistics from game_runs')
            const s=await stats()
            assert.deepEqual([s.final_attempt_count,s.protection_count,s.final_destruction_count??0],[1,1,0])
            await request('load_game',{mode:'resume',execution_id:after.play_state.execution_id},{load:true,replay:true})
            assert.deepEqual((await save()).destruction_buffs,after.destruction_buffs)
            assert.deepEqual(await active(),pending)
            await reconnect()
            const restored=await save()
            assert.equal(restored.equipment_state.instance_id,equipment)
            assert.deepEqual(restored.destruction_buffs,[])
            assert.deepEqual(await active(),pending)
            assert.deepEqual(await stats(),s)
        }
    }
    async function normalBuffOrder(){await checkOrder(false)}
    async function finalBuffOrder(){await checkOrder(true)}
    // ENH-04·BUF-09. 보관 장비만 바꾸는 동안 활성 장비의 귀속 효과와 콤보를 유지한다.
    async function storageEffects(paused){
        const stored=[]
        for(let slot_index=0;slot_index<2;slot_index++){
            await level(15,1000)
            const equipment_id=(await save()).equipment_state.instance_id
            await request('store_equipment',{equipment_id,slot_index})
            stored.push(equipment_id)
        }
        if(paused) await pause()
        else await level(20,1000)
        const active=(await save()).equipment_state.instance_id
        const bound={instance_id:id(),equipment_instance_id:active,acquired_order:1,level:1,
            ...(paused?{buff_id:'B04'}:{buff_id:'B07',target_level:64})}
        await rows('update game_saves set current_combo=4,destruction_buffs=$1',[JSON.stringify([bound])])
        async function verify(){
            const g=await save()
            assert.equal(g.equipment_state.instance_id,active)
            assert.equal(g.current_combo,4)
            assert.equal(g.play_state.paused_equipment_id??null,paused?active:null)
            assert.deepEqual(g.destruction_buffs,[bound])
        }
        await verify()
        const moved=await request('move_storage_slot',{from_slot:0,to_slot:1,
            source_equipment_id:stored[0],target_equipment_id:stored[1]},{replay:true})
        assert.deepEqual(moved.state_changes.storage.slice(0,2).map(x=>x.instance_id),[stored[1],stored[0]])
        await verify()
        await request('sell_equipment',{equipment_id:stored[0]},{replay:true})
        assert.deepEqual((await save()).inventory_state.map(x=>x.instance_id),[stored[1]])
        await verify()
    }
    async function pausedSlots(){await storageEffects(true)}
    async function boundSlots(){await storageEffects(false)}

    // BUF-19. 주기 저장 직후 역행·다른 인스턴스를 거절하고 동일 시각의 입력은 한 번만 처리한다.
    async function timerOrder(final){
        if(final){
            await setFinal()
            await equip('R11',0,4)
        }else await level(60,1000000)
        const instance_id=id()
        const timer=elapsed_ms=>({instance_id,elapsed_ms})
        const buff={...timer(0),buff_id:'B02',level:1,acquired_order:1,duration_ms:5000}
        await rows('update game_saves set destruction_buffs=$1',[JSON.stringify([buff])])
        const tick=elapsed_ms=>request('update_play_state',{buff_timer:timer(elapsed_ms)})
        await tick(4999)
        const before=await save()
        const name=final?'enhance_final':'enhance_equipment'
        const payload={equipment_id:before.equipment_state.instance_id,...(final?{attempt_id:id()}:{})}
        for(const buff_timer of [timer(4998),{...timer(4999),instance_id:id()}]){
            const denied=await request(name,{...payload,buff_timer},{success:false})
            assert.equal(denied.error_code,'INVALID_REQUEST')
            assert.deepEqual(await save(),before)
        }
        if(final) await draw(.96,.99)
        else await draw(.2,.21)
        await request(name,{...payload,buff_timer:timer(4999)},{replay:true})
        const after=await save()
        assert.equal(after.save_version,before.save_version+1)
        assert.deepEqual(after.destruction_buffs,[{...buff,elapsed_ms:4999}])
        const claims=()=>one("select current_setting('request.jwt.claims')")
        const old=await claims()
        await login()
        const current=await claims()
        const use=value=>one("select set_config('request.jwt.claims',$1,true)",[value])
        await use(old)
        const late=await request('update_play_state',{buff_timer:timer(5000)},{success:false})
        assert.equal(late.error_code,'SESSION_REPLACED')
        assert.deepEqual(await save(),after)
        await use(current)
        await tick(5000)
        // game-flow ADR. 주기 저장은 1ms를 남기고 다음 강화가 만료를 확정한다.
        assert.deepEqual((await save()).destruction_buffs,[{...buff,elapsed_ms:4999}])
        if(final) await draw(.96,.99)
        else await draw(.2,.21)
        await request(name,{...payload,...(final?{attempt_id:id()}:{}),buff_timer:timer(5000)},{replay:true})
        assert.deepEqual((await save()).destruction_buffs,[])
        await tick(4999)
        assert.deepEqual((await save()).destruction_buffs,[])
    }
    async function normalTimerOrder(){await timerOrder(false)}
    async function finalTimerOrder(){await timerOrder(true)}

    // BUF-28. 유료 2회까지 쌓인 R12에 무료 강화가 세 번째 지불로 잡히지 않아야 한다.
    async function freeProgress(){
        await level(10,10000)
        await equip('R12',0,4)
        const progress=async()=>{
            const r=(await save()).relic_state.find(x=>x.relic_id==='R12')
            assert.deepEqual([r.trigger_progress,r.free_stock],[2,0])
        }
        await enhance('success')
        await enhance('success')
        await progress()
        await equip('R08',1,1)
        await rows(`update game_saves set current_gold=0,pending_effects=
            '[{"effect_id":"SB02","source_synergy_id":"S03","owner_type":"player","remaining_uses":1,"acquired_order":1}]'`)
        for(const source of ['SB02','R08']){
            const equipment_id=(await save()).equipment_state.instance_id
            await draw(.001,.01)
            const {result:r}=await request('enhance_equipment',{equipment_id,buff_timer:null},{replay:true})
            assert.deepEqual([r.initial_result,r.free_source,r.actual_cost,r.refund_gold],['great_success',source,0,0])
            await progress()
        }
        await reconnect()
        await progress()
    }

    // FLW-09·25. 만석 자동 판매 직전 기록과 같은 회차의 최종 파괴를 재전송 뒤 대조한다.
    async function autoSaleThenBreak(){
        for(let slot_index=0;slot_index<5;slot_index++){
            await level(10,10000)
            await request('store_equipment',{slot_index,equipment_id:(await save()).equipment_state.instance_id})
        }
        await level(20,1000000)
        await request('update_target_level',{target_level:21,is_enabled:true})
        await rows('update game_saves set current_combo=4')
        const hit=await enhance('success')
        assert.equal(hit.result.auto_action.type,'sold')
        const stats=()=>one('select run_statistics from game_runs')
        const totals=()=>one('select jsonb_build_array(highest_level,max_combo,total_attempts,total_destructions) from player_statistics')
        assert.deepEqual(await totals(),[21,5,1,0])
        assert.deepEqual([(await stats()).max_combo,(await save()).current_combo,(await save()).highest_level],[5,0,21])
        await setFinal()
        await equip('R08',0,1)
        await equip('R14',1,4)
        await equip('R17',2,8)
        const {result:r}=await enhance('destroy',true)
        assert.equal(r.inherited_level,49)
        const g=await save()
        assert.equal(g.destruction_buffs.length,4)
        assert(g.destruction_buffs.every(b=>b.level===5))
        assert(['B05','B07'].includes(g.destruction_buffs[0].buff_id))
        assert.equal(g.pending_effects.find(p=>p.effect_id==='SB04').equipment_instance_id,g.equipment_state.instance_id)
        const s=await stats()
        assert.deepEqual([s.max_combo,s.success_count,s.final_attempt_count,s.destruction_count,s.final_destruction_count],
            [5,1,1,1,1])
        assert.deepEqual(await totals(),[99,5,2,1])
    }
    // FLW-25. R11 마지막 방어와 바로 다음 S05 계승을 동일 장비로 이어서 확인한다.
    async function finalProtectionRetry(){
        await pause()
        for(const [slot,relic] of ['R11','R08','R14','R17'].entries()) await equip(relic,slot,[4,1,4,8][slot])
        const buffs=['B01','B03'].map((buff_id,i)=>({buff_id,instance_id:id(),level:5,
            acquired_order:i+1,granted_uses:20,remaining_uses:20}))
        await rows(`update game_saves set current_gold=0,destruction_buffs=$1,
            relic_state=jsonb_set(relic_state,'{0,consumed_uses}','4')`,[JSON.stringify(buffs)])
        const before=await save()
        const preview=await one('select _enhance_preview(auth.uid())')
        assert.deepEqual([preview.probabilities.success,preview.probabilities.destroy],[.95,.05])
        const first=await enhance('destroy',true)
        assert.deepEqual([first.result.actual_cost,first.result.protection.source_id],[0,'R11'])
        const defended=await save()
        assert.equal(defended.play_state.paused_equipment_id,before.equipment_state.instance_id)
        assert.deepEqual(defended.destruction_buffs.map(b=>b.remaining_uses),[19,20])
        const stats=()=>one(`select jsonb_build_array(run_statistics->'final_attempt_count',
            run_statistics->'protection_count',coalesce((run_statistics->>'final_destruction_count')::int,0)) from game_runs`)
        assert.deepEqual(await stats(),[1,1,0])
        const next=await enhance('destroy',true)
        assert.deepEqual([next.result.actual_cost,next.result.inherited_level],[0,49])
        const g=await save()
        assert.notEqual(g.equipment_state.instance_id,before.equipment_state.instance_id)
        assert.deepEqual([g.current_level,g.highest_level,g.forge_stage,g.current_gold],[49,99,7,0])
        assert.equal(g.destruction_buffs.length,4)
        assert(g.destruction_buffs.every(b=>b.level===5 && !buffs.some(old=>old.instance_id===b.instance_id)))
        assert(g.destruction_buffs.some(b=>['B05','B07'].includes(b.buff_id)))
        assert.equal(g.pending_effects.find(p=>p.effect_id==='SB04').equipment_instance_id,g.equipment_state.instance_id)
        assert.equal(next.state_changes.flow.status,'ready')
        assert.deepEqual(await stats(),[2,1,1])
    }
    return [normalBuffOrder,finalBuffOrder,pausedSlots,boundSlots,normalTimerOrder,finalTimerOrder,
        freeProgress,autoSaleThenBreak,finalProtectionRetry]
}
