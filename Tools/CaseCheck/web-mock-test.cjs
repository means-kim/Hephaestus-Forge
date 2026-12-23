// 소켓을 열지 않고 Node 요청·응답의 사용 필드만 전달한다.
const {Readable}=require('node:stream')
const {randomUUID:id}=require('node:crypto')
const assert=require('node:assert/strict')
const {createMock}=require('./web-mock.cjs')

async function test(api){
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
    const saved=await rpc('update_play_state',{suspend:true},run,start.save_version)
    assert(saved.success,saved.error_code)
    const renewed=await call(refresh,{refresh_token:auth.refresh_token})
    await getUser(401)
    await call(refresh,{refresh_token:auth.refresh_token},400)
    await call(prefix+'initialize_player',{p_request_id:id()},401)
    authorization='bearer '+renewed.access_token
    assert.deepEqual(await getUser(200,{origin:undefined}),auth.user)
    assert.deepEqual(await getUser(200),auth.user)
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
    const stale=await rpc('load_game',{mode:'check',execution_id:id()})
    assert.equal(stale.success,false)
    console.log('WEB_MOCK_OK')
}
createMock().then(async api=>{
    try{await test(api)}finally{await api.close()}
}).catch(e=>{console.error(e.stack);process.exitCode=1})
