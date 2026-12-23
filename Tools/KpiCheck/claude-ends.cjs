// 회차가 끝나는 다섯 가지 길을 실제 RPC로 만들고 KPI마다 한 번만 잡히는지 확인한다. 로컬 메모리 PGlite만 쓴다.
const { PGlite } = require('@electric-sql/pglite')
const { randomUUID } = require('node:crypto')
const assert = require('node:assert/strict')
const { readdirSync } = require('node:fs')
const { sql, read } = require('./check.cjs')

const db = new PGlite()
const rows = async (q, p = []) => (await db.query(q, p)).rows
const first = async (q, p) => (await rows(q, p))[0]
const saved = () => first('select * from game_saves')
const gaps = []

async function rpc(name, payload, state = {}) {
    const { response } = await first(
        `select public.${name}($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4) as response`,
        [randomUUID(), state.run_id ?? null, state.save_version ?? null, JSON.stringify(payload)])
    assert(response.success, `${name} ${response.error_code}`)
    return response
}
// 화면을 새로 열 때마다 실행 ID가 바뀐다.
let execution_id = randomUUID()
const reopen = () => { execution_id = randomUUID() }
const load = mode => rpc('load_game', { mode, execution_id })
const save = state => rpc('update_play_state', { play_time: { elapsed_ms: 5000, active_ms: 3000 } }, state)

// 앞 회차를 옛날로 밀어 회차의 순서와 간격을 만든다. 행의 개수와 내용은 그대로다.
async function age(interval) {
    await rows('update game_runs set started_at=started_at-$1::interval,ended_at=ended_at-$1::interval', [interval])
    for (const table of ['game_events', 'enhancement_logs', 'currency_logs', 'destruction_logs', 'sale_logs'])
        await rows(`update ${table} set occurred_at=occurred_at-$1::interval`, [interval])
}

async function hit(level, [low, high] = [.18, .22]) {
    const id = randomUUID()
    const item = { instance_id: id, current_level: level, highest_level: level, equipment_id: 'EQ-' + String(1 + Math.floor(level / 5)).padStart(3, '0') }
    await rows(`update game_saves set current_level=$1,highest_level=greatest(highest_level,$1),current_gold=1000000,
        destruction_buffs='[]',equipment_state=equipment_state||$2::jsonb,
        play_state=play_state||jsonb_build_object('paused_equipment_id',$3::uuid)`, [level, JSON.stringify(item), level === 99 ? id : null])
    await rows(`select setseed(n/1000.0) from generate_series(1,1000) n
        where (select random() from setseed(n/1000.0)) between $1 and $2 limit 1`, [low, high])
    const payload = { equipment_id: id, buff_timer: null, play_time: null }
    if (level !== 99) return (await rpc('enhance_equipment', payload, await saved())).result
    return (await rpc('enhance_final', { ...payload, attempt_id: randomUUID() }, await saved())).result
}

// 이어하기를 거치지 않고 새 게임을 고르면 진행 중인 회차의 ID와 버전을 함께 보낸다.
async function start() {
    const state = await saved()
    await rpc('start_game', { execution_id }, state?.ending_phase === null ? state : {})
    await rows("update game_runs set started_at=started_at-interval '1 minute' where ended_at is null")
    return saved()
}

const ends = {
    async abandoned() {
        // 골드가 없고 에테르만 있으면 회생 안내에서 포기할 수 있다.
        await hit(10)
        await db.exec('update game_saves set current_gold=0,current_ether=300')
        await load('check')
        await rpc('finish_run', { play_time: null }, await saved())
    },
    async game_over() {
        await hit(10)
        await db.exec(`update game_saves set current_gold=0,current_ether=0,current_level=0,
            equipment_state=equipment_state||'{"current_level":0,"equipment_id":"EQ-001"}'`)
        await load('sync')
    },
    // 결과를 보지 않고 탭을 닫아도 클리어는 이미 확정된다.
    async cleared() { assert.equal((await hit(99)).is_cleared, true) },
    async replaced() { await hit(10) },
}

const report = (file, period) => rows(sql(file), period)

