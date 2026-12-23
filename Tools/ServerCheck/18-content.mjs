// 상점, 보관함, 도감에서 실제 서버로만 드러나는 사례: 도중에 꺼짐, 서로 다른 행동의 동시 요청, 도감 확인과 등록의 겹침
// 사용: 18-content.mjs <계정> <storage|shop|codex>
import { Player, differences, equal, finish, http, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { compareSaved, loseResponse, product, relogin, sellActive } from './relics.mjs';

const [loginId, part] = process.argv.slice(2);
const Deadline = Date.now() + 55000;
let player = await Player.enter(loginId);
const execution = uuid();
await player.startNew(execution);
await player.send('update_target_level', { target_level: null, is_enabled: false });
const rules = await Rules.load(player);
const log = newLog();
const price = slot => rules.relic(slot.relic_id).price;
const reach = level => enhanceUntil(player, () => player.active.current_level >= level || !player.state.enhance.preview.is_affordable || Date.now() > Deadline, { log, limit: 120 });
const items = () => [player.active, ...player.state.storage.filter(Boolean)].map(item => item.instance_id);
const entry = id => player.state.codex.entries.find(item => item.content_id === id);
const kill = async (label, name, payload) => player = await loseResponse(player, loginId, label, name, payload);

// 응답을 받은 직후(연출 중) 꺼진 경우: 확정한 상태가 새 실행에 그대로 있어야 한다.
async function quitAfter(label, name, payload) {
    const response = await player.send(name, payload);
    const saved = structuredClone(player.state);
    player = (await relogin(loginId)).next;
    equal(`응답 직후 종료: ${label}`, [response.error_code, compareSaved(player.state, saved)], [null, []]);
}

// 같은 버전의 서로 다른 행동을 동시에 보내면 하나만 반영된다. 자기 화면에 적용한 결과가 저장과 같아야 한다.
async function clash(label, actions) {
    const answers = await Promise.all(actions.map(([name, payload]) => player.raw(name, player.request(payload))));
    const winner = answers.findIndex(answer => answer.success);
    const before = player.version;
    if (winner >= 0) {
        player.apply(answers[winner]);
    }
    const shown = structuredClone(player.state);
    await player.load('sync', uuid());
    equal(`동시 요청은 하나만: ${label}`, [answers.map(answer => answer.error_code ?? '성공').sort(), player.version - before, compareSaved(player.state, shown)],
        [[...Array(actions.length - 1).fill('VERSION_CONFLICT'), '성공'], 2, []]);
    return actions[winner]?.[0];
}

// 에테르를 얻는다. +15 이상을 팔면 상점도 자동으로 바뀐다.
async function earn(ether) {
    while (player.currency.ether < ether && Date.now() < Deadline) {
        await reach(player.currency.gold > 4000 ? 30 : 20);
        if (player.active.current_level < 15) {
            break;
        }
        await sellActive(player);
    }
    return player.currency.ether >= ether;
}

if (part === 'storage') {
    // 세 칸을 채운다.
    for (const slot of [0, 1, 2]) {
        await reach(slot + 1);
        await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: slot });
    }
    await reach(2);
    const stored = () => player.state.storage.map((item, index) => ({ ...item, index })).filter(item => item.instance_id);
    let known = items();
    await kill('빈 칸 보관', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: 4 });
    equal('보관한 장비가 사라지거나 늘지 않는다', [known.every(id => items().includes(id)), new Set(items()).size], [true, known.length + 1]);
    await reach(1);
    known = items();
    await kill('교체', 'swap_equipment', { equipment_id: stored()[0].instance_id, slot_index: stored()[0].index });
    equal('교체한 뒤에도 같은 장비들이다', items().sort(), known.sort());
    known = items();
    const sold = stored()[1];
    await kill('판매 후 보관', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: sold.index, sell_equipment_id: sold.instance_id });
    equal('판 장비만 사라지고 새 장비 하나가 생긴다', [known.filter(id => !items().includes(id)), items().length], [[sold.instance_id], known.length]);
    const bulk = stored().slice(0, 2).map(item => item.instance_id);
    await kill('일괄 판매', 'sell_equipment_batch', { equipment_ids: bulk });
    equal('일괄 판매한 장비만 사라진다', bulk.filter(id => items().includes(id)), []);
    await reach(2);
    await quitAfter('보관', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: player.state.storage.indexOf(null) });
    await reach(1);
    await quitAfter('교체', 'swap_equipment', { equipment_id: stored()[0].instance_id, slot_index: stored()[0].index });

    // 같은 장비를 두고 다투는 요청
    let id = player.active.instance_id;
    const empty = player.state.storage.indexOf(null);
    await clash('활성 장비의 보관과 판매', [['store_equipment', { equipment_id: id, slot_index: empty }], ['sell_equipment', { equipment_id: id }]]);
    await reach(1);
    const target = stored()[0];
    await clash('보관 장비의 교체와 일괄 판매', [['swap_equipment', { equipment_id: target.instance_id, slot_index: target.index }], ['sell_equipment_batch', { equipment_ids: [target.instance_id] }]]);
    // 여러 칸에 보관할 수 있게 비운다.
    if (stored().length > 0) {
        await player.send('sell_equipment_batch', { equipment_ids: stored().map(item => item.instance_id) });
    }
    await reach(1);
    id = player.active.instance_id;
    const free = player.state.storage.map((item, index) => (item ? -1 : index)).filter(index => index >= 0).slice(0, 2);
    await clash('같은 장비를 두 칸에 보관하고 강화', [...free.map(slot => ['store_equipment', { equipment_id: id, slot_index: slot }]), ['enhance_equipment', player.enhancePayload()]]);
    equal('같은 장비가 두 곳에 있지 않다', new Set(items()).size, items().length);

    // 화면이 낡아 대상이 바뀐 경우: 최신 버전으로 보내도 옛 대상은 거절한다.
    await reach(1);
    const old = player.active.instance_id;
    await player.send('store_equipment', { equipment_id: old, slot_index: player.state.storage.indexOf(null) });
    const place = player.state.storage.findIndex(item => item?.instance_id === old);
    const wrong = [];
    for (const [name, payload] of [['store_equipment', { equipment_id: old, slot_index: 0 }], ['swap_equipment', { equipment_id: player.active.instance_id, slot_index: place }],
        ['swap_equipment', { equipment_id: old, slot_index: (place + 1) % 5 }]]) {
        wrong.push((await player.raw(name, player.request(payload))).error_code);
    }
    equal('바뀐 대상은 거절', wrong, ['INVALID_EQUIPMENT', 'INVALID_EQUIPMENT', 'INVALID_EQUIPMENT']);
}

