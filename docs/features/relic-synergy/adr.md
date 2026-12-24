# ADR-007. 유물 시너지 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-07 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 시너지는 정해진 유물 3개를 모두 장착하면 자동으로 켜지는 추가 효과다. 6종(S01~S06)이 있고 최대 2종이 동시에 켜진다(§2.1, §7.2).
- 시너지 효과는 대부분 강화 판정 안에서 쓰인다. 성공·대성공·파괴 확률 보정, 성공 상한 98%, 하락 방어, 보호 횟수 미소모, 콤보 유지, 파괴 장비 계승이 있다(§4.1, §5). §0은 모든 확률 판정과 시너지 효과 계산을 서버가 하도록 정했다(I-02).
- 시너지는 "다음 강화 1회" 효과 4종(SB01~SB04)을 남긴다(§9.4). 같은 플레이에서 이 효과는 시너지가 꺼져도 유지되고, 그중 SB04는 장비에 귀속된다(§9.5).
- 발견·완성 기록은 회차가 바뀌어도 남는 영구 데이터다(§12.4, §18.2). 최초 등록 보상은 ADR-010에 따라 다음 회차 시작 에테르에 반영한다.
- SYS-12 I-01에 따라 이미 지급한 일회성 효과를 같은 회차의 모든 복귀 경로에서 보존한다.

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 시너지 6종 데이터, 장착 유물 기준 자동 활성화·해제, 복수 시너지 동시 적용(§2, §7, §8) |
| 구현 | S01~S06 효과 전부, 최종 강화 예외(§11), 소모성 유물 소멸 시 "행동 시작 시점 기준" 처리(§10) |
| 구현 | 일회성 효과 SB01~SB04 지급·갱신·소비·귀속 규칙(§9.4, §9.5) |
| 구현 | 발견·완성 기록 저장(§12), 상점 완성 가능 표시와 교체 미리보기용 계산(§13), 메인 화면·유물 팝업 표시(§14), 완성·이중 시너지·발동 연출(§15) |
| 구현 | SB04·B05와 SB01·SB03의 소비 조합, SB02 우선순위와 미소모 효과 복원 |
| SYS-11 연동 | 무료 강화 기회의 게임 오버 판정 반영(SYS-11) |
| 제외 | 클라이언트 쪽 시너지 판정·효과 적용, 로컬 저장 → §0-3.2, §0-3.6으로 대체 |

### 2.2 도메인 모델

열거형 (`RelicSynergy/4.Domain/`)

```cs
public enum SynergyType { Success, GreatSuccess, Protection, DropPrevention, Rebirth, Combo }
public enum SynergyEffectType
{
    SuccessRateBonus, GreatSuccessRateBonus, MaxSuccessRateOverride, BreakRateBonus,
    PreserveProtection, NextFreeEnhance, PreventDrop, NextSuccessBonus, NextGreatSuccessBonus,
    InheritLevel, GuaranteedGreatSuccess, PreserveCombo, ComboSuccessBonus
}
public enum PendingEffectOwner { Player, Equipment }
public enum SynergyDiscoveryState { Undiscovered, Revealed, Completed }
public enum SynergyActivationTier { FirstCompletion, CompletedBefore, ReactivatedThisRun }
```

- `NextSuccessBonus`(SB03), `NextGreatSuccessBonus`(SB01)는 기획서 §16.5 열거형에 없어 추가했다.

