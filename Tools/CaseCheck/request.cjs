const {randomUUID}=require('node:crypto')

// 응답 유실을 모의할 때 처음 보낸 버전과 요청 ID를 그대로 사용한다.
module.exports = ({one,assert}) => {
    async function prepare(name,payload,{load=false}={}) {
        const state=load?{}:await one('select jsonb_build_object(\'id\',run_id,\'version\',save_version) from game_saves')
        const params=[randomUUID(),state.id??null,state.version??null,JSON.stringify(payload)]
        return ()=>one(`select public.${name}($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4)`,params)
    }
    async function request(name,payload,{replay=false,load=false,success=true}={}) {
        const send=await prepare(name,payload,{load})
        const v=await send()
        assert.equal(v.success,success,name+' '+v.error_code)
        if(replay) assert.deepEqual(await send(),v,name+' replay')
        return v
    }
    const resume=async()=> (await request('load_game',{execution_id:randomUUID(),mode:'resume'},{load:true})).state_changes
    const restart=async()=> (await request('start_game',{execution_id:randomUUID()})).state_changes
    // 같은 모의 계정에 새 인증 세션과 실행 ID를 발급한다. 실제 Auth나 브라우저는 쓰지 않는다.
    async function login(){
        const session=randomUUID()
        await one(`with s as (insert into auth.sessions
            select $1::uuid,auth.uid(),max(created_at)+interval '1 second',now() from auth.sessions
            where user_id=auth.uid() returning id)
            select set_config('request.jwt.claims',(auth.jwt()||jsonb_build_object('session_id',id))::text,true) from s`,[session])
        const login=await one('select initialize_player(gen_random_uuid())')
        assert.equal(login.result?.session_id,session)
    }
    async function reconnect(){
        await login()
        return resume()
    }
    return {prepare,request,resume,restart,reconnect,login}
}
