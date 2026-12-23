// 로컬 메모리 DB만 사용한다. 예: node Tools/KpiCheck/server.cjs run
const {PGlite}=require('@electric-sql/pglite')
const fs=require('node:fs')
const assert=require('node:assert/strict')
const read=f=>fs.readFileSync(f,'utf8')
const name=process.argv[2]
const dir='supabase/migrations/'
const db=new PGlite()
const exec=q=>db.exec(q)
const one=async q=>Object.values((await db.query(q)).rows[0])[0]

async function bench(label) {
    await exec('begin')
    await exec(read('Tools/CaseCheck/player.sql'))
    await exec(`update player_progress set tutorial_state='{"completed":["T01"]}'`)
    await exec("update analytics_preferences set participation_status='accepted',selected_at=now(),notice_version='2026-12-23'")
    const session="(auth.jwt()->>'session_id')::uuid"
    const start=await one(`select start_game(gen_random_uuid(),null,${session},null,jsonb_build_object('execution_id',gen_random_uuid()))`)
    assert(start.success)
    const def=await one("select pg_get_functiondef('_enhance_roll(jsonb)'::regprocedure)")
    await exec(def.replace('random()','0.45::numeric'))
    const hit=`select enhance_equipment(gen_random_uuid(),run_id,${session},save_version,
        jsonb_build_object('equipment_id',equipment_state->'instance_id','buff_timer',null)) from game_saves`
    const times=[]
    for(let i=-4;i<20;i++) {
        await exec('savepoint hit')
        const t=performance.now()
        const result=await one(hit)
        const ms=performance.now()-t
        assert(result.success,result.error_code)
        if(i>=0) times.push(ms)
        await exec('rollback to hit; release hit')
    }
    times.sort((a,b)=>a-b)
    console.log(label,'n=20 mean',(times.reduce((a,b)=>a+b)/20).toFixed(2),'p95',times[18].toFixed(2),'ms')
    if(label==='after') {
        // 로컬에서만 분석 함수를 의도적으로 실패시킨다.
        await exec(`create or replace function public._log_action(u uuid,rid uuid,req uuid,kind text,payload jsonb,b public.game_saves,output jsonb)
            returns void language plpgsql set search_path='' as $$ begin raise exception 'FAULT'; end $$`)
        const result=await one(hit)
        assert(result.success)
        assert.equal(result.save_version,start.save_version+1)
        assert.equal(await one('select current_level from game_saves'),1)
        assert.equal(await one('select current_gold from game_saves'),1000-result.result.actual_cost)
    }
    await exec('rollback')
}
async function main() {
    const begin=performance.now()
    await exec(read('Tools/CaseCheck/auth.sql'))
    const files=fs.readdirSync(dir).filter(f=>f.endsWith('.sql')).sort()
    const target=files.find(f=>f.endsWith('_log_'+name+'.sql'))
    assert(target)
    for(const file of files) {
        if(file===target) await bench('before')
        await exec(read(dir+file))
        if(file===target) break
    }
    await bench('after')
    const expected='LOG_'+name.toUpperCase()+'_OK rollback'
    await assert.rejects(exec(read('docs/features/analytics/verify-log-'+name+'.sql')),e=>{
        if(e.message!==expected) throw e
        return true
    })
    console.log(expected,Math.round(performance.now()-begin),'ms')
    assert(performance.now()-begin<60000)
}
main().catch(e=>{console.error(e.message,e.where,e.position);process.exitCode=1}).finally(()=>db.close())
