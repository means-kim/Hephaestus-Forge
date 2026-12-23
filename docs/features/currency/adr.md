# ADR-004. 재화 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-04 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 재화는 골드와 에테르 2종이다(§3.1). 골드는 강화에, 에테르는 유물 구매와 상점 새로고침에 쓴다. 재화를 직접 바꾸는 플레이어 행동은 없고, 강화·판매·상점 행동의 결과로만 바뀐다(§5.2~§5.3, §6.3~§6.4).
- 기획서는 클라이언트가 재화를 계산하고 로컬에 자동 저장하는 구조를 전제한다(§3.2, §17.2, §17.4 "WebGL 저장 방식은 데이터 저장 시스템에서 결정"). §0은 모든 값 변경을 서버 RPC 한 트랜잭션으로 처리하고 로컬 저장을 하지 않도록 정했다(§0-3.2, §0-3.6).
- 기획서가 요구하는 무결성(음수 방지, 상한 초과 저장 방지, 중복 지급·차감 방지, 이어하기 시 초기 재화 재지급 방지, §17.4)은 서버 트랜잭션과 요청 ID(§0-3.3)로 지킬 수 있다.
- 초기 재화 도감 보너스는 ADR-010을 적용한다. 긴급 복구·게임 오버 판정은 SYS-11에 남긴다.
- 상점은 "최초 에테르 획득 직후 일반 유물 보장"을 상점 저장 필드 없이 회차 획득 기록으로 판정하기를 권장한다(상점 기획서 §5.4, §19.1). 재화 통계가 이 판정의 근거가 된다.

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 골드·에테르 보유, 상한(골드 99,999,999,999 / 에테르 999)과 초과 소멸, 음수 방지, 부족 시 차단 |
| 구현 | 내부 함수 `_currency_earn`, `_currency_spend`, `_currency_init_run`, `_currency_snapshot` |
| 구현 | 회차 통계·전체 누적 통계(획득·소비 4항목), 회차 판매 에테르 획득량(상점 최초 에테르 판정용) |
| 구현 | 골드 축약 표기(만·억), 에테르 정수 표기, 골드 경고 상태(정상·주의·부족·무료), 재화 알림과 중복 알림 갱신, 결과 화면 통계 |
| SYS-11 연동 | 긴급 복구(§10, SYS-11), 진행 불가 상태와 게임 오버 판정(§9.3, §16.2, SYS-11) |
| 제외 | 공개 지급·차감 RPC, 클라이언트 쪽 재화 계산 확정, 로컬 저장(§3.1 자동 저장, §17.2, §17.4) → §0-3.6으로 대체 |
| 제외 | §14 분석 지표(순증감, 비율, 소비율)의 게임 내 표시. 결과 화면에는 §15.2의 4항목만 보인다. 분석은 DB 쿼리로 한다 |

### 2.2 도메인 모델

열거형 (`Currency/4.Domain/`)

```cs
public enum CurrencyType { Gold, Ether }
public enum CurrencyReason
{
    InitialReward, EquipmentSale, AutoSale, BulkSale, EnhancementCost, GreatSuccessRefund,
    RelicPurchase, RelicRefund, ShopRefresh, RelicEffect, SynergyEffect, EmergencyRecovery
}
public enum GoldState { Normal, Warning, Insufficient, Free }
public enum CurrencyNoticeType { GoldInsufficient, EtherInsufficient, GoldOverflow, EtherOverflow }
```

- `CurrencyReason`은 서버 `p_reason` 문자열(`snake_case`, 2.5)과 1:1로 대응한다. `EmergencyRecovery`는 값만 예약한다(I-06).
- §20.7 `TransactionType`은 두지 않는다. 대성공 반환은 `Earn` + `GreatSuccessRefund`로 표현한다(2.8).

