# ADR-003. 판매 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-03 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 판매는 장비를 골드와 에테르로 바꾸는 유일한 수입원이다. 판매 한 번에 재화, 장비 제거·생성, 보관함, 유물 사용 횟수, 상점 자동 갱신, 강화 콤보가 함께 바뀐다(§4.2, §13.1).
- 기획서는 판매 확정과 저장을 0.00초에 끝내고 0.2초 연출을 하는 로컬 처리를 전제한다(§12.3). §0은 모든 값 변경을 서버 RPC 한 트랜잭션으로 처리하도록 정했다(§0-3.2).
- 기본 수익 배율 R(L)과 구간 배율 S(L)은 경제 기획서로 미뤄져 있다(§18.1). 확률형 추가 보상(R09 황금 집게)과 상점 갱신에는 난수가 쓰인다.

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 수동 판매(버튼, F키), 보관함 개별 판매, 선택 일괄 판매(최대 5개), 자동 판매(강화 RPC 안에서 호출), 무상 판매 |
| 구현 | 기본 판매가 테이블, 유물·시너지 판매 배율(곱연산, 상한 3배), 확률형 추가 보상, 소모성 판매 유물 차감 규칙 |
| 구현 | 에테르 지급, 상점 자동 갱신(최대 1회), 등급·귀속 효과 통합 확인 팝업, 99강 특별 경고, 0.2초 연출, 입력 잠금 |
| SYS-11 연동 | 판매 후 게임 진행 가능 여부 검사(§4.1 V, SYS-11) |
| 제외 | 클라이언트 쪽 판매 확정·저장, 로컬 저장(§13.3 WebGL 저장) → §0-3.6으로 대체 |

### 2.2 도메인 모델

열거형 (`Sell/4.Domain/`)

```cs
public enum SaleType { ActiveEquipment, StoredEquipment, BulkSale, AutoSale }
public enum SaleKind { Normal, ZeroValue }
public enum SaleConfirmLevel { None, Confirm, SpecialWarning, Blocked }
public enum SaleState { Idle, AwaitingConfirmation, Requesting, Animating }
```

