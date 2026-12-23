// 순서 4: 비로그인 사용자와 두 계정의 권한 (CoreTestA, CoreTestB)
// 쓰기 시도는 테스트 계정의 행만 가리키고, 권한이 잘못 열려 있어도 바뀌는 행이 없게 조건을 겹친다.
import { readFileSync, readdirSync } from 'node:fs';
import { Player, check, equal, finish, http, rpc, uuid } from './lib.mjs';

const Batch = 8;
const folder = new URL('../../supabase/migrations/', import.meta.url);
const sql = readdirSync(folder).sort().map(name => readFileSync(new URL(name, folder), 'utf8')).join('\n');
const [a, b] = await Promise.all([Player.signIn('CoreTestA'), Player.signIn('CoreTestB')]);

async function inBatches(items, action) {
    const results = [];
    for (let i = 0; i < items.length; i += Batch) {
        results.push(...await Promise.all(items.slice(i, i + Batch).map(action)));
    }
    return results;
}

const isDenied = ({ status, body }) => [401, 403].includes(status) && body?.code === '42501';
const show = ({ status, body }) => `${status} ${body?.code ?? (Array.isArray(body) ? `${body.length}행` : '')}`;

// 모두 거절돼야 하는 요청. 거절되지 않은 것만 결과에 남긴다.
async function allDenied(name, items, action) {
    const results = await inBatches(items, action);
    const open = items.map((item, i) => [String(item.name ?? item), show(results[i]), isDenied(results[i])]).filter(([, , denied]) => !denied);
    equal(`${name} ${items.length}건 모두 거절`, open.map(([item, result]) => `${item}: ${result}`), []);
}

const tables = [...sql.matchAll(/create table public\.(\w+)/g)].map(match => match[1]);
const own = ['profiles', 'player_progress', 'codex_entries', 'player_statistics', 'analytics_preferences', 'game_runs'];
const shared = ['game_versions', 'balance_versions', 'balance_rules'];
const hidden = tables.filter(table => ![...own, ...shared].includes(table));
const columns = {
    profiles: 'player_id,login_id,created_at,last_login_at', game_runs: 'run_id,player_id,status,final_state,run_statistics',
    balance_versions: 'balance_version_id,is_active'
};
const read = (table, token, query = '') => http('GET', `/rest/v1/${table}?select=${columns[table] ?? '*'}${query}`, { token });
console.log(`테이블 ${tables.length}개, 비공개 ${hidden.join(', ')}`);

// 비로그인
await allDenied('비로그인 조회', tables, table => read(table));
const functions = [...sql.matchAll(/create (?:or replace )?function public\.(\w+)\(([^)]*)\)\s*returns (\S+)/g)]
    .filter(match => match[3] !== 'trigger')
    .map(match => ({ name: match[1], args: match[2].split(',').map(arg => arg.trim()).filter(arg => arg && !arg.startsWith('out ')) }));
const unique = [...new Map(functions.map(item => [item.name, item])).values()];
const publicOnes = unique.filter(item => !item.name.startsWith('_'));
const internal = unique.filter(item => item.name.startsWith('_'));
// 플레이어 인자에는 테스트 계정만 넣고 나머지는 비운다.
const callWith = (token, target) => item => rpc(token, item.name, Object.fromEntries(item.args.map(arg => {
    const [name] = arg.split(/\s+/);
    return [name, ['p_user', 'p_player_id'].includes(name) ? target : null];
})));
await allDenied('비로그인 공개 RPC', publicOnes, callWith(undefined, b.id));
await allDenied('비로그인 내부 함수', internal, callWith(undefined, b.id));

// 로그인한 일반 계정
await allDenied('비공개 테이블 조회', hidden, table => read(table, a.token));
await allDenied('내부 함수(남의 계정 ID)', internal, callWith(a.token, b.id));
await allDenied('내부 함수(자기 계정 ID)', internal, callWith(a.token, a.id));
for (const [player, other, label] of [[a, b, 'A→B'], [b, a, 'B→A']]) {
    const mine = await inBatches(own, table => read(table, player.token));
    const foreign = own.filter((table, i) => mine[i].status !== 200 || mine[i].body.some(row => row.player_id !== player.id));
    equal(`${label}: 전체 조회에 자기 행만 나온다`, foreign, []);
    check(`${label}: 자기 행은 읽힌다`, mine.every(response => response.body.length > 0), mine.map((response, i) => `${own[i]} ${response.body.length}`).join(', '));
    const targeted = await inBatches(own, table => read(table, player.token, `&player_id=eq.${other.id}`));
    equal(`${label}: 상대 ID로 조회하면 빈 결과`, own.filter((table, i) => targeted[i].status !== 200 || targeted[i].body.length > 0), []);
}
await allDenied('제한된 열 조회', [
    'profiles?select=is_developer', 'profiles?select=analytics_player_id', 'profiles?select=*', 'game_runs?select=initial_state',
    'game_runs?select=is_test', 'balance_versions?select=change_reason'
], path => http('GET', `/rest/v1/${path}`, { token: a.token }));
await allDenied('공개 테이블을 거친 비공개 테이블 조회', ['profiles?select=player_id,game_saves(*)', 'game_runs?select=run_id,save_backups(*)',
    'profiles?select=player_id,processed_requests(*)'], path => http('GET', `/rest/v1/${path}`, { token: a.token }));

