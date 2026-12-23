// SAV-07. 기존 verify-version의 빈 버전·전체 콤보 누락과 달리 한 행만 빠진 상태를 만든다.
module.exports=async({run,exec,rows,one,save,request,prepare,id,assert})=>{
    const load=mode=>request('load_game',{mode,execution_id:id()},{load:true})
    const version=()=>one("select balance_version_id from game_runs where status='in_progress'")
    async function switchVersion(){
        const source=await version()
        const target=id()
        await exec('update balance_versions set is_active=false where is_active')
        await rows("insert into balance_versions(balance_version_id,change_reason,is_active) values($1,'local',true)",[target])
        await rows(`insert into balance_rules(balance_version_id,system_type,content_id,rule_level,rule_data)
            select $1,system_type,content_id,rule_level,rule_data from balance_rules where balance_version_id=$2`,[target,source])
        return target
    }
    async function removeTier(ver){
        const removed=await rows(`delete from balance_rules where balance_version_id=$1 and system_type='enhancement'
            and content_id='enhance_combo_tiers' and rule_level=3 returning rule_level`,[ver])
        assert.deepEqual(removed,[{rule_level:3}])
    }
    async function snapshot(){
        const state={}
        for(const t of ['game_saves','game_runs','save_backups','player_progress','player_statistics','codex_entries',
            'game_events','currency_logs']) state[t]=await rows('select to_jsonb(x) from '+t+' x order by to_jsonb(x)')
        return state
    }
    async function mustStop(send){
        const before=await snapshot()
        assert.equal(before.save_backups.length,1)
        const v=await send()
        const after=await snapshot()
        const changed=Object.keys(before).filter(t=>!require('node:util').isDeepStrictEqual(before[t],after[t]))
        assert.deepEqual({success:v.success,changed},{success:false,changed:[]})
        assert.equal(v.error_code,'INVALID_GAME_STATE')
        assert.equal(v.result,null)
        assert.deepEqual(await send(),v)
        assert.deepEqual(await snapshot(),before)
        console.log('rejection',v.error_code)
    }
    await run('SAV-07 replace missing tier',async()=>{
        const old=await version()
        await removeTier(await switchVersion())
        assert.equal((await load('resume')).result.run.balance_version_id,old)
        await mustStop(await prepare('start_game',{execution_id:id()}))
    })
    for(const mode of ['check','sync','resume']) await run('SAV-07 '+mode+' missing tier',async()=>{
        await load('sync')
        const old=await version()
        await switchVersion()
        await removeTier(old)
        await mustStop(await prepare('load_game',{mode,execution_id:id()},{load:true}))
    })
    await run('SAV-07 complete version',async()=>{
        const old=await save()
        const target=await switchVersion()
        const next=await request('start_game',{execution_id:id()},{replay:true})
        assert.notEqual(next.result.run.run_id,old.run_id)
        assert.equal(next.result.run.balance_version_id,target)
        assert.equal((await load('resume')).result.run.balance_version_id,target)
    })
}
