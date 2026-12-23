// save-probes의 모의 사용자 둘을 재사용한다. 각 역할 전환과 개발자 표식은 외부 거래에서 롤백한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=async({exec,rows,one,login,a,b})=>{
    const own=['profiles','player_progress','codex_entries','player_statistics','analytics_preferences','game_runs']
    const hidden=['game_saves','save_backups','active_sessions','processed_requests','enhancement_logs',
        'sale_logs','currency_logs','destruction_logs','game_events','network_logs','error_logs']
    const restricted=['is_developer from profiles','analytics_player_id from profiles','initial_state from game_runs',
        'is_test from game_runs','change_reason from balance_versions']
    // PostgreSQL은 권한 오류 뒤 현재 거래를 중단하므로 거절 시도마다 복구한다.
    async function denied(sql){
        await exec('savepoint forbidden')
        try {
            await assert.rejects(rows(sql),e=>e.code==='42501',sql)
        } finally {await exec('rollback to forbidden; release forbidden')}
    }
    await exec("select set_config('request.jwt.claims','{}',true); set local role anon")
    for(const table of [...own,...hidden,'game_versions','balance_versions','balance_rules'])
        await denied('select 1 from public.'+table+' limit 1')
    await denied('select public.initialize_player(gen_random_uuid())')
    await exec('reset role')
    for(const [player,developer] of [[a,false],[b,false],[b,true]]){
        await login(player)
        if(developer) await rows('update profiles set is_developer=true where player_id=$1',[player.uid])
        await exec('set local role authenticated')
        const profile=await one('select initialize_player(gen_random_uuid())')
        assert.equal(profile.result.profile.is_developer,developer)
        for(const table of own){
            assert.deepEqual(await rows('select distinct player_id from public.'+table),[{player_id:player.uid}],table)
        }
        for(const table of hidden) await denied('select * from public.'+table)
        for(const field of restricted) await denied('select '+field)
        await denied('update profiles set is_developer=true')
        await denied('update game_saves set current_gold=1')
        await denied('delete from save_backups')
        const request=id()
        assert.deepEqual(await one('select ping_auth($1)',[request]),
            {ok:true,error:null,state:{},result:{request_id:request,user_id:player.uid}})
        await exec('reset role')
    }
    console.log('ROLE_OK anon, two players, developer flag')
}
