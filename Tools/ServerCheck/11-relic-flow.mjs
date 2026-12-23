// 유물과 상점이 관여하는 회생, 마지막 기회 경고, 게임 오버 (계정 인자, 기본 CoreTestC)
// 비용을 45% 올리는 R19를 사고 옆에 R15를 두어 골드를 자연스럽게 바닥낸다. 수백~수천 번 걸리므로 여러 번 실행해 이어 간다.
import { Player, check, equal, finish, skip, uuid } from './lib.mjs';
import { Rules, newLog, reportLog } from './model.mjs';
import { FlowAudit, checkEnded, copies, enhanceOnce, hasEffects, readStatistics } from './flow.mjs';

const LoginId = process.argv[2] ?? 'CoreTestC';
const Deadline = Date.now() + 48000;
const execution = uuid();
const player = await Player.enter(LoginId);
const rules = await Rules.load(player);
const audit = new FlowAudit(rules);
const log = newLog();
// 골드를 늘려 주는 유물
const Useful = ['R02', 'R03', 'R08', 'R09', 'R12', 'R13'];
const seen = {};
const wrong = [];
let enteredAt = 0;
let baseTime = 0;

const owned = () => player.state.relics;
const has = id => owned().some(item => item.relic_id === id);
const price = id => rules.relic(id).price;
const open = () => player.state.shop.slots.filter(slot => !slot.is_purchased && !has(slot.relic_id));
const salePrice = () => (player.active.current_level > player.active.initial_level ? rules.sale(player.active.current_level).gold : 0);
const now = () => {
    const elapsed = baseTime + Math.max(0, Date.now() - enteredAt - 1000);
    return { elapsed_ms: elapsed, active_ms: Math.floor(elapsed / 2) };
};
async function act(name, payload) {
    const response = await player.send(name, payload);
    audit.see(player, response);
    if (!response.success) {
        throw new Error(`${name} 거절: ${response.error_code}`);
    }
    return response;
}
const buy = (slot, replaced) => ({ shop_version: player.state.shop.shop_version, slot_index: slot.slot_index, relic_id: slot.relic_id, ...(replaced && { replace_relic_slot: replaced.slot_index }) });

// 골드로는 아무것도 못 할 때(7골드 미만, 팔 장비 없음) R08을 얻을 길이 남았는지 서버와 따로 계산한다.
const refundOf = item => (['R08', 'R11'].includes(item.relic_id)
    ? Math.floor(price(item.relic_id) * (item.max_uses - item.consumed_uses) / item.max_uses / 2) : Math.floor(price(item.relic_id) / 2));
const view = () => ({ ether: player.currency.ether, free: player.state.shop.free_refresh_remaining, refunds: owned().map(refundOf), shop: open().map(slot => slot.relic_id) });
const afterBuy = (state, id) => {
    const cost = price(id);
    const shop = state.shop.filter(item => item !== id);
    const mine = Math.floor(cost / 2);
    const isFull = state.refunds.length >= 5;
    if (!isFull && state.ether >= cost) {
        return [{ ...state, ether: state.ether - cost, refunds: [...state.refunds, mine], shop }];
    }
    return state.refunds.map((refund, index) => ({ ...state, ether: state.ether + refund - cost, refunds: state.refunds.with(index, mine), shop })).filter(next => next.ether >= 0);
};
const canCertain = state => state.shop.includes('R08') && afterBuy(state, 'R08').length > 0;
const canChance = state => {
    const left = state.ether - (state.free > 0 ? 0 : 1);
    if (left >= 0 && afterBuy({ ...state, ether: left }, 'R08').length > 0) {
        return true;
    }
    return state.shop.some(id => afterBuy(state, id).some(next => canCertain(next) || canChance(next)));
};
const judge = state => {
    if (canCertain(state)) {
        return 'recoverable';
    }
    return canChance(state) ? 'recoverable(확률)' : 'exhausted';
};
const flowText = flow => (flow.status === 'recoverable' && flow.is_chance ? 'recoverable(확률)' : flow.status);

// 마지막 기회 경고를 묻고 기대값과 비교한다. 확인만으로 상태가 바뀌지 않아 버전만 따라간다.
async function askLast(label, action, next) {
    const response = await player.raw('check_recovery', player.request({ action }));
    player.version = response.save_version;
    const expected = judge(next) === 'exhausted';
    const actual = response.result?.is_last_chance;
    seen[`${label} ${expected}`] = (seen[`${label} ${expected}`] ?? 0) + 1;
    if (actual !== expected) {
        wrong.push({ label, actual, expected, error: response.error_code, state: view() });
    }
    return actual;
}

