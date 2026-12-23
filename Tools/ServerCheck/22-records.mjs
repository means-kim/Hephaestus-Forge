// 분석 기록의 빈 부분(순서 9 다음): 목표 자동 보관·자동 판매, 만석, 플레이 시간, 파괴 복구, 부족·회생·포기, 다른 계정의 위조
// 사용: 22-records.mjs <계정> trade | long | effects | forge <다른 계정>. effects는 필요한 유물을 모을 때까지 다시 실행한다. WINDOW는 22-records.sql에 넣어 비교한다.
import { Player, equal, finish, http, rpc, same, skip, uuid } from './lib.mjs';
import { Rules, enhanceUntil, newLog, reportLog } from './model.mjs';
import { collect, product, sellActive } from './relics.mjs';

const [loginId, part, otherId] = process.argv.slice(2);
const Deadline = Date.now() + 60000;
const Notice = '2026-12-23';
const log = newLog();
const player = await Player.enter(loginId);
let sequence = 0;
const choose = async (target, status) => (await rpc(target.token, 'update_analytics_participation', { p_request_id: uuid(), p_run_id: null, p_session_id: target.sessionId,
    p_expected_version: null, p_payload: { status, notice_version: Notice, sequence: sequence += 1 } })).body.result?.participation_status;

// 보낸 거래를 모아 두었다가 마지막에 일부를 다시 보낸다. 다시 보낸 요청으로 기록이 늘면 안 된다.
const sent = [];
const raw = player.raw.bind(player);
player.raw = async (name, request) => {
    const response = await raw(name, request);
    if (request.p_request_id && !['load_game', 'update_play_state'].includes(name)) {
        sent.push([name, request, response]);
    }
    return response;
};
async function resend() {
    const picks = sent.filter((_, i) => i % Math.ceil(sent.length / 30) === 0);
    const changed = [];
    for (let i = 0; i < picks.length; i += 5) {
        const answers = await Promise.all(picks.slice(i, i + 5).map(([name, request]) => raw(name, request)));
        answers.forEach((answer, k) => same(answer, picks[i + k][2]) || changed.push(picks[i + k][0]));
    }
    equal(`앞의 거래 ${picks.length}건을 다시 보내도 최초 응답`, changed, []);
}

// 회차 시간을 저장한다. 그 뒤의 기록에는 이 값이 있어야 한다.
const times = [];
let startedAt = Date.now();
async function saveTime() {
    const elapsed = Date.now() - startedAt;
    const time = { elapsed_ms: elapsed, active_ms: Math.floor(elapsed / 2) };
    const response = await player.raw('update_play_state', player.request({ play_time: time }, { p_expected_version: null }));
    times.push([player.runId, player.version, response.success ? time.elapsed_ms : null, time.active_ms]);
}
async function begin() {
    const response = await player.startNew();
    startedAt = Date.now();
    return response;
}
const canPay = () => player.state.enhance.preview.is_affordable && Date.now() < Deadline;
const enhance = async (until, limit = 100) => {
    await saveTime();
    return enhanceUntil(player, response => until(response) || !canPay(), { log, limit });
};
const reach = level => enhance(() => player.active.current_level >= level);
const seen = {};
const count = (name, amount = 1) => seen[name] = (seen[name] ?? 0) + Number(amount);
const send = async (name, payload) => {
    const response = await player.send(name, payload);
    count(response.success ? name : `${name}(${response.error_code})`);
    return response;
};

async function shopping(rules) {
    for (const slot of player.state.shop.slots) {
        const { price } = rules.relic(slot.relic_id);
        if (!slot.is_purchased && price <= player.currency.ether) {
            const spare = player.state.relics.length >= 5 ? player.state.relics[0] : null;
            await send('purchase_relic', { ...product(player, slot), ...(spare && { replace_relic_slot: spare.slot_index }) });
        }
    }
}

