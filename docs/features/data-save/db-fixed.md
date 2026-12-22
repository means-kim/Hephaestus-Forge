# DB-01. 데이터베이스 설계 확정 사항

2026-12-22 · [테이블·컬럼 원본](./db-original.md) · [SYS-12 인터뷰 결정](./spec-fixed.md) · [API-01](./api-fixed.md)

원본 §1~27의 20개 테이블, 자료형, 제약, 인덱스, 권한, 생성 순서와 삭제 정책을 채택한다. 다음 표는 기존 기능별 설계에서 데이터의 저장 위치가 어떻게 바뀌는지 정리한다.

## 1. 계정과 회차

| 기존 설계 | 적용할 저장 위치 |
| --- | --- |
| `user_profiles`와 기능별 영구 기록 | 계정과 권한은 `profiles`, 설정·튜토리얼·시청 기록은 `player_progress`, 도감은 `codex_entries`, 개인 누적·최고 기록은 `player_statistics`에 둔다. 분석 참여는 `analytics_preferences`에서 관리한다. |
| `user_runs`의 현재 한 행과 최근 종료 결과 | `game_runs`는 회차마다 서버 발급 UUID를 사용한다. 시작·종료 상태 요약, 버전, 시간, 종료 사유, 회차 통계와 누적 통계 반영 여부를 보존한다. 진행 중 회차는 계정당 최대 한 건이다. |
| 기능별 현재 상태 | `game_saves`는 계정당 한 건이다. 이어하기는 기존 `run_id`를 유지하고 새 게임은 새 회차를 연결한다. `save_backups`에는 손상 복구용 직전 정상 상태 한 건만 둔다. |
| `rpc_requests`와 접속 정보 | `processed_requests`에 요청 ID, 소유자, 요청 종류·내용 식별값, 확정 응답을 저장한다. `active_sessions`에서 현재 쓰기 세션을 확인한다. 세션 교체 여부와 버프 초기화 조건은 분리한다. |

## 2. 현재 회차의 단일 저장 위치

| 기능 | `game_saves` 컬럼 |
| --- | --- |
| 재화 | `current_gold`, `current_ether` |
| 강화와 대장간 | `current_level`, `highest_level`, `current_combo`, `forge_stage` |
| 장비와 보관함 | `equipment_state`, `inventory_state` |
| 유물·파괴 버프·시너지 대기 효과 | `relic_state`, `destruction_buffs`, `pending_effects` |
| 상점과 상품 잠금 | `shop_state` |
| 게임 진행과 엔딩 | `game_state`, `play_state`, `ending_phase` |

같은 현재 상태를 기존 기능별 테이블에 이중 저장하지 않는다. 장비 내부 강화 단계와 기준 컬럼이 중복될 경우 서버 기준 컬럼을 우선하고 일관성을 검사한다. 상점 재진입으로 상품을 재추첨하지 않는다.

## 3. 기획 데이터와 분석

- 게임 버전은 `game_versions`, 밸런스 변경 이력은 `balance_versions`, 기능별 수치는 `balance_rules`에 둔다. 규칙의 고유 기준은 `balance_version_id`, `system_type`, `content_id`, `rule_level` 조합이다. 세부값은 `rule_data`에 둔다.
- 진행 회차의 밸런스 버전, 저장 형식의 `schema_version`, 동시 변경 검사용 `save_version`은 서로 구분한다. 과거 회차를 이어할 때 해당 버전의 규칙을 로드한다.
- 분석 7개 테이블은 [LOG-01](../analytics/spec-fixed.md)을 적용한다. 선택적 기록 삭제가 게임 저장을 삭제하지 않게 한다. 미참여자에게는 게임 진행에 필요한 필수 정보만 유지한다.
- 원본 §25에 따라 RLS와 접근 권한을 함께 적용한다. 일반 사용자는 자기 게임의 상태 변경을 검증된 RPC로 요청한다. 백업·중복 처리 기록·분석 원본은 직접 접근할 수 없다.