await player.load('check', execution);
const entered = player.runId ? await player.load('resume', execution) : await player.start(execution);
enteredAt = Date.now();
baseTime = entered.result.run.elapsed_ms;
await player.send('update_target_level', { target_level: null, is_enabled: false });
console.log(`시작: ${player.currency.gold}골드 ${player.currency.ether}에테르 +${player.active.current_level} 유물 ${owned().map(item => item.relic_id)}`);

let ended = null;
let mistakes = 0;
// 끝날 수 있는 요청은 같은 내용을 세 번 함께 보낸다.
async function risky(rpcName, payload) {
    const before = await readStatistics(player);
    const time = now();
    const runId = player.runId;
    const request = player.request({ ...payload, play_time: time });
    const [response, ...others] = await copies(() => player.raw(rpcName, request), 3);
    if (!response.success || !others.every(other => JSON.stringify(other) === JSON.stringify(response))) {
        wrong.push({ label: rpcName, error: response.error_code, others: others.map(other => other.error_code) });
        return;
    }
    player.apply(response);
    if (response.state_changes.flow.status === 'exhausted') {
        ended = { status: 'game_over', response, request, rpcName, runId, before, time, runs: 0, execution };
    }
}

// 골드와 팔 장비가 바닥난 상태에서 할 수 있는 일
async function broke() {
    const { flow } = player.state;
    const state = view();
    // 빈칸에는 비싸고 골드에 도움이 안 되는 것을 사고, 다음은 갱신, 에테르가 없으면 환급으로 바꾼다. R19는 마지막에 바꾼다.
    const canPay = state.ether > 0 || state.free > 0;
    const junk = open().filter(slot => !Useful.includes(slot.relic_id) && (canPay ? owned().length < 5 && state.ether >= price(slot.relic_id) : afterBuy(state, slot.relic_id).length > 0))
        .sort((x, y) => price(y.relic_id) - price(x.relic_id))[0];
    const targetOf = slot => [...owned()].reverse().find(item => state.ether + refundOf(item) >= price(slot.relic_id));
    if (player.currency.gold < 7) {
        const expected = judge(state);
        seen[`판정 ${expected}`] = (seen[`판정 ${expected}`] ?? 0) + 1;
        if (flowText(flow) !== expected) {
            wrong.push({ label: '판정', actual: flow, expected, state });
        }
        if (state.ether > 0 || state.free > 0) {
            await askLast('갱신', { type: 'refresh_shop' }, { ...state, ether: state.ether - (state.free > 0 ? 0 : 1), free: Math.max(0, state.free - 1), shop: [] });
        }
        for (const slot of open()) {
            const isDirect = owned().length < 5 && state.ether >= price(slot.relic_id);
            const target = isDirect ? null : owned().find(item => state.ether + refundOf(item) >= price(slot.relic_id));
            if (isDirect || target) {
                const index = owned().indexOf(target);
                const next = isDirect ? afterBuy(state, slot.relic_id)[0]
                    : { ...state, ether: state.ether + refundOf(target) - price(slot.relic_id), refunds: state.refunds.with(index, Math.floor(price(slot.relic_id) / 2)), shop: state.shop.filter(id => id !== slot.relic_id) };
                // R08을 사면 강화할 수 있으므로 마지막 기회가 아니다.
                const action = { type: 'purchase_relic', slot_index: slot.slot_index, relic_id: slot.relic_id, replace_relic_slot: target?.slot_index ?? null };
                await askLast(slot.relic_id === 'R08' ? 'R08 구매' : '다른 유물 구매', action, slot.relic_id === 'R08' ? { ...next, shop: ['R08'], ether: 9 } : next);
            }
        }
    }
    // 확정 경로는 안내를 끝까지 따라가 다시 강화할 수 있는지 본다. 빈칸을 채워야 교체할 수 있으면 여러 번 산다.
    if (!flow.is_chance && flow.first_action?.type === 'purchase_relic' && !seen['안내대로 구매']) {
        seen['안내대로 구매'] = 1;
        const steps = [];
        const isGuided = () => player.state.flow.status === 'recoverable' && !player.state.flow.is_chance && player.state.flow.first_action.type === 'purchase_relic';
        while (isGuided() && steps.length < 10) {
            const first = player.state.flow.first_action;
            const ether = player.currency.ether;
            await act('purchase_relic', { shop_version: player.state.shop.shop_version, slot_index: first.slot_index, relic_id: first.relic_id, ...(first.replace_relic_slot !== null && { replace_relic_slot: first.replace_relic_slot }) });
            steps.push([first.relic_id, first.replace_relic_slot, ether - player.currency.ether === first.ether_cost]);
        }
        equal(`안내를 따라 사면 다시 강화할 수 있다(${player.currency.gold}골드, 구매 ${steps.map(([id, slot]) => (slot === null ? id : `${id}→${slot}번 칸`))})`,
            [player.state.flow.status, player.state.enhance.preview.is_affordable, steps.every(step => step[2])], ['ready', true, true]);
        return;
    }
    // 그 뒤에는 쓸모없는 유물과 갱신에 에테르를 모두 쓴다.
    if (junk) {
        await risky('purchase_relic', buy(junk, canPay ? null : targetOf(junk)));
    } else if (canPay) {
        await risky('refresh_shop', { shop_version: player.state.shop.shop_version });
    } else {
        const slot = open().find(item => afterBuy(state, item.relic_id).length > 0);
        await act('purchase_relic', buy(slot, targetOf(slot)));
    }
}