if (part === 'trade' || part === 'long') {
    await player.load('check', uuid());
    const from = player.version;
    equal('참여', await choose(player, 'accepted'), 'accepted');
    await begin();
    const rules = await Rules.load(player);
    if (part === 'trade') {
        // 목표 자동 보관으로 다섯 칸을 채우고, 만석이 되면 목표에 닿은 장비가 팔린다.
        await send('update_target_level', { target_level: 2, is_enabled: true });
        await enhance(({ result }) => {
            count(`자동 ${result.auto_action?.type ?? '없음'}`);
            return player.state.storage.every(Boolean);
        });
        await send('update_target_level', { target_level: 16, is_enabled: true });
        await enhance(({ result }) => {
            count(`자동 ${result.auto_action?.type ?? '없음'}`);
            return result.auto_action?.type === 'sold';
        });
        await send('update_target_level', { target_level: null, is_enabled: false });
        await shopping(rules);
        // 보관함: 일괄 판매, 내부 이동, 교체, 판매 후 보관
        const slot = index => player.state.storage[index]?.instance_id ?? null;
        await saveTime();
        await send('sell_equipment_batch', { equipment_ids: [slot(0), slot(2), slot(4)] });
        await send('move_storage_slot', { from_slot: 1, to_slot: 0, source_equipment_id: slot(1), target_equipment_id: null });
        await reach(1);
        await send('swap_equipment', { equipment_id: slot(0), slot_index: 0 });
        await reach(3);
        await send('store_equipment', { equipment_id: player.active.instance_id, slot_index: 3, sell_equipment_id: slot(3) });
        // 상점: 잠금 이동, 해제, 갱신
        const slots = () => player.state.shop.slots.filter(item => !item.is_purchased);
        for (const index of [0, 1, 1]) {
            await saveTime();
            await send('toggle_shop_lock', product(player, slots()[Math.min(index, slots().length - 1)]));
        }
        while (Date.now() < Deadline - 5000 && canPay()) {
            await reach(18);
            await sellActive(player);
            await shopping(rules);
            if (player.currency.ether > 0) {
                await send('refresh_shop', { shop_version: player.state.shop.shop_version });
            }
            if (player.state.relics.length >= 1) {
                const at = player.state.relics[0].slot_index;
                await send('move_relic', { from_slot: at, to_slot: (at + 1) % 5 });
            }
        }
    } else {
        // 부서질 때까지 강화하고, 부서지면 같은 단계까지 다시 올려 복구 기록을 끝낸다. 골드가 바닥나면 안내를 따르거나 포기한다.
        while (Date.now() < Deadline - 3000) {
            const last = await enhance(({ result }) => result.is_destroyed || player.active.current_level >= 32);
            count('파괴', last?.result.is_destroyed ?? 0);
            if (player.state.flow.status === 'recoverable') {
                count('회생 안내');
                const { type, ...action } = player.state.flow.first_action;
                if (seen.회생 || !['store_equipment', 'sell_equipment'].includes(type)) {
                    break;
                }
                await send(type, { ...action, equipment_id: action.equipment_id ?? player.active.instance_id });
                count('회생');
                for (const item of [player.state.flow.first_action].filter(next => next?.type === 'sell_equipment')) {
                    await send('sell_equipment', { equipment_id: item.equipment_id ?? player.active.instance_id });
                }
            } else if (player.active.current_level >= 32) {
                await sellActive(player);
                await shopping(rules);
            }
        }
        if (player.state.flow.status === 'recoverable') {
            await saveTime();
            await send('finish_run', {});
            player.runId = null;
            await player.start(uuid());
            startedAt = Date.now();
            await reach(2);
        } else {
            skip('포기', `판정 ${player.state.flow.status}`);
        }
    }
    await resend();
    const to = player.version;
    equal('철회', await choose(player, 'declined'), 'declined');
    reportLog(log);
    console.log(`행동 ${JSON.stringify(seen)}`);
    console.log(`WINDOW ${JSON.stringify({ login: loginId, from, to, times })}`);
}

if (part === 'effects') {
    // 유물을 모으는 동안은 참여하지 않는다. 다 모이면 참여하고 충전, 적립, 시너지 효과의 지급과 사용을 남긴다.
    const execution = uuid();
    await player.load('check', execution);
    await (player.runId ? player.load('resume', execution) : player.start(execution));
    await player.send('update_target_level', { target_level: null, is_enabled: false });
    const rules = await Rules.load(player);
    const missing = await collect(player, ['R05', 'R07', 'R16', 'R12', 'R18'], { rules, log, deadline: Date.now() + 45000 });
    if (missing.length > 0) {
        skip('유물 효과의 기록', `아직 ${missing}이 없다. 다시 실행하면 이어서 모은다`);
    } else {
        const from = player.version;
        equal('참여', await choose(player, 'accepted'), 'accepted');
        const until = Date.now() + 40000;
        while (Date.now() < until && player.state.enhance.preview.is_affordable) {
            const last = await enhanceUntil(player, ({ result }) => {
                result.synergy_changes.granted.forEach(item => count(`지급 ${item.effect_id}`));
                result.synergy_changes.consumed.forEach(id => count(`사용 ${id}`));
                result.relic_changes.events.forEach(item => count(`${item.relic_id} ${item.type}`));
                return result.is_destroyed || player.active.current_level >= 35 || Date.now() > until || !player.state.enhance.preview.is_affordable;
            }, { log, limit: 150 });
            if (!last?.result.is_destroyed && player.active.current_level > player.active.initial_level) {
                await sellActive(player);
            }
        }
        await resend();
        const to = player.version;
        equal('철회', await choose(player, 'declined'), 'declined');
        console.log(`행동 ${JSON.stringify(seen)}`);
        console.log(`WINDOW ${JSON.stringify({ login: loginId, from, to, times })}`);
    }
    reportLog(log);
}

