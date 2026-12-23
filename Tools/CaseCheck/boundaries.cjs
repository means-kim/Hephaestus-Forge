// 로컬 메모리 DB 전용. 미병합 SQL은 로컬 Git 객체에서만 읽는다.
const {PGlite}=require('@electric-sql/pglite')
const {randomUUID:id}=require('node:crypto')
const {execFileSync}=require('node:child_process')
const assert=require('node:assert/strict')
const fs=require('node:fs')
const path=require('node:path')
const root=path.resolve(__dirname,'../..')
const read=file=>fs.readFileSync(path.join(root,file),'utf8')
const db=new PGlite()
const exec=q=>db.exec(q)
const rows=async(q,p=[])=>(await db.query(q,p)).rows
async function one(q,p){
    const result=await rows(q,p)
    assert.equal(result.length,1,q)
    return Object.values(result[0])[0]
}
async function apply(extra){
    const dir='supabase/migrations/'
    const sql=new Map(fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.sql')).map(f=>[f,read(dir+f)]))
    for(const ref of extra){
        assert.match(ref,/^[a-f0-9]{7,40}:\d{14}_[a-z0-9_]+\.sql$/)
        const [sha,file]=ref.split(':')
        const body=execFileSync('git',['show',sha+':'+dir+file],{cwd:root,encoding:'utf8'})
        if(sql.has(file)) assert.equal(sql.get(file).replaceAll('\r',''),body.replaceAll('\r',''),file)
        sql.set(file,body)
    }
    await exec(read('Tools/CaseCheck/auth.sql'))
    const seen=new Map()
    const versions=new Set()
    for(const file of [...sql.keys()].sort()){
        const version=file.split('_')[0]
        assert(!versions.has(version),'duplicate timestamp '+file)
        versions.add(version)
        const body=sql.get(file)
        if(file>'20261223232000_log_recovery.sql'){
            for(const [,name] of body.matchAll(/(?:create\s+(?:or\s+replace\s+)?function\s+public\.|rename\s+to\s+)(\w+)/gi)){
                assert(!seen.has(name),'shared function '+name+' '+seen.get(name)+' '+file)
                seen.set(name,file)
            }
            console.log('apply',file)
        }
        await exec(body)
    }
    console.log(sql.size,'migrations')
    for(const name of seen.keys()){
        const grants=await rows(`select has_function_privilege('anon',oid,'execute') as anon,
            has_function_privilege('authenticated',oid,'execute') as authenticated
            from pg_proc where pronamespace='public'::regnamespace and proname=$1`,[name])
        assert.deepEqual(grants,[{anon:false,authenticated:!name.startsWith('_')}],name)
    }
    console.log('ACL_OK',...seen.keys())
    return sql.has('20261223233100_codex_bookmark_replay.sql')
}
const {request,prepare,reconnect}=require('./request.cjs')({one,assert})
const save=()=>one('select to_jsonb(g) from game_saves g where player_id=auth.uid()')
async function periodic(runId,payload,req=id(),expected=null){
    const result=await one(`select public.update_play_state($1,$2,(auth.jwt()->>'session_id')::uuid,null,$3)`,
        [req,runId,JSON.stringify(payload)])
    assert.deepEqual([result.request_id,result.success,result.error_code],[req,expected===null,expected])
    return result
}
async function run(name,test,{start=true,separate=false}={}){
    if(!separate) await exec('begin')
    try {
        await exec(read('Tools/CaseCheck/player.sql'))
        if(start){
            await exec("update analytics_preferences set participation_status='accepted',selected_at=now(),notice_version='2026-12-23'")
            await request('start_game',{execution_id:id()},{load:true})
        }
        await test()
        if(!separate) await exec('set constraints all immediate')
        console.log('PASS',name)
    } catch(e){
        console.error('FAIL',name,e.message.slice(0,500),e.where??'')
        process.exitCode=1
    } finally {
        if(separate) await exec('truncate auth.users,auth.sessions,game_events,enhancement_logs,sale_logs,currency_logs,destruction_logs cascade')
        else await exec('rollback')
    }
}
async function main(){
    const [group='all',...extra]=process.argv.slice(2)
    const suites={economyTail:require('./economy-tail.cjs'),
        rules:require('./rule-boundaries.cjs'),codex:require('./codex-boundaries.cjs'),
        buff:require('./buff-boundaries.cjs'),combined:require('./combined-boundaries.cjs'),
        activity:require('./activity-boundaries.cjs'),play:require('./play-boundaries.cjs'),
        window:require('./return-window.cjs'),consent:require('./consent-window.cjs'),
        rotation:require('./consent-rotation.cjs'),endings:require('./consent-endings.cjs')}
    assert(group==='all' || Object.hasOwn(suites,group),'unknown suite')
    const independent=['rotation','endings'].includes(group)
    const guarded=extra.includes('--guarded')
    assert(!guarded || independent,'--guarded requires rotation or endings')
    const timed=extra.includes('--timed')
    assert(!timed || group==='endings' && extra.some(a=>a.startsWith('--reports=')))
    const reports=extra.find(arg=>arg.startsWith('--reports='))
    if(reports) assert.match(reports,/^--reports=[a-f0-9]{7,40}$/)
    const bookmarks=await apply(extra.filter(arg=>arg!=='--guarded' && arg!=='--timed' && arg!==reports))
    const report=file=>{
        if(!reports) return require('../KpiCheck/check.cjs').sql(file)
        assert(['21-samples.sql','24-ending.sql'].includes(file))
        const files=file==='21-samples.sql'?['sample.sql',file]:['sample.sql','period.sql',file]
        return files.map(f=>execFileSync('git',['show',reports.slice(10)+':docs/qa/sql/'+f],
            {cwd:root,encoding:'utf8'})).join('\n')
    }
    for(const [name,suite] of Object.entries(suites)){
        if(group===name || (group==='all' && !['rotation','endings','economyTail'].includes(name))) await suite({run,exec,rows,one,save,request,prepare,reconnect,
            periodic,id,assert,bookmarks,guarded,report,timed,revised:Boolean(reports)})
    }
    for(const t of ['auth.users','auth.sessions','game_runs','game_saves','save_backups','processed_requests','game_events'])
        assert.equal(await one('select count(*) from '+t),0,t+' rollback')
    console.log(independent?'CLEANUP_OK':'ROLLBACK_OK')
}
main().catch(e=>{console.error(e.message,e.where);process.exitCode=1}).finally(()=>db.close())