if (part === 'shop') {
    const shop = () => player.state.shop;
    const refresh = () => ({ shop_version: shop().shop_version });
    const affordable = () => shop().slots.filter(slot => !slot.is_purchased && price(slot) <= player.currency.ether);
    await earn(4);
    const [first] = affordable();
    if (first) {
        const ether = player.currency.ether;
        await kill(`빈 칸 구매 ${first.relic_id}`, 'purchase_relic', product(player, first));
        equal('유물 하나와 가격만큼만 바뀐다', [player.state.relics.filter(item => item.relic_id === first.relic_id).length, player.currency.ether, shop().slots[first.slot_index].is_purchased],
            [1, ether - price(first), true]);
        const twice = await player.raw('purchase_relic', player.request(product(player, first)));
        equal('다시 켠 뒤 같은 상품을 새로 사면 거절', twice.success, false);
    } else {
        skip('빈 칸 구매 도중 종료', '살 수 있는 상품이 없다');
    }
    const open = shop().slots.find(slot => !slot.is_purchased);
    await kill('상품 잠금', 'toggle_shop_lock', product(player, open));
    equal('잠금이 뒤집히지 않는다', shop().slots[open.slot_index].is_locked, true);

    // 자동 갱신과 NEW: 잠긴 상품은 남고, NEW는 다시 켜도 남는다.
    const version = shop().shop_version;
    await reach(20);
    if (player.active.current_level >= 15) {
        await quitAfter('판매와 자동 갱신', 'sell_equipment', { equipment_id: player.active.instance_id });
        equal('자동 갱신 뒤 재로그인: 버전, 잠긴 상품, NEW', [shop().shop_version, shop().slots[open.slot_index].relic_id, shop().slots[open.slot_index].is_locked, shop().has_new],
            [version + 1, open.relic_id, true, true]);
    } else {
        skip('자동 갱신 뒤 재로그인', '+15에 닿지 못했다');
    }
    await earn(6);
    if (player.currency.ether > 0) {
        await quitAfter('수동 갱신', 'refresh_shop', refresh());
    }
    await earn(6);
    const goods = affordable();
    if (goods.length >= 2) {
        const winner = await clash('서로 다른 두 상품 구매와 갱신', [...goods.slice(0, 2).map(slot => ['purchase_relic', product(player, slot)]), ['refresh_shop', refresh()]]);
        console.log(`먼저 처리된 요청: ${winner}`);
    } else {
        skip('서로 다른 구매의 동시 요청', `살 수 있는 상품 ${goods.length}개`);
    }
    const left = affordable()[0];
    if (left) {
        await clash('같은 상품의 잠금과 구매', [['toggle_shop_lock', product(player, left)], ['purchase_relic', product(player, left)]]);
    } else {
        skip('잠금과 구매의 동시 요청', '살 수 있는 상품이 없다');
    }
}