if (part === 'forge') {
    // 다른 계정이 참여한 상태에서 주인의 회차, 세션, 이벤트 ID, 서버 판정으로 기록을 만들려고 한다.
    const other = await Player.enter(otherId);
    await player.load('check', uuid());
    await other.load('check', uuid());
    equal('두 계정 참여', [await choose(player, 'accepted'), await choose(other, 'accepted')], ['accepted', 'accepted']);
    const mine = sequence - 1;
    const event = (type, fields = {}) => ({ event_id: uuid(), event_type: type, event_sequence: 1, occurred_at: new Date().toISOString(),
        run_id: null, elapsed_ms: null, active_ms: null, content_id: null, request_id: null, data: {}, ...fields });
    const submit = async (target, events, order, fields) => {
        const { body } = await rpc(target.token, 'submit_events', { p_request_id: uuid(), p_run_id: null, p_session_id: target.sessionId, p_expected_version: null,
            p_payload: { participation_sequence: order, events }, ...fields });
        return body.success ? body.result.events.map(item => item.reason ?? item.status) : body.error_code;
    };
    const own = event('codex_open');
    equal('주인의 이벤트', await submit(player, [own], mine), ['saved']);
    const inRun = { run_id: player.runId, elapsed_ms: 1, active_ms: 1 };
    equal('남의 회차', await submit(other, [event('shop_open', inRun), event('screen_open', { ...inRun, content_id: 'x' })], sequence), ['INVALID_RUN', 'INVALID_RUN']);
    equal('남의 세션', await submit(other, [event('codex_open')], sequence, { p_session_id: player.sessionId }), 'INVALID_REQUEST');
    const copied = await submit(other, [{ ...own, event_type: 'inventory_open' }], sequence);
    equal('이미 있는 이벤트 ID로는 새로 저장하거나 덮지 못한다', copied, ['duplicate']);
    const forged = ['analytics_player_id', 'player_id', 'is_test', 'event_source', 'created_at', 'log_id'].map(key => event('codex_open', { [key]: player.id }));
    equal('소유자·출처·테스트 여부를 적으면 거절', await submit(other, forged, sequence), forged.map(() => 'UNKNOWN_FIELD'));
    // 서버만 남기는 종류. ADR의 서버 이벤트와 원본 표의 행 종류
    const server = ['run_start', 'run_resume', 'run_suspend', 'run_interrupted', 'run_abandon', 'run_game_over', 'run_clear', 'run_end', 'run_restarted', 'enhance_equipment', 'enhance_final',
        'equipment_evolved', 'milestone_reached', 'target_reached', 'target_set', 'equipment_store', 'target_auto_store', 'equipment_swap', 'equipment_batch_sell', 'inventory_full', 'sale',
        'relic_purchase', 'relic_remove', 'relic_trigger', 'shop_generated', 'shop_refresh', 'synergy_activated', 'buff_acquired', 'codex_registered', 'permanent_bonus_updated'];
    equal(`서버 판정 ${server.length}종 거절`, await submit(other, server.map(type => event(type)), sequence), server.map(() => 'UNKNOWN_TYPE'));
    const secret = [event('codex_content_viewed', { content_id: `${loginId}@hephaestus.invalid` }), event('codex_content_viewed', { content_id: player.id }), event('input_blocked', { data: { reason: '문장은 받지 않는다' } }),
        event('game_error', { data: { error_system: 'net', error_type: 'x', error_message: 'secret' } }), event('game_error', { data: { error_system: 'net', error_type: 'x'.repeat(33) } })];
    equal('이메일, UUID, 문장, 오류 문구는 받지 않는다', await submit(other, secret, sequence), ['INVALID_FIELD', 'INVALID_FIELD', 'INVALID_FIELD', 'UNKNOWN_FIELD', 'INVALID_FIELD']);

    // 원본 표를 직접 읽거나 쓴다. 권한이 열려 있어도 바뀌는 행이 없게 없는 ID만 가리킨다.
    const tables = ['game_events', 'enhancement_logs', 'sale_logs', 'currency_logs', 'destruction_logs', 'network_logs', 'error_logs'];
    const results = [];
    for (const table of tables) {
        const path = `/rest/v1/${table}`;
        const row = `${path}?event_id=eq.${uuid()}`;
        const answers = await Promise.all([other.token, undefined].flatMap(token => [http('GET', `${path}?select=event_id&limit=1`, { token }), http('POST', path, { token, body: {} }),
            http('PATCH', row, { token, body: { is_test: true } }), http('DELETE', row, { token })]));
        results.push(...answers.filter(item => item.body?.code !== '42501').map(item => [table, item.status, item.body?.code]));
    }
    equal(`원본 표 ${tables.length}개의 조회·추가·수정·삭제를 로그인·비로그인 모두 거절`, results, []);
    equal('두 계정 철회', [await choose(player, 'declined'), await choose(other, 'declined')], ['declined', 'declined']);
    console.log(`FORGE ${JSON.stringify({ owner: loginId, other: otherId, saved: own.event_id, rejected: [...forged, ...secret].map(item => item.event_id) })}`);
}
finish();
