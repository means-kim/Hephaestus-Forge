const firstPlay = require('./first-play.cjs')

module.exports = async ({ assert }) => {
    const end = '2026-12-24T01:00:00.000000Z'
    const event = event_type => ({ src: 'game_events', event_source: 'server', event_type, occurred_at: end })
    const previous = {
        aid: 'player', run_id: 'old', sample: 'partial', cohort: { game: 'v1' },
        started_at: '2026-12-24T00:00:00.000000Z', start_seq: 10, ended_at: end
    }
    const hit = { src: 'enhancement_logs', event_source: 'server', level_before: 4, level_after: 16,
        final_result: 'great_success', occurred_at: end }
    const next = {
        ...previous, run_id: 'new', sample: 'observed', cohort: { game: 'v2' },
        started_at: end, start_seq: 20, ended_at: null,
        events: [event('run_start'), hit, { ...event('milestone_reached'), content_id: '15' }]
    }
    // 철회 중 강화 후 재참여. 앞 회차 종료 기록에 섞인 누계와 자동 감지는 플레이 근거가 아니다.
    const ending = { ...event('run_end'), event_data: { statistics: { attempt_count: 9 } } }
    for (const events of [[ending], [event('run_abandon'), ending],
        [event('gold_insufficient'), event('buff_removed'), event('run_game_over'), ending]]) {
        const [current, old] = firstPlay([next, { ...previous, events }])
        assert.deepEqual([old.terminal_only, old.partial_first, current.starters], [1, 0, 1])
        assert.deepEqual([current.reached_first[5], current.reached_first[15], current.reached_first[30]], [1, 1, 0])
        assert.deepEqual([old.reached_pct[5], current.reached_pct[5], current.reached_pct[30]], [null, 100, 0])
    }
    // 같은 시각의 시작·재개·실제 최종 강화는 보존한다. 버전 변경도 최초 순번을 초기화하지 않는다.
    for (const evidence of [event('run_start'), event('run_resume'), hit,
        { ...event('mouse_enhance'), event_source: 'client' },
        { ...event('buff_triggered'), occurred_at: '2026-12-24T00:59:59.999999Z' }]) {
        const [old, current] = firstPlay([{ ...previous, events: [evidence, ending] }, next])
        assert.deepEqual([old.partial_first, current.starters, current.reached_first[5]], [1, 0, 0])
    }
}
