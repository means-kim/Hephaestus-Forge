// 유물을 모으고, 다시 로그인한 상태를 비교하는 공통 기능
import https from 'node:https';
import { Player, check, differences, equal, same, sleep, uuid } from './lib.mjs';
import { readStatistics } from './flow.mjs';
import { enhanceUntil } from './model.mjs';

export const product = (player, slot) => ({ shop_version: player.state.shop.shop_version, slot_index: slot.slot_index, relic_id: slot.relic_id });
export const relicOf = (player, id) => player.state.relics.find(item => item.relic_id === id);
export const pendingOf = (player, id) => player.state.synergy.pending.find(effect => effect.effect_id === id);
export const sellActive = player => player.send('sell_equipment', { equipment_id: player.active.instance_id });

// 진행 중인 회차를 이어 원하는 유물을 모은다. 비싼 것은 잠가 두고 에테르를 모은다. 못 모은 ID를 돌려준다.
export async function collect(player, wanted, { rules, log, deadline }) {
    const missing = () => wanted.filter(id => !relicOf(player, id));
    const price = item => rules.relic(item.relic_id).price;
    while (missing().length > 0 && Date.now() < deadline) {
        const [target] = player.state.shop.slots.filter(slot => !slot.is_purchased && missing().includes(slot.relic_id)).sort((x, y) => price(x) - price(y));
        if (target && price(target) <= player.currency.ether) {
            // 칸이 가득 찼으면 모으지 않는 유물과 바꾼다. 거절되면 되풀이하지 않는다.
            const spare = player.state.relics.length >= 5 ? player.state.relics.find(item => !wanted.includes(item.relic_id)) : null;
            const bought = await player.send('purchase_relic', { ...product(player, target), ...(spare && { replace_relic_slot: spare.slot_index }) });
            if (!bought.success) {
                check('유물 구매', false, bought.error_code);
                break;
            }
            continue;
        }
        if (target && !player.state.shop.slots.some(slot => slot.is_locked)) {
            await player.send('toggle_shop_lock', product(player, target));
        }
        if (!target && player.currency.ether > 8) {
            await player.send('refresh_shop', { shop_version: player.state.shop.shop_version });
            continue;
        }
        const goal = player.currency.gold > 4000 ? 30 : 20;
        await enhanceUntil(player, () => player.active.current_level >= goal || !player.state.enhance.preview.is_affordable || Date.now() > deadline, { log, limit: 200 });
        if (Date.now() < deadline) {
            await sellActive(player);
        }
    }
    return missing();
}

// 저장에 남아야 하는 값. 새 실행에서는 파괴 버프(B)만 사라진다. 미리보기는 그 버프로 달라질 수 있어 뺀다.
const lasting = state => ({
    ...Object.fromEntries(['active_equipment', 'storage', 'currency', 'relics', 'shop', 'synergy', 'codex'].filter(key => key in state).map(key => [key, state[key]])),
    combo: state.enhance.combo, attempts: state.enhance.attempt_count, free: state.enhance.free_attempt_count,
    effects: state.buffs.filter(buff => buff.source_type !== 'destruction')
});
export const compareSaved = (actual, expected) => differences(lasting(actual), lasting(expected));

// 껐다 켠 것처럼 새로 로그인해 새 실행으로 이어한다.
export async function relogin(loginId) {
    const next = await Player.enter(loginId);
    const resumed = await next.load('resume', uuid());
    return { next, resumed };
}

// 요청을 보내자마자 연결을 끊고, 재전송하지 않은 채 다시 로그인한다. 새로 로그인한 접속을 돌려준다.
// 너무 일찍 끊으면 요청이 서버에 닿지 않는다. 그때는 저장이 그대로인지 보고 더 늦게 끊어 다시 한다.
export async function loseResponse(player, loginId, label, rpcName, payload, delay = 20) {
    const before = await readStatistics(player);
    const version = player.version;
    const request = player.request(payload);
    await sleep(250);
    await new Promise(resolve => {
        const connection = https.request(...player.connection(rpcName));
        connection.on('error', resolve);
        connection.end(JSON.stringify(request), () => setTimeout(() => { connection.destroy(); resolve(); }, delay));
    });
    await sleep(1000);
    const { next, resumed } = await relogin(loginId);
    const middle = await readStatistics(next);
    if (next.version === version + 1 && delay < 60) {
        equal(`닿지 못한 요청은 저장을 바꾸지 않는다: ${label}`, compareSaved(next.state, player.state), []);
        return loseResponse(next, loginId, label, rpcName, payload, delay + 20);
    }
    // 다시 켠 뒤 같은 요청을 새 세션으로 보내면 확정된 응답이 와야 한다.
    const answer = await next.raw(rpcName, { ...request, p_session_id: next.sessionId });
    const expected = { ...player.state, ...answer.state_changes, enhance: { ...player.state.enhance, ...answer.state_changes?.enhance } };
    const after = await readStatistics(next);
    equal(`응답을 잃고 재로그인: ${label}`, [resumed.error_code, answer.error_code, answer.save_version, answer.success && compareSaved(next.state, expected), same(after, middle), after.total_attempts - before.total_attempts],
        [null, null, version + 1, [], true, Number(rpcName === 'enhance_equipment')]);
    await next.load('sync', uuid());
    equal(`재전송해도 저장은 그대로: ${label}`, compareSaved(next.state, expected), []);
    return next;
}
