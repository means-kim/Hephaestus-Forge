const fs = require('node:fs')
const path = require('node:path')
const { isDeepStrictEqual: equal } = require('node:util')
const assert = require('node:assert/strict')
const { PGlite } = require('@electric-sql/pglite')

const root = path.resolve(__dirname,'../..')
const read = file => fs.readFileSync(path.join(root,file),'utf8').replaceAll('\r','')
const name = process.argv[2]
const write = process.argv.includes('--write')
const labels = {enhance:'ENH',currency:'CUR',equipment:'EQ',sell:'SEL',relic:'REL','relic-synergy':'SYN',buff:'BUF',shop:'SHP',storage:'STO'}
const feature = id => 'docs/features/'+id+(id.includes('/')?'':'/')
const json = value => JSON.stringify(value)
const pretty = v => typeof v === 'string' ? v : json(v)

async function main() {
    assert(Object.hasOwn(labels,name))
    const start = performance.now()
    const db = new PGlite()
    const exec = sql => db.exec(sql)
    const rows = async (sql,args=[]) => (await db.query(sql,args)).rows
    const one = async (sql,args) => Object.values((await rows(sql,args))[0])[0]
    const checked = new Map()
    const evidence = new Map()
    const original = read(feature(name)+'spec-original.md')
    const cases = new Map()
    for (const line of original.split('\n')) {
        const [,id,scenario,want] = line.split('|').map(s=>s.trim())
        if (!id?.startsWith(labels[name]+'-') || !/-(EX|TC)-\d+$/.test(id)) continue
        const key = id.split('-').slice(1).join('')
        assert(!cases.has(key), id)
        cases.set(key,{id,scenario,want})
    }

    // 번호가 없는 원본은 절 안의 등장 순서를 그대로 쓴다.
    function section(n,kind,pattern,skip=0) {
        const heading=name==='storage'?'## ':'# '
        const text=original.split(heading+n+'. ')[1].split('\n'+heading)[0]
        text.split('\n').filter(l=>pattern.test(l)).slice(skip).forEach((line,index)=>{
            const num=String(index+1).padStart(2,'0')
            const id=labels[name]+'-'+kind+'-'+num
            const [,condition,result]=line.split('|').map(v=>v.trim())
            cases.set(kind+num,{id,scenario:condition??line.slice(6),want:result??'예'})
        })
    }
    if(name==='relic' || name==='relic-synergy') {
        section(name==='relic'?27:20,'EX',/^\| /,2)
        section(name==='relic'?29:22,'TC',/^- \[ \]/)
    }
    if(name==='shop') {
        section(21,'EX',/^\| /,2)
        assert.equal(cases.size,27)
        section(23,'TC',/^- \[ \]/)
        assert.equal(cases.size,110)
    }
    if(name==='storage') {
        section(18,'EX',/^\| /,2)
        assert.equal(cases.size,22)
        section(20,'TC',/^- \[ \]/)
        assert.equal(cases.size,81)
    }
    if(name==='buff') {
        section(22,'TC',/^- \[ \]/)
        assert.equal(cases.size,54)
        const fixed = read(feature(name)+'spec-fixed.md')
        const expectations=['일반 B05 성공계 100%, SB04·최종에서는 미소모','실제 골드 지불만 적립',
            '재실행 시 B만 제거, SB·R12 유지','확률이 바뀐 효과만 소모','B05는 SB01 사용, SB04는 SB01·SB03 보존',
            '단계·콤보 유지, R07 증가 없음, 한 번 소모','대기 중 정지, 접수 시 효과 고정','같은 실행 유지, 재실행 시 B만 제거, 새 회차 B·SB 초기화',
            '일반·특별 첫 시청 별도, 이후 스킵 가능','P0~P2 설계·구현 범위 확인','슬롯 표시 규칙과 도감 중 타이머 정지']
        for(const [,n,title] of fixed.matchAll(/^## (\d+)\. (.+)$/gm)) {
            if(+n>11) continue
            const num=n.padStart(2,'0')
            cases.set('I'+num,{id:'BUF-I-'+num,scenario:title,want:expectations[n-1]+' (§'+n+')'})
        }
        assert.equal(cases.size,65)
    }
    function record(ids,actual,verdict,change) {
        for (const key of ids.split(' ')) {
            assert(cases.has(key) && !checked.has(key),key)
            checked.set(key,{actual,verdict,change})
        }
    }
    function check(ids,label,actual,expected,change) {
        assert.notEqual(expected,undefined)
        const ok = equal(actual,expected)
        if (!ok) console.error(ids,label,actual,'expected',expected)
        record(ids,label+' → '+pretty(actual)+(ok?'':' (기준 '+pretty(expected)+')'),ok?'통과':'실패',change)
    }
    function unknown(ids,reason,change) { record(ids,reason,'미확인',change) }
    async function verify(file,end) {
        const fileName = feature(file.includes('/')?file:file+'/verify')+'.sql'
        const source = read(fileName)
        await exec('begin; select setseed(0.31)')
        try {
            await exec(source)
            throw Error('missing rollback')
        } catch(e) {
            if (e.message!==end+' rollback'+(file==='relic'?' (v3)':'')) throw e
        } finally { await exec('rollback') }
        evidence.set(file,source)
        console.log(file,end)
    }
    function ref(ids,file,marker,actual,change) {
        assert(evidence.get(file)?.includes(marker),file+' '+marker)
        record(ids,actual+' ('+file+' · '+marker+')','통과',change)
    }
    // 메모리 DB에서만 해당 함수의 난수 입력을 고정한다. 판정식과 경계 비교는 원문 그대로 둔다.
    async function fixed(fn,value) {
        const def = await one('select pg_get_functiondef($1::regprocedure)',[fn])
        assert(def.includes('random()'),fn)
        await exec(def.replaceAll('random()',value))
    }
    const u = 'auth.uid()'
    async function setup() {
        // 일반 강화 효과를 대조하는 계정은 최초 무료 강화(T01)를 이미 마쳤다.
        if (['currency','enhance','relic','relic-synergy','buff'].includes(name)) {
            await exec(`update player_progress set tutorial_state='{"completed":["T01"]}' where player_id=auth.uid()`)
            assert.equal(await one('select _enhance_is_first(auth.uid())'),false)
        }
        const start = await one("select start_game(gen_random_uuid(),null,(auth.jwt()->>'session_id')::uuid,null,jsonb_build_object('execution_id',gen_random_uuid()))")
        assert(start.success, start.error_code)
        const helpers = read(feature('enhance')+'verify.sql').split('do $t$')[0]
        await exec(helpers)
    }
    try {
        await exec(read('Tools/CaseCheck/auth.sql'))
        const dir = 'supabase/migrations/'
        const files = fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.sql')).sort()
        for (const f of files) await exec(read(dir+f)).catch(e=>{console.error(f); throw e})
        await exec(read('Tools/CaseCheck/player.sql'))
        console.log(files.length,'migrations')
        await require('./'+name+'.cjs')({assert,exec,rows,one,verify,ref,check,unknown,fixed,setup,u,cases,original})
    } finally { await db.close() }

    const lines = ['# '+name+' 서버 사례 대조','',
        '[원본](/'+feature(name)+'spec-original.md) · [확정본](/'+feature(name)+'spec-fixed.md) · [시험 방법](../../../Tools/CaseCheck/README.md)','',
        '로컬 PGlite 모의 계정에서 실행했다. 괄호의 검증 파일과 표식은 아래 근거를 가리킨다.','',
        ...[...evidence.keys()].map(f=>'- ['+f+'](/'+feature(f.includes('/')?f:f+'/verify')+'.sql)'),'',
        '| 사례 ID | 조건 | 기대값 | 실제값·근거 | 판정 |','|---|---|---|---|---|']
    const counts = {'통과':0,'실패':0,'미확인':0}
    assert(cases.size>0)
    for (const [key,c] of cases) {
        const result = checked.get(key)
        assert(result,'missing '+key)
        const {actual,verdict,change} = result
        counts[verdict]++
        const expected = change ? change+' (원본 '+c.want+')' : c.want
        lines.push('| '+[c.id,c.scenario,expected,actual,verdict].join(' | ')+' |')
    }
    const file = 'docs/qa/cases/'+name+'.md'
    const text = lines.join('\n')+'\n'
    if (write) {
        fs.mkdirSync(path.dirname(path.join(root,file)),{recursive:true})
        fs.writeFileSync(path.join(root,file),text)
    } else assert(read(file)===text,'판정표가 다릅니다. --write 후 diff 확인')
    const ms = performance.now()-start
    console.log(name,cases.size,counts,Math.round(ms),'ms')
    assert(ms<60000)
    assert.equal(counts['실패'],0)
}

main().catch(e=>{ console.error(e.stack,e.where??''); process.exitCode=1 })
