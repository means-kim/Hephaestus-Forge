# ADR-005. 보관함 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-05 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

## 0. 공통 결정

> SYS-01~08의 공통 결정이다. 이 절의 I 번호는 기존 기능 인터뷰를 가리킨다. 저장 인터뷰는 SYS-12 I-01~08로 구분한다.

### 0-1. 맥락

- SYS-12와 DB-01은 저장 위치를, API-01은 공개 호출을, LOG-01과 QA-01은 분석 대상을 정한다.
- CLAUDE.md는 Supabase 2티어 구조, 서버 RPC 검증, 5계층 구조를 요구한다.
- 배포 대상은 itch.io 웹 빌드(WebGL)다.
- 기능 사이 의존이 강하다. 강화 1회가 판매, 보관, 상점, 유물, 시너지, 장비 생성, 버프에 모두 영향을 준다.

### 0-2. 인터뷰 확정 사항

| # | 주제 | 결정 |
| --- | --- | --- |
| I-01 | 플랫폼 | itch.io WebGL 빌드 |
| I-02 | 확률 판정 | 모든 확률 판정과 유물·시너지 효과 계산은 서버(Postgres RPC)가 한다 |
| I-03 | 강화 입력 | 접수 후 200ms와 응답 처리가 모두 끝나야 다음 입력이 가능하다. 대기 입력은 버린다. 타격 연출은 응답 후 시작한다. |
| I-04 | 구현 범위 | SYS-01~11과 SYS-12 저장·분석 연동. 구현 상태와 기획 범위를 구분한다. |
| I-05 | 빈 수치 | 확률표, M(L), R(L), S(L)은 기획서 예시 기반 임시값으로 넣고 나중에 테이블 값만 바꾼다 |
| I-06 | 연동 | 버프·도감·게임 진행은 ADR-009~011, 데이터 저장은 SYS-12를 따른다. |
| I-07 | 네트워크 | 온라인 전용. 일시 오류는 같은 ID와 인자로 1·2·4초 뒤 재시도하고 세 번 실패하면 진행을 멈추고 수동 재시도를 제공한다. |
| I-08 | 회차 종료 | 결과 미확인 시 결과 화면, 확인 후 타이틀로 복귀한다. 새 회차는 진행 상태를 초기화하고 도감·누적 기록·목표를 유지한다. |
| I-09 | 100강 도달 | 99강 최종 강화로만. 일반 강화(대성공 포함)는 최대 99강 |
| I-10 | 99강 입력 정지 | 도달·보관함에서 재장착·최종 파괴 방어로 99강 유지 시마다 입력을 멈춘다. 자동 보관·판매는 없고 ‘최종 강화 도전’을 다시 선택해야 한다 |
| I-11 | 상점 확률표 | 상점 기획서 §5.2 표를 쓴다 |
| I-12 | 상점 잠금 | 잠금·해제도 즉시 RPC로 저장한다 |
| I-13 | 세부 규칙 13개 | 아래 표의 규칙을 일괄 채택했다. 기능별 처리 절차는 해당 ADR의 §2를 따른다 |
| I-14 | 강화 확률 재분배 | 파괴 증가분은 일반 성공에서 차감한다. 대성공 증가분은 일반 실패·미끄러짐·대실패에서 기존 확률에 비례해 차감한다 |
| I-15 | R19 하데스의 계약서 | 증폭해도 하락 비율은 20%로 고정한다. 비용 증가율과 충전 관련 수치는 증폭한다 |
| I-16 | 수동 판매 확인 | 판매로 B04·B07·SB04 중 사라질 효과가 있으면 무상·저등급도 한 번 확인한다. 기존 등급 경고와 합치고 자동 판매는 확인을 생략한다 |

| 번호 | 인터뷰에서 확정한 세부 규칙 |
| --- | --- |
| 1 | R12는 실제 골드를 지불한 강화만 집계한다. 최종 강화 → R12 → SB02 → 골드 결제 → 부족 시 R08 순으로 하나만 쓴다. |
| 2 | R19는 장비당 1회 발동한다. 기본 충전량은 최초 1, 최대 1이며 강화 10회마다 충전한다. |
| 3 | 증폭 해제만으로 유물이 사라지지 않는다. 충전량은 새 최대치까지 줄인다. |
| 4 | 증폭된 소모성 유물의 교체 반환량은 기본 최대 횟수를 기준으로 계산한다. |
| 5 | S01로 일반 강화 성공 계열이 상한 98%에 닿으면 남는 2%를 파괴를 포함한 실패 계열에 비례 배분한다. |
| 6 | 일반 성공 계열 하한 40%는 실패·미끄러짐·대실패에서 비례 차감하고 모자라면 파괴에서 뺀다. 상한 초과분은 실패로 옮긴다. 일반 확정 성공은 95%로 제한하되 B05는 대성공 포함 100%, SB04는 대성공 100%다. |
| 7 | 99강 최종 판정에서는 SB01~SB04를 적용·소비하지 않는다. 파괴 버프 중 B01·B03만 이 순서로 적용하며 실제 확률을 바꾼 효과만 소모한다. |
| 8 | S05 계승의 기본 지급 단계는 장비 기능의 신규 지급 공식을 따른다. |
| 9 | 직전 상품 조합 비교에서 잠금 슬롯만 제외한다. 구매 완료 슬롯은 포함한다. |
| 10 | 회차 판매 에테르 실제 획득 누계가 0에서 처음 증가할 때 일반 유물을 보장한다. |
| 11 | 에테르가 999개여도 지급 자격이 있으면 상점을 자동 갱신한다. |
| 12 | 일괄 판매는 `P_base × M_bonus`가 높은 장비부터 소모성 유물을 적용한다. |
| 13 | 상점 NEW 표시는 서버에 저장한다. |

