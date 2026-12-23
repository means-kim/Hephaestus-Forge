// 회생 판정의 기대값과, 회차가 끝난 뒤의 공통 검사. 유물이 없거나, 비용을 올리는 R19와 그것을 증폭하는 R15만 있는 상태를 다룬다.
import { Player, check, differences, equal, http, same, sleep, uuid } from './lib.mjs';
import { auditEnhance } from './model.mjs';

const Copies = 5;
export const copies = (action, count = Copies) => Promise.all(Array.from({ length: count }, action));

// 서버 계산과 따로 만든 판정. 에테르가 있으면 상점 경로가 생기므로 골드 경로까지만 정한다.
export function expectFlow(state, rules) {
    const gold = state.currency.gold;
    const active = state.active_equipment;
    const ids = state.relics.map(relic => relic.relic_id);
    if (ids.some(id => id !== 'R19' && id !== 'R15')) {
        return null;
    }
    // R19는 비용을 45% 올리고, 바로 옆의 R15가 그 값을 1.75배로 키운다. 반올림이 어긋나지 않게 정수로 곱한다.
    const slotOf = id => state.relics.find(relic => relic.relic_id === id)?.slot_index;
    const increase = Math.abs(slotOf('R19') - slotOf('R15')) === 1 ? 7875 : 4500;
    const rate = 10000 + (ids.includes('R19') ? increase : 0);
    const costOf = level => (level === 99 ? 0 : Math.round(rules.get('enhance_costs', level).cost * rate / 10000));
    const priceOf = item => (item.current_level > item.initial_level ? rules.sale(item.current_level).gold : 0);
    const cost = costOf(active.current_level);
    const flow = { status: 'ready', gold, cost, shortage: Math.max(0, cost - gold), is_chance: false, first_action: null };
    if (gold >= cost) {
        return flow;
    }
    const newCost = costOf(0);
    const stored = storedItems(state).sort((x, y) => priceOf(x) - priceOf(y) || x.slot_index - y.slot_index);
    const sell = item => ({ type: 'sell_equipment', equipment_id: item.instance_id, slot_index: item.slot_index ?? null, gold_gain: priceOf(item) });
    const recover = action => ({ ...flow, status: 'recoverable', first_action: action });
    if (priceOf(active) > 0) {
        const empty = [0, 1, 2, 3, 4].find(index => !stored.some(item => item.slot_index === index));
        if (empty !== undefined && gold >= newCost) {
            return recover({ type: 'store_equipment', equipment_id: active.instance_id, slot_index: empty });
        }
        const swap = stored.filter(item => gold >= costOf(item.current_level)).sort((x, y) => y.current_level - x.current_level)[0];
        if (swap) {
            return recover({ type: 'swap_equipment', equipment_id: swap.instance_id, slot_index: swap.slot_index });
        }
    }
    const single = stored.find(item => gold + priceOf(item) >= cost);
    if (single) {
        return recover(sell(single));
    }
    if (gold + priceOf(active) >= newCost) {
        return recover(sell(active));
    }
    if (gold + [active, ...stored].reduce((sum, item) => sum + priceOf(item), 0) >= newCost) {
        return recover(sell(stored.at(-1)));
    }
    return state.currency.ether > 0 || ids.length > 0 ? null : { ...flow, status: 'exhausted' };
}

const storedItems = state => (state.storage?.slots ?? state.storage ?? []).map((slot, index) =>
    (slot?.equipment ? { slot_index: slot.slot_index ?? index, ...slot.equipment } : slot)).filter(item => item?.instance_id);

// 응답의 판정이 기대와 같은지 본다. 다르면 내용을 모은다.
export class FlowAudit {
    constructor(rules) {
        Object.assign(this, { rules, count: 0, statuses: {}, actions: {}, errors: [], unknown: 0 });
    }

    see(player, response) {
        if (!response.success) {
            return;
        }
        const actual = response.state_changes.flow;
        const expected = expectFlow(player.state, this.rules);
        this.count += 1;
        this.statuses[actual?.status] = (this.statuses[actual?.status] ?? 0) + 1;
        const type = actual?.first_action?.type;
        if (type) {
            this.actions[type] = (this.actions[type] ?? 0) + 1;
        }
        if (!expected) {
            this.unknown += 1;
        } else if (!actual || differences(actual, expected).length > 0) {
            this.errors.push({ actual, expected });
        }
    }

    report() {
        check('응답마다 회생 판정과 첫 행동이 따로 계산한 값과 같다', this.count > 0 && this.errors.length === 0,
            `${this.count}회 ${JSON.stringify(this.statuses)} 첫 행동 ${JSON.stringify(this.actions)} 비교 제외 ${this.unknown}`
            + (this.errors.length ? ` 오류 ${this.errors.length}건 ${JSON.stringify(this.errors.slice(0, 2))}` : ''));
    }
}

export const readStatistics = async player => (await http('GET',
    '/rest/v1/player_statistics?select=total_runs,total_game_overs,total_abandons,total_clears,total_attempts,total_play_ms', { token: player.token })).body[0];

