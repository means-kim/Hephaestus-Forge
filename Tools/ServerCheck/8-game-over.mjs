// 순서 5의 게임 오버: 자연스러운 강화와 판매만으로 모든 경로가 사라질 때까지 이어 간다.
// 인자로 계정을 받는다(기본 CoreTestC). 수천 번에 한 번꼴이라 제한 시간 안에 못 찾으면 미확인이다. 다시 실행하면 이어서 찾는다.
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
const newCost = rules.get('enhance_costs', 0).cost;
let baseTime = 0;
let enteredAt = 0;
let restarts = 0;

function enter(response) {
    enteredAt = Date.now();
    baseTime = response.result.run.elapsed_ms;
    audit.see(player, response);
}

async function startNew() {
    await player.load('check', execution);
    const response = await player.start(execution);
    enter(response);
    await player.send('update_target_level', { target_level: null, is_enabled: false });
}

await player.load('check', execution);
if (player.runId) {
    const resumed = await player.load('resume', execution);
    enter(resumed);
    if (player.state.relics.length > 0 || player.state.storage.some(Boolean) || player.currency.ether > 1) {
        await startNew();
    }
} else {
    await startNew();
}

const now = () => {
    const elapsed = baseTime + Math.max(0, Date.now() - enteredAt - 1000);
    return { elapsed_ms: elapsed, active_ms: Math.floor(elapsed / 2) };
};
// 낮은 골드에서는 싼 단계로 되돌아가 실패 한 번으로 끝날 수 있게 한다.
const shouldSell = (gold, level) => level > 0 && ((gold < 15) || (gold < 20 && level >= 5) || (gold < 30 && level >= 8));

let ended = null;
let before = await readStatistics(player);
while (!ended && Date.now() < Deadline) {
    // 에테르가 있으면 상점 경로가 남으므로 갱신에 모두 쓴다.
    if (player.currency.ether > 0 && player.state.flow.status === 'ready') {
        audit.see(player, await player.send('refresh_shop', { shop_version: player.state.shop.shop_version }));
        continue;
    }
    const gold = player.currency.gold;
    const level = player.active.current_level;
    const price = rules.sale(level).gold;
    if (player.state.flow.status !== 'ready' || shouldSell(gold, level)) {
        if (gold + price > 1200 || price === 0) {
            restarts += 1;
            await startNew();
            before = await readStatistics(player);
            continue;
        }
        audit.see(player, await player.send('sell_equipment', { equipment_id: player.active.instance_id }));
        continue;
    }
    // 이번 결과로 끝날 수 있으면 같은 요청을 함께 보낸다.
    const isRisky = gold - rules.get('enhance_costs', level).cost < newCost;
    const time = now();
    const runId = player.runId;
    const { response, request } = await enhanceOnce(player, { count: isRisky ? 3 : 1, time, log });
    audit.see(player, response);
    if (response.success && player.state.flow.status === 'exhausted') {
        ended = { status: 'game_over', response, request, rpcName: 'enhance_equipment', runId, before, time, runs: 0, execution };
    }
}

if (ended) {
    const { response } = ended;
    check('게임 오버: 요청의 결과를 그대로 두고 미리보기만 비운다', response.result.initial_result !== undefined && response.state_changes.enhance.preview === null,
        `${response.result.initial_result} +${response.result.level_after}, ${player.currency.gold}골드`);
    equal('게임 오버: 버프와 대기 효과 제거', hasEffects(player.state), false);
    const { next, report, after } = await checkEnded(player, LoginId, ended);
    equal('게임 오버: 결과의 기록', [report.final_state.statistics.total_game_overs, report.statistics.attempt_count, report.final_state.gold],
        [after.total_game_overs, player.state.enhance.attempt_count, player.currency.gold]);
    const retries = await copies(() => next.raw('start_game', next.request({ execution_id: execution }, { p_run_id: null, p_expected_version: null })));
    const final = await readStatistics(next);
    equal('게임 오버 뒤 다시 도전을 5개 동시에 보내면 하나만 처리', [retries.filter(item => item.success).length, final.total_runs - after.total_runs, final.total_game_overs - after.total_game_overs], [1, 1, 0]);
    equal('새 회차의 판정', retries.find(item => item.success)?.state_changes.flow.status, 'ready');
} else {
    skip('게임 오버', `${log.count}회 강화, 새 회차 ${restarts}번 동안 모든 경로가 사라지지 않았다. 마지막 ${player.currency.gold}골드 +${player.active.current_level}`);
}
audit.report();
reportLog(log);
finish();
