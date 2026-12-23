// 계정의 첫 강화(T01): 0골드 일반 성공을 한 번만 준다 (계정 인자, 기본 CoreTestA)
// 강화한 적이 없는 계정이면 첫 강화를 확인하고, 있는 계정이면 다시 주지 않는지만 확인한다. 첫 강화는 계정마다 한 번뿐이라 되돌릴 수 없다.
import { Player, check, differences, equal, finish, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { copies, readStatistics } from './flow.mjs';

const LoginId = process.argv[2] ?? 'CoreTestA';
let player = await Player.enter(LoginId);
const rules = await Rules.load(player);
const before = await readStatistics(player);
const cost = rules.get('enhance_costs', 0).cost;
const log = newLog();
const preview = () => player.state.enhance.preview;
const offer = () => [preview().is_free, preview().free_source, preview().is_affordable, Number(preview().probabilities.success)];
const First = [true, 'T01', true, 1];

if (before.total_attempts === 0) {
    const started = await player.startNew();
    equal('첫 회차의 미리보기: 0골드, 성공 100%', [started.error_code, ...offer(), player.state.flow.status, player.state.tutorial.first_completed], [null, ...First, 'ready', false]);
    // 거절된 입력과 다시 로그인은 기회를 쓰지 않는다.
    const refused = await player.raw('enhance_equipment', player.request({ equipment_id: uuid(), buff_timer: null }));
    const stale = await player.raw('enhance_equipment', player.request(player.enhancePayload(), { p_expected_version: player.version - 1 }));
    const runId = player.runId;
    player = await Player.enter(LoginId);
    await player.load('resume', uuid());
    equal('거절과 재로그인 뒤에도 첫 강화가 남아 있다', [refused.error_code, stale.error_code, player.runId === runId, ...offer()], ['INVALID_EQUIPMENT', 'VERSION_CONFLICT', true, ...First]);
    await player.startNew();
    equal('강화하지 않고 새 회차를 시작해도 남아 있다', offer(), First);

    // 같은 요청 5개와 ID만 다른 요청 3개를 함께 보낸다. 하나만 처리돼야 한다.
    const saved = structuredClone(player.state);
    const request = player.request(player.enhancePayload());
    const [group, others] = await Promise.all([copies(() => player.raw('enhance_equipment', request)),
        copies(() => player.raw('enhance_equipment', player.request(player.enhancePayload())), 3)]);
    const winners = [group[0], ...others].filter(answer => answer.success);
    equal('동시에 보낸 첫 강화는 하나만 처리', [group.every(answer => same(answer, group[0])), winners.length], [true, 1]);
    const [first] = winners;
    player.apply(first);
    const { result } = first;
    equal('첫 강화의 결과', [result.initial_result, result.level_after, result.actual_cost, result.is_free, result.free_source, result.is_tutorial_adjusted, result.new_combo],
        ['success', saved.active_equipment.current_level + 1, 0, true, 'T01', true, 1]);
    equal('골드는 그대로고 횟수만 1회', [player.currency.gold, player.state.enhance.attempt_count, player.state.enhance.free_attempt_count], [saved.currency.gold, 1, 1]);
    player = await Player.enter(LoginId);
    const again = await player.raw('enhance_equipment', { ...request, p_session_id: player.sessionId });
    check('재로그인 뒤 재전송해도 최초 응답', same(again, group[0]));
    await player.load('resume', uuid());
    equal('재전송 뒤 저장은 그대로', [differences({ currency: player.currency, active: player.active }, { currency: saved.currency, active: first.state_changes.active_equipment }), player.state.enhance.attempt_count], [[], 1]);
    equal('누적 통계도 1회, 첫 강화 완료로 기록', [(await readStatistics(player)).total_attempts, player.state.tutorial.first_completed], [1, true]);
} else {
    skip('첫 강화', `${LoginId}은 이미 ${before.total_attempts}번 강화했다. 강화한 적이 없는 계정이 필요하다`);
}

// 이미 받은 계정
const next = () => [preview().is_free, preview().free_source, preview().cost, Number(preview().probabilities.success) < 1];
if (before.total_attempts === 0) {
    equal('두 번째 강화는 일반 비용과 확률', next(), [false, null, rules.get('enhance_costs', player.active.current_level).cost, true]);
    // 같은 회차의 두 번째 강화는 실제로 비용을 낸다.
    const second = rules.get('enhance_costs', player.active.current_level).cost;
    const paid = player.request(player.enhancePayload());
    const held = player.currency.gold;
    const answer = await player.raw('enhance_equipment', paid);
    player.apply(answer);
    equal('두 번째 강화의 실제 비용', [answer.error_code, answer.result.actual_cost, answer.result.is_free, answer.result.is_tutorial_adjusted, held - answer.result.actual_cost + answer.result.refund_gold],
        [null, second, false, false, player.currency.gold]);
    check('두 번째 강화를 다시 보내도 최초 응답', (await copies(() => player.raw('enhance_equipment', paid), 3)).every(item => same(item, answer)));
}
await player.startNew();
equal('새 회차에서 다시 주지 않는다', next(), [false, null, cost, true]);
const gold = player.currency.gold;
const adjusted = [];
await enhanceUntil(player, response => adjusted.push(response.result.is_tutorial_adjusted) >= 5, { log, limit: 5 });
check('새 회차의 첫 강화부터 비용을 낸다', player.currency.gold < gold && !adjusted.includes(true), `${gold} → ${player.currency.gold}골드`);
await player.load('sync', uuid());
reportLog(log);
finish();
