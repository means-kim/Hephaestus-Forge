// 미참여 구간 뒤 정확히 어떤 기록이 첫 회차 판정을 바꾸는지 모의 DB에서만 비교한다.
const {sql}=require('../KpiCheck/check.cjs')
module.exports=async({run,one,rows,save,request,id,assert})=>{
    const samples=sql('21-samples.sql')
    // 종료 기록만 제외한 가상 집계다. 저장된 로그나 원본 보고서를 수정하지 않는다.
    const filtered=samples.replace('from public.game_events',
        "from public.game_events where not (run_id is not distinct from $1 and event_type='run_end')")
    assert.notEqual(filtered,samples)
    async function probe(mode){
        let sequence=0
        const choose=async status=>{
            const v=await request('update_analytics_participation',
                {status,sequence:++sequence,notice_version:'2026-12-23'},{load:true})
            assert.equal(v.result.participation_status,status)
        }
        const priorStart=mode==='withdraw'
        await choose(priorStart?'accepted':'declined')
        const execution_id=id()
        await request('start_game',{execution_id},{load:true})
        const old=await save()
        if(priorStart) await choose('declined')
        await request('enhance_equipment',{equipment_id:old.equipment_state.instance_id,buff_timer:null})
        const previous=await save()
        assert.equal(previous.current_level,1)
        await choose('accepted')
        await request('load_game',{mode:'check',execution_id},{load:true})
        if(mode==='resume') await request('load_game',{mode:'resume',execution_id},{load:true})
        if(mode==='post-hit'){
            const equipment_id=previous.equipment_state.instance_id
            await request('enhance_equipment',{equipment_id,buff_timer:null})
        }
        const state=await save()
        await request('start_game',{execution_id:id()},{replay:true})
        const logged=await rows(`select event_type,event_data from game_events where run_id=$1
            and event_type in ('run_start','run_resume','run_end') order by event_sequence`,[old.run_id])
        const end=logged.find(e=>e.event_type==='run_end')?.event_data
        const hits=await one('select count(*) from enhancement_logs where run_id=$1',[old.run_id])
        assert.equal(hits,mode==='post-hit'?1:0)
        const counts=await one("select (run_statistics->>'attempt_count')::int from game_runs where run_id=$1",[old.run_id])
        assert.equal(counts,hits+1)
        if(end){
            assert.deepEqual([end.statistics.attempt_count,end.level,end.gold],[counts,state.current_level,state.current_gold])
        }
        const classify=async(query,params=[])=>{
            const detail=(await rows(query,params)).filter(r=>r.scope==='detail')
            const next=detail.find(r=>r.status==='in_progress')
            assert.equal(next.sample,'observed')
            const prior=detail.find(r=>r.status==='replaced')
            if(prior) assert.deepEqual([prior.sample,prior.is_first],['partial',true])
            return next.is_first
        }
        const actual=await classify(samples)
        const withoutEnd=await classify(filtered,[old.run_id])
        assert.equal(withoutEnd,mode==='check')
        assert.equal(actual,withoutEnd && !end)
        console.log(mode,{events:logged.map(e=>e.event_type),hits,summary:end?.statistics.attempt_count,
            first:actual,firstWithoutEnd:withoutEnd})
        if(end) console.log('GAP pre-consent totals',mode)
    }
    for(const mode of ['check','resume','post-hit','withdraw']){
        await run('consent observation '+mode,()=>probe(mode),{start:false})
    }
}