Domain 클래스 (순수 C#, 표시와 버튼 활성화 판단용, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `SaleKindJudge` | `CurrentLevel > InitialLevel`이면 Normal, 아니면 ZeroValue (§5.2) |
| `SalePriceCalculator` | P_base 조회, `M_bonus = min(3, Π(1+r_i))`, 표시 가격 `Round(P_base × M_bonus)` (§6.3, §7.2, §12.1). 확률형 보상은 표시 가격에 넣지 않는다 |
| `EtherRewardCalculator` | 레벨별 기본 에테르 조회와 유물 추가 에테르 합산 (§8.2) |
| `SaleConfirmPolicy` | 대상 ID에 묶여 판매 시 사라질 B04·B07·SB04 목록, 등급과 판매 유형으로 확인 여부와 문구를 결정한다(I-16) |
| `BulkSaleSelection` | 선택 목록 관리. 최대 5개, 99강 선택 차단, 전설 이상 포함 시 확인 필요 (§5.4, §11.4) |
| `SaleSummary` | 서버 결과를 연출용 값(총 골드, 총 에테르, 초과량, 상점 갱신 여부)으로 묶음 |

- 반올림은 `MidpointRounding.AwayFromZero`, 계산은 `decimal`을 쓴다(§0-3.2).

### 2.3 기획 데이터

`balance_rules`의 `sale` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

`sell_config` (1행) → `SellConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int 키 | 1 | |
| `sale_duration` | numeric | 0.2 | 클라이언트 전용 (§0-3.5) |
| `confirm_level` | int | 50 | 등급에 따른 확인 시작 단계. 귀속 효과 해제는 등급 무관 |
| `special_confirm_level` | int | 99 | 특별 경고 단계 |
| `max_sell_level` | int | 99 | |
| `max_sale_multiplier` | numeric | 3.0 | 일반 판매 보너스 상한 |
| `max_bulk_sale_count` | int | 5 | |

- 기획서 §16.1의 `maxEther`는 넣지 않는다. 에테르 상한은 `currency_config.max_ether` 하나만 쓴다(ADR-004).
- `etherStartLevel`, `etherLevelInterval`, `etherIncreaseAmount`는 넣지 않는다. 레벨별 에테르는 `sell_price_table.base_ether_reward`가 원본이다(2.8 참고).

`sell_price_table` (100행, level 0~99) → `SellPriceDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `level` | int 키 | 0~99. +100 행은 없다(판매 불가) |
| `base_cumulative_cost` | bigint | B(L) = Σ_{i<L} Round(10×1.1^i×M(i)) |
| `return_multiplier` | numeric(10,6) | R(L) |
| `grade_multiplier` | numeric(10,6) | G(L), §6.5 표 |
| `section_multiplier` | numeric(10,6) | S(L) |
| `base_sell_price` | bigint | P_base(L), 역전 방지까지 적용한 값 (§6.4) |
| `base_ether_reward` | int | `L<15 → 0`, 이외 `1+⌊(L-15)/5⌋` (§8.2) |
| `is_placeholder` | boolean | I-05 임시값 표시 |

- 서버와 클라이언트는 `base_sell_price`와 `base_ether_reward`만 읽는다. R, G, S, B는 밸런스 검토용 기록이다. 값을 바꿀 때는 R, G, S를 고치고 `base_sell_price`를 다시 계산해 넣는다.
- 임시값 규칙 (I-05, 모든 행 `is_placeholder = true`)
  - M(i)는 강화 기획서 §7.3과 같이 1로 둔다.
  - R(L) = 1.1 (모든 단계). §6.7의 +17~+19 행(구간 보너스가 없는 행)의 P/(B×G)가 1.07~1.17이라 그 중간값을 썼다.
  - S(L) = 1.0. 단 +17~+25는 §6.7 판매 가격이 나오도록 `S(L) = 가격 ÷ (B×R×G)`로 역산해 넣는다.
  - §6.4와 §6.7은 +21~+24 값이 다르다(예: +21이 1,500 G 대 1,550 G). **§6.7을 쓴다.** §6.7만 기준 누적 비용과 수익률이 함께 적힌 표이기 때문이다.
  - 결과 예시: +1 11 G, +15 525 G, +17 650 G, +20 1,500 G, +25 2,100 G, +26~+27 2,100 G(역전 방지), +30 3,619 G, +50 38,405 G, +99 6,889,757 G.
  - B(L)은 공식대로 단계별 반올림 비용을 더한다. 그래서 +17이 406 G로 §6.7 예시(405 G)와 1 G 다르다.

### 2.4 유저 데이터

판매 기능이 소유하는 테이블은 없다(§0-3.4). 판매는 다른 기능의 내부 함수로만 상태를 바꾼다.

| 바뀌는 데이터 | 소유 기능 | 쓰는 내부 함수 |
| --- | --- | --- |
| 골드, 에테르, 재화 통계 | 재화 | `_currency_earn` |
| 판매한 장비 제거, 신규 장비 생성 | 장비 | `_equipment_is_profitable`, `_equipment_delete`, `_equipment_create` |
| 보관함 슬롯 | 장비·보관함 | `inventory_state`에서 판매한 UUID만 제거하고 나머지 위치를 유지한다. |
| 소모성 유물 남은 횟수 | 유물 | `_relic_modifiers`, `_relic_after_action` |
| 상점 목록, NEW 표시 | 상점 | `_shop_auto_refresh` |
| 강화 콤보와 입력 정지 | 강화 | `_enhance_reset_combo` |
| 귀속 효과 | 버프·시너지 | `_buff_on_equipment_left`와 장비 삭제 시 SB04 연쇄 삭제 |
| 자동 보관 목표 | 강화 | 바꾸지 않는다(§5.3 "기존 목표 유지") |

### 2.5 서버 RPC / 내부 함수

#### 공개 RPC `sell_equipment`와 `sell_equipment_batch`

개별 판매는 활성 또는 보관 장비 UUID 한 개, 일괄 판매는 보관 UUID 목록을 받는다. 서버가 위치를 확인해 내부 `p_sale_type`과 `p_equipment_ids`를 구성한다. `auto`는 강화 안에서만 허용한다.
- 처리 순서
  1. §0-3.3에 따라 인증·세션·소유자를 확인하고 `processed_requests`에서 내용까지 일치하는 요청만 기존 결과를 반환한다.
  2. `_run_assert_in_progress`.
  3. 판매 유형 검증
     - `active`: 1개, 활성 위치 장비.
     - `stored`: 1개, 보관함 위치 장비. 99강 허용(특별 경고는 클라이언트).
     - `bulk`: 1~`max_bulk_sale_count`개, 모두 보관함 위치, 중복 없음, 99강 없음.
  4. `_sell_core(auth.uid(), p_sale_type, p_equipment_ids)` 호출.
  5. 자동 갱신과 도감 처리 후 회생을 검사한다. 새 버전과 응답을 `processed_requests`에 기록한다.

#### 내부 함수 `_sell_core`

```sql
_sell_core(p_user uuid, p_sale_type text, p_equipment_ids uuid[]) returns jsonb
```

- 호출처는 `sell_equipment`, `sell_equipment_batch`, `enhance_equipment`(자동 판매, `auto`), `store_equipment`(판매 후 보관, `stored`)이다.
- `auto` 호출 조건 판정(§5.3 조건식, §10.3 흐름)은 강화 RPC가 한다. `_sell_core`는 `auto`일 때 대상이 활성 장비이고 99강 미만인지만 다시 확인한다(I-10).
- 처리 순서 (한 트랜잭션, §4.2 단위)
  1. 잠근 `game_saves`의 장비 객체를 기준으로 소유권·존재·단계 99 이하를 확인한다.
  2. `_equipment_is_profitable(p_user, id)`로 장비별 Normal/ZeroValue를 구분한다. `current_level > initial_level`이면 Normal이다(§5.2).
  3. `_relic_modifiers(p_user, 'sell')`에서 `sale_bonuses[]`, `extra_chances[]`, `extra_ether`, `consumable_sales[]`를 받는다. S01~S06과 B01~B08은 판매 배율을 바꾸지 않는다.
  4. Normal 장비를 `P_base × M_bonus`(소모성·확률형 적용 전) 내림차순으로 정렬한다. 같으면 레벨 내림차순, 그다음 장비 ID 순.
  5. 정렬 순서대로 장비마다 계산한다.
     - 남은 소모성 효과가 있으면 r_i에 더하고 횟수를 1 줄인다(메모리 값).
     - `M_bonus = least(max_sale_multiplier, Π(1+r_i))` (numeric).
     - 확률형 보상: `random() < 발동 확률`이면 `M_extra = 1 + 보상 배율`(R09는 1.5), 아니면 1. 난수는 서버만 굴린다(I-02).
     - `gold = round(P_base × M_bonus × M_extra)` (§7.4).
     - `ether = base_ether_reward + (base_ether_reward > 0 ? 유물 추가 에테르 : 0)` (§8.2, 재화 §6.5).
  6. ZeroValue 장비: gold 0, ether 0, 유물 효과·난수·소모성 차감 없음(§5.2).
  7. `_relic_after_action(p_user, 'sell', <장비별 적용 내역 jsonb>)`로 소모성 사용 횟수를 확정한다. Normal 장비만 넘긴다.
  8. 활성·자동 판매는 `_buff_on_equipment_left`로 해당 장비의 B04·B07을 종료한다. 이후 `_equipment_delete(p_user, p_equipment_ids)`로 장비를 지우면 해당 장비의 SB04도 같은 거래에서 제거한다. 무상 판매에도 적용한다. 보관 장비만 팔 때 활성 장비의 효과는 유지한다.
  9. 골드와 에테르 합계가 각각 양수일 때 `_currency_earn(p_user, 'gold', 합계, 사유)`, `_currency_earn(p_user, 'ether', 합계, 사유)`를 재화별 한 번씩 호출한다. 사유는 수동·보관 판매 `equipment_sale`, 자동 `auto_sale`, 일괄 `bulk_sale`이다. 에테르 응답의 `is_first_sale_ether`는 이번 지급으로 `run_sale_ether_earned`가 0에서 처음 증가했을 때만 참이다.
  10. Normal이고 `base_ether_reward > 0`인 장비가 하나라도 있으면 `_shop_auto_refresh(p_user, is_first_sale_ether)`를 한 번 호출한다. 999개 상한으로 실지급량이 0이면 일반 보장 없이 갱신한다(I-13). 자동 판매는 강화가 먼저 기록한 회차 최고 단계를 쓴다.
  11. `active`, `auto`이면 `_equipment_create(p_user, null)`로 신규 활성 장비를 만들고 `_enhance_reset_combo(p_user)`로 콤보와 입력 정지를 초기화한다. `stored`, `bulk`는 둘 다 유지한다(§5.4, SEL-EX-21).
  12. 응답 jsonb를 만든다. 귀속 효과 변경 시 `state_changes.buffs`와 종료 이벤트를 포함한다.

#### 응답 (§0-3.3 공통 형식)

| 위치 | 필드 | 설명 |
| --- | --- | --- |
| `result` | `sold[]` | `equipment_id`, `level`, `kind`(`normal`/`zero_value`), `base_price`, `bonus_multiplier`, `extra_triggered`, `gold`, `ether` |
| `result` | `total_gold`, `gold_overflow` | 실제 지급 골드와 소멸량 |
| `result` | `total_ether`, `ether_overflow` | 실제 지급 에테르와 소멸량 |
| `result` | `is_shop_refreshed` | 상점 자동 갱신 여부 |
| `result` | `new_equipment_id` | 신규 장비 ID 또는 null |
| `result` | `is_combo_reset` | 콤보 초기화 여부 |
| `state_changes` | `currency` | `_currency_snapshot` 결과 |
| `state_changes` | `active_equipment`, `storage` | 바뀐 장비와 보관함 슬롯 |
| `state_changes` | `relics` | 사용 횟수가 바뀐 유물 |
| `state_changes` | `shop` | 갱신 시 상점 슬롯과 `has_new` |
| `state_changes` | `enhance` | 콤보, `paused_equipment_id`, 다음 강화 `preview` |
| `state_changes` | `buffs`, `pending_effects` | 대상 장비에 묶인 효과를 제거한 뒤의 상태 |
| `result` | `buff_events[]` | 귀속 효과 종료 내역 |

#### 내부 판정 사유와 공개 오류

| 코드 | 조건 |
| --- | --- |
| `INVALID_GAME_STATE` | 회차가 진행 중이 아님 |
| `INVALID_SALE_TYPE` | `p_sale_type`이 허용 값이 아님 |
| `EMPTY_SELECTION` | 장비 ID가 없음 (SEL-EX-18) |
| `DUPLICATE_EQUIPMENT` | 같은 ID가 두 번 들어옴 |
| `INVALID_EQUIPMENT` | 없거나 내 장비가 아님 (SEL-EX-01, §13.3 중복 판매) |
| `INVALID_EQUIPMENT_LOCATION` | 판매 유형과 장비 위치가 맞지 않음 |
| `BULK_LIMIT_EXCEEDED` | 일괄 판매 6개 이상 |
| `BULK_CONTAINS_MAX_LEVEL` | 일괄 판매에 99강 포함 (SEL-EX-16) |
| `LEVEL_NOT_SELLABLE` | 100강 (SEL-EX-17) |

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §13.1 판매 확정 | `sell_equipment`와 `sell_equipment_batch` 각각 한 거래에서 전체 변경을 확정한다. |
| §5.3 자동 판매 | `enhance_equipment` 트랜잭션 안의 `_sell_core` 호출. 강화 결과와 함께 확정 |
| §4.2 "하나의 판매 처리 단위" | RPC 하나 = 트랜잭션 하나 (§0-3.2) |
| §13.2 판매 도중 종료 | 응답 전 종료: 서버 커밋 여부에 따라 재접속 시 `load_game`으로 복원. 재시도는 같은 요청 ID로 저장된 응답을 받는다(I-07) |
| §12.3 0.00초 확정 후 연출 | 응답 `await` 후 0.2초 연출 (§0-3.6) |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `SellInputView` | 판매 버튼과 F키(`InputSystem_Actions`의 Sell 액션) 입력을 받아 UseCase 호출 |
| UI | `SellConfirmPopup` | +50 이상 확인과 +99 특별 경고에 사라지는 효과를 합쳐 한 번만 표시한다. +50 미만도 대상 효과가 있으면 확인한다. 확인 중 다른 입력은 막는다. 여러 줄 경고와 사라지는 효과가 있으면 창 높이를 늘린다(`SellConfirm.prefab`). |
| UI | `SellPriceView` | 현재 확정 판매 가격 표시(§12.1). 골드 부족 주의·부족 상태에서 버튼 강조(재화 §9.4) |
| UI | `SellEffectView` | 0.2초 연출: 금화 변환, 금화 이동, 신규 장비 등장(§12.2, §12.3) |
| UseCase | `SellActiveEquipmentUseCase` | 활성 장비 판매 흐름: 등급·귀속 효과 조회 및 필요 시 한 번 확인 → RPC → 결과를 각 Manager에 반영 |
| UseCase | `SellStoredEquipmentUseCase` | 보관함 장비 1개 판매 흐름 |
| UseCase | `BulkSellUseCase` | 일괄 판매 선택 검증과 판매 흐름. 보관함 UI가 호출한다 |
| UseCase | `GetSalePreviewUseCase` | 장비 하나의 표시 가격, 확인 등급과 해제될 효과 목록, 판매 가능 여부 제공 |
| Manager | `SellManager` | `SellConfigDto`, `SellPriceDto` 보관, Domain 계산 호출, `SellRepository` 호출, `SaleState` 관리 |
| Domain | 2.2의 클래스와 DTO | `SellConfigDto`, `SellPriceDto`, `SellResponseDto`, `SoldItemDto` |
| Repository | `SellRepository` | 개별은 `sell_equipment`, 일괄은 `sell_equipment_batch`를 호출한다. |

- 응답 반영: 판매 UseCase가 응답의 `state_changes`를 `CurrencyManager`, `EquipmentManager`, `StorageManager`, `RelicManager`, `ShopManager`, `EnhanceManager`의 상태 반영 메서드에 넘긴다(UseCase → 다른 기능 Manager, §0-3.1 허용).
- 자동 판매 결과는 `EnhanceUseCase`가 강화 응답 안의 판매 결과를 받아 `SellManager`로 `SaleSummary`를 만들고 `SellEffectView`에 연출을 요청한다.
- 판매 표시 가격의 유물 배율은 `RelicManager`의 표시용 수치를 쓴다.
- 입력 잠금: `SaleState`가 `Requesting` 또는 `Animating`이면 강화, 판매, 교체, 보관함, 유물, 상점 입력을 막는다(§0-3.8, §11.5, SEL-EX-02·03).
- 일시적인 통신 실패만 I-07로 처리하고 상태는 바꾸지 않는다(§13.3 "판매 실패 시 상태 유지").
- 참조 방향: `UI/Sell` → `Sell` UseCase → `SellManager`, `CurrencyManager`, `EquipmentManager`, `StorageManager`, `RelicManager`, `ShopManager`, `EnhanceManager` → 각 Domain. `SellRepository`는 `SellManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §3.1, §12.3 | 판매 확정과 저장을 0.00초에 하고 0.2초 연출 | RPC 응답을 기다린 뒤 0.2초 연출. 대기 중 입력 잠금 | §0-3.6, I-03과 같은 방식 |
| §7.1, §7.2 | M_bonus에 버프 효과 포함 | B01~B08에는 판매 효과가 없다 | 확정본 §2 |
| §13.3 | WebGL 저장 환경에서 저장 처리 | Supabase RPC 트랜잭션만 사용. 로컬 저장 없음 | §0-3.6, I-01 |
| §16.1 | `maxEther`가 `SalesConfig`에 있음 | `currency_config.max_ether`만 사용 | 값의 출처를 하나로 |
| §16.1 | 에테르 공식 변수 3개 | `sell_price_table.base_ether_reward` 컬럼이 원본 | 서버·클라이언트가 같은 값을 읽음 |
| §16.3 | `SaleRequest.isConfirmed`, `isActiveEquipment` | RPC로 보내지 않는다. 확인 팝업은 클라이언트 단계이고, 활성 여부는 `p_sale_type`으로 정한다 | 서버가 팝업 승인을 검증할 수 없음 |
| §16.5 | `AutoSale`이 요청 유형 | 클라이언트는 `auto`를 보낼 수 없다. 강화 RPC만 `_sell_core`를 `auto`로 호출 | 자동 판매 조건을 서버가 판정 |
| §16.6 | `SaleState` 8개 | `Validating`, `Calculating`, `Processing`을 `Requesting` 하나로, `Completed`와 `Cancelled`는 `Idle`로 합침 | 계산과 처리가 서버로 이동 |
| §6.2, §6.7 | +17 기준 비용 405 G | 406 G | 공식대로 단계별 반올림 비용 합산 |
| §8.5 | 장비별 에테르 초과 안내 | 판매 1회(일괄 포함)의 합계로 한 번 계산하고 한 번 안내 | 재화 §5.2 "판매 금액 합산 지급" |
| §7.5 | 소모성 판매 유물 | 현재 유물 목록(R01~R20)에 소모성 판매 유물이 없다. 정렬과 차감 규칙은 구현하되 적용 대상이 없다 | 유물 기획서 §8 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| R(L), S(L) 임시값 | §6.7 예시 기반, 2.3의 규칙. §6.4와 다를 때 §6.7 | I-05 |
| 확률형 추가 보상 판정 | 서버 `random()`. 일괄 판매는 장비별 독립 판정 | I-02, §7.3 |
| 판매 연출 | 응답 대기 → 0.2초 연출 → 입력 해제 | I-03 방식 |
| 99강 자동 판매 | 하지 않는다. 99강 도달 시 강화 입력을 멈춘다(§10.2 제안 대체) | I-10 |
| 수동 판매 확인 | 버튼·F키 모두 무상 여부와 무관하게 사라질 B04·B07·SB04가 있으면 등급 경고와 한 창에 표시한다. 취소·거절은 상태를 유지한다. 자동 판매는 확인을 생략한다 | I-16 |
| B02 | 판매 확인과 판매 연출 중 타이머를 정지한다. 남은 정지 사유가 없을 때만 재개한다 | ADR-009 §2.6 |
| 에테르 999개에서의 상점 갱신 | 지급 자격이 있으면 갱신 | I-13, §9.1, §18.2 |
| 일괄 판매 고가 판정 기준 | 소모성·확률형 적용 전 `P_base × M_bonus` 내림차순 | I-13, §7.5, §18.2 |
| 상점 NEW 표시 | `shop_state`에 보존하고 확인 처리는 상점 ADR을 따른다. | I-13 |
| 네트워크 실패 | 일시 오류만 동일 ID로 최대 3회 재시도 후 수동 복구 | I-07 |
| 무상 판매 반복 악용 | 무상 판매는 재화가 0이고 신규 장비 시작 단계는 장비 기능이 서버에서 정한다. 경제 검증 항목으로 남긴다 | §18.2 |

## 3. 결과

- 장점
  - 판매가, 확률형 보상, 상점 갱신을 조작할 수 없다. 판매 한 번의 모든 변경이 한 트랜잭션이라 "골드만 받고 장비가 남는" 상태가 생기지 않는다(§13.2).
  - 수동·자동·일괄 판매가 `_sell_core` 하나를 쓴다. 보상 규칙이 한곳에 있다(SEL-TC-31).
  - 판매가는 테이블 값만 바꾸면 된다.
- 단점
  - 판매마다 네트워크 왕복이 생겨 버튼을 누른 뒤 연출까지 지연이 있다.
  - 표시 가격(C#)과 지급 가격(SQL)을 따로 계산한다. 유물 배율이 어긋나면 표시와 지급이 다를 수 있다.
  - `_sell_core`가 재화, 장비, 유물, 상점, 강화의 내부 함수에 의존한다. 구현 순서상 판매는 그 기능들 뒤에 온다(§0-3.9).
- 위험
  - `base_cumulative_cost`는 강화 비용 배율 M(i)에서 나온 값이다. 강화 쪽 M(i)를 바꾸고 이 테이블을 다시 계산하지 않으면 판매가가 어긋난다. 밸런스 변경 체크리스트에 넣는다.
  - 판매 연출 0.2초 기준(SEL-TC-04)은 응답 시점부터 잰다. 응답이 느린 환경에서는 체감 판매 시간이 길어진다.

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| R(L), S(L), 고수익 구간 확정값 | `sell_price_table` 값 교체, `is_placeholder = false` | 경제·밸런스 기획서 |
| 판매 후 게임 진행 가능 여부 검사 | §4.1 V 단계 | 게임 진행 (SYS-11) |
| 판매 연출 세부 디자인 | §12.2 연출 리소스 | 게임필 기획서 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 판매 후 장비 등록·보상 기록을 유지하며 판매 후 지급 장비는 자동 등록하지 않는다. 판매가에는 도감 보정이 없다.
- 판매 자동 갱신은 무료 새로고침과 에테르를 소비하지 않는다. 확정된 최종 상품만 유물 발견으로 같은 거래에 저장한다. 판매·상점 생성 실패는 발견까지 롤백한다.

## LOG-01 분석 연동

판매한 장비별로 `sale_logs`에 원천·가격·비용을 남긴다. 일괄 판매는 공통 묶음 ID를 부여하고 재화 변동 합계를 두 번 세지 않는다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## 구현 계약

SQL은 `supabase/migrations/20261222200000_sale_rules.sql`과 `20261222200100_sell_transactions.sql`에 있다. §2.5를 아래처럼 구체화했다.

| 함수 | 역할 |
| --- | --- |
| `sell_equipment` | `p_payload`는 `{"equipment_id"}`. 활성인지 보관인지는 서버가 정한다. |
| `sell_equipment_batch` | `p_payload`는 `{"equipment_ids": [...]}` |
| `_sell_core(p_user, p_sale_type, p_equipment_ids)` | 응답과 같은 `{"result", "state_changes"}`를 돌려준다. 강화는 `auto`, 판매 후 보관은 `stored`로 부른다. |
| `_sell_prices(p_items, p_modifiers, p_max_multiplier)` | 정상 판매의 정렬, 배율, 추첨만 계산한다. 저장은 바꾸지 않는다. |

- 강화와 판매 후 보관은 `_sell_core` 뒤에 상태를 더 바꾸면 스냅샷을 다시 만들어 합친다.
- `consumable_sales`의 원소는 `{relic_id, value, remaining_uses}`로 정했다. 현재 해당하는 유물은 없다.
- `result`에는 §2.5의 필드에 `sale_type`, `new_legendary_count`, `sold[].consumed_relic_ids`를 더한다.
- `state_changes`에는 `pending_effects` 대신 상점 응답과 같은 `synergy`(`_synergy_active` 결과)를 넣는다. `relics`는 유물 상태가 바뀐 때만, `shop`은 갱신한 때만 넣는다.
- 보관 장비의 SB04는 `state_changes.buffs`에 `reason = 'STORED'`로 온다. 버프 화면에는 표시하지 않고 판매 확인창에만 쓴다.
- 응답 반영은 세 UseCase가 같은 순서를 되풀이하지 않도록 `SellManager`가 맡는다(§2.7 변경). 강화 콤보와 정지 상태는 `EnhanceManager`를 만들 때 더한다.
- 판매 연출은 `PlaySaleEffectUseCase`를 거친다. 강화의 자동 판매도 `SellManager.CreateSummary`의 결과를 이 UseCase에 넘긴다.
- 표시 가격은 장비나 재화가 바뀔 때 다시 계산한다. 유물 이동만으로 배율이 바뀌면 유물 화면 쪽에서 갱신을 알려야 한다.
- 회생 판정, 도감 발견, `sale_logs`는 해당 기능을 만들 때 `_sell_core`에 더한다.

## 게임필 연동 · 판매와 무료 교체

SellEffectView가 판매 성공 응답의 총액과 실제 수령액을 구분하고 재화 UI와 같은 증가분을 사용한다. 판매 후 0.2초는 거래 전체 기준이며 슬롯 수만큼 입력 제한을 늘리지 않는다. 자동 판매는 강화 응답에서만 시작한다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