### 0-3. 결정

#### 0-3.1 계층과 폴더

CLAUDE.md 구조를 그대로 따른다. 기능 폴더 이름은 다음으로 고정한다.

| 기능 | docs 폴더 | 코드 폴더 (`Assets/01_Script/`) | UI 폴더 |
| --- | --- | --- | --- |
| 강화 | `enhance` | `Enhance/` | `UI/Enhance/` |
| 장비 | `equipment` | `Equipment/` | `UI/Equipment/` |
| 판매 | `sell` | `Sell/` | `UI/Sell/` |
| 재화 | `currency` | `Currency/` | `UI/Currency/` |
| 보관함 | `storage` | `Storage/` | `UI/Storage/` |
| 유물 | `relic` | `Relic/` | `UI/Relic/` |
| 유물 시너지 | `relic-synergy` | `RelicSynergy/` | `UI/RelicSynergy/` |
| 상점 | `shop` | `Shop/` | `UI/Shop/` |
| 버프 | `buff` | `Buff/` | `UI/Buff/` |
| 도감 | `codex` | `Codex/` | `UI/Codex/` |
| 게임 진행 | `game-flow` | `GameFlow/` | `UI/GameFlow/` |
| 공통 기반 | `data-save` 및 재화 작업표의 CORE | `Core/` | `UI/Core/` |

- 기능 사이 참조는 같은 계층 또는 아래 계층으로만 한다. 예: `EnhanceUseCase`가 `EquipmentManager`를 쓰는 것은 허용, `EquipmentManager`가 `EnhanceUseCase`를 쓰는 것은 금지.
- Domain은 순수 C#이다. Unity API, Supabase, UniTask를 참조하지 않는다.

#### 0-3.2 서버가 판정의 원본이다

- 값이 바뀌는 모든 행동(강화, 판매, 보관, 교체, 구매, 새로고침, 잠금, 유물 이동, 새 회차)은 공개 RPC 하나로 처리한다. RPC 하나가 한 트랜잭션이다.
- 확률(난수)은 Postgres 안에서만 굴린다. 클라이언트는 결과를 받아서 보여 주기만 한다.
- 클라이언트 Domain은 판매가, 반환액, 시너지 변화 등을 미리 보여 주고 버튼 활성화 여부를 판단한다. 서버 결과와 다르면 서버 상태를 다시 불러온다.
- 강화 확률과 비용은 서버의 `_enhance_preview`가 계산한다. 진행 중인 회차를 읽거나 다음 시도 조건이 바뀌면 공개 RPC가 모든 처리를 마친 뒤 `state_changes.enhance.preview`에 담는다. 종료된 회차는 `preview = null`이다.
- 반올림: 기획서의 "0.5 이상 올림"을 지킨다. C#은 `MidpointRounding.AwayFromZero`, Postgres는 `numeric` 타입의 `round()`를 쓴다(`double precision` 금지).

#### 0-3.3 RPC 규칙

- 이름은 `snake_case` 동사형이다. 공개 RPC는 `authenticated` 역할만 실행할 수 있고 `security definer`로 만들며 `auth.uid()`로 유저를 정한다. 요청 본문으로 플레이어 ID를 지정하지 않는다.
- 내부 함수는 이름 앞에 `_`를 붙이고 `PUBLIC`·`anon`·`authenticated`의 실행 권한을 회수한다. 공개 RPC도 기본 실행 권한을 회수한 후 `authenticated`에만 부여한다. `security definer` 함수는 `search_path`를 고정하고 객체 이름에 스키마를 명시한다.
- 요청 필드는 `request_id`, `run_id`, `session_id`, `expected_version`, `payload`다. 기존 회차가 없는 호출은 API-01의 예외를 따른다. 아래 기능별 요청 표기는 payload의 의미를 설명한다.
- 인증·활성 세션·소유자 확인 후 `profiles` 행으로 직렬화한다. `processed_requests`에서 UUID와 소유자·유형·내용을 대조한다. 동일 요청은 버전 검사 전에 확정 응답을 돌려주고 다른 내용은 `REQUEST_CONFLICT`로 거절한다.
- 신규 요청은 현재 저장을 잠그고 회차·상태·대상·버전을 확인한다. 교체된 세션은 `SESSION_REPLACED`로 종료하고 `VERSION_CONFLICT`는 입력 차단 후 `load_game`으로 재동기화한다. 이전 회차·낮은 버전의 응답은 적용하지 않는다.
- 공통 응답은 `success`, `request_id`, `save_version`, `result`, `state_changes`, `error_code`, `message`다. 변경과 새 버전·필수 기록·확정 응답을 함께 커밋한다. 내부 오류 코드는 API-01 §8의 공개 오류로 변환한다. 업무 거절은 변경을 되돌리고 오류 응답만 기록하며 예기치 않은 실패는 거래를 취소한다.
- 입력·잔액·권한 오류는 자동 재시도하지 않는다. 응답 유실 시 최초 인자와 시간 표본을 유지한다. 확정 거절 후 조건을 바꾸면 새 ID를 쓴다.
- 제약별 세부 명칭은 내부 사유다. 외부에는 API-01 §8에 따라 인자 오류는 `INVALID_REQUEST`, 진행 조건 위반은 `INVALID_GAME_STATE`, 장비·유물 불일치는 `INVALID_EQUIPMENT`·`INVALID_RELIC`으로 보낸다. 재화 부족·보관함 만석·상품 변경·강화 간격 위반은 각각의 전용 코드를 사용한다.

#### 0-3.4 기능별 저장 위치와 공개 호출

