// 유물, 시너지, 축복이 최종 강화 확률을 바꿀 때 기록, 미리보기, 실제 판정, KPI가 같은 값을 쓰는지 확인한다.
// 기대 확률은 확정본의 규칙으로 여기서 따로 계산한다. 로컬 메모리 PGlite만 쓴다.
const { PGlite } = require('@electric-sql/pglite')
const { randomUUID } = require('node:crypto')
const assert = require('node:assert/strict')
const { readdirSync } = require('node:fs')
const path = require('node:path')
const { sql, read } = require('./check.cjs')

const root = path.resolve(__dirname, '../..')
const db = new PGlite()
const rows = async (q, p = []) => (await db.query(q, p)).rows
const first = async (q, p) => (await rows(q, p))[0]
const saved = () => first('select * from game_saves')
const near = (actual, expected, text) => assert(Math.abs(actual - expected) < 1e-9, `${text}: ${actual}, 기대 ${expected}`)

async function rpc(name, payload, state) {
    const { response } = await first(`select public.${name}($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4) as response`,
        [randomUUID(), state?.run_id ?? null, state?.save_version ?? null, JSON.stringify(payload)])
    assert(response.success, `${name} ${response.error_code}`)
    return response
}

const b01 = [0, .05, .08, .12, .16, .20], b03 = [0, .10, .20, .30, .40, .50]
const uses = [0, 5, 8, 10, 15, 20]
const buff = (buff_id, level) => ({ instance_id: randomUUID(), buff_id, level, acquired_order: +buff_id[2], elapsed_ms: 0,
    ...(buff_id === 'B02' ? { duration_ms: 60000 } : { granted_uses: uses[level], remaining_uses: uses[level] }) })

// relics는 슬롯 순서다. add와 keep은 유물의 성공 증가와 파괴가 남는 비율, used는 소모해야 하는 축복이다.
const cases = [
    { name: '보정 없음' },
    { name: 'R01', relics: ['R01'], add: .05 },
    { name: 'R06', relics: ['R06'], keep: .75 },
    { name: 'R01·R06', relics: ['R01', 'R06'], add: .05, keep: .75 },
    { name: 'R07 성장 10회', relics: ['R07'], growth: 10, add: .02 },
    { name: 'R07 성장 상한', relics: ['R07'], growth: 90, add: .10 },
    { name: 'R15 옆 R01', relics: ['R15', 'R01'], add: .05 * 1.75 },
    { name: 'S01', relics: ['R01', 'R06', 'R07'], add: .05, keep: .75, synergy: .10, active: ['S01'], triggered: ['S01'] },
    { name: 'S01이 하한 때문에 효과 없음', relics: ['R01', 'R06', 'R07'], growth: 90, add: .15, keep: .75, synergy: .10, active: ['S01'] },
    { name: 'S02는 적용 안 됨', relics: ['R04', 'R10', 'R17'], active: ['S02'] },
    { name: 'S05는 확률에 적용 안 됨', relics: ['R08', 'R14', 'R17'], active: ['S05'] },
    { name: 'S06은 콤보 25에도 적용 안 됨', relics: ['R01', 'R16', 'R20'], combo: 25, add: .05, active: ['S06'] },
    { name: 'SB01~SB04 보존', pending: true },
    { name: 'B01', buffs: [['B01', 2]], used: ['B01'] },
    { name: 'B03', buffs: [['B03', 3]], used: ['B03'] },
    { name: 'B01 다음 B03', buffs: [['B03', 5], ['B01', 1]], used: ['B01', 'B03'] },
    { name: 'B01로 하한이면 B03 보존', buffs: [['B01', 4], ['B03', 5]], used: ['B01'] },
    { name: '이미 하한이면 B01·B03 보존', relics: ['R01', 'R07'], growth: 90, add: .15, buffs: [['B01', 5], ['B03', 5]] },
    { name: 'B02·B04·B05·B06·B08 적용 안 됨', buffs: [['B02', 5], ['B04', 5], ['B05', 5], ['B06', 5], ['B08', 5]] },
    { name: 'S01·B01·B03이 함께 하한', relics: ['R01', 'R06', 'R07'], add: .05, keep: .75, synergy: .10, active: ['S01'], triggered: ['S01'],
        buffs: [['B01', 1], ['B03', 1]] },
    { name: 'R06·B01·B03', relics: ['R06'], keep: .75, buffs: [['B01', 1], ['B03', 1]], used: ['B01', 'B03'] },
]

