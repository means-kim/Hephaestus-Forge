# ADR-002. 장비 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-02 v1.1) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 장비는 강화 대상인 검 하나하나의 상태(단계, 최초 지급 단계, 최고 단계, 기록)를 가진다. 이름·외형·등급은 현재 단계로 정해지는 공통 정의다(§3.2, §15.6).
- 장비가 `equipment_state`와 `inventory_state`의 장비 객체를 관리한다. 강화·판매·보관·파괴 계승은 동일한 장비 내부 함수를 호출한다.
- 기획서 §15.1의 장비 정의 데이터는 Sprite·Prefab 같은 Unity 에셋 참조와 수치·문구가 섞여 있다. §0-3.5는 수치와 문구는 Supabase에, 에셋은 `asset_key` + ScriptableObject 카탈로그로 나누도록 정했다.
- 도감(§13)은 ADR-010의 등록 범위를 적용한다. 대성공으로 100강에 도달하는 경로는 인터뷰로 없앴다(I-09).

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 장비 정의 21종, 등급 7종, 외형 인덱스 `⌊L/5⌋`, 단계 하락 시 외형·등급 복귀(§6, §7, §8) |
| 구현 | 장비 인스턴스 생성(§5), 시작 단계 계산과 10강 제한, 고유 ID, 최초 지급·현재·최고 단계, 외형 최초 도달·특수 강화 도전·보호 사용 기록 |
| 구현 | 장비 제거(판매·파괴), 위치(활성/보관함 슬롯) 저장, 활성 1개 + 보관 5개 제약(§3.1, §15.8) |
| 구현 | 장비 표시: 이름, 등급 색상, 스프라이트, 오라·파티클, 동일 구간 발광·오라 증가(§10), 신규 장비 지급 연출(§5.5) |
| 구현 | 초심(EQ-021) 표시와 최종 진화 연출(§14.4, §14.5). 엔딩 문구(§14.6)는 Core 결과 화면이 보여 준다 |
| 다른 ADR | 판매 판정·가격(ADR-003), 보관·교체·자동 보관 RPC(보관함 ADR), 강화 결과 반영(ADR-001) |
| 연동 | DB-01 §9의 장비·보관함 JSONB와 SYS-12 복구를 적용한다. |

### 2.2 도메인 모델

열거형 (`Equipment/4.Domain/`)

```cs
public enum EquipmentGrade { Common, Uncommon, Rare, Epic, Legendary, Mythic, Transcendent }
public enum EquipmentLocation { Active, Storage }
```

- 기획서 §15.5 `EquipmentState` 7개 중 서버에 남는 것은 위치(`Active`, `Stored`)뿐이다. `Sold`, `Destroyed`는 장비 객체 제거, `Completed`는 `current_level = 100`, `Created`, `Enhancing`은 클라이언트 연출 상태다(2.8).

