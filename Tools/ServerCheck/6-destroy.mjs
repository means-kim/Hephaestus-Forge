// 순서 1의 파괴: 파괴 → 새 장비와 버프 → 같은 실행의 이어하기 → 새 실행의 이어하기 (CoreTestC)
// 자연스러운 강화로만 파괴를 기다린다. 제한 시간 안에 파괴되지 않으면 미확인으로 남긴다.
import { Player, check, differences, equal, finish, skip, uuid } from './lib.mjs';
import { enhanceUntil, newLog, reportLog } from './model.mjs';

const Deadline = Date.now() + 45000;
const execution = uuid();
const player = await Player.enter('CoreTestC');
await player.load('check', execution);
const entered = player.runId ? await player.load('resume', execution) : await player.start(execution);
check('회차에 들어가기', entered.success, entered.error_code ?? '');
await player.send('update_target_level', { target_level: null, is_enabled: false });
const statistics = async () => (await player.initialize()).result.statistics;
const before = await statistics();
const log = newLog();

let broken = null;
let previousCombo = 0;
while (!broken && Date.now() < Deadline) {
    const last = await enhanceUntil(player, ({ result }) => {
        const preview = player.state.enhance.preview;
        previousCombo = result.previous_combo;
        return result.is_destroyed || !preview.is_affordable || player.active.current_level >= 60 || Date.now() > Deadline;
    }, { log, limit: 400 });
    if (!last) {
        break;
    }
    if (last.result.is_destroyed) {
        broken = last;
    } else if (Date.now() < Deadline) {
        await player.send('sell_equipment', { equipment_id: player.active.instance_id });
    }
}

if (broken) {
    const { result } = broken;
    const buffs = JSON.stringify(player.state.buffs);
    equal(`+${result.level_before} 파괴 뒤 새 장비`, [player.active.instance_id, player.active.current_level, result.new_combo],
        [result.new_equipment_id, player.active.initial_level, 0]);
    check('파괴 전 콤보와 결과 기록', result.initial_result === 'destroy' && result.final_result === 'destroy', `콤보 ${previousCombo}`);
    check('파괴 버프 지급', buffs.includes('"B0'), buffs.slice(0, 280));
    const ids = [...new Set(buffs.match(/"B0\d"/g) ?? [])].map(id => id.slice(1, -1));
    equal('받은 버프가 도감에 등록', ids.filter(id => !player.state.codex.entries.some(entry => entry.content_id === id && entry.status === 'registered')), []);
    equal('누적 파괴 횟수', (await statistics()).total_destructions, before.total_destructions + 1);

    if (player.buffTimer) {
        const elapsed = player.buffTimer.elapsed_ms + 1234;
        await player.raw('update_play_state', player.request(
            { buff_timer: { instance_id: player.buffTimer.instance_id, elapsed_ms: elapsed } }, { p_expected_version: null }));
        await player.load('sync', execution);
        equal('B02 경과 시간 저장', player.buffTimer.elapsed_ms, elapsed);
    } else {
        skip('B02 경과 시간 저장', `이번에 받은 버프는 ${ids}`);
    }
    const saved = structuredClone(player.state);
    await player.load('resume', execution);
    equal('같은 실행에서 이어하면 파괴 버프까지 그대로다', differences(player.state, saved), []);
    const cleared = await player.load('resume', uuid());
    check('새 실행에서 이어하면 파괴 버프만 사라진다', !JSON.stringify(player.state.buffs).includes('"B0') && cleared.result.buff_events.length > 0,
        `종료 이벤트 ${cleared.result.buff_events.length}개`);
    const kept = Object.keys(saved).filter(key => !['buffs', 'enhance'].includes(key));
    equal('나머지 상태 유지', differences(player.state, saved).filter(key => kept.includes(key)), []);
} else {
    skip('파괴와 파괴 버프', `${log.count}회 강화하는 동안 파괴되지 않았다`);
}
reportLog(log);
finish();
