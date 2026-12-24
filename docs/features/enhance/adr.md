# ADR-001. 강화 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-01 v1.1) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 강화는 게임의 핵심 행동이다. 강화 1회에 골드 차감·반환, 장비 단계 변경·파괴·신규 생성, 콤보, 유물 사용 횟수·성장, 시너지 대기 효과, 자동 보관, 자동 판매(→ 재화·상점 갱신), 클리어가 함께 바뀐다(§4.1, §4.2, §19.5).
- 기획서는 입력 0.00초에 판정과 저장을 끝내고 0.2초 연출을 하는 로컬 처리를 전제한다(§4.3). §0은 판정을 서버 RPC 한 트랜잭션에서 하고(§0-3.2, I-02), 응답을 기다리는 동안 망치를 들어 올리는 연출로 지연을 가린다고 정했다(I-03).
- 0~98강 확률표와 10강 단위 비용 배율 M(L)은 경제 기획서로 미뤄져 있다(§6.1, §7.2, §22.1). 임시값으로 시작한다(I-05).
- 성공 계열의 상한·하한과 파괴·대성공 확률 증가분의 차감 기준은 인터뷰에서 확정했다(I-13, I-14).
- 기획서는 대성공으로 100강에 바로 도달할 수 있다고 쓰지만(§11.5), 유물 기획서 §12.7은 막는다. 인터뷰에서 100강은 99강 최종 강화로만 도달한다고 정했다(I-09).

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 강화 입력(좌클릭, Space), 입력 간격 0.2초, 길게 누르기 반복 없음, UI 위 클릭 무시, 동시 입력 1회 처리(§3.2, ENH-EX-05·06·12) |
| 구현 | 강화 가능 조건 ENH-C01~C10(C07 게임 오버 판정 제외), 6종 결과 판정, 대성공·대실패 변동량, 대성공 30% 반환 |
| 구현 | 확률 보정·재분배·상한·하한(§6), 비용 공식과 유물 비용 배율(§7, 유물 §12.5), 무료 강화(§7.7) |
| 구현 | 콤보(§8.2), 파괴 보호 순차 판정, 하락 방어, 안전 구간(§9), 장비별 보호 기록 |
| 구현 | 5강 외형 진화 0.5초 제한, 10강 특수 강화 연출(§10), 99강 최종 강화와 클리어(§11) |
| 구현 | 목표 강화 설정, 자동 보관, 자동 판매, 99강 입력 중단과 재개(§12, I-10) |
| 구현 | 메인 화면 정보, 상세 확률 화면, 골드 부족 피드백, 결과별 연출과 사운드 연결(§15) |
| 구현 | 파괴 버프 지급·귀속·소비와 상세 확률 보정, B02 시간 검증(ADR-009 §2.3~2.6) |
| 연동 | 회생 판정·결과·엔딩은 SYS-11, 저장과 복구는 SYS-12를 적용한다. |
| 제외 | 클라이언트 쪽 판정·저장, 로컬 저장 → §0-3.2, §0-3.6으로 대체 |

### 2.2 도메인 모델

열거형 (`Enhance/4.Domain/`)

```cs
public enum EnhanceResultType { GreatSuccess, Success, Failure, Slip, GreatFailure, Destruction }
public enum EnhanceState { Idle, Requesting, Animating, SpecialAnimating, Cooldown, TargetReached, Cleared }
public enum ProtectionKind { None, FullProtection, DropReplacement, DropNullified }
public enum FreeEnhanceSource { None, FinalEnhance, RelicCycle, PendingEffect, Emergency }
```

- `EnhanceState`는 기획서 §20.9에서 `Resolving`과 `ProcessingEquipment`를 `Requesting` 하나로 합치고 `GameOver`를 뺐다(2.8).

