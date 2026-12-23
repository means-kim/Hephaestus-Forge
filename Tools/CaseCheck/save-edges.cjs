// 기존 두 모의 계정만 사용한다. Auth 서비스와 클라이언트 시계는 모의하지 않는다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=async({exec,rows,one,login,a,b,isolated,call,rpc,save,snapshot})=>{
    const initialize=()=>one('select initialize_player(gen_random_uuid())')
    let lastCategory
    await isolated(async()=>{
        await exec("update auth.users set raw_user_meta_data='{\"login_id\":\"CASEA\"}' where id=auth.uid()")
        assert.equal((await initialize()).result.profile.login_id,'CaseA')
        await exec('savepoint duplicate_id')
        await assert.rejects(rows("update profiles set login_id='casea' where player_id=$1",[b.uid]),
            {code:'23505',constraint:'profiles_login_id_lower'})
        await exec('rollback to duplicate_id; release duplicate_id')
        await login({uid:a.uid})
        const missing=await initialize()
        assert.deepEqual([missing.error_code,missing.result],['AUTH_REQUIRED',null])
    })
    await isolated(async()=>{
        const identity=()=>one(`select jsonb_build_array(u.id,u.email,p.login_id,p.analytics_player_id)
            from auth.users u join profiles p on p.player_id=u.id where u.id=auth.uid()`)
        const original=await identity()
        await rpc('reset_game_data',{confirm:true},await save())
        const session=id()
        await rows(`insert into auth.sessions select $1,player_id,save_reset_at+interval '1 second',now()
            from profiles where player_id=auth.uid()`,[session])
        await login({...a,session})
        const next=await initialize()
        assert.deepEqual([next.result.profile.login_id,next.result.has_save,next.result.session_id],['CaseA',false,session])
        assert.deepEqual(await identity(),original)
    })
    console.log('PROFILE_RESET_OK')
    await isolated(async()=>{
        await exec("update game_runs set started_at=now()-interval '12 seconds' where player_id=auth.uid()")
        const {run_id,save_version}=await save()
        const sample=(ms,category)=>['update_play_state',{play_time:{elapsed_ms:ms,active_ms:ms/2},
            codex:{seen:['EQ-001'],last_category:category,cover_seen:true}},{run_id},id()]
        const first=sample(5000,'equipment')
        const before=await snapshot()
        await exec(`savepoint interrupted_write;
            create function pg_temp.fail_progress() returns trigger language plpgsql as $$
            begin raise exception using errcode='ZX002',message='progress'; end $$;
            create trigger fail_progress after update of last_codex_category on player_progress
                for each row execute function pg_temp.fail_progress()`)
        await assert.rejects(call(...first),{code:'ZX002',message:'progress'})
        await exec('rollback to interrupted_write; release interrupted_write')
        assert.deepEqual(await snapshot(),before)
        const response=await rpc(...first)
        assert.equal(response.save_version,save_version)
        const state=()=>one(`select jsonb_build_array(r.elapsed_ms,r.active_ms,s.total_play_ms,p.last_codex_category,c.is_new)
            from game_runs r join player_statistics s using(player_id) join player_progress p using(player_id)
            join codex_entries c using(player_id) where r.run_id=$1 and c.content_id='EQ-001'`,[run_id])
        assert.deepEqual(await state(),[5000,2500,5000,'equipment',false])
        await rpc(...sample(10000,'relic'))
        assert.deepEqual(await state(),[10000,5000,10000,'relic',false])
        await rpc(...first)
        const late=await state()
        assert.deepEqual(late.slice(0,3),[10000,5000,10000])
        assert.equal(late[4],false)
        lastCategory=late[3]
        console.log('PERIODIC_TIME_OK delayed category:',lastCategory)
    })
    return lastCategory
}
