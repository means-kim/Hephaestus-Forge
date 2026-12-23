// 보관함 내부 이동(move_storage_slot): 이동, 교환, 거절, 재전송, 동시 요청, 다른 계정
// 사용: 21-storage-move.mjs <계정> <다른 계정>. 두 계정의 세션을 바꾼다. 첫 계정은 새 회차로 시작한다.
import { Player, equal, finish, rpc, same, uuid } from './lib.mjs';
import { enhanceUntil, newLog, reportLog } from './model.mjs';
import { compareSaved, loseResponse, relogin } from './relics.mjs';

const [loginId, otherId] = process.argv.slice(2);
const Deadline = Date.now() + 80000;
const Name = 'move_storage_slot';
const log = newLog();
let player = await Player.enter(loginId);
const execution = uuid();
await player.startNew(execution);
await player.send('update_target_level', { target_level: null, is_enabled: false });
const reach = level => enhanceUntil(player, () => player.active.current_level >= level || !player.state.enhance.preview.is_affordable || Date.now() > Deadline, { log, limit: 60 });
const at = slot => player.state.storage[slot]?.instance_id ?? null;
const ids = () => player.state.storage.map(item => item?.instance_id ?? null);
const moving = (from, to) => ({ from_slot: from, to_slot: to, source_equipment_id: at(from), target_equipment_id: at(to) });
const sync = () => player.load('sync', execution);
// 칸 번호를 뺀 장비 값. 이동해도 바뀌면 안 된다.
const contents = () => player.state.storage.filter(Boolean).map(({ slot_index, ...item }) => item).sort((x, y) => x.instance_id.localeCompare(y.instance_id));
const others = state => ({ ...state, storage: null });

// 0, 1, 2번 칸을 서로 다른 단계로 채우고 콤보를 쌓는다.
for (const slot of [0, 1, 2]) {
    await reach(slot + 1);
    await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: slot });
}
await enhanceUntil(player, () => player.state.enhance.combo >= 2 || Date.now() > Deadline, { log, limit: 60 });
equal('준비: 칸 세 개와 콤보', [ids().map(Boolean), player.state.enhance.combo >= 2], [[true, true, true, false, false], true]);

// 이동과 교환: 위치만 바뀌고 버전은 하나 오른다.
for (const [label, from, to] of [['빈칸으로 이동', 0, 4], ['장비가 있는 칸과 교환', 4, 1], ['반대로 다시 교환', 4, 1]]) {
    const before = structuredClone(player.state);
    const version = player.version;
    const [items, order] = [contents(), ids()];
    const moved = order[from];
    [order[from], order[to]] = [order[to], order[from]];
    const response = await player.send(Name, moving(from, to));
    equal(`${label}: 응답`, [response.error_code, response.result, response.save_version], [null, { action: 'move', slot_index: to, is_combo_reset: false, stored_equipment_id: moved }, version + 1]);
    equal(`${label}: 두 칸만 바뀌고 장비 값은 그대로`, [ids(), same(contents(), items)], [order, true]);
    const shown = structuredClone(player.state);
    await sync();
    equal(`${label}: 저장과 화면이 같고 콤보·재화·활성 장비 등은 그대로`, [compareSaved(player.state, shown), compareSaved(others(player.state), others(before))], [[], []]);
}

