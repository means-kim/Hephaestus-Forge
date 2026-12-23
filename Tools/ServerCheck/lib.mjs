// 실제 서버 검증의 공통 기능: 로그인, RPC 호출, 결과 집계
import { readFileSync } from 'node:fs';
import { randomUUID } from 'node:crypto';
import { isDeepStrictEqual } from 'node:util';

// 주소와 공개 키는 게임 코드에서만 관리한다.
const source = readFileSync(new URL('../../Assets/01_Script/Core/5.Repository/SupabaseApi.cs', import.meta.url), 'utf8');
const constant = name => source.match(new RegExp(`${name} = "([^"]+)"`))[1];
const BaseUrl = constant('Url');
const PublishableKey = constant('PublishableKey');
const GameProject = 'wzvddtmxpwdehajhpjtj';
if (!BaseUrl.includes(`//${GameProject}.`)) {
    throw new Error('게임 전용 프로젝트가 아니다.');
}

export const uuid = randomUUID;
export const same = isDeepStrictEqual;
export const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

// 응답이 느린 요청. 클라이언트의 강화 제한 시간은 5초다.
const durations = [];
// 정상 저장이 손상으로 판정된 응답. 시험은 저장을 손상시키지 않으므로 하나도 없어야 한다.
const recoveries = [];
const counts = { 통과: 0, 실패: 0, 미확인: 0 };

function print(verdict, name, detail) {
    counts[verdict] += 1;
    console.log(`[${verdict}] ${name}${detail ? ` | ${detail}` : ''}`);
}

const text = value => {
    const json = JSON.stringify(value) ?? String(value);
    return json.length > 300 ? `${json.slice(0, 300)}…` : json;
};

// 기대값과 실제값이 같은지 확인한다.
export function equal(name, actual, expected) {
    const ok = same(actual, expected);
    print(ok ? '통과' : '실패', name, ok ? text(actual) : `기대 ${text(expected)} / 실제 ${text(actual)}`);
    return ok;
}

export function check(name, ok, detail = '') {
    print(ok ? '통과' : '실패', name, detail);
    return ok;
}

export function skip(name, reason) {
    print('미확인', name, reason);
}

export function finish() {
    if (recoveries.length > 0) {
        print('실패', '저장이 손상으로 판정됐다', recoveries.join(', '));
    }
    durations.sort((x, y) => x.ms - y.ms);
    const middle = durations[Math.floor(durations.length / 2)].ms;
    const slow = durations.filter(item => item.ms >= 2000);
    const list = slow.slice(-5).map(item => `${item.at} ${item.path} ${item.status} ${item.ms}ms`);
    console.log(`요청 ${durations.length}건, 중앙값 ${middle}ms, 최장 ${durations.at(-1).ms}ms, 2초 이상 ${slow.length}건 ${list.join(' / ')}`);
    console.log(`합계: 통과 ${counts.통과}, 실패 ${counts.실패}, 미확인 ${counts.미확인}`);
    process.exitCode = counts.실패 > 0 ? 1 : 0;
}

// 토큰이 없으면 비로그인 요청이다. 응답 본문이 없으면 body는 null이다.
export async function http(method, path, { token, body, headers } = {}) {
    const sentAt = Date.now();
    const response = await fetch(BaseUrl + path, {
        method,
        headers: {
            apikey: PublishableKey,
            'Content-Type': 'application/json',
            ...(token ? { Authorization: `Bearer ${token}` } : {}),
            ...headers
        },
        body: body === undefined ? undefined : JSON.stringify(body),
        signal: AbortSignal.timeout(20000)
    });
    const content = await response.text();
    durations.push({ ms: Date.now() - sentAt, path: path.split('?')[0], status: response.status, at: new Date(sentAt).toISOString() });
    return { status: response.status, body: content ? JSON.parse(content) : null };
}

export const rpc = (token, name, body) => http('POST', `/rest/v1/rpc/${name}`, { token, body });

// 로그인한 접속 하나. 저장 버전과 회차를 클라이언트처럼 따라간다.
export class Player {
    static async signIn(loginId) {
        const password = process.env.HF_TEST_PASSWORD;
        if (!password) {
            throw new Error('환경 변수 HF_TEST_PASSWORD가 없다.');
        }
        // LoginId.ToAuthIdentifier와 같은 규칙
        const email = `${loginId.toLowerCase()}@hephaestus.invalid`;
        const { status, body } = await http('POST', '/auth/v1/token?grant_type=password', { body: { email, password } });
        if (status !== 200) {
            throw new Error(`${loginId} 로그인 실패: ${status} ${body?.error_code}`);
        }
        const player = new Player();
        player.token = body.access_token;
        player.refreshToken = body.refresh_token;
        player.id = body.user.id;
        return player;
    }

