// 안내 이력 저장(tutorial_history): 병합, 건너뛰기, 잘못된 값, 재전송과 동시 저장, 재로그인 (CoreTestC)
// 완료와 건너뛰기는 되돌릴 수 없으므로 한 계정에서만 실행한다. 다시 실행하면 앞의 기록에 더해지는지 본다.
import { Player, equal, finish, skip, uuid } from './lib.mjs';

const LoginId = 'CoreTestC';
let player = await Player.enter(LoginId);
await player.load('check', uuid());
const execution = uuid();
const entered = player.runId ? await player.load('resume', execution) : await player.start(execution);
equal('회차에 들어가기', entered.error_code, null);
const save = (tutorial, fields) => player.raw('update_play_state', player.request({ tutorial }, { p_expected_version: null, ...fields }));
const read = async () => {
    await player.load('sync', execution);
    return player.state.tutorial;
};
const merge = (...lists) => [...new Set(lists.flat())].sort();
const before = await read();
console.log(`시작: ${JSON.stringify(before)}`);
equal('첫 강화를 마친 계정', before.first_completed, true);

const wrong = [
    ['T01 완료를 클라이언트가 보냄', { completed: ['T01'], pending: [], skipped: false }], ['없는 안내 T15', { completed: ['T15'], pending: [], skipped: false }],
    ['빠진 항목', { completed: ['T02'], pending: [] }], ['모르는 항목', { completed: [], pending: [], skipped: false, first_completed: true }],
    ['글자 skipped', { completed: [], pending: [], skipped: 'true' }], ['배열이 아닌 값', []], ['숫자 ID', { completed: [2], pending: [], skipped: false }]
];
for (const [name, tutorial] of wrong) {
    equal(`거절: ${name}`, (await save(tutorial)).error_code, 'INVALID_REQUEST');
}
equal('이전 회차의 저장 거절', (await save({ completed: ['T02'], pending: [], skipped: false }, { p_run_id: uuid() })).error_code, 'INVALID_GAME_STATE');
equal('거절 뒤 그대로', await read(), before);

// 완료는 합쳐지고, 대기는 완료하거나 건너뛰면 사라진다.
const version = player.version;
equal('완료 T03과 대기 T04·T05', (await save({ completed: ['T03'], pending: ['T04', 'T05'], skipped: false })).error_code, null);
const first = await read();
const pending = before.skipped ? [] : merge(before.pending, ['T04', 'T05']).filter(id => !merge(before.completed, ['T03']).includes(id));
equal('저장된 이력', first, { first_completed: true, completed: merge(before.completed, ['T03']), pending, skipped: before.skipped });
equal('안내 저장은 버전을 올리지 않는다(sync 1회만 증가)', player.version, version + 1);

// 다른 안내를 동시에 저장해도 하나도 잃지 않는다. 같은 요청도 섞는다.
const requests = ['T04', 'T06', 'T07', 'T08'].map(id => player.request({ tutorial: { completed: [id], pending: [], skipped: false } }, { p_expected_version: null }));
const answers = await Promise.all([...requests, requests[0]].map(request => player.raw('update_play_state', request)));
equal('안내 4개와 재전송을 동시에 저장', answers.map(answer => answer.error_code), [null, null, null, null, null]);
const second = await read();
equal('동시에 저장한 완료가 모두 남는다', second, { ...first, completed: merge(first.completed, ['T04', 'T06', 'T07', 'T08']), pending: first.pending.filter(id => id !== 'T04') });
await save({ completed: [], pending: ['T03', 'T04'], skipped: false });
equal('늦게 온 저장이 완료를 대기로 되돌리지 않는다', await read(), second);

if (process.argv.includes('skip')) {
    await save({ completed: [], pending: ['T09'], skipped: true });
    equal('건너뛰면 대기가 비고 완료는 남는다', await read(), { ...second, pending: [], skipped: true });
    await save({ completed: ['T10'], pending: ['T11'], skipped: false });
    equal('건너뛴 뒤에는 되돌아가지 않는다', await read(), { ...second, completed: merge(second.completed, ['T10']), pending: [], skipped: true });
} else {
    skip('건너뛰기', 'skip을 붙여 실행하면 확인한다. 이 계정에서는 되돌릴 수 없다');
}
const last = await read();
const old = player;
player = await Player.enter(LoginId);
equal('이전 세션의 안내 저장 거절', (await old.raw('update_play_state', old.request({ tutorial: { completed: ['T14'], pending: [], skipped: false } }, { p_expected_version: null }))).error_code, 'SESSION_REPLACED');
await player.load('resume', execution);
equal('다시 로그인해도 이력이 그대로다', player.state.tutorial, last);
await player.startNew();
equal('새 회차를 시작해도 이력이 그대로다', player.state.tutorial, last);
finish();
