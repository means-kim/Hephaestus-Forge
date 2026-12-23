// 최종 강화의 결과별 기록과 +99 판매를 실제 RPC로 만들고 저장·응답·KPI를 맞춘다. 로컬 메모리 PGlite만 쓴다.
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
const tables = ['game_events', 'enhancement_logs', 'destruction_logs', 'sale_logs', 'currency_logs']
const outcomes = { success: [.18, .22], destroy: [.96, .99] }
let sent = []
let cursor = 0

const call = async (name, payload, state, id) => (await first(
    `select public.${name}($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4) as response`,
    [id, state?.run_id ?? null, state?.save_version ?? null, JSON.stringify(payload)])).response

// 마지막으로 본 뒤에 서버가 남긴 행만 읽는다.
async function fresh() {
    const added = {}
    for (const t of tables)
        added[t] = await rows(`select * from ${t} where event_source='server' and event_sequence>$1 order by event_sequence`, [cursor])
    cursor = (await first('select last_value from analytics_server_sequence')).last_value
    return added
}
const size = added => Object.values(added).reduce((n, list) => n + list.length, 0)

// 요청을 보내고 남은 행을 돌려준다. 바로 다시 보내면 같은 응답이고 행이 늘지 않아야 한다.
async function act(name, payload, error = null) {
    await fresh()
    const before = await saved(), id = randomUUID()
    const response = await call(name, payload, before, id)
    assert.equal(response.error_code, error, name)
    const added = await fresh()
    assert.deepEqual(await call(name, payload, before, id), response)
    assert.equal(size(await fresh()), 0, name + ' 재전송')
    sent.push([name, payload, before, id, response])
    return { result: response.result, added, before, after: await saved() }
}

const consent = async (status, sequence) =>
    assert((await call('update_analytics_participation', { status, sequence, notice_version: '2026-12-23' }, null, randomUUID())).success)
const start = async () => assert((await call('start_game', { execution_id: randomUUID() }, null, randomUUID())).success)

async function enhance(outcome) {
    // 한 거래 안에서는 now()가 멈춰 있으므로 강화 간격만 지난 것으로 만든다.
    await rows("update processed_requests set processed_at=processed_at-interval '1 second'")
    // 한 번의 난수로 판정이 정해지므로 원하는 구간의 시드를 고른다.
    await rows(`select setseed(n/1000.0) from generate_series(1,1000) n
        where (select random() from setseed(n/1000.0)) between $1 and $2 limit 1`, outcomes[outcome])
    const { equipment_state: item, current_level: level } = await saved()
    const payload = { equipment_id: item.instance_id, buff_timer: null }
    if (level === 99) return act('enhance_final', { ...payload, attempt_id: randomUUID() })
    return act('enhance_equipment', payload)
}

// 활성 장비만 +98로 맞춘 뒤 실제 강화로 +99에 올린다. 유물과 버프는 사례마다 새로 정한다.
async function reach99(relics = []) {
    await rows(`update game_saves set relic_state='[]',destruction_buffs='[]',current_gold=1000000,current_ether=0,
        current_level=98,highest_level=greatest(highest_level,98),
        equipment_state=equipment_state||'{"current_level":98,"highest_level":98,"equipment_id":"EQ-020"}'`)
    for (const [slot, id] of relics.entries()) await rows('select _relic_equip(player_id,$1,$2,1) from game_saves', [id, slot])
    const hit = await enhance('success')
    assert.equal(hit.after.current_level, 99)
    return hit
}

const types = added => added.game_events.map(e => e.event_type)
const count = (added, type) => types(added).filter(t => t === type).length

