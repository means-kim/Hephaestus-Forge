// 소켓을 열지 않고 Node 요청·응답의 사용 필드만 전달한다.
const {Readable}=require('node:stream')
const {randomUUID:id}=require('node:crypto')
const assert=require('node:assert/strict')
const {createMock}=require('./web-mock.cjs')

async function test(api,clock,retrySuspend){
    const host='127.0.0.1:18742'
    const token='/auth/v1/token?grant_type=password'
    const refresh='/auth/v1/token?grant_type=refresh_token'
    const signup='/auth/v1/signup'
    const logout='/auth/v1/logout?scope=local'
    const user='/auth/v1/user'
    const getUser=(status,headers={})=>call(user,'',status,headers,'127.0.0.1','GET')
    const prefix='/rest/v1/rpc/'
    const account={email:'mock01@hephaestus.invalid',password:'LocalOnly1234'}
    const guest={...account,email:'mock02@hephaestus.invalid',data:{login_id:'mock02'}}
    let authorization='Bearer local-only'
    async function call(url,data,status=200,headers={},address='127.0.0.1',method='POST'){
        const req=Readable.from([typeof data==='string'?data:JSON.stringify(data)])
        Object.assign(req,{url,method,socket:{remoteAddress:address},
            headers:{host,origin:'http://'+host,apikey:'local-only',authorization,...headers}})
        let code,body
        await api(req,{writeHead(c){code=c},end(b){body=b}})
        assert.equal(code,status,url)
        return body?JSON.parse(body):null
    }
    const init=()=>call(prefix+'initialize_player',{p_request_id:id()})
    const login=async data=>{
        const auth=await call(token,data)
        authorization='Bearer '+auth.access_token
        const player=await init()
        assert(player.success,player.error_code)
        return [auth,player.result.session_id]
    }
    for(const h of [{host:'else.invalid'},{origin:'null'},{apikey:'wrong'}]) await call(token,account,403,h)
    await call(token,account,403,{},'192.0.2.1')
    await call(token,account,405,{},'127.0.0.1','GET')
    await call('https://else.invalid',{},404)
    await call(prefix+'_run_finish',{},404)
    await call(prefix+'start_game',{},401)
    await call(token,'{',400)
    await call(token,{...account,password:'wrong'},400)
    await call(signup,{...guest,email:'other@example.invalid'},400)
    const [auth,session]=await login(account)
    const rpc=(name,payload,run=null,v=null,s=session)=>call(prefix+name,{p_request_id:id(),
        p_run_id:run,p_session_id:s,p_expected_version:v,p_payload:payload})
    assert.equal((await call(prefix+'get_balance_rules',{p_balance_version_id:'0.1.1'})).length,546)
    const start=await rpc('start_game',{execution_id:id()})
    assert(start.success,start.error_code)
    const run=start.result.run.run_id
    const save=prefix+'update_play_state'
    // 인증용 시계와 별개로 DB는 회차 시작 후 실제로 경과한 시간까지만 인정한다.
    const time={elapsed_ms:50,active_ms:30}
    await new Promise(resolve=>setTimeout(resolve,80))
    const request={p_request_id:id(),p_run_id:run,p_session_id:session,p_expected_version:null,
        p_payload:{suspend:true,play_time:time}}
    assert.equal((await call(save,{...request,p_request_id:id(),p_session_id:id()})).success,false)
    clock.ms=auth.expires_at*1000-1
    await getUser(200)
    const first=await call(save,request,retrySuspend?503:200)
    if(!retrySuspend){
        assert(first.success,first.error_code)
        clock.ms++
    }
    await getUser(401)
    // 실패 화면에서 다시 저장하면 새 ID가 생기고, 인증 갱신 뒤에는 그 ID를 재사용한다.
    const retry={...request,p_request_id:id()}
    await call(save,retry,401)
    const renewed=await call(refresh,{refresh_token:auth.refresh_token})
    await getUser(401)
    await call(refresh,{refresh_token:auth.refresh_token},400)
    await call(prefix+'initialize_player',{p_request_id:id()},401)
    authorization='bearer '+renewed.access_token
    assert.deepEqual(await getUser(200,{origin:undefined}),auth.user)
    assert.deepEqual(await getUser(200),auth.user)
    const beforeRetry=await rpc('load_game',{mode:'check',execution_id:id()})
    assert(beforeRetry.success,beforeRetry.error_code)
    assert.equal(beforeRetry.result.run.run_id,run)
    assert.equal(beforeRetry.result.run.elapsed_ms,time.elapsed_ms)
    assert.equal(beforeRetry.result.run.active_ms,time.active_ms)
    const saved=await call(save,retry)
    assert(saved.success,saved.error_code)
    assert.equal(saved.request_id,retry.p_request_id)
    assert.equal(saved.save_version,beforeRetry.save_version)
    assert.deepEqual(await call(save,retry),saved)
    await getUser(403,{origin:'https://else.invalid'})
    await getUser(403,{apikey:'wrong'})
    await call(user,{},405)
    await call(user+'?other=1','',405,{},'127.0.0.1','GET')
    assert.equal((await init()).result.session_id,session)
    await call(logout,{},204)
    await getUser(401)
    await call(prefix+'initialize_player',{p_request_id:id()},401)
    const other=await call(signup,guest)
    authorization='Bearer '+other.access_token
    assert.notEqual(other.user.id,auth.user.id)
    assert.deepEqual(await getUser(200),other.user)
    const duplicate=await call(signup,guest,422)
    assert.equal(duplicate.error_code,'user_already_exists')
    const second=await init()
    const check=await rpc('load_game',{mode:'check',execution_id:id()},null,null,second.result.session_id)
    assert(check.success && !check.result.run?.run_id)
    const [,next]=await login(account)
    assert.notEqual(next,session)
    const resume=await rpc('load_game',{mode:'resume',execution_id:id()},null,null,next)
    assert(resume.success,resume.error_code)
    assert.equal(resume.result.run.run_id,run)
    assert.equal(resume.result.run.elapsed_ms,time.elapsed_ms)
    assert.equal(resume.result.run.active_ms,time.active_ms)
    assert.equal(resume.result.run.resume_count,1)
    const stale=await rpc('load_game',{mode:'check',execution_id:id()})
    assert.equal(stale.success,false)
}
async function main(){
    for(const retrySuspend of [false,true]){
        const clock={ms:Date.now()}
        const api=await createMock({now:()=>clock.ms,retrySuspend})
        try{await test(api,clock,retrySuspend)}finally{await api.close()}
    }
    console.log('WEB_MOCK_OK')
}
main().catch(e=>{console.error(e.stack);process.exitCode=1})
