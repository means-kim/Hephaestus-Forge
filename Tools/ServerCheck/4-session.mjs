// 순서 3: 새 로그인 뒤 이전 세션의 쓰기 거절, 주기 저장과 강화의 동시 요청 (CoreTestC)
import { Player, check, differences, equal, finish, http, uuid } from './lib.mjs';
import { auditEnhance } from './model.mjs';

const Rounds = 15;
const execution = uuid();
const old = await Player.enter('CoreTestC');
// 응답이 늦으면 서버의 시작 시각이 더 이르므로 요청하기 전부터 잰다.
const runStartedAt = Date.now();
await old.startNew(execution);
await old.send('update_target_level', { target_level: null, is_enabled: false });
const resent = old.request(old.enhancePayload());
const first = await old.raw('enhance_equipment', resent);
old.apply(first);

// 새 로그인
const current = await Player.signIn('CoreTestC');
const claims = JSON.parse(Buffer.from(current.token.split('.')[1], 'base64url'));
current.sessionId = claims.session_id;
Object.assign(current, { runId: old.runId, version: old.version, state: structuredClone(old.state) });
equal('초기화하기 전의 새 세션은 쓰지 못한다', (await current.raw('enhance_equipment', current.request(current.enhancePayload()))).error_code, 'SESSION_REPLACED');
check('새 세션 초기화', (await current.initialize()).success);

const id = old.active.instance_id;
const slot = old.state.shop.slots[0];
const product = { shop_version: old.state.shop.shop_version, slot_index: slot.slot_index, relic_id: slot.relic_id };
const writes = [
    ['enhance_equipment', old.enhancePayload()], ['enhance_final', { equipment_id: id, attempt_id: uuid(), buff_timer: null }],
    ['sell_equipment', { equipment_id: id }], ['sell_equipment_batch', { equipment_ids: [id] }],
    ['store_equipment', { equipment_id: id, slot_index: 0 }], ['swap_equipment', { equipment_id: id, slot_index: 0 }],
    ['refresh_shop', { shop_version: product.shop_version }], ['toggle_shop_lock', product], ['purchase_relic', product],
    ['move_relic', { from_slot: 0, to_slot: 1 }], ['update_target_level', { target_level: 5, is_enabled: true }],
    ['update_play_state', { play_time: { elapsed_ms: 1, active_ms: 1 } }], ['start_game', { execution_id: execution }],
    ['load_game', { mode: 'resume', execution_id: execution }], ['update_ending_phase', { run_id: old.runId, phase: 'result' }],
    ['check_recovery', { action: null }], ['finish_run', {}]
];
const refusedBy = async (player, fields) => {
    const wrong = [];
    for (let i = 0; i < writes.length; i += 5) {
        const part = writes.slice(i, i + 5);
        const responses = await Promise.all(part.map(([name, payload]) => player.raw(name, player.request(payload, fields))));
        responses.forEach((response, n) => wrong.push([part[n][0], response.error_code]));
    }
    return wrong;
};
const others = (results, code) => results.filter(([, actual]) => actual !== code);
equal(`이전 세션의 요청 ${writes.length}종 거절`, others(await refusedBy(old), 'SESSION_REPLACED'), []);
equal('이전 토큰에 새 세션 ID를 적어도 거절', others(await refusedBy(old, { p_session_id: current.sessionId }), 'SESSION_REPLACED'), []);
equal('이전 세션은 다시 초기화하지 못한다', (await old.initialize()).error_code, 'SESSION_REPLACED');
equal('새 토큰에 이전 세션 ID를 적으면 거절', (await current.raw('enhance_equipment',
    current.request(current.enhancePayload(), { p_session_id: old.sessionId }))).error_code, 'INVALID_REQUEST');
const saved = structuredClone(current.state);
const savedVersion = current.version;
await current.load('sync', execution);
equal('거절 뒤 저장 상태와 버전이 그대로다', [differences(current.state, saved), current.version], [[], savedVersion + 1]);
equal('재로그인 뒤 같은 요청을 다시 보내면 최초 응답',
    JSON.stringify(await current.raw('enhance_equipment', { ...resent, p_session_id: current.sessionId })) === JSON.stringify(first), true);

// 토큰 갱신
const refreshed = await http('POST', '/auth/v1/token?grant_type=refresh_token', { body: { refresh_token: current.refreshToken } });
current.token = refreshed.body.access_token;
equal('토큰을 갱신해도 같은 세션으로 계속 쓴다', [refreshed.status, (await current.load('sync', execution)).success], [200, true]);

