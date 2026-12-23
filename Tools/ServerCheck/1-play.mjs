// 순서 1: 로그인 → 회차 시작 → 강화 → 판매 → 보관·교체 → 이어하기 (CoreTestA)
import { Player, check, differences, equal, finish, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';

const execution = uuid();
const player = await Player.enter('CoreTestA');
const again = await player.initialize();
equal('initialize_player 반복 호출의 결과가 같다', again.result, player.profile);

// 회차 시작
const previous = await player.load('check', execution);
const hadRun = Boolean(player.runId);
const oldVersion = player.version;
if (hadRun) {
    const refused = await player.raw('start_game', player.request({ execution_id: execution }, { p_run_id: null, p_expected_version: null }));
    equal('진행 중인데 회차를 비워 시작하면 거절', refused.error_code, 'INVALID_GAME_STATE');
}
const oldRunId = player.runId;
const started = await player.start(execution);
check('start_game 성공', started.success, started.error_code ?? `이전 회차 ${previous.result.run ? '있음' : '없음'}`);
check('새 회차 ID 발급', player.runId && player.runId !== oldRunId);
check('저장 버전 증가', player.version > (oldVersion ?? 0), `${oldVersion} → ${player.version}`);
const rules = await Rules.load(player);
const currencyRule = rules.get('currency_config');
const growth = player.state.codex.growth;
equal('시작 골드 = 기본 + 도감 성장', player.currency.gold, currencyRule.initial_gold + growth.gold_bonus);
equal('시작 에테르 = 기본 + 도감 성장', player.currency.ether, currencyRule.initial_ether + growth.ether_bonus);
equal('첫 장비 단계', [player.active.current_level, player.active.initial_level, player.active.equipment_id], [0, 0, 'EQ-001']);
equal('빈 보관함 5칸', player.state.storage, [null, null, null, null, null]);
equal('유물 없음', player.state.relics, []);
const slots = player.state.shop.slots;
equal('상품 3칸이 서로 다르고 잠금·구매 없음',
    [new Set(slots.map(slot => slot.relic_id)).size, slots.some(slot => slot.is_locked || slot.is_purchased)], [3, false]);
check('첫 상점에 일반 등급 포함', slots.some(slot => rules.relic(slot.relic_id).grade === 'common'));
equal('첫 장비 도감 등록', player.state.codex.entries.find(entry => entry.content_id === 'EQ-001')?.status, 'registered');

// 무상 판매
const free = await player.send('sell_equipment', { equipment_id: player.active.instance_id });
equal('최초 단계 판매는 0골드·0에테르·상점 유지',
    [free.result?.total_gold, free.result?.total_ether, free.result?.is_shop_refreshed, player.currency.gold],
    [0, 0, false, currencyRule.initial_gold + growth.gold_bonus]);
const refusedStore = await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: 0 });
equal('최초 단계 장비 보관 거절', refusedStore.error_code, 'INVALID_EQUIPMENT');

// 강화와 활성 판매
const log = newLog();
await player.send('update_target_level', { target_level: null, is_enabled: false });
await enhanceUntil(player, ({ result }) => result.level_after >= 5, { log });
const soldLevel = player.active.current_level;
let gold = player.currency.gold;
const sold = await player.send('sell_equipment', { equipment_id: player.active.instance_id });
equal(`활성 +${soldLevel} 판매가`, [sold.result?.total_gold, sold.result?.total_ether, player.currency.gold - gold],
    [rules.sale(soldLevel).gold, 0, rules.sale(soldLevel).gold]);
equal('판매 후 새 장비와 콤보 초기화', [player.active.current_level, player.state.enhance.combo], [0, 0]);

// 보관과 교체
await enhanceUntil(player, ({ result }) => result.level_after >= 1, { log });
const first = player.active;
const stored = await player.send('store_equipment', { equipment_id: first.instance_id, slot_index: 2 });
equal('빈 칸 보관', [stored.result?.action, player.state.storage[2]?.instance_id, player.active.current_level], ['store', first.instance_id, 0]);
await enhanceUntil(player, ({ result }) => result.level_after >= 2, { log });
const second = player.active;
const occupied = await player.send('store_equipment', { equipment_id: second.instance_id, slot_index: 2 });
equal('찬 칸에 보관 거절', occupied.error_code, 'INVALID_EQUIPMENT');
const swapped = await player.send('swap_equipment', { equipment_id: first.instance_id, slot_index: 2 });
equal('교체', [swapped.result?.action, player.active.instance_id, player.state.storage[2]?.instance_id, player.state.enhance.combo],
    ['swap', first.instance_id, second.instance_id, 0]);
equal('교체해도 단계 유지', [player.active.current_level, player.state.storage[2].current_level], [first.current_level, second.current_level]);
gold = player.currency.gold;
const both = await player.send('store_equipment',
    { equipment_id: first.instance_id, slot_index: 2, sell_equipment_id: second.instance_id });
equal('판매 후 보관', [both.result?.action, player.state.storage[2]?.instance_id, player.currency.gold - gold],
    ['sell_and_store', first.instance_id, rules.sale(second.current_level).gold]);

