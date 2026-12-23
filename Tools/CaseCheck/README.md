# 원본 QA 사례 대조

저장소 루트에서 기능별로 한 번씩 실행한다. Node.js 24와 저장소 밖에 설치한 PGlite를 사용한다.

```powershell
$dir = Join-Path $env:TEMP 'hf-kpi-pglite-064'
npm.cmd install --prefix $dir --ignore-scripts --no-audit --no-fund @electric-sql/pglite@0.6.4
$env:NODE_PATH = Join-Path $dir 'node_modules'
node Tools/CaseCheck/run.cjs enhance
node Tools/CaseCheck/run.cjs currency
node Tools/CaseCheck/run.cjs shop
node Tools/CaseCheck/run.cjs storage
```

기능명은 [판정표](../../docs/qa/cases/) 파일 이름에서 확장자를 뺀 값이다. 기본 실행은 표의 재현 여부까지 검사한다. 근거를 바꾼 뒤에는 기능명 다음에 `--write`를 붙여 표를 다시 만들고 차이를 확인한다. 누락·중복 ID, 비교 실패, 판정표 불일치 또는 60초 이상 실행은 실패다. 미확인은 통과 건수에 넣지 않는다.

- 매번 빈 메모리 DB에 인증 모형과 마이그레이션을 적용한 뒤 가짜 계정을 만든다. 실제 서버 권한이나 네트워크를 검증하지 않는다. 공개 start_game으로 시작하고 기능별 RPC와 내부 함수를 사용한다.
- 기존 verify SQL은 원문 그대로 실행하고 지정된 성공 예외로 끝나는지 확인한 뒤 롤백한다. 참조한 항목은 파일과 검사 표식으로 찾을 수 있다. 기존 스크립트의 난수는 setseed(0.31)로 초기화한다.
- 새 경계 시험에서는 메모리 DB에 한해 함수 정의의 random() 입력을 고정하거나 기존 enhance/verify.sql의 준비·결과 주입 장치를 재사용한다. 주입한 결과의 후속 처리를 검증한 사례는 자연 발생 빈도를 검증하지 않는다. 강화 추첨 경계는 0, 0.0999, 0.1, 0.5, 0.7, 0.8, 0.9, 0.9999를 별도로 대조한다.
- 통과는 적힌 조건과 판정 범위에 한한다. 화면·실서버가 필요한 항목은 부분 결과가 있어도 미확인이다. 조건과 기대값은 원본의 표를 읽으며 확정안이 바뀐 경우 원본 값을 병기한다.
- REL·SYN 원본은 별도 ID가 없어 예외 표와 QA 목록 각각 위에서부터 EX-01, TC-01로 번호를 붙였다. ‘예’는 해당 질문에서 설명한 동작이 기대값이라는 뜻이다.
- BUF는 원문 §22 순서로 TC-01~54, 확정본 인터뷰 절 번호로 I-01~11을 사용한다.
- SHP는 원문 §21 예외 27개와 §23 질문 83개에 각각 EX와 TC 번호를 붙였다. 질문의 ‘예’는 해당 동작을 뜻한다. 추첨 경계와 반복 상한은 메모리 DB에서 등급 난수와 정렬 시드만 고정해 검사한다. 복원은 새 실행 ID로 `load_game`을 호출한 결과이며, 실제 프로세스 종료나 화면은 검증하지 않는다.
- STO는 원문 §18 예외 22개와 §20 질문 59개를 같은 방식으로 대조한다. 장비 위치와 이력은 새 실행 ID의 이어하기 응답과 비교한다. 조작·표시까지 필요한 사례는 서버 판정이 있어도 미확인으로 둔다.

## CORE-12 격리 WebGL 모의 통신

`node Tools/CaseCheck/web-mock-test.cjs`는 소켓을 열지 않고 Node 요청·응답 대역으로 검사한다. `WEB_MOCK_OK`는 로그인·가입·토큰 갱신·로그아웃·규칙 546개·회차 시작·중단 저장·같은 사용자 재개·다른 사용자 분리와 오류 거절을 확인한 결과다. 실제 SDK와 브라우저 입력은 별도 검증한다.

