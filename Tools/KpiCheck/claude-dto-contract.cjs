// 웹 빌드에서 깨질 수 있는 JSON 형식을 점검한다. C# DTO 원본을 읽어 보존 표시를 검사하고,
// 로컬 메모리 PGlite에서 회차를 진행해 실제 요청과 응답을 같은 DTO로 대조한다. 서버와 Unity는 쓰지 않는다.
const { PGlite } = require('@electric-sql/pglite')
const { randomUUID } = require('node:crypto')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8').replace(/\r\n/g, '\n')
const scripts = 'Assets/01_Script'
const verbose = process.argv.includes('--verbose')
const problems = []
const problem = text => { if (!problems.includes(text)) problems.push(text) }

// ── C# 원본 ─────────────────────────────────────────────
const sources = fs.readdirSync(path.join(root, scripts), { recursive: true, withFileTypes: true })
    .filter(f => f.isFile() && f.name.endsWith('.cs'))
    .map(f => path.relative(root, path.join(f.parentPath, f.name)).replaceAll('\\', '/'))
    .filter(f => !f.includes('/Tests/'))
    .map(file => ({ file, text: read(file).replace(/^\s*\/\/.*$/gm, '') }))
const dtos = {}
for (const { file, text } of sources.filter(s => s.file.endsWith('Dto.cs'))) {
    const head = text.match(/((?:\[[^\n]*\]\s*)*)public (?:sealed )?class (\w+)(?:<\w+>)?(?:\s*:\s*(\w+))?/)
    assert(head, file)
    const props = [...text.matchAll(/((?:^[ \t]*\[[^\n]*\]\s*)*)^[ \t]*(?:\[[^\n]*\] )*public (?!class|const|static|override)([\w.<>?,[\] ]+?) (\w+)\s*(\{ get;[^}]*\}|=>)/gm)]
        .map(([all, , type, name, accessor]) => ({
            type: type.replace(/System\.(Collections\.Generic\.|Text\.Json\.)?/g, ''), name, accessor,
            json: all.match(/JsonPropertyName\("(\w+)"\)/)?.[1],
            isPreserved: /\[Preserve/.test(all),
            isIgnored: /\[JsonIgnore\]/.test(all) }))
    dtos[head[2]] = { file, base: head[3], isPreserved: /\[Preserve/.test(head[1]), props,
        needsArguments: new RegExp(`public ${head[2]}\\(\\w`).test(text) }
}
const properties = name => [...(dtos[name].base ? properties(dtos[name].base) : []), ...dtos[name].props.filter(p => p.json)]

function checkSources() {
    // 값을 직접 읽어 전송 매개변수로 옮기므로 JSON으로 바꾸지 않는다.
    const envelope = 'RpcRequestDto'
    for (const [name, dto] of Object.entries(dtos).filter(([name]) => name !== envelope)) {
        if (!dto.isPreserved) problem(`${name}: 형식에 [Preserve]가 없다`)
        if (dto.base && !dtos[dto.base]) problem(`${name}: 기반 형식 ${dto.base}를 찾지 못했다`)
        for (const p of dto.props) {
            if (p.json && !p.isPreserved) problem(`${name}.${p.name}: 속성에 [Preserve]가 없다`)
            // 이름 표시가 없으면 C# 이름으로 주고받게 된다. 읽기 전용 계산 속성은 보낼 때만 문제다.
            if (!p.json && !p.isIgnored && p.accessor !== '=>') problem(`${name}.${p.name}: JSON 이름이 없다`)
        }
    }
    const all = sources.map(s => s.text).join('\n')
    // 받는 형식은 인수 없는 생성자와 공개 setter가 있어야 한다.
    const roots = [...all.matchAll(/(?:Deserialize|RpcResponseDto|Read|Get|SendAsync|EnterAsync)<((?:List<)?\w+Dto)\b/g)].map(m => m[1].replace('List<', ''))
    const received = new Set()
    const visit = name => {
        if (!dtos[name] || received.has(name)) return
        received.add(name)
        if (dtos[name].needsArguments) problem(`${name}: 받는 형식인데 생성자에 인수가 필요하다`)
        for (const p of properties(name)) {
            if (/^\{ get; \}$/.test(p.accessor) || /private set/.test(p.accessor)) problem(`${name}.${p.name}: 받는 속성에 공개 setter가 없다`)
            for (const [word] of p.type.matchAll(/\w+Dto/g)) visit(word)
        }
    }
    roots.forEach(visit)
    // 익명 형식은 보존 표시를 붙일 수 없다. 화면 비교용 한 곳만 허용한다.
    for (const { file, text } of sources) {
        if (/\bnew\s*\{/.test(text) && !file.endsWith('/ShopReplacement.cs')) problem(`${file}: 익명 객체를 쓴다`)
        if (/JsonConverter|JsonDerivedType|JsonConstructor|JsonSerializerOptions|JsonExtensionData/.test(text)) problem(`${file}: 별도 확인이 필요한 JSON 설정을 쓴다`)
    }
    const link = read('Assets/link.xml')
    for (const name of ['Supabase', 'Supabase.Core', 'Supabase.Gotrue', 'Supabase.Postgrest', 'Supabase.Functions', 'Supabase.Realtime', 'Supabase.Storage', 'System.Text.Json'])
        if (!link.includes(`fullname="${name}" preserve="all"`)) problem(`link.xml: ${name} 보존이 없다`)
    console.log('source OK', Object.keys(dtos).length, 'DTOs,', Object.values(dtos).flatMap(d => d.props.filter(p => p.json)).length,
        'properties,', received.size, 'received types')
    return received
}

// ── 응답과 DTO 대조 ──────────────────────────────────────
// jsonb의 1.0과 1은 JSON.parse로는 같지만 System.Text.Json은 1.0을 int로 읽지 못한다. 숫자는 원문으로 둔다.
class Num { constructor(source) { this.source = source } }
const parseRaw = text => JSON.parse(text, (key, value, context) => typeof value === 'number' ? new Num(context.source) : value)
const seen = {}
const unknown = new Map()
const isObject = v => v !== null && typeof v === 'object' && !Array.isArray(v) && !(v instanceof Num)
const guid = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
const isoDate = /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d{1,16})?(Z|[+-]\d\d:\d\d)?$/

function conform(value, type, at) {
    const fail = why => problem(`${at}: ${type} ← ${value instanceof Num ? value.source : JSON.stringify(value)?.slice(0, 60)} (${why})`)
    if (type === 'JsonElement') return
    if (type.endsWith('?')) return value === null || conform(value, type.slice(0, -1), at)
    const integer = { int: [-(2n ** 31n), 2n ** 31n - 1n], long: [-(2n ** 63n), 2n ** 63n - 1n] }[type]
    if (integer) {
        if (!(value instanceof Num)) return fail('정수가 아니다')
        if (!/^-?\d+$/.test(value.source)) return fail('소수점이 있는 표기는 정수로 읽지 못한다')
        const n = BigInt(value.source)
        return n < integer[0] || n > integer[1] ? fail('범위를 넘는다') : undefined
    }
    if (['decimal', 'float', 'double'].includes(type)) return value instanceof Num ? undefined : fail('숫자가 아니다')
    if (type === 'bool') return typeof value === 'boolean' ? undefined : fail('참거짓이 아니다')
    if (type === 'Guid') return guid.test(value) ? undefined : fail('UUID가 아니다')
    if (type === 'DateTimeOffset') return isoDate.test(value) ? undefined : fail('ISO 8601이 아니다')
    if (value === null) return
    if (type === 'string') return typeof value === 'string' ? undefined : fail('문자열이 아니다')
    const list = type.match(/^(?:List|IReadOnlyList)<(.+)>$/)?.[1] ?? type.match(/^(.+)\[\]$/)?.[1]
    if (list) return Array.isArray(value) ? value.forEach(v => conform(v, list, at + '[]')) : fail('배열이 아니다')
    const map = type.match(/^Dictionary<string, (.+)>$/)?.[1]
    if (map) return isObject(value) ? Object.values(value).forEach(v => conform(v, map, at + '{}')) : fail('객체가 아니다')
    if (!dtos[type]) return fail('알 수 없는 형식')
    if (!isObject(value)) return fail('객체가 아니다')
    const known = properties(type)
    seen[type] ??= { count: 0, props: {} }
    seen[type].count++
    for (const p of known) {
        const stat = seen[type].props[p.json] ??= { present: 0, nulls: 0, type: p.type, places: new Set() }
        if (!(p.json in value)) { stat.places.add(at); continue }
        stat.present++
        if (value[p.json] === null) stat.nulls++
        conform(value[p.json], p.type, `${at}.${p.json}`)
    }
    for (const key of Object.keys(value)) {
        if (known.some(p => p.json === key)) continue
        // 대소문자가 다르면 읽히지 않으므로 이름 오류로 본다.
        if (known.some(p => p.json.replaceAll('_', '') === key.toLowerCase().replaceAll('_', ''))) problem(`${at}.${key}: ${type}의 이름과 표기가 다르다`)
        unknown.set(`${type}.${key}`, at)
    }
}

// state_changes는 기능마다 자기 키만 꺼낸다. active_equipment, storage, relics는 바깥 객체째로 읽는다.
const stateTypes = { currency: 'CurrencySnapshotDto', buffs: 'List<BuffStateDto>', enhance: 'EnhanceStateDto', flow: 'RecoveryDto',
    synergy: 'SynergySnapshotDto', synergy_records: 'SynergyRecordDto[]', shop: 'ShopStateDto', codex: 'CodexStateDto',
    run: 'RunProgressDto', tutorial: 'TutorialHistoryDto', active_equipment: 'EquipmentInstanceDto',
    storage: 'List<EquipmentInstanceDto>', relics: 'UserRelicDto[]' }

// RPC마다 클라이언트가 만드는 payload 키와 결과 형식. 키는 원본 파일에 실제로 있는지도 확인한다.
const run = 'RunEntryDto', enhance = 'EnhanceResultDto', sell = 'SellResponseDto', shop = 'ShopResponseDto', storage = 'StorageResponseDto'
const rpcs = {
    start_game: ['Core/5.Repository/RunRepository.cs', run, 'execution_id'],
    load_game: ['Core/5.Repository/RunRepository.cs', run, 'mode execution_id'],
    enhance_equipment: ['Enhance/5.Repository/EnhanceRepository.cs', enhance, 'equipment_id buff_timer play_time'],
    enhance_final: ['Enhance/5.Repository/EnhanceRepository.cs', enhance, 'equipment_id attempt_id buff_timer play_time'],
    update_target_level: ['Enhance/5.Repository/EnhanceRepository.cs', 'JsonElement', 'target_level is_enabled'],
    sell_equipment: ['Sell/5.Repository/SellRepository.cs', sell, 'equipment_id'],
    sell_equipment_batch: ['Sell/5.Repository/SellRepository.cs', sell, 'equipment_ids'],
    store_equipment: ['Storage/5.Repository/StorageRepository.cs', storage, 'equipment_id slot_index sell_equipment_id?'],
    swap_equipment: ['Storage/5.Repository/StorageRepository.cs', storage, 'equipment_id slot_index'],
    move_storage_slot: ['Storage/5.Repository/StorageRepository.cs', storage, 'from_slot to_slot source_equipment_id target_equipment_id'],
    refresh_shop: ['Shop/5.Repository/ShopRepository.cs', shop, 'shop_version'],
    toggle_shop_lock: ['Shop/5.Repository/ShopRepository.cs', shop, 'shop_version slot_index relic_id'],
    purchase_relic: ['Shop/5.Repository/ShopRepository.cs', shop, 'shop_version slot_index relic_id replace_relic_slot?'],
    move_relic: ['Relic/3.Manager/RelicManager.cs', 'MoveRelicResponseDto', 'from_slot to_slot'],
    check_recovery: ['GameFlow/5.Repository/GameFlowRepository.cs', 'RecoveryCheckDto', 'action'],
    finish_run: ['GameFlow/5.Repository/GameFlowRepository.cs', run, 'play_time'],
    reset_game_data: ['DataSave/5.Repository/SaveResetRepository.cs', 'SaveResetDto', 'confirm'],
    // 아래는 요청도 DTO다. 빈 값이면 빼는 속성은 ?로 적는다.
    update_ending_phase: ['EndingPhaseRequestDto', run],
    update_play_state: ['PlayStateDto', 'JsonElement'],
    update_analytics_participation: ['AnalyticsParticipationRequestDto', 'AnalyticsPreferenceDto'],
    submit_events: ['AnalyticsBatchDto', 'AnalyticsReceiptDto'],
}
const covered = {}
const dump = process.argv.find(a => a.startsWith('--dump='))?.slice(7)
const dumped = []

function checkPayload(name, payload) {
    const [source, , keys] = rpcs[name]
    if (!keys) return conformRequest(payload, source, name)
    const known = keys.split(' ')
    for (const key of Object.keys(payload)) assert(known.includes(key) || known.includes(key + '?'), `${name} 시험이 보내지 않는 키를 쓴다: ${key}`)
    for (const key of known.filter(k => !k.endsWith('?'))) assert(key in payload, `${name} 시험에서 빠진 키: ${key}`)
    const nested = { play_time: 'PlayTimeDto', buff_timer: 'BuffTimerSampleDto', action: 'RecoveryActionDto' }
    for (const [key, type] of Object.entries(nested)) if (payload[key]) conformRequest(payload[key], type, `${name}.${key}`)
}

// 보낼 때는 null인 속성도 모두 나간다. 시험 입력이 실제 전송과 다르면 멈춘다.
function conformRequest(value, type, at) {
    const text = read(dtos[type].file)
    for (const p of properties(type)) {
        const isOptional = new RegExp(`JsonPropertyName\\("${p.json}"\\)[^;]*?WhenWriting`).test(text.replace(/\{ get;[^}]*\}/g, ';'))
        if (!isOptional) assert(p.json in value, `${at}: 시험에서 빠진 키 ${p.json}`)
        const inner = p.type.match(/\w+Dto/)?.[0]
        for (const item of [value[p.json]].flat()) if (inner && item) conformRequest(item, inner, `${at}.${p.json}`)
    }
    for (const key of Object.keys(value)) assert(properties(type).some(p => p.json === key), `${at}: DTO에 없는 키 ${key}`)
}

