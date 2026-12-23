// 거절 → 참여 → 철회 → 재참여. 게임 저장의 전체 횟수와 선택 로그의 관측 횟수를 분리한다.
module.exports=async({run,one,rows,save,request,prepare,id,assert,guarded,report:readReport,revised})=>{
    const report=readReport('21-samples.sql')
    const omit=report.replace('from public.game_events',
        "from public.game_events where not (run_id is not distinct from $1 and event_type='run_end')")
    assert.notEqual(report,omit)
    const choose=(status,sequence)=>request('update_analytics_participation',
        {status,sequence,notice_version:'2026-12-23'},{load:true})
    const start=()=>request('start_game',{execution_id:id()},{load:true})
    const hit=async()=>{
        const equipment_id=(await save()).equipment_state.instance_id
        const send=await prepare('enhance_equipment',{equipment_id,buff_timer:null})
        const v=await send()
        assert(v.success,v.error_code)
        return async()=>assert.deepEqual(await send(),v)
    }
    async function scenario(mode){
        const complete=mode==='fresh'
        const observed=mode==='visible'
        const resumed=mode==='resume'
        await choose('declined',1)
        if(!complete) await start()
        const oldHit=complete?null:await hit()
        await choose('accepted',2)
        if(observed) await hit()
        await choose('declined',3)
        // 늦은 이전 선택은 참여로 되돌리지 못한다.
        assert.equal((await choose('accepted',2)).result.participation_status,'declined')
        const hidden=complete?null:await hit()
        await choose('accepted',4)
        assert.equal((await choose('declined',3)).result.participation_status,'accepted')
        assert.equal(await one('select last_sequence from analytics_preferences'),4)
        if(complete){
            await start()
            await hit()
        }else{
            await oldHit()
            await hidden()
        }
        if(resumed) await request('load_game',{mode:'resume',execution_id:id()},{load:true})
        const old=await save()
        const total=complete?1:2+Number(observed)
        const count=async()=>one('select count(*) from enhancement_logs where run_id=$1',[old.run_id])
        assert.equal(await count(),Number(complete || observed))
        const swapped=await request('start_game',{execution_id:id()},{replay:true})
        assert.notEqual(swapped.result.run.run_id,old.run_id)
        assert.equal(await count(),Number(complete || observed))
        assert.deepEqual(await one(`select jsonb_build_array(r.status,r.run_statistics->'attempt_count',
            s.total_attempts,s.total_runs) from game_runs r join player_statistics s using(player_id)
            where run_id=$1`,[old.run_id]),['replaced',total,total,2])
        const ends=await rows(`select event_data#>'{statistics,attempt_count}' as attempts from game_events
            where run_id=$1 and event_type='run_end'`,[old.run_id])
        const classify=async(q,args)=>{
            const detail=(await rows(q,args)).filter(r=>r.scope==='detail')
            const next=detail.find(r=>r.status==='in_progress')
            assert.equal(next.sample,'observed')
            const prior=detail.find(r=>r.status==='replaced')
            return [prior?.sample??'absent',next.is_first]
        }
        const actual=await classify(report)
        const expected=complete?['observed',false]:mode==='silent'?['absent',true]:['partial',false]
        if(!complete) assert.deepEqual(await classify(omit,[old.run_id]),expected)
        console.log(mode,{total,hits:await count(),ends,actual,expected})
        if(complete || guarded){
            assert.deepEqual(ends,complete?[{attempts:1}]:[])
            assert.deepEqual(actual,expected)
        }else{
            assert.deepEqual(ends,[{attempts:total}])
            assert.deepEqual(actual,['partial',revised && mode==='silent'])
            console.log('GAP mixed run_end',mode)
        }
    }
    for(const mode of ['silent','visible','resume','fresh']){
        await run('rotation '+mode,()=>scenario(mode),{start:false,separate:true})
    }
}
