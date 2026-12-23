// 기획 규칙으로 계산한 기대값. 서버 계산과 따로 만들어 서로 대조한다.
import { check, equal } from './lib.mjs';

export class Rules {
    static async load(player) {
        const rules = new Rules();
        rules.rows = await player.rules();
        return rules;
    }

    get(content, level = 0) {
        return this.rows.find(row => row.content_id === content && row.rule_level === level)?.rule_data;
    }

    // 유물 효과가 없는 판매가
    sale(level) {
        const row = this.get('sell_price_table', level);
        return { gold: row.base_sell_price, ether: row.base_ether_reward };
    }

    relic(id) {
        return this.rows.find(row => row.content_id === 'relics' && row.rule_data.relic_id === id).rule_data;
    }
}

const DeltaRange = {
    great_success: [2, 5], success: [1, 1], failure: [0, 0], slip: [-1, -1], great_failure: [-5, -2], destroy: [0, 0]
};

// 강화 한 번을 앞뒤 상태로 검산한다. 어긋난 항목의 이름을 돌려준다.
export function auditEnhance(before, response) {
    const { result, state_changes: after } = response;
    const errors = [];
    const expect = (name, ok) => ok || errors.push(name);
    const preview = before.enhance.preview;
    const cost = preview.is_free ? 0 : preview.cost;
    const refund = result.initial_result === 'great_success' ? Math.round(cost * 3 / 10) : 0;
    const sale = result.auto_action?.type === 'sold' ? result.auto_action.sale : null;
    // R19가 파괴를 하락으로 바꾸면 실제로 떨어지므로 콤보도 끊긴다.
    const isKept = result.protection !== null && result.protection.type !== 'replace_drop';
    const gain = { great_success: 2, success: 1 }[result.initial_result];
    // S06은 일반 실패에서 콤보의 절반을 남긴다.
    const isHalved = result.initial_result === 'failure' && before.synergy?.active_ids.includes('S06');
    const rest = isHalved ? Math.floor(before.enhance.combo / 2) : 0;
    const kept = isKept ? before.enhance.combo : rest;
    const combo = gain ? before.enhance.combo + gain : kept;
    const [low, high] = DeltaRange[result.initial_result];
    const hasNoEffect = before.relics.length === 0;

    expect('비용', result.actual_cost === cost);
    expect('환급', result.refund_gold === refund);
    expect('골드', after.currency.gold === before.currency.gold - cost + refund + (sale?.total_gold ?? 0));
    expect('에테르', after.currency.ether === before.currency.ether + (sale?.total_ether ?? 0));
    expect('이전 단계', result.level_before === before.active_equipment.current_level);
    expect('이전 콤보', result.previous_combo === before.enhance.combo);
    expect('콤보', result.new_combo === combo);
    expect('횟수', after.enhance.attempt_count === before.enhance.attempt_count + 1);
    expect('무료 횟수', after.enhance.free_attempt_count === before.enhance.free_attempt_count + Number(result.is_free));
    expect('변동량', result.rolled_delta >= low && result.rolled_delta <= high);
    expect('적용 단계', result.applied_delta === result.level_after - result.level_before);
    if (hasNoEffect && !JSON.stringify(before.buffs).includes('"B0')) {
        expect('단계', result.level_after === Math.max(0, result.level_before + result.rolled_delta));
    }
    if (result.is_destroyed || result.auto_action) {
        expect('새 장비', after.active_equipment.instance_id !== result.equipment_id || result.auto_action?.type === 'paused');
    } else {
        expect('장비 유지', after.active_equipment.instance_id === result.equipment_id);
        expect('장비 단계', after.active_equipment.current_level === result.level_after);
    }
    if (after.enhance.preview) {
        const total = Object.values(after.enhance.preview.probabilities).reduce((sum, rate) => sum + Number(rate), 0);
        expect('확률 합계', Math.abs(total - 1) < 1e-9);
    }
    return errors;
}

// 조건이 될 때까지 강화하며 모든 결과를 검산한다. 마지막 응답을 돌려준다.
export async function enhanceUntil(player, isDone, { limit = 60, log } = {}) {
    let last = null;
    for (let i = 0; i < limit; i += 1) {
        const before = structuredClone(player.state);
        const version = player.version;
        const response = await player.enhance();
        if (!response.success) {
            log.rejected.push(response.error_code);
            if (response.error_code === 'ENHANCE_COOLDOWN') {
                continue;
            }
            return null;
        }
        const errors = auditEnhance(before, response);
        if (response.save_version !== version + 1) {
            errors.push('버전');
        }
        log.count += 1;
        log.results[response.result.initial_result] = (log.results[response.result.initial_result] ?? 0) + 1;
        if (errors.length > 0) {
            log.errors.push({ errors, result: response.result });
        }
        last = response;
        if (isDone(response)) {
            return last;
        }
    }
    return null;
}

export const newLog = () => ({ count: 0, results: {}, errors: [], rejected: [] });

export function reportLog(log) {
    check('강화마다 비용·환급·골드·단계·콤보·횟수·버전 검산', log.errors.length === 0 && log.count > 0,
        `${log.count}회 ${JSON.stringify(log.results)}${log.errors.length ? ` 오류 ${JSON.stringify(log.errors.slice(0, 3))}` : ''}`);
    equal('강화 거절 없음', log.rejected, []);
}