// 회차 시간을 실제 흐른 시간 안에서 만든다.
export const playTime = startedAt => {
    const elapsed = Math.max(0, Date.now() - startedAt - 1500);
    return { elapsed_ms: elapsed, active_ms: Math.floor(elapsed / 2) };
};

// 강화 한 번을 같은 ID로 여러 번 보내고, 응답이 모두 같은지와 결과를 검산한다.
export async function enhanceOnce(player, { count = 1, time, log }) {
    await sleep(Math.max(0, 200 - (Date.now() - (player.enhancedAt ?? 0))));
    player.enhancedAt = Date.now();
    const before = structuredClone(player.state);
    const version = player.version;
    const request = player.request({ ...player.enhancePayload(), play_time: time });
    const [response, ...others] = await copies(() => player.raw('enhance_equipment', request), count);
    if (!others.every(other => same(other, response))) {
        log.errors.push({ errors: ['재전송 응답'], result: response.result });
    }
    if (!response.success) {
        log.rejected.push(response.error_code);
        return { response, request };
    }
    player.apply(response);
    // 게임 오버가 되면 미리보기와 버프가 비므로 나머지 값만 검산한다.
    const errors = auditEnhance(before, response);
    if (response.save_version !== version + 1) {
        errors.push('버전');
    }
    log.count += 1;
    log.results[response.result.initial_result] = (log.results[response.result.initial_result] ?? 0) + 1;
    if (errors.length > 0) {
        log.errors.push({ errors, result: response.result });
    }
    return { response, request };
}

// 끝난 회차: 결과 내용, 통계, 쓰기 거절, 재접속, 결과 확인
export async function checkEnded(player, loginId, { status, response, request, rpcName, runId, before, time, runs, execution }) {
    const report = response.result.run_result;
    equal(`${status}: 결과의 회차·사유·단계·시간`, [report?.run_id, report?.status, report?.ending_phase, report?.elapsed_ms, report?.clear_ms],
        [runId, status, 'result', time.elapsed_ms, null]);
    const again = await copies(() => player.raw(rpcName, request), 3);
    check(`${status}: 확정한 요청을 다시 보내도 최초 응답`, again.every(item => same(item, response)));
    const isOver = status === 'game_over';
    const after = await readStatistics(player);
    equal(`${status}: 종료 횟수는 한 번만 오르고 회차 수는 그대로`,
        [after.total_game_overs - before.total_game_overs, after.total_abandons - before.total_abandons, after.total_clears - before.total_clears, after.total_runs - before.total_runs],
        [Number(isOver), Number(!isOver), 0, runs]);
    const [row] = (await http('GET', `/rest/v1/game_runs?select=status,end_reason,elapsed_ms,active_ms,ended_at&run_id=eq.${runId}`, { token: player.token })).body;
    equal(`${status}: 저장된 회차`, [row.status, row.end_reason, row.elapsed_ms, row.active_ms, row.ended_at !== null], [status, status, time.elapsed_ms, time.active_ms, true]);

    player.version = response.save_version;
    const id = player.active.instance_id;
    const slot = player.state.shop.slots[0];
    const product = { shop_version: player.state.shop.shop_version, slot_index: slot.slot_index, relic_id: slot.relic_id };
    const writes = [['enhance_equipment', player.enhancePayload()], ['sell_equipment', { equipment_id: id }], ['store_equipment', { equipment_id: id, slot_index: 0 }],
        ['refresh_shop', { shop_version: product.shop_version }], ['purchase_relic', product], ['toggle_shop_lock', product], ['move_relic', { from_slot: 0, to_slot: 1 }],
        ['check_recovery', { action: null }], ['finish_run', {}], ['update_play_state', { play_time: { elapsed_ms: 9e8, active_ms: 9e8 } }]];
    const refused = [];
    for (let i = 0; i < writes.length; i += 5) {
        const part = writes.slice(i, i + 5);
        const answers = await Promise.all(part.map(([name, payload]) => player.raw(name, player.request(payload, { p_run_id: runId }))));
        answers.forEach((answer, n) => answer.error_code !== 'INVALID_GAME_STATE' && refused.push([part[n][0], answer.error_code]));
    }
    equal(`${status}: 끝난 회차의 요청 ${writes.length}종 거절`, refused, []);
    equal(`${status}: 거절 뒤 통계 그대로`, await readStatistics(player), after);
    const entering = [];
    for (const mode of ['resume', 'sync']) {
        entering.push((await player.load(mode, execution)).error_code);
    }
    equal(`${status}: 이어하기 거절`, entering, ['INVALID_GAME_STATE', 'INVALID_GAME_STATE']);

    // 결과를 확인하기 전에 껐다 켠 경우
    const next = await Player.enter(loginId);
    const title = await next.load('check', uuid());
    equal(`${status}: 다시 로그인하면 같은 결과가 온다`, differences(title.result.run_result ?? {}, report), []);
    return { next, report, after };
}

// 끝난 회차에서 버프와 대기 효과가 지워졌는지 본다.
export const hasEffects = state => /"(B0\d|SB0\d)"/.test(JSON.stringify([state.buffs, state.synergy]));
