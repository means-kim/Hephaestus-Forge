// 응답을 받지 못하고 꺼진 뒤 다시 로그인했을 때: 유물 횟수·충전·성장, 시너지 대기 효과, 재화, 통계 (CoreTestA)
// S04(R05·R07·R16)와 R12, R18을 모은다. 제한 시간 안에 못 모으면 다시 실행해 이어서 모은다.
import { Player, check, equal, finish, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { collect, compareSaved as compare, loseResponse as losing, product, relicOf, relogin, sellActive } from './relics.mjs';

const LoginId = 'CoreTestA';
const Wanted = ['R05', 'R07', 'R16', 'R12', 'R18'];
const Deadline = Date.now() + 40000;
let player = await Player.enter(LoginId);
await player.load('check', uuid());
const entered = player.runId ? await player.load('resume', uuid()) : await player.start(uuid());
check('회차에 들어가기', entered.success, entered.error_code ?? '');
await player.send('update_target_level', { target_level: null, is_enabled: false });
const rules = await Rules.load(player);
const log = newLog();
const relic = id => relicOf(player, id);
const pending = () => player.state.synergy.pending.map(effect => effect.effect_id);

const missing = await collect(player, Wanted, { rules, log, deadline: Deadline });

const loseResponse = async (label, rpcName, payload) => player = await losing(player, LoginId, label, rpcName, payload);

console.log(`유물 ${player.state.relics.map(item => item.relic_id)}, 시너지 ${player.state.synergy.active_ids}, ${player.currency.gold}골드 ${player.currency.ether}에테르 +${player.active.current_level}`);
if (missing.length > 0) {
    skip('유물이 있는 상태의 재로그인', `아직 ${missing}이 없다. 다시 실행하면 이어서 모은다`);
} else {
    // 2. 횟수가 쌓인 상태를 만든다: R07 성장, R12 무료 적립, R18 진행, SB03 대기
    const until = Date.now() + 40000;
    const isReady = () => pending().includes('SB03') && relic('R12').free_stock > 0 && relic('R07').growth_count > 0;
    while (!isReady() && Date.now() < until) {
        await enhanceUntil(player, () => isReady() || !player.state.enhance.preview.is_affordable || player.active.current_level >= 45 || Date.now() > until, { log, limit: 200 });
        if (!isReady() && Date.now() < until) {
            await sellActive(player);
        }
    }
    const counters = () => player.state.relics.map(item => [item.relic_id, item.slot_index, item.consumed_uses, item.current_charges, item.trigger_progress, item.growth_count, item.free_stock]);
    console.log(`  상태 ${JSON.stringify(counters())} 대기 ${pending()}`);
    if (isReady()) {
        const saved = structuredClone(player.state);
        const { next } = await relogin(LoginId);
        player = next;
        equal('재로그인: 유물 횟수·충전·성장·적립, 시너지, 대기 효과가 그대로다', compare(player.state, saved), []);
        const attempts = player.state.enhance.attempt_count;
        const order = player.state.synergy.pending.find(effect => effect.effect_id === 'SB03').acquired_order;
        const stock = relic('R12').free_stock;
        const progress = relic('R18').trigger_progress;
        const used = await player.enhance();
        const { result } = used;
        const left = player.state.synergy.pending.find(effect => effect.effect_id === 'SB03');
        equal('재로그인 뒤 첫 강화: R12 무료 1회와 SB03 1회만 쓰고 R18은 이어서 센다',
            [used.error_code, result.is_free, result.actual_cost, relic('R12').free_stock, left?.acquired_order === order, relic('R18').trigger_progress, player.state.enhance.attempt_count],
            [null, true, 0, stock - 1, false, (progress + 1) % relic('R18').interval, attempts + 1]);
    } else {
        skip('대기 효과가 있는 상태의 재로그인', '제한 시간 안에 SB03과 R12 적립이 함께 생기지 않았다');
    }
    // 3. 응답을 잃은 요청
    await loseResponse('강화', 'enhance_equipment', player.enhancePayload());
    await loseResponse('유물 이동', 'move_relic', { from_slot: 0, to_slot: 4 });
    if (player.currency.ether > 0) {
        await loseResponse('상점 갱신', 'refresh_shop', { shop_version: player.state.shop.shop_version });
    }
    const slot = player.state.shop.slots.find(item => !item.is_purchased && rules.relic(item.relic_id).price <= player.currency.ether);
    if (slot) {
        await loseResponse('교체 구매', 'purchase_relic', { ...product(player, slot), replace_relic_slot: relic('R05').slot_index });
    } else {
        skip('응답을 잃고 재로그인: 교체 구매', '살 수 있는 상품이 없다');
    }
    if (player.active.current_level === 0) {
        await player.enhance();
    }
    await loseResponse('판매', 'sell_equipment', { equipment_id: player.active.instance_id });
}
reportLog(log);
finish();