Domain 클래스 (순수 C#, 표시와 버튼 활성화 판단용, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `CurrencyBalance` | 서버 스냅샷의 현재 골드(`long`), 에테르(`int`), 회차 초기 지급량 보관. `CanSpend(type, amount)` = 보유량 ≥ 요구량, 원본 정수로 판단 (§8.3, CUR-EX-28) |
| `CurrencyStatistics` | 획득·소비 4항목(`long`). 회차 통계와 전체 누적 통계에 같은 클래스를 쓴다 (§20.3) |
| `GoldFormatter` | 골드 축약 표기. 1만 미만은 천 단위 구분, 1만 이상은 만, 1억 이상은 억, 소수 둘째 자리 **절삭** (§11.2, §22.2). 정수 연산으로 한다(예: 만 단위는 `gold / 100`을 백분의 일 만 단위로 보고 출력) |
| `EtherFormatter` | 정수 전체 표시, 결과 화면 누적값은 천 단위 구분 (§11.3, §15.3) |
| `GoldStateJudge` | 무료 강화면 `Free`, `gold < cost`면 `Insufficient`, `gold < cost × 경고 배율`이면 `Warning`, 아니면 `Normal` (§9.2, §9.3, §9.7). `cost × 배율`은 `long`으로 계산 |
| `CurrencyNoticePolicy` | 같은 `CurrencyNoticeType`이 표시 중이면 새로 만들지 않고 표시 시간만 갱신, 골드·에테르 알림 개별 관리, 부족 해소 시 부족 알림 제거 (§12.3, CUR-EX-25·26) |
| `GoldCounter` | 골드가 늘 때 보여 줄 중간값 계산. 세는 도중 값이 바뀌면 이어서 세고, 줄면 바로 바꾼다 (CUR-EX-27) |
| `CurrencyChange` | 서버 변동 결과(요청량, 실제량, 초과량, 변경 전후 보유량)를 연출·알림용으로 묶음 (§20.4) |

- 클라이언트는 재화 값을 계산해 확정하지 않는다. `CurrencyBalance`는 서버 응답의 `state_changes.currency`로만 바뀐다.

### 2.3 기획 데이터

`balance_rules`의 `currency` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

`currency_config` (1행) → `CurrencyConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int 키 | 1 | |
| `initial_gold` | bigint | 1000 | BaseGold (§7.2) |
| `initial_ether` | int | 0 | BaseEther (§7.3) |
| `max_gold` | bigint | 99999999999 | §5.8 |
| `max_ether` | int | 999 | §6.8. **에테르 상한의 유일한 출처** |
| `gold_warning_multiplier` | int | 5 | §9.2 |
| `display_decimal_places` | int | 2 | 클라이언트 전용 (§0-3.5) |
| `notice_duration` | numeric | 1.5 | 클라이언트 전용. 기획서 "미정"(§20.1) → 임시값 |
| `is_placeholder` | boolean | true | `notice_duration` 임시값 때문 |

- `game_saves.current_gold`와 `current_ether`의 하한은 모두 0이다. DB-01 §9의 상한 제약과 일치시킨다.
- 판매의 `sell_config`, 상점 설정에는 에테르 상한을 두지 않는다. 다른 기능이 상한이 필요하면 `currency_config.max_ether`를 읽는다(판매 ADR 2.3과 같은 결정).
- 레벨별 에테르 지급량(§6.5, §6.6)은 재화가 아니라 판매가 소유한다(`sell_price_table.base_ether_reward`). 재화는 받은 수량을 지급만 한다.
- 강화 비용(§5.4)과 대성공 반환율 30%(§5.6)는 강화 기능의 기획 데이터다. 재화는 금액을 받아 차감·지급만 한다.

### 2.4 유저 데이터

`game_saves.current_gold`는 0~99,999,999,999, `current_ether`는 0~999다. 통계와 지급 내역은 `game_runs.run_statistics`에 회차별로 남긴다.

| 회차 필드 | 타입 | 설명 |
| --- | --- | --- |
| `run_initial_gold` | bigint | 이번 회차 초기 지급 골드 (§14.4 계산용) |
| `run_initial_ether` | int | 이번 회차 초기 지급 에테르 |
| `is_initial_reward_granted` | boolean | 초기 재화 지급 완료 여부 |
| `run_gold_earned` | bigint | 회차 골드 획득량(실제 지급분) |
| `run_gold_spent` | bigint | 회차 골드 소비량(실제 차감분) |
| `run_ether_earned` | bigint | 회차 에테르 획득량 |
| `run_ether_spent` | bigint | 회차 에테르 소비량 |
| `run_sale_ether_earned` | bigint | 회차 **판매로 얻은** 에테르 실제 지급량. 사유가 `equipment_sale` / `auto_sale` / `bulk_sale`인 에테르 지급만 더한다. 판매에 붙는 유물 추가 에테르도 같은 판매 지급에 합쳐 들어오므로 포함된다 |

결과 화면의 평생 재화 합계는 보존된 필수 회차 통계를 한 회차당 한 번씩 집계한다. 아래 항목은 조회 결과다.

| 누적 필드 | 타입 | 설명 |
| --- | --- | --- |
| `total_gold_earned` | bigint | 전체 누적 골드 획득량 |
| `total_gold_spent` | bigint | 전체 누적 골드 소비량 |
| `total_ether_earned` | bigint | 전체 누적 에테르 획득량 (999 초과 가능, §15.3) |
| `total_ether_spent` | bigint | 전체 누적 에테르 소비량 |

- 재화 변동과 회차 통계를 같은 거래에서 갱신한다. 종료 시 중복 가산하지 않는다. 선택적 분석 참여 여부는 결과 화면에 영향을 주지 않는다.
- `run_sale_ether_earned`를 `run_ether_earned`와 따로 두는 이유: 회차 에테르 획득량에는 초기 지급(도감 성장에 따라 0~8)이 들어가므로 "최초 에테르 획득"을 판정할 수 없다(상점 기획서 §19.1 "초기 에테르와 도감 지급 에테르의 구분"). 상점은 이 값이 0에서 0보다 커지는 판매를 최초 에테르 획득으로 본다.
- 누적 통계가 `bigint` 상한에 닿으면 상한에서 멈춘다(`least`). 실제로는 닿지 않는 값이지만 연산 오류로 트랜잭션이 깨지지 않게 한다(§17.4 마지막 항목, §22.2).
- 종료 결과는 `game_runs.final_state`에 확정한다. 결과 미확인 상태로 재접속하면 종료 당시 요약을 보여 준다.

### 2.5 서버 RPC / 내부 함수

재화에는 공개 RPC가 없다(§0-3.4). 모든 변동은 다른 기능의 공개 RPC 트랜잭션 안에서 아래 내부 함수로만 일어난다. 네 함수 모두 `security definer`이고 `authenticated`·`anon` 실행 권한을 회수한다(§0-3.3).

#### 공통 규칙

- `p_currency`는 `gold` 또는 `ether`다. `p_reason`은 `initial_reward`, `equipment_sale`, `auto_sale`, `bulk_sale`, `enhancement_cost`, `great_success_refund`, `relic_purchase`, `relic_refund`, `shop_refresh`, `relic_effect`, `synergy_effect`, `emergency_recovery`(예약) 중 하나다. 목록 밖 값이면 `INVALID_CURRENCY_REASON`. 차감은 `enhancement_cost`, `relic_purchase`, `shop_refresh`만, 지급은 나머지만 받는다. 방향이 바뀐 사유도 같은 코드로 거절한다.
- 금액이 음수면 `INVALID_AMOUNT`(CUR-EX-01, CUR-EX-11). 0이면 보유량과 통계를 바꾸지 않고 결과만 돌려준다(CUR-EX-02).
- 호출한 공개 RPC가 잠근 `game_saves`를 사용한다. 현재 저장이 없으면 `CURRENCY_NOT_INITIALIZED`다.
- 오류는 `raise exception using errcode = 'P0001', message = '<코드>'`로 던진다. 공개 RPC의 공통 예외 처리 블록이 재화·통계를 포함한 행동 전체를 되돌리고 오류 응답을 기록한다(§0-3.3, CUR-EX-20).
- 계산은 `numeric`으로 하고 결과만 `bigint`/`int`로 넣는다(§0-3.2). 재화 함수 자체에는 반올림이 없다. 금액 반올림(판매가, 대성공 반환 `round(cost × 0.3)`)은 호출하는 기능이 `numeric round()`로 끝낸 정수를 넘긴다.

#### 내부 함수 `_currency_earn`

```sql
_currency_earn(p_user uuid, p_currency text, p_amount bigint, p_reason text) returns jsonb
```

- `_sell_core`(판매), `enhance_equipment`(대성공 반환 등), `_currency_init_run`(초기 지급), `purchase_relic`(교체 순반환)가 호출한다.
- 처리 순서 (§8.1)
  1. 인자 검증, 행 잠금.
  2. `capacity = max - current`, `actual = least(p_amount, capacity)`, `overflow = p_amount - actual` (§5.8, §6.8). 상한은 `currency_config`에서 읽는다.
  3. 보유량에 `actual`을 더한다.
  4. 회차 획득량과 누적 획득량에 `actual`만 더한다(§8.5, §13.4, §13.7, CUR-EX-32).
  5. `is_first_sale_ether`는 기본값이 false다. 에테르이고 판매 사유 3종 중 하나면 `run_sale_ether_earned`에 `actual`을 더한다. 0에서 양수로 바뀌면 true다. `_sell_core`는 이 값을 `_shop_auto_refresh`에 전달한다.
- 반환: `{ currency, reason, requested, actual, overflow, previous, current, is_first_sale_ether }` (§20.4 `CurrencyTransactionResult`).
- 호출한 기능은 `overflow`를 응답 `result`에 넣어 초과 안내를 띄우게 한다(판매 ADR의 `gold_overflow`, `ether_overflow`).

#### 내부 함수 `_currency_spend`

```sql
_currency_spend(p_user uuid, p_currency text, p_amount bigint, p_reason text) returns jsonb
```

- 호출처: `enhance_equipment`(`enhancement_cost`), `purchase_relic`(`relic_purchase`), `refresh_shop`(재화 사유 `shop_refresh`, 유료 새로고침만).
- 처리 순서 (§8.3)
  1. 인자 검증, 행 잠금.
  2. `current < p_amount`이면 골드는 `INSUFFICIENT_GOLD`, 에테르는 `INSUFFICIENT_ETHER`(CUR-EX-12·13). 같으면 정상 차감해 0이 된다(CUR-EX-14).
  3. 보유량에서 빼고, 회차 소비량과 누적 소비량에 더한다(§13.5).
- 반환: `{ currency, reason, requested, actual, overflow: 0, previous, current }`.
- 무료 강화, 99강 최종 강화, 판매로 인한 무료 상점 갱신은 호출하는 기능이 `_currency_spend`를 부르지 않는다. 그래서 소비 통계도 늘지 않는다(§8.5, CUR-EX-15·16·17).
- 대성공은 강화 RPC가 `_currency_spend(p_user, 'gold', 비용, 'enhancement_cost')` 후 `_currency_earn(p_user, 'gold', 반환액, 'great_success_refund')`을 같은 트랜잭션에서 부른다. 소비와 획득을 각각 기록한다(§13.6, CUR-EX-31). 무료 강화에는 두 호출이 모두 없다(CUR-EX-09). 유료 대성공의 반환액은 실제 지불액의 30%를 반올림한다. R12는 환급 전 지불액이 양수인 강화만 집계한다. +99·R12·SB02·R08은 모두 무료다.
- 유물 교체 구매는 반환액에서 가격을 뺀 순액 기준이다. 양수면 `relic_refund`로 지급하고 음수면 절댓값을 `relic_purchase`로 차감한다. 0이면 두 함수 모두 생략한다. 회차 판매 에테르 누계에는 포함하지 않는다.

#### 내부 함수 `_currency_init_run`

```sql
_currency_init_run(p_user uuid, p_gold_bonus bigint default 0, p_ether_bonus integer default 0) returns jsonb
```

- 호출처: `start_game`(Core)만. 이어하기는 `start_game`을 부르지 않으므로 초기 재화가 다시 지급되지 않는다(§7.5, CUR-EX-30).
- 처리 순서 (§7.5, §16.2)
  1. `start_game`이 만든 새 `run_id`와 이전 회차의 마감 여부를 확인한다.
  2. 새 회차의 잔액·회차 통계는 0, `is_initial_reward_granted`는 false로 초기화한다. 이전 회차 요약은 남긴다.
  3. `initial_gold = least(max_gold, base_gold + dex_gold_bonus)`, `initial_ether = least(max_ether, base_ether + dex_ether_bonus)` (§7.2, §7.3). 보너스는 `start_game`이 `_codex_growth`로 계산해 인자로 넘긴다. 골드 최대 4000·에테르 최대 8이다(ADR-010, CDX-09).
  4. `run_initial_gold`, `run_initial_ether`를 기록한다.
  5. `_currency_earn(p_user, 'gold', initial_gold, 'initial_reward')`. 에테르가 0보다 크면 에테르도 같은 사유로 지급한다. 초기 지급은 회차·누적 획득량에 들어간다(§7.5, CUR-EX-29). 사유가 판매가 아니므로 `run_sale_ether_earned`는 0으로 남는다.
  6. `is_initial_reward_granted = true`. 이미 지급한 회차에서 다시 부르면 `INITIAL_REWARD_ALREADY_GRANTED`로 거절한다.
- 반환: `_currency_snapshot(p_user)`.

#### 내부 함수 `_currency_snapshot`

```sql
_currency_snapshot(p_user uuid) returns jsonb
```

- 응답의 `state_changes.currency`에 넣는 값이다. 판매 ADR 응답이 이미 이 이름을 쓴다.
- 모양: `{ gold, ether, run_initial_gold, run_initial_ether, run_stats: { gold_earned, gold_spent, ether_earned, ether_spent, sale_ether_earned }, lifetime_stats: { gold_earned, gold_spent, ether_earned, ether_spent } }`.
- 재화를 바꾸는 모든 공개 RPC와 `load_game`, `start_game`이 이 값을 응답에 넣는다. 클라이언트는 받은 값으로 통째로 덮어쓴다.

#### 내부 판정 사유와 공개 오류

| 코드 | 조건 |
| --- | --- |
| `INSUFFICIENT_GOLD` | 골드 부족 (CUR-EX-12, CUR-TC-21) |
| `INSUFFICIENT_ETHER` | 에테르 부족 (CUR-EX-13, CUR-TC-40) |
| `INVALID_AMOUNT` | 음수 금액 (CUR-EX-01, CUR-EX-11, CUR-TC-26) |
| `INVALID_CURRENCY_REASON` | 허용되지 않은 재화 종류 또는 사유 |
| `CURRENCY_NOT_INITIALIZED` | 해당 회차의 현재 저장이 없음 |
| `INITIAL_REWARD_ALREADY_GRANTED` | 초기 재화를 이미 지급한 회차 |

공개 응답에는 `INSUFFICIENT_*`만 그대로 나간다. 인자 오류 두 가지는 `INVALID_REQUEST`, 아래 두 가지는 `INVALID_GAME_STATE`로 바꾼다.

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §17.2 신규 회차 초기 재화 지급 | `start_game` 트랜잭션 안의 `_currency_init_run` |
| §17.2 강화 비용 차감·대성공 반환 | `enhance_equipment` 트랜잭션 하나. 차감과 반환을 함께 확정 (§17.2 마지막 문단) |
| §17.2 정상·자동·일괄 판매 | `sell_equipment` / `sell_equipment_batch` / `enhance_equipment` 안의 `_sell_core` (판매 ADR 2.6) |
| §17.2 유물 구매, 유료 상점 새로고침 | `purchase_relic`, `refresh_shop` 트랜잭션 |
| §17.2 유물에 의한 재화 획득 | 그 효과가 발동한 행동의 RPC 트랜잭션 |
| §17.2 게임 오버, 엔딩 도달 | 재화는 이미 매 변동 때 확정되어 있다. 따로 저장하지 않는다. 회차 마감은 `_run_finish`가 담당한다 |
| §17.2 회생 | 진행 가능성을 SYS-11에서 검사하고 실제 원인 거래만 기록한다. |
| §17.3 처리 원자성 | RPC 하나 = 트랜잭션 하나. 오류 시 전체 롤백 (§0-3.2) |
| CUR-EX-06·19, CUR-TC-18·27 중복 요청 | `processed_requests`의 요청 ID로 저장된 응답을 돌려준다 (§0-3.3, I-07) |
| CUR-EX-38, CUR-TC-73·74 | `load_game`의 확정 잔액을 사용한다. 재실행 복구 규칙은 §0-3.6을 따른다. |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `GoldView` | 골드 축약 표시, 획득 시 카운팅, 소비 시 즉시 갱신과 아이콘 반동, `GoldState`별 색상·경고 아이콘 (§9.4, §11.2, §11.4, §11.5). 카운팅 중 값이 바뀌면 최신 값으로 이어서 센다(CUR-EX-27) |
| UI | `EtherView` | 에테르 정수 표시, 연출 없이 즉시 갱신 (§11.3, §11.8) |
| UI | `CurrencyNoticeView` | 재화 UI 주변 안내 문구(부족, 상한 도달, 초과 소멸량). `CurrencyNoticePolicy`로 중복 생성 방지 (§12) |
| UI | `CurrencyResultStatsView` | 결과 화면의 이번 회차·전체 누적 4항목 표 (§15.2, §15.3) |
| UseCase | `GetCurrencyDisplayUseCase` | 표시 문자열과 `GoldState` 제공. 강화 비용 미리보기와 무료 여부는 강화 기능이 `CurrencyManager.SetEnhanceCost(cost, isFree)`로 넘긴다(§0-3.2 서버 미리보기 값) |
| UseCase | `ShowCurrencyChangesUseCase` | 다른 기능 응답의 변동 결과(초과량 등)를 받아 알림과 연출 요청을 만든다. 상태를 적용한 뒤 `Execute(변동 DTO들)`를, 비용이 모자라면 `NotifyShortage(재화, 비용)`를 부른다 |
| UseCase | `GetRunCurrencyStatisticsUseCase` | 결과 화면용 회차·누적 통계 제공 |
| Manager | `CurrencyManager` | `CurrencyConfigDto`, `CurrencyBalance`, 회차·누적 `CurrencyStatistics` 보관. `ApplyStateChanges(state_changes)`, `ApplySnapshot(CurrencySnapshotDto)`, `SetEnhanceCost`, `CanSpend`, 변경 이벤트. 서버 값과 어긋남이 의심되면 Core에 재동기화를 요청한다 |
| Domain | 2.2의 클래스와 DTO | `CurrencyConfigDto`, `CurrencySnapshotDto`, `CurrencyRunStatsDto`, `CurrencyLifetimeStatsDto`, `CurrencyChangeDto` |
| Repository | Core의 조회 경로 | `load_game` 및 원인 RPC의 재화 스냅샷을 사용한다. 재화 직접 읽기·쓰기 경로를 만들지 않는다. |

- `CurrencyConfigDto`는 회차마다 바뀔 수 있어 `CurrencyManager`가 필요할 때 `MasterDataManager.Rules`에서 읽는다(CORE-06 약속).
- 응답 반영: 판매·강화·상점 UseCase가 응답의 `StateChanges`를 `CurrencyManager.ApplyStateChanges`에 넘긴다(판매 ADR 2.7과 같은 방식). 재화 쪽 UseCase는 다른 기능을 부르지 않는다.
- 부족 사전 차단: 강화·구매 UI는 `CurrencyManager.CanSpend`로 버튼 상태와 "부족합니다" 알림을 정한다. 부족하면 RPC를 보내지 않는다. 새로고침 UI는 상점 무료 잔여량을 먼저 확인하고 무료가 없을 때만 에테르 부족으로 차단한다. 서버가 `INSUFFICIENT_*`를 돌려주면 같은 알림을 띄우고 상태를 다시 불러온다(§0-3.2).
- 판매 버튼·보관함 버튼 강조(§9.4 아래 문단)는 `GoldState`를 받아 판매 UI(`SellPriceView`)와 보관함 UI가 정한다.
- 금화 이동 파티클과 판매 연출은 판매의 `SellEffectView`가 맡고, `GoldView`는 숫자 카운팅만 한다(§11.4).
- UI → UseCase → Manager → Domain 방향을 지킨다. 현재 저장을 읽는 RPC는 Core Manager가 Repository를 통해 호출한다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §3.1, §3.2, §17.2, §17.4 | 재화 변동 결과를 자동 저장(WebGL 저장) | 로컬 저장 없음. 각 행동의 RPC 트랜잭션 안에서 확정 | §0-3.6, I-01 |
| §8.1, §8.3 | 클라이언트가 지급·차감 계산 후 저장, UI 갱신 | 서버 내부 함수가 계산·확정, 클라이언트는 `state_changes.currency`로 덮어씀 | §0-3.2 |
| §11.5 | 강화 비용 소비 시 골드 즉시 감소 | 강화 RPC 응답이 온 시점에 감소(망치를 내려칠 때) | I-03 |
| §7.1~§7.4 | 초기 재화 = 기본 + 도감 보너스 | 골드 최대 4000·에테르 최대 8 보너스 | ADR-010 |
| §9.3 | 진행 불가 상태 | 회생 검사는 최종 거래 상태에서 진행 기능이 수행한다. | ADR-011 |
| §10 | 복구 수단 검사 | 실제 비용·무료 강화·판매·교체 구매 경로를 평가하며 임의의 재화를 지급하지 않는다. | ADR-011 |
| §16.2 | 종료 결과와 재시작 | 미확인 결과를 복구하고 새 게임은 `start_game`으로 연다. | SYS-12 I-04 |
| §20.1 | `minGold`, `minEther` 설정값 | DB `check` 제약으로 고정 | 최소값 0은 바뀌지 않는 규칙 |
| §20.1 | `notificationDuration` 미정 | 1.5초 임시값, `is_placeholder = true` | UI 검증 전 제안 |
| §20.2, §20.5 | 재화 저장 | 현재 잔액과 회차 통계·종료 요약을 분리한다. | DB-01 §8~9 |
| §20.7 | `TransactionType`에 `Refund` | 두지 않는다. 대성공 반환은 사유 `great_success_refund`인 획득 | §13.6이 반환을 획득으로 기록 |
| §20.12 | 재화 배율은 `double` | 서버 `numeric`, 클라이언트 `decimal` | §0-3.2 |
| §17.1 | 통계 항목에 판매 에테르 구분 없음 | `run_sale_ether_earned` 추가 | 상점 최초 에테르 판정 (상점 기획서 §5.4, §19.1) |
| §14 | 분석 지표 | 게임 안에 계산·표시하지 않는다. DB 쿼리로 분석 | §15.1 "진행 중 통계 화면 없음" |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 저장 방식 | Supabase만 쓴다. 로컬 저장 없음 | §0-3.6, I-01 |
| 공개 지급·차감 RPC | 없음. 내부 함수 3종(`_currency_earn`, `_currency_spend`, `_currency_init_run`)과 스냅샷 함수만 | §0-3.4 |
| 에테르 상한 출처 | `currency_config.max_ether` 하나 | 판매 ADR 2.3 |
| 골드 축약 표기 | 소수 둘째 자리 절삭. 실제 보유량보다 크게 보이지 않게 한다. 지불 가능 판단은 원본 정수 | §11.2, §22.2 권장안 |
| 에테르 999에서 판매 시 상점 갱신 | 실제 지급량이 0이어도 지급 자격이 있으면 갱신. 판정은 판매(`_sell_core`)가 한다 | I-13, §22.2 |
| 최초 에테르 획득 판정 | 상점 저장 필드 없이 `run_sale_ether_earned`가 0에서 양수로 바뀐 판매. `_currency_earn`이 `is_first_sale_ether`로 알려 준다 | I-13, 상점 기획서 §19.1 |
| 누적 통계 범위 초과 | `bigint`, 상한에서 멈춤 | §22.2 구현안 |
| 긴급 복구, 게임 오버 판정 | SYS-11에서 확정 | I-06 |
| 네트워크 실패 | 일시 오류만 동일 ID로 최대 3회 재시도 후 수동 복구. 실패 중에는 재화 표시를 바꾸지 않는다 | I-07 |
| 회차 종료 | 결과 화면 후 새 회차. 재화와 회차 통계는 초기화, 누적 통계는 유지 | I-08 |
| 반올림 | 서버 `numeric round()`, 클라이언트 `MidpointRounding.AwayFromZero`. 단 골드 표시 축약은 절삭 | §0-3.2, §11.2 |

## 3. 결과

- 장점
  - 재화를 조작할 수 없다. 클라이언트에는 쓰기 경로가 아예 없다(공개 RPC 없음, 테이블 쓰기 권한 없음).
  - 상한, 초과 소멸, 통계 규칙이 `_currency_earn`/`_currency_spend` 두 함수에만 있다. 판매·강화·상점이 같은 규칙을 쓴다(§3.2 "모든 시스템에서 공통 규칙").
  - 각 회차의 통계를 한 번씩 합산하므로 결과 재열람으로 누적량이 늘지 않는다.
  - 새 회차 ID와 초기화한 현재 잔액으로 이전 회차의 금액 이월을 방지한다.
- 단점
  - 강화 비용 차감이 응답 후에 보이므로 §11.5 "즉시 감소"보다 늦게 반응한다.
  - 재화가 바뀌는 모든 RPC가 `_currency_snapshot`을 응답에 넣어야 한다. 빠뜨리면 화면 값이 낡는다.
  - 표시용 경고 상태(C#)는 강화 비용 미리보기에 기대므로 강화 응답이 늦으면 경고 갱신도 늦다.
- 위험
  - `bigint` 골드를 JSON 숫자로 주고받는다. 최대 99,999,999,999는 2^53보다 작아 정밀도 손실은 없지만, DTO는 반드시 `long`으로 받는다.
  - 내부 함수가 오류를 `raise`로 던지고 공개 RPC가 잡는 방식은 모든 공개 RPC가 같은 예외 처리 틀을 가져야 동작한다. Core의 공개 RPC 틀에 넣어야 한다(4장).

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 회생 경로 검증 | 가상 판매·구매를 실제 거래로 기록하지 않는지 확인 | 게임 진행 (SYS-11) |
| 저장 검증 | 회차별 요약과 현재 잔액, 중복 지급 방지 검증 | SYS-12 |
| 경고 색상, 알림 시간, UI 배치 | §9.5 색상, `notice_duration` 확정값 | UI/UX 기획서 |
| 초기 골드·상한 적절성 | `currency_config` 값 교체 | 경제·밸런스 기획서 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 새 회차 시작 골드는 1000 + 장비 등록 보상(최대 1700) + 장비 완성 300 + 전체 완성 2000으로 최대 5000이다. 시작 에테르는 시너지 등록 수 + 시너지 완성 2로 최대 8이다. 현재 회차 잔액에는 소급하지 않는다.
- 무료 새로고침 잔여량은 상점 소유 상태다. 무료 잔여량이 있으면 에테르 0에서도 수동 갱신을 허용하며 에테르 소비 통계는 유지한다. 초기 에테르는 판매 실수령 누계에 넣지 않는다.

## LOG-01 분석 연동

동의한 사용자의 `currency_logs`에는 원인 이벤트 ID와 이전·실제 증감·이후 잔액을 기록한다. 상한으로 소실된 양은 실제 수령액과 구분한다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## 게임필 연동 · 실수령과 잔액

ShowCurrencyChangesUseCase가 실제 증감과 최신 잔액을 전달한다. 도착 시 표시만 갱신하고 판단에는 확정 정수를 사용한다. 연속 지급 중 이전 도착 콜백으로 잔액을 되돌리지 않는다. 규모별 금액 경계는 미정이다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
