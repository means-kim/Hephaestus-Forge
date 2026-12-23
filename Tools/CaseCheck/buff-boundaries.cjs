// BUF-35. 완료 통지가 없는 실행은 두 플래그를 설정하지 않는다.
module.exports=async({run,rows,one,save,request,periodic,id,assert})=>{
    const view=(normal,special)=>({presentation_state:{buff_normal_seen:normal,buff_special_seen:special}})
    const flags=p=>[p.buff_normal_seen??false,p.buff_special_seen??false]
    const progress=()=>one('select presentation_state from player_progress where player_id=auth.uid()')
    const cover={codex:{seen:['EQ-001'],last_category:'equipment',cover_seen:true}}
    await run('BUF-35 no completion',async()=>{
        const g=await save()
        await periodic(g.run_id,cover)
        await periodic(g.run_id,view(false,false))
        assert.deepEqual(flags(await progress()),[false,false])
        assert.equal((await progress()).codex_cover_seen,true)
    })
    await run('BUF-35 merge and cover',async()=>{
        const g=await save()
        await periodic(g.run_id,cover)
        const req=id()
        await periodic(g.run_id,view(true,false),req)
        assert.deepEqual(flags(await progress()),[true,false])
        await periodic(g.run_id,view(false,true))
        await periodic(g.run_id,view(true,false),req)
        await periodic(g.run_id,cover)
        assert.deepEqual(flags(await progress()),[true,true])
        assert.equal((await progress()).codex_cover_seen,true)
        assert.equal((await save()).save_version,g.save_version)
        const resume=await request('load_game',{mode:'resume',execution_id:id()},{load:true})
        const next=await request('start_game',{execution_id:id()})
        for(const v of [resume,next]) assert.deepEqual(flags(v.state_changes.presentation_state),[true,true])
    })
    await run('BUF-35 accounts',async()=>{
        const original=await one('select auth.jwt()')
        const a=await save()
        await periodic(a.run_id,view(undefined,true))
        const b={sub:id(),session_id:id(),role:'authenticated'}
        await rows("insert into auth.users values($1,'case02@example.invalid','{}')",[b.sub])
        await rows('insert into auth.sessions values($1,$2,now(),now())',[b.session_id,b.sub])
        const login=claims=>one("select set_config('request.jwt.claims',$1,true)",[JSON.stringify(claims)])
        await login(b)
        assert.equal((await one('select initialize_player(gen_random_uuid())')).success,true)
        await request('start_game',{execution_id:id()},{load:true})
        const other=await save()
        await periodic(a.run_id,view(true,true),id(),'INVALID_GAME_STATE')
        assert.deepEqual(flags(await progress()),[false,false])
        await periodic(other.run_id,view(true,undefined))
        const second=await progress()
        await login(original)
        assert.deepEqual([flags(await progress()),flags(second)],[[false,true],[true,false]])
    })
}
