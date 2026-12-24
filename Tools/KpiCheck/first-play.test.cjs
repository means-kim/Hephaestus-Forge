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
        assert.equal(current.ending, null)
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

    // 종료 전용 부분 회차를 추가해도 24의 시도별 누계와 27의 최초 회차 분모는 같다.
    const skip = { ...event('tutorial_skip'), event_source: 'client' }
    const clear = { ...next, status: 'cleared', events: [...next.events, skip, skip] }
    const terminal = { ...previous, cohort: next.cohort, status: 'game_over',
        events: [event('gold_insufficient'), event('run_game_over'), ending] }
    const [baseline] = firstPlay([clear])
    const [mixed] = firstPlay([clear, terminal])
    assert.deepEqual(mixed.ending, baseline.ending)
    assert.deepEqual(mixed.actions, { first_runs: 1, skips: 1, skip_pct: 100 })
    assert.deepEqual(mixed.ending.by_attempt[0], { n: 1, base: 1, cleared: 1, cleared_by_n_pct: 100 })

    const played = { ...terminal, sample: 'observed', events: [event('run_start'), ending] }
    const [group] = firstPlay([terminal, clear, { ...played, run_id: 'played' },
        { ...clear, aid: 'other', run_id: 'open', outcome: 'in_progress' }])
    assert.deepEqual(group.actions, { first_runs: 2, skips: 1, skip_pct: 50 })
    assert.deepEqual([group.ending.people, group.ending.mean_runs, group.ending.uncleared], [2, 2, 1])
    assert.deepEqual(group.ending.by_attempt.map(r => [r.base, r.cleared]), [[2, 0], [1, 1], [1, 1]])

    // 재개 이력이 남은 부분 회차와 비정상 회차는 첫 클리어 이전에만 제외 사유다.
    for (const sample of ['partial', 'invalid']) {
        const gap = { ...terminal, sample, events: [event('run_resume'), ending] }
        const [before] = firstPlay([gap, clear])
        assert.deepEqual([before.ending.excluded, before.ending.people, before.ending.by_attempt[0].cleared_by_n_pct],
            [1, 0, null])
        const [after] = firstPlay([clear, { ...gap, started_at: end, start_seq: 30 }])
        assert.deepEqual(after.ending, baseline.ending)
    }
}
