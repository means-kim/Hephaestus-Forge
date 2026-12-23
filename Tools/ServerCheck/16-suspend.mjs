// 정상 중단 기록(log_suspend): 타이틀로 나갈 때의 저장, 재전송과 동시 요청, 거절, 권한 (A와 B)
// 마지막에 출력하는 요청 ID를 분석 기록의 run_suspend와 비교한다.
import { Player, equal, finish, http, rpc, same, uuid } from './lib.mjs';
import { enhanceUntil, newLog, reportLog } from './model.mjs';

const log = newLog();
const suspended = [];
const ignored = [];
let sequence = 0;
let a = await Player.enter('CoreTestA');
const b = await Player.enter('CoreTestB');
const choose = async status => (await rpc(a.token, 'update_analytics_participation', { p_request_id: uuid(), p_run_id: null, p_session_id: a.sessionId,
    p_expected_version: null, p_payload: { status, notice_version: '2026-12-23', sequence: sequence += 1 } })).body.result.participation_status;
equal('참여', await choose('accepted'), 'accepted');
await b.load('check', uuid());
if (!b.runId) {
    await b.start(uuid());
}
let execution = uuid();
await a.startNew(execution);
const startedAt = Date.now();
const time = () => ({ elapsed_ms: Date.now() - startedAt, active_ms: Math.floor((Date.now() - startedAt) / 2) });
const step = () => enhanceUntil(a, () => true, { log, limit: 1 });
const saving = (payload, fields) => a.request(payload, { p_expected_version: null, ...fields });
// 요청을 보내고, 중단으로 기록돼야 하는지에 따라 ID를 모은다.
const save = async (list, payload, fields, player = a) => {
    const request = saving(payload, fields);
    list.push(request.p_request_id);
    return { request, response: await player.raw('update_play_state', request) };
};
const codes = async list => (await Promise.all(list)).map(({ response }) => response.error_code);

// 주기 저장과 잘못된 표시는 중단이 아니다.
await step();
equal('주기 저장과 잘못된 suspend 값은 저장만 한다', await codes([{}, { suspend: false }, { suspend: 'true' }, { suspend: 1 }, { suspend: null }].map(extra =>
    save(ignored, { play_time: time(), ...extra }))), [null, null, null, null, null]);
equal('저장에 실패한 중단은 거절', await codes([
    save(ignored, { play_time: { elapsed_ms: 'x', active_ms: 0 }, suspend: true }), save(ignored, { tutorial: { completed: ['T01'], pending: [], skipped: false }, suspend: true }),
    save(ignored, { play_time: time(), suspend: true }, { p_run_id: uuid() })]), ['INVALID_REQUEST', 'INVALID_REQUEST', 'INVALID_GAME_STATE']);

// 권한: 다른 계정, 비로그인, 내부 함수
equal('남의 회차 중단 거절', await codes([save(ignored, { suspend: true }, { p_session_id: b.sessionId }, b)]), ['INVALID_GAME_STATE']);
const anonymous = await rpc(undefined, 'update_play_state', saving({ suspend: true }));
equal('비로그인 중단 거절', [anonymous.status, anonymous.body.code], [401, '42501']);
const inner = { _log_suspend: { u: a.id, r: a.runId, req: uuid(), payload: { suspend: true } }, _handle_update_play_state: { p_player_id: a.id, p_run_id: a.runId, p_payload: {} },
    _handle_move_relic: { p_player_id: a.id, p_run_id: a.runId, p_payload: { from_slot: 0, to_slot: 1 } }, _save_tutorial: { p_user: a.id, p_delta: {} } };
const direct = await Promise.all(Object.entries(inner).map(([name, body]) => rpc(a.token, name, body)));
equal('내부 함수 직접 호출 거절', direct.map(item => item.body.code), ['42501', '42501', '42501', '42501']);
equal('중단 기록 조회 거절', (await http('GET', '/rest/v1/game_events?select=event_id&limit=1', { token: a.token })).body.code, '42501');

// 정상 중단: 시간 저장과 함께 한 번. 재전송해도 늘지 않는다.
const version = a.version;
const saved = time();
const { request, response } = await save(suspended, { play_time: saved, suspend: true });
equal('타이틀로 나가는 저장', [response.error_code, response.save_version], [null, version]);
const again = await Promise.all(Array.from({ length: 4 }, () => a.raw('update_play_state', request)));
equal('같은 저장을 동시에 4번 다시 보내도 같은 응답', again.every(item => same(item, response)), true);

// 다시 들어온다: 정상 중단 뒤에는 중단을 추정하지 않는다.
a = await Player.enter('CoreTestA');
execution = uuid();
await a.load('check', execution);
const resumed = await a.load('resume', execution);
equal('이어하기: 저장한 시간이 남아 있다', resumed.result.run.elapsed_ms, saved.elapsed_ms);
await step();

// 강화와 중단이 동시에 와도 둘 다 한 번씩 처리한다.
const before = a.version;
const [enhanced, left] = await Promise.all([step(), save(suspended, { play_time: time(), suspend: true })]);
equal('강화와 중단을 동시에 보낸다', [enhanced?.error_code, left.response.error_code, a.version], [null, null, before + 1]);
const old = a;
a = await Player.enter('CoreTestA');
const late = old.request({ suspend: true }, { p_expected_version: null });
ignored.push(late.p_request_id);
equal('새로 로그인하면 이전 세션의 중단 거절', (await old.raw('update_play_state', late)).error_code, 'SESSION_REPLACED');

// 정상 중단 없이 끊긴 경우에는 다음 접속에서 한 번만 추정한다.
execution = uuid();
await a.load('check', execution);
await a.load('resume', execution);
await step();
execution = uuid();
await a.load('check', execution);
await a.load('resume', execution);

// 교체된 회차의 늦은 중단, 철회한 뒤의 중단
const oldRun = a.runId;
await a.start(execution);
equal('교체된 회차의 늦은 중단 거절', await codes([save(ignored, { suspend: true }, { p_run_id: oldRun })]), ['INVALID_GAME_STATE']);
equal('철회', await choose('declined'), 'declined');
equal('철회한 뒤에도 저장은 된다', await codes([save(ignored, { play_time: time(), suspend: true })]), [null]);
reportLog(log);
console.log(`SUSPEND ${JSON.stringify({ run: oldRun, suspended, ignored, interrupted: 1 })}`);
finish();