async function main() {
    const begun = performance.now()
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    for (const file of readdirSync('supabase/migrations').filter(f => f.endsWith('.sql')).sort()) await db.exec(read('supabase/migrations/' + file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    await db.exec("update analytics_preferences set participation_status='accepted',selected_at=now()-interval '9 days',notice_version='2026-12-23'")

    for (const finish of Object.values(ends)) {
        await save(await start())
        await finish()
        await age('10 minutes')
    }
    // 마지막 회차는 첫 저장 뒤 탭을 닫는다. 서버에는 아무 신호도 오지 않는다.
    await save(await start())
    const expected = { abandoned: 1, game_over: 1, cleared: 1, replaced: 1, in_progress: 1 }
    const { a, b } = await first("select now()-interval '2 days' as a,now()+interval '25 hours' as b")
    const period = [a, b, b]

    async function each(label) {
        const status = (list, key, pick) => Object.fromEntries(list.filter(pick).map(r => [r[key], r.runs]).sort())
        const sorted = Object.fromEntries(Object.entries(expected).sort())
        assert.deepEqual(status(await report('21-samples.sql'), 'status', r => r.scope === 'detail'), sorted, label + ' 21')
        const total = (await report('21-samples.sql')).filter(r => r.scope === 'total')
        assert.deepEqual(total.map(r => [r.sample, r.people, r.runs]), [['observed', 1, 5]], label + ' 21 합계')
        const play = (await report('22-play.sql')).filter(r => r.phase === 'all')
        assert.deepEqual(Object.fromEntries(play.map(r => [r.reason, r.runs]).sort()),
            Object.fromEntries(Object.entries({ ...expected, completed: 2 }).sort()), label + ' 22')
        const logged = await rows(`select r.status,count(*) filter (where event_type='run_end')::int as ends
            from game_runs r join game_events e using(run_id) group by r.run_id,r.status`)
        for (const r of logged) assert.equal(r.ends, r.status === 'in_progress' ? 0 : 1, `${label} run_end ${r.status}`)
    }

    await each('닫은 직후')
    let [back] = await report('25-return.sql', period)
    assert.deepEqual([back.people, back.lost_people, back.restarted, back.winners, back.continued, back.absent24, back.final_absent], [1, 1, 1, 1, 1, 1, 1])
    const ending = await report('24-ending.sql', period)
    assert.deepEqual(ending.map(r => [r.n, r.cleared]), [[1, 0], [2, 0], [3, 1], [4, 1], [5, 1]])

    // 하루 뒤에 돌아와 이어한다. 같은 회차가 늘지 않고 추정 중단과 재개만 남는다.
    await db.exec('begin')
    await age('25 hours')
    reopen()
    await load('resume')
    await each('하루 뒤 이어하기')
    const resumed = (await report('21-samples.sql')).find(r => r.scope === 'total')
    assert.deepEqual([+resumed.resumes, +resumed.interruptions], [1, 1])
    await db.exec('rollback')
    // 이어하지 않고 새 게임을 고르면 닫았던 회차가 교체로 한 번 끝난다.
    await db.exec('begin')
    await age('25 hours')
    reopen()
    await load('check')
    await start()
    expected.replaced = 2
    const status = (await rows('select status,count(*)::int n from game_runs group by 1 order by 1')).map(r => [r.status, r.n])
    assert.deepEqual(status, [['abandoned', 1], ['cleared', 1], ['game_over', 1], ['in_progress', 1], ['replaced', 2]])
    const play = (await report('22-play.sql')).filter(r => r.phase === 'all')
    assert.equal(play.find(r => r.reason === 'replaced').runs, 2)
    await db.exec('rollback')
    console.log('ends OK 5 endings, closed tab returns and replacements counted once')

    await quitAfterBreak()
    console.log(Math.round(performance.now() - begun), 'ms')
    if (process.argv.includes('--strict') && gaps.length) process.exitCode = 1
}

// 최초 파괴 뒤 5초 만에 탭을 닫고 끝까지 돌아오지 않은 사람은 30초 이내 중단이어야 한다.
async function quitAfterBreak() {
    await db.exec('begin')
    await age('10 days')
    await start()
    let broken
    for (let n = .99; !broken; n -= .02) broken = (await hit(60, [n - .02, n])).is_destroyed
    const { a, b } = await first("select now()-interval '1 hour' as a,now()+interval '25 hours' as b")
    const [r] = await report('25-return.sql', [a, b, b])
    console.log('파괴 직후 이탈', { absent24: r.absent24, final_absent: r.final_absent, base30: r.base30, stopped30: r.stopped30,
        pending30: r.pending30, estimated30: r.estimated30, stopped_pct: r.stopped_pct })
    const isOpen = r.final_absent === 1 && r.base30 === 1 && r.stopped30 === 0
    console.log(`GAP ${isOpen ? 'open' : 'closed'} quit-after-break`)
    if (isOpen) gaps.push('quit-after-break')
    await db.exec('rollback')
}

main().catch(e => { console.error(e); process.exitCode = 1 }).finally(() => db.close())
