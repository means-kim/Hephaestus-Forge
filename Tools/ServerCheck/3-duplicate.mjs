// 순서 2: 재전송, 같은 ID의 다른 내용, 동시 요청, 낡은 버전, 이전 회차 요청 (CoreTestB)
import https from 'node:https';
import { Player, check, differences, equal, finish, http, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';

const Copies = 5;
const execution = uuid();
const player = await Player.enter('CoreTestB');
const log = newLog();

const codes = responses => responses.map(response => response.error_code ?? 'OK').sort();
const oneWins = code => [...Array(Copies - 1).fill(code), 'OK'].sort();
const times = action => Promise.all(Array.from({ length: Copies }, action));
const read = async path => (await http('GET', `/rest/v1/${path}`, { token: player.token })).body;
const totalRuns = async () => (await read('player_statistics?select=total_runs'))[0].total_runs;

// 성공한 응답 하나만 화면에 반영한다.
function applyWinner(responses) {
    const winner = responses.find(response => response.success);
    if (winner) {
        player.apply(winner);
    }
    return winner;
}

// 화면 상태와 서버에 저장된 상태를 대조한다. 두 번 처리됐으면 어긋난다.
async function matches(name) {
    const expected = structuredClone(player.state);
    const version = player.version;
    await player.load('sync', execution);
    equal(`저장 상태 일치: ${name}`, [differences(player.state, expected), player.version], [[], version + 1]);
}

// 같은 요청을 동시에 보내고 한 번 더 보낸다.
async function replay(name, rpcName, payload) {
    const request = player.request(payload);
    const responses = await times(() => player.raw(rpcName, request));
    const late = await player.raw(rpcName, request);
    check(`${name}: 같은 요청 ${Copies}개 동시 + 재전송의 응답이 모두 같다`,
        responses[0].success && [...responses, late].every(response => same(response, responses[0])), codes(responses).join());
    applyWinner(responses);
    await matches(name);
    return request;
}

// 내용은 같고 ID만 다른 요청을 동시에 보낸다.
async function race(name, rpcName, payload, code) {
    const responses = await times(() => player.raw(rpcName, player.request(payload)));
    equal(`${name}: ID가 다른 동시 요청 ${Copies}개 중 하나만 처리`, codes(responses), oneWins(code));
    applyWinner(responses);
    await matches(name);
}

// 회차 시작
await player.load('check', execution);
const runs = await totalRuns();
const started = await times(() => player.raw('start_game',
    player.request({ execution_id: execution }, { p_expected_version: player.runId ? player.version : null })));
equal('동시에 회차를 시작하면 하나만 처리', codes(started), oneWins('INVALID_GAME_STATE'));
applyWinner(started);
equal('회차 수와 진행 중인 회차', [await totalRuns(), (await read('game_runs?select=run_id&status=eq.in_progress')).map(run => run.run_id)],
    [runs + 1, [player.runId]]);
await matches('회차 시작');
const rules = await Rules.load(player);
await player.send('update_target_level', { target_level: null, is_enabled: false });

// 강화
const enhanceRequest = await replay('강화', 'enhance_equipment', player.enhancePayload());
const conflicts = [
    ['다른 장비 ID', 'enhance_equipment', { p_payload: { equipment_id: uuid(), buff_timer: null } }],
    ['다른 버전', 'enhance_equipment', { p_expected_version: player.version }],
    ['다른 회차 ID', 'enhance_equipment', { p_run_id: uuid() }],
    ['다른 종류의 요청', 'sell_equipment', {}]
];
for (const [name, rpcName, fields] of conflicts) {
    equal(`같은 ID에 ${name}`, (await player.raw(rpcName, { ...enhanceRequest, ...fields })).error_code, 'REQUEST_CONFLICT');
}
await matches('ID 충돌 뒤');
await race('강화', 'enhance_equipment', player.enhancePayload(), 'VERSION_CONFLICT');

// 응답을 받기 전에 연결을 끊고 같은 요청을 다시 보낸다
const lost = player.request(player.enhancePayload());
const attempts = player.state.enhance.attempt_count;
await new Promise(resolve => {
    const request = https.request(...player.connection('enhance_equipment'));
    request.on('error', resolve);
    // 본문을 다 보낸 직후에 끊는다.
    request.end(JSON.stringify(lost), () => setTimeout(() => { request.destroy(); resolve(); }, 20));
});
const recovered = await player.raw('enhance_equipment', lost);
player.apply(recovered);
equal('응답을 잃은 뒤 재전송해도 강화는 한 번', [recovered.success, player.state.enhance.attempt_count], [true, attempts + 1]);
await matches('응답 유실');

// 낡은 버전
const stale = player.version - 1;
const slot = player.state.shop.slots[0];
const product = { shop_version: player.state.shop.shop_version, slot_index: slot.slot_index, relic_id: slot.relic_id };
const id = player.active.instance_id;
const staleRequests = [
    ['enhance_equipment', player.enhancePayload()], ['sell_equipment', { equipment_id: id }], ['sell_equipment_batch', { equipment_ids: [id] }],
    ['store_equipment', { equipment_id: id, slot_index: 0 }], ['swap_equipment', { equipment_id: id, slot_index: 0 }],
    ['enhance_final', { equipment_id: id, attempt_id: uuid(), buff_timer: null }], ['refresh_shop', { shop_version: product.shop_version }],
    ['toggle_shop_lock', product], ['purchase_relic', product], ['move_relic', { from_slot: 0, to_slot: 1 }],
    ['update_target_level', { target_level: 5, is_enabled: true }], ['start_game', { execution_id: execution }]
];
const staleCodes = await Promise.all(staleRequests.slice(0, 6).map(([name, payload]) => player.raw(name, player.request(payload, { p_expected_version: stale }))));
staleCodes.push(...await Promise.all(staleRequests.slice(6).map(([name, payload]) => player.raw(name, player.request(payload, { p_expected_version: stale })))));
equal('낡은 버전의 신규 요청 12종 거절', staleRequests.map(([name], i) => [name, staleCodes[i].error_code]).filter(([, code]) => code !== 'VERSION_CONFLICT'), []);
await matches('낡은 버전 거절 뒤');

// 업무 거절도 확정 응답으로 남는다
const missing = player.request({ equipment_id: uuid() });
const rejected = await player.raw('sell_equipment', missing);
await enhanceUntil(player, () => true, { log });
const rejectedAgain = await player.raw('sell_equipment', missing);
check('거절된 요청은 상태가 바뀐 뒤 다시 보내도 같은 거절', rejected.error_code === 'INVALID_EQUIPMENT' && same(rejected, rejectedAgain), rejectedAgain.error_code);

// 판매와 구매
const reached = await enhanceUntil(player, ({ result }) => result.level_after >= 15 && !result.is_destroyed, { log, limit: 90 });
if (reached) {
    await race('판매', 'sell_equipment', { equipment_id: player.active.instance_id }, 'VERSION_CONFLICT');
    const common = player.state.shop.slots.find(item => rules.relic(item.relic_id).price === 1);
    const target = { shop_version: player.state.shop.shop_version, slot_index: common?.slot_index, relic_id: common?.relic_id };
    if (common) {
        await replay('상품 잠금', 'toggle_shop_lock', target);
        equal('재전송으로 잠금이 뒤집히지 않는다', player.state.shop.slots[common.slot_index].is_locked, true);
        const ether = player.currency.ether;
        await replay('구매', 'purchase_relic', target);
        equal('구매 비용은 한 번만 쓴다', [player.currency.ether, player.state.relics.length], [ether - 1, 1]);
    } else {
        skip('구매 재전송', '일반 등급 상품이 없다');
    }
} else {
    skip('판매·구매 중복', '강화 90회 안에 +15에 닿지 못했다');
}
await enhanceUntil(player, ({ result }) => result.level_after >= 1, { log });
await race('보관', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: 0 }, 'VERSION_CONFLICT');

