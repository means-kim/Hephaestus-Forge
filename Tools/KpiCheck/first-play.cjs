// ANA-07. node Tools/KpiCheck/first-play.cjs < runs.json
// 입력은 sample.sql의 classified 단계에 해당하는 모의 회차 배열이다. 각 회차의 events에
// 원본별 src, event_source, event_type과 단계 판정 필드를 붙인다. 시각은 동일한 UTC ISO 형식이다.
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

function firstPlay(runs) {
    const first = new Map()
    const groups = new Map()
    for (const run of runs) {
        if (!['observed', 'partial'].includes(run.sample)) continue
        assert(run.aid && run.run_id && run.started_at && run.cohort && run.events?.length)
        const key = JSON.stringify(run.cohort, Object.keys(run.cohort).sort())
        if (!groups.has(key)) groups.set(key, {
            cohort: run.cohort, terminal_only: 0, partial_first: 0, starters: 0,
            reached_first: Object.fromEntries(levels.map(level => [level, 0]))
        })
        const group = groups.get(key)
        if (!run.events.some(event => played(run, event))) {
            group.terminal_only++
            continue
        }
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
        for (const level of levels) {
            if (run.events.some(event => reached(event, level))) group.reached_first[level]++
        }
    }
    for (const group of groups.values()) {
        group.reached_pct = Object.fromEntries(levels.map(level =>
            [level, group.starters ? 100 * group.reached_first[level] / group.starters : null]))
    }
    return [...groups.values()]
}

module.exports = firstPlay
if (require.main === module) {
    const runs = JSON.parse(require('node:fs').readFileSync(0, 'utf8').replace(/^\uFEFF/, ''))
    console.log(JSON.stringify(firstPlay(runs)))
}
