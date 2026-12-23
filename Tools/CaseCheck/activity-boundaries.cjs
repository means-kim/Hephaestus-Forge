// 탭 저장이 마지막 확정 요청으로 집계되는 범위를 비교한다. 실제 Play의 시각은 추정하지 않는다.
module.exports=async({run,exec,rows,one,save,request,periodic,id,assert,bookmarks})=>{
    async function observe(kind){
        const g=await save()
        const hit=await request('enhance_equipment',{equipment_id:g.equipment_state.instance_id,buff_timer:null})
        const version=(await save()).save_version
        // 한 거래 안에서 now()가 고정되므로 선행 요청 시각을 분리한다.
        await exec(`update analytics_preferences set selected_at=now()-interval '2 minutes';
            update game_runs set started_at=now()-interval '60 seconds';
            update processed_requests set processed_at=now()-interval '60 seconds'`)
        await rows("update processed_requests set processed_at=now()-interval '40 seconds' where request_id=$1",[hit.request_id])
        const key=id()
        const codex={seen:['EQ-001'],cover_seen:true}
        if(kind!=='seen') codex.last_category='equipment'
        await periodic(g.run_id,{codex},key)
        const tracked=bookmarks && kind!=='seen'
        const stored=await rows(`update processed_requests set processed_at=now()-interval '10 seconds'
            where request_id=$1 and request_type='update_play_state' returning request_id`,[key])
        assert.equal(stored.length,tracked?1:0)
        await periodic(g.run_id,{play_time:{elapsed_ms:55000,active_ms:20000}})
        await periodic(g.run_id,{codex},key)
        if(kind==='suspend') await periodic(g.run_id,{suspend:true})
        assert.equal((await save()).save_version,version)
        assert.equal(await one("select count(*) from processed_requests where request_type='update_play_state'"),Number(tracked))
        const execution_id=id()
        for(const mode of ['check','check','resume']){
            await request('load_game',{mode,execution_id},{load:true,replay:true})
        }
        const events=await rows(`select event_type from game_events where run_id=$1
            and event_type in ('run_start','run_suspend','run_interrupted','run_resume') order by event_sequence`,[g.run_id])
        const end=kind==='suspend'?'run_suspend':'run_interrupted'
        assert.deepEqual(events.map(e=>e.event_type),['run_start',end,'run_resume'])
        const at=await rows(`select extract(epoch from now()-occurred_at)::int as age,
            (event_data->>'last_activity_at')::timestamptz=occurred_at as same,
            (event_data->>'detected_at')::timestamptz=now() as detected,
            event_data->'estimated' as estimated from game_events where event_type='run_interrupted'`)
        assert.deepEqual(at,kind==='suspend'?[]:[{age:tracked?10:40,same:true,detected:true,estimated:true}])
        assert.deepEqual(await one(`select jsonb_build_array(r.elapsed_ms,r.active_ms,s.total_play_ms,r.resume_count)
            from game_runs r join player_statistics s using(player_id)`),[55000,20000,55000,1])
        console.log(kind,'bookmark rows',stored.length,'estimated age (s)',at[0]?.age??'none')
    }
    for(const kind of ['seen','bookmark','suspend']) await run('activity '+kind,()=>observe(kind))
}