// 이전 회차
const oldRunId = player.runId;
const oldVersion = player.version;
const oldRequest = player.request(player.enhancePayload());
const oldResponse = await player.raw('enhance_equipment', oldRequest);
player.apply(oldResponse);
const startRequest = player.request({ execution_id: execution });
const replaced = await player.raw('start_game', startRequest);
player.apply(replaced);
check('회차 교체', replaced.success && player.runId !== oldRunId, replaced.error_code ?? '');
check('이전 회차 요청을 재전송하면 최초 응답', same(await player.raw('enhance_equipment', oldRequest), oldResponse));
check('start_game 재전송은 회차를 또 만들지 않는다', same(await player.raw('start_game', startRequest), replaced));
const late = [
    ['이전 회차의 신규 강화', 'enhance_equipment', oldRequest.p_payload, oldVersion],
    ['이전 회차 ID와 최신 버전', 'enhance_equipment', player.enhancePayload(), player.version],
    ['이전 회차의 판매', 'sell_equipment', { equipment_id: oldRequest.p_payload.equipment_id }, oldVersion],
    ['이전 회차의 시간 저장', 'update_play_state', { play_time: { elapsed_ms: 1, active_ms: 1 } }, null],
    ['이전 회차를 다시 교체', 'start_game', { execution_id: execution }, player.version]
];
for (const [name, rpcName, payload, version] of late) {
    const response = await player.raw(rpcName, player.request(payload, { p_run_id: oldRunId, p_expected_version: version }));
    equal(`거절: ${name}`, response.error_code, 'INVALID_GAME_STATE');
}
await matches('이전 회차 요청 뒤 새 회차');
const [oldRun] = await read(`game_runs?select=status,ended_at&run_id=eq.${oldRunId}`);
equal('이전 회차는 교체로 마감되고 남는다', [oldRun.status, oldRun.ended_at !== null], ['replaced', true]);
reportLog(log);
finish();