// 주기 저장과 강화의 동시 요청
const playTime = async () => (await current.load('sync', execution)).result.run;
const statistics = async () => (await http('GET', '/rest/v1/player_statistics?select=total_play_ms', { token: current.token })).body[0].total_play_ms;
const save = payload => current.raw('update_play_state', current.request(payload, { p_expected_version: null }));
const before = await playTime();
const totalBefore = await statistics();
const errors = [];
let slowest = 0;
let elapsed = before.elapsed_ms;
for (let i = 0; i < Rounds; i += 1) {
    const state = structuredClone(current.state);
    const version = current.version;
    elapsed += 100;
    const sentAt = Date.now();
    const [enhanced, ...saves] = await Promise.all([
        current.enhance(),
        save({ play_time: { elapsed_ms: elapsed, active_ms: elapsed - 50 } }),
        save({ play_time: { elapsed_ms: elapsed - 60, active_ms: elapsed - 90 }, codex: { seen: ['EQ-001'], last_category: 'equipment', cover_seen: true } })
    ]);
    slowest = Math.max(slowest, Date.now() - sentAt);
    if (!enhanced.success || !saves.every(response => response.success)) {
        errors.push([`${i + 1}회째 ${Date.now() - sentAt}ms`, enhanced.error_code, ...saves.map(response => response.error_code)]);
        continue;
    }
    const wrong = auditEnhance(state, enhanced);
    if (wrong.length > 0 || enhanced.save_version !== version + 1) {
        errors.push([...wrong, enhanced.save_version - version]);
    }
}
equal(`강화와 주기 저장 2개를 동시에 ${Rounds}회`, errors, []);
console.log(`가장 느린 회차 ${slowest}ms (강화 간격 최대 200ms 포함), 시작 ${new Date(runStartedAt).toISOString()}`);
const expected = structuredClone(current.state);
const versionBefore = current.version;
const after = await playTime();
// 도감 확인 여부는 주기 저장이 바꾸므로 따로 본다.
equal('주기 저장이 장비·재화·유물·상점·횟수를 덮지 않는다',
    [differences(current.state, expected).filter(key => key !== 'codex'), current.version], [[], versionBefore + 1]);
equal('시간은 큰 값만 남는다', [after.elapsed_ms, after.active_ms], [elapsed, elapsed - 50]);
equal('누적 시간은 늘어난 만큼만 더한다', await statistics() - totalBefore, elapsed - before.elapsed_ms);
const entries = Object.fromEntries(current.state.codex.entries.map(entry => [entry.content_id, entry]));
equal('도감 확인과 책갈피 저장', [entries['EQ-001'].is_new, current.state.codex.last_category, current.state.codex.cover_seen], [false, 'equipment', true]);
const levels = Math.floor(current.state.run.highest_level / 5);
check('동시에 등록된 장비 도감이 남아 있다', Array.from({ length: levels }, (_, i) => `EQ-${String(i + 2).padStart(3, '0')}`)
    .every(name => entries[name]?.status === 'registered'), `최고 +${current.state.run.highest_level}`);

// 주기 저장의 경계
await save({ play_time: { elapsed_ms: 1, active_ms: 1 } });
equal('작은 누계는 무시', (await playTime()).elapsed_ms, elapsed);
await save({ play_time: { elapsed_ms: 1e12, active_ms: 1e12 } });
const capped = await playTime();
const real = Date.now() - runStartedAt;
check('실제로 흐른 시간보다 길게 저장되지 않는다', capped.elapsed_ms <= real && capped.active_ms <= capped.elapsed_ms, `${capped.elapsed_ms} / 실제 약 ${real}`);
equal('음수 시간 거절', (await save({ play_time: { elapsed_ms: -1, active_ms: 0 } })).error_code, 'INVALID_REQUEST');
const gold = current.currency.gold;
await save({ current_gold: 999999, currency: { gold: 999999 }, equipment_state: { current_level: 99 } });
await current.load('sync', execution);
equal('주기 저장에 재화·장비를 적어도 무시', [current.currency.gold, current.active.current_level], [gold, expected.active_equipment.current_level]);

// 로그아웃한 세션
await http('POST', '/auth/v1/logout?scope=local', { token: current.token });
equal('로그아웃한 토큰의 쓰기 거절', (await current.raw('enhance_equipment', current.request(current.enhancePayload()))).error_code, 'AUTH_REQUIRED');
finish();