Domain 클래스 (순수 C#, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `EnhanceGate` | ENH-C01~C10 중 클라이언트가 아는 조건 검사. 골드 판단은 서버 미리보기 값(`cost`, `is_free`, `emergency_free_available`)으로 한다 |
| `EnhanceStateMachine` | `EnhanceState` 전이와 상태별 행동 가능 여부(§4.5) |
| `EnhanceCooldownPolicy` | 접수 시각 + 200ms, 응답 처리 완료, 연출 제한 해제 중 가장 늦은 시점에 입력을 허용한다. 최초 외형 진화 제한은 0.5초다. |
| `EnhancePresentationPlan` | 응답을 연출 단계 목록으로 변환: 특수 강화(시작 전/결과 공개 시), 결과별 연출, 보호 발동, 외형 진화, 자동 보관·판매, 신규 장비, 클리어 |
| `ComboTier` | 콤보 값으로 연출 단계(§8.5) 결정. 수치는 기획 데이터 |
| `TargetLevelRule` | 목표 단계 입력 검증(1~99), 보관함이 가득 찼을 때 자동 판매 안내 여부(§12.6) |
| `ProbabilityBreakdown` | 서버 미리보기의 단계별 확률(기본 → 유물 → 시너지 → 최종)을 상세 화면용 행으로 변환(§15.2) |

- **확률과 비용은 C#에서 계산하지 않는다.** 표시 확률과 판정 확률이 같아야 하므로(§1.3 일관성, ENH-TC-30) 서버 미리보기 값만 쓴다(§0-3.2). 판매가와 달리 표시용 C# 계산을 두지 않아 어긋날 일이 없다.
- 반올림이 필요한 표시 변환(백분율 소수 첫째 자리)은 `MidpointRounding.AwayFromZero`, `decimal`을 쓴다.

### 2.3 기획 데이터

`balance_rules`의 `enhancement` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

`enhance_config` (1행) → `EnhanceConfigDto` (기획서 §20.1)

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int 키 | 1 | |
| `min_level`, `max_level` | int | 0, 100 | |
| `base_cost` | bigint | 10 | 기록용. 비용은 `enhance_costs`가 원본 |
| `cost_growth_rate` | numeric | 1.1 | 기록용 |
| `cost_section_interval` | int | 10 | 기록용 |
| `great_success_refund_rate` | numeric | 0.3 | |
| `min_success_rate` | numeric | 0.40 | 성공 계열 하한 |
| `max_success_rate` | numeric | 0.95 | 일반 강화 성공 계열 상한 |
| `synergy_max_success_rate` | numeric | 0.98 | S01 활성 시 일반 강화 상한 |
| `max_destroy_rate` | numeric | 0.20 | |
| `final_success_rate`, `final_destroy_rate` | numeric | 0.80, 0.20 | 99강 기본 |
| `final_max_success_rate`, `final_min_destroy_rate` | numeric | 0.95, 0.05 | |
| `min_target_level`, `max_target_level` | int | 1, 99 | |
| `input_cooldown` | numeric | 0.2 | 클라이언트 전용(§0-3.5) |
| `evolution_cooldown` | numeric | 0.5 | 클라이언트 전용 |
| `hammer_strike_time` | numeric | 0.08 | 클라이언트 전용. 응답 후 타격까지. 시점 변경 보류 |
| `special_interval` | int | 10 | |
| `special_effect_duration` | numeric | 0.8 | 클라이언트 전용, 임시값(게임필 기획서) |

- `baseInitialLevel`, `maxInitialLevel`, `evolutionInterval`은 장비 기능의 `equipment_config`에 둔다(ADR-002). 값의 출처를 하나로 한다.

`enhance_probabilities` (100행, level 0~99) → `EnhanceProbabilityDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `level` | int 키 | 0~99 |
| `great_success`, `success`, `failure`, `slip`, `great_failure`, `destroy` | numeric(6,4) | 0~1 범위(§20.2). 행 합계 1 (check 제약) |
| `is_placeholder` | boolean | I-05 |

- 99행은 기획서 §11.2 값(0 / 0.80 / 0 / 0 / 0 / 0.20), `is_placeholder = false`.
- 0~98행 임시값 (I-05, `is_placeholder = true`). 아래 기준점 사이 단계는 선형 보간하고 0.0001 단위로 반올림한 뒤 합계 오차는 `failure`에서 맞춘다.

| 기준 단계 | 대성공 | 성공 | 실패 | 미끄러짐 | 대실패 | 파괴 | 근거 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| +0 | 5% | 90% | 5% | 0% | 0% | 0% | §6.2 "매우 쉬움", 성공 계열 상한 95% |
| +20 | 5% | 70% | 17% | 6% | 1% | 1% | §6.2 구간 경계 |
| +30 | 5% | 65% | 18% | 8% | 2% | 2% | 장비 §3.3 "+30 기본 성공 65%" |
| +50 | 5% | 55% | 20% | 12% | 5% | 3% | §6.4 예시표 |
| +60 | 5% | 50% | 24% | 12% | 4% | 5% | §6.6 예시표 |
| +80 | 5% | 40% | 26% | 15% | 6% | 8% | §6.2 "매우 어려움" |
| +98 | 5% | 35% | 25% | 15% | 8% | 12% | 성공 계열 하한 40%, 파괴 상한 20% 이내 |

`enhance_costs` (100행, level 0~99) → `EnhanceCostDto` (기획서 §20.3)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `level` | int 키 | 0~99 |
| `section_multiplier` | numeric(10,6) | M(L). 임시값 1.0 (§7.3 가정, I-05) |
| `cost` | bigint | `round(10 × 1.1^L × M(L))`, numeric 계산. 99행은 0(§7.3 무료) |
| `cumulative_cost` | bigint | B(L) = Σ_{i<L} cost(i). 판매 `sell_price_table.base_cumulative_cost`와 같은 값 |
| `is_placeholder` | boolean | 0~98행 true |

- 결과 예시: +0 10 G, +10 26 G, +50 1,174 G, +98 113,889 G(§7.3과 같다).

`enhance_level_deltas` (8행) → `EnhanceLevelDeltaDto` (기획서 §20.4 초기 데이터 그대로)

- `rule_level`은 `enhance_probabilities`와 `enhance_costs`에서 강화 단계이고, `enhance_level_deltas`에서는 0~7의 순번, `enhance_combo_tiers`에서는 `tier`다.

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `result_type` | text | `great_success` / `great_failure` |
| `level_delta` | int | +2~+5, -2~-5 |
| `weight` | numeric(6,4) | 0.25×4, 0.50/0.30/0.15/0.05 |

`enhance_combo_tiers` (기존 버전 5행, 신규 버전은 아래 게임필 연동 절 참조, 클라이언트 전용) → `EnhanceComboTierDto`: `min_combo`(0, 3, 5, 7, 10), `tier`, `is_placeholder = true` (§8.5 제안값).

연출 에셋(망치·불꽃·충격파 VFX, 결과별 SFX)은 `Assets/07_Data/Enhance/EnhanceEffectCatalog.asset`에 결과 종류별로 둔다(§0-3.5).

### 2.4 유저 데이터

`EnhanceStateDto`는 다음 위치에서 조합한다.

| 위치 | 필드와 제약 |
| --- | --- |
| `game_saves` | `current_level`, `highest_level`, `current_combo`. 활성 장비 단계와 일치하며 최고 단계는 하락하지 않는다. |
| `game_saves.play_state` | `paused_equipment_id`와 `consecutive_failure_count`. `paused_equipment_id`는 +99 도달·재장착·방어 시 활성 장비 UUID다. 연속 실패 수는 실패·미끄러짐·대실패 중 방어되지 않은 경우 증가하고 성공·대성공·실제 파괴 시 0이다. |
| `game_runs.run_statistics` | `attempt_count`와 `free_attempt_count`는 회차 누계다. |
| `player_progress` | `target_level`은 1~99 또는 null, `target_enabled`는 활성 여부다. 새 회차에도 유지한다. |

`start_game`이 `_enhance_init_run`으로 회차 값만 초기화한다. 유물별 주기와 소모는 `relic_state`에, 장비별 진화·보호 기록은 장비 인스턴스에 보존한다.

강화가 바꾸는 다른 기능의 데이터

| 바뀌는 데이터 | 소유 기능 | 쓰는 내부 함수 |
| --- | --- | --- |
| 골드 차감, 대성공 반환 | 재화 | `_currency_spend`, `_currency_earn` |
| 장비 단계·기록, 파괴, 신규 장비 | 장비 | `_equipment_apply_enhance`, `_equipment_delete`, `_equipment_create`, `_equipment_is_profitable` |
| 자동 보관 | 보관함 | `_storage_first_empty_slot`, `_storage_store_active` |
| 자동 판매(재화, 상점 갱신, 신규 장비, 콤보 포함) | 판매 | `_sell_core(p_user, 'auto', ...)` |
| 유물 효과, 보호 판정, 사용 횟수, 성장·충전 | 유물 | `_relic_modifiers`, `_relic_protect`, `_relic_after_action` |
| 시너지 효과, 다음 강화 대기 효과, 파괴 계승 | 유물 시너지 | `_synergy_active`, `_synergy_apply` |
| 최고 단계·시도, 종료 통계 | Core·진행 | `_run_record_enhance`, `_run_finish` |

### 2.5 서버 RPC / 내부 함수

#### 내부 함수 `_enhance_probabilities`

```sql
_enhance_probabilities(p_level int, p_mods jsonb, p_success_cap numeric) returns jsonb
```

- 순수 계산 함수다(테이블을 읽기만 한다). 일반·최종 강화의 판정과 `_enhance_preview`의 미리보기가 같은 함수를 써서 표시 확률 = 판정 확률을 보장한다(ENH-TC-30).
- `p_success_cap`: 일반 강화 성공 계열 상한. 호출자가 S01 활성이면 `synergy_max_success_rate`(0.98), 아니면 `max_success_rate`(0.95)를 넘긴다. 99강에서는 무시하고 `final_max_success_rate`를 쓴다.
- `p_mods`는 유물의 `success_add`, `great_success_add`, `break_add`에 `pre_roll`의 같은 키를 각각 한 번 더한 값과 `slip_reductions[]`, `great_fail_reductions[]`, `break_reductions[]`, `guaranteed_success`, `is_guaranteed_great`를 받는다. 0.10은 +10%p다. 상대 감소는 남는 비율 `Π(1-r)`로 적용한다. 누락값은 0, 빈 배열 또는 false다. `_buff_modifiers`의 가산·상대 감소도 각각 한 번만 합친다. B05 보장은 `guaranteed_success`와 별도 플래그로 받는다. 도감 보정은 0이다.
- 99강 전용 판정이 최우선이다. 일반 강화에서 SB04는 대성공 100%로 확정하고 B05·SB01·SB03을 보존한다. B05는 SB01·B02를 반영한 5단계의 대성공 확률 G를 유지하고 성공을 1−G로 정한다. 나머지는 0이며 6~8단계를 건너뛴다. 이때 B05와 보유 중인 SB01을 소모하고 SB03은 남긴다. 두 보장 모두 B01·B03은 보존한다.
- 일반 강화(0~98강) 계산 순서 (§6.11)
  1. `enhance_probabilities`에서 기본 확률 조회.
  2. 미끄러짐·대실패 상대 감소 → 감소분을 실패로 이전(유물 R05 규칙).
  3. 파괴 상대 감소 → 감소분을 성공으로 이전(§6.8).
  4. 파괴 확률 증가분은 일반 성공 확률의 잔량까지만 일반 성공에서 차감해 파괴에 더한다(I-14).
  5. 대성공 확률 증가분은 일반 실패·미끄러짐·대실패의 합계로 제한한다. 세 결과의 기존 확률에 비례해 차감한 만큼 대성공에 더한다(§6.7, I-14).
  6. 성공 증가분은 실패·미끄러짐·대실패에서 비례 차감한다(§6.7). 일반 상한은 95%다. S01은 성공 계열 95%를 넘길 때 파괴도 차감 대상에 포함한다. 네 결과의 잔량이 상한 도달 시 2%가 되도록 비례 차감한다. 어떤 단계에서도 차감 대상의 합보다 많이 빼지 않는다.
  7. 성공 계열이 `p_success_cap`을 넘으면 초과분을 성공(부족하면 대성공)에서 빼서 실패로 옮긴다. 파괴가 20%를 넘으면 초과분을 실패로 옮긴다(ENH-EX-15). 성공 계열이 40%보다 낮으면 실패·미끄러짐·대실패에서 부족분을 비례 차감해 성공에 더한다. 그래도 모자라면 파괴에서 뺀다(ENH-EX-14).
  8. B05 이외의 확정 성공(`guaranteed_success`)이면 대성공은 최대 0.95까지 유지하고, 성공 = 0.95 − 대성공, 실패 = 0.05, 나머지 0으로 한다(§6.9, 2.9).
  9. 분모가 0이면 비례 차감하지 않는다. 각 값을 0.0001 단위로 반올림하고 합계 오차는 실패에서 조정한다. 실패만으로 초과분을 뺄 수 없으면 다른 실패 계열부터 차감해 음수 없이 합계 1을 맞춘다(ENH-EX-17).
- 최종 강화(99강) 계산 (§11.3)
  - 기본 성공 0.80, 파괴 0.20. 성공 증가 → 파괴에서 직접 차감. 파괴 상대 감소 → 성공으로 이전.
  - 성공 ≤ 0.95, 파괴 ≥ 0.05. 확정 성공 발동 시 성공 0.95, 파괴 0.05(§22.2 제안 채택). 대성공·실패·미끄러짐·대실패는 0.
- 반환: `{ "final": {6개 값}, "steps": [{ "stage": "base"|"relic"|"synergy"|"buff"|"final", ...6개 값 }] }`. `steps`는 상세 확률 화면(§15.2)용이다.
- B01·B03을 뺀 분포에서 시작해 일반은 B03 → B01, 최종은 B01 → B03 순으로 추가한다. 매 단계 제한·반올림까지 끝낸 분포가 직전과 달라진 경우만 소비 후보에 넣는다. 일부 반영도 1회다. 보호로 결과가 바뀌어도 이 기준을 유지한다(ADR-009 §2.4).

#### 내부 함수 `_enhance_reset_combo`, `_enhance_preview`

```sql
_enhance_reset_combo(p_user uuid) returns void
_enhance_preview(p_user uuid) returns jsonb
```

- `_enhance_reset_combo`는 `combo = 0`, `paused_equipment_id = null`로 바꾼다. 활성 장비가 바뀌는 `_sell_core`(활성·자동 판매), `_storage_store_active`, `swap_equipment`가 호출한다. 보관 장비 판매나 슬롯 이동은 입력 정지를 해제하지 않는다. 교체 후 새 활성 장비가 99강이면 같은 함수가 즉시 해당 ID로 다시 정지한다.
- `_enhance_preview`는 아래 5~9단계와 같은 입력으로 `pre_roll`과 확률 계산만 수행한다. 난수 추첨, 비용 차감, 효과 소비는 없다. 골드가 부족해도 필요 비용을 반환한다. `state_changes.enhance.preview`에는 확률, `cost`, `is_free`, `free_source`, `emergency_free_available`, `is_special_attempt`를 담는다. 회차 종료 시에는 null이다. B02가 남아 있으면 B02 제외 미리보기도 함께 반환해 만료 시 즉시 전환한다.

#### 공개 RPC `enhance_equipment`와 `enhance_final`

일반 강화는 활성 장비 UUID를, 최종 강화는 활성 장비 UUID와 최종 시도 ID를 payload에 담는다. 두 요청 모두 B02 표본과 §0-3.3의 공통 필드를 전달한다. +99에서는 1.5초 홀드 완료 후 `enhance_final`만 한 번 호출한다. 취소 시 판정이나 정지 해제 요청을 보내지 않는다.
- 처리 순서 (한 트랜잭션, §4.2·§19.5·유물 §13.2 순서를 합친 것)
  1. §0-3.3의 인증·세션·소유권과 중복 처리를 적용한다.
  2. 신규 요청의 회차와 예상 버전을 대조하고 `_run_assert_in_progress`를 실행한다.
  3. 잠근 `game_saves`에서 활성 장비 UUID를 확인한다. 불일치 시 `INVALID_EQUIPMENT`로 거절한다.
  4. 일반은 +0~98의 정지되지 않은 장비만 허용한다. 최종은 +99와 `paused_equipment_id`가 일치할 때만 같은 거래에서 정지를 풀고 판정한다. +100은 양쪽 모두 거절한다.
  5. `_relic_modifiers(p_user, context, combo_before)`로 행동 시작 시점의 유물 수치와 `synergy`를 고정한다. `context`는 일반 `enhance`, 최종 `final_enhance`다. `synergy`에는 `_synergy_active`의 활성 목록과 대기 효과가 있다. 일반 강화에서만 S01 상한 0.98을 적용한다.
     - 최초 지급 단계와 현재 단계, 활성 버프를 고정한다. B02의 입력 시점 표본은 본인 인스턴스, 누적 시간의 비음수·단조 증가를 검증한다. B02가 없을 때만 두 값 모두 null이다. 만료 시 적용하지 않으며 재시도는 최초 표본을 유지한다(ADR-009 §2.6).
  6. 비용: L = 99이면 0(최종 강화, C02 면제). 아니면 `round(cost(L) × max(0.2, Π(1−감소율)) × Π(1+증가율))`(유물 §12.5).
  7. `_synergy_apply(p_user, 'pre_roll', context_json)`이 확률 가산값과 이번에 쓸 효과를 정한다. 비용 처리 순서는 최종 강화 → R12 → SB02 → 골드 지불 → 부족 시 R08이다. 무료인 경우 `free_source`는 원천에 따라 `final_enhance`, `R12`, `SB02`, `R08` 중 하나이며 유료면 null이다. 지불액은 무료이면 0, 아니면 6단계 비용이다. 지불액이 골드보다 크면 `INSUFFICIENT_GOLD`다.
  8. 지불액이 양수일 때만 `_currency_spend(p_user, 'gold', 지불액, 'enhancement_cost')`를 호출한다.
  9. `_enhance_probabilities`에 유물·시너지·버프 보정을 넘겨 최종 분포와 유효 소비 후보를 얻는다.
  10. 판정: 일반 강화에 SB04가 적용되면 대성공. 아니면 `random()` 한 번을 누적 확률(대성공 → 성공 → 실패 → 미끄러짐 → 대실패 → 파괴)에 대응(§6.4). 대성공·대실패면 `enhance_level_deltas` 가중치로 두 번째 난수(§6.4 끝).
  11. 결과 변경
      - 대성공: `L_new = min(99, L + Δ + 유물·시너지 추가량 + B06 추가량)`(유물 §12.7, I-09).
      - 성공: L < 99이면 `L_new = min(99, L + 1 + B07 추가량)`. L = 99이면 `L_new = 100`(최종 강화 성공).
      - 미끄러짐·대실패는 S04가 없을 때만 `_relic_protect(p_user, 'drop', id, L, false)`로 R16을 판정한다. 방어되지 않으면 `L_new = max(안전 구간, 0, L − 하락량)`이다. 안전 구간 적용 후에도 실제 하락이 남으면 B08로 방어한다. S04 → R16 → B08 중 첫 방어만 발동하고 R19 대체 하락에는 관여하지 않는다.
      - 파괴는 `_relic_protect(p_user, 'break', id, L, L = 99)`로 슬롯 순서상 첫 유효 보호를 고른다. `full`은 단계 유지, `replace_drop`은 `max(0, L − drop_level)`이다. R19 장비별 제한은 `used_effects`로 판정한다. 보호가 없으면 실제 파괴다.
  12. `_synergy_apply(p_user, 'resolve', context_json)`에 시작 상태와 판정 결과를 넘긴다. 실제 파괴 시 `_equipment_initial_level(p_user)`도 넘긴다. S04 방어, S03 미소모, S06 콤보, S05 계승 단계를 계산한다. 방어 원천을 구분한다. S04·R16·B08 방어 시 `drop_prevented = true`로 단계와 콤보를 유지한다.
  13. 콤보는 대성공 +2, 성공 +1, 완전 보호·하락 방어 시 유지, 일반 실패 시 S06이 있으면 `floor(combo_before × 0.5)`, 나머지 실패·실제 하락·파괴는 0이다.
  14. 대성공이고 지불 비용 > 0이면 `_currency_earn(p_user, 'gold', round(지불 비용 × 0.3), 'great_success_refund')`(§7.6). 무료면 0(ENH-EX-18).
  15. `_buff_consume`으로 이번 입력에 고정된 효과만 정산한다. B06은 SB04 포함 실제 대성공, B08은 직접 방어한 경우만 1회 차감한다. 마지막 횟수도 이번에 적용하고 장비를 반영한다.
      - 실제 파괴: 기존 파괴 버프를 모두 지우고 장비 삭제 → 기본 또는 S05 계승 장비 생성 → `_buff_generate` 순으로 처리한다. 파괴 직전 단계가 최초 지급 단계보다 높을 때만 추첨한다. 추첨 전체를 도감에 일괄 등록하고 레벨 기록·완성·성장을 계산한 뒤 이번 버프 지급량을 확정한다. 신규 장비 ID로 B04·B07을 귀속한다. 방어·대체는 재지급하지 않는다.
      - 그 외에는 `_equipment_apply_enhance(p_user, id, L, L_new, 보호 유물 ID 또는 null)`로 단계와 기록을 반영한다. B07 목표 이상 도달 시 성공 종류와 무관하게 종료하고 초과 상승을 유지한다. 상승 결과로 `_codex_register_equipment`와 `_codex_finalize`를 실행해 자동 처리 전에 영구 등록·보상을 확정한다.
      - `_synergy_apply(p_user, 'commit', context_json)`에 새 장비 ID와 판정 내역을 넘겨 대기 효과를 소비·지급한다. 계승 시 SB04는 새 장비에 귀속한다.
      - 이어서 `_relic_after_action(p_user, 'enhance', payload)`에 `is_final`, `result`, `is_real_break`, `equipment_id`, `protection`, `drop_prevented`, `preserve_protection`, `free_source`, `paid_gold`(환급 전 실제 지불액)를 전달한다. 유물 소모·성장·충전과 소진 유물 제거를 마친 뒤 활성 시너지를 다시 계산한다.
  16. `_run_record_enhance`로 자동 판매 전에 회차 최고 단계와 콤보를 기록한다. 실제 파괴는 파괴 직전 단계, 그 외는 `L_new`를 쓴다. +100이면 17단계를 건너뛴다.
  17. 실제 파괴가 아니면 다음 순서로 처리한다.
      - `L_new = 99`이면 신규 도달과 최종 강화 파괴 방어 모두 `paused_equipment_id = id`를 기록하고 자동 보관·판매를 건너뛴다(I-10).
      - 99강 미만에서는 `target_enabled`, `L < target_level ≤ L_new`, `_equipment_is_profitable(p_user, id)`가 모두 참일 때만 아래 두 분기 중 하나를 실행한다.
      - `_storage_first_empty_slot(p_user)`이 슬롯을 반환하면 `_storage_store_active(p_user, 슬롯)`로 보관·신규 지급·콤보 초기화를 처리한다.
      - 빈 슬롯이 없으면 `_sell_core(p_user, 'auto', [id])`. 판매가 신규 장비 생성과 콤보 초기화까지 한다(ADR-003).
  18. `attempt_count + 1`, 무료면 `free_attempt_count + 1`, `consecutive_failure_count` 갱신.
  19. `_flow_evaluate`로 진행 여부를 확인하고 +100 또는 회생 불가 시 `_run_finish`가 한 번만 마감한다. 진행 중에만 `_buff_snapshot`과 `_enhance_preview`로 다음 시도 정보를 만든다.
  20. 응답을 `processed_requests`에 저장하고 돌려준다.

#### 공개 RPC `update_target_level`

목표 활성 시 1~99 범위를 검사한다. 목표 변경 자체는 자동 보관을 실행하거나 +99 입력 정지를 해제하지 않는다. 최종 강화의 정지 해제와 판정은 분리할 수 없다.

#### 두 강화 RPC의 응답 (§0-3.3)

| 위치 | 필드 | 설명 |
| --- | --- | --- |
| `result` | `result_type`, `rolled_delta`, `applied_delta` | 판정 결과와 변동량(제한 전·후) |
| `result` | `initial_result`, `final_result`, `level_before`, `level_after`, `equipment_id` | 최초 판정과 방어 후 결과를 구분한다. |
| `result` | `actual_cost`, `refund_gold`, `is_free`, `free_source` | 유료 대성공의 비용과 반환액을 분리한다. |
| `result` | `previous_combo`, `new_combo` | |
| `result` | `protection` | `type`(`full`/`replace_drop`/`drop_nullify`/null), `relic_id`, `slot_index`, `drop_level`. S04·B08은 `drop_nullify`와 null 유물 ID를 반환하고 방어 원천을 별도 `source_id`로 구분한다 |
| `result` | `is_destroyed`, `new_equipment_id` | |
| `result` | `evolution` | `is_evolution`, `first_reached_indices[]`, `is_grade_changed` |
| `result` | `special` | `boundaries[]`(이번에 처음 도전·통과한 10단위), `is_pre_strike`(시도 전 연출 여부) |
| `result` | `auto_action` | `stored`(슬롯) / `sold`(`_sell_core`의 `result`) / `paused` / null |
| `result` | `is_cleared` | |
| `result` | `relic_events[]`, `synergy_events[]` | 발동한 유물·시너지(연출용) |
| `state_changes` | `currency`, `active_equipment`, `storage`, `relics`, `synergy`, `pending_effects`, `shop`, `run` | 바뀐 것만 |
| `state_changes` | `buffs` | 소모·종료·지급·자동 처리 후 활성 효과 |
| `result` | `buff_events[]` | 이번 행동의 획득·발동·소모·종료 내역 |
| `state_changes` | `enhance` | `combo`, 카운터, 목표, `paused_equipment_id`, `preview` |

#### 내부 판정 사유와 공개 오류

| 코드 | 조건 |
| --- | --- |
| `INVALID_GAME_STATE` | 종료된 회차 또는 최종 강화 조건 불일치 |
| `NO_ACTIVE_EQUIPMENT` | 활성 장비 없음(ENH-EX-01) |
| `SESSION_REPLACED`, `INVALID_EQUIPMENT`, `INVALID_REQUEST` | 이전 세션, 장비 불일치, 잘못된 B02 표본을 각각 구분한다. |
| `MAX_LEVEL_REACHED` | 100강(ENH-EX-43) |
| `ENHANCE_PAUSED` | 99강에서 멈춘 장비(C10) |
| `INSUFFICIENT_GOLD` | 무료가 아니고 골드 부족(ENH-EX-04) |
| `INVALID_TARGET_LEVEL` | 목표 1~99 밖 |
| `ENHANCE_COOLDOWN` | 서버가 허용한 최소 입력 간격 미충족 |

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §17.1 판정 직후 | 일반·최종별 한 거래에 비용·효과·도감·영구 보상·종료 기록을 포함한다. |
| §4.1 "하나의 강화 처리 단위로 확정" | 파괴, 반환, 자동 보관·판매, 신규 장비, 유물·시너지 변경을 같은 트랜잭션에서 처리 |
| §17.2 강화 도중 종료 | `load_game`으로 확정 상태를 복원하고 일반 연출은 생략한다. 미확정 요청 재시도는 동일 ID를 사용한다. |
| §17.3 무결성(중복 차감·재추첨 방지) | `processed_requests` 멱등성 + 행 잠금. 클라이언트가 결과를 고를 수 없다(I-02) |
| 목표와 +99 정지 | `update_target_level`로 목표를 저장하며 +99 정지는 `enhance_final`에서 검증한다. |
| §4.3 입력·타격 | 응답 대기 중 준비, 응답 후 0.08초에 타격한다. 최소 간격 200ms는 입력 접수부터 잰다. |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `EnhanceInputView` | `InputSystem_Actions`의 Enhance 액션(좌클릭, Space, `press`만) 수신. UI 위 포인터면 무시(§3.2). 같은 프레임 중복 입력 1회 처리 |
| UI | `HammerView` | 응답 대기 중 들어 올림 반복, 응답 후 타격(0.08초), 반동·복귀(§4.3, I-03) |
| UI | `EnhanceResultEffectView` | 결과별 파티클·흔들림·사운드(§15.4~15.6), 콤보 단계 연출(§8.5), 보호 발동 연출 |
| UI | `SpecialEnhanceEffectView` | 10강 특수 연출(§10.3). 시도 전이면 타격 전에, 건너뛴 구간이면 결과 공개 시 |
| UI | `EnhanceInfoView` | 단계, 비용, 성공·대성공·파괴 확률, 콤보, 목표(§15.1) |
| UI | `ProbabilityDetailPopup` | 6개 결과 최종 확률과 단계별 보정 내역(§15.2) |
| UI | `TargetLevelPanel` | 보관함 창 안에서 목표 설정·해제, 자동 판매 가능성 안내(§12.6). 현재 목표는 보관함 바에도 표시한다. |
| UI | `FinalEnhancePanel` | 99강 입력 중단 안내와 "최종 강화 도전" 1.5초 홀드 버튼(§12.5) |
| UI | `GoldShortageFeedbackView` | 안내 문구, 골드 UI 흔들림, 판매 버튼·보관함 강조(§15.3) |
| UseCase | `EnhanceUseCase` | 게이트 검사 → 상태 `Requesting` → RPC → 응답 `state_changes`를 각 Manager에 반영 → 연출 계획 반환 |
| UseCase | `SetEnhanceTargetUseCase` | 목표 검증과 RPC |
| UseCase | `FinalEnhanceUseCase` | 홀드 완료 후 최종 시도 ID를 고정하고 최종 강화만 요청한다. |
| UseCase | `GetEnhanceDisplayUseCase` | 메인 화면·상세 화면 표시 값 제공 |
| Manager | `EnhanceManager` | 기획 DTO 보관, `EnhanceStateDto`·미리보기 보관, `EnhanceStateMachine` 보유, `EnhanceRepository` 호출 |
| Domain | 2.2의 클래스와 DTO | `EnhanceConfigDto`, `EnhanceProbabilityDto`, `EnhanceCostDto`, `EnhanceLevelDeltaDto`, `EnhanceComboTierDto`, `EnhanceStateDto`, `EnhancePreviewDto`, `EnhanceResponseDto`, `EnhanceResultDto` |
| Repository | `EnhanceRepository` | `enhance_equipment`, `enhance_final`, `update_target_level` 호출 및 응답 역직렬화 |

- 입력 흐름: `EnhanceInputView` → `EnhanceUseCase.TryEnhance()`. 게이트 실패 중 골드 부족이면 RPC 없이 `GoldShortageFeedbackView`(ENH-TC-31). 나머지 실패는 무시.
- 응답 반영: `EnhanceUseCase`가 `state_changes`를 `CurrencyManager`, `EquipmentManager`, `StorageManager`, `RelicManager`, `SynergyManager`, `ShopManager`, `BuffManager`에 넘긴다. 자동 판매 결과는 `SellManager`로 `SaleSummary`를 만들어 판매 연출을 요청한다(ADR-003 2.7). B02는 일반 결과 연출 중 흐르고 모든 서버 응답 대기·특별 연출 중 멈춘다. 중첩 정지는 마지막 사유 해제 후 재개한다.
- 클리어 응답이면 상태를 `Cleared`로 두고 장비 UI의 최종 진화 연출(ADR-002)을 요청한다. 엔딩 이후 결과 화면은 게임 진행 기능(ADR-011)이 표시한다.
- 입력 잠금: `Requesting`, `Animating`, `SpecialAnimating` 동안 강화·판매·보관·교체·유물·상점 입력을 막는다. `Cooldown`은 강화만 막는다(§4.5, ENH-EX-08~11).
- 골드 부족은 회생 안내, 버전·장비 불일치는 상태 재조회, 세션 교체는 로그아웃으로 처리한다. 일시 오류에만 I-07을 적용한다.
- 참조 방향: `UI/Enhance` → `Enhance` UseCase → `EnhanceManager`와 다른 기능 Manager → Domain. `EnhanceRepository`는 `EnhanceManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §1.3 즉시성, §4.3 | 입력 즉시 판정 | 서버 응답 후 타격한다. 다음 입력의 200ms는 접수부터 잰다. | SYS-12 I-05 |
| §5.2 | `Clamp(L + ΔL, 0, 100)` | 일반 강화는 `Clamp(…, 0, 99)`. 100은 99강 최종 강화 성공으로만 | I-09, 유물 §12.7 |
| §5.10 | +97 대성공 +5 → +100, +98 대성공 +2 → +100 | 둘 다 +99 | I-09 |
| §11.1 | "대성공을 통한 최종 강화 우회: 가능" | 불가능 | I-09 |
| §11.5 | 대성공으로 100 이상이면 즉시 클리어(표 전체) | 대성공은 +99에서 멈추고 최종 강화 대기. +99 일반 성공만 클리어 | I-09 |
| §11.7 끝 | 대성공 우회 시에도 같은 시네마틱 | 해당 없음 | I-09 |
| §12.4 끝 행, ENH-EX-38, ENH-TC-76 | 목표 단계와 100강 동시 달성 시 엔딩 우선 | 일반 강화로는 일어나지 않는다. 처리 순서(클리어 → 목표)는 유지 | I-09 |
| §13.5 끝 행 | +98 → +100 대성공 초심 해금 | +98 대성공은 +99 | I-09 |
| ENH-TC-18, ENH-TC-81 | 강화 결과 100 초과 시 클리어, 대성공으로 100강 달성 | 99 제한, 최종 강화 대기 | I-09 |
| §12.1 표(+95·+98 목표), §12.5 끝 문단, ENH-EX-40, ENH-TC-75 | 99강 미만 목표를 대성공으로 넘겨 99강이면 자동 보관 | 99강에 도달하면 자동 보관·판매 없이 입력 중단 | I-10 |
| §12.3 흐름 "빈 슬롯 없음 → 99강이면 중단" | 99강 분기가 빈 슬롯 검사 뒤 | 99강 검사를 빈 슬롯 검사보다 먼저 | I-10 |
| §6.9 | 확정 성공 상한 | 일반 확정 성공 95%, B05만 대성공 포함 100%. SB04 우선 | 확정본 §2 |
| §6.5, §6.11, §15.2 | 도감·버프 보정 | 버프 보정을 적용하고 상세 화면에 표시한다. 도감 직접 강화 확률 보정은 제공하지 않는다 | ADR-009·010 |
| §5.1, §5.8, §9.4 | 파괴 보상 | 실제 파괴와 지급 자격 확인 후 중복 없이 지급 | ADR-009 §2.5 |
| §4.1 V·X, §16 | 진행 가능 여부 검사 | 자동 처리까지 끝난 뒤 서버에서 한 번 판정한다. | ADR-011 |
| §13.4, §4.2 14단계 | 강화로 도감 등록 | 외형 이력과 별개로 직접 통과한 장비를 영구 등록한다 | ADR-010 |
| §17.2, §17.3 끝 | WebGL 저장 | Supabase RPC 트랜잭션만 사용 | §0-3.6 |
| §20.1 | `baseInitialLevel`, `maxInitialLevel`, `evolutionInterval` | `equipment_config`에 둔다 | 장비 생성 소유 |
| §20.6 | `currentState`, `remainingCooldown` 저장 | 클라이언트 메모리에만 둔다 | 연출 상태는 서버가 알 필요 없음 |
| §20.6 | `isTargetPaused` bool | `paused_equipment_id` | 활성 장비가 바뀌면 초기화한다 |
| §20.9 | `EnhancementState` 9개 | `Resolving`, `ProcessingEquipment` → `Requesting`, `GameOver` 제외 | 판정·장비 처리가 서버로 이동, I-06 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 100강 도달 | 99강 최종 강화 성공으로만. 일반 강화(대성공 포함)는 최대 99 | I-09 |
| 99강 도달·재장착·최종 파괴 방어 | 자동 보관·판매 없이 `paused_equipment_id` 설정, 도전 홀드 완료 후 최종 요청에서만 판정 | I-10 |
| 파괴·대성공 확률 증가 | 파괴는 일반 성공에서, 대성공은 일반 실패·미끄러짐·대실패에서 비례 차감한다(§2.5의 4~5단계) | I-14 |
| 성공 계열 상한 초과분 | 실패로 이전(§6.8, §22.2 제안 채택) | I-13 |
| 확정 성공 | 일반 95%, B05는 대성공 포함 100%. SB04가 B05보다 우선 | 확정본 §2 |
| 성공 계열 40% 하한 | 실패·미끄러짐·대실패에서 비례 차감(모자라면 파괴) | 인터뷰 |
| S01 98% 상한 | `_enhance_probabilities`의 `p_success_cap`. 95% 초과분은 실패·미끄러짐·대실패·파괴에서 비례 차감해 남은 2%를 네 결과가 나눈다. 최종 강화는 95% 유지(시너지 §11.2) | 인터뷰 |
| 최종 강화 확정 성공 | 성공 95%, 파괴 5% | I-13, §22.2 |
| 0~98강 확률표, M(L) | 2.3 기준점 보간 임시값, M = 1, `is_placeholder = true` | I-05 |
| 확률·변동량·보호 판정 | 서버 `random()`만 사용 | I-02 |
| 반올림 | 비용·반환 numeric `round()`(0.5 올림) | §0-3.2 |
| 강화 연출 | 준비 중 요청하고 접수 후 200ms와 응답·연출 종료를 모두 기다린다. | SYS-12 I-05 |
| 네트워크 실패 | 일시 오류만 같은 요청 ID로 최대 3회 재시도 후 수동 복구 | I-07 |
| 게임 오버 | SYS-11에서 판정 확정. 도감 연동은 ADR-010 적용 | I-06, ADR-010 |

## 3. 결과

- 장점
  - 확률·변동량·보호 판정을 조작하거나 강제 종료로 재추첨할 수 없다(§17.3). 강화 1회의 모든 변경이 한 트랜잭션이다.
  - 표시 확률과 판정 확률이 같은 SQL 함수에서 나온다(ENH-TC-30). C# 확률 계산이 없다.
  - 확률표·비용표는 테이블 값만 바꾸면 된다.
- 단점
  - 응답이 200ms보다 늦거나 연출이 길면 다음 입력이 지연된다. 대기 중 입력은 예약하지 않는다.
  - 일반·최종 강화가 재화·장비·보관함·판매·유물·시너지·Core 내부 함수에 모두 의존한다. 구현 순서상 마지막이다(§0-3.9).
  - 유물 20종·시너지 6종의 강화 효과가 `_relic_modifiers`·`_synergy_apply` 키 계약에 묶인다. 키를 바꾸면 세 기능을 같이 고쳐야 한다.
- 위험
  - 응답이 느리면 망치 들어 올림이 길어져 게임필이 떨어진다. WebGL 첫 검증(§0-3.8)에서 왕복 시간을 측정한다.
  - `enhance_costs.cumulative_cost`와 판매 `sell_price_table.base_cumulative_cost`가 같은 M(L)을 써야 한다. 밸런스 변경 체크리스트에 넣는다.
  - 2.3 확률 임시값은 추정치다. 목표 플레이 타임(§3.1 10~20분)은 확정값이 나온 뒤 시뮬레이션으로 확인한다(§22.3).

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 0~98강 확률표, M(L) 확정값 | `enhance_probabilities`, `enhance_costs` 값 교체, `is_placeholder = false`. 판매 규칙 재계산 | 경제·밸런스 기획서 |
| 게임 오버 연동 | 회생 불가 시 종료 통계 1회 검증 | 게임 진행 (SYS-11) |
| 특수 강화·콤보·최종 시네마틱 연출 시간 | `special_effect_duration`, `enhance_combo_tiers` 확정 | 게임필 기획서 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 직접 강화의 최종 상승 단계가 확정되면 자동 보관·판매 전에 `max(강화 직전 단계, initial_level) < 등록 기준 단계 ≤ 최종 단계`를 만족하는 장비를 일괄 등록한다. 강화 확률에 별도 도감 보정은 없다.
- 강화 RPC에 파괴 버프 일괄 등록·성장 반영과 도감 저장을 통합한다. +100 성공은 등록·보상 저장 → 성공 연출 → 통합 도감 완성 → 엔딩 순서다. +13→+26 다중 등록과 최초 +40 장비의 +38→+46에서 +45만 등록을 검증한다.

## LOG-01 분석 연동

일반·최종 시도를 `enhancement_logs`에서 구분한다. 입력 간격·실제 지연은 요청 ID로 연결한다. `destruction_logs`는 실제 파괴마다 새로 시작하며 방어는 파괴 수에서 제외한다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## 구현 계약 (확률과 비용)

SQL은 `supabase/migrations/20261222190000_enhance_probability.sql`에 있다. 모두 내부 함수이고 난수·차감·저장이 없다. §2.5의 함수 모양을 아래처럼 구체화했다.

| 함수 | 역할 |
| --- | --- |
| `_enhance_plan(p_user, p_is_timed_active)` | 강화 한 번의 입력(유물, `pre_roll`, 버프, 확률, 비용, 무료 원천)을 모두 정한다. §2.5의 5~7·9단계다. 강화 RPC와 미리보기가 같이 쓴다. |
| `_enhance_preview(p_user)` | `_enhance_plan`에서 화면에 필요한 값만 뽑는다. 활성 장비가 없거나 회차가 끝났으면 null이다. |
| `_enhance_probabilities(p_base, p_config, p_relic, p_synergy, p_buffs)` | `final`, `steps`, `used_buff_ids`를 돌려준다. 회차 버전의 규칙은 호출자가 읽어 넘긴다. S01 상한은 `p_synergy`의 `max_success_rate_override`를 쓴다. |
| `_buff_modifiers(p_user, p_is_final, p_is_timed_active)` | 쓸 수 있는 버프를 `{"B01": {"instance_id", "value"}}`로 돌려준다. B06·B07·B08의 값도 여기에 있다. |

- 강화 RPC는 저장을 잠근 뒤 `_enhance_plan`을 한 번만 부른다. `is_affordable`이 false면 `INSUFFICIENT_GOLD`로 거절하고, `actual_cost`가 양수일 때만 결제한다.
- `used_buff_ids`에는 확률에 쓴 B01·B03·B05만 있다. B06과 B08은 판정 결과에 따라 RPC가 더해 `_buff_consume`에 넘긴다.
- `steps`의 단계는 `base`, `relic`, `synergy`, `buff`이고 마지막 단계가 최종 확률과 같다. 별도의 `final` 단계는 두지 않는다.
- 미리보기에는 §2.5의 필드에 `equipment_id`, `level`, `is_final`, `is_affordable`, `without_timed`(B02 제외 확률. B02가 없으면 null)를 더한다. `cost`는 무료여도 원래 비용이다.
- 성공 증가분은 상한까지 실제로 적용할 만큼만 실패 계열에서 뺀다(원문 §6.7). S01이 있을 때 95%를 넘는 몫은 파괴까지 포함해 비례해서 뺀다.
- T01 최초 무료 성공은 `20261223130000_first_enhance.sql`이 `_enhance_plan`에 더했다. `free_source`는 `T01`이고, 네 단계의 확률이 모두 일반 성공 100%다. `cost`는 원래 비용이다.

## 구현 계약 (강화 거래)

SQL은 `20261222202000_buff_enhance_link.sql`, `20261222202100_enhance_transactions.sql`, `20261222202200_sell_codex.sql`에 있다. 시험은 [verify.sql](./verify.sql)이고, 실행 여부는 [작업 목록](./tasks.md)에 적는다.

| RPC | payload |
| --- | --- |
| `enhance_equipment` | `equipment_id`, `buff_timer`, `play_time` |
| `enhance_final` | `equipment_id`, `attempt_id`, `buff_timer`, `play_time` |
| `update_target_level` | `target_level`, `is_enabled`. 끌 때만 `target_level`에 null을 쓸 수 있다. |

- `buff_timer`는 `{"instance_id", "elapsed_ms"}`이고 B02가 없으면 null이다.
- `play_time`은 입력을 접수한 순간의 플레이 시간 누계다. 이 강화로 게임 오버가 되면 그 시간으로 마감한다. 최종 강화가 성공하면 같은 거래에서 클리어를 마감하고 `result.run_result`를 더한다. [게임 진행 ADR](../game-flow/adr.md)의 "종료와 결과 확인"을 따른다.
- `result_type`은 `initial_result`와 `final_result`로 나눴다. `final_result`는 방어하면 `protected`, R19가 하락으로 바꾸면 `replaced_drop`이다.
- 실제 파괴의 `level_after`는 파괴 직전 단계다. 새 장비는 `new_equipment_id`와 `state_changes`로 확인한다.
- `relic_events`와 `synergy_events`는 `relic_changes{changed, removed, events}`와 `synergy_changes{consumed, granted}`로 보낸다.
- `auto_action.type`은 `stored`, `sold`, `paused`다. `sold`에는 `_sell_core`의 결과가 `sale`로 들어 있다.
- `_enhance_state(p_user)`가 `state_changes.enhance` 전체를 만든다. 다른 기능은 일부 값만 보내도 된다. 화면은 받은 값만 덮어쓴다.
- 서버의 `ENHANCE_COOLDOWN`은 최근 0.5초 안의 성공이 5회 이상일 때만 낸다(평균 0.1초). 앞 요청이 늦게 도착하면 한 번의 간격은 0.1초보다도 짧아져, 직전 성공 하나만 보면 정상 입력을 드물게 막는다(PR #40).
- 회생 판정, 회차 마감, 최초 무료 성공(T01)은 게임 진행 ADR을 따른다. 일반 강화의 `result.is_tutorial_adjusted`는 T01이면 true이고, 확률 검증에서 제외할 때 쓴다.

## 구현 계약 (강화 화면)

- `EnhanceManager`는 `GameRequestManager.StateChangesReceived`로 모든 성공 응답의 `enhance`를 받는다. 강화 응답만 연출 순서에 맞춰 직접 반영한다. `load_game`은 `ApplyStateChanges`를 직접 부른다.
- 강화와 판매 응답은 `RunStateManager`가 재화·장비·유물·시너지·버프·상점에 나눠 반영한다.
- 일반 결과는 응답 즉시 반영하고 연출이 다음 입력과 겹쳐도 된다. 10단위, 외형 진화, 파괴, 자동 보관·판매, 클리어는 연출이 끝날 때까지 `RequestStatusManager.LockInput`으로 모든 입력과 B02를 멈춘다. 이때 상태는 타격 순간에 반영한다.
- 목표를 지나 자동 보관·판매된 장비의 외형 진화 연출은 생략한다. 연출할 때 모루 위에는 이미 새 장비가 있다.
- 무료 원천은 표시용 문자열로만 쓰므로 §2.2의 `FreeEnhanceSource` 열거형은 만들지 않았다. 골드 부족 안내는 재화의 `CurrencyNoticeView`와 판매 버튼 강조를 쓰고 `GoldShortageFeedbackView`는 만들지 않았다.
- `HammerView`는 `ForgeStageView.Strike`를 부른다. 결과는 응답 후 0.08초에 공개하지만 망치가 모루에 닿는 시점은 프리팹에서 0.14초로 고정돼 있다. 응답을 기다리는 동안 망치를 들어 올리는 연출도 프리팹에 없다.

## 게임필 연동 · 타격과 콤보

신규 버전의 `enhance_combo_tiers`는 0행과 여섯 표시 구간을 사용한다. ComboTier.Get의 빈 집합과 기존 0~4 범위 가정을 검사한다. 강화 응답 하나로 전면 효과를 한 번 선택하고 모든 실제 발동 슬롯을 전달한다. 기존 특별 강화 선행과 결과 공개 순서를 유지한다. 8종 표시는 클라이언트 분기이며 서버 판정을 추가하지 않는다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