// 최종 강화 한 번이 남긴 행을 응답과 맞춘다. 비용이 없으므로 재화 기록은 없어야 한다.
function checkFinal({ result, added, before }, expected) {
    assert.deepEqual([result.is_final, result.initial_result, result.final_result, result.is_destroyed, result.level_after],
        [true, ...expected])
    assert.equal(added.enhancement_logs.length, 1)
    const [log] = added.enhancement_logs
    assert.deepEqual([log.is_final, log.initial_result, log.final_result, log.level_before, log.level_after,
        log.equipment_instance_id, +log.actual_cost, log.destruction_protected, log.drop_protected],
    [true, result.initial_result, result.final_result, 99, result.level_after,
        before.equipment_state.instance_id, 0, result.final_result === 'protected', false])
    const total = Object.values(log.final_probabilities).reduce((a, b) => a + b, 0)
    assert(Math.abs(total - 1) < 1e-9)
    assert.equal(added.currency_logs.length, 0)
    assert.equal(added.sale_logs.length, 0)
    assert.equal(added.destruction_logs.length, +result.is_destroyed)
    if (result.is_destroyed) {
        const [broken] = added.destruction_logs
        assert.deepEqual([broken.destroyed_level, broken.equipment_instance_id, broken.new_initial_level, broken.inherited],
            [99, before.equipment_state.instance_id, result.inherited_level ?? 0, result.inherited_level !== null])
        assert.equal(broken.recovery_details.attempt_event_id, log.event_id)
    }
    const isClear = +result.is_cleared
    assert.deepEqual(['run_clear', 'run_end', 'milestone_reached'].map(t => count(added, t)), [isClear, isClear, isClear])
}

function checkSale({ result, added, before, after }, route, attempts, cost) {
    const [sold] = result.sold
    assert.equal(result.sold.length, 1)
    assert.equal(added.sale_logs.length, 1)
    const [log] = added.sale_logs
    assert.deepEqual([log.sale_level, log.sale_source, log.is_auto, log.is_batch, log.equipment_instance_id, log.equipment_attempts,
        +log.equipment_total_cost, +log.final_price, log.gold_after - log.gold_before],
    [sold.level, route, false, false, sold.equipment_id, attempts, cost, sold.gold, after.current_gold - before.current_gold])
    const gold = added.currency_logs.filter(c => c.currency_type === 'gold')
    assert.deepEqual(gold.map(c => [c.change_type, +c.delta_amount]), sold.gold > 0 ? [['sale', result.total_gold]] : [])
    assert.equal(added.enhancement_logs.length + added.destruction_logs.length, 0)
    return +result.total_gold
}

const sellActive = async () => act('sell_equipment', { equipment_id: (await saved()).equipment_state.instance_id })

async function participating() {
    await consent('accepted', 1)
    await start()
    const sales = []
    let cost = 0
    const paid = hit => { cost = +hit.result.actual_cost; return hit }

    // 두 유물이 한 번씩 막은 뒤 같은 장비를 +99로 판다.
    for (const relic of ['R11', 'R18']) {
        paid(await reach99([relic]))
        const id = (await saved()).equipment_state.instance_id
        for (let n = 0; n < 2; n++) checkFinal(await enhance('destroy'), ['destroy', 'protected', false, 99])
        assert.equal((await saved()).equipment_state.instance_id, id)
        sales.push([cost, checkSale(await sellActive(), 'active', 3, cost)])
    }
    // 보관한 +99는 일괄 판매를 거절하고 한 개씩만 판다.
    paid(await reach99())
    const { instance_id } = (await saved()).equipment_state
    await act('store_equipment', { equipment_id: instance_id, slot_index: 0 })
    assert.equal(size((await act('sell_equipment_batch', { equipment_ids: [instance_id] }, 'INVALID_EQUIPMENT')).added), 0)
    sales.push([cost, checkSale(await act('sell_equipment', { equipment_id: instance_id }), 'stored', 1, cost)])

    // 계승한 장비는 강화하지 않고 팔면 0골드다.
    await reach99(['R08', 'R14', 'R17'])
    const inherited = await enhance('destroy')
    assert(inherited.result.inherited_level > 0)
    checkFinal(inherited, ['destroy', 'destroy', true, 99])
    assert.equal(checkSale(await sellActive(), 'active', 0, 0), 0)

    // 방어 없이 파괴된 뒤 다시 +99에 올라 완성한다.
    await reach99()
    checkFinal(await enhance('destroy'), ['destroy', 'destroy', true, 99])
    await reach99()
    checkFinal(await enhance('success'), ['success', 'success', false, 100])
    assert.equal((await first('select status from game_runs')).status, 'cleared')

    // 회차가 끝난 뒤 앞의 요청을 모두 다시 보내도 기록은 그대로다.
    for (const [name, payload, state, id, response] of sent) assert.deepEqual(await call(name, payload, state, id), response)
    assert.equal(size(await fresh()), 0)
    await kpi(sales)
}

