// 종료 사유만 남는 회차와 실제 재개가 있었던 회차를 같은 조건에서 비교한다.
module.exports=async({run,exec,rows,one,save,request,id,assert,guarded,report,revised})=>{
    const sample=report('21-samples.sql')
    const ending=report('24-ending.sql')
    const choose=(status,sequence)=>request('update_analytics_participation',
        {status,sequence,notice_version:'2026-12-23'},{load:true})
    async function scenario(kind,mode){
        const started=mode==='withdraw'
        const resumed=mode==='resume'
        const execution_id=id()
        await choose('declined',1)
        if(started) await choose('accepted',2)
        await request('start_game',{execution_id},{load:true})
        const old=await save()
        // now()가 같은 거래에서 최초 참여 구간을 재참여보다 앞에 둔다.
        await exec("update game_runs set started_at=now()-interval '1 minute'")
        if(started){
            await exec("update game_events set occurred_at=now()-interval '1 minute' where event_type='run_start'")
        }else{
            await choose('accepted',2)
        }
        await choose('declined',3)
        await request('enhance_equipment',{equipment_id:old.equipment_state.instance_id,buff_timer:null})
        await choose('accepted',4)
        if(resumed) await request('load_game',{mode:'resume',execution_id},{load:true})
        if(kind==='abandoned'){
            await exec('update game_saves set current_gold=0,current_ether=0')
            await request('finish_run',{},{replay:true})
        }else{
            await exec(`update game_saves set current_gold=0,current_ether=0,current_level=0,
                equipment_state=equipment_state||'{"current_level":0}'`)
            await request('load_game',{mode:'sync',execution_id},{load:true,replay:true})
        }
        const events=await rows('select event_type from game_events where run_id=$1 order by event_sequence',[old.run_id])
        const reason=kind==='abandoned'?'run_abandon':'run_game_over'
        const names=events.map(e=>e.event_type)
        assert.equal(names.filter(t=>t===reason).length,1)
        assert.equal(names.filter(t=>t==='run_end').length,guarded?0:1)
        assert.deepEqual(await one(`select jsonb_build_array(r.status,r.run_statistics->'attempt_count',
            s.total_attempts,s.total_abandons,s.total_game_overs) from game_runs r join player_statistics s using(player_id)
            where run_id=$1`,[old.run_id]),[kind,1,1,Number(kind==='abandoned'),Number(kind==='game_over')])
        await request('update_ending_phase',{run_id:old.run_id,phase:'confirmed'},{load:true,replay:true})
        await request('start_game',{execution_id:id()},{load:true})
        const period=await one("select jsonb_build_array(now()-interval '1 hour',now(),now())")
        async function classify(project){
            const detail=(await rows(project(sample))).filter(r=>r.scope==='detail')
            const previous=detail.find(r=>r.status===kind)
            const next=detail.find(r=>r.status==='in_progress')
            const [summary]=await rows(project(ending),period)
            assert.deepEqual([previous?.sample,next?.sample],['partial','observed'])
            return [previous.is_first,next.is_first,summary.people,summary.excluded]
        }
        const first=[null,true,1,0]
        const repeat=[true,false,0,1]
        const actual=await classify(q=>q)
        console.log(kind,mode,names,actual)
        if(kind==='game_over' && mode==='only'){
            // 자동 부족 감지를 실제 입력으로 해석하지 않는다. 두 보고서의 입력 행만 가상으로 좁힌다.
            assert.equal(names.filter(t=>t==='gold_insufficient').length,1)
            const without=await classify(q=>{
                const filtered=q.replace('from public.game_events',
                    "from public.game_events where event_type<>'gold_insufficient'")
                assert.notEqual(filtered,q)
                return filtered
            })
            assert.deepEqual(without,revised?first:repeat)
            assert.deepEqual(actual,repeat)
            console.log('POLICY auto detection, without gold_insufficient',without)
        }else{
            assert.deepEqual(actual,revised && mode==='only'?first:repeat)
        }
    }
    for(const kind of ['abandoned','game_over']){
        for(const mode of ['only','resume','withdraw']){
            await run(kind+' '+mode,()=>scenario(kind,mode),{start:false})
        }
    }
}