통합 담당의 별도 로컬 정적 서버에서 한 번만 생성한다. API 경로는 정적 파일이나 다른 서버에 넘기지 않는다.

```js
const {createMock} = require('./Tools/CaseCheck/web-mock.cjs')
const api = await createMock() // 서버 초기화
await api(req, res) // /auth/ 및 /rest/ 요청 처리
await api.close() // 서버 종료
```

- IPv4 `127.0.0.1:18742` 동일 출처와 `apikey: local-only`를 사용한다. 서버는 루프백에만 바인딩하고 별도 브라우저에서 외부 연결을 차단한다. 처리기 자체는 파일 제공·포트 개방·외부 전달을 하지 않는다. 미등록 경로·함수, 다른 출처, 잘못된 키를 거절한다.
- 고정 모의 로그인은 `mock01`, 가입 전용은 `mock02`이며 공통 모의 입력은 `LocalOnly1234`다. UI가 ID를 소문자 `@hephaestus.invalid` 식별자로 변환한다. 실제 자격 증명을 사용하지 않는다. 인증은 임의 토큰을 발급하는 대역이다. 세션 만료 시간 경과와 외부 인증은 검증하지 않는다.
- 각 인스턴스는 현재 체크아웃의 마이그레이션으로 빈 메모리 DB를 만든다. 같은 인스턴스에서만 새로고침·재로그인 후 저장이 유지된다. 보류 SQL이 없는 후보와 대조하며 Editor 전용 Tools/LocalPlay는 사용하지 않는다.

## 서버 미확인 사례

`node Tools/CaseCheck/remaining.cjs`는 [서버 확인 §5](../../docs/qa/server-check.md)의 경계 상태를 만든다. 실행별 결과와 원본 사례 ID는 [추가 대조표](../../docs/qa/cases/remaining.md)에 정리했다. 기능별 판정표는 기존 `run.cjs`로 확인한다.

- 각 경로는 별도 트랜잭션에서 시작한다. 메모리 DB에서만 회차·장비·상품·도감 상태를 준비하고, 추첨 시드를 선택한 뒤 공개 RPC로 판정한다. 회생 탐색 한도 도달과 분석 쓰기 실패를 구분하는 표식은 해당 시험에서만 넣고 되돌린다.
- 원본 사례에서 서버 재접속은 같은 모의 계정에 새 세션을 만들고 `initialize_player`와 새 실행 ID의 `load_game`을 호출한다. 강제 종료·실제 인증·화면 확인이 필요한 사례는 미확인으로 유지한다. CUR-EX-37은 정상 CHECK 거절을 먼저 확인한 뒤 손상 행을 만들기 위해 메모리 DB에서만 각 제약을 잠시 해제한다.

## 분석 참여 전후 회차

`node Tools/CaseCheck/boundaries.cjs consent`는 기본 SQL 63개에서 참여 이전 강화와 교체 후 첫 회차 분류를 확인한다. 보고서 21의 원본과 이전 회차의 run_end만 제외한 가상 집계를 비교한다. PASS는 관찰값의 정합성 검사다. GAP은 종료 누계에 미참여 기록이 들어간 미결 사례다. [판정과 재개 조건](../../docs/qa/cases/remaining.md)을 함께 읽는다.

### 참여 전환과 종료 시각

아래 두 시험은 별도로 실행한다. 요청마다 거래를 구분하고 시각을 바꾸지 않는다. 각 사례 후 메모리 DB의 모의 사용자와 기록을 비운다. `CLEANUP_OK`가 나오고 종료 코드가 0인지 확인한다.

```powershell
node Tools/CaseCheck/boundaries.cjs rotation
node Tools/CaseCheck/boundaries.cjs endings
```

로컬 Git 객체가 있는 경우에만 아래 조합을 실행한다. `--guarded`는 혼합 회차의 종료 누계 제외를 기대하며 뒤의 Git 객체에서 전용 SQL 하나만 읽는다. `--reports`는 해당 커밋의 보고서 21·24와 공통 절을 읽는다. `--timed`는 종료 시각 기준으로 자동 감지를 제외하는 기대값이다.

