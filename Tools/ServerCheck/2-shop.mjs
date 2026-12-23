// 순서 1의 상점: 잠금 → 갱신 → 구매 → 교체 구매 → 배치 → 이어하기 (CoreTestA의 진행 중인 회차를 이어서 쓴다)
import { Player, check, differences, equal, finish, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';

const TimeLimit = 38000;
const startedAt = Date.now();
const execution = uuid();
const player = await Player.enter('CoreTestA');
await player.load('check', execution);
const entered = player.runId ? await player.load('resume', execution) : await player.start(execution);
check('회차에 들어가기', entered.success, entered.error_code ?? '');
await player.send('update_target_level', { target_level: null, is_enabled: false });
const rules = await Rules.load(player);
const log = newLog();
const saleErrors = [];
let saleCount = 0;

const shop = () => player.state.shop;
const product = slot => ({ shop_version: shop().shop_version, slot_index: slot.slot_index, relic_id: slot.relic_id });
const price = slot => rules.relic(slot.relic_id).price;
const isRelicFull = () => player.state.relics.length >= 5;

// 거절되고 상태가 하나도 바뀌지 않는지 확인한다.
async function refuse(name, rpcName, payload, code) {
    const before = structuredClone(player.state);
    const response = await player.raw(rpcName, player.request(payload));
    await player.load('sync', execution);
    equal(`거절 뒤 원상태: ${name}`, [response.error_code, differences(player.state, before)], [code, []]);
}

// +15 이상까지 강화해 팔고 에테르를 얻는다.
async function earn() {
    const reached = await enhanceUntil(player, ({ result }) => result.level_after >= 15 && !result.is_destroyed, { log, limit: 90 });
    if (!reached) {
        return false;
    }
    const level = player.active.current_level;
    const before = structuredClone(player.state);
    const sold = await player.send('sell_equipment', { equipment_id: player.active.instance_id });
    const item = sold.result?.sold[0];
    const base = rules.sale(level);
    const ids = before.relics.map(relic => relic.relic_id);
    const errors = [];
    if (!sold.success || item.base_price !== base.gold) {
        errors.push('기본가');
    }
    // 증폭(R15)과 시너지가 없을 때만 배율을 손으로 계산할 수 있다.
    if (!ids.includes('R15') && before.synergy.active_ids.length === 0) {
        const bonus = (ids.includes('R03') ? 1.25 : 1) * (ids.includes('R13') ? 1.75 : 1);
        const extra = item.extra_triggered ? 1.5 : 1;
        const isEtherRight = item.ether === base.ether + (ids.includes('R13') ? 2 : 0);
        if (Math.abs(item.gold - base.gold * bonus * extra) > 0.5 || !isEtherRight) {
            errors.push('배율');
        }
    }
    if (player.currency.gold !== before.currency.gold + sold.result.total_gold) {
        errors.push('골드');
    }
    if (player.currency.ether !== before.currency.ether + sold.result.total_ether) {
        errors.push('에테르');
    }
    if (shop().shop_version !== before.shop.shop_version + 1) {
        errors.push('상점 갱신');
    }
    saleCount += 1;
    if (errors.length > 0) {
        saleErrors.push({ errors, level, ids, item });
    }
    return true;
}

async function buy(slot, replaced) {
    const before = structuredClone(player.state);
    const payload = product(slot);
    if (replaced) {
        payload.replace_relic_slot = replaced.slot_index;
    }
    const bought = await player.send('purchase_relic', payload);
    const result = bought.result ?? {};
    const ids = player.state.relics.map(relic => relic.relic_id);
    const label = replaced ? `교체 구매 ${replaced.relic_id} → ${slot.relic_id}` : `구매 ${slot.relic_id}`;
    equal(`${label}: 가격·에테르·장착·상품·도감`, [
        bought.error_code, result.price, player.currency.ether, ids.includes(slot.relic_id), !replaced || !ids.includes(replaced.relic_id),
        shop().slots[slot.slot_index].is_purchased, player.state.codex.entries.find(entry => entry.content_id === slot.relic_id)?.status
    ], [null, price(slot), before.currency.ether - price(slot) + (result.refund ?? 0), true, true, true, 'registered']);
    if (replaced) {
        const isConsumable = ['R08', 'R11'].includes(replaced.relic_id);
        const half = Math.floor(rules.relic(replaced.relic_id).price / 2);
        check('반환액은 가격의 절반을 내림한 값 이하', isConsumable ? result.refund <= half : result.refund === half, `${result.refund}`);
    }
    return bought;
}

// 잠금
const [slotA, slotB] = shop().slots.filter(slot => !slot.is_purchased);
if (slotB) {
    if (!shop().slots[slotA.slot_index].is_locked) {
        await player.send('toggle_shop_lock', product(slotA));
    }
    equal('상품 잠금', shop().slots.filter(slot => slot.is_locked).map(slot => slot.slot_index), [slotA.slot_index]);
    await player.send('toggle_shop_lock', product(slotB));
    equal('다른 상품을 잠그면 잠금이 옮겨 간다', shop().slots.filter(slot => slot.is_locked).map(slot => slot.slot_index), [slotB.slot_index]);
} else {
    skip('상품 잠금', '구매하지 않은 상품이 두 개보다 적다');
}
await refuse('낡은 상품 버전으로 갱신', 'refresh_shop', { shop_version: shop().shop_version - 1 }, 'SHOP_CHANGED');
await refuse('다른 유물 ID로 구매', 'purchase_relic', { ...product(shop().slots[0]), relic_id: 'R99' }, 'SHOP_CHANGED');
await refuse('범위 밖 상품 칸', 'purchase_relic', { ...product(shop().slots[0]), slot_index: 3 }, 'INVALID_REQUEST');

// 갱신: 무료 횟수를 먼저 쓰고 없으면 1에테르
if (player.currency.ether === 0 && shop().free_refresh_remaining === 0) {
    await earn();
}
const beforeRefresh = structuredClone(player.state);
const isFree = beforeRefresh.shop.free_refresh_remaining > 0;
const refreshed = await player.send('refresh_shop', { shop_version: shop().shop_version });
const locked = beforeRefresh.shop.slots.find(slot => slot.is_locked);
equal(`수동 갱신(${isFree ? '무료' : '1에테르'})`, [refreshed.error_code, player.currency.ether, shop().shop_version],
    [null, beforeRefresh.currency.ether - (isFree ? 0 : 1), beforeRefresh.shop.shop_version + 1]);
if (locked) {
    const kept = shop().slots[locked.slot_index];
    equal('갱신해도 잠긴 상품 유지', [kept.relic_id, kept.is_locked], [locked.relic_id, true]);
}

// 유물을 다섯 칸까지 모으고 교체 구매까지 한다
let hasChecked = {};
while (Date.now() - startedAt < TimeLimit && !hasChecked.fullReplace) {
    const open = shop().slots.filter(slot => !slot.is_purchased).sort((x, y) => price(x) - price(y));
    const cheapest = open[0];
    const canBuy = cheapest && price(cheapest) <= player.currency.ether;
    if (cheapest && !canBuy && !hasChecked.poor) {
        hasChecked.poor = true;
        await refuse('에테르 부족 구매', 'purchase_relic', product(cheapest),
            isRelicFull() ? 'INVALID_RELIC' : 'INSUFFICIENT_ETHER');
    }
    const worthless = player.state.relics.find(relic => Math.floor(rules.relic(relic.relic_id).price / 2) === 0);
    const expensive = open.at(-1);
    if (expensive && worthless && price(expensive) > player.currency.ether && !hasChecked.poorReplace) {
        hasChecked.poorReplace = true;
        await refuse('반환액을 더해도 모자란 교체 구매', 'purchase_relic',
            { ...product(expensive), replace_relic_slot: worthless.slot_index }, 'INSUFFICIENT_ETHER');
    }
    if (canBuy && !isRelicFull()) {
        if (player.state.relics.length > 0 && !hasChecked.needless) {
            hasChecked.needless = true;
            await refuse('빈 칸과 잔액이 있는데 교체 구매', 'purchase_relic',
                { ...product(cheapest), replace_relic_slot: player.state.relics[0].slot_index }, 'INVALID_REQUEST');
        }
        await buy(cheapest);
        if (!hasChecked.twice) {
            hasChecked.twice = true;
            await refuse('이미 산 상품 구매', 'purchase_relic', product(cheapest), 'SHOP_CHANGED');
            await refuse('산 상품 잠금', 'toggle_shop_lock', product(cheapest), 'SHOP_CHANGED');
        }
        continue;
    }
    if (canBuy) {
        await refuse('유물 칸이 가득 찬 일반 구매', 'purchase_relic', product(cheapest), 'INVALID_RELIC');
        await buy(cheapest, player.state.relics[0]);
        hasChecked.fullReplace = true;
        continue;
    }
    if (!await earn()) {
        break;
    }
}
for (const [key, name] of [['poor', '에테르 부족 구매'], ['poorReplace', '모자란 교체 구매의 원복'], ['fullReplace', '가득 찬 상태의 교체 구매']]) {
    if (!hasChecked[key]) {
        skip(name, '제한 시간 안에 그 상태가 되지 않았다');
    }
}
check('판매가·유물 배율·에테르·자동 갱신 검산', saleErrors.length === 0 && saleCount > 0,
    `${saleCount}회${saleErrors.length ? ` ${JSON.stringify(saleErrors.slice(0, 3))}` : ''}`);
reportLog(log);

// 유물 배치
const [moving] = player.state.relics;
if (moving) {
    const target = (moving.slot_index + 1) % 5;
    const other = player.state.relics.find(relic => relic.slot_index === target);
    const moved = await player.send('move_relic', { from_slot: moving.slot_index, to_slot: target });
    const at = index => player.state.relics.find(relic => relic.slot_index === index)?.relic_id;
    equal('유물 이동과 자리 교환', [moved.result?.is_swapped, at(target), at(moving.slot_index)], [Boolean(other), moving.relic_id, other?.relic_id]);
    await refuse('같은 칸으로 유물 이동', 'move_relic', { from_slot: target, to_slot: target }, 'INVALID_REQUEST');
} else {
    skip('유물 배치', '유물이 없다');
}

// 이어하기
const forLock = shop().slots.find(slot => !slot.is_purchased && !slot.is_locked);
if (forLock) {
    await player.send('toggle_shop_lock', product(forLock));
}
await player.load('sync', execution);
const saved = structuredClone(player.state);
const next = await Player.enter('CoreTestA');
const resumed = await next.load('resume', uuid());
equal('이어하기 뒤 유물·상점·재화·도감·장비가 그대로다',
    [resumed.error_code, ...['relics', 'shop', 'currency', 'codex', 'active_equipment', 'storage', 'synergy', 'run'].filter(key =>
        differences({ [key]: next.state[key] }, { [key]: saved[key] }).length > 0)], [null]);
console.log(`보유 유물 ${next.state.relics.map(relic => relic.relic_id)}, 버전 ${next.version}`);
finish();
