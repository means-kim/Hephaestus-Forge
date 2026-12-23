// 클라이언트 DTO → 서버 SQL → KPI 집계의 독립 대조. 로컬 메모리 PGlite만 쓰고 서버에 연결하지 않는다.
// 지켜야 하는 계약은 단언하고, 아직 어긋난 곳은 GAP으로 출력한다. --strict를 주면 GAP이 남았을 때 실패한다.
const { PGlite } = require('@electric-sql/pglite')
const { randomUUID } = require('node:crypto')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { sql, read, reports } = require('./check.cjs')

const root = path.resolve(__dirname, '../..')
const code = 'Assets/01_Script/Analytics/'
const migrationDir = 'supabase/migrations/'
const migrations = fs.readdirSync(path.join(root, migrationDir)).filter(f => f.endsWith('.sql')).sort()
const db = new PGlite()
const rows = async (q, p = []) => (await db.query(q, p)).rows
const first = async (q, p) => (await rows(q, p))[0]
const report = file => rows(sql(file))
const gaps = []

function gap(id, isOpen, text) {
    console.log(isOpen ? 'GAP open  ' : 'GAP closed', id, text)
    if (isOpen) gaps.push(id)
}

// C# 원본에서 JSON 이름과 이벤트 이름을 읽는다. 여기에 옮겨 적으면 코드가 바뀐 것을 알 수 없다.
const jsonNames = file => [...read(code + '4.Domain/' + file).matchAll(/JsonPropertyName\("(\w+)"\)/g)].map(m => m[1])
const eventNames = Object.fromEntries([...read(code + '4.Domain/AnalyticsEventType.cs')
    .matchAll(/public const string (\w+) = "(\w+)"/g)].map(m => [m[1], m[2]]))
const eventFields = jsonNames('AnalyticsEventDto.cs')
const dataFields = jsonNames('AnalyticsEventDataDto.cs')

// 실제 전송과 같은 모양을 만든다. 공통 필드는 null이어도 모두 보내고, data의 null은 보내지 않는다.
function event(type, values = {}, data = null) {
    const made = { event_id: randomUUID(), event_type: type, event_sequence: 1, occurred_at: new Date().toISOString(),
        run_id: null, elapsed_ms: null, active_ms: null, content_id: null, request_id: null, data, ...values }
    assert.deepEqual(Object.keys(made).sort(), [...eventFields].sort())
    for (const key of Object.keys(data ?? {})) assert(dataFields.includes(key), key)
    return made
}

const inRun = (run_id, ms = 0) => ({ run_id, elapsed_ms: ms, active_ms: ms })
const session = "(auth.jwt()->>'session_id')::uuid"

async function call(name, payload, state = {}, req = randomUUID()) {
    const { response } = await first(`select public.${name}($1,$2,${session},$3,$4) as response`,
        [req, state.run_id ?? null, state.save_version ?? null, JSON.stringify(payload)])
    return response
}

async function rpc(name, payload, state, req) {
    const response = await call(name, payload, state, req)
    assert(response.success, name + ' ' + response.error_code)
    return response
}

const submit = (sequence, events) => call('submit_events', { participation_sequence: sequence, events })
const consent = (status, sequence) =>
    rpc('update_analytics_participation', { status, sequence, notice_version: '2026-12-23' })
const statuses = response => response.result.events.map(e => e.reason ?? e.status)
const saved = () => first('select * from game_saves where player_id=auth.uid()')

// RunManager.StartAsync처럼 진행 중인 회차를 교체할 때는 그 회차와 버전을 함께 보낸다.
async function start(replaced) {
    await rpc('start_game', { execution_id: randomUUID() }, replaced)
    return saved()
}

async function gameOver() {
    await rows(`update game_saves set current_gold=0,current_ether=0,current_level=0,
        equipment_state=equipment_state||'{"current_level":0}' where player_id=auth.uid()`)
    await rpc('load_game', { execution_id: randomUUID(), mode: 'sync' })
}

// 튜토리얼 보정 없는 일반 강화 한 번. 요청 ID를 돌려준다.
async function hit() {
    const state = await saved()
    const id = randomUUID()
    await rpc('enhance_equipment', { equipment_id: state.equipment_state.instance_id, buff_timer: null }, state, id)
    return id
}