| 기능 | 담당 상태 | 공개 RPC |
| --- | --- | --- |
| Core | `profiles`, `active_sessions`, `game_runs`, `game_saves`, `save_backups`, `processed_requests` | `initialize_player`, `start_game`, `load_game`, `reset_game_data` |
| 재화 | `current_gold`, `current_ether`, 회차 통계 | 원인 거래에서 내부 함수 호출 |
| 장비·보관함 | `equipment_state`, `inventory_state` | `store_equipment`, `swap_equipment` |
| 유물·시너지 | `relic_state`, `pending_effects`, 도감 기록 | `move_relic`, 교체는 상점 구매에 포함 |
| 상점 | `shop_state` | `refresh_shop`, `toggle_shop_lock`, `purchase_relic` |
| 판매 | 장비 제거·보상·자동 갱신 | `sell_equipment`, `sell_equipment_batch` |
| 강화 | 단계·콤보·정지 상태, `player_progress`의 목표 | `enhance_equipment`, `enhance_final`, `update_target_level` |
| 버프·도감 | `destruction_buffs`, `codex_entries`, `player_progress` | 원인 거래 및 진행 정보 저장 |
| 게임 진행 | `play_state`, `ending_phase`, `game_runs`, `player_statistics` | `check_recovery`, `finish_run`, `update_play_state` |
| 분석 | `analytics_preferences` 및 DB-01 분석 7개 표 | 서버 직접 기록 및 `submit_events` |

기능별 내부 함수는 같은 거래의 최신 상태에서 담당 필드만 갱신한다. 다른 기능이 바꾼 JSONB를 오래된 사본으로 덮지 않는다. 유물 단독 제거·환급은 허용하지 않는다. 미정인 UI 동작과 슬롯 이동의 요청 형식은 API-01 후속 설계로 관리한다.

#### 0-3.5 기획 데이터

- 기획표 이름은 `balance_rules.rule_data`의 논리적 묶음과 DTO 구분이다. 아래 키·타입·행 수는 규칙 검증 기준이다. 물리 테이블은 DB-01을 따르고 기능별 테이블은 생성하지 않는다.
- `balance_version_id`, `system_type`, `content_id`, `rule_level` 조합으로 구분한다. 임시값 표시와 `asset_key`는 규칙에 둔다. 클라이언트는 읽기만 한다. 리소스는 `Assets/07_Data/` 카탈로그로 연결한다.
- `MasterDataManager`가 회차 진입 시 적용 버전을 확인하고 `MasterDataRepository`에서 해당 버전을 한 번 로드한다. 진행 중에는 변경하지 않는다. 이어하기는 기존 버전, 새 게임은 최신 활성 버전을 사용한다.

#### 0-3.6 저장과 복구

- 계정당 현재 저장은 `game_saves` 한 건이다. 일반 플레이어는 검증된 RPC로 접근한다. 중요 행동은 서버 확정 즉시 저장하고 시간·UI·튜토리얼·도감 읽음은 변경분만 5초마다 모아 저장한다. 탭 이탈·타이틀 이동·종료 시 추가 전송을 시도한다.
- 같은 회차에서 SB01~04, 계승 장비, 유물과 R12 적립분을 유지한다. 완전 재실행·새로고침은 B01~08만 제거한다. 같은 실행의 타이틀 복귀·탭 전환·재시도는 B와 SB 모두 유지한다. 새 회차와 게임 오버에서는 회차 효과를 초기화한다.
- 응답 대기 중 B02와 실제 시간은 정지한다. 진행이 멈춘 응답 대기는 전체·엔딩 시간에 최초 1초까지만 넣는다. 비활성·일시정지·+100 확정 이후는 제외한다.
- 선택적 분석은 참여 상태에서만 생성한다. 서버 결과는 서버에서, 클라이언트 전용 이벤트는 30건씩 전송한다. 분석 실패가 필수 저장을 취소하지 않게 한다.

#### 0-3.7 회차 상태

- `game_runs`는 회차별 UUID와 시작·종료 요약을 보존한다. 이어하기는 같은 ID, 새 회차는 새 ID다. 기존 진행 회차 교체는 확인한 ID·버전을 다시 검사하고 한 거래에서 마감과 생성을 처리한다.
- `start_game`은 도감 기반 성장 적용, 장비·재화·상점·효과 초기화와 첫 발견을 함께 처리한다. `_run_record_enhance`가 자동 판매 전에 최고 단계를 갱신한다. 모든 정산 후 ADR-011의 `_flow_evaluate`와 `_run_finish`가 종료와 통계를 한 번만 확정한다.
- `save_backups`에 직전 정상 상태 한 건을 유지한다. 계정 데이터 초기화 시 이전 세션·백업 복구를 차단한다.

#### 0-3.8 클라이언트 구조

- CORE-01에서 NuGet Supabase C#과 UnityWebRequest 전송으로 WebGL 인증 및 테스트 호출을 확인했다. 게임 RPC에는 §0-3.3을 적용한다.
- `Core`는 영문·숫자 4~16자 ID를 내부 인증 식별자로 변환한다. 가입 직후 로그인, 재실행 시 재인증, 실행 중 만료 갱신을 적용한다. 공개 설정은 CLAUDE.md의 `SupabaseApi.cs`와 publishable 키 규칙을 따른다.
- **비동기**: 모든 Repository·UseCase 메서드는 `UniTask`를 반환한다. UniTask는 OpenUPM/Git URL로 설치한다.
- **입력 잠금**: RPC 대기 중에는 해당 화면 입력을 막는다. 연출 중 입력 차단과 같은 장치를 쓴다.
- **Installer**: `GameScene`에 `GameInstaller` 하나. Repository → Manager → UseCase 순서로 만들고 UI에 주입한다. 로그인 씬을 따로 두면 `LoginInstaller`를 만든다.

#### 0-3.9 구현 순서

