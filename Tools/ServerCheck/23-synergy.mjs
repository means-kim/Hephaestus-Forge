// 미확인으로 남았던 것: 시너지 S01·S02·S03·S06과 SB01·SB02의 효과, R15 증폭의 비용과 판매가, 무료 상점 갱신, B02 저장과 강화의 동시 요청
// 사용: 23-synergy.mjs <계정> S01 | S02 | S03 | S06 | amplify | refresh [fresh]. 유물을 모을 때까지 다시 실행해 이어 간다. refresh는 유물 도감 20종을 완성한 계정이 필요하다.
import { Player, check, equal, finish, same, skip, sleep, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { collect, compareSaved, pendingOf, product, relicOf, relogin, sellActive } from './relics.mjs';

const [loginId, part, mode] = process.argv.slice(2);
const isFresh = mode === 'fresh';
const Wanted = { S01: ['R01', 'R06', 'R07'], S02: ['R04', 'R10', 'R17'], S03: ['R06', 'R11', 'R18', 'R17'], S06: ['R01', 'R16', 'R20'], amplify: ['R15', 'R02', 'R03', 'R13'] };
// S03의 R17은 파괴를 늘려 보호를 자주 보려고 함께 낀다.
const log = newLog();
const seen = {};
const wrong = [];
const note = (name, ok = true, detail = '') => {
    seen[name] = (seen[name] ?? 0) + 1;
    ok || wrong.push({ name, detail });
};
const round = value => Math.round(value + 1e-9);
let rules;

// 옆 칸의 R15 하나가 75%를 더한다.
const amplify = (relics, item) => (item.relic_id === 'R15' ? 1 : 1 + 0.75 * relics.filter(x => x.relic_id === 'R15' && Math.abs(x.slot_index - item.slot_index) === 1).length);

// 강화 ADR §2.5의 순서대로 계산한 일반 강화 확률. 파괴 버프와 SB04가 있을 때는 쓰지 않는다.
function expectedRates(state) {
    const relic = id => state.relics.find(item => item.relic_id === id);
    const power = (id, value) => (relic(id) ? value * amplify(state.relics, relic(id)) : 0);
    const has = id => state.synergy.active_ids.includes(id);
    const waits = id => state.synergy.pending.some(item => item.effect_id === id);
    const { combo } = state.enhance;
    const failures = relic('R07') ? Math.floor(relic('R07').growth_count / Math.max(1, round(5 / amplify(state.relics, relic('R07'))))) : 0;
    const add = {
        success: power('R01', 0.05) + Math.min(power('R07', 0.1), power('R07', 0.01) * failures) + (has('S01') ? 0.1 : 0) + (has('S06') ? Math.min(0.15, Math.floor(combo / 5) * 0.03) : 0) + (waits('SB03') ? 0.1 : 0),
        great: power('R04', 0.03) + power('R17', 0.2) + Math.min(power('R14', 0.18), power('R14', 0.03) * (relic('R14')?.growth_count ?? 0)) + Math.min(power('R20', 0.3), power('R20', 0.02) * combo) + (has('S02') ? 0.15 : 0) + (waits('SB01') ? 0.2 : 0),
        destroy: power('R17', 0.075) + (has('S02') ? 0.05 : 0) + (has('S05') ? 0.05 : 0)
    };
    const base = rules.get('enhance_probabilities', state.active_equipment.current_level);
    const p = Object.fromEntries(Object.keys(state.enhance.preview.probabilities).map(key => [key, Number(base[key])]));
    // 여러 결과에서 지금 비율대로 덜어 한 결과로 옮긴다.
    const shift = (from, to, amount) => {
        const total = from.reduce((sum, key) => sum + p[key], 0);
        const moved = Math.min(amount, total);
        if (moved > 0) {
            from.forEach(key => p[key] -= moved * p[key] / total);
            p[to] += moved;
        }
        return moved;
    };
    const Fails = ['failure', 'slip', 'great_failure'];
    const family = () => p.success + p.great_success;
    const dull = Math.min(1, power('R05', 0.25));
    shift(['slip'], 'failure', p.slip * dull);
    shift(['great_failure'], 'failure', p.great_failure * dull);
    shift(['destroy'], 'success', p.destroy * Math.min(1, power('R06', 0.25)));
    shift(['success'], 'destroy', add.destroy);
    shift(Fails, 'great_success', add.great);
    // 성공 증가분은 상한까지 적용할 만큼만 덜어 낸다. S01은 95%에 닿은 뒤의 몫만 파괴도 함께 줄인다.
    const taken = shift(Fails, 'success', Math.min(add.success, Math.max(0, 0.95 - family())));
    if (has('S01') && family() > 0.95 - 1e-9) {
        shift([...Fails, 'destroy'], 'success', Math.min(add.success - taken, Math.max(0, 0.98 - family())));
    }
    shift(['success'], 'failure', Math.max(0, family() - (has('S01') ? 0.98 : 0.95)));
    shift(['destroy'], 'failure', Math.max(0, p.destroy - 0.2));
    shift(Fails, 'success', Math.max(0, 0.4 - family()));
    shift(['destroy'], 'success', Math.max(0, 0.4 - family()));
    // 0.0001 단위로 반올림하고 오차는 실패에서 맞춘다.
    const units = Object.fromEntries(Object.entries(p).map(([key, value]) => [key, Math.round(value * 10000 + 1e-6)]));
    units.failure = 10000 - Object.entries(units).reduce((sum, [key, value]) => sum + (key === 'failure' ? 0 : value), 0);
    // 실패가 모자라면 다른 실패 계열에서 뺀다.
    for (const key of ['slip', 'great_failure', 'destroy']) {
        const moved = Math.min(units[key], Math.max(0, -units.failure));
        units[key] -= moved;
        units.failure += moved;
    }
    // 값이 반올림 경계에 있으면 0.0001만큼 어느 쪽이든 맞다.
    const isEdge = Object.values(p).some(value => Math.abs((value * 10000) % 1 - 0.5) < 1e-3);
    return { units, slack: Number(isEdge) };
}

const hasBuff = state => state.buffs.some(item => item.source_type === 'destruction');
function auditRates(state) {
    if (!state.enhance.preview || state.enhance.preview.is_final || hasBuff(state) || state.synergy.pending.some(item => item.effect_id === 'SB04')) {
        return;
    }
    const actual = state.enhance.preview.probabilities;
    const expected = expectedRates(state);
    const label = ['확률', ...state.synergy.active_ids, ...state.synergy.pending.map(item => item.effect_id)].join(' ');
    note(expected.slack ? '반올림 경계' : '정확히 비교');
    note(label, Object.keys(actual).every(key => Math.abs(Math.round(actual[key] * 10000) - expected.units[key]) <= expected.slack), { level: state.active_equipment.current_level, combo: state.enhance.combo, actual, expected });
}

// 강화 한 번의 시너지 효과: 지급, 사용, 무료, 보호 횟수, 추가 단계
function auditSynergy(before, response) {
    const { result, state_changes: after } = response;
    const had = id => before.synergy.pending.some(item => item.effect_id === id);
    const active = id => before.synergy.active_ids.includes(id);
    const granted = result.synergy_changes.granted.map(item => item.effect_id);
    const consumed = result.synergy_changes.consumed;
    const left = (after.synergy ?? before.synergy).pending.map(item => item.effect_id);
    const isGreat = result.initial_result === 'great_success';
    const detail = { result: result.initial_result, granted, consumed, left, free: result.free_source, protection: result.protection };
    if (active('S02') || had('SB01')) {
        note(`SB01 ${had('SB01') ? '사용' : '없음'}${isGreat && active('S02') ? '·지급' : ''}`,
            same([granted.includes('SB01'), consumed.includes('SB01'), left.filter(id => id === 'SB01').length], [isGreat && active('S02'), had('SB01'), Number(isGreat && active('S02'))]), detail);
    }
    const blocked = result.protection !== null && result.initial_result === 'destroy' && ['R11', 'R18'].includes(result.protection.source_id);
    const isPaidFor = had('SB02') && !before.relics.some(item => item.free_stock > 0);
    if (active('S03') || had('SB02')) {
        note(`SB02 ${isPaidFor ? '사용' : '없음'}${blocked && active('S03') ? '·지급' : ''}`,
            same([granted.includes('SB02'), consumed.includes('SB02'), left.filter(id => id === 'SB02').length, result.actual_cost === 0], [blocked && active('S03'), isPaidFor, Number(blocked && active('S03') || had('SB02') && !isPaidFor), result.is_free])
            && before.enhance.preview.free_source === (isPaidFor ? 'SB02' : before.enhance.preview.free_source), detail);
    }
    if (blocked) {
        const spent = result.relic_changes.events.some(item => item.type === 'consume' && item.relic_id === result.protection.source_id);
        note(`보호 ${result.protection.source_id} ${spent ? '횟수 사용' : '횟수 유지'}`, active('S03') || spent, detail);
        note('보호하면 단계 유지', result.level_after === result.level_before && !result.is_destroyed, detail);
    }
    if (active('S06') && result.initial_result === 'failure') {
        note(`S06 실패 콤보 ${before.enhance.combo >= 2 ? '절반' : '0~1'}`, result.new_combo === Math.floor(before.enhance.combo / 2), [before.enhance.combo, result.new_combo]);
    }
    if (isGreat && !hasBuff(before)) {
        const extra = [['R10', 5], ['R17', 10], ['R20', before.enhance.combo >= 10 ? 6 : 0]].map(([id, value]) => {
            const item = before.relics.find(owned => owned.relic_id === id);
            return item ? round(value * amplify(before.relics, item)) : 0;
        }).reduce((sum, value) => sum + value, 0);
        note(`대성공 추가 +${extra}`, result.level_after === Math.min(99, result.level_before + result.rolled_delta + extra), detail);
    }
}

// 모든 요청을 지나가며 본다: 갱신 비용, 유물 도감 완성의 무료 갱신, 강화의 효과
const send = Player.prototype.send;
Player.prototype.send = async function (name, payload, fields) {
    const before = structuredClone(this.state);
    const response = await send.call(this, name, payload, fields);
    if (!response.success || !before) {
        return response;
    }
    if (name === 'refresh_shop') {
        const free = before.shop.free_refresh_remaining > 0;
        note(free ? '무료 갱신' : '유료 갱신', same([this.currency.ether, this.state.shop.free_refresh_remaining], [before.currency.ether - Number(!free), before.shop.free_refresh_remaining - Number(free)]));
    }
    const isDone = state => state.codex.growth.completed_categories.includes('relic');
    if (name === 'purchase_relic' && isDone(this.state) && !isDone(before)) {
        const { growth } = this.state.codex;
        equal('유물 20종 완성: 최대 1회, 바로 1회 지급', [growth.free_refresh_max, this.state.shop.free_refresh_remaining, this.state.shop.free_refresh_granted_max, before.shop.free_refresh_remaining], [1, 1, 1, 0]);
    }
    if (name === 'enhance_equipment') {
        auditSynergy(before, response);
        auditRates(this.state);
    }
    return response;
};

let player = await Player.enter(loginId);
const execution = uuid();
await player.load('check', execution);
// S01의 98% 상한은 파괴를 늘리는 R17이 없어야 나온다. fresh를 붙이면 새 회차에서 모은다.
const entered = player.runId && !isFresh ? await player.load('resume', execution) : await player.start(execution);
check('회차에 들어가기', entered.success, entered.error_code ?? '');
await player.send('update_target_level', { target_level: null, is_enabled: false });
rules = await Rules.load(player);

// B02가 있는 동안 시간 저장과 강화를 함께 보낸다. 같은 표본이므로 순서와 관계없이 그 시간이 남아야 한다.
async function raceTimer() {
    const rounds = [];
    for (const isSaveFirst of [true, false]) {
        const timer = player.buffTimer;
        if (!timer) {
            break;
        }
        const sample = { instance_id: timer.instance_id, elapsed_ms: timer.elapsed_ms + 700 };
        await sleep(300);
        const save = () => player.raw('update_play_state', player.request({ buff_timer: sample }, { p_expected_version: null }));
        const hit = () => player.raw('enhance_equipment', player.request({ equipment_id: player.active.instance_id, buff_timer: sample }));
        const calls = isSaveFirst ? [save(), hit()] : [hit(), save()];
        const answers = await Promise.all(calls);
        const strike = answers[isSaveFirst ? 1 : 0];
        const version = player.version;
        strike.success && player.apply(strike);
        await player.load('sync', execution);
        rounds.push([answers.map(item => item.error_code ?? '성공'), player.version - version, (player.buffTimer?.elapsed_ms ?? sample.elapsed_ms) - sample.elapsed_ms]);
    }
    equal('B02 시간 저장과 강화를 동시에 보내도 둘 다 반영', rounds, rounds.map(() => [['성공', '성공'], 2, 0]));
    const timer = player.buffTimer;
    if (timer) {
        const { duration_ms: total } = player.state.buffs.find(item => item.source_id === 'B02');
        await sleep(300);
        const last = await player.send('enhance_equipment', { equipment_id: player.active.instance_id, buff_timer: { instance_id: timer.instance_id, elapsed_ms: total } });
        equal('B02의 시간이 다 되면 사라진다', [last.error_code, player.buffTimer], [null, null]);
    }
}

async function playSynergy(id, until) {
    // 왼쪽부터 보호하므로 R11을 앞에 두어 소모와 소진까지 본다.
    if (id === 'S03' && relicOf(player, 'R11').slot_index > relicOf(player, 'R18').slot_index) {
        await player.send('move_relic', { from_slot: relicOf(player, 'R11').slot_index, to_slot: relicOf(player, 'R18').slot_index });
    }
    const kept = {};
    let isTimed = false;
    while (Date.now() < until && player.state.enhance.preview?.is_affordable) {
        const last = await enhanceUntil(player, ({ result }) => {
            const effect = { S02: 'SB01', S03: 'SB02' }[id];
            const isNew = effect && !kept[effect] && pendingOf(player, effect);
            const isTimer = !isTimed && player.buffTimer;
            return isNew || isTimer || result.is_destroyed || player.active.current_level >= (id === 'S03' ? 45 : 30) || !player.state.enhance.preview.is_affordable || Date.now() > until;
        }, { log, limit: 200 });
        if (!last) {
            break;
        }
        const [effect] = ['SB01', 'SB02'].filter(item => pendingOf(player, item) && !kept[item]);
        if (effect) {
            // 새 실행에서도 남아야 한다.
            kept[effect] = true;
            const saved = structuredClone(player.state);
            const { next } = await relogin(loginId);
            player = next;
            equal(`${effect}는 재로그인 뒤에도 남는다`, [Boolean(pendingOf(player, effect)), compareSaved(player.state, saved)], [true, []]);
            continue;
        }
        if (!isTimed && player.buffTimer) {
            isTimed = true;
            await raceTimer();
            continue;
        }
        if (!player.state.synergy.active_ids.includes(id) && !player.state.synergy.pending.length) {
            break;
        }
        if (!last.result.is_destroyed && player.active.current_level > player.active.initial_level) {
            await sellActive(player);
        }
    }
}

if (part in Wanted) {
    // 모으는 동안의 강화도 확률을 함께 검산한다.
    const missing = await collect(player, Wanted[part], { rules, log, deadline: Date.now() + 50000 });
    console.log(`유물 ${player.state.relics.map(item => `${item.slot_index}:${item.relic_id}`)}, ${player.currency.gold}골드 ${player.currency.ether}에테르`);
    if (missing.length > 0) {
        skip(part, `아직 ${missing}이 없다`);
    } else if (part !== 'amplify') {
        equal('시너지 활성', player.state.synergy.active_ids.includes(part), true);
        await playSynergy(part, Date.now() + 45000);
    }
    if (missing.length === 0 && part === 'amplify') {
        const layouts = [['R03', 'R15', 'R13', 'R02'], ['R15', 'R02', null, 'R03', 'R13'], ['R02', 'R15', 'R03', null, 'R13'], ['R13', 'R15', 'R02', null, 'R03']];
        for (const layout of layouts) {
            for (const [slot, id] of layout.entries()) {
                if (id && relicOf(player, id).slot_index !== slot) {
                    await player.send('move_relic', { from_slot: relicOf(player, id).slot_index, to_slot: slot });
                }
            }
            const { relics } = player.state;
            const times = id => amplify(relics, relicOf(player, id));
            await enhanceUntil(player, () => {
                const { cost, is_free: isFree } = player.state.enhance.preview;
                // R19와 R12가 끼면 다른 값이 섞인다.
                const isPlain = !isFree && !relicOf(player, 'R19');
                const expected = round(rules.get('enhance_costs', player.active.current_level).cost * (1 - 0.15 * times('R02')));
                isPlain && note(`R02 비용 ${times('R02')}배`, cost === expected, { cost, expected, level: player.active.current_level });
                return player.active.current_level >= 15 || !player.state.enhance.preview.is_affordable;
            }, { log, limit: 80 });
            const base = rules.sale(player.active.current_level);
            const bonus = Math.min(3, (1 + 0.25 * times('R03')) * (1 + 0.75 * times('R13')));
            const level = player.active.current_level;
            const sale = (await sellActive(player)).result.sold?.[0];
            const isExtra = sale.extra_triggered;
            note(`판매가 R03 ${times('R03')}배 R13 ${times('R13')}배`, isExtra || same([sale.gold, sale.ether], [round(base.gold * bonus), base.ether > 0 ? base.ether + round(2 * times('R13')) : 0]), { level, sale, base, bonus });
        }
    }
}

if (part === 'refresh') {
    const began = await player.startNew(execution);
    const start = player.state.shop;
    if (start.free_refresh_granted_max === 0) {
        skip('무료 갱신', '유물 도감이 아직 완성되지 않았다');
    } else {
        equal('새 회차는 무료 1회로 시작', [began.error_code, start.free_refresh_remaining, start.free_refresh_granted_max], [null, 1, 1]);
        const { ether } = player.currency;
        const locked = start.slots[0];
        await player.send('toggle_shop_lock', product(player, locked));
        const request = player.request({ shop_version: player.state.shop.shop_version });
        const version = player.version;
        const copies = await Promise.all([1, 2, 3, 4].map(() => player.raw('refresh_shop', request)));
        player.apply(copies[0]);
        equal('같은 무료 갱신을 동시에 4번 보내면 한 번만', [copies.every(item => same(item, copies[0])), player.version - version, player.currency.ether - ether, player.state.shop.free_refresh_remaining], [true, 1, 0, 0]);
        equal('잠근 칸은 그대로', player.state.shop.slots[0].relic_id, locked.relic_id);
        player = (await relogin(loginId)).next;
        equal('재로그인해도 다시 주지 않는다', [player.state.shop.free_refresh_remaining, player.state.shop.free_refresh_granted_max], [0, 1]);
        // 남은 에테르를 모두 쓰면 다음 갱신은 거절된다.
        while (player.currency.ether > 0) {
            await player.send('refresh_shop', { shop_version: player.state.shop.shop_version });
        }
        const saved = structuredClone(player.state);
        const refused = await player.send('refresh_shop', { shop_version: player.state.shop.shop_version });
        await player.load('sync', uuid());
        equal('에테르가 없으면 거절하고 상점은 그대로', [refused.error_code, compareSaved(player.state, saved)], ['INSUFFICIENT_ETHER', []]);
        // +15 이상을 팔아 상점이 바뀌어도 무료 횟수는 늘지 않는다.
        await enhanceUntil(player, () => player.active.current_level >= 15 || !player.state.enhance.preview.is_affordable, { log, limit: 80 });
        const shop = player.state.shop.shop_version;
        await sellActive(player);
        equal('판매로 바뀐 상점은 무료 횟수를 건드리지 않는다', [player.state.shop.shop_version > shop, player.state.shop.free_refresh_remaining], [true, 0]);
        // 다음 회차에는 다시 한 번. 에테르가 0이어도 쓸 수 있는지 보려고 먼저 에테르를 쓴다.
        await player.startNew(uuid());
        const [cheap] = player.state.shop.slots.filter(slot => rules.relic(slot.relic_id).price === 1);
        while (cheap && player.currency.ether > 0) {
            const next = player.state.shop.slots.find(slot => !slot.is_purchased && rules.relic(slot.relic_id).price <= player.currency.ether);
            if (!next || !(await player.send('purchase_relic', product(player, next))).success) {
                break;
            }
        }
        const left = player.currency.ether;
        const again = await player.send('refresh_shop', { shop_version: player.state.shop.shop_version });
        equal(`새 회차에 다시 1회(남은 에테르 ${left})`, [again.error_code, player.currency.ether, player.state.shop.free_refresh_remaining], [null, left, 0]);
    }
    // 보관함 이동과 강화: 강화를 먼저 보내 강화가 이기는 경우를 찾는다.
    await enhanceUntil(player, () => player.active.current_level > player.active.initial_level, { log, limit: 20 });
    await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: 0 });
    const winners = [];
    for (let i = 0; i < 8 && !winners.includes('강화'); i += 1) {
        await sleep(300);
        const from = player.state.storage.findIndex(Boolean);
        const hit = player.raw('enhance_equipment', player.request(player.enhancePayload()));
        await sleep(i * 5);
        const move = player.raw('move_storage_slot', player.request({ equipment_id: player.state.storage[from].instance_id, from_slot: from, to_slot: (from + 1) % 5, target_equipment_id: null }));
        const answers = await Promise.all([hit, move]);
        const codes = answers.map(item => item.error_code ?? '성공');
        same([...codes].sort(), ['VERSION_CONFLICT', '성공']) || wrong.push({ name: '이동과 강화', detail: codes });
        const winner = answers.findIndex(item => item.success);
        winners.push(['강화', '이동'][winner] ?? codes);
        player.apply(answers[winner]);
        const shown = structuredClone(player.state);
        await player.load('sync', uuid());
        same(compareSaved(player.state, shown), []) || wrong.push({ name: '이동과 강화 뒤 저장', detail: compareSaved(player.state, shown) });
    }
    check('이동과 강화의 동시 요청에서 강화가 먼저인 경우', winners.includes('강화'), winners.join());
}

check('효과와 확률이 따로 계산한 값과 같다', wrong.length === 0, `${Object.entries(seen).map(([name, count]) => `${name} ${count}`).join(', ')}${wrong.length ? ` / 다름 ${wrong.length}건 ${JSON.stringify(wrong.slice(0, 3))}` : ''}`);
if (log.count > 0) {
    reportLog(log);
}
finish();
