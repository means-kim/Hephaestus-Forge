// 분석 기록: 참여한 구간에서만 행동을 남기는지 볼 수 있게, 참여 상태를 바꿔 가며 모든 행동을 보낸다.
// 사용: 14-logs.mjs <계정> <choice|run|play|events|observe>. 서버가 밀릴 수 있으므로 하나씩 돌린다.
//   choice: 참여 → 철회 → 재참여, run: 중단 추정·이어하기·교체·포기·다시 도전. 포기에 닿지 못했으면 뒤에 keep을 붙여 같은 회차를 이어 간다, observe: 참여하지 않은 채 같은 행동
//   play: 파괴·교체 구매·시너지가 나오도록 오래 플레이, events: 클라이언트 이벤트 묶음
// 기록은 클라이언트가 읽을 수 없으므로, 마지막에 출력하는 구간을 14-logs.sql에 넣어 서버의 확정 응답과 비교한다.
import { Player, check, differences, equal, finish, rpc, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { product, sellActive } from './relics.mjs';

const [loginId, mode] = process.argv.slice(2);
const Notice = '2026-12-23';
const log = newLog();
let player;
let sequence = 0;
let sent = 0;
const resendErrors = [];
const lost = [];
const windows = [];

// 요청의 일부를 같은 ID로 동시에, 그리고 확정된 뒤에 다시 보낸다. 기록이 늘면 14-logs.sql에서 드러난다.
function repeat(target) {
    // 응답을 받지 못했거나 5xx면 게임처럼 같은 요청을 다시 보낸다.
    const raw = async (name, request, left = 3) => {
        const response = await target.constructor.prototype.raw.call(target, name, request).catch(error => ({ http: error.name }));
        if (!response.http || response.http < 500 || left === 0) {
            return response;
        }
        lost.push([name, response.http]);
        return raw(name, request, left - 1);
    };
    target.raw = async (name, request) => {
        sent += 1;
        const [first, ...others] = await Promise.all(Array.from({ length: sent % 4 === 0 ? 2 : 1 }, () => raw(name, request)));
        if (sent % 5 === 0) {
            others.push(await raw(name, request));
        }
        if (!others.every(other => same(other, first))) {
            resendErrors.push([name, first.error_code, ...others.map(other => other.error_code)]);
        }
        return first;
    };
    return target;
}

const choose = async (status, notice = Notice, order = sequence += 1) => {
    const { body } = await rpc(player.token, 'update_analytics_participation', {
        p_request_id: uuid(), p_run_id: null, p_session_id: player.sessionId, p_expected_version: null,
        p_payload: { status, notice_version: notice, sequence: order }
    });
    return body.result?.participation_status ?? body.error_code;
};

// 저장 버전으로 참여 구간을 표시한다. 시작 버전보다 크고 끝 버전보다 작거나 같은 성공 요청만 기록돼야 한다.
const open = () => windows.push([player.version, null]);
const close = () => windows.at(-1)[1] = player.version;

const enhance = (until, limit = 60) => enhanceUntil(player, response => until(response) || !player.state.enhance.preview.is_affordable, { log, limit });
const reach = level => enhance(() => player.active.current_level >= level);

// 게임의 행동을 한 번씩 이상 보낸다.
async function act(rules, goal) {
    const done = [];
    const send = async (label, name, payload) => {
        const response = await player.send(name, payload);
        done.push(response.success ? label : `${label}(${response.error_code})`);
        return response;
    };
    // 거절된 요청은 기록하지 않아야 한다.
    await send('거절', 'sell_equipment', { equipment_id: uuid() });
    await player.send('update_target_level', { target_level: null, is_enabled: false });
    await reach(goal);
    if (player.active.current_level > player.active.initial_level) {
        await send('판매', 'sell_equipment', { equipment_id: player.active.instance_id });
    }

    // 보관과 교체: 자동 보관으로 두 칸을 채운다.
    const empty = player.state.storage.filter(item => !item).length;
    if (empty >= 2) {
        await send('목표', 'update_target_level', { target_level: 1, is_enabled: true });
        await enhance(({ result }) => result.auto_action?.type === 'stored');
        await player.send('update_target_level', { target_level: null, is_enabled: false });
        await reach(1);
        await send('보관', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: player.state.storage.indexOf(null) });
    }
    await reach(1);
    const item = player.state.storage.find(Boolean);
    if (item) {
        await send('교체', 'swap_equipment', { equipment_id: item.instance_id, slot_index: player.state.storage.findIndex(slot => slot?.instance_id === item.instance_id) });
    }
    const stored = player.state.storage.map((slot, index) => ({ slot, index })).filter(({ slot }) => slot);
    if (stored.length >= 1 && player.active.current_level > player.active.initial_level) {
        const { slot, index } = stored[0];
        await send('판매 후 보관', 'store_equipment', { equipment_id: player.active.instance_id, slot_index: index, sell_equipment_id: slot.instance_id });
    }
    const items = player.state.storage.filter(Boolean);
    if (items.length > 0) {
        await send('일괄 판매', 'sell_equipment_batch', { equipment_ids: items.map(slot => slot.instance_id) });
    }

    // 상점과 유물
    const slots = () => player.state.shop.slots.filter(slot => !slot.is_purchased);
    const price = slot => rules.relic(slot.relic_id).price;
    if (slots().length >= 2) {
        await send('잠금', 'toggle_shop_lock', product(player, slots()[0]));
        await send('잠금 이동', 'toggle_shop_lock', product(player, slots()[1]));
    }
    if (player.state.shop.free_refresh_remaining > 0 || player.currency.ether > 0) {
        await send('갱신', 'refresh_shop', { shop_version: player.state.shop.shop_version });
    }
    const target = slots().filter(slot => price(slot) <= player.currency.ether).sort((x, y) => price(x) - price(y))[0];
    if (target) {
        const spare = player.state.relics.length >= 5 ? player.state.relics[0] : null;
        await send(spare ? '교체 구매' : '구매', 'purchase_relic', { ...product(player, target), ...(spare && { replace_relic_slot: spare.slot_index }) });
    }
    if (player.state.relics.length > 0) {
        const from = player.state.relics[0].slot_index;
        await send('유물 이동', 'move_relic', { from_slot: from, to_slot: (from + 1) % 5 });
    }
    await send('확인', 'check_recovery', { action: null });
    return done.join(', ');
}

