// 순서 5의 회생과 포기: 마지막 기회 확인 → 골드 부족 → 안내대로 회생 → 포기 → 결과 확인 → 다시 도전 (CoreTestB)
import { Player, check, differences, equal, finish, http, skip, uuid } from './lib.mjs';
import { Rules, newLog, reportLog } from './model.mjs';
import { FlowAudit, checkEnded, copies, enhanceOnce, expectFlow, playTime, readStatistics } from './flow.mjs';

const LoginId = 'CoreTestB';
let execution = uuid();
let player = await Player.enter(LoginId);
const rules = await Rules.load(player);
const audit = new FlowAudit(rules);
const log = newLog();
const codes = responses => responses.map(response => response.error_code ?? 'OK').sort();
const recover = action => player.raw('check_recovery', player.request({ action }));
let startedAt = 0;
let runId = null;

async function begin() {
    await player.load('check', execution);
    const response = await player.start(execution);
    startedAt = Date.now();
    runId = player.runId;
    audit.see(player, response);
    await player.send('update_target_level', { target_level: null, is_enabled: false });
    return response;
}

// 골드가 모자라 안내가 필요할 때까지 강화한다.
async function drain() {
    while (player.state.flow.status === 'ready') {
        const { response } = await enhanceOnce(player, { log });
        audit.see(player, response);
        if (!response.success && response.error_code !== 'ENHANCE_COOLDOWN') {
            return false;
        }
    }
    return player.state.flow.status === 'recoverable';
}

// 거절되고 상태가 그대로인지 본다.
async function refuse(name, rpcName, payload, code) {
    const before = structuredClone(player.state);
    const response = await player.raw(rpcName, player.request(payload));
    await player.load('sync', execution);
    equal(`거절 뒤 원상태: ${name}`, [response.error_code, differences(player.state, before)], [code, []]);
}

// 1. 바로 강화할 수 있는 상태
const started = await begin();
equal('새 회차의 판정', [started.error_code, player.state.flow], [null, expectFlow(player.state, rules)]);
const slot = player.state.shop.slots[0];
const purchase = { type: 'purchase_relic', slot_index: slot.slot_index, relic_id: slot.relic_id, replace_relic_slot: null };
await refuse('강화할 수 있는데 포기', 'finish_run', {}, 'INVALID_GAME_STATE');
if (player.currency.ether === 0 && player.state.shop.free_refresh_remaining === 0) {
    await refuse('에테르 없이 구매를 확인', 'check_recovery', { action: purchase }, 'INSUFFICIENT_ETHER');
    await refuse('에테르 없이 갱신을 확인', 'check_recovery', { action: { type: 'refresh_shop' } }, 'INSUFFICIENT_ETHER');
}
await refuse('상점에 없는 유물을 확인', 'check_recovery', { action: { ...purchase, relic_id: 'R99' } }, 'SHOP_CHANGED');
await refuse('없는 행동을 확인', 'check_recovery', { action: { type: 'x' } }, 'INVALID_REQUEST');
const saved = structuredClone(player.state);
const request = player.request({ action: null });
const checks = await copies(() => player.raw('check_recovery', request));
player.version = checks[0].save_version;
equal('판정만 묻기를 5개 동시에', [codes(checks), checks[0].result, checks[0].state_changes.flow], [Array(5).fill('OK'), { is_last_chance: false }, saved.flow]);
await player.load('sync', execution);
equal('확인은 게임 상태를 바꾸지 않는다', differences(player.state, saved), []);

// 2. 골드 부족 안내
let isRecoverable = await drain();
check('골드가 모자라면 회생 안내', isRecoverable, JSON.stringify(player.state.flow));
await refuse('안내 상태의 강화', 'enhance_equipment', player.enhancePayload(), 'INSUFFICIENT_GOLD');
const guide = structuredClone(player.state.flow);
const asked = await recover(null);
player.version = asked.save_version;
equal('안내 상태에서 다시 물어도 같은 판정', [asked.state_changes?.flow, asked.result?.is_last_chance], [guide, false]);
await player.load('resume', execution);
equal('같은 실행에서 이어하면 같은 안내', player.state.flow, guide);
execution = uuid();
player = await Player.enter(LoginId);
await player.load('resume', execution);
equal('다시 로그인해 이어해도 같은 안내', [player.runId, player.state.flow], [runId, guide]);

