// ANA-07. node Tools/KpiCheck/first-play.cjs < runs.json
// 입력은 sample.sql의 classified 단계에 해당하는 모의 회차 배열이다. 각 회차의 events에
// 원본별 src, event_source, event_type과 단계 판정 필드를 붙인다. 시각은 동일한 UTC ISO 형식이다.
// KPI 24는 입력 기간 전체에서 outcome(관측 시점 상태) 또는 status를 사용한다.
// 종료 누계나 현재 참여 설정으로 과거 행동을 추정하지 않는다. 출력에는 식별자를 싣지 않는다.
const assert = require('node:assert/strict')
const levels = [5, 15, 30, 50, 75, 99, 100]
const endings = new Set(['run_end', 'run_clear', 'run_game_over', 'run_abandon'])

function played(run, event) {
    if (event.event_source === 'client') return true
    assert(event.event_source === 'server' && event.src, '서버 사건의 원본 구분이 필요합니다.')
    if (event.src !== 'game_events') return true
    if (event.event_type === 'run_start' || event.event_type === 'run_resume') return true
    if (endings.has(event.event_type)) return false
    // 종료 요청의 자동 부족 감지·버프 정리도 같은 거래 시각에 기록된다.
    if (run.ended_at == null) return true
    assert(event.occurred_at, '종료 시각과 비교할 사건 시각이 필요합니다.')
    return event.occurred_at !== run.ended_at
}

function earlier(a, b) {
    if (a.started_at !== b.started_at) return a.started_at < b.started_at
    if ((a.start_seq == null) !== (b.start_seq == null)) return a.start_seq != null
    if (a.start_seq != null && BigInt(a.start_seq) !== BigInt(b.start_seq)) {
        return BigInt(a.start_seq) < BigInt(b.start_seq)
    }
    return a.run_id < b.run_id
}

function reached(event, level) {
    if (event.event_source !== 'server') return false
    if (event.src === 'enhancement_logs') {
        return event.final_result !== 'destroy' && event.level_before < level && event.level_after >= level
    }
    return event.src === 'game_events' && event.event_type === 'milestone_reached'
        && event.content_id === String(level)
}

// 24-ending과 같이 첫 클리어까지 관측 공백이 없을 때만 시도 횟수를 확정한다.
function endingSummary(players) {
    const counts = { people: 0, excluded: 0, uncleared: 0, mean_runs: null, by_attempt: [] }
    const lastUncleared = new Map()
    const clears = new Map()
    let attempts = 0
    let last = 3
    for (const history of players.values()) {
        history.sort((a, b) => earlier(a, b) ? -1 : earlier(b, a) ? 1 : 0)
        const stop = history.findIndex(run => run.sample !== 'observed' ||
            (run.outcome ?? run.status) === 'cleared')
        if (stop >= 0 && history[stop].sample !== 'observed') {
            counts.excluded++
            continue
        }
        counts.people++
        last = Math.max(last, history.length)
        if (stop < 0) {
            counts.uncleared++
            lastUncleared.set(history.length, (lastUncleared.get(history.length) ?? 0) + 1)
        } else {
            attempts += stop + 1
            clears.set(stop + 1, (clears.get(stop + 1) ?? 0) + 1)
        }
    }
    const completed = counts.people - counts.uncleared
    if (completed) counts.mean_runs = attempts / completed
    // 이미 클리어한 사람은 이후 n회 이내 달성률의 분모에도 남는다.
    let base = counts.people
    let cleared = 0
    for (let n = 1; n <= last; n++) {
        cleared += clears.get(n) ?? 0
        counts.by_attempt.push({ n, base, cleared, cleared_by_n_pct: base ? 100 * cleared / base : null })
        base -= lastUncleared.get(n) ?? 0
    }
    return counts
}

function firstPlay(runs) {
    const first = new Map()
    const groups = new Map()
    for (const run of runs) {
        const ranked = run.sample === 'observed' || run.sample === 'partial'
        if (!ranked && !(run.sample === 'invalid' && run.aid)) continue
        assert(run.aid && run.run_id && run.started_at && run.cohort)
        const key = JSON.stringify(run.cohort, Object.keys(run.cohort).sort())
        if (!groups.has(key)) groups.set(key, {
            cohort: run.cohort, terminal_only: 0, partial_first: 0, starters: 0, skips: 0,
            players: new Map(),
            reached_first: Object.fromEntries(levels.map(level => [level, 0]))
        })
        const group = groups.get(key)
        if (ranked) assert(run.events?.length)
        if (ranked && !run.events.some(event => played(run, event))) {
            group.terminal_only++
            continue
        }
        // 종료 전용만 제외한다. 식별 가능한 비정상 회차는 24의 공백으로 유지한다.
        if (!group.players.has(run.aid)) group.players.set(run.aid, [])
        group.players.get(run.aid).push(run)
        if (!ranked) continue
        const previous = first.get(run.aid)
        if (!previous || earlier(run, previous.run)) first.set(run.aid, { run, group })
    }
    // 실제 플레이가 있는 부분 관측은 최초 순번을 차지하지만 달성률의 분모에는 넣지 않는다.
    for (const { run, group } of first.values()) {
        if (run.sample === 'partial') {
            group.partial_first++
            continue
        }
        group.starters++
        if (run.events.some(e => e.src === 'game_events' && e.event_type === 'tutorial_skip')) group.skips++
        for (const level of levels) {
            if (run.events.some(event => reached(event, level))) group.reached_first[level]++
        }
    }
    return [...groups.values()].map(({ players, skips, ...group }) => {
        const { starters } = group
        // #521 단계별 입력에 종료 상태가 없다면 미클리어로 단정하지 않는다.
        const known = [...players.values()].every(history =>
            history.every(run => run.sample !== 'observed' || run.outcome || run.status))
        return {
            ...group,
            reached_pct: Object.fromEntries(levels.map(level =>
                [level, starters ? 100 * group.reached_first[level] / starters : null])),
            ending: known && players.size ? endingSummary(players) : null,
            actions: { first_runs: starters, skips, skip_pct: starters ? 100 * skips / starters : null }
        }
    })
}

module.exports = firstPlay
if (require.main === module) {
    const runs = JSON.parse(require('node:fs').readFileSync(0, 'utf8').replace(/^\uFEFF/, ''))
    console.log(JSON.stringify(firstPlay(runs)))
}
