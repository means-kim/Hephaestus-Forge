const {randomUUID}=require('node:crypto')

// 응답 유실을 모의할 때 처음 보낸 버전과 요청 ID를 그대로 사용한다.
module.exports = ({one,assert}) => {
    async function request(name,payload,{replay=false,load=false,success=true}={}) {
        const state=load?{}:await one('select jsonb_build_object(\'id\',run_id,\'version\',save_version) from game_saves')
        const params=[randomUUID(),state.id??null,state.version??null,JSON.stringify(payload)]
        const send=()=>one(`select public.${name}($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4)`,params)
        const v=await send()
        assert.equal(v.success,success,name+' '+v.error_code)
        if(replay) assert.deepEqual(await send(),v,name+' replay')
        return v
    }
    const resume=async()=> (await request('load_game',{execution_id:randomUUID(),mode:'resume'},{load:true})).state_changes
    const restart=async()=> (await request('start_game',{execution_id:randomUUID()})).state_changes
    return {request,resume,restart}
}