player = repeat(await Player.enter(loginId));
const execution = uuid();
await player.load('check', execution);
const entered = player.runId ? await player.load('resume', execution) : await player.start(execution);
check('회차에 들어가기', entered.success, entered.error_code ?? '');
const rules = await Rules.load(player);
const firstVersion = player.version;

if (mode === 'observe') {
    equal('거절 저장', await choose('declined'), 'declined');
    console.log(`거절 뒤: ${await act(rules, 15)}`);
    await player.startNew();
    console.log(`거절 뒤 새 회차: ${await act(rules, 8)}`);
}
if (mode === 'choice') {
    equal('옛 안내문으로 참여', await choose('accepted', '2026-12-22'), 'accepted');
    await reach(player.active.current_level + 2);
    equal('참여', await choose('accepted'), 'accepted');
    open();
    console.log(`참여: ${await act(rules, 22)}`);
    close();
    equal('철회', await choose('declined'), 'declined');
    equal('철회보다 늦게 도착한 참여는 반영하지 않는다', await choose('accepted', Notice, sequence - 1), 'declined');
    console.log(`철회 뒤: ${await act(rules, 5)}`);
    equal('재참여', await choose('accepted'), 'accepted');
    open();
    await reach(player.active.current_level + 5);
    close();
}
if (mode === 'run') {
    equal('참여', await choose('accepted'), 'accepted');
    open();
    // 참여한 뒤 시작·재개가 없었으므로 이 확인에서는 중단을 추정하지 않는다.
    let next = uuid();
    await player.load('check', next);
    await player.load('resume', next);
    await reach(player.active.current_level + 2);
    // 이번에는 재개한 뒤에 끊겼으므로 중단을 한 번만 추정한다.
    next = uuid();
    await player.load('check', next);
    await player.load('check', next);
    await player.load('resume', next);
    await player.load('sync', next);
    // 진행 중인 회차의 교체 → 새 회차 → 포기 → 다시 도전
    if (!process.argv.includes('keep')) {
        await player.start(next);
    }
    const deadline = Date.now() + 40000;
    while (player.state.enhance.preview.is_affordable && Date.now() < deadline) {
        await enhance(({ result }) => result.is_destroyed || Date.now() > deadline);
    }
    if (player.state.flow.status === 'recoverable') {
        const finished = await player.send('finish_run', {});
        check('포기', finished.success, finished.error_code ?? '');
        player.runId = null;
        const again = await player.start(next);
        check('결과 화면에서 다시 도전', again.success, again.error_code ?? '');
        await reach(2);
    } else {
        skip('포기와 다시 도전', `판정 ${player.state.flow.status}`);
    }
    close();
}
if (mode === 'play') {
    equal('참여', await choose('accepted'), 'accepted');
    open();
    const deadline = Date.now() + 50000;
    const seen = { 파괴: 0, 구매: 0, 교체: 0, 시너지: 0, 이동: 0 };
    while (Date.now() < deadline) {
        const last = await enhance(({ result }) => result.is_destroyed || player.active.current_level >= 35 || Date.now() > deadline, 80);
        seen.파괴 += Number(last?.result.is_destroyed ?? false);
        if (!last?.result.is_destroyed && player.active.current_level > player.active.initial_level) {
            await sellActive(player);
        }
        // 시너지가 켜지고 꺼지도록 살 수 있는 상품을 모두 산다. 칸이 차면 첫 유물과 바꾼다.
        for (const slot of player.state.shop.slots) {
            const { price } = rules.relic(slot.relic_id);
            if (!slot.is_purchased && price <= player.currency.ether) {
                const spare = player.state.relics.length >= 5 ? player.state.relics[0] : null;
                const bought = await player.send('purchase_relic', { ...product(player, slot), ...(spare && { replace_relic_slot: spare.slot_index }) });
                seen[spare ? '교체' : '구매'] += Number(bought.success);
                seen.시너지 += bought.success ? bought.result.synergy.activated.length + bought.result.synergy.deactivated.length : 0;
            }
        }
        if (player.currency.ether >= 3) {
            await player.send('refresh_shop', { shop_version: player.state.shop.shop_version });
        }
        if (player.state.relics.length >= 2) {
            seen.이동 += Number((await player.send('move_relic', { from_slot: player.state.relics[0].slot_index, to_slot: player.state.relics[1].slot_index })).success);
        }
    }
    close();
    console.log(`나온 행동: ${JSON.stringify(seen)}`);
}
if (mode === 'events') {
    const event = (type, fields = {}) => ({ event_id: uuid(), event_type: type, event_sequence: 1, occurred_at: new Date().toISOString(),
        run_id: null, elapsed_ms: null, active_ms: null, content_id: null, request_id: null, data: {}, ...fields });
    const wrap = (events, order = sequence) => ({ p_request_id: uuid(), p_run_id: null, p_session_id: player.sessionId, p_expected_version: null,
        p_payload: { participation_sequence: order, events } });
    const submit = async request => {
        const { body } = await rpc(player.token, 'submit_events', request);
        return body.success ? body.result.events.map(item => item.reason ?? item.status) : body.error_code;
    };
    const before = player.version;
    equal('거절 상태의 묶음 거절', [await choose('declined'), await submit(wrap([event('codex_open')]))], ['declined', 'ACCESS_DENIED']);
    equal('참여', await choose('accepted'), 'accepted');
    const ownRun = { run_id: player.runId, elapsed_ms: 1000, active_ms: 500 };
    const batch = wrap([event('shop_open', { ...ownRun, data: { ether: 1 } }), event('codex_open'), event('run_start'), event('enhance_blocked', { data: { reason: 'x', memo: 'y' } }),
        event('shop_open', { ...ownRun, run_id: uuid() }), event('screen_open', { content_id: 'a@b.c' })]);
    equal('묶음은 한 건씩 판정한다', await submit(batch), ['saved', 'saved', 'UNKNOWN_TYPE', 'UNKNOWN_FIELD', 'INVALID_RUN', 'INVALID_FIELD']);
    const twice = await Promise.all([submit(batch), submit(wrap(batch.p_payload.events))]);
    equal('같은 요청과 새 요청으로 다시 보내면 중복', twice.map(item => item.slice(0, 2)), [['duplicate', 'duplicate'], ['duplicate', 'duplicate']]);
    const fresh = event('codex_open');
    const race = await Promise.all([1, 2, 3].map(() => submit(wrap([fresh]))));
    equal('같은 이벤트를 동시에 보내면 하나만 저장', race.flat().sort(), ['duplicate', 'duplicate', 'saved']);
    const late = wrap([event('codex_open')]);
    equal('철회하고 재참여한 뒤 도착한 이전 묶음 거절', [await choose('declined'), await choose('accepted'), await submit(late)], ['declined', 'accepted', 'ACCESS_DENIED']);
    equal('빈 묶음과 31건 거절', [await submit(wrap([])), await submit(wrap(Array.from({ length: 31 }, () => event('codex_open'))))], ['INVALID_REQUEST', 'INVALID_REQUEST']);
    await player.load('sync', uuid());
    equal('저장 버전에 영향이 없다(sync 1회만 증가)', player.version, before + 1);
    console.log(`저장돼야 하는 클라이언트 이벤트 3건: ${[...batch.p_payload.events.slice(0, 2), fresh].map(item => item.event_id)}`);
    equal('마지막 철회', await choose('declined'), 'declined');
}
if (windows.length > 0) {
    equal('마지막 철회', await choose('declined'), 'declined');
    await reach(player.active.current_level + 1);
}

const synced = structuredClone(player.state);
await player.load('sync', uuid());
equal('기록을 남기며 진행한 상태가 저장된 상태와 같다', differences(player.state, synced).filter(key => key !== 'codex'), []);
equal('같은 ID의 재전송은 모두 최초 응답', resendErrors, []);
if (mode !== 'events') {
    reportLog(log);
}
console.log(`응답을 받지 못해 다시 보낸 요청 ${lost.length}건 ${JSON.stringify(lost.slice(0, 5))}`);
console.log(`WINDOW ${JSON.stringify({ login: loginId, from: firstVersion, to: player.version, windows })}`);
finish();