while (!ended && Date.now() < Deadline && mistakes < 5) {
    const { gold, ether } = player.currency;
    const level = player.active.current_level;
    const isReady = player.state.flow.status === 'ready';
    const offer = open().find(slot => slot.relic_id === 'R19');
    if (!isReady && salePrice() === 0) {
        await broke();
        continue;
    }
    // 바닥나기 전에는 R19를 한 번만 산다.
    const isEarning = owned().length === 0 && gold > 200;
    if (isEarning && offer && ether >= price('R19')) {
        await act('purchase_relic', buy(offer));
        continue;
    }
    if (isEarning && offer && !player.state.shop.slots[offer.slot_index].is_locked) {
        await act('toggle_shop_lock', buy(offer));
        continue;
    }
    if (isEarning && !offer && ether > price('R19')) {
        await act('refresh_shop', { shop_version: player.state.shop.shop_version });
        continue;
    }
    // R19 옆에 R15를 둔다.
    if (has('R19') && !has('R15') && owned().length === 1 && gold > 200 && ether > price('R15')) {
        const crystal = open().find(slot => slot.relic_id === 'R15');
        await act(crystal ? 'purchase_relic' : 'refresh_shop', crystal ? buy(crystal) : { shop_version: player.state.shop.shop_version });
        continue;
    }
    // +15부터는 판매가가 크게 오르므로 그 전에 팔아야 손해가 난다.
    const drainGoal = gold < 60 ? 1 : 12;
    const goal = isEarning ? 15 : drainGoal;
    if (!isReady || level >= goal && salePrice() > 0) {
        await act('sell_equipment', { equipment_id: player.active.instance_id });
        continue;
    }
    const time = now();
    const runId = player.runId;
    const isRisky = gold < 30;
    const before = isRisky ? await readStatistics(player) : null;
    const { response, request } = await enhanceOnce(player, { count: isRisky ? 3 : 1, time, log });
    audit.see(player, response);
    if (!response.success) {
        mistakes += 1;
    } else if (player.state.flow.status === 'exhausted') {
        ended = { status: 'game_over', response, request, rpcName: 'enhance_equipment', runId, before, time, runs: 0, execution };
    }
}

const isAsked = Object.keys(seen).some(key => /true|false/.test(key));
if (isAsked) {
    check('유물·상점이 관여하는 판정과 마지막 기회 경고가 따로 계산한 값과 같다', wrong.length === 0, `${JSON.stringify(seen)}${wrong.length ? ` 오류 ${JSON.stringify(wrong.slice(0, 3))}` : ''}`);
} else {
    skip('유물·상점이 관여하는 회생', '골드가 아직 바닥나지 않았다. 다시 실행하면 이어 간다');
}
if (ended) {
    console.log(`  게임 오버를 만든 요청: ${ended.rpcName}, ${player.currency.gold}골드 ${player.currency.ether}에테르 유물 ${owned().map(item => item.relic_id)}`);
    equal('게임 오버: 버프와 대기 효과 제거, 미리보기 없음', [hasEffects(player.state), player.state.enhance.preview], [false, null]);
    const { next, report, after } = await checkEnded(player, LoginId, ended);
    equal('게임 오버: 결과의 기록', [report.final_state.statistics.total_game_overs, report.statistics.attempt_count, report.final_state.gold, report.final_state.ether],
        [after.total_game_overs, player.state.enhance.attempt_count, player.currency.gold, player.currency.ether]);
    const retries = await copies(() => next.raw('start_game', next.request({ execution_id: execution }, { p_run_id: null, p_expected_version: null })));
    const final = await readStatistics(next);
    equal('게임 오버 뒤 다시 도전을 5개 동시에 보내면 하나만 처리', [retries.filter(item => item.success).length, final.total_runs - after.total_runs, final.total_game_overs - after.total_game_overs], [1, 1, 0]);
    equal('새 회차의 판정과 유물', [retries.find(item => item.success)?.state_changes.flow.status, retries.find(item => item.success)?.state_changes.relics], ['ready', []]);
} else {
    skip('게임 오버', `${log.count}회 강화. 마지막 ${player.currency.gold}골드 ${player.currency.ether}에테르 +${player.active.current_level} 유물 ${owned().map(item => item.relic_id)}`);
}
if (audit.count > 0) {
    audit.report();
}
reportLog(log);
finish();