// 직접 쓰기
const byPlayer = [...own, 'game_saves', 'save_backups', 'active_sessions', 'processed_requests'];
const updates = {
    profiles: { is_developer: true }, player_progress: { target_level: 1 }, codex_entries: { status: 'registered' }, player_statistics: { total_clears: 1 },
    analytics_preferences: { participation_status: 'pending' }, game_runs: { status: 'cleared' }, game_saves: { current_gold: 1 }, save_backups: { save_version: 1 },
    active_sessions: { session_version: 1 }, processed_requests: { save_version: 1 }
};
const nothing = (id, table) => `/rest/v1/${table}?player_id=eq.${id}&player_id=is.null`;
for (const [label, id] of [['자기', a.id], ['남의', b.id]]) {
    await allDenied(`${label} 행 수정`, byPlayer, table => http('PATCH', nothing(id, table), { token: a.token, body: updates[table] }));
    await allDenied(`${label} 행 삭제`, byPlayer, table => http('DELETE', nothing(id, table), { token: a.token }));
    await allDenied(`${label} 행 추가`, byPlayer, table => http('POST', `/rest/v1/${table}`, { token: a.token, body: { player_id: id } }));
}
// 나머지는 필수 값이 비어 있어 권한이 열려 있어도 저장되지 않는다.
const rest = tables.filter(table => !byPlayer.includes(table));
await allDenied('기획·분석 테이블 추가', rest, table => http('POST', `/rest/v1/${table}`, { token: a.token, body: {} }));
await allDenied('비로그인 추가', tables, table => http('POST', `/rest/v1/${table}`, { body: {} }));

// 남의 회차와 요청 ID
await Promise.all([a, b].map(async player => {
    await player.initialize();
    await player.load('check', uuid());
    if (!player.runId) {
        await player.start(uuid());
    }
    await player.load('sync', uuid());
}));
const foreign = await a.raw('sell_equipment', a.request({ equipment_id: b.active.instance_id }));
equal('남의 장비 판매 거절', foreign.error_code, 'INVALID_EQUIPMENT');
equal('남의 회차 ID로 요청 거절', (await a.raw('enhance_equipment', a.request(a.enhancePayload(), { p_run_id: b.runId }))).error_code, 'INVALID_GAME_STATE');
equal('남의 회차 확인과 포기 거절', [(await a.raw('check_recovery', a.request({ action: null }, { p_run_id: b.runId }))).error_code,
    (await a.raw('finish_run', a.request({}, { p_run_id: b.runId }))).error_code], ['INVALID_GAME_STATE', 'INVALID_GAME_STATE']);
equal('남의 회차 시간 저장 거절', (await a.raw('update_play_state', a.request({}, { p_run_id: b.runId }))).error_code, 'INVALID_GAME_STATE');
equal('남의 세션 ID로 요청 거절', (await a.raw('enhance_equipment', a.request(a.enhancePayload(), { p_session_id: b.sessionId }))).error_code, 'INVALID_REQUEST');
const usedByB = b.request({ mode: 'check', execution_id: uuid() }, { p_run_id: null, p_expected_version: null });
b.apply(await b.raw('load_game', usedByB));
const stolen = await a.raw('load_game', { ...usedByB, p_session_id: a.sessionId });
equal('남이 쓴 요청 ID는 내용 없이 거절', [stolen.error_code, stolen.result, stolen.save_version, stolen.state_changes], ['REQUEST_CONFLICT', null, null, {}]);

// 공통 응답 형식(API-01 §3)과 제외한 호출
const fields = ['error_code', 'message', 'request_id', 'result', 'save_version', 'state_changes', 'success'];
const accepted = await a.load('check', uuid());
equal('성공·거절 응답의 7필드', [accepted, foreign].map(response => Object.keys(response).sort()), [fields, fields]);
const removal = await rpc(a.token, 'remove_relic', a.request({ slot_index: 0 }));
equal('유물 단독 제거 호출은 없다', [removal.status, removal.body.code], [404, 'PGRST202']);
finish();