function attempt(run_id, request_id, index, sentMs, receivedMs, type = 'enhance_equipment') {
    const time = ms => new Date(Date.UTC(2026, 11, 23) + ms).toISOString()
    const data = { request_type: type, attempt_index: index, retry_count: index - 1, sent_at: time(sentMs),
        is_success: receivedMs !== null, is_timeout: receivedMs === null }
    if (receivedMs !== null) Object.assign(data, { received_at: time(receivedMs), latency_ms: receivedMs - sentMs })
    return event('network_request', { ...inRun(run_id), request_id }, data)
}

async function useAccount(claims) {
    await rows("select set_config('request.jwt.claims',$1,false)", [JSON.stringify(claims)])
}

async function addAccount(name) {
    const claims = { sub: randomUUID(), session_id: randomUUID(), role: 'authenticated' }
    await useAccount(claims)
    await rows("insert into auth.users values($1,$2,'{}')", [claims.sub, name + '@example.invalid'])
    await rows('insert into auth.sessions values($1,$2,now(),now())', [claims.session_id, claims.sub])
    await rows('select public.initialize_player($1)', [randomUUID()])
    await rows(`update player_progress set tutorial_state='{"completed":["T01"]}' where player_id=auth.uid()`)
    return claims
}

const total = async sample => (await report('21-samples.sql')).find(r => r.scope === 'total' && r.sample === sample)
const logCount = async () => Number((await first(`select (select count(*) from game_events)
    +(select count(*) from enhancement_logs)+(select count(*) from currency_logs)
    +(select count(*) from network_logs)+(select count(*) from error_logs) as n`)).n)