// 성공 증가를 파괴에서 먼저 빼고 남은 파괴를 줄인다. 두 단계 모두 5% 아래로 내려가지 않는다.
// 0.0001 단위 반올림은 성공에 먼저 하고 파괴는 나머지로 정한다.
const destroyRate = (add, keep) => 1 - Math.round((1 - Math.max(.05, Math.max(.05, .2 - add) * keep)) * 1e4 + 1e-6) / 1e4

function expectedSteps({ add = 0, keep = 1, synergy = 0, buffs = [] }) {
    const level = id => buffs.find(b => b[0] === id)?.[1] ?? 0
    return { base: destroyRate(0, 1), relic: destroyRate(add, keep), synergy: destroyRate(add + synergy, keep),
        buff: destroyRate(add + synergy + b01[level('B01')], keep * (1 - b03[level('B03')])) }
}

async function prepare({ relics = [], growth = 0, combo = 0, pending = false, buffs = [] }) {
    const id = randomUUID()
    const made = buffs.map(([name, level]) => buff(name, level))
    const effects = ['SB01', 'SB02', 'SB03', 'SB04'].map((effect_id, i) => ({ effect_id, source_synergy_id: 'S0' + (i + 2),
        value: [.2, 1, .1, 1][i], target_equipment_id: i === 3 ? id : null }))
    await rows(`update game_saves set relic_state='[]',current_level=99,highest_level=99,current_gold=1000000,current_combo=$1,
        destruction_buffs=$2,pending_effects=$3,play_state=play_state||jsonb_build_object('paused_equipment_id',$4::uuid),
        equipment_state=equipment_state||jsonb_build_object('instance_id',$4::uuid,'current_level',99,'highest_level',99,'equipment_id','EQ-020')`,
    [combo, JSON.stringify(made), JSON.stringify(pending ? effects : []), id])
    for (const [slot, relic] of relics.entries()) await rows('select _relic_equip(player_id,$1,$2,1) from game_saves', [relic, slot])
    if (growth) await rows(`update game_saves set relic_state=(select jsonb_agg(case when x->>'relic_id'='R07'
        then x||jsonb_build_object('growth_count',$1::int) else x end) from jsonb_array_elements(relic_state) x)`, [growth])
    // 한 거래 안에서는 now()가 멈춰 있으므로 강화 간격만 지난 것으로 만든다.
    await rows("update processed_requests set processed_at=processed_at-interval '1 second'")
    return made
}

