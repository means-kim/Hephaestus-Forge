# 지금 할 일 (2026-12-23)

규칙은 [CLAUDE.md](../../CLAUDE.md)와 세션별 지시문을 따른다. 여기에는 이번에 할 일과 달라지는 범위만 적는다.

## 코덱스만 진행 (2026-12-23 오후부터)

클로드 사용 한도 때문에 클로드 세션은 모두 멈춘다. 사용자가 다시 시작하라고 할 때까지 아래 표가 이 문서의 나머지 배정보다 먼저다.

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `codex-kpi` | 1 | - | 서버 적용이 끝난 #80, #82를 최신 `main`과 합쳐 다시 시험한 뒤 순서대로 병합 |
| | 2 | `feat/log-suspend` | `suspend: true`인 저장에서만 `_log_suspend`를 부르도록 연결하는 새 마이그레이션. 이 연결에 한해 `update_play_state` 처리 함수를 바꿀 수 있다. #74의 `tutorial_history`가 바꾼 최신 정의에서 시작한다 |
| | 3 | `feat/kpi-server-log` | ANA-21~27: 집계 SQL을 새 서버 기록 테이블에 맞추고 PGlite로 수기 계산값과 대조 |
| `codex-stage2` | 1 | 기능별로 하나씩 | 상점, 보관함, 도감, 유물, 유물 시너지의 남은 항목을 코드와 대조하고, Editor·서버 적용·공용 파일 없이 끝낼 수 있는 코드와 테스트를 마친다. `UI/Relic/`은 제외한다 |
| `codex-visual` | 1 | `feat/visual-relic-effects` | REL-16: 유물 아이콘 20종 연결 코드, R15 연결선, 획득·발동·보호·소멸 연출 코드와 테스트. 자기 워크트리에서 코드만 쓴다 |
| `codex-forge` | 1 | `feat/forge-equipment` | EQ-11·12의 남은 화면 코드: 장비 그림·등급 연결, 신규 지급·5강 진화·하락 복귀·초심 진화의 구분 |
| | 2 | `feat/forge-enhance` | ENH-26: 결과별 효과, 사운드, 콤보, 보호 연출 연결 |
| | 3 | `feat/forge-sell` | SEL-13·14: 판매 확인창과 일괄 판매 |
| | 4 | `feat/forge-buff` | BUF-31·32·33의 남은 화면 코드 |
| `codex-flow` | 1 | `feat/flow-title` | FLW-49: 타이틀 로고, 첫 시작과 재도전 연출, 도감 완성 뒤 황금 로고 |
| | 2 | `feat/flow-shortage` | FLW-52의 남은 부분: 골드 부족 강조와 게임 오버 연출 |
| | 3 | `feat/flow-result` | FLW-40·57의 결과 화면. #79의 `feat/run-result`에서 시작하고 PR에 병합 순서를 적는다 |
| | 4 | `feat/flow-ending` | FLW-56의 남은 화면 코드 |

- 새 두 세션은 순서마다 이미 구현된 부분을 먼저 대조하고 남은 것만 만든다.
- 수정 범위는 겹치지 않게 나눈다. 이 동안 아래 폴더의 `codex-visual` 담당은 새 세션으로 옮긴다.
  - `codex-forge`: `Equipment/`, `Enhance/`, `Sell/`, `Buff/`와 각 `UI/` 폴더, 그 기능의 문서
  - `codex-flow`: `UI/GameFlow/`와 게임 진행 문서의 해당 항목. `GameFlow/`의 기능 코드와 일시정지 화면은 `codex-stage2`가 맡으므로 고치지 않고 PR에 요청한다
  - `codex-visual`: `UI/Relic/`, `UI/RelicSynergy/`, `UI/Currency/`
  - `codex-stage2`: `UI/Shop/`, `UI/Storage/`, `UI/Codex/`와 다섯 기능의 코드. `UI/RelicSynergy/`는 `codex-visual`에 요청한다
- 프리팹은 Editor 없이 직접 고치지 않는다. 연결할 참조와 확인할 화면을 PR에 적는다.
- Unity Editor 보류는 그대로다. Unity 파일을 바꾼 PR은 "Unity 확인 필요"를 적은 초안으로 둔다.
- Supabase 적용과 공용 파일 수정은 코덱스가 하지 않는다. 필요한 내용은 PR에 적어 쌓아 둔다.

## 모든 세션

- **원래 폴더(`C:/Users/k_ms9/Hephaestus Forge`)와 그곳에 열린 Unity Editor를 건드리지 않는다.** 사용자가 사운드 에셋을 만들고 있다. 읽기 명령도 보내지 않는다.
- 코덱스의 Unity 확인은 사용자가 보류를 풀 때까지 기다린다. 그동안 코드 PR은 초안으로 쌓아 두고, 각 PR은 앞 PR에 기대지 않게 최신 `main`에서 만든다. 꼭 이어져야 하면 PR에 순서를 적는다.
- 클로드의 배치 모드 규칙(전체에서 한 번에 하나, 남은 메모리 4GB 이상)은 그대로다.
- `Assets/05_Audio/`는 사용자만 추가하고 고친다.