function checkRequestSources() {
    for (const [name, [file, , keys]] of Object.entries(rpcs)) {
        if (!keys) continue
        const text = read(`${scripts}/${file}`)
        assert(text.includes(`"${name}"`), `${file}에서 ${name}을 찾지 못했다`)
        for (const key of keys.split(' ')) if (!text.includes(`"${key.replace('?', '')}"`)) problem(`${file}: ${name}의 ${key}를 보내는 코드가 없다`)
    }
    for (const file of new Set(Object.values(rpcs).filter(r => r[2]).map(r => r[0]))) {
        const known = Object.values(rpcs).filter(r => r[0] === file).flatMap(r => r[2].replaceAll('?', '').split(' '))
        const body = read(`${scripts}/${file}`)
        for (const [, key] of body.matchAll(/(?:\{|Add\()\s*"(\w+)"\s*,/g)) if (!known.includes(key)) problem(`${file}: 검사에 없는 요청 키 ${key}`)
    }
    // 새 RPC가 생기면 이 검사에도 추가하게 한다.
    const calls = sources.flatMap(s => [...s.text.matchAll(/(?:SendAsync|EnterAsync|SendMoveAsync|CallAsync|SendBackgroundAsync|_send)(?:<\w+>)?\(\s*"(\w+)"/g)].map(m => m[1]))
    for (const name of new Set(calls)) if (!rpcs[name] && name !== 'initialize_player') problem(`${name}: 검사에 없는 RPC`)
}

// ── 로컬 DB ─────────────────────────────────────────────
const db = new PGlite()
const rows = async (q, p = []) => (await db.query(q, p)).rows
const first = async (q, p) => (await rows(q, p))[0]
const session = "(auth.jwt()->>'session_id')::uuid"
const saved = () => first('select * from game_saves where player_id=auth.uid()')

async function rpc(name, payload, state, expected = null) {
    checkPayload(name, payload)
    const { text } = await first(`select public.${name}($1,$2,${session},$3,$4)::text as text`,
        [randomUUID(), state?.run_id ?? null, state?.save_version ?? null, JSON.stringify(payload)])
    const raw = parseRaw(text)
    const plain = JSON.parse(text)
    assert.equal(plain.error_code, expected, `${name} ${plain.message}`)
    covered[name] ??= { ok: 0, rejected: 0 }
    covered[name][plain.success ? 'ok' : 'rejected']++
    const at = name + (plain.success ? '' : ' 거절')
    dumped.push({ name, type: rpcs[name][1], json: text })
    conform({ ...raw, result: null }, 'RpcResponseDto', at)
    // 거절은 result가 null일 수 있다. JsonElement는 null도 받는다.
    if (raw.result !== undefined) conform(raw.result, rpcs[name][1], at + '.result')
    if (rpcs[name][1] === 'JsonElement') return plain
    conformState(raw.state_changes, at)
    if (text.includes('"run_result"') && raw.result) conform(raw.result, 'EndingProgressDto', at + '.result')
    return plain
}

function conformState(changes, at) {
    if (!isObject(changes)) return problem(`${at}.state_changes: 객체가 아니다`)
    const pick = type => Object.fromEntries(Object.entries(changes).filter(([key]) => properties(type).some(p => p.json === key)))
    if (changes.relics) conform(pick('RelicChangesDto'), 'RelicChangesDto', `${at}.state_changes`)
    if (changes.storage) conform(pick('EquipmentSnapshotDto'), 'EquipmentSnapshotDto', `${at}.state_changes`)
    for (const [key, value] of Object.entries(changes)) {
        if (!stateTypes[key]) { unknown.set(`state_changes.${key}`, at); continue }
        if (value === null) { problem(`${at}.state_changes.${key}: null이다`); continue }
        conform(value, stateTypes[key], `${at}.state_changes.${key}`)
    }
}

// 게임 규칙은 RPC로 바꾸고, 단계·재화·상품처럼 오래 걸리는 준비만 저장을 직접 고친다.
const playTime = (elapsed, active) => ({ elapsed_ms: elapsed, active_ms: active })
async function equip(level, extra = {}) {
    const id = randomUUID()
    const made = { instance_id: id, initial_level: 0, current_level: level, highest_level: level, equipment_id: 'EQ-' + String(1 + Math.floor(level / 5)).padStart(3, '0') }
    await rows(`update game_saves set current_level=$1,highest_level=greatest(highest_level,$1),current_gold=$3,current_ether=$4,
        equipment_state=equipment_state||$2::jsonb,play_state=play_state||jsonb_build_object('paused_equipment_id',$5::uuid) where player_id=auth.uid()`,
        [level, JSON.stringify(made), extra.gold ?? 1000000, extra.ether ?? 500, level === 99 ? id : null])
    return id
}
async function seed(low, high) {
    await rows(`select setseed(n/1000.0) from generate_series(1,1000) n
        where (select random() from setseed(n/1000.0)) between $1 and $2 limit 1`, [low, high])
}
// 시간제 버프(B02)를 가졌을 때만 화면이 흐른 시간을 함께 보낸다.
async function timer() {
    const timed = (await saved()).destruction_buffs.find(b => b.buff_id === 'B02')
    return timed ? { instance_id: timed.instance_id, elapsed_ms: 0 } : null
}
async function hit(level, [low, high] = [.18, .22]) {
    const equipment_id = level === null ? (await saved()).equipment_state.instance_id : await equip(level)
    // 0.5초에 다섯 번까지만 받으므로 앞선 요청을 옛날로 돌린다.
    await rows("update processed_requests set processed_at=processed_at-interval '1 second' where player_id=auth.uid()")
    await seed(low, high)
    const payload = { equipment_id, buff_timer: await timer(), play_time: playTime(0, 0) }
    if (level === 99) return rpc('enhance_final', { ...payload, attempt_id: randomUUID() }, await saved())
    return rpc('enhance_equipment', payload, await saved())
}
// 원하는 결과가 나오는 난수를 찾는다. 앞 시도는 되돌린다.
async function hitUntil(level, wanted) {
    for (let n = 0.99; n > 0; n -= 0.02) {
        const before = await saved()
        const made = await hit(level, [n - 0.02, n])
        if (wanted(made.result)) return made
        await rows('update game_saves set relic_state=$1,destruction_buffs=$2,pending_effects=$3 where player_id=auth.uid()',
            [before.relic_state, before.destruction_buffs, before.pending_effects].map(v => JSON.stringify(v)))
    }
    assert.fail(`+${level}에서 원하는 결과가 나오지 않았다`)
}
async function buy(relic_id, slot_index = 0, replace) {
    // 가진 유물이나 같은 상품이 진열되면 서버가 저장 오류로 막으므로 나머지 칸은 쓰지 않는 유물로 채운다.
    const products = [relic_id, 'R19', 'R20'].map((id, index) =>
        ({ slot_index: index, relic_id: id, is_purchased: false, is_locked: false, is_new_slot: true }))
    await rows("update game_saves set shop_state=jsonb_set(shop_state,'{products}',$1) where player_id=auth.uid()", [JSON.stringify(products)])
    const state = await saved()
    const payload = { shop_version: Number(state.shop_state.shop_version), slot_index, relic_id }
    if (replace !== undefined) payload.replace_relic_slot = replace
    return rpc('purchase_relic', payload, state)
}
const start = async () => rpc('start_game', { execution_id }, await activeRun())
async function activeRun() {
    const state = await saved()
    return state && state.ending_phase === null ? state : undefined
}
const execution_id = randomUUID()
const load = (mode, execution = execution_id) => rpc('load_game', { mode, execution_id: execution })

async function master() {
    const { text } = await first("select public.initialize_player($1)::text as text", [randomUUID()])
    const raw = parseRaw(text)
    conform({ ...raw, result: null }, 'RpcResponseDto', 'initialize_player')
    conform(raw.result, 'PlayerStateDto', 'initialize_player.result')
    // DTO가 규칙을 읽는 곳에서 (분류, 콘텐츠) → 형식을 찾는다.
    const { version } = await first('select balance_version_id as version from balance_versions where is_active')
    const rules = await first("select json_agg(r)::text as text from public.get_balance_rules($1) r", [version]).catch(() => null)
        ?? await first('select public.get_balance_rules($1)::text as text', [version])
    const parsed = parseRaw(rules.text)
    const list = Array.isArray(parsed[0]) ? parsed[0] : parsed
    const types = { codex_config: 'CodexConfigDto', codex_items: 'CodexItemDto', currency_config: 'CurrencyConfigDto', enhance_config: 'EnhanceConfigDto',
        enhance_costs: 'EnhanceCostDto', enhance_level_deltas: 'EnhanceLevelDeltaDto', enhance_probabilities: 'EnhanceProbabilityDto',
        enhance_combo_tiers: 'EnhanceComboTierDto', equipment_config: 'EquipmentConfigDto', equipment_definitions: 'EquipmentDefinitionDto',
        equipment_grades: 'EquipmentGradeDto', relic_config: 'RelicConfigDto', relics: 'RelicDto', relic_grades: 'RelicGradeDto', relic_effects: 'RelicEffectDto',
        sell_config: 'SellConfigDto', sell_price_table: 'SellPriceDto', shop_config: 'ShopConfigDto', shop_probability_table: 'ShopProbabilityDto',
        storage_config: 'StorageConfigDto', synergy_config: 'SynergyConfigDto', synergies: 'SynergyDto', synergy_effects: 'SynergyEffectDto',
        buff_definitions: 'BuffDefinitionDto', buff_levels: 'BuffLevelDto' }
    const skipped = new Set()
    for (const rule of list) {
        conform(rule, 'BalanceRuleDto', 'get_balance_rules[]')
        // 버프 단계는 도감에서 다른 DTO로도 읽는다.
        if (rule.content_id === 'buff_levels') conform(rule.rule_data, 'CodexBuffLevelDto', 'rules/buff_levels')
        if (types[rule.content_id]) conform(rule.rule_data, types[rule.content_id], `rules/${rule.content_id}`)
        else skipped.add(rule.content_id)
    }
    for (const id of Object.keys(types)) if (!list.some(r => r.content_id === id)) problem(`rules/${id}: 서버가 돌려주지 않는다`)
    console.log('rules OK', list.length, 'rows; DTO로 읽지 않는 규칙:', [...skipped].join(', ') || '없음')
}

async function playThrough() {
    await rpc('update_analytics_participation', { status: 'accepted', notice_version: '2026-12-23', sequence: 1 })
    await load('check')
    await start()
    // 첫 회차는 튜토리얼 보정과 무행동 저장, 불러오기 세 가지를 지난다.
    await hit(null)
    const version = Number((await saved()).shop_state.shop_version)
    const run = await saved()
    await playStateFor(run, { play_time: playTime(0, 0) })
    await playStateFor(run, { tutorial: { completed: ['T02'], pending: ['T03'], skipped: false }, shop: { seen_version: version },
        codex: { seen: ['EQ-001'], last_category: 'equipment', cover_seen: true } })
    await playStateFor(run, { play_time: playTime(0, 0), suspend: true })
    await load('check')
    await load('sync')
    await load('resume')
    await rpc('update_target_level', { target_level: 20, is_enabled: true }, await saved())
    // 목표에 닿아 자동 보관되고, 이어서 보관함이 찰 때까지 넣는다.
    await hit(19)
    await rpc('update_target_level', { target_level: null, is_enabled: false }, await saved())
    for (let slot_index = 1; slot_index < 5; slot_index++) await rpc('store_equipment', { equipment_id: await equip(20 + slot_index), slot_index }, await saved())
    const full = (await saved()).inventory_state
    await rpc('store_equipment', { equipment_id: await equip(30), slot_index: full[0].slot_index, sell_equipment_id: full[0].instance_id }, await saved())
    await equip(31)
    const target = (await saved()).inventory_state[1]
    await rpc('swap_equipment', { equipment_id: target.instance_id, slot_index: target.slot_index }, await saved())
    const [a, b] = (await saved()).inventory_state
    await rpc('move_storage_slot', { from_slot: a.slot_index, to_slot: b.slot_index, source_equipment_id: a.instance_id, target_equipment_id: b.instance_id }, await saved())
    const ids = (await saved()).inventory_state.map(e => e.instance_id)
    await rpc('sell_equipment_batch', { equipment_ids: ids.slice(0, 2) }, await saved())
    const left = (await saved()).inventory_state
    const empty = [0, 1, 2, 3, 4].find(i => !left.some(e => e.slot_index === i))
    await rpc('move_storage_slot', { from_slot: left[0].slot_index, to_slot: empty, source_equipment_id: left[0].instance_id, target_equipment_id: null }, await saved())
    await rpc('sell_equipment', { equipment_id: await equip(40) }, await saved())
    // 유물 여섯 칸을 채워 시너지를 만들고 교체, 이동, 잠금, 재굴림을 한다.
    await equip(10)
    for (const id of ['R01', 'R06', 'R07', 'R02', 'R03']) await buy(id)
    await buy('R04', 0, 0)
    await rpc('move_relic', { from_slot: 0, to_slot: 1 }, await saved())
    await rpc('move_relic', { from_slot: 1, to_slot: 4 }, await saved())
    const state = await saved()
    const product = state.shop_state.products.find(p => !p.is_purchased)
    await rpc('toggle_shop_lock', { shop_version: Number(state.shop_state.shop_version), slot_index: product.slot_index, relic_id: product.relic_id }, state)
    await rpc('refresh_shop', { shop_version: Number((await saved()).shop_state.shop_version) }, await saved())
    await rpc('check_recovery', { action: null }, await saved())
    await rpc('check_recovery', { action: { type: 'refresh_shop', equipment_id: null, slot_index: null, gold_gain: null, relic_id: null, replace_relic_slot: null, ether_cost: 10 } }, await saved())
    // 진행 구간마다 여러 결과를 받아 방어, 파괴, 버프, 특수 연출을 섞는다.
    for (const level of [14, 24, 49, 60, 74, 90]) for (const [low, high] of [[.02, .05], [.18, .22], [.55, .6], [.75, .8], [.96, .99]]) await hit(level, [low, high])
    await playStateWithTimer()
    await extras()
    await rpc('sell_equipment', { equipment_id: (await saved()).equipment_state.instance_id }, { ...await saved(), save_version: 1 }, 'VERSION_CONFLICT')
    await submit()
    await hit(99, [.96, .99])
    await rows("update game_saves set destruction_buffs='[]' where player_id=auth.uid()")
    const cleared = await hit(99)
    assert.equal(cleared.result.is_cleared, true)
    const run_id = (await saved()).run_id
    await load('check')
    for (const phase of ['ending', 'credits', 'result', 'confirmed']) await rpc('update_ending_phase', { run_id, phase })
    await load('check')
    // 회생 안내에서 포기한다.
    await start()
    await equip(10, { gold: 0, ether: 0 })
    await load('sync')
    await rpc('finish_run', { play_time: playTime(0, 0) }, await saved())
    await rpc('update_ending_phase', { run_id: (await saved()).run_id, phase: 'confirmed' })
    // 모든 수단이 없어 게임 오버가 된 뒤 바로 다시 시작하고, 진행 중에 새 게임으로 바꾼다.
    await start()
    await equip(0, { gold: 0, ether: 0 })
    await load('sync')
    await load('check')
    await start()
    await start()
    const ends = (await rows('select distinct status from game_runs where player_id=auth.uid()')).map(r => r.status).sort()
    assert.deepEqual(ends, ['abandoned', 'cleared', 'game_over', 'in_progress', 'replaced'])
    await rpc('reset_game_data', { confirm: true }, await saved())
}

// 드물게 나오는 응답: 파괴 방어, S05 계승, 보관함이 찼을 때의 자동 판매, 회생 제안, 저장 복구
async function extras() {
    const relics = async (...ids) => {
        await rows("update game_saves set relic_state='[]',pending_effects='[]',destruction_buffs='[]',current_ether=500 where player_id=auth.uid()")
        for (const id of ids) await buy(id)
    }
    await relics('R11')
    // 방어를 다 써서 유물이 사라질 때까지 막는다.
    do await hitUntil(60, r => r.protection)
    while ((await saved()).relic_state.length)
    await relics('R08', 'R14', 'R17')
    await hitUntil(51, r => r.inherited_level)
    for (let slot = 0; slot < 5; slot++) {
        const state = await saved()
        if (!state.inventory_state.some(e => e.slot_index === slot)) await rpc('store_equipment', { equipment_id: await equip(20), slot_index: slot }, await saved())
    }
    await relics()
    await rpc('update_target_level', { target_level: 31, is_enabled: true }, await saved())
    await hitUntil(30, r => r.auto_action?.type === 'sold')
    await rpc('update_target_level', { target_level: null, is_enabled: false }, await saved())
    await rpc('sell_equipment_batch', { equipment_ids: (await saved()).inventory_state.map(e => e.instance_id) }, await saved())
    await rows("update game_saves set current_gold=0,current_ether=300 where player_id=auth.uid()")
    await rpc('check_recovery', { action: null }, await saved())
    // 값이 바뀌지 않는 불러오기로 백업을 남긴 뒤 장비 종류를 망가뜨리고 다시 들어온다.
    await equip(40)
    await load('sync')
    await load('sync')
    await db.exec(`alter table game_saves disable trigger user;
        update game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-001"}' where player_id=auth.uid();
        alter table game_saves enable trigger user`)
    const failed = await rpc('check_recovery', { action: null }, await saved(), 'SAVE_FAILED')
    assert.equal(failed.state_changes.save_recovery, 'reload_required')
    const recovered = await load('resume')
    assert.equal(recovered.result.save_recovered, true)
}

async function playStateFor(state, values) {
    return rpc('update_play_state', { tutorial: null, shop: null, play_time: null, buff_timer: null, codex: null, ...values }, { run_id: state.run_id })
}

async function playStateWithTimer() {
    const buff_timer = await timer()
    if (buff_timer) await playStateFor(await saved(), { buff_timer })
}

async function submit() {
    const { run_id } = await saved()
    const event = { event_id: randomUUID(), event_type: 'codex_open', event_sequence: 1, occurred_at: new Date().toISOString(),
        run_id, elapsed_ms: 0, active_ms: 0, content_id: null, request_id: null, data: null }
    await rpc('submit_events', { participation_sequence: 1, events: [event, { ...event, event_id: randomUUID(), event_type: 'unknown' }] })
    await rpc('submit_events', { participation_sequence: 9, events: [event] }, null, 'ACCESS_DENIED')
}

// 회생 제안이 유물 구매일 때만 온다. 시나리오에서 만들지 않고 _flow_judge의 SQL에서 이름을 확인했다.
const sqlOnly = ['RecoveryActionDto.relic_id', 'RecoveryActionDto.replace_relic_slot']

function summarize(received) {
    for (const name of Object.keys(rpcs)) if (!covered[name]?.ok) problem(`${name}: 성공 응답을 확인하지 못했다`)
    const lines = []
    for (const [type, { count, props }] of Object.entries(seen)) for (const [key, p] of Object.entries(props)) {
        const name = `${type}.${key}`
        if (p.present === 0 && !sqlOnly.includes(name)) problem(`${name}: 이 이름으로 온 응답이 없다`)
        if (p.present === 0) lines.push(`한 번도 오지 않음 ${name}`)
        else if (p.present < count) lines.push(`일부에만 있음 ${type}.${key} ${p.present}/${count}${p.type.endsWith('?') ? '' : ' (' + p.type + ')'} 없는 곳: ${[...p.places].slice(0, 3).join(', ')}`)
        else if (p.nulls === count) lines.push(`늘 null ${type}.${key}`)
    }
    const unseen = [...received].filter(t => !seen[t] && t !== 'PingResponseDto' && t !== 'PingResultDto')
    for (const type of unseen) problem(`${type}: 응답에서 확인하지 못했다`)
    if (verbose) {
        console.log(lines.join('\n'))
        console.log('DTO가 읽지 않는 키:\n  ' + [...unknown].map(([k, at]) => `${k} (${at})`).join('\n  '))
    }
    console.log('responses', Object.values(covered).reduce((n, c) => n + c.ok + c.rejected, 0), 'of', Object.keys(covered).length, 'RPCs;',
        Object.keys(seen).length, 'types checked')
}

async function main() {
    const begun = performance.now()
    const received = checkSources()
    checkRequestSources()
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    const dir = 'supabase/migrations/'
    for (const file of fs.readdirSync(path.join(root, dir)).filter(f => f.endsWith('.sql')).sort()) await db.exec(read(dir + file))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    await master()
    await playThrough()
    summarize(received)
    if (dump) fs.writeFileSync(dump, JSON.stringify(dumped))
    for (const text of problems) console.log('PROBLEM', text)
    console.log(problems.length, 'problems,', Math.round(performance.now() - begun), 'ms')
    if (problems.length) process.exitCode = 1
}

main().catch(e => {
    for (const text of problems) console.log('PROBLEM', text)
    console.error(e.stack, e.where ?? '', e.detail ?? '')
    process.exitCode = 1
}).finally(() => db.close())
