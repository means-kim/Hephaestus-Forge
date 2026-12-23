// 공용 RPC, 내부 처리, 회차 조회의 최종 정의를 한 저장으로 검증한다.
module.exports=async({run,exec,rows,one,save,request,periodic,id,assert})=>{
    const count=()=>one("select count(*)::int from processed_requests where request_type='update_play_state'")
    const paused=()=>one("select count(*)::int from game_events where event_type='run_suspend'")
    const progress=()=>one('select to_jsonb(p) from player_progress p where player_id=auth.uid()')
    await run('bookmark conflict and periodic writes',async()=>{
        const g=await save()
        const key=id()
        const a={codex:{last_category:'equipment',seen:[],cover_seen:true}}
        await periodic(g.run_id,a,key)
        await periodic(g.run_id,{presentation_state:{buff_special_seen:true}},key,'REQUEST_CONFLICT')
        await periodic(g.run_id,{codex:{...a.codex,last_category:'relic'}},key,'REQUEST_CONFLICT')
        assert.equal((await progress()).last_codex_category,'equipment')
        assert.equal((await progress()).presentation_state.buff_special_seen??false,false)
        await periodic(g.run_id,{presentation_state:{buff_normal_seen:true}})
        assert.equal(await count(),1)
    })
    await run('mixed periodic rollback, replay and resume',async()=>{
        const instance_id=id()
        await exec(`update player_progress set tutorial_state='{"completed":["T01"]}';
            update game_runs set started_at=now()-interval '15 seconds';
            select public._shop_auto_refresh(auth.uid(),false)`)
        await rows('update game_saves set destruction_buffs=$1',[JSON.stringify([
            {buff_id:'B02',level:1,instance_id,duration_ms:5000,elapsed_ms:0,acquired_order:1}])])
        const execution_id=(await save()).play_state.execution_id
        await request('load_game',{mode:'sync',execution_id},{load:true})
        const g=await save()
        assert.equal(g.shop_state.has_new,true)
        const before=await progress()
        const time=()=>one('select jsonb_build_array(elapsed_ms,active_ms) from game_runs')
        const payload={play_time:{elapsed_ms:5000,active_ms:3000},buff_timer:{instance_id,elapsed_ms:1500},
            codex:{seen:['EQ-001'],last_category:'equipment',cover_seen:true},
            tutorial:{completed:['T02'],pending:['T03'],skipped:false},shop:{seen_version:g.shop_state.shop_version},
            presentation_state:{buff_normal_seen:true},suspend:true}
        for(const bad of [{buff_normal_seen:'true'},{codex_cover_seen:false}]){
            await periodic(g.run_id,{...payload,presentation_state:bad},id(),'INVALID_REQUEST')
            assert.deepEqual(await save(),g)
            assert.deepEqual(await progress(),before)
            assert.deepEqual(await time(),[0,0])
            assert.equal(await paused(),0)
            assert.equal(await count(),0)
        }
        const key=id()
        const response=await periodic(g.run_id,payload,key)
        const saved=await save()
        assert.equal(saved.save_version,g.save_version)
        assert.equal(saved.destruction_buffs[0].elapsed_ms,1500)
        assert.equal(saved.shop_state.has_new,false)
        assert.deepEqual(await time(),[5000,3000])
        assert.equal(await one(`select b.confirmed_hash=public._save_hash(g)
            from save_backups b join game_saves g using(player_id,run_id)`),true)
        await periodic(g.run_id,{codex:{seen:[],last_category:'relic',cover_seen:true},
            presentation_state:{buff_special_seen:true}})
        assert.deepEqual(await periodic(g.run_id,payload,key),response)
        assert.equal(await paused(),1)
        assert.equal(await count(),2)
        const p=await progress()
        assert.equal(p.last_codex_category,'relic')
        assert.equal(p.presentation_state.codex_cover_seen,true)
        const v=(await request('load_game',{mode:'resume',execution_id},{load:true})).state_changes
        for(const field of ['active_equipment','storage','currency','relics','synergy','synergy_records','buffs',
            'shop','codex','tutorial','enhance','run']) assert(Object.hasOwn(v,field),field)
        assert.deepEqual(v.presentation_state,{buff_normal_seen:true,buff_special_seen:true})
        assert.deepEqual(v.tutorial,{first_completed:true,...payload.tutorial})
        assert.equal(v.shop.has_new,false)
    })
}