## 배정

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `claude-stage2` | 1 | `fix/first-enhance` | [FLW-22](../features/game-flow/tasks.md): 계정의 첫 유효 강화는 0G 일반 성공. 지금은 10G를 받는다(PR #72의 수정 요청). T01 완료를 강화 RPC가 기록하는 부분(FLW-12)도 포함한다 |
| | 2 | `feat/scene-flow` | `Recovery`, `GameOver`, `BuffEffects` 프리팹의 씬 연결. 필요한 참조는 #57과 #66의 Unity 확인 댓글에 있다 |
| | 수시 | - | 다른 세션의 마이그레이션 적용. 1, 2보다 먼저 처리한다 |
| `claude-verify` | 1 | `test/server-cases` | `docs/qa/cases/`의 미확인 사례 중 실제 서버로 볼 수 있는 것과, 유물·상점이 관여하는 회생, 마지막 기회 경고 |
| | 2 | `test/server-first` | `fix/first-enhance`가 서버에 적용된 뒤 첫 강화 재확인 |
| `claude-analytics` | 1 | `feat/analytics-network` | [ANA-16](../features/analytics/tasks.md): 전송 순번, 지연, 시간 초과, 재시도 기록 |
| | 2 | `feat/analytics-input` | ANA-15 중 이미 씬에 연결된 화면의 입력·탭 이동 기록. 상점·보관함·도감 화면은 하지 않는다 |
| `codex-stage2` | 1 | `feat/tutorial` | FLW-34, FLW-50, FLW-12의 안내 이력: `TutorialManager`, 발생 조건, 완료·스킵 저장. 화면은 `TutorialView`를 그대로 쓴다 |
| | 2 | `feat/pause` | FLW-35a~c: 일시정지, 저장 뒤 타이틀 이동, 탭 복귀 |
| | 3 | `feat/run-result` | FLW-40의 데이터 부분: `run_result`의 DTO, Manager, UseCase. 화면은 만들지 않는다 |
| `codex-kpi` | 1 | `feat/log-run` | ANA-06, ANA-07: 서버 기록의 공통 부분과 회차 기록 |
| | 2 | `feat/log-enhance` | ANA-08, ANA-12: 강화, 장비, 파괴 복구 |
| | 3 | `feat/log-economy` | ANA-09, ANA-10: 판매, 보관함, 재화 |
| | 4 | `feat/log-content` | ANA-11, ANA-13: 상점, 유물, 시너지, 버프, 도감 |

## 세션별 범위

### claude-stage2

- 이번 동안 `Assets/01_Script/GameFlow/`의 새 파일은 `codex-stage2`가 만든다. 연결에 필요한 기존 파일 수정은 할 수 있다.
- 튜토리얼과 엔딩의 씬 연결은 `codex-stage2`의 PR이 합쳐진 뒤에 한다.

### claude-verify

- 허용 범위는 [verify-claude.md](verify-claude.md)와 같다. 데이터와 설정을 바꾸지 않고, 부하 시험을 하지 않는다.
- 사례를 모두 하나씩 시험하지 않는다. 롤백 시험이나 PGlite로 이미 통과한 것은 빼고, 실제 서버에서만 드러날 것부터 한다.
- 응답 지연은 추가로 조사하지 않는다. Supabase 설정 변경은 사용자의 허락이 없다.

### claude-analytics

- `Core/`에 필요한 변경은 `claude-stage2`에게 요청한다.
- 참여하지 않은 사용자의 이벤트는 만들지도 보내지도 않는 규칙을 그대로 지킨다.

### codex-stage2

- 이번에는 `Assets/01_Script/GameFlow/`와 `docs/features/game-flow/`의 해당 항목을 수정할 수 있다. `UI/GameFlow/`에는 일시정지 화면만 새로 만든다.
- 저장 항목이 더 필요하면 새 마이그레이션을 만들어 `claude-stage2`에게 적용을 요청한다. 이미 있는 마이그레이션은 고치지 않는다.
- T01의 완료는 강화 RPC만 기록한다. 클라이언트가 T01 완료를 저장하지 않는다.
- `GameInstaller`, 씬, `Core/`의 변경은 PR의 "클로드에게 요청"에 적는다.

### codex-kpi

- 이번에는 `supabase/migrations/`의 새 파일과 `docs/features/analytics/`의 ANA-06~13 항목, 분석 ADR의 서버 기록 부분을 수정할 수 있다. 클라이언트 코드와 다른 ANA 항목은 `claude-analytics`가 맡는다.
- 기록은 새 함수로 만들고, 확정된 행동의 응답과 저장 전후 값으로 만든다. 기존 게임 함수를 고쳐야 하면 `_run_request`처럼 공통으로 지나는 곳 한 군데만 바꾸고 이유를 PR에 적는다. 그 밖의 함수 변경은 담당 세션에 요청한다.
- 참여를 고른 사용자만 기록한다. 기록이 실패해도 게임 행동은 정상 확정되고, 게임 행동이 취소되면 기록도 남지 않아야 한다. 재전송으로 행이 늘지 않아야 한다.
- 로그인 ID, 인증 식별자, 토큰은 기록하지 않는다. 새 테이블에는 RLS를 켜고 클라이언트의 직접 조회와 쓰기를 막는다. 새 함수는 `search_path = ''`로 만들고 실행 권한을 회수한다.
- 문서에 없는 수집 항목이나 보관 기간을 정해야 하면 사용자에게 묻는다.
- PGlite에서 기록 전후의 강화 처리 시간을 비교해 PR에 적는다. 실제 서버에 지연 문제가 남아 있으므로 한 행동에 쓰는 양을 최소로 한다.
- 순서마다 초안 PR과 롤백 시험 SQL을 올린다. `claude-stage2`가 적용하고 결과를 댓글로 남기면 합친다.
