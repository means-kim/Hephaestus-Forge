// 파괴 뒤의 복구 기록(ANA-12): +0에서 파괴되면 50·80·100%가 모두 0회·0G·0ms여야 한다. 다른 단계의 복구는 전과 같아야 한다.
// 사용: 24-recovery.mjs <계정> zero | above. 마지막 파괴 뒤 강화하지 않고 회차를 끝낸다(zero는 +0 파괴, above는 +2 이상 파괴). R17이 없으면 먼저 모은다.
// 끝에 나오는 EXPECT를 24-recovery.sql에 넣어 비교한다.
import { Player, check, equal, finish, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { collect, sellActive } from './relics.mjs';

const [loginId, last] = process.argv.slice(2);
const Notice = '2026-12-23';
const log = newLog();
const player = await Player.enter(loginId);
let sequence = 0;
const choose = async status => (await player.raw('update_analytics_participation', { p_request_id: uuid(), p_run_id: null, p_session_id: player.sessionId,
    p_expected_version: null, p_payload: { status, notice_version: Notice, sequence: sequence += 1 } })).result?.participation_status;

let request = null;
const raw = player.raw.bind(player);
player.raw = (name, body) => {
    if (name === 'enhance_equipment') {
        request = body;
    }
    return raw(name, body);
};

await player.load('check', uuid());
const entered = await (player.runId ? player.load('resume', uuid()) : player.start(uuid()));
check('회차에 들어가기', entered.success, entered.error_code ?? '');
await player.send('update_target_level', { target_level: null, is_enabled: false });
const rules = await Rules.load(player);
const startedAt = Date.now() - entered.result.run.elapsed_ms;
const missing = await collect(player, ['R17'], { rules, log, deadline: Date.now() + 40000 });

// 서버에 저장된 시간의 차이로 재므로 강화 전에 시간을 저장한다.
let saved = 0;
async function saveTime() {
    const elapsed = Date.now() - startedAt;
    const response = await player.raw('update_play_state', player.request({ play_time: { elapsed_ms: elapsed, active_ms: Math.floor(elapsed / 2) } }, { p_expected_version: null }));
    saved = response.success ? elapsed : saved;
}

// 파괴마다 기대하는 기록. 응답만으로 따라간다.
const expected = [];
const hidden = [];
const Zero = { attempts: 0, gold: 0, ms: 0 };
let isRecorded = false;
async function strike() {
    const level = player.active.current_level;
    const { result } = await enhanceUntil(player, () => true, { log, limit: 1 });
    for (const item of expected) {
        const ms = saved - item.at;
        item.first ??= ms;
        if (item.status === 'recovering') {
            item.attempts += 1;
            item.gold += result.actual_cost;
            item.repeated += Number(result.is_destroyed);
            for (const pct of [50, 80, 100].filter(value => !result.is_destroyed && !item[value] && result.level_after >= Math.floor(item.level * value / 100))) {
                item[pct] = { attempts: item.attempts, gold: item.gold, ms };
            }
            item.status = item[100] ? 'recovered' : 'recovering';
        }
    }
    if (result.is_destroyed && !isRecorded) {
        hidden.push(request.p_request_id);
    }
    if (result.is_destroyed && isRecorded) {
        const initial = player.active.initial_level;
        const given = Object.fromEntries([50, 80, 100].filter(pct => initial >= Math.floor(level * pct / 100)).map(pct => [pct, Zero]));
        expected.push({ req: request.p_request_id, at: saved, level, initial, first: null, attempts: 0, gold: 0, repeated: 0, status: given[100] ? 'recovered' : 'recovering', ...given });
    }
    return { ...result, level };
}

if (missing.length > 0) {
    skip('+0 파괴의 복구 기록', `아직 ${missing}이 없다. 다시 실행하면 이어서 모은다`);
} else {
    // 거절한 상태의 +0 파괴는 기록되지 않아야 한다. 그 뒤에 참여한다.
    const goal = Date.now() + 12000;
    while (hidden.length === 0 && Date.now() < goal) {
        await strike();
        if (player.active.current_level > 0) {
            await sellActive(player);
        }
    }
    equal('참여', await choose('accepted'), 'accepted');
    isRecorded = true;
    const until = Date.now() + 20000;
    const isLast = result => result.is_destroyed && (last === 'zero' ? result.level === 0 : result.level >= 2);
    let resent = 0;
    let isDone = false;
    let climbs = 0;
    while (!isDone && Date.now() < until + 25000 && player.state.enhance.preview?.is_affordable) {
        await saveTime();
        const result = await strike();
        if (result.is_destroyed) {
            // 파괴 요청을 다시 보내도 기록은 한 줄이어야 한다.
            const again = await Promise.all([1, 2].map(() => raw('enhance_equipment', request)));
            resent += Number(again.every(item => item.success && item.save_version === player.version && same(item.result.level_before, result.level)));
        }
        isDone = Date.now() > until && isLast(result);
        // 네 번에 한 번은 +8까지 올려 다른 단계의 파괴와 복구도 본다. 끝낼 때는 원하는 단계에 머문다.
        const isClimbing = Date.now() > until ? last === 'above' : climbs % 4 === 3;
        if (!isDone && player.active.current_level > (isClimbing ? 8 : 0)) {
            climbs += 1;
            await sellActive(player);
        }
    }
    equal('파괴 요청을 다시 보내면 최초 응답', resent, expected.length);
    if (isDone) {
        const begun = await player.startNew(uuid());
        equal('강화하지 않고 회차 끝내기', begun.error_code, null);
        for (const item of expected.filter(entry => entry.status === 'recovering')) {
            item.status = 'ended';
        }
    } else {
        skip('강화하지 않고 끝난 회차', '끝낼 파괴가 나오지 않았다');
    }
    equal('철회', await choose('declined'), 'declined');
    const zeros = expected.filter(item => item.level === 0).length;
    console.log(`파괴 ${expected.length}건(+0 ${zeros}건, 거절 상태 ${hidden.length}건), 마지막 +${expected.at(-1)?.level}`);
    console.log(`EXPECT ${JSON.stringify({ hidden, rows: expected.map(({ req, level, initial, first, attempts, gold, repeated, status, ...rest }) => [req, level, initial, first, attempts, gold, repeated, status, rest[50] ?? null, rest[80] ?? null, rest[100] ?? null]) })}`);
}
reportLog(log);
finish();
