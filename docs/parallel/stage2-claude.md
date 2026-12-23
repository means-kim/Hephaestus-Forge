# 2단계 작업 지시: 클로드 (재화 → 장비 → 강화 선행 작업)

> 2026-12-23 인계 담당은 `codex-integration`다. 이 문서의 과거 단계·브랜치·세션 배정과 Editor 지시는 종료됐다. 현재 작업은 [9개 워크트리 배정표](next-work.md)와 [Unity 운영 절차](unity-check-codex.md)를 따른다. 아래는 기존 기능 범위와 검증 절차 참고용이다. 클로드 워크트리를 사용하지 않는다.

규칙은 [CLAUDE.md](../../CLAUDE.md)를 따른다. 이 문서는 2단계에만 필요한 내용을 적는다. 코덱스는 같은 시간에 유물과 유물 시너지를 만든다.

## 작업 순서

기능마다 최신 `main`에서 브랜치를 만들고 PR을 따로 올린다. 에이전트 리뷰 없이, lint·Unity 컴파일·EditMode 테스트를 확인한 뒤 `main`에 합친다.

| 순서 | 브랜치 | 작업 |
| --- | --- | --- |
| 1 | `feat/currency` | [재화](../features/currency/tasks.md) CUR-01~11 |
| 2 | `feat/equipment` | [장비](../features/equipment/tasks.md) EQ-01~03. 코덱스가 기다리므로 먼저 PR을 올려 합친다. |
| 3 | `feat/equipment-core` | 장비 EQ-04~12 |
| 4 | `feat/enhance-base` | [강화](../features/enhance/tasks.md) ENH-01~04 |

아직 없는 기능(강화 RPC, 판매, 상점, 도감, `start_game`)이 필요한 확인은 하지 않는다. 할 수 없는 부분이 있는 항목은 체크하지 않고, 끝낸 범위와 남은 범위를 그 아래에 적는다. 항목 아래의 ‘조건’도 같은 기준으로 확인한다.

## 이미 있는 기반

- 거래: `_run_request`, `_run_assert_in_progress`, `_run_record_enhance` (`supabase/migrations/`의 주석에 사용법이 있다)
- 요청: `GameRequestManager.SendAsync(rpc 이름, payload)`. 입력을 받기 전에 `RequestStatusManager.IsInputLocked`를 확인한다.
- 기획 데이터: 밸런스 버전 `0.1.0`에 규칙을 추가하고 `MasterDataManager.Rules`로 읽는다.
- 각 항목의 "약속"은 [공통 작업표](../features/currency/tasks.md#core)에 있다.

## 코덱스 지원

- `feat/currency`에서 `GameRequestManager`와 `RunVersion`을 `GameInstaller`에 연결한다. 유물도 이 연결을 쓴다.
- 코덱스가 요청한 SQL은 읽고 확인한 뒤 Supabase에 적용하고, 시험 결과를 돌려준다. 공용 파일 변경 요청도 클로드가 반영한다.
- 함수 이름이나 입출력이 ADR과 달라지면 ADR을 고치고 코덱스에게 알린다. 특히 장비의 `used_effects`, 장비 UUID, `_equipment_initial_level`은 유물과 시너지가 쓴다.

## 끝나는 조건

- 위 작업의 결과를 `tasks.md`에 적고 PR 네 개가 모두 `main`에 합쳐진다.
- lint, Unity 컴파일, EditMode 테스트를 통과한다. WebGL 빌드는 하지 않는다.
