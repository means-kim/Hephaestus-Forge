// 순서 6: 정상 간격(0.2초)의 강화가 거절되지 않는지와 여러 계정이 함께 쓸 때의 응답 시간 (CoreTestA, B, C)
// 동시 요청은 계정마다 강화 1개와 주기 저장 2개, 모두 9개까지다.
import { Player, check, differences, equal, finish, skip, sleep, uuid } from './lib.mjs';
import { newLog, reportLog } from './model.mjs';
import { enhanceOnce } from './flow.mjs';

const TimeLimit = 5000;
const log = newLog();
const players = [];
for (const loginId of ['CoreTestA', 'CoreTestB', 'CoreTestC']) {
    const player = await Player.enter(loginId);
    await restart(player);
    players.push(player);
}

async function restart(player) {
    player.startedAt = Date.now();
    await player.startNew(uuid());
    await player.send('update_target_level', { target_level: null, is_enabled: false });
}

// 정해진 시간 동안 0.2초마다 강화하고, 강화마다 주기 저장을 함께 보낸다.
async function play(player, until, saves, times) {
    while (Date.now() < until) {
        if (player.state.flow.status !== 'ready') {
            await restart(player);
            continue;
        }
        await sleep(Math.max(0, 200 - (Date.now() - (player.enhancedAt ?? 0))));
        const elapsed = Date.now() - player.startedAt;
        const payload = { play_time: { elapsed_ms: elapsed, active_ms: elapsed } };
        const sentAt = Date.now();
        const [enhanced, ...saved] = await Promise.all([
            enhanceOnce(player, { log }).then(({ response }) => {
                times.push(Date.now() - sentAt);
                return response;
            }),
            ...Array.from({ length: saves }, () => player.raw('update_play_state', player.request(payload, { p_expected_version: null })))
        ]);
        for (const response of [enhanced, ...saved]) {
            if (!response.success) {
                times.errors.push(response.error_code);
            }
        }
        if (!enhanced.success) {
            await player.load('sync', uuid());
        }
    }
}

async function measure(name, group, seconds, saves) {
    const times = [];
    times.errors = [];
    const from = new Date().toISOString();
    const until = Date.now() + seconds * 1000;
    await Promise.all(group.map(player => play(player, until, saves, times)));
    times.sort((x, y) => x - y);
    equal(`${name}: 거절과 오류 없음`, times.errors, []);
    check(`${name}: 강화 응답이 ${TimeLimit}ms 안에 온다`, times.at(-1) < TimeLimit,
        `${from}부터 ${times.length}회, 중앙값 ${times[times.length >> 1]}ms, 상위 5% ${times[Math.floor(times.length * 0.95)]}ms, 최장 ${times.at(-1)}ms`);
}

await measure('한 계정', players.slice(2), 10, 0);
await measure('세 계정', players, 12, 0);
await measure('세 계정과 주기 저장', players, 16, 2);

// 너무 빠른 입력은 계속 막아야 한다.
const [player] = players;
await restart(player);
await sleep(600);
let refused = null;
let count = 0;
while (!refused && count < 12) {
    const before = structuredClone(player.state);
    const response = await player.send('enhance_equipment', player.enhancePayload());
    count += 1;
    if (!response.success) {
        refused = { response, before };
    }
}
if (refused) {
    await player.load('sync', uuid());
    equal('간격 없이 보내면 거절하고 상태를 바꾸지 않는다', [refused.response.error_code, differences(player.state, refused.before)], ['ENHANCE_COOLDOWN', []]);
    check('다섯 번까지는 붙어 와도 받는다', count > 5, `${count}번째에서 거절`);
    await sleep(600);
    equal('잠시 뒤에는 다시 받는다', (await player.send('enhance_equipment', player.enhancePayload())).error_code, null);
} else {
    skip('간격 없는 입력의 거절', '응답이 느려 0.5초 안에 다섯 번을 채우지 못했다');
}
reportLog(log);
finish();