```powershell
$guard = '70347e12:20261224100000_log_run_end_consent.sql'
node Tools/CaseCheck/boundaries.cjs rotation --reports=2776758d --guarded $guard
node Tools/CaseCheck/boundaries.cjs endings --reports=2776758d --timed --guarded $guard
```

보고서만 비교하려면 `--guarded $guard`를 빼고, 종료 누계만 비교하려면 `--reports` 옵션과 `--timed`를 뺀다. 이전 자동 감지 반례는 `endings --reports=ad6ff651 --guarded $guard`로 재현한다. GAP과 POLICY는 각각 누계 노출과 정책 확인이 필요한 관찰이다.

## 격리 플레이와 보류 SQL 영향 비교

기존 모의 사용자로 로그인 이후의 관찰값(`play`), 도감 저장과 중단 추정(`activity`), 최초 파괴 후 30초 집계(`window`)를 비교한다. 각 명령은 독립 실행할 수 있다. 두 번째 명령은 해당 커밋이 로컬에 있을 때만 사용한다.

```powershell
foreach ($case in 'play','activity','window') {
    node Tools/CaseCheck/boundaries.cjs $case
    if ($LASTEXITCODE) { throw $case }
    node Tools/CaseCheck/boundaries.cjs $case 8427c641:20261223233000_save_rule_guard.sql 46813f5b:20261223233100_codex_bookmark_replay.sql d277f24f:20261223233200_buff_presentation.sql
    if ($LASTEXITCODE) { throw $case }
}
```

## SAV-TC-11 시간 누계

`node Tools/CaseCheck/play-time-boundary.cjs`는 기본 브랜치에서 단독 실행한다. 메모리 DB에 회차와 통계의 시간 계산용 열만 만들고 기존 SQL의 _play_read_ms와 _play_save_time을 실행한다. 계정·로그인·Unity가 필요 없다. 같은 시각의 주기 저장과 이탈, 서로 다른 시각, 늦은 표본을 비교한다. 실제 전송과 공개 RPC 수신 여부는 판정하지 않는다.

## SAV-07 · 도감 재전송 · BUF-35 조합

위 NODE_PATH에서 `node Tools/CaseCheck/boundaries.cjs all`은 현재 폴더의 SQL을 사용한다. `all` 대신 `rules`, `codex`, `buff`, `combined`로 범위를 좁힐 수 있다. #267 기준 63개만 있으면 수정 전 실패가 재현된다. 아래 명령은 세 커밋이 로컬에 있을 때 전용 SQL만 Git에서 읽어 시간순으로 같은 메모리 DB에 추가한다.

```powershell
node Tools/CaseCheck/boundaries.cjs all 7b11ff7:20261223233000_save_rule_guard.sql 46813f5b:20261223233100_codex_bookmark_replay.sql d277f24f:20261223233200_buff_presentation.sql
```

각 사례는 별도 거래에서 실행한 뒤 롤백한다. 마지막 `ROLLBACK_OK`는 모의 계정·세션·회차·저장·백업·확정 요청·이벤트가 비었음을 뜻한다. 판정은 종료 코드와 각 PASS/FAIL을 함께 본다. [조합 결과](../../docs/qa/cases/remaining.md)는 63개 기준 저장 판정표와 구분한다.

## 모의 플레이

같은 NODE_PATH에서 `node Tools/CaseCheck/sim.cjs`를 실행하면 [BUF-38](../../docs/qa/cases/buff-sim.md), [FLW-61](../../docs/qa/cases/game-flow.md), [CDX-35](../../docs/qa/cases/codex.md)를 함께 재현한다. `--write`는 세 표를 다시 만든다. 이 세 파일에는 위의 run.cjs를 쓰지 않는다.

PGlite에 마이그레이션을 적용하고 기존 codex/verify.sql, 공개 RPC 표본, 강화 확률과 버프 지급 규칙을 대조한다. 이후 sim-buff.cjs와 sim-play.cjs가 규칙표를 읽어 고정 난수로 반복한다. 스크립트 성공은 대조와 결과 재현을 뜻한다. 모형의 목표 달성이나 실제 플레이 검증을 보증하지 않는다.