if (part === 'codex') {
    const growth = () => player.state.codex.growth;
    const save = codex => player.raw('update_play_state', player.request({ codex: { seen: [], last_category: null, cover_seen: false, ...codex } }, { p_expected_version: null }));
    const seenNow = async () => (await http('GET', '/rest/v1/codex_entries?select=content_id,is_new', { token: player.token })).body;
    equal('잘못된 책갈피 거절', (await save({ last_category: 'x' })).error_code, 'INVALID_REQUEST');
    const hidden = player.state.codex.entries.find(item => item.status !== 'registered');
    const before = growth().registered;
    await save({ seen: [hidden?.content_id ?? 'S01', 'X99'] });
    await player.load('sync', execution);
    equal('등록하지 않은 항목을 확인해도 등록되지 않는다', [entry(hidden?.content_id)?.status, growth().registered], [hidden?.status, before]);

    // 아직 등록하지 않은 유물을 산다. 그 순간 다른 항목의 확인이 동시에 도착한다.
    const wanted = () => player.state.shop.slots.find(slot => !slot.is_purchased && entry(slot.relic_id)?.status !== 'registered');
    while (Date.now() < Deadline - 10000 && !(wanted() && price(wanted()) <= player.currency.ether)) {
        if (wanted() && !player.state.shop.slots[wanted().slot_index].is_locked) {
            await player.send('toggle_shop_lock', product(player, wanted()));
        }
        if (!wanted() && player.currency.ether > 8) {
            await player.send('refresh_shop', { shop_version: player.state.shop.shop_version });
        } else if (!await earn(player.currency.ether + 1)) {
            break;
        }
    }
    const slot = wanted();
    if (slot && price(slot) <= player.currency.ether) {
        const start = growth();
        const gold = player.currency.gold;
        const news = player.state.codex.entries.filter(item => item.is_new && item.status === 'registered').map(item => item.content_id);
        const half = news.slice(0, Math.ceil(news.length / 2));
        const parts = [half.filter((_, i) => i % 2 === 0), half.filter((_, i) => i % 2 === 1)];
        const [bought, ...saves] = await Promise.all([player.raw('purchase_relic', player.request(product(player, slot))),
            save({ seen: parts[0], last_category: 'relic' }), save({ seen: parts[1], cover_seen: true })]);
        equal('구매와 도감 확인 두 개를 동시에', [bought, ...saves].map(item => item.error_code), [null, null, null]);
        player.apply(bought);
        await player.load('sync', execution);
        equal('새 등록과 NEW가 남고 확인한 것만 풀린다', [entry(slot.relic_id).status, entry(slot.relic_id).is_new, half.filter(id => entry(id).is_new), news.filter(id => !half.includes(id) && !entry(id).is_new)],
            ['registered', true, [], []]);
        equal('등록 하나, 이번 회차의 골드는 그대로', [growth().registered, player.currency.gold], [start.registered + 1, gold]);
        const saved = structuredClone(player.state);
        const old = player;
        player = (await relogin(loginId)).next;
        equal('재로그인: 도감, 책갈피, 성장이 그대로다', [differences(player.state.codex, saved.codex), player.state.codex.last_category], [[], 'relic']);
        const late = await old.raw('update_play_state', old.request({ codex: { seen: [slot.relic_id], last_category: null, cover_seen: false } }, { p_expected_version: null }));
        equal('이전 세션의 늦은 확인은 거절되고 NEW가 남는다', [late.error_code, (await seenNow()).find(item => item.content_id === slot.relic_id).is_new], ['SESSION_REPLACED', true]);
        const config = rules.get('currency_config');
        await player.startNew();
        equal('다음 회차의 시작 재화는 도감 성장값대로다', [player.currency.gold, player.currency.ether, growth().registered], [config.initial_gold + growth().gold_bonus, config.initial_ether + growth().ether_bonus, start.registered + 1]);
        equal('회차가 바뀌어도 도감과 확인 여부가 그대로다', saved.codex.entries.filter(item => {
            const now = entry(item.content_id);
            return now?.status !== item.status || now?.is_new !== item.is_new;
        }).map(item => item.content_id), []);
    } else {
        skip('등록과 확인의 동시 요청', '제한 시간 안에 미등록 유물을 사지 못했다');
    }
}
if (log.count > 0) {
    reportLog(log);
}
finish();
