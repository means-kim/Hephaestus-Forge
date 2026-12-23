// SAV-TC-11. 실제 로그인 없이 주기 저장과 이탈이 겹쳤을 때의 시간 누계만 확인한다.
const {PGlite}=require('@electric-sql/pglite')
const assert=require('node:assert/strict')
const fs=require('node:fs')
const path=require('node:path')
const {randomUUID}=require('node:crypto')

async function main(db){
    const dir=path.resolve(__dirname,'../../supabase/migrations')
    const names=['_play_read_ms','_play_save_time']
    const sql=fs.readdirSync(dir).filter(f=>f.endsWith('.sql')).sort().map(f=>fs.readFileSync(path.join(dir,f),'utf8'))
    // 외래 키가 필요한 계정·회차 대신 이 두 함수가 접근하는 열만 메모리에 만든다.
    await db.exec(`create table public.game_runs(run_id uuid primary key,started_at timestamptz,elapsed_ms bigint,active_ms bigint);
        create table public.player_statistics(player_id uuid primary key,total_play_ms bigint);`)
    for(const name of names){
        const pattern=new RegExp('create (?:or replace )?function public[.]'+name+'[(][^]*?end [$][$];','gi')
        const definitions=sql.flatMap(body=>body.match(pattern)??[])
        assert(definitions.length>0,name)
        await db.exec(definitions.at(-1))
    }
    const player=randomUUID()
    const run=randomUUID()
    for(const samples of [[5000,5000,10000],[5000,9000,14000],[5000,10000,5000]]){
        await db.exec('begin')
        try {
            await db.query("insert into public.game_runs values($1,now()-interval '30 seconds',0,0)",[run])
            await db.query('insert into public.player_statistics values($1,0)',[player])
            let expected=0
            const totals=[]
            for(const ms of samples){
                await db.query('select public._play_save_time($1,$2,$3)',[player,run,JSON.stringify({elapsed_ms:ms,active_ms:ms})])
                expected=Math.max(expected,ms)
                const {rows}=await db.query(`select elapsed_ms,active_ms,total_play_ms
                    from public.game_runs cross join public.player_statistics`)
                assert.deepEqual(rows,[{elapsed_ms:expected,active_ms:expected,total_play_ms:expected}])
                totals.push(rows[0].total_play_ms)
            }
            console.log('PASS',samples,'=>',totals)
        } finally {await db.exec('rollback')}
    }
    const {rows}=await db.query('select (select count(*) from game_runs)+(select count(*) from player_statistics) as n')
    assert.equal(rows[0].n,0)
    console.log('ROLLBACK_OK')
}

const db=new PGlite()
main(db).catch(e=>{console.error(e.message);process.exitCode=1}).finally(()=>db.close())
