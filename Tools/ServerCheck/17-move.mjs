// 유물 이동 뒤의 비용(relic_move_preview): R15가 옆에 있을 때와 떨어졌을 때의 미리보기와 실제 비용, 동시 이동 (계정을 인자로 받는다)
// R15와 비용 유물(R19 또는 R02)이 필요하다. 못 모으면 다시 실행해 이어 간다.
import { Player, check, differences, equal, finish, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { collect, relicOf } from './relics.mjs';

const loginId = process.argv[2];
const player = await Player.enter(loginId);
const execution = uuid();
await player.load('check', execution);
const entered = player.runId ? await player.load('resume', execution) : await player.start(execution);
check('회차에 들어가기', entered.success, entered.error_code ?? '');
await player.send('update_target_level', { target_level: null, is_enabled: false });
const rules = await Rules.load(player);
const log = newLog();
const missing = await collect(player, ['R15', 'R19'], { rules, log, deadline: Date.now() + 45000 });
console.log(`유물 ${player.state.relics.map(item => `${item.slot_index}:${item.relic_id}`)}, ${player.currency.gold}골드 ${player.currency.ether}에테르`);

const slotOf = id => relicOf(player, id).slot_index;
const move = (from, to, fields) => player.request({ from_slot: from, to_slot: to }, fields);
// 다른 비용 유물이 없을 때의 비용. R19는 45% 올리고, 옆의 R15가 그 값을 1.75배로 키운다.
const costOf = () => {
    const isNear = Math.abs(slotOf('R19') - slotOf('R15')) === 1;
    return Math.round(rules.get('enhance_costs', player.active.current_level).cost * (isNear ? 17875 : 14500) / 10000);
};

if (missing.length > 0) {
    skip('유물 이동 뒤의 비용', `아직 ${missing}이 없다`);
} else {
    const isPlain = !player.state.relics.some(item => ['R02', 'R12'].includes(item.relic_id)) && !player.state.enhance.preview.is_free;
    // 1단계 비용은 작아 반올림에 묻히므로 단계를 올린다.
    await enhanceUntil(player, () => player.active.current_level >= 15 || !player.state.enhance.preview.is_affordable, { log, limit: 80 });
    const costs = [];
    for (const [r15, r19] of [[0, 1], [0, 3], [4, 3], [4, 0]]) {
        for (const [id, slot] of [['R15', r15], ['R19', r19]]) {
            if (slotOf(id) === slot) {
                continue;
            }
            const version = player.version;
            const moved = await player.send('move_relic', { from_slot: slotOf(id), to_slot: slot });
            const shown = structuredClone(player.state);
            const isRight = moved.success && player.version === version + 1 && slotOf(id) === slot && Boolean(moved.state_changes.enhance?.preview);
            await player.load('sync', execution);
            costs.push([isRight, differences(shown, player.state).length, shown.enhance.preview.cost, isPlain ? costOf() : shown.enhance.preview.cost]);
        }
    }
    equal('이동 응답의 유물·비용이 다시 받은 상태와 같다', costs.filter(([isRight, wrong]) => !isRight || wrong > 0), []);
    check('이동할 때마다 비용이 배율대로 바뀐다', costs.every(([,, cost, expected]) => cost === expected) && new Set(costs.map(([,, cost]) => cost)).size > 1,
        `+${player.active.current_level}: ${costs.map(([,, cost, expected]) => `${cost}/${expected}`)}${isPlain ? '' : ' (다른 비용 유물이 있어 기대값 제외)'}`);

    // 옆으로 옮긴 직후의 강화가 새 비용을 낸다.
    const near = slotOf('R15') + (slotOf('R15') === 4 ? -1 : 1);
    if (slotOf('R19') !== near) {
        await player.send('move_relic', { from_slot: slotOf('R19'), to_slot: near });
    }
    const cost = player.state.enhance.preview.cost;
    const paid = await enhanceUntil(player, () => true, { log, limit: 1 });
    equal('이동 직후 강화의 실제 비용', [paid?.result.actual_cost, isPlain], [cost, isPlain]);

    // 재전송과 동시 요청
    const version = player.version;
    const request = move(slotOf('R19'), slotOf('R15'));
    const copies = await Promise.all([1, 2, 3, 4].map(() => player.raw('move_relic', request)));
    const later = await player.raw('move_relic', request);
    equal('같은 이동을 동시에 4번, 다시 1번 보내면 한 번만', [copies.every(item => same(item, later)), later.error_code, later.save_version], [true, null, version + 1]);
    player.apply(later);
    const slots = player.state.relics.map(item => item.slot_index);
    const rivals = await Promise.all([0, 1, 2, 3, 4].filter(slot => slot !== slots[0]).map(slot => player.raw('move_relic', move(slots[0], slot))));
    equal('서로 다른 이동을 동시에 보내면 하나만 성공', rivals.map(item => item.error_code ?? '성공').sort(), ['VERSION_CONFLICT', 'VERSION_CONFLICT', 'VERSION_CONFLICT', '성공']);
    player.apply(rivals.find(item => item.success));
    const both = await Promise.all([player.raw('move_relic', move(slotOf('R19'), (slotOf('R19') + 1) % 5)), player.raw('enhance_equipment', player.request(player.enhancePayload()))]);
    equal('이동과 강화를 같은 버전으로 동시에 보내면 하나만 성공', both.map(item => item.error_code ?? '성공').sort(), ['VERSION_CONFLICT', '성공']);
    player.apply(both.find(item => item.success));
    const shown = structuredClone(player.state);
    await player.load('sync', execution);
    equal('동시 요청 뒤의 상태가 저장된 상태와 같다', differences(shown, player.state).filter(key => key !== 'codex'), []);

    // 거절은 자리도 비용도 버전도 바꾸지 않는다.
    const empty = [0, 1, 2, 3, 4].find(slot => !player.state.relics.some(item => item.slot_index === slot));
    const wrong = [[move(0, 5), 'INVALID_REQUEST'], [move(1, 1), 'INVALID_REQUEST'], [move('0', 1), 'INVALID_REQUEST'], [move(slots[0], 1, { p_run_id: uuid() }), 'INVALID_GAME_STATE'],
        [move(0, 1, { p_expected_version: player.version - 1 }), 'VERSION_CONFLICT'], ...(empty === undefined ? [] : [[move(empty, (empty + 1) % 5), 'INVALID_RELIC']])];
    const refused = [];
    for (const [item, code] of wrong) {
        refused.push([(await player.raw('move_relic', item)).error_code, code]);
    }
    equal(`잘못된 이동 ${wrong.length}종 거절`, refused.filter(([actual, code]) => actual !== code), []);
    const kept = structuredClone(player.state);
    const last = player.version;
    await player.load('sync', execution);
    equal('거절 뒤 그대로(sync 1회만 증가)', [differences(player.state, kept), player.version], [[], last + 1]);
}
reportLog(log);
finish();