공통 기반 → 재화·장비·강화 선행 함수와 유물·시너지 → 버프·상점 → 판매·보관함·강화·도감 → 게임 진행과 통합 검증. 도감 데이터·등록·성장 함수는 상점·강화 통합 전에 준비한다.
강화 RPC가 다른 기능을 호출하므로 마지막에 통합한다. 판매와 보관함이 참조하는 강화 초기화·콤보 함수처럼 먼저 필요한 의존성은 소유 기능의 별도 선행 커밋으로 준비한다. 전체 기능 연결 후 새 회차와 미리보기를 검증한다.

### 0-4. 결과

- 서버가 확률과 재화를 검증한다. 요청 ID와 확정 응답을 함께 보관해 중복 소비·지급을 막는다.
- 유물 20종과 시너지 6종의 효과 로직이 Postgres 함수에 들어가 작업량이 크다. 표시용 C# 계산과 서버 SQL 계산이 둘 다 생겨 어긋날 수 있다. 강화 1회마다 네트워크 왕복이 생긴다.
- WebGL에서 재시도와 지연, 탭 비활성화, 새로고침을 검증한다. 지연 원본은 플레이 시간 상한과 별개로 측정한다.

## 1. 맥락

- 보관함은 활성 장비 1개 외에 장비 5개를 더 들고 있게 하는 회차 한정 공간이다(§2.1). 보관, 교체, 슬롯 이동, 보관 장비 판매, 자동 보관이 있다.
- 보관 한 번에 장비 위치, 신규 장비 생성, 강화 콤보가 함께 바뀐다(§4.5). 판매 후 보관은 판매 보상까지 한 처리 단위로 묶여 있다(§7.3).
- 기획서는 로컬에서 0.00초에 확정하고 0.2초(보관)·0.3초(교체) 연출을 하는 처리를 전제한다(§12.3, §12.5). §0은 모든 값 변경을 서버 RPC 한 트랜잭션으로 처리하도록 정했다(§0-3.2).
- 보관함은 `game_saves.inventory_state`에 장비 객체를 보존한다. 활성 장비는 `equipment_state`에만 둔다.
- 기획서 일부(§5.5~§5.7, §16.5)는 대성공으로 100강에 도달하는 경우를 다룬다. 인터뷰에서 100강은 99강 최종 강화로만 도달하도록 확정했다(I-09).

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 보관함 5칸, 보관 조건(`level > initial_level`), 수동 보관(버튼, 숫자키 1~5, 드래그), 보관 버튼의 빈 슬롯 수별 동작(§4.4) |
| 구현 | 활성 장비 교체(확인 팝업 필수), 보관함 내부 슬롯 이동·교환, 드래그 앤 드롭(§9.1 표 전체), 잘못된 드롭 복귀 |
| 구현 | 공간 부족 관리 화면(교체, 판매 후 보관, 취소), 판매 후 보관 단일 트랜잭션 |
| 구현 | 자동 보관용 내부 함수(강화 RPC가 호출), 첫 번째 빈 슬롯 탐색 |
| 구현 | 메인 슬롯 바, 상세 팝업(Tab), 선택·전체 선택, 보관 0.2초·교체 0.3초 연출, 입력 잠금 |
| 연동 | 보관 장비 개별·일괄 판매는 판매 기능의 `sell_equipment`와 `sell_equipment_batch`를 그대로 쓴다. 보관함은 UI와 선택 상태만 맡는다 |
| 구현 | B04·B07 귀속 해제와 경고, +99 재장착 시 입력 정지, 보관함 이용 중 B02 정지 |
| SYS-11 연동 | 게임 진행 가능 여부 확인(§4.5-12, §6.6-12, §13.3, SYS-11) |
| 제외 | 로컬 저장, `InventoryData` 직렬화(§15.3, §17) → §0-3.6으로 대체. 100강 장비 보관(I-09로 일어나지 않음) |

### 2.2 도메인 모델

열거형 (`Storage/4.Domain/`)

```cs
public enum StorageState { Idle, SelectingSlot, ConfirmingSwap, ManagingFull, Dragging, Requesting, Animating }
public enum StorageAction { None, Store, ConfirmSwap, MoveSlot, ReturnToOrigin, ShowUnavailable, OpenFullManagement, EnterSlotSelection }
public enum DragPoint { ActiveEquipment, StorageSlot, Anvil, Invalid }
```