// 기대 확률의 바로 안쪽과 바깥쪽 난수로 판정해 기록한 확률이 실제로 쓰였는지 본다.
async function attempt(item, outcome) {
    const steps = expectedSteps(item)
    const made = await prepare(item)
    const { preview } = await first("select _enhance_preview(player_id) as preview from game_saves")
    const edge = 1 - steps.buff
    const range = outcome === 'success' ? [edge - .0004, edge - .00001] : [edge + .00001, edge + .0004]
    const seed = await first('select n from seeds where r between $1 and $2 limit 1', range)
    assert(seed, item.name + ' 시드 없음')
    const before = await saved()
    const timed = made.find(b => b.buff_id === 'B02')
    await rows('select setseed($1)', [seed.n / 100000])
    const { result } = await rpc('enhance_final', { equipment_id: before.equipment_state.instance_id, attempt_id: randomUUID(),
        buff_timer: timed ? { instance_id: timed.instance_id, elapsed_ms: 0 } : null }, before)
    assert.equal(result.initial_result, outcome, `${item.name} 경계 판정`)

    const log = await first('select * from enhancement_logs order by event_sequence desc limit 1')
    const zero = ['great_success', 'failure', 'slip', 'great_failure']
    const check = (rates, destroy, text) => {
        near(rates.destroy, destroy, `${item.name} ${text}`)
        near(rates.success, 1 - destroy, `${item.name} ${text}`)
        for (const key of zero) near(rates[key], 0, `${item.name} ${text} ${key}`)
    }
    check(log.base_probabilities, .2, '기본')
    check(log.final_probabilities, steps.buff, '최종')
    check(preview.probabilities, steps.buff, '미리보기')
    assert.deepEqual(log.probability_modifiers.steps.map(s => s.stage), Object.keys(steps))
    for (const step of log.probability_modifiers.steps) check(step, steps[step.stage], step.stage)
    assert.deepEqual([log.probability_modifiers.guaranteed_great, log.probability_modifiers.guaranteed_full], [false, false])
    assert.deepEqual([log.is_final, +log.actual_cost, log.free_source], [true, 0, 'final_enhance'])

    // 확률을 바꾼 축복만 한 번 소모한다.
    const name = id => made.find(b => b.instance_id === id).buff_id
    const used = item.used ?? []
    assert.deepEqual(log.triggered_effects.buffs.map(name).sort(), used, item.name)
    assert.deepEqual(log.active_effects.buffs.map(b => b.buff_id), made.map(b => b.buff_id).sort())
    assert.deepEqual(log.active_effects.synergies, item.active ?? [], item.name)
    const events = await rows("select event_type,content_id,event_data from game_events where request_id=$1 and event_source='server'", [log.request_id])
    const of = type => events.filter(e => e.event_type === type)
    assert.deepEqual(of('buff_consumed').map(e => e.content_id).sort(), used, item.name)
    for (const e of of('buff_consumed')) assert.equal(e.event_data.before_uses - e.event_data.after_uses, 1)
    const triggered = of('synergy_triggered').filter(e => e.event_data.rate_delta)
    assert.deepEqual(triggered.map(e => e.content_id), item.triggered ?? [], item.name)
    // 시너지의 기여는 유물과 축복을 그대로 두고 그 시너지만 뺀 확률과의 차이다.
    const without = expectedSteps({ ...item, synergy: 0 }).buff
    for (const e of triggered) near(e.event_data.rate_delta.destroy, steps.buff - without, item.name)
    assert.equal(of('synergy_triggered').filter(e => e.event_data.consumed).length, 0)
    assert.deepEqual(of('relic_amplified').map(e => e.content_id), item.relics?.includes('R15') ? ['R01'] : [])
    if (item.pending) assert.deepEqual(log.triggered_effects.synergy, [])
    return steps.buff
}

async function main() {
    const begun = performance.now()
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    const dir = 'supabase/migrations/'
    for (const file of readdirSync(path.join(root, dir)).filter(f => f.endsWith('.sql')).sort()) await db.exec(read(dir + file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    await db.exec(`update player_progress set tutorial_state='{"completed":["T01"]}'`)
    await db.exec('create temp table seeds as select n,(select random() from setseed(n/100000.0)) as r from generate_series(1,100000) n')
    await db.exec('begin')
    await rpc('update_analytics_participation', { status: 'accepted', sequence: 1, notice_version: '2026-12-23' })
    await rpc('start_game', { execution_id: randomUUID() })
    let expected = 0
    for (const item of cases) {
        // 성공하면 회차가 끝나므로 되돌리고, 파괴 쪽은 남겨 KPI 합계에 쓴다.
        await db.exec('savepoint case_start')
        await attempt(item, 'success')
        await db.exec('rollback to case_start; release case_start')
        expected += await attempt(item, 'destroy')
    }
    const report = (await rows(sql('26-probability.sql'))).filter(r => r.is_final)
    const of = result => report.find(r => r.result === result)
    assert.deepEqual([...new Set(report.map(r => r.distribution))], ['regular'])
    assert.deepEqual([of('destroy').attempts, of('destroy').actual], [cases.length, cases.length])
    near(+of('destroy').expected, expected, 'KPI 기대 파괴')
    near(+of('success').expected, cases.length - expected, 'KPI 기대 성공')
    await db.exec('rollback')
    console.log(`final rates OK 조합 ${cases.length}가지, 판정 ${cases.length * 2}회, KPI 기대 파괴 ${expected.toFixed(4)}건`)
    console.log(Math.round(performance.now() - begun), 'ms')
}

main().catch(e => {
    console.error(e.stack, e.where ?? '', e.detail ?? '')
    process.exitCode = 1
}).finally(() => db.close())
