// 격리 WebGL의 동일 출처 요청만 처리한다. 소켓을 열거나 외부로 전달하지 않는다.
const {PGlite}=require('@electric-sql/pglite')
const {randomUUID:id}=require('node:crypto')
const fs=require('node:fs')
const path=require('node:path')
const host='127.0.0.1:18742'
const auth='/auth/v1/'
const login=auth+'token?grant_type=password'
const refresh=auth+'token?grant_type=refresh_token'
const signup=auth+'signup'
const logout=auth+'logout'
const currentUser=auth+'user'
const routes=new Set([login,refresh,signup,logout,logout+'?scope=local',currentUser])
const game=new Set([
    'check_recovery','enhance_equipment','enhance_final','finish_run','load_game',
    'move_relic','move_storage_slot','purchase_relic','refresh_shop','sell_equipment',
    'sell_equipment_batch','start_game','store_equipment','swap_equipment','toggle_shop_lock',
    'update_ending_phase','update_play_state','update_target_level','reset_game_data',
    'submit_events','update_analytics_participation'
])
const error=(status,code)=>[status,{code:status,error_code:code,error:code,message:code,msg:code,error_description:code}]

async function read(req){
    const chunks=[]
    let size=0
    for await(const chunk of req){
        size+=Buffer.byteLength(chunk)
        if(size>1024*1024) throw Error('size')
        chunks.push(Buffer.from(chunk))
    }
    const body=size?JSON.parse(Buffer.concat(chunks).toString()):{}
    if(!body || Array.isArray(body) || typeof body!=='object') throw Error('body')
    return body
}

async function rpc(db,user,name,p){
    return db.transaction(async tx=>{
        await tx.query("select set_config('request.jwt.claims',$1,true)",
            [JSON.stringify({sub:user.id,session_id:user.session,role:'authenticated'})])
        let call,args
        if(name==='initialize_player'){
            call='initialize_player($1::uuid)'
            args=[p.p_request_id]
        }else if(name==='get_balance_rules'){
            call='get_balance_rules($1::text)'
            args=[p.p_balance_version_id]
        }else{
            if(!game.has(name)) return error(404,'unknown_rpc')
            call=name+'($1::uuid,$2::uuid,$3::uuid,$4::bigint,$5::jsonb)'
            args=[p.p_request_id,p.p_run_id??null,p.p_session_id,p.p_expected_version??null,JSON.stringify(p.p_payload)]
        }
        if(args.includes(undefined)) return error(400,'invalid_request')
        const result=await tx.query('select public.'+call+'::text as body',args)
        return [200,result.rows[0].body]
    })
}

async function createMock({now=Date.now,retrySuspend=process.env.HF_WEB_MOCK_RETRY_SUSPEND==='1'}={}){
    const db=new PGlite()
    const users=new Map()
    const tokens=new Map()
    const renewals=new Map()
    async function register(name){
        const email=name+'@hephaestus.invalid'
        const user={id:id(),email,role:'authenticated',aud:'authenticated',
            user_metadata:{login_id:name},app_metadata:{provider:'email'},created_at:new Date().toISOString()}
        await db.query('insert into auth.users values($1,$2,$3)',[user.id,email,user.user_metadata])
        users.set(email,user)
    }
    try{
        await db.exec(fs.readFileSync(path.join(__dirname,'auth.sql'),'utf8'))
        const dir=path.resolve(__dirname,'../../supabase/migrations')
        for(const f of fs.readdirSync(dir).filter(x=>x.endsWith('.sql')).sort()){
            await db.exec(fs.readFileSync(path.join(dir,f),'utf8'))
        }
        await register('mock01')
    }catch(e){
        await db.close()
        throw Error('local mock initialization failed')
    }
    function issue(user,session){
        const access_token=id(),refresh_token=id()
        const expires_at=Math.floor(now()/1000)+3600
        const record={id:user.id,user,session,access_token,refresh_token,expires_at}
        tokens.set('Bearer '+access_token,record)
        renewals.set(refresh_token,record)
        return [200,{access_token,refresh_token,token_type:'bearer',expires_in:3600,
            expires_at,user}]
    }
    function revoke(record){
        tokens.delete('Bearer '+record.access_token)
        renewals.delete(record.refresh_token)
    }
    async function dispatch(url,bearer,p){
        if(url===signup || url===login){
            const name=url===signup?'mock02':'mock01'
            const allowed=p.email===name+'@hephaestus.invalid' || (url===login && p.email==='mock02@hephaestus.invalid')
            if(!allowed || p.password!=='LocalOnly1234') return error(400,'invalid_credentials')
            if(url===signup){
                if(users.has(p.email)) return error(422,'user_already_exists')
                await register(name)
            }
            const user=users.get(p.email)
            if(!user) return error(400,'invalid_credentials')
            const session=id()
            await db.query('insert into auth.sessions values($1,$2,now(),now())',[session,user.id])
            return issue(user,session)
        }
        if(url===refresh){
            const record=renewals.get(p.refresh_token)
            if(!record) return error(400,'refresh_token_not_found')
            revoke(record)
            return issue(record.user,record.session)
        }
        const record=tokens.get(bearer)
        if(!record || Math.floor(now()/1000)>=record.expires_at) return error(401,'unauthorized')
        if(url===currentUser) return [200,record.user]
        if(url===logout || url===logout+'?scope=local'){
            revoke(record)
            await db.query('delete from auth.sessions where id=$1',[record.session])
            return [204,null]
        }
        const name=url.slice('/rest/v1/rpc/'.length)
        const result=await rpc(db,record,name,p)
        // 타이틀 저장이 확정된 뒤 한 번만 성공 응답을 가리고 다음 요청에서 갱신을 유도한다.
        if(retrySuspend && name==='update_play_state' && p.p_payload?.suspend===true &&
            result[0]===200 && JSON.parse(result[1]).success===true){
            retrySuspend=false
            tokens.delete(bearer)
            return error(503,'save_response_unavailable')
        }
        return result
    }
    let queue=Promise.resolve()
    async function handle(req,res){
        const reply=([status,body])=>{
            res.writeHead(status,{'Content-Type':'application/json','Cache-Control':'no-store'})
            res.end(body===null?undefined:typeof body==='string'?body:JSON.stringify(body))
        }
        const h=req.headers
        if(req.socket.remoteAddress!=='127.0.0.1' || h.host!==host ||
            (h.origin!==undefined && h.origin!=='http://'+host) || h.apikey!=='local-only')
            return reply(error(403,'forbidden'))
        const method=req.url===currentUser?'GET':'POST'
        if(req.method!==method) return reply(error(405,'method_not_allowed'))
        const name=/^\/rest\/v1\/rpc\/([a-z_]+)$/.exec(req.url)?.[1]
        if(!routes.has(req.url) && name!=='initialize_player' && name!=='get_balance_rules' && !game.has(name))
            return reply(error(404,'unknown_route'))
        let body
        try{body=await read(req)}catch{return reply(error(400,'invalid_body'))}
        const bearer=h.authorization?.replace(/^bearer /i,'Bearer ')
        queue=queue.then(()=>dispatch(req.url,bearer,body)).catch(()=>error(400,'invalid_request'))
        reply(await queue)
    }
    handle.close=async()=>{await queue;tokens.clear();renewals.clear();await db.close()}
    return handle
}
module.exports={createMock}