Domain 클래스 (순수 C#, 표시용, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `SynergyEvaluator` | 장착 유물 ID 집합으로 시너지별 보유 수량과 활성 여부 계산(§2.2, §17.2). 슬롯 순서는 보지 않는다 |
| `SynergyChangeCalculator` | 변경 전후 유물 집합으로 신규 활성·유지·해제 시너지 목록 계산(§13.3, §17.1 `PreviewSynergyChange`) |
| `SynergyCompletionCandidateFinder` | 2/3 상태 시너지의 부족 유물이 상점 상품에 있는지 확인(§13.1, §13.4) |
| `SynergyDiscoveryResolver` | 영구 기록과 현재 활성 여부로 `SynergyDiscoveryState`와 표시 문구 결정(§12.2, §12.3) |
| `SynergyActivationTierResolver` | 서버가 준 활성화 등급으로 연출 시간 선택(§15.4) |
| `SynergyStatSummary` | 유물 팝업 종합 능력치에 들어갈 시너지 수치 합계(§14.2). 강화 확률 표시는 강화 RPC의 서버 미리보기 값을 쓰고 이 값을 쓰지 않는다(§0-3.2) |

- 계승 단계, 콤보 유지량, 보호 미소모 판정은 서버에서만 계산한다. 클라이언트에 같은 계산을 두지 않는다(I-02).

### 2.3 기획 데이터

`balance_rules`의 `synergy` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

- `content_id`는 아래 세 그룹의 이름이며 `rule_level`은 설정 0, 조합 순번 1~6, 효과 ID 1~14다. 클라이언트는 요청 시점의 `MasterDataManager.Rules`에서 읽는다.

`synergies` (6행) → `SynergyDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `synergy_id` | text 키 | `S01`~`S06` |
| `name`, `name_en` | text | 시너지 이름(§4, §5) |
| `synergy_type` | text | `SynergyType` 값 |
| `required_relic_ids` | text[] | 필요 유물 3개(§4). 유물 ID는 유물 기획 테이블의 ID를 쓴다 |
| `min_cost` | int | 최소 비용(§4). 표시용 |
| `effect_text` | text | 효과 설명(§14.2) |
| `description` | text | 세계관 설명(§5). 유물 팝업에는 표시하지 않는다 |
| `discovery_hint` | text null | 미발견 힌트. ADR-010 P2에서 개별 문구 완성(§12.3) |
| `theme_color` | text | `#FFD65A` 등(§15.3) |
| `asset_key` | text | 아이콘·VFX·SFX 카탈로그 키(§0-3.5) |
| `sort_order` | int | 표시 순서 |

`synergy_effects` (14행) → `SynergyEffectDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `id` | int 키 | |
| `synergy_id` | text fk | |
| `effect_type` | text | `SynergyEffectType`의 snake_case 값 |
| `value` | numeric(10,4) | 효과 수치 |
| `max_value` | numeric(10,4) null | 상한 (S05 계승 49, S06 성공 +0.15) |
| `interval` | int null | 주기 (S06 5콤보) |
| `pending_effect_id` | text null | 지급하는 일회성 효과 ID (`SB01`~`SB04`) |
| `applies_to_final` | boolean | 최종 강화 적용 여부(§11.1) |
| `is_negative` | boolean | 부정적 효과 표시 |

| 시너지 | effect_type | value | 기타 |
| --- | --- | --- | --- |
| S01 | `success_rate_bonus` | 0.10 | final 적용 |
| S01 | `max_success_rate_override` | 0.98 | final 미적용(최종은 0.95 유지) |
| S02 | `great_success_rate_bonus` | 0.15 | |
| S02 | `break_rate_bonus` | 0.05 | negative |
| S02 | `next_great_success_bonus` | 0.20 | SB01 |
| S03 | `preserve_protection` | 0.50 | |
| S03 | `next_free_enhance` | 1 | SB02 |
| S04 | `prevent_drop` | 1.00 | |
| S04 | `next_success_bonus` | 0.10 | SB03 |
| S05 | `break_rate_bonus` | 0.05 | negative, final 미적용 |
| S05 | `inherit_level` | 0.50 | max 49, 실제 파괴 이후라 final에도 적용(§11.2) |
| S05 | `guaranteed_great_success` | 1 | SB04 |
| S06 | `preserve_combo` | 0.50 | |
| S06 | `combo_success_bonus` | 0.03 | interval 5, max 0.15 |

- 수치는 테이블에, 효과 유형별 동작은 코드(SQL 함수)에 둔다. 새 효과 유형은 코드 변경이 필요하다.
- 수치는 기획서 값이라 `is_placeholder` 컬럼을 두지 않는다. 밸런스 조정(§24)은 행 값만 바꾼다.

`synergy_config` (1행) → `SynergyConfigDto`. 모두 클라이언트 전용(§0-3.5)

| 컬럼 | 값 | 비고 |
| --- | --- | --- |
| `first_completion_duration` | 1.5 | §15.4 최초 완성 |
| `completed_before_duration` | 0.5 | 이전 회차에 완성한 시너지 |
| `reactivation_duration` | 0.3 | 같은 회차 재활성화 |

### 2.4 유저 데이터

발견과 최초 완성은 `codex_entries`에 `player_id`와 `content_id` 조합으로 한 번만 기록한다. `status`는 `discovered` 또는 `registered`다. 등록 여부로 영구 성장 자격을 계산한다. 이번 회차 활성화 이력은 `game_runs.run_statistics`에 남겨 영구 기록과 구분한다.

`game_saves.pending_effects`에는 다음 상태를 저장한다.

| 필드 | 타입 | 설명 |
| --- | --- | --- |
| `effect_id` | text | SB01~04. 같은 ID는 중첩하지 않고 갱신한다. |
| `source_synergy_id` | text | 지급한 시너지 |
| `effect_type` | text | |
| `value` | numeric(10,4) | 지급 시점 수치 |
| `remaining_uses` | int | 항상 1. 같은 효과를 다시 받으면 1로 갱신 |
| `owner_type` | text | `player` / `equipment` |
| `equipment_instance_id` | UUID 또는 null | SB04가 귀속된 계승 장비 UUID |
| `granted_at` | timestamptz | |
| `acquired_order` | bigint | 버프 표시용 공통 획득 순서 |

- 계승 장비를 판매·파괴하면 같은 거래에서 해당 SB04를 제거한다. 복구할 때 귀속 ID와 활성 장비가 일치하는지 검사한다. 재입장 자체는 효과를 소비하지 않는다.
- 활성 시너지 목록은 저장하지 않는다. 항상 `game_saves.relic_state`에서 계산한다(§18.1, §18.4).

### 2.5 서버 RPC / 내부 함수

시너지 전용 공개 RPC는 없다. `load_game`은 도감 기록과 `pending_effects`를 반환한다. 복원은 신규 발견·활성화 보상을 만들지 않는다.

#### 내부 함수 `_synergy_active`

```sql
_synergy_active(p_user uuid) returns jsonb
```

- `_relic_modifiers`가 강화·미리보기의 시작 상태를 읽고 `purchase_relic`과 `_synergy_record`가 구매 전후를 비교한다. 소모성 유물 제거 뒤에는 갱신된 목록을 다시 구한다.
- 읽기 전용. `game_saves.relic_state`의 장착 유물 ID로 활성 시너지를 계산한다.
- 반환: `active_ids[]`, 활성 시너지의 `synergy_effects` 행 묶음(`modifiers`), `pending[]`(현재 활성 장비 기준으로 유효한 일회성 효과).
- 강화 RPC는 행동 시작 시점에 한 번 호출해 결과를 그 강화의 끝까지 쓴다(§10.1). 도중에 유물이 소멸해도 다시 계산하지 않는다.

#### 내부 함수 `_synergy_apply`

```sql
_synergy_apply(p_user uuid, p_phase text, p_context jsonb) returns jsonb
```

- 일반·최종 강화가 `pre_roll` → `resolve` → `commit` 순서로 호출한다. `_enhance_preview`는 상태 변경과 난수가 없는 `pre_roll`만 사용한다.
- `p_context`는 행동 시작 시점의 `synergy` 스냅샷, 최종 강화 여부, B05 적용 가능 여부, 판정 전 콤보, 비용과 R12 보유 여부로 시작한다. 판정 후에는 결과·실제 방어 원천·보호 유물·파괴 직전 단계·기본 지급 단계를, 장비 반영 후에는 신규 장비 ID를 추가한다.

| 단계 | 이전 입력을 유지하며 추가하는 JSON 필드 |
| --- | --- |
| `pre_roll` | `synergy`는 `_relic_modifiers`의 하위 객체다. `is_final`, `b05_available`, `combo_before`, `cost`(할인 후 비용), `has_r12`(적립분 사용 가능)를 전달한다. `is_free`는 SB02를 쓸 때만 참이다. `max_success_rate_override`가 null이면 강화 기본 상한을 유지한다. |
| `resolve` | `result`는 유물 행동 결과와 같다. `protection`은 유물 보호 응답이며 `drop_source`는 R16·B08 등 실제 방어 원천이다. `is_real_break`, `level_before`, `base_initial_level`을 전달한다. `grant_ids`는 이번에 지급할 SB ID 목록이다. |
| `commit` | `resolution`에 한 번 판정한 resolve 결과를 그대로 넣는다. 계승 시 `new_equipment_id`는 방금 생성한 활성 장비 UUID다. `consumed`는 ID 배열, `granted`는 신규 효과 배열, `pending_effects`는 보관 장비 귀속분도 포함한 전체 저장 배열이다. |

이 입력은 서버 처리 함수가 구성한다. 행동 중에는 스냅샷을 교체하지 않는다. 재시도 중복 처리는 호출 RPC의 `_run_request`가 맡는다. `commit`은 소비할 효과의 획득 순번까지 대조하고 새 효과마다 `play_state.effect_order`를 1씩 올린다. B05·B06 등 버프의 실제 차감은 버프 담당이다.

| phase | 시점 (§10.2) | 처리 | 반환 |
| --- | --- | --- | --- |
| `pre_roll` | 3단계, 차감 전 | +99는 일회성 효과를 쓰지 않는다. 일반 강화에서 SB04는 B05·SB01·SB03을 보존하고, B05는 SB01만 적용하고 SB03을 남긴다. 보장이 없으면 SB01·SB03 모두 적용한다. SB02는 R12 처리 후 비용이 남으면 보장과 독립적으로 쓴다 | `use_effects[]`, `is_guaranteed_great`, `is_free`, `success_add`, `great_success_add`, `break_add` |
| `resolve` | 6~7단계, 판정 후 | S04 하락 무효화, S03 50% 미소모 판정(서버 `random()`), S06 일반 실패 콤보 유지량, S05 계승 단계 계산 | `drop_prevented`, `preserve_protection`, `combo_after`, `inherited_level` |
| `commit` | 8단계, 신규 장비 생성 후 | 사용한 일회성 효과 삭제, 새 효과 지급·갱신(SB01~SB04), 결과 기록 | `consumed[]`, `granted[]` |

- `pre_roll`이 활성 시너지와 일회성 효과의 확률 가산값을 합친다. S06은 `min(0.15, floor(combo / 5) × 0.03)`이다. 강화에서 유물 보정과 한 번만 더한다. S01이면 일반 강화 성공 상한은 0.98이다. 최종 판정에서는 S01의 성공 +0.10만 적용하고 상한은 0.95다. 실제 파괴 후 S05 계승은 별도로 처리한다(§11.1).
- `resolve` 규칙
  - S04: 결과가 미끄러짐·대실패이면 단계와 콤보를 유지한다. R19 하데스의 계약서로 생긴 하락은 막지 않는다(§5.4). 막은 결과는 실패 성장 기록에서 빠진다고 강화 쪽에 알린다.
  - S03: 보호 유물이 R11 또는 R18이고 최종 강화가 아닐 때만 50% 판정한다. R06, R19는 대상이 아니다(§5.3). 판정 결과는 `_relic_after_action`에 넘겨 횟수 차감 여부를 정한다.
  - S06은 일반 실패에서만 `combo_after = floor(combo_before × 0.5)`를 적용한다. 완전 보호·하락 방어 시 기존 콤보를 유지하고 실제 하락·파괴 시 0이다.
  - S05: 실제 파괴이고 강화 시작 시점에 S05가 켜져 있었으면 `inherited_level = least(49, greatest(기본 지급 단계, floor(파괴 단계 × 0.5)))`(§5.5). 기본 지급 단계는 장비 기능의 신규 장비 시작 단계 규칙으로 계산한 값이다(2.9).
- `commit` 지급 규칙
  - SB01: S02가 켜져 있고 결과가 대성공(확정 대성공 포함)이면 지급·갱신. 사용한 SB01은 결과와 관계없이 소비(§5.2).
  - SB02는 일반 강화에서 S03 보호가 성공하면 미소모 판정과 관계없이 지급한다. 마지막 보호를 소진해도 지급한다. 최종 강화에서는 S03 판정과 지급이 없다.
  - SB03: S04가 하락을 막았을 때만 지급한다. R16이나 B08이 막으면 콤보는 유지하되 SB03은 지급하지 않는다.
  - SB04는 S05 계승 장비의 ID로 지급한다. 실제 강화에서 사용하면 삭제한다. `commit`은 이전 효과를 먼저 소비하고 새 효과를 갱신한다. 이후 `_relic_after_action`이 소진 유물을 제거한다.

#### 내부 함수 `_synergy_record`

```sql
_synergy_record(p_user uuid, p_acquired_relic_id text, p_active_before text[]) returns jsonb
```

- 호출처: `purchase_relic`. 유물 장착(`_relic_equip`) 뒤에 부른다.
- 처리
  1. 구매 유물이 포함된 시너지 중 기록이 없는 항목만 `discovered`로 만든다.
  2. `_synergy_active`로 현재 활성 목록을 구해 `p_active_before`와 비교한다.
  3. 신규 활성화마다 도감 미등록이면 `first_completion`, 이미 등록했지만 이번 회차 첫 활성화이면 `completed_before`, 나머지는 `reactivated_this_run`이다.
  4. 이번 회차 활성화 이력을 반영한다. 최초 완성만 `registered`와 `is_new`를 기록한다. 동일 구매에서 `_codex_finalize`가 유물·시너지 등록을 함께 반영한다.
- 반환: `discovered[]`(처음 공개된 것), `activated[]`(`synergy_id`, `tier`), `deactivated[]`, `is_dual`(구매 후 활성 2개 이상이고 새로 켜진 것이 있음, §15.6).
- 해제해도 영구 기록은 유지하고 알림은 생략한다. 동의한 플레이어의 해제 이벤트는 LOG-01을 따른다.

도감의 5초 변경분을 처리할 때 `_synergy_mark_codex_seen`은 화면에서 확인한 시너지 ID만 읽음으로 바꾼다. 새 등록과 보상 상태는 유지한다.

#### 내부 함수 `_synergy_init_run`

```sql
_synergy_init_run(p_user uuid) returns void
```

- `start_game`이 새 회차에 빈 대기 효과 목록을 만든다. 같은 회차의 타이틀 복귀·탭 이동·재실행·새로고침에서는 호출하지 않는다. 게임 오버 시 활성 효과를 종료하되 도감 등록은 유지한다.
- 회차 종료 시 `_synergy_end_run(p_user)`을 호출한다. 장비 판매·파괴 거래에서는 `_synergy_remove_equipment(p_user, p_equipment_id)`로 해당 UUID의 SB04만 만료시킨다. 보관·교환 때는 만료시키지 않는다.
- `_synergy_record`는 `codex_entries.category='synergy'`와 `game_runs.run_statistics.synergy_activations`(해당 회차에 완성했던 ID 배열)를 사용한다. 도감 읽음과 보상 확정은 도감 기능에서 연결한다.

#### 실패 처리

공개 RPC가 없다. 내부 함수의 오류는 호출한 RPC가 §0-3.3에 따라 처리하고 해당 행동의 변경을 모두 되돌린다.

### 2.6 저장 시점

| 기획서 조항 (§18.3) | 구현 |
| --- | --- |
| 시너지 최초 발견, 최초 완성, 구성 유물 구매 | `purchase_relic` 트랜잭션 안의 `_synergy_record` |
| 유물 교체 | `purchase_relic`(교체 구매) 트랜잭션 |
| 소모성 유물 소멸 | 원인 강화 거래에서 활성 조합만 재계산한다. |
| 일회성 효과·계승 | `enhance_equipment` 또는 `enhance_final` 안에서 `_synergy_apply`로 정산한다. 최종 시도에서는 기존 SB를 사용하지 않는다. |
| 도감 보상 지급 | 구매 트랜잭션에서 기록·성장 계산, 시작 에테르는 다음 회차 적용(ADR-010) |
| §18.4 데이터 복구 | `load_game`은 미소모 SB01~04와 계승 장비를 복원한다. 소비한 효과나 완성 연출을 재생성하지 않는다. |
| §15.8 데이터 확정 후 연출 | RPC 응답 `await` 후 연출(§0-3.6) |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `SynergyHudView` | 메인 화면 활성 시너지 아이콘·이름(§14.1). 해제 시 아이콘 제거(§14.3) |
| UI | `SynergyPanelView` | 유물 관리 팝업 안 시너지 목록, 달성 수량, 보유 상태, 효과, 활성 여부, 미발견 실루엣(§12.3, §14.2) |
| UI | `SynergyActivationEffectView` | 완성 연출(§15.2, §15.5), 이중 시너지 연출(§15.6). 등급별 시간 적용, 연출 중 입력 차단(§15.8) |
| UI | `SynergyTriggerEffectView` | 발동 연출과 플로팅 텍스트(§15.7). 강화·판매 연출과 동시에 재생 |
| UseCase | `GetSynergyStatusUseCase` | 시너지별 발견 상태, 보유 수량, 활성 여부 제공 |
| UseCase | `PreviewSynergyChangeUseCase` | 교체 대상별 신규·유지·해제 시너지 제공. 상점 교체 구매 UI가 호출(§13.3) |
| UseCase | `GetSynergyCandidatesUseCase` | 상점 상품별 시너지 완성 가능 여부 제공(§13.1) |
| Manager | `SynergyManager` | `SynergyDto`, `SynergyEffectDto`, `SynergyConfigDto`, 영구 기록, 일회성 효과 보관. Domain 계산 호출. 다른 기능의 응답에서 시너지 부분을 받아 상태 갱신 |
| Domain | 2.2의 클래스와 DTO | `SynergyDto`, `SynergyEffectDto`, `SynergyConfigDto`, `SynergyRecordDto`, `PendingEffectDto`, `SynergyChangeDto` |
| Repository | 없음 | 공개 RPC가 없다. 기획 데이터는 Core `MasterDataManager`, 유저 데이터는 Core `load_game` 응답으로 받는다(§0-3.5) |

- 응답 반영: `PurchaseRelicUseCase`(상점)가 구매 응답의 `result.synergy`를 `SynergyManager`에 넘기고, 연출 순서(유물 획득 → 시너지 완성 → 통합 도감 완성, 상점 §15.11·ADR-010)를 정한다. `EnhanceUseCase`는 강화 응답의 `state_changes.pending_effects`와 발동 정보를 넘긴다.
- 활성 시너지 표시는 `RelicManager`의 장착 목록이 바뀔 때마다 `SynergyEvaluator`로 다시 계산한다. 매 프레임 계산하지 않는다(§17.3).
- 참조 방향: `UI/RelicSynergy` → `RelicSynergy` UseCase → `SynergyManager`, `RelicManager` → 각 Domain. 상점·유물 UseCase는 `SynergyManager`를 쓸 수 있다(같은 계층 아래 방향, §0-3.1).

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §16.1, §16.5 | `SynergyData` ScriptableObject에 Sprite·VFX·SFX 포함 | 수치는 Supabase 기획 테이블, 에셋은 `asset_key`로 카탈로그에서 조회 | §0-3.5 |
| §17 | 조건 판정·효과 적용을 클라이언트 함수로 | 판정과 적용은 SQL 내부 함수. C#은 표시와 미리보기만 | I-02, §0-3.2 |
| §16.2 | 회차 완성 여부 | `game_runs.run_statistics`의 회차별 활성화 내역을 사용한다. | DB-01 §8 |
| §9.4 | 보장과 확률 증가 | SB04는 SB01·SB03 모두 보존, B05는 SB01만 소모 | 확정본 §2 |
| §9.4, §24 | 무료 원천 | R12 뒤에 SB02를 사용하고 골드 결제와 R08보다 앞선다 | 확정본 §2 |
| §5.1, §24 | 98% 상한 시 확률 재분배는 통합 밸런스 검토 | 남는 2%를 실패 계열(파괴 포함)에 기존 비율대로 나눈다 | 기획자 확정. 2.9 |
| §5.2, §11 | 최종 강화의 SB01 처리 미정 | 최종 강화에서 SB01·SB03은 적용도 소비도 하지 않고 남긴다. SB02는 최종 강화가 무료라 쓰지 않는다 | 기획자 확정 |
| §18.3 | 행동별 "저장" | 그 행동의 RPC 트랜잭션 안에서 확정 | §0-3.6 |
| §16.4 | `RemainingUses` 누적 가능한 구조 | 효과당 한 행, 항상 1회 | §9.4 "남은 횟수 누적 안 함" |
| §12.3 | 시너지별 발견 힌트 | 필요 유물 개수·획득 힌트 표시, 발견 후 조합 진행도 공개 | ADR-010 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 판정 원본 | 서버 SQL. C#은 표시·미리보기용이고 어긋나면 서버를 따른다 | I-02, §0-3.2 |
| S03 50% 미소모 판정 | 서버 `random()` | I-02 |
| S01 98% 상한 재분배 | 성공 계열 합이 98%를 넘으면 남는 2%를 일반 실패·미끄러짐·대실패·파괴에 원래 비율대로 나눈다. 파괴 상한 20%, 최종 강화 상한 95%·최소 파괴 5%는 그대로. `_enhance_probabilities`가 상한을 인자로 받는다 | I-13, §5.1, §9.3 |
| 최종 강화와 일회성 효과 | SB01~SB04 모두 미적용·미소모. 실제 파괴 후 S05 계승과 신규 SB04 지급 가능 | 확정본 §1~2 |
| 보장 우선순위 | SB04 → B05 → 일반 판정. SB04의 실제 대성공에도 B06이 발동한다 | 확정본 §2 |
| 무료 강화 우선순위 | +99 → R12 → SB02 → 골드 결제 → 부족 시 R08. 무료 강화는 R12 주기에 포함하지 않는다 | 확정본 §2 |
| S05 기본 지급 단계 | 장비의 `_equipment_initial_level(p_user)`을 사용한다. 도감 시작 단계 성장은 제공하지 않는다 | I-13, ADR-010, 장비 §5.2 |
| S05 확정 대성공 | 판정 생략, 비용 정상 계산, 대성공 상승량과 유물 추가 상승 모두 적용, 최대 99강. 실제 강화가 진행되면 SB04 삭제 | §5.5 |
| 계승 장비와 목표 강화 | 지급 단계가 목표 이상이어도 자동 보관·판매하지 않는다. 강화 쪽 조건식이 "직접 강화로 목표 통과"만 본다 | §5.5, 강화 ADR |
| 완성 보상 | 기록 컬럼만 두고 지급하지 않는다 | I-06 |
| 시너지 증폭 | R15는 유물에만 적용한다. 시너지 수치는 별도로 계산해 증폭이 끝난 유물 수치에 한 번 더한다 | §9.1 |

## 3. 결과

- 장점
  - 서버에서 시너지와 일회성 효과의 유효성을 확인한다. 지급과 소비가 강화 트랜잭션 안에서 함께 확정되어 재시도해도 두 번 적용되지 않는다(§22.10, I-07).
  - 효과 수치가 회차별 규칙에 있어 밸런스 조정 시 코드를 바꾸지 않는다.
  - 활성 시너지를 저장하지 않고 장착 유물에서 계산하므로 유물과 시너지 상태가 어긋날 수 없다(§18.4).
- 단점
  - 강화 RPC가 `_synergy_apply`를 세 번 부르고 문맥(jsonb)을 넘겨야 해서 강화 SQL이 복잡해진다.
  - 교체 미리보기(C#)와 실제 결과(SQL)를 따로 계산한다. 규칙이 바뀌면 두 곳을 같이 고쳐야 한다.
  - 저장 후 재실행과 응답 유실이 겹쳐도 귀속 장비의 첫 유효 강화에만 SB04가 발동하는지 SYN-17로 확인한다.
- 위험
  - 98% 상한 재분배는 강화 확률표 전체에 영향을 준다. 강화 ADR의 확률 재분배 규칙과 같은 함수에서 처리해야 한다.
  - S02와 S05가 함께 켜지면 파괴 확률이 크게 오른다(§7.3 조합 04). 파괴 상한 20%가 지켜지는지 강화 테스트에 넣는다.

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 무료 강화 기회의 게임 오버 판정 반영 | SB02 보유 시 진행 가능 판정 | 게임 진행 (SYS-11) |
| 시너지 수치 밸런스 | S02+S05 파괴 위험, 계승 장비 재화 속도, 보호 시너지 생존율(§24) | 밸런스 및 QA |
| 연출 통합 시간 | 유물 획득과 시너지 완성 연출 통합(§15.8) | 게임필 테스트 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 구매로 시너지를 발견하고 같은 회차에서 실제 조합이 활성화될 때만 등록한다. `codex_entries`를 유일한 영구 기록으로 쓴다.
- 등록한 시너지당 에테르 1, 6종 완성 시 추가 2를 다음 새 회차의 시작 보너스에 반영한다. 도감 상태로 재계산하고 재활성화·복구로 중복 지급하지 않는다.

## LOG-01 분석 연동

최초 발견, 활성화·해제와 실제 발동을 구분한다. 이어하기에서 같은 조합을 재계산한 결과는 신규 활성화가 아니다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## SYN-15 관리 목록의 미보유 표시

원본 §14.2 예시처럼 유물마다 `(미보유)`를 붙이면 S03·S05·S06의 구성 줄이 최소 글자 크기 12에서도 454~459로 상세 폭 442를 넘는다. 일부만 있으면 `보유: A / 미보유: B · C`로 나눠 어느 유물이 없는지 구분한다. 하나도 없으면 `미보유:`만 쓰고 모두 있으면 이름만 쓴다. 효과는 `<nobr>`로 묶어 쉼표 뒤에서만 줄을 바꾼다. S05는 효과가 두 줄이라 모두 네 줄이고 나머지는 세 줄이다. 세 줄로 맞추려면 S05 글자를 13.35에서 13.13으로 더 줄여야 해서 네 줄을 유지한다. 프리팹의 크기와 자동 글자 크기 범위는 바꾸지 않는다.

## 게임필 연동 · 시너지와 재탄생

완성 연출은 최초 1.5초·이전 회차 0.5초·재활성 0.3초를 유지한다. S05는 파괴 연출에 합성하고 교체 장비 표시를 중복 요청하지 않는다. 계승 단계와 S06 콤보는 서버 값을 사용한다. 계승 공식 검산은 시험에만 둔다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
