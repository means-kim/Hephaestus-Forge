// S05(R08·R14·R17)의 계승 장비와 확정 대성공(SB04)이 재로그인 뒤에도 한 번만 쓰이는지 (CoreTestA)
import { Player, check, equal, finish, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { collect, compareSaved, pendingOf, relicOf, relogin, sellActive } from './relics.mjs';

const LoginId = 'CoreTestA';
const Deadline = Date.now() + 45000;
let player = await Player.enter(LoginId);
await player.load('check', uuid());
const entered = player.runId ? await player.load('resume', uuid()) : await player.start(uuid());
check('회차에 들어가기', entered.success, entered.error_code ?? '');
// 파괴를 막는 유물이 남아 있으면 계승이 일어나지 않으므로 새 회차로 시작한다.
if (['R11', 'R18', 'R19'].some(id => relicOf(player, id))) {
    await player.startNew();
}
await player.send('update_target_level', { target_level: null, is_enabled: false });
const rules = await Rules.load(player);
const log = newLog();
const missing = await collect(player, ['R08', 'R14', 'R17'], { rules, log, deadline: Deadline });
console.log(`유물 ${player.state.relics.map(item => item.relic_id)}, 시너지 ${player.state.synergy.active_ids}, ${player.currency.gold}골드 ${player.currency.ether}에테르`);

// 계승은 파괴 직전 단계의 절반이다. 2 이상에서 파괴돼야 계승 단계가 보인다.
let broken = null;
while (missing.length === 0 && !broken && Date.now() < Deadline) {
    const last = await enhanceUntil(player, ({ result }) => (result.is_destroyed && result.level_before >= 2) || !player.state.enhance.preview.is_affordable
        || player.active.current_level >= 45 || Date.now() > Deadline, { log, limit: 200 });
    if (last?.result.is_destroyed && last.result.level_before >= 2) {
        broken = last;
    } else if (Date.now() < Deadline) {
        await sellActive(player);
    }
}

if (broken) {
    const { result } = broken;
    const level = Math.min(49, Math.floor(result.level_before / 2));
    equal(`+${result.level_before} 파괴: 절반 단계의 새 장비와 SB04, R14 성장`, [player.active.current_level, player.active.initial_level, pendingOf(player, 'SB04')?.equipment_instance_id === player.active.instance_id, relicOf(player, 'R14').growth_count > 0],
        [level, level, true, true]);
    const saved = structuredClone(player.state);
    player = (await relogin(LoginId)).next;
    equal('재로그인: 계승 장비, SB04, 유물이 그대로고 파괴 버프만 사라진다', [compareSaved(player.state, saved), player.state.buffs.some(buff => buff.source_type === 'destruction')], [[], false]);
    const request = player.request(player.enhancePayload());
    const first = await player.raw('enhance_equipment', request);
    player.apply(first);
    equal('첫 강화는 확정 대성공이고 SB04를 쓴다', [first.error_code, first.result.initial_result, pendingOf(player, 'SB04')], [null, 'great_success', undefined]);
    const used = structuredClone(player.state);
    player = (await relogin(LoginId)).next;
    const again = await player.raw('enhance_equipment', { ...request, p_session_id: player.sessionId });
    check('다시 로그인해 재전송해도 최초 응답', same(again, first));
    await player.load('sync', uuid());
    equal('쓴 SB04는 재로그인해도 돌아오지 않는다', [compareSaved(player.state, used), pendingOf(player, 'SB04')], [[], undefined]);
} else {
    skip('계승 장비의 재로그인', missing.length > 0 ? `아직 ${missing}이 없다. 다시 실행하면 이어서 모은다` : '제한 시간 안에 파괴되지 않았다');
}
reportLog(log);
finish();