// 거절: 칸은 1번(장비), 2번(장비), 4번(장비), 0번과 3번(빈칸)
{
    const saved = structuredClone(player.state);
    const version = player.version;
    const good = moving(1, 0);
    const { target_equipment_id, ...missing } = good;
    const cases = {
        INVALID_REQUEST: [{ ...good, to_slot: 1 }, { ...good, from_slot: -1 }, { ...good, to_slot: 5 }, { ...good, to_slot: 1.5 }, { ...good, from_slot: '1' }, { ...good, to_slot: null }, missing,
            { ...good, source_equipment_id: 'x' }, { ...good, source_equipment_id: null }, { ...good, extra: 1 }, [], {}],
        INVALID_EQUIPMENT: [{ ...good, from_slot: 3 }, { ...good, source_equipment_id: at(2) }, { ...good, source_equipment_id: player.active.instance_id }, { ...good, to_slot: 2 },
            { ...good, target_equipment_id: at(2) }, { ...good, source_equipment_id: uuid() }]
    };
    for (const [code, payloads] of Object.entries(cases)) {
        const answers = await Promise.all(payloads.map((payload, i) => new Promise(resolve => setTimeout(resolve, i * 30)).then(() => player.raw(Name, player.request(payload)))));
        equal(`${code} ${payloads.length}건`, answers.map(item => item.error_code), payloads.map(() => code));
    }
    const fields = await Promise.all([{ p_run_id: uuid() }, { p_run_id: null }, { p_expected_version: version - 1 }, { p_expected_version: version + 1 }, { p_expected_version: null }].map(extra => player.raw(Name, player.request(good, extra))));
    equal('다른 회차, 회차 없음, 낡은·앞선·빈 버전', fields.map(item => item.error_code), ['INVALID_GAME_STATE', 'INVALID_REQUEST', 'VERSION_CONFLICT', 'VERSION_CONFLICT', 'INVALID_REQUEST']);
    await sync();
    equal('거절 뒤 그대로(sync 1회만 증가)', [compareSaved(player.state, saved), player.version], [[], version + 1]);
}

// 재전송과 동시 요청
{
    const request = player.request(moving(1, 0));
    const version = player.version;
    const answers = await Promise.all(Array.from({ length: 5 }, () => player.raw(Name, request)));
    equal('같은 이동을 동시에 5번: 같은 응답 하나', [answers[0].error_code, answers[0].save_version, answers.every(item => same(item, answers[0]))], [null, version + 1, true]);
    player.apply(answers[0]);
    const conflict = await player.raw(Name, { ...request, p_payload: { ...request.p_payload, to_slot: 3 } });
    equal('같은 ID에 다른 칸', conflict.error_code, 'REQUEST_CONFLICT');
    await player.send(Name, moving(0, 3));
    const shown = structuredClone(player.state);
    equal('다시 옮긴 뒤 앞의 이동을 재전송해도 최초 응답', same(await player.raw(Name, request), answers[0]), true);
    await sync();
    equal('재전송으로 장비가 되돌아가지 않는다', compareSaved(player.state, shown), []);
}
async function clash(label, actions) {
    const known = [player.active.instance_id, ...ids().filter(Boolean)];
    const version = player.version;
    const answers = await Promise.all(actions.map(([name, payload]) => player.raw(name, player.request(payload))));
    const winner = answers.findIndex(item => item.success);
    if (winner >= 0) {
        player.apply(answers[winner]);
    }
    const shown = structuredClone(player.state);
    await sync();
    const now = [player.active.instance_id, ...ids().filter(Boolean)];
    equal(`동시 요청은 하나만: ${label}`, [answers.map(item => item.error_code ?? '성공').sort(), player.version, compareSaved(player.state, shown), new Set(now).size === now.length],
        [[...Array(actions.length - 1).fill('VERSION_CONFLICT'), '성공'], version + 2, [], true]);
    console.log(`  처리된 요청: ${actions[winner]?.[0]}, 장비 ${known.length} → ${now.length}`);
}
const filled = () => ids().map((id, slot) => (id ? slot : -1)).filter(slot => slot >= 0);
const empty = () => ids().map((id, slot) => (id ? -1 : slot)).filter(slot => slot >= 0);
// 이동, 교환에 쓸 장비 두 개와 빈칸 두 개를 맞추고, 활성 장비를 보관할 수 있게 강화한다.
async function prepare() {
    while (filled().length < 2) {
        await reach(1);
        await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: empty()[0] });
    }
    await reach(1);
}
// 먼저 도착한 요청이 이기기 쉬우므로, 상대 행동을 먼저 보내는 바퀴도 돈다.
for (const [round, order] of [['이동 먼저', list => list], ['상대 먼저', list => list.reverse()]]) {
    const contest = async (label, build) => {
        await prepare();
        await clash(`${label} (${round})`, order(build(filled()[0], empty()[0])));
    };
    await contest('같은 장비를 두 빈칸으로, 다른 장비와 교환', (from, to) => [[Name, moving(from, to)], [Name, moving(from, empty()[1])], [Name, moving(from, filled()[1])]]);
    await contest('이동과 강화', (from, to) => [[Name, moving(from, to)], ['enhance_equipment', player.enhancePayload()]]);
    await contest('이동과 같은 빈칸에 보관', (from, to) => [[Name, moving(from, to)], ['store_equipment', { equipment_id: player.active.instance_id, slot_index: to }]]);
    await contest('이동과 같은 장비의 교체', (from, to) => [[Name, moving(from, to)], ['swap_equipment', { equipment_id: at(from), slot_index: from }]]);
    await contest('이동과 같은 장비의 일괄 판매', (from, to) => [[Name, moving(from, to)], ['sell_equipment_batch', { equipment_ids: [at(from)] }]]);
}
await prepare();

