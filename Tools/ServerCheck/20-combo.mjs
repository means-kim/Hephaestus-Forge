// 콤보 표시 구간(combo_tiers): 이전 버전 회차는 5행, 새 회차는 7행을 읽고 나머지 규칙과 콤보 계산은 같은지
// 사용: 20-combo.mjs <계정> <old|new>. old는 진행 중인 0.1.0 회차를 유지하고, new는 그 회차를 새 회차로 바꾼다.
import { Player, equal, finish, http, rpc, skip, uuid } from './lib.mjs';
import { enhanceUntil, newLog, reportLog } from './model.mjs';
import { compareSaved, relogin } from './relics.mjs';

const [loginId, part] = process.argv.slice(2);
const Tiers = { '0.1.0': [0, 3, 5, 7, 10], '0.1.1': [0, 1, 5, 10, 20, 30, 50] };
const Rows = { '0.1.0': 544, '0.1.1': 546 };
const Deadline = Date.now() + 45000;
const log = newLog();
const isTier = row => row.content_id === 'enhance_combo_tiers';
const rest = rows => rows.filter(row => !isTier(row));
// 클라이언트처럼 회차 응답의 버전으로 읽은 규칙을 확인한다.
async function readRules(player, label, version) {
    const rows = await player.rules();
    const tiers = rows.filter(isTier);
    equal(`${label}: 회차의 버전, 규칙 수, 표시 구간`, [player.balance, rows.length, tiers.map(row => row.rule_data.min_combo)], [version, Rows[version], Tiers[version]]);
    equal(`${label}: 구간 번호와 임시값 표시`, [tiers.every(row => row.rule_level === row.rule_data.tier), tiers.some(row => row.rule_data.is_placeholder)], [true, version === '0.1.0']);
    return rows;
}

let player = await Player.enter(loginId);
await player.load('check', uuid());
if (player.balance !== '0.1.0') {
    skip('이전 버전 회차', `진행 중인 회차의 버전이 ${player.balance}이다`);
} else {
    const run = player.runId;
    await player.load('resume', uuid());
    const old = await readRules(player, '이전 회차 이어하기', '0.1.0');
    // 콤보가 이어지는 만큼 강화해 서버의 콤보 계산이 그대로인지 본다.
    let highest = 0;
    const play = () => enhanceUntil(player, () => (highest = Math.max(highest, player.state.enhance.combo)) >= 12 || !player.state.enhance.preview.is_affordable || Date.now() > Deadline, { log, limit: 60 });
    await play();
    let saved = structuredClone(player.state);
    player = (await relogin(loginId)).next;
    equal('강화하고 재로그인해도 같은 회차와 버전', [player.runId, player.balance, compareSaved(player.state, saved)], [run, '0.1.0', []]);
    console.log(`이전 회차 최고 콤보 ${highest}`);

    if (part === 'new') {
        await player.start(uuid());
        equal('교체하면 새 회차', player.runId === run, false);
        const fresh = await readRules(player, '새 회차', '0.1.1');
        equal('표시 구간 외의 규칙은 두 버전이 같다', rest(fresh), rest(old));
        highest = 0;
        await play();
        console.log(`새 회차 최고 콤보 ${highest}`);
        saved = structuredClone(player.state);
        player = (await relogin(loginId)).next;
        equal('새 회차도 재로그인 뒤 그대로', [player.balance, compareSaved(player.state, saved)], ['0.1.1', []]);
    }
    // 이전 회차 기록이 있는 계정은 두 버전을 모두 읽는다. 없는 버전과 비로그인은 읽지 못한다.
    const both = await Promise.all([player.rules('0.1.0'), player.rules('0.1.1'), player.rules('9.9.9')]);
    equal('두 버전을 동시에 조회', both.map(rows => rows.length), [544, 546, 0]);
    const anonymous = await Promise.all(['0.1.0', '0.1.1'].map(version => rpc(undefined, 'get_balance_rules', { p_balance_version_id: version })));
    equal('비로그인 조회 거절', anonymous.map(item => item.body.code), ['42501', '42501']);
    const active = await http('GET', '/rest/v1/balance_versions?select=balance_version_id&is_active=eq.true', { token: player.token });
    equal('활성 버전은 하나', active.body, [{ balance_version_id: '0.1.1' }]);
    reportLog(log);
}
finish();