// 잘못된 요청은 상태를 바꾸지 않는다
const frozen = structuredClone(player.state);
const version = player.version;
const wrong = [
    ['없는 장비 판매', 'sell_equipment', { equipment_id: uuid() }, 'INVALID_EQUIPMENT'],
    ['없는 장비 강화', 'enhance_equipment', { equipment_id: uuid(), buff_timer: null }, 'INVALID_EQUIPMENT'],
    ['보관 장비 강화', 'enhance_equipment', { equipment_id: first.instance_id, buff_timer: null }, 'INVALID_EQUIPMENT'],
    ['+99가 아닌데 최종 강화', 'enhance_final', { equipment_id: player.active.instance_id, attempt_id: uuid(), buff_timer: null }, 'INVALID_GAME_STATE'],
    ['보관함 범위 밖', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: 5 }, 'INVALID_REQUEST'],
    ['보관함 음수 칸', 'swap_equipment', { equipment_id: first.instance_id, slot_index: -1 }, 'INVALID_REQUEST'],
    ['빈 칸과 교체', 'swap_equipment', { equipment_id: first.instance_id, slot_index: 0 }, 'INVALID_EQUIPMENT'],
    ['일괄 판매에 같은 장비 두 번', 'sell_equipment_batch', { equipment_ids: [first.instance_id, first.instance_id] }, 'INVALID_REQUEST'],
    ['빈 일괄 판매', 'sell_equipment_batch', { equipment_ids: [] }, 'INVALID_REQUEST'],
    ['활성 장비 일괄 판매', 'sell_equipment_batch', { equipment_ids: [player.active.instance_id] }, 'INVALID_EQUIPMENT'],
    ['UUID가 아닌 장비 ID', 'sell_equipment', { equipment_id: 'abc' }, 'INVALID_REQUEST'],
    ['목표 0단계', 'update_target_level', { target_level: 0, is_enabled: true }, 'INVALID_REQUEST'],
    ['목표 100단계', 'update_target_level', { target_level: 100, is_enabled: true }, 'INVALID_REQUEST'],
    ['소수 목표', 'update_target_level', { target_level: 1.5, is_enabled: true }, 'INVALID_REQUEST']
];
for (const [name, rpcName, payload, code] of wrong) {
    const response = await player.raw(rpcName, player.request(payload));
    equal(`거절: ${name}`, response.error_code, code);
}
await player.load('sync', execution);
equal('거절 뒤 상태가 그대로다', differences(player.state, frozen), []);
equal('거절은 버전을 올리지 않는다(sync 1회만 증가)', player.version, version + 1);

// 자동 보관: 목표를 지나면 빈 칸에 차례로 들어간다
await player.send('update_target_level', { target_level: 1, is_enabled: true });
for (let i = 0; i < 4; i += 1) {
    const expected = player.state.storage.indexOf(null);
    const auto = await enhanceUntil(player, ({ result }) => result.auto_action, { log });
    equal(`자동 보관은 첫 빈 칸(${expected})`, [auto?.result.auto_action.type, auto?.result.auto_action.slot_index], ['stored', expected]);
}

// 자동 판매: 가득 찬 상태에서 목표를 지난다
await player.send('update_target_level', { target_level: 15, is_enabled: true });
const shopVersion = player.state.shop.shop_version;
const autoSold = await enhanceUntil(player, ({ result }) => result.auto_action || result.is_destroyed, { log, limit: 90 });
if (autoSold?.result.auto_action?.type === 'sold') {
    const level = autoSold.result.level_after;
    const sale = autoSold.result.auto_action.sale;
    equal(`보관함이 가득 차면 +${level} 자동 판매`, [sale.total_gold, sale.total_ether], [rules.sale(level).gold, rules.sale(level).ether]);
    equal('같은 응답에서 상점 갱신', [sale.is_shop_refreshed, player.state.shop.shop_version], [true, shopVersion + 1]);
    equal('판매 전 도감 등록', player.state.codex.entries.find(entry => entry.content_id === 'EQ-004')?.status, 'registered');
    check('판매 전 최고 단계 기록', player.state.run.highest_level >= level, `${player.state.run.highest_level}`);
    check('첫 에테르 판매 뒤 상점에 일반 등급 포함', player.state.shop.slots.some(slot => rules.relic(slot.relic_id).grade === 'common'));
} else {
    skip('보관함이 가득 찬 자동 판매', '강화 90회 안에 +15에 닿지 못했거나 파괴됐다');
}
await player.send('update_target_level', { target_level: null, is_enabled: false });

// 일괄 판매
const items = player.state.storage.filter(Boolean);
gold = player.currency.gold;
const bulk = await player.send('sell_equipment_batch', { equipment_ids: items.map(item => item.instance_id) });
const total = items.reduce((sum, item) => sum + rules.sale(item.current_level).gold, 0);
equal(`보관 장비 ${items.length}개 일괄 판매`, [bulk.result?.total_gold, player.currency.gold - gold, player.state.storage], [total, total, [null, null, null, null, null]]);

// 이어하기
await enhanceUntil(player, ({ result }) => result.level_after >= 2, { log });
await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: 4 });
const saved = structuredClone(player.state);
const runId = player.runId;
const sync = await player.load('sync', execution);
equal('화면 상태와 서버 전체 상태가 같다', differences(player.state, saved), []);
const resumeCount = sync.result.run.resume_count;
const next = await Player.enter('CoreTestA');
const resumed = await next.load('resume', uuid());
check('다시 로그인해 이어하기', resumed.success, resumed.error_code ?? '');
equal('회차 유지와 이어하기 횟수', [next.runId, resumed.result?.run.resume_count], [runId, resumeCount + 1]);
const { buffs, ...others } = saved;
equal('파괴 버프 밖의 상태가 그대로다', differences(next.state, others).filter(key => key !== 'enhance' || same(buffs, next.state.buffs)), []);
// 파괴가 한 번도 없었으면 지울 버프도 없으므로 통과로 세지 않는다.
if (JSON.stringify(buffs).includes('"B0')) {
    check('새 실행에서는 파괴 버프가 없다', !JSON.stringify(next.state.buffs).includes('"B0'));
} else {
    skip('새 실행에서 파괴 버프 제거', '이번 실행에서 파괴 버프를 얻지 못했다');
}
reportLog(log);
console.log(`확인용 회차 ${runId}, 버전 ${next.version}`);
finish();