// 3. 안내한 첫 행동을 따라간다
const followed = [];
const wrong = [];
for (let i = 0; i < 12 && followed.length < 6; i += 1) {
    const action = player.state.flow.first_action;
    const gold = player.currency.gold;
    const payload = action.type === 'sell_equipment' ? { equipment_id: action.equipment_id } : { equipment_id: action.equipment_id, slot_index: action.slot_index };
    const response = await player.send(action.type, payload);
    audit.see(player, response);
    followed.push(action.type);
    if (!response.success || player.currency.gold !== gold + (action.gold_gain ?? 0)) {
        wrong.push([action, response.error_code, player.currency.gold - gold]);
        break;
    }
    if (player.state.flow.status === 'ready') {
        const { response: enhanced } = await enhanceOnce(player, { log });
        audit.see(player, enhanced);
        if (!enhanced.success) {
            wrong.push([action, enhanced.error_code]);
        }
        // 보관은 남은 골드가 적어 곧 다시 안내가 필요해진다. 판매한 뒤에는 멈춘다.
        if (action.type === 'sell_equipment' || !await drain()) {
            break;
        }
    }
}
check('안내한 첫 행동을 하면 예상한 골드를 받고 다시 강화할 수 있다', followed.length > 0 && wrong.length === 0, `${followed}${wrong.length ? ` ${JSON.stringify(wrong)}` : ''}`);

// 4. 포기
isRecoverable = await drain();
if (isRecoverable) {
    const before = await readStatistics(player);
    const time = playTime(startedAt);
    const payload = { play_time: time };
    // 같은 버전의 포기 셋과 판매 둘을 함께 보낸다. 하나만 처리돼야 한다.
    const requests = [0, 1, 2].map(() => player.request(payload));
    const sale = { equipment_id: player.active.instance_id };
    const answers = await Promise.all([...requests.map(item => player.raw('finish_run', item)),
        ...[0, 1].map(() => player.raw('sell_equipment', player.request(sale)))]);
    equal('포기 3개와 판매 2개를 동시에 보내면 하나만 처리', codes(answers).filter(code => code === 'OK').length, 1);
    console.log(`  응답 ${answers.map(answer => answer.error_code ?? 'OK')}`);
    let index = answers.slice(0, 3).findIndex(answer => answer.success);
    let response = answers[index];
    let used = requests[index];
    if (index < 0) {
        player.apply(answers.find(answer => answer.success));
        await drain();
        Object.assign(time, playTime(startedAt));
        used = player.request(payload);
        [response] = await copies(() => player.raw('finish_run', used));
    }
    const { next, report, after } = await checkEnded(player, LoginId, { status: 'abandoned', response, request: used, rpcName: 'finish_run', runId, before, time, runs: 0, execution });
    equal('포기: 결과의 기록과 누적 통계', [report.final_state.statistics.total_abandons, report.statistics.attempt_count, report.final_state.gold],
        [after.total_abandons, player.state.enhance.attempt_count, player.currency.gold]);

    // 결과 확인
    const phase = (name, id = runId) => next.request({ run_id: id, phase: name }, { p_run_id: null });
    const send = body => next.raw('update_ending_phase', body);
    equal('다른 회차의 결과 확인 거절', (await send(phase('confirmed', uuid()))).error_code, 'INVALID_GAME_STATE');
    const confirm = phase('confirmed');
    const confirmed = await copies(() => send(confirm));
    equal('결과 확인을 5개 동시에', [codes(confirmed), confirmed[0].result?.run_result], [Array(5).fill('OK'), null]);
    next.version = confirmed[0].save_version;
    equal('확인한 뒤에는 결과가 오지 않는다', (await next.load('check', execution)).result.run_result, null);

    // 확인하지 않고 바로 다시 도전
    player = next;
    await begin();
    if (await drain()) {
        const second = await player.raw('finish_run', player.request({}));
        player.version = second.save_version;
        player.runId = null;
        const middle = await readStatistics(player);
        const retries = await copies(() => player.raw('start_game', player.request({ execution_id: execution }, { p_expected_version: null })));
        const final = await readStatistics(player);
        equal('포기한 뒤 다시 도전을 5개 동시에 보내면 하나만 처리', [second.error_code, codes(retries).filter(code => code === 'OK').length, final.total_runs - middle.total_runs, final.total_abandons - before.total_abandons],
            [null, 1, 1, 2]);
        const fresh = retries.find(item => item.success);
        equal('새 회차는 바로 강화할 수 있고 결과가 비어 있다', [fresh?.state_changes.flow.status, fresh?.result.run_result], ['ready', null]);
        const rows = (await http('GET', '/rest/v1/game_runs?select=run_id&status=eq.in_progress', { token: player.token })).body;
        equal('진행 중인 회차는 하나', rows.map(row => row.run_id), [fresh?.result.run.run_id]);
    } else {
        skip('확인하지 않고 다시 도전', '회생 안내 상태가 되지 않았다');
    }
} else {
    skip('포기', '회생 안내 상태가 되지 않았다');
}
audit.report();
reportLog(log);
finish();
