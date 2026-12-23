// 저장 복구(save_recovery)와 상점 NEW 해제 저장(shop_seen)의 실제 서버 확인. 저장을 손상시키지 않고, 정상 저장이 손상으로 판정되지 않는지만 본다.
// 사용: 19-save.mjs <계정> <save|shop>. 복구 안내나 SAVE_FAILED가 한 번이라도 오면 finish()에서 실패로 센다.
import { Player, equal, finish, rpc, same, skip, uuid } from './lib.mjs';
import { enhanceUntil, newLog, reportLog } from './model.mjs';
import { compareSaved, product, relogin } from './relics.mjs';

const [loginId, part] = process.argv.slice(2);
const Deadline = Date.now() + 80000;
const log = newLog();
let player = await Player.enter(loginId);
const execution = uuid();
await player.startNew(execution);
await player.send('update_target_level', { target_level: null, is_enabled: false });
const startedAt = Date.now();
const time = () => ({ elapsed_ms: Date.now() - startedAt, active_ms: Math.floor((Date.now() - startedAt) / 2) });
const reach = level => enhanceUntil(player, () => player.active.current_level >= level || !player.state.enhance.preview.is_affordable || Date.now() > Deadline, { log, limit: 150 });
const saving = (payload, fields) => player.request(payload, { p_expected_version: null, ...fields });
const save = (payload, fields, sender = player) => sender.raw('update_play_state', saving(payload, fields));
const sync = () => player.load('sync', execution);

if (part === 'save') {
    // 행동을 섞을 때마다 불러와 화면과 저장이 같은지 본다.
    const wrong = [];
    const verify = async (label, response) => {
        const shown = structuredClone(player.state);
        const loaded = await sync();
        const changed = compareSaved(player.state, shown);
        if (response.error_code || loaded.error_code || loaded.message || changed.length > 0) {
            wrong.push([label, response.error_code, loaded.error_code, changed]);
        }
    };
    let rounds = 0;
    while (rounds < 6 && Date.now() < Deadline - 35000) {
        await reach(rounds % 2 ? 6 : 3);
        await verify('시간 저장', await save({ play_time: time() }));
        const empty = player.state.storage.indexOf(null);
        const stored = player.state.storage.findIndex(Boolean);
        await verify('보관', empty < 0 ? await player.send('sell_equipment_batch', { equipment_ids: player.state.storage.map(item => item.instance_id) })
            : await player.send('store_equipment', { equipment_id: player.active.instance_id, slot_index: empty }));
        await reach(1);
        if (stored >= 0 && player.state.storage[stored]) {
            await verify('교체', await player.send('swap_equipment', { equipment_id: player.state.storage[stored].instance_id, slot_index: stored }));
        }
        const slot = player.state.shop.slots.find(item => !item.is_purchased);
        await verify('잠금', await player.send('toggle_shop_lock', product(player, slot)));
        await reach(1);
        await verify('판매', await player.send('sell_equipment', { equipment_id: player.active.instance_id }));
        rounds += 1;
    }
    equal(`행동 ${rounds}바퀴: 저장할 때마다 불러와도 그대로`, wrong, []);

    // 강화, 시간 저장, 불러오기가 겹쳐도 모두 정상으로 처리한다.
    const before = player.version;
    const burst = await Promise.all([player.raw('enhance_equipment', player.request(player.enhancePayload())), save({ play_time: time() }), save({ play_time: time(), suspend: true }),
        ...Array.from({ length: 3 }, () => player.raw('load_game', { ...player.request({ mode: 'sync', execution_id: execution }), p_run_id: null, p_expected_version: null }))]);
    equal('시간 저장과 불러오기는 강화와 겹쳐도 성공', burst.slice(1).map(item => item.error_code), [null, null, null, null, null]);
    equal('강화는 성공하거나 버전 충돌', [null, 'VERSION_CONFLICT'].includes(burst[0].error_code), true);
    await sync();
    equal('저장 버전은 성공한 거래만큼 오른다', player.version - before, 4 + Number(burst[0].success));

    // 같은 불러오기를 다시 보내면 같은 응답이고 저장은 한 번만 바뀐다.
    const request = { ...player.request({ mode: 'resume', execution_id: execution }), p_run_id: null, p_expected_version: null };
    const answers = await Promise.all(Array.from({ length: 4 }, () => player.raw('load_game', request)));
    equal('이어하기를 동시에 4번 보내도 같은 응답', [answers[0].error_code, answers[0].message, answers.every(item => same(item, answers[0]))], [null, null, true]);
    player.apply(answers[0]);
    const saved = structuredClone(player.state);
    const version = player.version;
    const old = player;
    const { next, resumed } = await relogin(loginId);
    player = next;
    equal('재로그인: 복구 안내 없이 같은 저장', [resumed.message, 'save_recovered' in resumed.result, player.version, compareSaved(player.state, saved)], [null, false, version + 1, []]);
    equal('이전 세션의 저장과 불러오기 거절', [(await old.raw('update_play_state', old.request({ play_time: time() }, { p_expected_version: null }))).error_code, (await old.load('sync', execution)).error_code],
        ['SESSION_REPLACED', 'SESSION_REPLACED']);

    // 이번에 더한 내부 함수와 초기화의 거절. 초기화는 확인 값이 틀린 요청만 보낸다.
    const inner = { _save_hash: { g: null }, _save_valid: { g: null }, _save_restore: { g: null }, _save_failure: { req: null, ver: null, reason: null },
        _play_save_shop: { p_user: player.id, p_run_id: player.runId, p_shop: {} } };
    const direct = await Promise.all([player.token, undefined].flatMap(token => Object.entries(inner).map(([name, body]) => rpc(token, name, body))));
    equal('내부 함수 직접 호출은 모두 거절', direct.filter(item => item.body?.code !== '42501').map(item => [item.status, item.body?.code]), []);
    const resets = await Promise.all([{}, { confirm: false }, { confirm: 'true' }].map(payload => player.raw('reset_game_data', player.request(payload))));
    const anonymous = await rpc(undefined, 'reset_game_data', player.request({}));
    equal('확인 값이 틀린 초기화와 비로그인 초기화 거절', [...resets.map(item => item.error_code), anonymous.body.code], ['INVALID_REQUEST', 'INVALID_REQUEST', 'INVALID_REQUEST', '42501']);
    const kept = structuredClone(player.state);
    await sync();
    equal('거절한 뒤 저장은 그대로', compareSaved(player.state, kept), []);
}