    // 로그인하고 활성 세션으로 만든다.
    static async enter(loginId) {
        const player = await Player.signIn(loginId);
        const response = await player.initialize();
        if (!response.success) {
            throw new Error(`${loginId} 초기화 실패: ${response.error_code}`);
        }
        player.profile = response.result;
        return player;
    }

    async initialize() {
        const { body } = await rpc(this.token, 'initialize_player', { p_request_id: uuid() });
        if (body.success) {
            this.sessionId = body.result.session_id;
        }
        return body;
    }

    request(payload, fields = {}) {
        return {
            p_request_id: uuid(), p_run_id: this.runId ?? null, p_session_id: this.sessionId,
            p_expected_version: this.version ?? null, p_payload: payload, ...fields
        };
    }

    // 도중에 끊을 수 있게 연결을 직접 여는 시험에서 쓴다.
    connection(name) {
        const headers = { apikey: PublishableKey, Authorization: `Bearer ${this.token}`, 'Content-Type': 'application/json' };
        return [`${BaseUrl}/rest/v1/rpc/${name}`, { method: 'POST', headers }];
    }

    // 요청을 그대로 보낸다. 상태는 바꾸지 않는다.
    async raw(name, request) {
        const { status, body } = await rpc(this.token, name, request);
        if (status !== 200) {
            return { success: false, http: status, error_code: `HTTP_${status}_${body?.code}`, message: body?.message };
        }
        if (body?.result?.save_recovered || body?.state_changes?.save_recovery) {
            recoveries.push(`${name} ${body.state_changes.save_recovery ?? '복구됨'}`);
        }
        return body;
    }

    // 요청을 보내고, 성공하면 버전과 화면 상태를 갱신한다.
    async send(name, payload, fields) {
        const response = await this.raw(name, this.request(payload, fields));
        if (response.success) {
            this.apply(response);
        }
        return response;
    }

    apply(response) {
        this.version = response.save_version;
        const run = response.result?.run;
        if (run) {
            this.runId = run.status === 'in_progress' ? run.run_id : null;
            this.balance = this.runId ? run.balance_version_id : null;
        }
        // 구매와 보관은 강화 상태의 일부만 보내므로 앞의 값에 겹친다.
        const enhance = { ...this.state?.enhance, ...response.state_changes.enhance };
        this.state = { ...this.state, ...response.state_changes, enhance };
    }

    load(mode, executionId) {
        return this.send('load_game', { mode, execution_id: executionId }, { p_run_id: null, p_expected_version: null });
    }

    // 진행 중인 회차가 있으면 교체하고 새 회차를 시작한다.
    async startNew(executionId = uuid()) {
        await this.load('check', executionId);
        return this.start(executionId);
    }

    start(executionId, fields) {
        const version = this.runId ? this.version : null;
        return this.send('start_game', { execution_id: executionId }, { p_expected_version: version, ...fields });
    }

    get active() {
        return this.state.active_equipment;
    }

    get currency() {
        return this.state.currency;
    }

    // B02가 있으면 입력 시점의 표본을 함께 보내야 한다.
    get buffTimer() {
        const timed = findTimed(this.state.buffs);
        return timed ? { instance_id: timed.instance_id, elapsed_ms: timed.duration_ms - timed.remaining_ms } : null;
    }

    enhancePayload() {
        return { equipment_id: this.active.instance_id, buff_timer: this.buffTimer };
    }

    async enhance() {
        // 게임은 0.2초마다 입력을 받는다.
        await sleep(Math.max(0, 200 - (Date.now() - (this.enhancedAt ?? 0))));
        this.enhancedAt = Date.now();
        return this.send('enhance_equipment', this.enhancePayload());
    }

    // 진행 중인 회차의 버전을 읽는다. 회차가 없으면 새 회차에 쓰일 활성 버전을 읽는다.
    async rules(version = this.balance) {
        const active = version ? null : (await http('GET', '/rest/v1/balance_versions?select=balance_version_id&is_active=eq.true', { token: this.token })).body[0].balance_version_id;
        return this.raw('get_balance_rules', { p_balance_version_id: version ?? active });
    }
}

function findTimed(value) {
    if (value === null || typeof value !== 'object') {
        return null;
    }
    if (value.source_id === 'B02' && value.instance_id) {
        return value;
    }
    return Object.values(value).map(findTimed).find(Boolean) ?? null;
}

// 화면 상태에서 시각처럼 비교하지 않을 값이 없으므로 서버가 다시 만든 전체 상태와 그대로 비교한다.
export function differences(actual, expected) {
    return Object.keys(expected).filter(key => !same(actual[key], expected[key]));
}