Domain 클래스 (순수 C#)

| 클래스 | 책임 |
| --- | --- |
| `EquipmentInstance` | 인스턴스 값(ID, 위치, 슬롯, 최초·현재·최고 단계, 기록 목록). 서버 DTO에서 만든다. 변경 메서드 없음(서버 응답으로 교체) |
| `EquipmentAppearanceResolver` | 단계 → 외형 인덱스 `L / 5`(정수 나눗셈, 100 → 20), 정의, 등급(§6.2, §7.1) |
| `EquipmentGlowCalculator` | `Progress = (L mod 5) / 4`, `Emission = Base × (1 + 0.4 × Progress)`, `AuraScale = Base × (1 + 0.2 × Progress)`(§10.2). 희귀 이상에만 적용, 초월 제외. 계수는 기획 데이터 |
| `EquipmentEvolutionDiff` | 강화 전후 단계로 외형 변경·등급 변경 여부 계산(연출 예고용). 최초 도달 여부는 서버 응답을 따른다. 서버의 첫 도달·특수 경계 목록을 받아 `EquipmentEffect`를 고른다 |
| `EquipmentActionPolicy` | 상태별 행동 가능 여부(§4.3): 100강은 강화·판매·보관·교체 불가, 보관 장비는 강화 불가 |
| `FinalEvolutionTimeline` | 최종 진화 7초를 구간과 진행률로 나눈다(§14.5) |

- 정상 판매 판정(`CurrentLevel > InitialLevel`, §11.1)은 판매 Domain의 `SaleKindJudge`가 맡는다(ADR-003). 장비 Domain에 같은 계산을 두지 않는다.

### 2.3 기획 데이터

`balance_rules`의 `equipment` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

`equipment_definitions` (21행) → `EquipmentDefinitionDto` (기획서 §8.1, §8.2, §9, §15.1)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `equipment_id` | text 키 | `EQ-001` ~ `EQ-021` |
| `appearance_index` | int unique | 0~20 |
| `required_level` | int | 0, 5, …, 95, 100 |
| `name` | text | 낡은 철검 … 초심(初心) |
| `name_en` | text null | Hrunting 등(§9.5~9.7). 없으면 null |
| `grade` | text | `common` … `transcendent` (`equipment_grades` 참조) |
| `motif` | text | 디자인 모티브(§8.1) |
| `main_color`, `visual_feature` | text | §8.2 디자인 명세(아트 참고용, 게임에서 쓰지 않음) |
| `description` | text | 도감 설명(§9). ADR-010의 공개 정책을 따른다 |
| `asset_key` | text | 카탈로그 조회 키. EQ-021은 EQ-001과 같은 스프라이트를 가리킨다(§14.3) |
| `display_scale` | numeric | 화면 크기(§10.3). 임시값 |
| `base_emission` | numeric | 기본 발광(§10.2). 임시값, 일반·고급은 0 |
| `is_placeholder` | boolean | `display_scale`, `base_emission`이 임시값이면 true |

`equipment_grades` (7행) → `EquipmentGradeDto` (기획서 §7, §15.3)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `grade` | text 키 | `common`, `uncommon`, `rare`, `epic`, `legendary`, `mythic`, `transcendent` |
| `display_name` | text | 일반 … 초월 |
| `sort_order` | int | 0~6 |
| `min_level`, `max_level` | int | 0–4, 5–14, 15–29, 30–49, 50–74, 75–99, 100–100 |
| `color_hex` | text | §7.3 (`#929292` … `#FFF3C4`) |
| `enable_aura` | boolean | 희귀 이상 true(§10.1) |
| `frame_asset_key` | text | 아이콘 테두리 카탈로그 키 |

- 등급별 판매 배율(§7.5, §15.3 `sellMultiplier`)은 넣지 않는다. 판매 `sell_price_table.grade_multiplier`가 원본이다(ADR-003 2.3).

`equipment_config` (1행) → `EquipmentConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int 키 | 1 | |
| `min_level`, `max_level` | int | 0, 100 | |
| `base_initial_level` | int | 0 | L_base |
| `max_initial_level` | int | 10 | 일반 지급 상한(§5.2) |
| `appearance_interval` | int | 5 | 외형 변화 주기 |
| `glow_emission_gain` | numeric | 0.4 | 클라이언트 전용(§10.2 제안) |
| `glow_scale_gain` | numeric | 0.2 | 클라이언트 전용 |
| `new_equipment_duration` | numeric | 0.25 | 클라이언트 전용(§5.5 0.2~0.3초 제안의 중간값) |

에셋 카탈로그 (§0-3.5)

- `EquipmentVisualCatalog` (ScriptableObject, `Assets/07_Data/Equipment/EquipmentVisualCatalog.asset`): `asset_key` → 스프라이트, 오라 프리팹, 파티클 프리팹. `frame_asset_key` → 테두리 스프라이트. 초심 전용 공간 왜곡·최종 진화 연출 프리팹도 여기에 둔다(§19.3).
- 최종 아트가 나올 때까지 오라, 파티클, 공간 왜곡, 테두리는 임시 그림이다. 장비 스프라이트 20종은 `Assets/03_Sprite/Equipment/E01~E20`을 쓴다. 공간 왜곡은 화면을 실제로 일그러뜨리지 않고 고리와 빛으로 대신한다. 효과음은 `AudioSource`만 두고 비워 둔다.
- 카탈로그에는 수치를 넣지 않는다. 크기·발광 수치는 `equipment_definitions`에서 온다.
- 카탈로그 클래스는 UI만 쓰므로 `Assets/01_Script/UI/Equipment/`에 둔다(2.9).

### 2.4 유저 데이터

`EquipmentInstanceDto`는 활성 객체 또는 보관 배열 원소에서 복원한다. 아래 타입은 JSONB 검증 기준이다.

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `instance_id` | UUID | 서버 생성. 진화·교체 시 유지한다. |
| `equipment_id` | text | 장비 종류 ID. 장비 개체를 가리키는 UUID와 구분한다. |
| `slot_index`, `stored_order` | int | 보관 중에만 0~4의 슬롯과 보관 순서를 기록한다. |
| `initial_level` | int | 최초 지급 단계. 생성 후 바꾸지 않는다(§5.4) |
| `current_level` | int | 0~100 |
| `highest_level` | int | 이 장비의 최고 단계 |
| `evolution_history` | int[] | 최초 도달한 외형 인덱스 |
| `special_attempt_history` | int[] | 최초 도전·통과한 10단위 경계(10, 20, …) |
| `protection_history` | text[] | 이 장비에서 발동한 보호 유물 ID(사용마다 1개) |
| `used_effects` | text[] | 이 장비에 이미 쓴 효과 ID. 예: `["R19"]`. 같은 장비에서 다시 발동하지 않게 한다 |
| `created_at`, `updated_at` | timestamptz | |

- 진행 중 활성 장비는 1개이고 보관은 최대 5개다. 잠긴 현재 저장에서 두 위치 간 UUID 중복, 슬롯 범위·중복, 0~100 단계와 최고 단계의 일관성을 최종 검증한다. `game_saves`의 지연 제약 트리거 `check_equipment`가 커밋 직전에 검사하고, 어긋나면 거래 전체를 취소한다.
- 위치는 저장된 곳으로 구분하므로 `location`을 따로 저장하지 않는다. 활성 장비가 잠시 없을 때 `equipment_state`는 `{}`이다.
- 장비 위치를 바꿀 때 `_equipment_move`가 귀속 효과와 이력을 보존한다. 판매·파괴 시에는 제거된 UUID에 속한 R19 사용 기록과 SB04를 같은 거래에서 정리한다. 장비의 `used_effects`는 기능별 사용 기록을 보존한다.
- 새 회차에 `start_game`이 `_equipment_init_run(p_user)`을 호출한다. 이 함수는 이전 회차의 장비(클리어 장비 포함)를 정리하고 `_equipment_create(p_user, null)`로 첫 장비를 만든다. `run_statistics.is_equipment_initialized`로 회차당 한 번만 실행하고, 다시 부르면 `EQUIPMENT_ALREADY_INITIALIZED`로 거절한다. 진행 중 장비 삭제와 구분한다(I-08).

### 2.5 서버 RPC / 내부 함수

장비는 공개 RPC가 없다(§0-3.4). 장비 상태는 다른 기능의 RPC 응답과 `load_game`으로만 클라이언트에 간다.

#### 내부 함수 `_equipment_create`

```sql
_equipment_create(p_user uuid, p_inherited_level int default null) returns jsonb
```

- `_equipment_init_run`, 일반·최종 강화(파괴), `_sell_core`(활성·자동 판매), `_storage_store_active`(수동·자동 보관)가 호출한다(§5.1).
- 처리 순서 (§5.3)
  1. 이미 활성 장비가 있으면 예외(`ACTIVE_EQUIPMENT_EXISTS`). 호출자가 먼저 제거·이동한다.
  2. 시작 단계
     - `p_inherited_level`이 있으면(시너지 S05 파괴 계승) 그 값을 쓴다. 상한(+49)은 시너지 기능이 계산해서 넘긴다.
     - 일반 지급과 S05 계승은 `_equipment_initial_level(p_user)`의 기본값을 공유한다. 이 함수는 `clamp(base_initial_level + L_relic + L_dex, 0, max_initial_level)`을 반환한다. `L_relic`은 `_relic_modifiers(p_user, 'equipment_create')`의 `initial_level_bonus`, `L_dex = 0`이다(ADR-010에서 시작 단계 성장을 제외).
  3. `equipment_state`에 `initial_level = current_level = highest_level = 시작 단계`, `evolution_history = {시작 단계 / 5}`로 생성한다. 나머지 기록은 빈 배열이다(§5.4).
  4. `_equipment_snapshot` 형식의 jsonb를 돌려준다.
- 유물 잔여 횟수, 시너지 기록, 영구 데이터는 건드리지 않는다(§5.4 끝, §15.8).

#### 내부 함수 `_equipment_delete`

```sql
_equipment_delete(p_user uuid, p_equipment_ids uuid[]) returns void
```

- 호출처: `_sell_core`, 일반·최종 강화(실제 파괴). 실제 파괴 시 기존 파괴 버프를 모두 지우고, 판매 시 해당 장비의 B04·B07만 해제한 뒤 삭제한다. 귀속된 SB04는 장비 삭제와 함께 종료한다.
- UUID가 모두 현재 회차 소유인지 검사한다. 누락 시 `INVALID_EQUIPMENT`로 거절한다. 제거할 때 대응하는 사용·보호 기록도 지운다.
- 100강 장비는 지우지 않는다(예외 `LEVEL_NOT_REMOVABLE`, EQ-EX-17).

#### 내부 함수 `_equipment_is_profitable`

```sql
_equipment_is_profitable(p_user uuid, p_equipment_id uuid) returns boolean
```

- `current_level > initial_level` 그리고 `current_level < 100`(§11.1). 판매의 정상/무상 판정과 강화의 자동 보관 조건 `L_after > L_initial`(§12.5)이 같은 함수를 쓴다.

#### 단계·위치 변경과 상태 조회

```sql
_equipment_apply_enhance(p_user uuid, p_equipment_id uuid, p_from_level int, p_to_level int, p_protection_relic text) returns jsonb
_equipment_move(p_user uuid, p_equipment_id uuid, p_location text, p_slot_index int) returns void
_equipment_snapshot(p_user uuid) returns jsonb
```

- `_equipment_apply_enhance` (호출처: 일반·최종 강화)
  - `current_level = p_to_level`, `highest_level = greatest(highest_level, p_to_level)`(§13.3).
  - 상승이면 `p_from_level / 5 + 1` ~ `p_to_level / 5` 인덱스 중 `evolution_history`에 없는 것을 추가하고 `first_reached_indices`로 돌려준다(§6.1, §10.2, EQ-TC-15). 하락은 기록하지 않는다.
  - 10단위 경계: 시도 전 단계가 `10k − 1`이면 경계 `10k`를, 상승으로 통과한 경계도 함께 `special_attempt_history`에 없을 때 추가하고 돌려준다(강화 §10.3).
  - `p_protection_relic`이 있으면 표시 이력에 추가한다. R19 사용 여부는 같은 UUID의 `used_effects`에서 확인한다.
  - 활성 장비만 받는다. `p_from_level`이 저장된 단계와 다르거나 99강이 아닌 장비를 100강으로 올리면 `INVALID_ENHANCE_LEVEL`로 거절한다.
  - 반환: `appearance_changed`, `grade_changed`, `first_reached_indices[]`, `special_boundaries[]`, `snapshot`(`_equipment_snapshot` 형식).
- `_equipment_move`는 보관·교체 및 보관함 내부 이동 처리에서 호출한다.
  - 위치와 슬롯만 바꾼다. 단계·기록은 그대로다(§12.3). 100강은 보관 불가(예외 `LEVEL_NOT_STORABLE`, §12.1).
  - 목적지에 다른 장비가 있으면 한 번의 호출로 두 장비의 자리를 바꾼다. 활성 자리와 슬롯, 슬롯과 슬롯이 모두 같다. 보관 배열은 최대 5개라 한 장비씩 옮길 수 없다. 이미 목적지에 있는 장비는 그대로 두므로 두 장비를 한 번씩 지정해도 결과가 같다.
  - 빈 슬롯에만 보관해야 하면 부르는 기능이 먼저 확인한다. 활성 자리에서 온 장비는 `stored_order`의 맨 뒤가 되고, 슬롯끼리 옮길 때는 순서를 유지한다. `active`이면 `p_slot_index`는 쓰지 않는다.
  - 보관·교체 호출자가 이동 전 활성 장비의 B04·B07을 해제한다. 보관 슬롯끼리 이동할 때는 해제하지 않는다.
- `_equipment_snapshot`: 활성 장비와 보관함 장비 목록을 응답 `state_changes.active_equipment`, `state_changes.storage` 형식으로 만든다. `active_equipment`는 장비 객체 또는 null이고, `storage`는 슬롯 0~4 순서의 5칸 배열이며 빈 칸은 null이다. 두 값은 늘 함께 보낸다. 모든 RPC가 같은 모양을 쓴다(§0-3.3).

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §5.3 생성 처리(최초 지급 단계 저장) | 생성을 일으킨 RPC(새 회차·강화·판매·보관) 트랜잭션 안의 `_equipment_create` |
| §12.4 교체 후 데이터 자동 저장 | `swap_equipment` 트랜잭션(보관함 ADR) |
| §15.7 저장 범위 | 장비 객체의 상태만 저장한다. 이름·등급·판매가·비용·확률은 회차 밸런스와 미리보기에서 계산한다. |
| §15.8 생성·제거 결과 자동 저장 | 생성·제거가 그 행동의 RPC와 같은 트랜잭션. 중간 상태가 남지 않는다 |
| EQ-EX-25 재접속 | `load_game`의 `_equipment_snapshot`으로 활성·보관 장비 복원 |
| §5.5 지급 연출 | 응답 `await` 후 연출(§0-3.6) |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `EquipmentView` | 모루 위 활성 장비: 스프라이트, 크기, 오라·파티클, 발광(§10). 외형 인덱스가 바뀌면 교체 |
| UI | `EquipmentNameplateView` | 이름, 단계, 등급 이름·색상(§7.4, §15.1 강화) |
| UI | `NewEquipmentEffectView` | 신규 장비 등장: 낙하, 착지 반동, 불꽃, 효과음(§5.5). 판매 뒤에는 판매 연출과 함께 0.2초 안 |
| UI | `EvolutionEffectView` | 외형 최초 도달 연출. 10강 특수 연출과 겹치면 재생하지 않는다(§6.5) |
| UI | `FinalEvolutionCinematicView` | 초심 최종 진화 7초 시퀀스(§14.4, §14.5). 끝나면 Core 결과 화면으로 넘긴다 |
| UI | `EquipmentVisualCatalog` | ScriptableObject. `asset_key` → 에셋 |
| UseCase | `GetActiveEquipmentDisplayUseCase` | 활성 장비 표시 값(정의, 등급, 발광·오라 배율, 에셋 키) |
| UseCase | `GetStoredEquipmentDisplayUseCase` | 보관함 슬롯별 표시 값. 보관함 UI가 쓴다 |
| UseCase | `PlayEquipmentEffectUseCase` | 다른 기능이 고른 `EquipmentEffect`를 장비 화면에 요청하고 끝날 때까지 기다린다 |
| Manager | `EquipmentManager` | 기획 DTO 3종 보관, 현재 활성·보관 인스턴스 보관, 응답 `state_changes`의 장비 스냅샷 반영, 변경 이벤트 발행 |
| Domain | 2.2의 클래스와 DTO | `EquipmentDefinitionDto`, `EquipmentGradeDto`, `EquipmentConfigDto`, `EquipmentInstanceDto`, `EquipmentSnapshotDto` |
| Repository | 없음 | 장비 전용 RPC가 없다. 기획 데이터는 Core `MasterDataManager`, 인스턴스는 다른 기능 응답과 `load_game`으로 받는다 |

- `EquipmentManager`는 다른 기능 UseCase(강화, 판매, 보관함, Core)가 응답 `state_changes.active_equipment`, `state_changes.storage`를 넘겨 주면 갱신한다(§0-3.1 허용 방향).
- 연출 트리거는 강화·판매·보관함 UseCase가 만든 연출 계획이 정한다. 장비 UI는 요청받은 연출만 재생한다. 응답을 `EquipmentManager`에 적용한 뒤 `await PlayEquipmentEffectUseCase.ExecuteAsync(effect)`를 부른다. `FinalEvolution`은 7초 연출이 끝나면 돌아오므로 완료 후 게임 진행의 초심 상세 확인으로 넘긴다.
- 등급 색상은 `color_hex`를 `ColorUtility.TryParseHtmlString`으로 UI에서 바꾼다(Domain은 문자열만 다룬다).
- 참조 방향: `UI/Equipment` → `Equipment` UseCase → `EquipmentManager` → Domain.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §15.1 | `sprite`, `auraPrefab`, `particlePrefab` 필드 | `asset_key` + `EquipmentVisualCatalog` | §0-3.5 |
| §15.3 | `gradeColor`(Color), `frameSprite` | `color_hex` 문자열, `frame_asset_key` | §0-3.5 |
| §7.5, §15.3 | 등급 데이터에 `sellMultiplier` | 넣지 않는다. `sell_price_table.grade_multiplier`가 원본 | 값의 출처를 하나로 |
| §15.5, §4.2 | `EquipmentState` 7개 저장 | 저장된 곳(`equipment_state`, `inventory_state`)으로 구분. 판매·파괴는 장비 객체 제거, 완성은 단계 100 | 서버가 아는 상태만 저장 |
| §5.2, §5.3 | 시작 단계에 도감 효과 L_dex | 0. 도감 성장 대상에서 제외 | ADR-010 |
| §5.2 | 시작 단계 최대 10강 | 일반 생성은 10강. 시너지 S05 계승은 시너지가 정한 상한(+49) | 시너지 기획서 §9.3 |
| §6.3, §13 전체, EQ-TC-40~44·50 | 직접 강화로 외형 도달 시 도감 등록, 미해금 실루엣 | ADR-010 범위의 장비를 등록한다. `evolution_history`는 별도 연출용 기록 | ADR-010 |
| §13.2 끝 | 낡은 철검 최초 자동 등록 제안 | 최초 +0을 등록하고 보상은 0골드 | ADR-010 |
| §12.3 | 장비 귀속 일시적 버프 미유지 | 신규 지급 ID에 연결된 B04·B07은 활성 슬롯 이탈로 종료하며 다시 꺼내도 복원하지 않는다 | 확정본 §2 |
| §12.6 끝 행, §13.2 끝 행 | +97 → +100 엔딩, +98 → +100 대성공 초심 해금 | 대성공은 +99에서 멈춘다 | I-09 |
| §14.5 끝, EQ-TC-46 | 대성공으로 100강 도달 | 일어나지 않는다. 100강은 99강 최종 강화 성공으로만 | I-09 |
| §12.6 +95 행, §12.6 끝 주석, EQ-EX-21, EQ-TC-30, §19.2 "99강 자동 보관 예외" | 99강 미만 목표를 대성공으로 넘겨 99강이면 빈 슬롯에 자동 보관 | 99강이면 자동 보관·판매 없이 강화 입력 중단 | I-10 |
| §5.3, §12.4 | 생성·교체 후 "데이터 자동 저장" 단계 | 생성·교체가 RPC 트랜잭션 안에서 확정된 뒤 연출 | §0-3.6 |
| §15.2 | `protectionHistory` List\<string> | `text[]`(유물 ID) | 같은 의미, Postgres 배열 |
| §15.7 끝, §19.1 | 직렬화·복원 | `equipment_state`와 `inventory_state`를 `load_game`으로 복원 | DB-01 §9 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 장비 수치·문구 | `equipment_definitions`, `equipment_grades`, `equipment_config`(Supabase). 게임 시작 시 한 번 로드 | §0-3.5 |
| 장비 에셋 | `asset_key` + `EquipmentVisualCatalog`(ScriptableObject) | §0-3.5 |
| 카탈로그 클래스 위치 | `UI/Equipment/`. Unity 에셋 타입이라 Domain·Manager에 둘 수 없고 UI만 쓴다 | CLAUDE.md 계층 규칙 |
| 장비 소유 | 장비 객체는 장비 기능이 담당한다. 슬롯과 교체는 보관함에서 `_equipment_move`로 변경한다. | §0-3.4 |
| 외형 최초 도달 기록 | 생성 시 시작 외형 인덱스를 넣는다. 상승으로 처음 닿은 인덱스만 추가, 하락은 기록하지 않는다 | §10.2(강화), §5.4 |
| 100강 도달 | 99강 최종 강화로만 | I-09 |
| 99강과 자동 보관 | 자동 보관·판매 없이 입력 중단 | I-10 |
| 발광·오라 공식 | §10.2 제안식 채택, 계수는 `equipment_config` 임시값 | §10.2 구현안 |
| 파괴 보상 | 파괴 직전 단계가 최초 지급 단계를 넘었을 때만 파괴 버프를 추첨한다. S05 계승 장비와 미소모 SB04의 귀속은 재실행 후에도 유지한다. | SYS-12 I-01 |

## 3. 결과

- 장점
  - 장비 UUID와 이력을 함께 이동한다. 활성·보관 개수와 중복은 저장 직전에 검사하고 실패하면 장비·재화·효과를 함께 되돌린다.
  - 이름·등급·색상·문구는 테이블만 바꾸면 되고, 스프라이트 교체는 카탈로그만 바꾸면 된다.
- 단점
  - 장비에 공개 RPC가 없어서 장비 기능 단독으로는 동작을 확인할 수 없다. 새 회차·강화·판매가 구현돼야 검증된다.
  - 표시용 이름·등급은 클라이언트가 `appearance_index`로 다시 찾는다. 기획 테이블과 카탈로그의 `asset_key`가 어긋나면 빈 스프라이트가 나온다. EditMode 테스트가 모든 키를 검사하고, 실행 중 없는 키를 찾으면 오류를 남긴다.
- 위험
  - 교체 시 unique 제약 충돌. `deferrable` 제약으로 해결하되 보관함 구현 때 테스트한다.
  - 시작 단계 상승 유물이 현재 유물 목록(R01~R20)에 없다. 그래서 `L_relic`은 항상 0이고 일반 신규 장비는 모두 +0으로 시작한다. 유물이 추가되면 `_relic_modifiers`의 `initial_level_bonus`만 채우면 된다.

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 크기·발광·오라 수치 | `display_scale`, `base_emission`, 계수 확정, `is_placeholder = false` | 게임필·아트 기획서 |
| 장비 스프라이트 20종, 초심 연출 리소스 | 카탈로그 채우기(§19.3) | 아트 기획서 |
| 시작 단계 경제 영향(§19.2) | 10강 지급 후 11강 반복 판매 효율, 무상 판매 반복 | 경제·밸런스 기획서 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 장비 종류 공통 ID는 `EQ-001`~`EQ-021`, E01~E21은 도감 표시 번호다. 최초 +0만 자동 등록하고 계승·판매 후 지급·파괴 후 지급·보관·교체로는 등록하지 않는다. `initial_level`은 고정하며 외형 이력과 도감 기록을 분리한다.
- 도감은 시작 강화 단계를 올리지 않아 `L_dex = 0`이다. 최초 지급 단계 이하의 미등록 종류는 다른 직접 강화 과정에서 수집한다. 인스턴스 삭제·회차 초기화로 영구 도감 행을 삭제하지 않는다.

## LOG-01 분석 연동

진화와 최초 구간 도달은 장비 UUID를 기준으로 기록한다. 여러 단계를 건너뛰면 자동 판매 전 통과한 구간도 도달로 집계한다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## EQ-11 장비 이름표의 한글 표시

TMP 기본 대체 목록에 갈무리11 Regular 동적 SDF를 등록한다. 이름표는 기존 기본 폰트의 숫자와 기호를 유지하고 한글과 한자는 갈무리11에서 찾는다. WebGL에서도 운영체제 글꼴에 의존하지 않도록 원본 TTF를 참조한다. 서버에서 받는 이름이 바뀌어도 글자를 추가할 수 있도록 1024×1024 아틀라스를 필요할 때 늘린다.

## EQ-11 일반 등급 이름표의 글자색

일반 등급 색 #929292는 이름표 배경의 밝은 부분(#61344A)에서 대비가 3.22:1이다. 이름과 등급 글자만 #DCDCDC로 표시해 7.30:1로 높인다. 테두리는 원본 §7.3의 등급 색을 유지하고 서버의 `color_hex`와 다른 등급의 글자색은 바꾸지 않는다.

## 게임필 연동 · 외형과 초심

EquipmentVisualCatalog와 기존 외형 이력을 사용한다. 장비 UUID가 달라지면 이전 효과를 정리한다. 10단위와 승급은 확대를 공유하고 자동 판매·보관된 장비의 효과는 새 검에 적용하지 않는다. 초심 7초는 한 번만 재생하고 완료를 게임 진행에 넘긴다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