if (part === 'shop') {
    const shop = () => player.state.shop;
    const seen = (version, extra) => save({ shop: { seen_version: version }, ...extra });
    // +15를 넘겨 팔면 상점이 자동으로 바뀐다. 골드가 떨어지면 새 회차로 다시 한다.
    const ready = async () => {
        while (player.active.current_level < 15 && Date.now() < Deadline) {
            await reach(15);
            if (player.active.current_level < 15) {
                await player.startNew(execution);
            }
        }
        return player.active.current_level >= 15;
    };
    const sale = () => player.send('sell_equipment', { equipment_id: player.active.instance_id });
    equal('새 회차의 상점은 NEW가 아니다', shop().has_new, false);
    if (await ready()) {
        await sale();
        equal('자동 갱신 뒤 NEW', shop().has_new, true);
        const current = shop().shop_version;
        const bad = await Promise.all([{}, [], 'x', { seen_version: 'x' }, { seen_version: String(current) }, { seen_version: 1.5 }, { seen_version: -1 }, { seen_version: null }].map(value => save({ shop: value })));
        equal('잘못된 값 8개 거절', bad.map(item => item.error_code), Array(8).fill('INVALID_REQUEST'));
        equal('이전 회차 거절', (await save({ shop: { seen_version: current } }, { p_run_id: uuid() })).error_code, 'INVALID_GAME_STATE');
        const saved = time();
        equal('다른 상품 버전은 오류 없이 무시', [(await seen(current - 1, { play_time: saved })).error_code, (await seen(current + 1)).error_code], [null, null]);
        const loaded = await sync();
        equal('NEW는 남고 함께 보낸 시간은 저장된다', [shop().has_new, loaded.result.run.elapsed_ms], [true, saved.elapsed_ms]);

        // 확인: 다시 켜도 꺼져 있고 다른 값은 그대로다.
        const before = structuredClone(player.state);
        const request = saving({ shop: { seen_version: current } });
        const answers = await Promise.all(Array.from({ length: 4 }, () => player.raw('update_play_state', request)));
        equal('같은 확인을 동시에 4번 보내도 성공하고 버전은 그대로', answers.map(item => [item.error_code, item.save_version]), Array(4).fill([null, player.version]));
        const old = player;
        player = (await relogin(loginId)).next;
        equal('SHP-TC-22: 확인하고 다시 켜면 NEW가 꺼져 있다', shop().has_new, false);
        equal('NEW 외에는 그대로', compareSaved(player.state, { ...before, shop: { ...before.shop, has_new: false } }), []);
        await player.load('resume', execution);

        // 다음 자동 갱신: 다시 켜지고, 옛 확인은 새 상품을 끄지 못한다. 확인과 판매가 동시에 와도 같다.
        for (const label of ['차례로', '동시에']) {
            if (!await ready()) {
                skip(`자동 갱신과 옛 확인 ${label}`, '+15에 닿지 못했다');
                continue;
            }
            const last = shop().shop_version;
            const parallel = label === '동시에';
            const results = parallel ? await Promise.all([sale(), seen(last)]) : [await sale(), await seen(last)];
            await sync();
            equal(`자동 갱신과 옛 확인 ${label}: 새 상품의 NEW는 남는다`, [results.map(item => item.error_code), shop().shop_version, shop().has_new], [[null, null], last + 1, true]);
        }
        equal('이전 세션의 확인 거절', (await old.raw('update_play_state', old.request({ shop: { seen_version: shop().shop_version } }, { p_expected_version: null }))).error_code, 'SESSION_REPLACED');
        await sync();
        equal('거절된 확인은 NEW를 끄지 않는다', shop().has_new, true);

        // 확인과 다른 거래가 동시에 와도 둘 다 남는다.
        const open = shop().slots.find(slot => !slot.is_purchased && !slot.is_locked);
        const both = await Promise.all([player.send('toggle_shop_lock', product(player, open)), seen(shop().shop_version)]);
        await sync();
        equal('잠금과 확인을 동시에: 둘 다 남는다', [both.map(item => item.error_code), shop().slots[open.slot_index].is_locked, shop().has_new], [[null, null], true, false]);
        const oldRun = player.runId;
        const oldVersion = shop().shop_version;
        await player.startNew(execution);
        equal('새 회차에 온 이전 회차의 확인 거절', (await save({ shop: { seen_version: oldVersion } }, { p_run_id: oldRun })).error_code, 'INVALID_GAME_STATE');
    } else {
        skip('상점 NEW 확인', '제한 시간 안에 +15에 닿지 못했다');
    }
}
reportLog(log);
finish();