// 위 회차의 수기 기대값: 최종 7회(성공 1, 파괴 판정 6 중 방어 4), 판매 4개(0골드 1개), +99 도달 6회.
async function kpi(sales) {
    const report = async (file, period) => rows(sql(file), period)
    const period = ['2020-01-01', '2100-01-01', null]
    const final = (await report('26-probability.sql')).filter(r => r.is_final)
    const of = name => final.find(r => r.result === name)
    assert.equal(final.length, 6)
    for (const r of final) assert.equal(r.attempts, 7)
    assert.deepEqual(['success', 'destroy'].map(n => [of(n).actual, of(n).after_protection]), [[1, 1], [6, 2]])
    const reached = (await report('23-milestones.sql')).filter(r => r.level >= 99)
    assert.deepEqual(reached.map(r => [r.level, r.reached_runs, r.marked_runs, r.mismatched_runs]), [[99, 1, 1, 0], [100, 1, 1, 0]])
    const recovery = (await report('24-recovery.sql')).filter(r => r.scope === 'all')
    assert.deepEqual(recovery.map(r => [r.pct, r.destructions, r.recovered]).sort((a, b) => a[0] - b[0]), [[50, 2, 2], [80, 2, 2], [100, 2, 2]])
    const [back] = await report('25-return.sql', period)
    assert.deepEqual([back.broken99, back.retries99, back.recovered99].map(Number), [2, 2, 2])
    const [ending] = await report('24-ending.sql', period)
    assert.deepEqual([ending.people, ending.cleared, +ending.cleared_by_n_pct], [1, 1, 100])
    const [money] = await report('27-economy.sql')
    const cost = sales.reduce((n, s) => n + s[0], 0), proceeds = sales.reduce((n, s) => n + s[1], 0)
    assert.deepEqual([money.items, money.zero_cost_items, money.roi_items, money.cost, money.proceeds].map(Number), [4, 1, 3, cost, proceeds])
    assert.equal(+money.by_change.sale.gained, proceeds)
    console.log('KPI OK 판매', JSON.stringify(sales), 'roi_pct', Math.round(money.roi_pct))
}

// 철회 중의 최종 강화와 판매는 남지 않는다. 재참여해도 그 회차는 온전한 표본이 되지 않는다.
async function declined() {
    await consent('accepted', 1)
    await start()
    await reach99()
    await consent('declined', 2)
    assert.equal(size((await enhance('destroy')).added), 0)
    assert.equal(size((await reach99()).added), 0)
    assert.equal(size((await sellActive()).added), 0)
    await consent('accepted', 3)
    for (const [name, payload, state, id, response] of sent) assert.deepEqual(await call(name, payload, state, id), response)
    assert.equal(size(await fresh()), 0)
    await reach99()
    checkFinal(await enhance('success'), ['success', 'success', false, 100])
    const samples = (await rows(sql('21-samples.sql'))).filter(r => r.scope === 'total').map(r => [r.sample, r.runs])
    assert.deepEqual(samples, [['partial', 1]])
    assert.deepEqual(await rows(sql('26-probability.sql')), [])
}

async function main() {
    const begun = performance.now()
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    const dir = 'supabase/migrations/'
    for (const file of readdirSync(path.join(root, dir)).filter(f => f.endsWith('.sql')).sort()) await db.exec(read(dir + file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    // 첫 강화의 튜토리얼 보정을 뺀다.
    await db.exec(`update player_progress set tutorial_state='{"completed":["T01"]}'`)
    for (const run of [participating, declined]) {
        sent = []
        await db.exec('begin')
        await run()
        await db.exec('rollback')
        console.log(run.name, 'OK')
    }
    console.log(Math.round(performance.now() - begun), 'ms')
}

main().catch(e => {
    console.error(e.stack, e.where ?? '', e.detail ?? '')
    process.exitCode = 1
}).finally(() => db.close())
