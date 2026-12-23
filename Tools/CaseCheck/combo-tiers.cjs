// GF-07. 빈 PGlite에서 실제 버전 전환을 사이에 두고 기존 회차와 새 회차를 조회한다.
const { PGlite } = require('@electric-sql/pglite')
const { randomUUID } = require('node:crypto')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root,file),'utf8')
const dir = 'supabase/migrations/'
const migration = '20261223223000_combo_tiers.sql'
const db = new PGlite()
const one = async (sql, params=[]) => (await db.query(sql,params)).rows[0].value

async function rpc(name, session, payload, current=null) {
    const res = await one(`select public.${name}($1,$2,$3,$4,$5) as value`,
        [randomUUID(),current?.result.run.run_id??null,session,current?.save_version??null,JSON.stringify(payload)])
    assert.equal(res.success,true,name+' '+res.error_code)
    return res
}
const rules = version => one('select public.get_balance_rules($1) as value',[version])
const combo = row => row.system_type==='enhancement' && row.content_id==='enhance_combo_tiers'
const snapshot = () => one(`select jsonb_agg(to_jsonb(b) order by rule_id) as value
    from public.balance_rules b where balance_version_id='0.1.0'`)

function checkTiers(rows, expected) {
    const tiers = rows.filter(combo).map(row=>row.rule_data)
    // ComboTier.Get과 같은 조회로 구간 양쪽과 0행을 검사한다.
    const inputs = [0,1,2,3,4,5,6,7,9,10,19,20,29,30,49,50,51]
    assert.deepEqual(inputs.map(n=>Math.max(...tiers.filter(t=>t.min_combo<=n).map(t=>t.tier))),expected)
}

async function main() {
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    // 로컬 인증 모형에서 RLS가 auth.uid()를 평가할 수 있게 한다.
    await db.exec('grant usage on schema auth to authenticated')
    const files = fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.sql') && f<migration).sort()
    for (const file of files) await db.exec(read(dir+file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    const session = await one("select auth.jwt()->>'session_id' as value")
    const original = await snapshot()
    await db.exec('set role authenticated')
    const old = await rpc('start_game',session,{execution_id:randomUUID()})
    assert.equal(old.result.run.balance_version_id,'0.1.0')
    const before = await rules('0.1.0')
    assert.equal(before.filter(combo).length,5)
    await db.exec('reset role')
    await db.exec(read(dir+migration))
    assert.deepEqual(await snapshot(),original)

    await assert.rejects(db.exec(read('docs/features/game-feel/verify-combo-tiers.sql')),
        {code:'P0001',message:'COMBO_TIERS_OK rollback'})
    await db.exec('set role authenticated')
    const resume = await rpc('load_game',session,{mode:'resume',execution_id:randomUUID()})
    assert.equal(resume.result.run.run_id,old.result.run.run_id)
    assert.equal(resume.result.run.balance_version_id,'0.1.0')
    const previous = await rules(resume.result.run.balance_version_id)
    assert.deepEqual(previous,before)
    checkTiers(previous,[0,0,0,1,1,2,2,3,3,4,4,4,4,4,4,4,4])

    const next = await rpc('start_game',session,{execution_id:randomUUID()},resume)
    assert.notEqual(next.result.run.run_id,old.result.run.run_id)
    assert.equal(next.result.run.balance_version_id,'0.1.1')
    const active = await rules(next.result.run.balance_version_id)
    assert.equal(active.filter(combo).length,7)
    checkTiers(active,[0,1,1,1,1,2,2,2,2,3,3,4,4,5,5,6,6])
    assert.deepEqual(active.filter(r=>!combo(r)),before.filter(r=>!combo(r)))
    assert.deepEqual(await rules('0.1.0'),before)
    // 이전 버전 회차가 없는 별도 인증 사용자에게는 현재 버전만 노출된다.
    await db.exec('reset role')
    await db.exec(read('Tools/CaseCheck/player.sql').replace('case01@','case02@'))
    await db.exec('set role authenticated')
    assert.deepEqual(await rules('0.1.0'),[])
    assert.deepEqual(await rules('0.1.1'),active)
    console.log('GF-07 OK, resume 0.1.0 (5), start 0.1.1 (7), 17 boundaries each,',before.length-5,'other rules unchanged')
}
main().catch(e=>{console.error(e.message,e.where??'');process.exitCode=1}).finally(()=>db.close())