// 옮긴 뒤에는 새 칸으로만 다룰 수 있다.
const [from, to] = [filled()[0], empty()[0]];
await player.send(Name, moving(from, to));
await reach(1);
const wrong = await player.raw('swap_equipment', player.request({ equipment_id: at(to), slot_index: from }));
const target = at(to);
const swapped = await player.send('swap_equipment', { equipment_id: target, slot_index: to });
equal('옮긴 장비의 교체: 옛 칸은 거절, 새 칸은 성공', [wrong.error_code, swapped.error_code, player.active.instance_id], ['INVALID_EQUIPMENT', null, target]);

// 응답을 잃고 꺼진 경우와 재로그인
player = await loseResponse(player, loginId, '보관함 이동', Name, moving(filled()[0], empty()[0]));
const saved = structuredClone(player.state);
const old = player;
player = (await relogin(loginId)).next;
equal('재로그인해도 위치가 그대로다', compareSaved(player.state, saved), []);
equal('이전 세션의 이동 거절', (await old.raw(Name, old.request(moving(filled()[0], empty()[0])))).error_code, 'SESSION_REPLACED');

// 다른 계정, 비로그인, 내부 함수
const other = await Player.enter(otherId);
await other.load('check', uuid());
const good = moving(filled()[0], empty()[0]);
const foreign = await Promise.all([other.raw(Name, other.request(good, { p_run_id: player.runId, p_expected_version: player.version })), other.raw(Name, other.request(good, { p_session_id: player.sessionId })), other.raw(Name, other.request(good))]);
equal('다른 계정: 남의 회차, 남의 세션, 자기 회차에 남의 장비', foreign.map(item => item.error_code), ['INVALID_GAME_STATE', 'INVALID_REQUEST', 'INVALID_EQUIPMENT']);
const denied = await Promise.all([rpc(undefined, Name, player.request(good)), ...[player.token, undefined].flatMap(token => [
    rpc(token, '_handle_move_storage_slot', { p_player_id: player.id, p_run_id: player.runId, p_payload: good }),
    rpc(token, '_storage_move_slot', { p_user: player.id, p_from: good.from_slot, p_to: good.to_slot, p_source: good.source_equipment_id, p_target: null })])]);
equal('비로그인 호출과 내부 함수 직접 호출 거절', denied.map(item => item.body?.code), Array(5).fill('42501'));
await sync();
equal('거절된 뒤 위치가 그대로다', compareSaved(player.state, saved), []);
const previous = player.runId;
await player.startNew(execution);
equal('끝난 회차의 늦은 이동 거절', (await player.raw(Name, player.request(good, { p_run_id: previous }))).error_code, 'INVALID_GAME_STATE');
reportLog(log);
finish();
