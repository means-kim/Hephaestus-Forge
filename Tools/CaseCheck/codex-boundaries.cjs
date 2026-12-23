// #257의 구 요청 재전송과 같은 탭을 사용자가 다시 연 경우를 구분한다.
module.exports=async({run,exec,one,save,reconnect,periodic,id,assert})=>{
    async function visits(replay){
        const g=await save()
        const relic=g.shop_state.products[0].relic_id
        const seen=()=>one(`select jsonb_agg(content_id order by content_id) from codex_entries
            where player_id=auth.uid() and content_id in ('EQ-001',$1) and not is_new`,[relic])
        const category=()=>one('select last_codex_category from player_progress where player_id=auth.uid()')
        await exec(`update codex_entries set is_new=true where player_id=auth.uid();
            update game_runs set started_at=now()-interval '15 seconds'`)
        const first=id()
        const sample=(ms,category,item)=>({play_time:{elapsed_ms:ms,active_ms:ms/2},
            codex:{seen:[item],last_category:category,cover_seen:true}})
        const a=sample(5000,'equipment','EQ-001')
        const b=sample(10000,'relic',relic)
        await periodic(g.run_id,a,first)
        assert.equal(await category(),'equipment')
        assert.deepEqual(await seen(),['EQ-001'])
        await periodic(g.run_id,b)
        assert.equal(await category(),'relic')
        await periodic(g.run_id,a,replay?first:id())
        assert.deepEqual(await seen(),['EQ-001',relic])
        assert.equal((await save()).save_version,g.save_version)
        assert.deepEqual(await one('select jsonb_build_array(elapsed_ms,active_ms) from game_runs'),[10000,5000])
        assert.equal(await category(),replay?'relic':'equipment')
    }
    await run('CDX-257 delayed same ID',()=>visits(true))
    await run('CDX-257 revisit new ID',()=>visits(false))
    await run('CDX-257 session before cached response',async()=>{
        const original=await one('select auth.jwt()')
        const {run_id}=await save()
        const key=id()
        const first={codex:{seen:['EQ-001'],last_category:'equipment',cover_seen:true}}
        const response=await periodic(run_id,first,key)
        await reconnect()
        const current=await one('select auth.jwt()')
        const login=claims=>one("select set_config('request.jwt.claims',$1,true)",[JSON.stringify(claims)])
        await periodic(run_id,{codex:{seen:[],last_category:'relic',cover_seen:true}})
        await login(original)
        const denied=await periodic(run_id,first,key,'SESSION_REPLACED')
        assert.deepEqual([denied.result,denied.state_changes],[null,{}])
        await login(current)
        assert.deepEqual(await periodic(run_id,first,key),response)
        assert.equal(await one('select last_codex_category from player_progress where player_id=auth.uid()'),'relic')
    })
}