Domain 클래스 (순수 C#, 표시와 버튼 활성화 판단용, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `StorageSlots` | 슬롯 5칸의 장비 ID 배열. 빈 슬롯 수, 첫 번째 빈 슬롯(§16.2), 가득 참 여부, 판매 가능 장비 목록(빈 슬롯·99강 제외, §8.3) |
| `StoreEligibility` | `level > initial_level` 이고 `level < 100`이면 보관 가능(§4.1, §16.1) |
| `SwapEligibility` | 활성 장비 보관 조건 충족, 대상 슬롯에 장비 있음(§6.2). 같은 조건을 쓰지만 안내 문구가 달라 따로 둔다 |
| `StoreButtonPolicy` | 빈 슬롯 0개 → `OpenFullManagement`, 1개 → `Store`, 2개 이상 → `EnterSlotSelection` (§4.4, §16.3) |
| `SlotShortcutPolicy` | 숫자키 대상 슬롯이 비었으면 `Store`, 장비가 있으면 `ConfirmSwap`, 조건 미충족이면 `ShowUnavailable` (§11, §16.4) |
| `DragDropResolver` | 시작 위치와 도착 위치로 `StorageAction` 결정. §9.1 표를 그대로 옮긴다 |
| `StorageViewModel` | 서버 상태에서 슬롯별 표시값(레벨, 등급 색상, 선택 여부)을 만든다(§10.1, §10.7) |

- 등급과 등급 색상은 장비 기능의 등급 판정을 쓴다(§10.2). 보관함에 따로 두지 않는다.
- 일괄 판매 선택 규칙(최대 5개, 99강 제외, 전설 이상 확인)은 판매 기능의 `BulkSaleSelection`을 쓴다. `StorageSlots`는 "전체 선택" 후보만 준다.

### 2.3 기획 데이터

`balance_rules`의 `equipment` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

`storage_config` (1행) → `StorageConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int 키 | 1 | |
| `slot_count` | int | 5 | 서버 검증과 UI 슬롯 수. 확장 미지원(§2.1) |
| `store_duration` | numeric | 0.2 | 클라이언트 전용 (§0-3.5, §12.2) |
| `swap_duration` | numeric | 0.3 | 클라이언트 전용 (§12.4) |
| `drag_return_duration` | numeric | 0.15 | 클라이언트 전용. 기획서 미정(§9.4), 임시값 |
| `drag_threshold_px` | int | 8 | 클라이언트 전용. 기획서 미정(§22), 임시값 |
| `is_placeholder` | boolean | true | 드래그 수치 2개가 임시값 |

- 보관·교체 연출의 세부 타임라인(§12.3, §12.5)은 연출 코드(Animation/Timeline)에 둔다. 테이블에는 총 시간만 둔다.
- 슬롯 단축키 매핑(1~5)은 `InputSystem_Actions`에 둔다. 테이블에 두지 않는다.

### 2.4 유저 데이터

`game_saves`의 `inventory_state` 배열에 슬롯 0~4와 보관 순서, 장비 UUID·종류·최초/현재/최고 단계, 외형·도전·보호 이력을 저장한다. 화면 단축키는 1~5다. 판매 후 빈 슬롯을 당기지 않는다.

- `_equipment_move`가 잠근 현재 저장에서 원본과 대상을 확인하고 두 위치를 함께 갱신한다. 각 UUID는 활성과 보관을 합쳐 한 번만 존재해야 한다. 보관은 최대 5개이고 슬롯 중복을 허용하지 않는다.
- 교환 중간 상태는 저장하지 않는다. 장비별 사용 이력을 유지하며 활성 장비 변경 시 `current_level`을 맞춘다. `start_game`은 빈 배열로 시작한다.

| 바뀌는 데이터 | 소유 기능 | 쓰는 내부 함수 |
| --- | --- | --- |
| 장비 위치 | 장비 | `_equipment_move` |
| 신규 활성 장비 | 장비 | `_equipment_create` |
| 강화 콤보 | 강화 | `_enhance_reset_combo` |
| 귀속 효과 | 버프 | `_buff_on_equipment_left` |
| 목표 강화 설정 | 강화 | 바꾸지 않는다(§6.7) |
| 판매 후 보관의 판매 보상 | 판매 | `_sell_core(…, 'stored', …)` |

### 2.5 서버 RPC / 내부 함수

#### 공개 RPC `store_equipment`

요청 payload에는 활성 장비 UUID(`equipment_id`), 대상 슬롯(`slot_index`)과 선택적인 선판매 장비 UUID(`sell_equipment_id`)를 포함한다.

- 수동 보관(§4.5)과 판매 후 보관(§7.3)을 함께 처리한다. `p_sell_equipment_id`가 있으면 판매 후 보관이다.
- 처리 순서
  1. §0-3.3에 따라 인증·세션·소유자를 확인하고 `processed_requests`에서 내용까지 일치하는 요청만 기존 결과를 반환한다.
  2. `_run_assert_in_progress`.
  3. `p_slot_index`가 0~4인지 확인한다.
  4. 잠근 현재 저장의 활성 장비 ID를 대조하고 `_equipment_is_profitable`로 최초 지급 단계 초과·100 미만을 확인한다.
  5. 판매 후 보관이면 대상 슬롯의 장비가 `p_sell_equipment_id`인지 확인하고 `_sell_core(auth.uid(), 'stored', array[p_sell_equipment_id])`를 호출한다. 판매 검증이 실패하면 전체를 롤백한다(§7.3 "판매 실패 시 보관 안 함").
  6. 일반 보관이면 대상 슬롯이 비었는지 확인한다.
  7. `_storage_store_active(auth.uid(), p_slot_index)` 호출.
  8. 응답을 `processed_requests`에 저장하고 돌려준다.

#### 공개 RPC `swap_equipment`

요청 payload에는 보관 슬롯(`slot_index`)과 기대 보관 장비 UUID(`equipment_id`)를 담는다.

- `p_equipment_id`는 클라이언트가 확인 팝업에서 본 보관 장비 ID다. 슬롯의 장비가 바뀌었으면 `EQUIPMENT_CHANGED`로 실패한다(§6.6-5, §18 "처리 대상 장비가 변경됨").
- 처리 순서
  1. 요청 ID 확인, `_run_assert_in_progress`.
  2. 현재 저장의 두 위치와 대상 UUID를 확인한다. 활성 장비가 `_equipment_is_profitable`을 만족해야 한다.
    3. `_buff_on_equipment_left`로 활성 장비의 B04·B07만 해제한다. `_equipment_move`에 활성 장비와 점유된 `storage, p_slot_index`를 전달하면 장비 함수가 한 번에 두 위치를 맞바꾼다.
  4. `_enhance_reset_combo(auth.uid())`로 콤보와 이전 장비의 입력 정지를 해제한다(§14.1). 새 활성 장비가 +99라면 같은 함수가 해당 ID로 입력 정지를 다시 설정한다. ‘최종 강화 도전’을 선택해야 강화할 수 있다(I-10).
  5. 신규 장비는 만들지 않는다(§6.1). 응답 저장 후 반환.

#### 보관함 내부 이동

STO-06은 [API-01](../data-save/api-fixed.md#보관함-내부-이동과-교환)의 `move_storage_slot`을 사용한다. payload에 `from_slot`, `to_slot`, `source_equipment_id`, `target_equipment_id`를 보낸다. 0~4번 칸과 양쪽 장비 인스턴스 UUID를 검사하며 빈 도착지는 명시적인 null이다. 클라이언트가 배열 전체를 제출할 수 없다.

공통 요청에서 본인 세션·회차·저장 버전과 재전송 여부를 확인한 뒤 `_storage_move_slot`을 한 번 호출한다. 요청 중에는 입력을 막고 성공한 응답의 장비 스냅샷으로만 위치를 바꾼다. 거절·취소되면 드래그 이미지를 원위치로 돌린다. 대기 중 상태가 다시 로드됐다면 늦은 응답으로 덮지 않는다.

- `p_from_slot`에 장비가 있어야 한다. `p_to_slot`이 비었으면 이동, 장비가 있으면 두 장비 위치를 교환한다(§9.3).
- 같은 슬롯이면 `SAME_SLOT`. 클라이언트는 같은 슬롯 드롭을 RPC 없이 복귀 처리한다(§9.1).
- 콤보, 재화, 활성 장비, 목표 강화는 바꾸지 않는다(§9.3, §14.1).

#### 내부 함수 `_storage_store_active`

```sql
_storage_store_active(p_user uuid, p_slot_index int) returns jsonb
```

- 호출처: `store_equipment`, `enhance_equipment`(자동 보관).
- `_buff_on_equipment_left`로 해당 장비의 B04·B07만 종료하고 `_equipment_move(p_user, id, 'storage', p_slot_index)`로 활성 장비를 옮긴 뒤 `_equipment_create(p_user, null)`로 새 장비를 지급한다. `_enhance_reset_combo(p_user)`로 콤보와 이전 장비의 입력 정지를 초기화한다(§4.5-6~8).
- 반환: `stored_equipment_id`, `slot_index`, `new_equipment_id`.

#### 내부 함수 `_storage_first_empty_slot`

```sql
_storage_first_empty_slot(p_user uuid) returns int  -- 없으면 null
```

- 0번부터 차례로 찾아 처음 빈 슬롯을 돌려준다(§5.3, §16.2).

#### 자동 보관 (강화 RPC 안에서)

- 조건 판정(§5.2의 목표 통과, `initial_level < after_level < 99`)은 강화 RPC가 한다. 99강이면 자동 보관·자동 판매를 하지 않는다(I-10).
- 강화 RPC는 `_storage_first_empty_slot`이 슬롯을 주면 `_storage_store_active`를, null이면 `_sell_core(p_user, 'auto', …)`를 호출한다(§5.4). 강화 결과와 같은 트랜잭션이다.

#### 응답 (§0-3.3 공통 형식)

| 위치 | 필드 | 설명 |
| --- | --- | --- |
| `result` | `action` | `store`, `sell_and_store`, `swap`, `move` |
| `result` | `stored_equipment_id`, `slot_index` | 보관된 장비와 슬롯 |
| `result` | `new_equipment_id` | 신규 활성 장비 ID 또는 null |
| `result` | `is_combo_reset` | 콤보 초기화 여부 |
| `result` | `sale` | 판매 후 보관일 때 `_sell_core` 결과(판매 ADR 응답의 `result`와 같은 모양) |
| `state_changes` | `active_equipment`, `storage` | 활성 장비와 슬롯 5칸 |
| `state_changes` | `enhance` | 활성 장비 변경 시 콤보, `paused_equipment_id`, 다음 강화 `preview` |
| `state_changes` | `buffs` | 활성 장비 변경 후 남은 효과 |
| `result` | `buff_events[]` | 보관·교체로 종료된 귀속 효과 |
| `state_changes` | `currency`, `relics`, `shop` | 판매 후 보관일 때만 |

#### 내부 판정 사유와 공개 오류

| 코드 | 조건 |
| --- | --- |
| `INVALID_GAME_STATE` | 회차가 진행 중이 아님 |
| `INVALID_SLOT_INDEX` | 슬롯 번호가 0~4가 아님 (§18 "존재하지 않는 슬롯") |
| `SAME_SLOT` | 이동 출발과 도착이 같음 |
| `NO_ACTIVE_EQUIPMENT` | 활성 장비가 없음 |
| `NOT_STORABLE` | 활성 장비가 `current_level <= initial_level`이거나 100강(§4.6, §6.2) |
| `LEVEL_NOT_STORABLE` | 100강 (방어용, I-09로 정상 흐름에서는 없음) |
| `SLOT_OCCUPIED` | 보관 대상 슬롯에 장비가 있음 |
| `SLOT_EMPTY` | 교체·이동 출발 슬롯이 비어 있음 (§18 "빈 슬롯 교체 요청") |
| `EQUIPMENT_CHANGED` | 교체 대상 또는 판매 대상이 슬롯의 장비와 다름 |
| 판매 실패 코드 | 판매 후 보관에서도 `_sell_core`의 내부 사유를 API-01 오류로 변환한다. |

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §17.2 수동 보관, 교체, 슬롯 이동 | 각 RPC 트랜잭션 하나 |
| §17.2 자동 보관 | `enhance_equipment` 트랜잭션 안의 `_storage_store_active`. 강화 결과와 함께 확정 |
| §17.2 보관 장비 판매, 일괄 판매 | `sell_equipment` 또는 `sell_equipment_batch` 거래 (ADR-003) |
| §7.3, §17.2 판매 후 보관 통합 저장 | `store_equipment(p_sell_equipment_id)` 트랜잭션 하나 |
| §17.2 보관 취소, 드래그 취소, 팝업 열고 닫기 | RPC를 부르지 않는다 |
| §17.3 저장 제외(선택, 드래그, 팝업 상태) | 클라이언트 메모리에만 둔다 |
| §17.4 확정 후 연출, 강제 종료 복구 | 응답 `await` 후 연출. 재접속 시 `load_game`으로 복원. 재시도는 같은 요청 ID(I-07) |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `StorageSlotBarView` | 메인 화면 슬롯 5칸(이미지, 단계, 등급 테두리, 슬롯 번호), 보관 버튼, 숫자키 1~5 입력(§10.1, §11) |
| UI | `StorageSlotView` | 슬롯 하나의 시각 상태(빈 슬롯, 선택, 보관 가능 강조, 드래그 원본, §10.7) |
| UI | `StorageDetailPopup` | Tab 또는 버튼으로 열기. 슬롯 선택·해제, 전체 선택, 상세 정보(이름, 단계, 등급, 판매가, 에테르), 교체·판매 버튼(§10.3~§10.6) |
| UI | `StorageSwapConfirmPopup` | 양쪽 장비 이미지·이름·단계·등급, 콤보 초기화 안내(콤보가 있을 때만, §6.5), 해당할 때만 B04·B07 해제 안내 |
| UI | `StorageFullPopup` | 공간 부족 시 교체 / 판매 후 보관 / 취소 선택(§7.1, §7.2) |
| UI | `StorageDragController` | 드래그 시작·추적·드롭, 원래 위치 복귀 애니메이션(§9) |
| UI | `StorageEffectView` | 보관 0.2초, 교체 0.3초 연출(§12) |
| UseCase | `StoreEquipmentUseCase` | 수동 보관 흐름: 조건 확인 → RPC → 결과 반영 → 연출 요청 |
| UseCase | `SellAndStoreUseCase` | 판매 확인 등급 조회(판매 `GetSalePreviewUseCase`) → `store_equipment(p_sell_equipment_id)` |
| UseCase | `SwapEquipmentUseCase` | 교체 흐름 |
| UseCase | `MoveStorageSlotUseCase` | 슬롯 이동·교환 흐름 |
| UseCase | `ResolveStorageInputUseCase` | 버튼, 숫자키, 드롭 입력을 `StorageAction`으로 바꿈(Domain 정책 호출) |
| Manager | `StorageManager` | 슬롯 상태와 `StorageState` 보관, `StorageConfigDto` 보관, Domain 호출, `StorageRepository` 호출, 서버 상태 반영 |
| Domain | 2.2의 클래스와 DTO | `StorageConfigDto`, `StorageResponseDto`, `StorageResultDto` |
| Repository | `StorageRepository` | `store_equipment`, `swap_equipment`, `move_storage_slot`을 연결한다. |

- 응답 반영: UseCase가 응답의 `state_changes`를 `EquipmentManager`, `StorageManager`, `EnhanceManager`에 넘긴다. 판매 후 보관이면 `CurrencyManager`, `RelicManager`, `ShopManager`에도 넘기고, 판매 연출은 `SellManager`로 `SaleSummary`를 만들어 요청한다.
- 자동 보관 결과는 `EnhanceUseCase`가 강화 응답 안의 보관 결과를 `StorageManager`에 반영하고 `StorageEffectView`에 연출을 요청한다.
- 보관 장비 개별·일괄 판매 버튼은 판매 기능의 `SellStoredEquipmentUseCase`, `BulkSellUseCase`를 호출한다(ADR-003).
- 입력 잠금: `StorageState`가 `Requesting` 또는 `Animating`이면 강화, 판매, 보관, 교체, 드래그, 보관함 팝업, 상점, 유물, 목표 강화 설정 입력을 막는다(§12.7, §0-3.8). `Dragging` 중에는 강화와 판매 입력을 막는다(§9.2). 입력 예약은 하지 않는다.
- 입력 범위: 메인 화면과 상세 팝업은 다른 Action Map을 쓴다(§11). 팝업이 열린 동안 메인 화면의 강화·판매 입력을 막는다(§10.3).
- `InputSystem_Actions`에 `StorageSlot1`~`StorageSlot5`(숫자키), `Store`, `OpenStorage`(Tab) 액션을 추가한다.
- 응답 대기 중에는 입력만 막고, 응답을 받은 뒤 연출을 시작한다(보관 0.2초, 교체 0.3초는 응답 시점부터).
- 일시 오류에만 I-07을 적용한다. 보관 자격 거절은 안내하고 장비 불일치는 `load_game`으로 상태를 다시 받는다.
- 참조 방향: `UI/Storage` → `Storage` UseCase → `StorageManager`, `EquipmentManager`, `EnhanceManager`, `SellManager`, `CurrencyManager`, `RelicManager`, `ShopManager` → 각 Domain. `StorageRepository`는 `StorageManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §5.5, §5.6 | 강화 결과 100강이면 엔딩 진입 분기 | 일반 강화 결과는 최대 99강. 분기에서 100강 경로를 빼고 99강 → 활성 장비 유지만 둔다 | I-09 |
| §5.7 | `+97 / 목표 +98 / 결과 +100 → 엔딩 진입` 행 | 이 행은 일어나지 않는다. 같은 입력은 결과 최대 +99 → 활성 장비 유지 | I-09 |
| §16.5 | `afterLevel >= 100`이면 `EnterEnding()` | 자동 보관 판정에서 100강 분기를 두지 않는다. 100강은 최종 강화 성공으로만 생기고, 그때 강화 RPC가 회차를 `cleared`로 바꾼다 | I-09, §0-3.7 |
| §4.2, §7.4, §18 | 100강 보관 불가, 엔딩 우선 | 서버에 `LEVEL_NOT_STORABLE` 방어 검사만 둔다. 클리어 후에는 `_run_assert_in_progress`가 먼저 막는다 | I-09 |
| §4.5-5, §6.5, §6.6-6 | 장비 귀속 일시 버프 제거와 경고 문구 | 기존 확인창에 실제 해제 대상만 표시한다. 취소·실패 시 보존한다 | 확정본 §3 |
| §4.5-12, §6.6-12, §13.3 | 게임 진행 가능 여부 | 보관·교체 거래의 최종 상태에서 확인 | ADR-011 |
| §4.5-9, §12.3, §12.5 | 0.00초에 확정·저장 후 연출 | RPC 응답을 기다린 뒤 연출. 대기 중 입력 잠금 | §0-3.6, I-03과 같은 방식 |
| §7.3 | 판매 후 보관을 하나의 처리 단위로 | `store_equipment`에 `p_sell_equipment_id`를 넘겨 한 트랜잭션으로 처리. 판매 계산은 `_sell_core`를 재사용 | 판매 규칙을 한곳에 둠 |
| §6.6-5, §18 | 확인 후 상태 재확인, 대상 변경 시 취소 | `swap_equipment`에 `p_equipment_id`를 넘겨 서버가 비교. 다르면 `EQUIPMENT_CHANGED` 후 상태 재수신 | 서버가 원본 |
| §15.1, §15.3 | 슬롯 저장 | `inventory_state`에 슬롯과 장비를 저장한다. 선택·드래그·팝업은 제외한다. | DB-01 |
| §15.4 | `AutoStoreEquipment`, `SellAndStore` 등 클라이언트 기능 | 자동 보관은 강화 RPC 안의 `_storage_store_active`, 판매 후 보관은 `store_equipment` | 판정을 서버로 이동 |
| §17 | 로컬 저장 | Supabase RPC 트랜잭션만 사용 | §0-3.6, I-01 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 100강 도달 | 99강 최종 강화로만. 자동 보관 판정에 100강 분기 없음 | I-09 |
| 99강 도달·재장착 | 자동 보관·자동 판매 모두 하지 않고 강화 입력을 멈춘다. 수동 보관·교체·개별 판매(특별 경고)는 허용 | I-10, §5.5 |
| 보관·교체 응답 지연 | 응답을 기다린 뒤 연출. 대기 중 입력 잠금 | I-03 방식, §0-3.8 |
| B02 | 보관함 이용·교체 확인·보관 및 교체 연출 중 정지한다. 마지막 정지 사유 해제 후 재개한다 | 확정본 §3 |
| 네트워크 실패 | 일시 오류만 동일 ID로 최대 3회 재시도 후 수동 복구 | I-07 |
| 회차 종료 | 새 회차 시작 시 보관함은 장비와 함께 비워진다 | I-08 |
| 장비 귀속 버프 | 보관·교체로 떠난 장비의 B04·B07은 다시 꺼내도 복구하지 않는다. 보관 슬롯 이동에는 영향이 없다 | 확정본 §3 |
| 드래그 복귀 시간, 감지 거리 | 임시값(0.15초, 8px), `is_placeholder = true` | §22 구현안 |
| 판매 후 보관의 판매 보상 | 판매 기능 규칙 그대로(유물 효과, 에테르, 상점 자동 갱신 포함). 신규 장비 생성·콤보 초기화는 보관 쪽에서 한 번만 | §7.3, ADR-003 |

## 3. 결과

- 장점
  - 이동 직후 UUID와 슬롯 중복을 서버에서 검사하므로 실패 시 전체 교환을 되돌릴 수 있다.
  - 수동 보관과 자동 보관이 `_storage_store_active` 하나를 쓴다. 신규 장비 생성·콤보 초기화 규칙이 한곳에 있다.
  - 판매 후 보관이 한 트랜잭션이라 "판매만 되고 보관이 안 된" 상태가 생기지 않는다(§7.3).
- 단점
  - 보관·교체·슬롯 이동마다 네트워크 왕복이 생긴다. 슬롯 이동처럼 값이 안 바뀌는 조작도 RPC를 거친다.
  - 보관 배열과 활성 장비가 같은 형식을 쓰므로 장비 기능의 검증 함수를 먼저 구현한다.
- 위험
  - 임시 교환 결과는 공개하지 않는다. 최종 장비 UUID·슬롯 중복 검사 실패 시 전체 원복을 확인한다.
  - 드래그 중 서버 상태가 바뀌는 일(다른 탭 등)은 응답의 실패 코드로만 알 수 있다. 실패 시 상태를 다시 받는 처리를 빠뜨리면 UI가 어긋난다.

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 게임 진행 가능 여부 확인 | §13.3 확인 항목 6개, 보관 후 판정 | 게임 진행 (SYS-11) |
| 팝업 닫기·선택 취소 단축키 | Esc 등 | UI 상세 기획 |
| 드래그 수치, 연출 세부 타이밍 | `storage_config` 임시값 교체 | 게임필 테스트 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 보관·꺼내기·교체·슬롯 이동은 도감 등록을 발생시키지 않으며 기존 영구 기록을 보존한다. 신규 지급과 계승 장비도 최초 +0 예외 외에는 자동 등록하지 않는다.
- 직접 강화 후 자동 보관·판매가 발생하면 강화 결과에 대한 도감 등록을 먼저 같은 거래에서 확정한다. 보관 취소·실패와 장비 재장착에 따른 중복 보상이 없는지 검증한다.

## LOG-01 분석 연동

서버가 보관·교체·자동 보관을 확정하고 클라이언트는 열람·체류를 전송한다. 취소한 드래그는 거래로 집계하지 않는다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## 게임필 연동 · 보관과 교체

StorageEffectView는 승인한 장비와 슬롯의 좌표로 이동한다. 기존 보관 0.2초·교체 0.3초에 맞춘다. 판매 후 보관은 판매된 칸만 비운 다음 새 장비를 표시한다. 일괄 판매 효과와 잔액 반영은 판매 흐름에 한 번 위임한다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