// 이름과 필드가 양쪽에 모두 있는지, 집계가 읽는 이벤트를 실제로 누가 만드는지 본다.
async function names() {
    const rules = await rows('select t as type,_analytics_event_rule(t) as rule from unnest($1::text[]) t',
        [Object.values(eventNames)])
    assert.deepEqual(rules.filter(r => !r.rule), [])
    const listed = [...read(migrationDir + '20261223110000_analytics_events.sql')
        .matchAll(/^ {4}\('(\w+)', '\{"system"/gm)].map(m => m[1])
    assert.deepEqual(listed.sort(), Object.values(eventNames).sort())
    const serverFields = new Set(rules.flatMap(r => Object.keys(r.rule.fields)))
    assert.deepEqual([...serverFields].sort(), [...dataFields].sort())

    const recorders = ['2.UseCase', '3.Manager'].flatMap(dir => fs.readdirSync(path.join(root, code, dir))
        .filter(f => f.endsWith('.cs')).map(f => read(`${code}${dir}/${f}`))).join('\n')
    const sent = new Set([...recorders.matchAll(/AnalyticsEventType\.(\w+)/g)].map(m => eventNames[m[1]]))
    const kpi = reports.map(f => read('docs/qa/sql/' + f).replace(/--.*$/gm, '')).join('\n')
    const unsent = Object.values(eventNames).filter(n => !sent.has(n))
    console.log('names OK', listed.length, 'types; not sent by client:', unsent.join(', '))
    return unsent.filter(n => kpi.includes(`'${n}'`))
}

// 선택 전 → 참여 → 철회 → 재참여. 같은 묶음과 새 묶음으로 다시 보낸 이벤트는 한 번만 센다.
async function participation() {
    const before = await logCount()
    const early = [event('screen_open', { content_id: 'relic_manage' })]
    assert.equal((await submit(0, early)).error_code, 'ACCESS_DENIED')
    assert.equal(await logCount(), before)

    await consent('accepted', 1)
    const run = await start()
    const batch = [event('shop_open', inRun(run.run_id), { ether: 0 }),
        event('shop_close', inRun(run.run_id, 10), { duration_ms: 10, ether: 0 })]
    assert.deepEqual(statuses(await submit(1, batch)), ['saved', 'saved'])
    const once = await total('observed')
    assert.deepEqual(statuses(await submit(1, batch)), ['duplicate', 'duplicate'])
    const extra = event('codex_open', inRun(run.run_id, 20))
    assert.deepEqual(statuses(await submit(1, [batch[1], extra])), ['duplicate', 'saved'])
    const again = await total('observed')
    assert.deepEqual([again.runs, +again.events, +again.duplicates], [once.runs, +once.events + 1, 0])

    // 철회 전에 만든 묶음은 철회 중에도, 재참여한 뒤에도 받지 않는다.
    const late = [event('codex_close', inRun(run.run_id, 30), { duration_ms: 10 })]
    await consent('declined', 2)
    assert.equal((await submit(1, late)).error_code, 'ACCESS_DENIED')
    // 먼저 보낸 참여가 늦게 도착해도 철회가 유지된다.
    assert.equal((await consent('accepted', 1)).result.participation_status, 'declined')
    await consent('accepted', 3)
    assert.equal((await submit(1, late)).error_code, 'ACCESS_DENIED')
    assert.deepEqual(statuses(await submit(3, late)), ['saved'])
    console.log('participation OK')
}

// 계정을 바꾼 뒤 앞 계정의 묶음, 회차, 이벤트 ID가 섞이지 않는다.
async function accounts() {
    await consent('accepted', 1)
    const runA = await start()
    const eventA = event('codex_open', inRun(runA.run_id))
    await submit(1, [eventA])
    const { analytics_player_id: owner } = await first('select analytics_player_id from game_events where event_id=$1',
        [eventA.event_id])
    const old = await first('select auth.jwt() as claims')

    const claimsB = await addAccount('contractb')
    assert.equal((await submit(0, [event('codex_open')])).error_code, 'ACCESS_DENIED')
    await consent('accepted', 1)
    assert.deepEqual(statuses(await submit(1, [event('codex_open', inRun(runA.run_id)), eventA])), ['INVALID_RUN', 'INVALID_RUN'])
    // 앞 계정의 세션 ID로 보낸 묶음은 새 계정의 토큰으로 통과하지 못한다.
    const { response } = await first('select public.submit_events($1,null,$2,null,$3) as response',
        [randomUUID(), old.claims.session_id, JSON.stringify({ participation_sequence: 1, events: [event('codex_open')] })])
    assert.equal(response.success, false)
    await start()
    const sample = await total('observed')
    assert.deepEqual([sample.people, sample.runs], [2, 2])
    const kept = await first('select count(*)::int as n,min(analytics_player_id::text) as owner from game_events where event_id=$1',
        [eventA.event_id])
    assert.deepEqual(kept, { n: 1, owner })
    assert.notEqual(claimsB.sub, old.claims.sub)
    console.log('accounts OK')
}

// 회차가 끝난 뒤의 닫힘은 회차 없이 오고, 회차 통계와 섞이지 않는다.
async function ending() {
    await consent('accepted', 1)
    const run = await start()
    await submit(1, [event('screen_open', { ...inRun(run.run_id), content_id: 'relic_manage' })])
    await gameOver()
    const before = await total('observed')
    const tail = [event('screen_close', { content_id: 'relic_manage' }, { duration_ms: 5 }), event('return_title')]
    assert.deepEqual(statuses(await submit(1, tail)), ['saved', 'saved'])
    assert.deepEqual(statuses(await submit(1, tail)), ['duplicate', 'duplicate'])
    assert.deepEqual(await total('observed'), before)
    const unlinked = (await report('21-samples.sql')).find(r => r.scope === 'unlinked')
    assert.deepEqual([+unlinked.events, +unlinked.duplicates], [2, 0])
    const ends = await first("select count(*)::int as n from game_events where event_type='run_end' and run_id=$1", [run.run_id])
    assert.equal(ends.n, 1)
    console.log('run end OK')
}

// 1회차에서 안내를 모두 끝낸 사람의 완료율. 클라이언트는 tutorial_completed를 만들지 않는다.
async function tutorial(unsentInKpi) {
    await consent('accepted', 1)
    const run = await start()
    const steps = Array.from({ length: 14 }, (_, i) => 'T' + String(i + 1).padStart(2, '0'))
    const events = steps.map((id, i) => event('tutorial_step_completed', { ...inRun(run.run_id, i), content_id: id }, { duration_ms: 1 }))
    assert(statuses(await submit(1, events)).every(s => s === 'saved'))
    const [row] = await report('27-actions.sql')
    assert.equal(row.first_runs, 1)
    gap('tutorial-pct', +row.tutorial_pct !== 100,
        `T01~T14를 모두 끝낸 1명: tutorial_pct=${+row.tutorial_pct} (기대 100). 보내지 않는데 집계가 읽는 이름: ${unsentInKpi.join(', ')}`)
}

// 실제 입력에는 request_id가 없다. 원본에는 간격이 있지만 26은 강화 행과 잇지 못한다.
async function inputInterval() {
    await consent('accepted', 1)
    const run = await start()
    await hit()
    const source = read(code + '2.UseCase/RecordEnhanceInputUseCase.cs')
    const hasRequest = !/MouseEnhance, null, data, null\)/.test(source)
    const inputs = [event('mouse_enhance', inRun(run.run_id)), event('mouse_enhance', inRun(run.run_id, 180), { interval_ms: 180 })]
    assert.deepEqual(statuses(await submit(1, inputs)), ['saved', 'saved'])
    const result = await report('26-probability.sql')
    assert.equal(result[0].attempts, 1)
    const raw = await first("select count(*)::int as n from game_events where event_data ? 'interval_ms'")
    assert.equal(raw.n, 1)
    gap('input-interval', !hasRequest && result.every(r => r.input_samples === 0),
        `간격 원본 ${raw.n}건: input_samples=${result[0].input_samples}, mean_input_ms=${result[0].mean_input_ms}`)
}

// 첫 전송의 기록이 없으면 남은 전송만으로 응답 시간을 잰다. attempt_index로 누락을 알 수 있다.
async function missingAttempt() {
    await consent('accepted', 1)
    const run = await start()
    const request = randomUUID()
    const sends = [attempt(run.run_id, request, 1, 0, null), attempt(run.run_id, request, 2, 9000, 9100)]
    // 일부만 도착한 경우를 먼저 보고, 같은 요청을 마저 보내 완전한 값과 비교한다.
    await submit(1, [sends[1]])
    const [part] = await report('26-network.sql')
    await submit(1, sends)
    const [full] = await report('26-network.sql')
    assert.deepEqual([full.requests, +full.sends, +full.mean_ms], [1, 2, 9100])
    // 고친 뒤에는 행이 없거나 지연이 NULL이어야 한다.
    const wrong = part !== undefined && part.mean_ms !== null
    gap('missing-attempt', wrong,
        `두 번 보낸 요청에서 첫 기록만 누락: sends=${part?.sends}, retries=${part?.retries}, mean_ms=${part?.mean_ms == null ? 'NULL' : +part.mean_ms} (완전하면 2, 1, 9100)`)
}

// 참여 전에 끝난 회차와 참여 전에 하다가 교체한 회차를 같은 기준으로 다루는지 본다.
async function beforeConsent() {
    async function secondRun(isFinished) {
        await db.exec('savepoint case_start')
        const old = await start()
        await hit()
        if (isFinished) await gameOver()
        assert.equal(await logCount(), 0)
        await consent('accepted', 1)
        await start(isFinished ? undefined : await saved())
        const logged = await rows('select event_type,event_data from game_events where run_id=$1 order by event_sequence', [old.run_id])
        const detail = (await report('21-samples.sql')).filter(r => r.scope === 'detail')
        const isFirst = detail.find(r => r.sample === 'observed').is_first
        await db.exec('rollback to case_start; release case_start')
        return { logged, isFirst }
    }
    const finished = await secondRun(true)
    const replaced = await secondRun(false)
    assert.deepEqual(finished.logged, [])
    const end = replaced.logged.find(e => e.event_type === 'run_end')
    const attempts = end?.event_data.statistics?.attempt_count
    gap('pre-consent-run-end', attempts > 0,
        `참여 전 회차에 남은 기록: ${replaced.logged.map(e => e.event_type).join(', ') || '없음'}, 참여 전 강화 횟수 ${attempts}`)
    gap('first-run-basis', finished.isFirst !== replaced.isFirst,
        `참여 후 첫 회차의 is_first: 앞 회차가 끝났으면 ${finished.isFirst}, 교체했으면 ${replaced.isFirst}`)
}

const logTables = ['game_events', 'enhancement_logs', 'sale_logs', 'currency_logs', 'destruction_logs']
// 참여 상태와 무관하게 같은 순서로 재현되는 난수다.
let seed = 20261223
const pick = n => (seed = (seed * 48271) % 2147483647) % n
const inventory = state => state.inventory_state.map(e => e.instance_id)

// 활성 장비를 원하는 단계로 맞춘다. 판매와 보관에 필요한 단계를 확률에 맡기지 않는다.
async function setLevel(level) {
    await rows(`update game_saves set current_level=$1,highest_level=greatest(highest_level,$1),
        equipment_state=equipment_state||jsonb_build_object('current_level',$1::int,'highest_level',$1::int,
            'equipment_id','EQ-'||lpad(($1::int/5+1)::text,3,'0')) where player_id=auth.uid()`, [level])
}

// 유물·판매·장비 요청 하나를 만든다. 지금 상태에서 할 수 없으면 null이다.
async function action(kind) {
    // 목표 바로 아래에서 강화해야 자동 보관과 자동 판매가 일어난다.
    const progress = await first('select target_enabled,target_level from player_progress where player_id=auth.uid()')
    if (['enhance', 'store', 'sell', 'swap'].includes(kind))
        await setLevel(kind === 'enhance' && progress.target_enabled ? progress.target_level - 1 : 20 + pick(40))
    // 한 거래 안에서는 now()가 멈춰 있으므로 강화 간격만 지난 것으로 만든다.
    await rows("update processed_requests set processed_at=processed_at-interval '1 second' where player_id=auth.uid()")
    const balance = pick(4) ? [1000000 + pick(1000), 100 + pick(50)] : [99999999990, 998]
    await rows('update game_saves set current_gold=$1,current_ether=$2 where player_id=auth.uid()', balance)
    const state = await saved()
    const active = state.equipment_state.instance_id
    const stored = state.inventory_state[0]
    const shop = { shop_version: state.shop_state.shop_version }
    const product = state.shop_state.products.find(p => !p.is_purchased)
    const empty = [0, 1, 2, 3, 4].find(i => !state.inventory_state.some(e => e.slot_index === i))
    if (kind === 'enhance') {
        const timed = state.destruction_buffs.find(b => b.duration_ms)
        const buff_timer = timed ? { instance_id: timed.instance_id, elapsed_ms: timed.elapsed_ms } : null
        return ['enhance_equipment', { equipment_id: active, buff_timer }]
    }
    if (kind === 'sell') return ['sell_equipment', { equipment_id: active }]
    if (kind === 'target') return ['update_target_level', pick(5) ? { target_level: 21 + pick(40), is_enabled: true }
        : { target_level: null, is_enabled: false }]
    if (kind === 'refresh') return ['refresh_shop', shop]
    if (kind === 'store') return empty === undefined
        ? ['store_equipment', { equipment_id: active, slot_index: stored.slot_index, sell_equipment_id: stored.instance_id }]
        : ['store_equipment', { equipment_id: active, slot_index: empty }]
    if (kind === 'buy') return product && ['purchase_relic', { ...shop, slot_index: product.slot_index, relic_id: product.relic_id,
        replace_relic_slot: state.relic_state.length === 5 ? pick(5) : null }]
    if (!stored) return null
    if (kind === 'swap') return ['swap_equipment', { equipment_id: stored.instance_id, slot_index: stored.slot_index }]
    if (kind === 'sellStored') return ['sell_equipment', { equipment_id: stored.instance_id }]
    return ['sell_equipment_batch', { equipment_ids: inventory(state) }]
}

const lastSequence = async () => (await first('select last_value from analytics_server_sequence')).last_value
const logged = async after => Object.fromEntries(await Promise.all(logTables.map(async t =>
    [t, await rows(`select * from ${t} where event_source='server' and event_sequence>$1 order by event_sequence`, [after])])))

// 한 요청이 남긴 행을 저장 전후의 잔액과 응답에 맞춘다.
function compare(name, before, after, result, now) {
    for (const unit of ['gold', 'ether']) {
        let balance = +before['current_' + unit]
        for (const row of now.currency_logs.filter(r => r.currency_type === unit)) {
            assert.equal(+row.amount_before, balance, `${name} ${unit} ${row.change_type}`)
            balance += +row.delta_amount
            assert.equal(+row.amount_after, balance)
        }
        assert.equal(balance, +after['current_' + unit], `${name} ${unit} 최종 잔액`)
    }
    const count = type => now.game_events.filter(e => e.event_type === type).length
    const sale = result.sold ? result : result.sale ?? result.auto_action?.sale
    assert.equal(now.sale_logs.length, sale?.sold.length ?? 0, name)
    if (sale) {
        assert.equal(now.sale_logs.reduce((n, r) => n + +r.final_price, 0), +sale.total_gold + +sale.gold_overflow)
        for (const row of now.sale_logs) assert.equal(row.gold_after - row.gold_before, +sale.total_gold)
        assert.deepEqual(now.sale_logs.map(r => r.equipment_instance_id).sort(), sale.sold.map(x => x.equipment_id).sort())
    }
    const isStored = result.auto_action?.type === 'stored'
    assert.deepEqual({ hits: now.enhancement_logs.length, bought: count('relic_purchase'), removed: count('relic_remove'),
        stored: count('equipment_store'), auto: count('target_auto_store'), swapped: count('equipment_swap'), bulk: count('equipment_batch_sell'),
        full: count('inventory_full') }, { hits: +(name === 'enhance_equipment'), bought: +(name === 'purchase_relic'),
        removed: +Boolean(result.replaced_relic_id), stored: +(name === 'store_equipment'), auto: +isStored,
        swapped: +(name === 'swap_equipment'), bulk: +(name === 'sell_equipment_batch'),
        full: +(before.inventory_state.length < 5 && after.inventory_state.length === 5) }, name)
}

// 참여를 유지한 구간에서 저장으로 센 값과 KPI가 같아야 한다. 시작 골드 1,000은 KPI의 획득에 들어간다.
async function economy(sum) {
    const [money] = await report('27-economy.sql')
    const [actions] = await report('27-actions.sql')
    assert.deepEqual({ gold: money.gained - money.spent, items: +money.items, bought: +actions.purchases, removed: +actions.removals },
        { ...sum, gold: sum.gold + 1000 })
    console.log('economy OK', JSON.stringify(sum))
}

// 유물 구매·교체, 네 가지 판매, 보관·교체를 무작위로 이어 하며 참여와 철회를 오간다.
async function transactions(isToggling, required) {
    let sequence = 1, isAccepted = true
    await consent('accepted', sequence)
    await start()
    const done = {}, kinds = ['enhance', 'enhance', 'enhance', 'store', 'store', 'store', 'sell', 'swap', 'target', 'target', 'refresh', 'buy', 'buy', 'sellStored', 'bulk']
    let old = [], cursor = await lastSequence()
    const fresh = async () => {
        const now = await logged(cursor)
        cursor = await lastSequence()
        return now
    }
    const isEmpty = now => Object.values(now).every(list => list.length === 0)
    const sum = { gold: 0, items: 0, bought: 0, removed: 0 }
    for (let i = 0; i < 160; i++) {
        if (isToggling && i % 20 === 19) {
            isAccepted = !isAccepted
            await consent(isAccepted ? 'accepted' : 'declined', ++sequence)
            // 상태가 바뀐 뒤 앞 구간의 요청을 다시 보내도 새로 남기거나 지우지 않는다.
            for (const [name, payload, state, id, response] of old) assert.deepEqual(await call(name, payload, state, id), response)
            assert(isEmpty(await fresh()), '참여 상태를 바꾼 뒤의 재전송')
            old = []
        }
        // 뒤 절반은 보관 장비를 팔지 않아 만석에서 자동 판매가 일어나게 한다.
        const kind = kinds[pick(kinds.length - (i < 80 ? 0 : 2))]
        const made = await action(kind)
        if (!made) continue
        const before = await saved(), id = randomUUID()
        await rows('select setseed($1)', [pick(1000) / 1000])
        const response = await call(...made, before, id)
        const now = await fresh(), after = await saved()
        old.push([...made, before, id, response])
        const total = logTables.reduce((n, t) => n + now[t].length, 0)
        if (!response.success || !isAccepted) assert.equal(total, 0, made[0])
        else {
            compare(made[0], before, after, response.result, now)
            sum.gold += after.current_gold - before.current_gold
            sum.items += now.sale_logs.length
            sum.bought += +(made[0] === 'purchase_relic')
            sum.removed += +Boolean(response.result.replaced_relic_id)
        }
        assert.deepEqual(await call(...made, before, id), response)
        assert(isEmpty(await fresh()), made[0] + ' 재전송')
        const auto = response.result?.auto_action?.type
        const label = [isAccepted ? 'on' : 'off', kind, auto, response.result?.replaced_relic_id && 'replace', response.error_code].filter(Boolean).join(':')
        done[label] = (done[label] ?? 0) + 1
        if (after.ending_phase) await start()
    }
    // 난수가 바뀌어 중요한 경로를 지나지 않으면 통과로 보지 않는다.
    for (const label of required) assert(done[label], label + ' 경로를 시험하지 못함')
    if (!isToggling) await economy(sum)
    console.log('transactions OK', isToggling ? '참여·철회 반복' : '계속 참여', JSON.stringify(done))
}

// 철회 중에 판 골드는 기록이 없다. 강화와 달리 저장 횟수와 대조하지 않아 온전한 표본으로 집계된다.
async function saleWhileDeclined() {
    await consent('accepted', 1)
    await start()
    const sell = async () => {
        await setLevel(30)
        const state = await saved()
        return rpc('sell_equipment', { equipment_id: state.equipment_state.instance_id }, state)
    }
    await sell()
    await consent('declined', 2)
    const hidden = (await sell()).result.total_gold
    await consent('accepted', 3)
    await sell()
    const [money] = await report('27-economy.sql')
    const breaks = await first(`select count(*)::int as n from (select amount_before,lag(amount_after) over w as prior from currency_logs
        where currency_type='gold' window w as (partition by run_id order by event_sequence)) x where amount_before<>prior`)
    assert.equal(breaks.n, 1)
    gap('economy-consent-gap', money !== undefined && money.gained - money.spent !== +(await saved()).current_gold,
        `철회 중 판매 ${hidden}골드가 빠진 회차: 27-economy의 runs=${money?.runs}, 획득 ${+money?.gained}, 실제 잔액 ${(await saved()).current_gold}. 잔액이 이어지지 않는 곳 ${breaks.n}곳`)
}

async function main() {
    const begun = performance.now()
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    for (const file of migrations) await db.exec(read(migrationDir + file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    await db.exec(`update player_progress set tutorial_state='{"completed":["T01"]}'`)
    const { claims } = await first('select auth.jwt() as claims')
    const unsentInKpi = await names()
    const cases = [participation, accounts, ending, () => tutorial(unsentInKpi), inputInterval, missingAttempt, beforeConsent, saleWhileDeclined,
        () => transactions(false, ['on:buy', 'on:buy:replace', 'on:enhance:stored', 'on:enhance:sold', 'on:bulk', 'on:swap', 'on:sell', 'on:sellStored']),
        () => transactions(true, ['on:enhance', 'on:sell', 'on:buy:replace', 'off:enhance', 'off:sell', 'off:buy:replace'])]
    for (const run of cases) {
        await db.exec('begin')
        await run()
        await db.exec('rollback')
        await useAccount(claims)
    }
    const ms = Math.round(performance.now() - begun)
    console.log(migrations.length, 'migrations,', gaps.length, 'open gaps,', ms, 'ms')
    assert(ms < 60000)
    if (process.argv.includes('--strict')) assert.deepEqual(gaps, [])
}

main().catch(e => {
    console.error(e.stack, e.where ?? '', e.detail ?? '')
    process.exitCode = 1
}).finally(() => db.close())
