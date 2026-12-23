# ADR-008. 상점 시스템

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

- 상태: SYS-12와 분석 명세 반영. 구현 및 검증 상태는 [작업 목록](./tasks.md)에서 관리한다.
- 개정일: 2026-12-22
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-08 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 상점(신들의 제단)은 에테르로 유물을 사는 유일한 경로다. 상품 3개, 잠금 1개, 무료 횟수 우선·없으면 수동 새로고침 1 에테르, 에테르 지급 대상 판매 시 자동 갱신이 핵심 규칙이다(§2.1).
- 상품 생성은 확률 추첨이다(§5, §6). §0은 모든 난수를 서버가 굴리도록 정했다(I-02, §0-3.2).
- 구매는 에테르, 유물 슬롯, 시너지 기록, 상점 슬롯을 한 번에 바꾼다. 교체 구매는 반환 에테르까지 한 거래로 처리해야 한다(§10.7, §19.5).
- 등급별 등장 확률은 유물 기획서 §4.3(초기안)과 상점 기획서 §5.2(확정안)가 다르다. 인터뷰에서 상점 §5.2를 쓰기로 했다(I-11).
- 회생 판정은 SYS-11의 실제 구매·갱신 조건을 따른다. 교체 전 환급액을 갱신 비용으로 미리 쓸 수 없다.

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 상품 3개 생성, 진행도별 등급 확률(§5.2), 보유·중복 제외, 등급 소진 시 재분배(§6), 직전 목록 반복 방지(§5.6), 최초 일반 유물 보장 2종(§5.4) |
| 구현 | 자동 갱신(판매 RPC 안에서 호출, §7), NEW 표시(§7.4), 수동 새로고침(§8), 잠금 1개(§9) |
| 구현 | 정상 구매, 교체 구매(반환 에테르 포함, §10), 구매 완료 상태(§10.8), 시너지 완성 가능 표시와 교체 전후 비교(§12) |
| 구현 | 상점 팝업, 메인 화면 축소 상품, 툴팁, 확률 정보, 구매 버튼 상태(§14), 새로고침·전설·구매·잠금 연출(§15), 연출 중 입력 차단(§15.12) |
| 구현 | 회차 통계(새로고침 횟수, 구매 횟수, 소비 에테르, §17.3) |
| 연동 | 회생 경로 판단과 마지막 기회 소진 경고를 ADR-011에 연결한다. |
| 제외 | 클라이언트 쪽 상품 생성·구매 확정, 로컬 저장 → §0-3.2, §0-3.6으로 대체 |

### 2.2 도메인 모델

열거형 (`Shop/4.Domain/`)

```cs
public enum RelicGrade { Common, Rare, Legendary }
public enum ShopPurchaseState { Available, ReplaceAvailable, InsufficientEther, Purchased, Unavailable }
public enum ShopRefreshType { Initial, Auto, Manual }
public enum ShopState { Closed, Idle, Requesting, Animating }
```

- `RelicGrade`는 유물 Domain에 이미 있으면 그것을 쓴다(유물 ADR). 여기서는 중복 정의하지 않는다.

Domain 클래스 (순수 C#, 표시와 버튼 활성화 판단용, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `ShopSlot` | 슬롯 번호, 유물 ID, 구매 완료, 잠금 여부(§17.2). 가격·등급·효과는 유물 기획 데이터에서 조회 |
| `ShopPurchaseStateJudge` | §18.5 판정. 구매 완료 → 보유 중 → 빈 슬롯과 에테르 충분 → 반환 포함 교체 가능 → 부족 순서 |
| `ReplacePurchaseCalculator` | 교체 대상별 반환량(유물 Domain 계산 사용), 구매 가능 여부, 최종 에테르 `min(999, 현재 + 반환 - 가격)`(§10.6) |
| `ShopGradeWeightCalculator` | 최고 기록 구간의 확률 조회와 등장 가능 등급 재분배(§6.2). 확률 정보 팝업에 "다음 갱신 첫 신규 슬롯" 기준 값 표시(§14.12) |
| `ShopLockRule` | 잠금 토글 결과 미리 계산. 구매 완료 슬롯은 잠금 불가, 다른 슬롯 잠그면 기존 잠금 해제(§9.2) |
| `ShopRefreshSummary` | 서버 결과를 연출용 값(교체된 슬롯, 신규 전설 수, 전설 3개 여부)으로 묶음 |

### 2.3 기획 데이터

`balance_rules`의 `shop` 규칙을 회차 버전으로 읽는다. 아래의 키·타입은 `rule_data` 및 DTO 검증 기준이다.

`shop_config` (1행) → `ShopConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int 키 | 1 | |
| `slot_count` | int | 3 | |
| `max_locked_count` | int | 1 | |
| `refresh_cost` | int | 1 | 에테르 |
| `guarantee_common_at_start` | boolean | true | §5.4 |
| `guarantee_common_on_first_ether` | boolean | true | §5.4 |
| `max_reroll_attempts` | int | 20 | 재추첨 상한 제안값(2.9) |
| `is_placeholder` | boolean | true | 재추첨 횟수 검증 전 |
| `refresh_duration` | numeric | 0.3 | 클라이언트 전용 (§15.4) |
| `legendary_refresh_duration` | numeric | 0.7 | 클라이언트 전용 |
| `triple_legendary_duration` | numeric | 1.0 | 클라이언트 전용 |

- §17.1의 `MinimumRescueAether`(2)는 넣지 않는다. 긴급 구제를 구현할 때 추가한다(4장).

`shop_probability_table` (6행) → `ShopProbabilityDto`

| `min_level` | `max_level` | `common_weight` | `rare_weight` | `legendary_weight` |
| --- | --- | --- | --- | --- |
| 0 | 14 | 70 | 25 | 5 |
| 15 | 29 | 65 | 28 | 7 |
| 30 | 49 | 55 | 35 | 10 |
| 50 | 74 | 45 | 40 | 15 |
| 75 | 98 | 35 | 40 | 25 |
| 99 | 99 | 30 | 40 | 30 |

- 상점 기획서 §5.2 값이다(I-11). 유물 기획서 §4.3 표는 쓰지 않는다.
- 기준 단계는 `game_saves.highest_level`(Core, 회차 최고 강화 기록)이다. 활성 장비가 하락·파괴돼도 내려가지 않는다(§5.2).
- 유물 이름·등급·가격·효과는 유물 기능의 기획 테이블을 쓴다. 상점 테이블에 다시 정의하지 않는다(§4.2). R19 하데스의 계약서는 전설이지만 가격 10이다.

### 2.4 유저 데이터

`game_saves.shop_state`를 한 거래에서 갱신한다.

| 상태 | 검증 기준 |
| --- | --- |
| `products` | 슬롯 0~2에 유물 ID, 구매 완료와 잠금 여부를 저장한다. 미구매 상품만 최대 1개 잠글 수 있다. |
| `has_new` | 자동 갱신 후 표시한다. 확인할 때 갱신 세대를 대조해 새 알림을 지우지 않는다. |
| `free_refresh_remaining`, `free_refresh_granted_max` | 잔여 횟수와 이번 회차에 지급한 최대치 0~2를 분리한다. |
| `refresh_count`, `purchase_count`, `spent_ether` | 수동 갱신·구매 횟수와 실제 소비량 |
| 상품 버전 | 회차 내 `shop_version`은 최초 1, 재생성마다 1 증가한다. 구매·잠금도 같은 버전을 검사하고 동시 변경은 공통 `save_version`으로 거절한다. |

확률 구간은 `game_saves.highest_level`로, 최초 판매 에테르는 회차별 실수령 통계로 판단한다. 이어하기에서는 상품을 다시 뽑지 않는다.
- `start_game`이 `_shop_generate(p_user, 'initial', shop_config.guarantee_common_at_start)`를 호출하면 회차 통계를 0으로 초기화한다(§19.4, I-08). 상점 전용 영구 통계는 두지 않는다.

다른 기능의 데이터

| 바뀌는 데이터 | 소유 기능 | 쓰는 내부 함수 |
| --- | --- | --- |
| 에테르, 재화 통계 | 재화 | `_currency_spend`, `_currency_earn` |
| 유물 장착·제거, 반환량 | 유물 | `_relic_equip`, `_relic_remove`, `_relic_refund_amount` |
| 시너지 발견·완성 기록 | 유물 시너지 | `_synergy_active`, `_synergy_record` |
| 회차 최고 강화 기록 | Core | `game_saves.highest_level` 읽기만 |

### 2.5 서버 RPC / 내부 함수

#### 내부 함수 `_shop_generate`

```sql
_shop_generate(p_user uuid, p_refresh_type text, p_guarantee_common boolean) returns jsonb
```

- 호출처: `start_game`(`initial`), `_shop_auto_refresh`(`auto`), `refresh_shop`(`manual`).
- `initial`은 새 회차의 상품·통계·잠금·NEW를 초기화하고 영구 성장에 따른 무료 횟수를 설정한다. 일반 상품 보장은 회차의 상점 규칙을 따른다.
- 처리 순서 (§5.1, §6.4)
  1. 잠금 슬롯은 그대로 둔다. 나머지 슬롯(구매 완료 포함)을 다시 채울 대상으로 정한다(§7.3).
  2. 후보 = 유물 기획 테이블 전체 − 현재 장착 유물(`game_saves.relic_state`) − 잠금 상품. 소멸·제거된 유물은 후보에 들어간다.
  3. `game_saves.highest_level`로 `shop_probability_table` 구간을 고른 뒤 `_codex_growth`의 희귀·전설 보너스를 더하고 일반에서 같은 합을 뺀다.
  4. 빈 슬롯마다: 후보가 남은 등급만 모아 `P'_g = P_g / Σ P_k`로 재분배(§6.2) → 서버 `random()`으로 등급 선정 → 그 등급 후보에서 하나 선정 → 후보에서 제거.
  5. 일반 보장: `p_guarantee_common`이 true이고 결과(잠금 상품 포함)에 일반 유물이 없으면, 새로 뽑은 슬롯 하나를 무작위로 골라 남은 일반 후보 중 하나로 바꾼다. 일반 후보가 없으면 건너뛴다(§5.4).
  6. 반복 방지: 잠금 슬롯을 뺀 새 유물 집합이 직전 목록의 같은 슬롯 집합(구매 완료 포함)과 같으면 1~5를 다시 한다. 순서만 다른 것도 같다고 본다. 후보 수가 다시 채울 슬롯 수와 같아 다른 조합이 없으면 재추첨하지 않는다. 재추첨은 `max_reroll_attempts`번까지 하고, 넘으면 마지막 결과를 쓴다(§5.6).
  7. 슬롯과 최종 목록 유물의 발견 기록을 같은 거래에서 저장한다. 새로 채운 슬롯은 `is_purchased = false`, `is_locked = false`.
- 후보가 다시 채울 슬롯 수보다 적으면 `SHOP_GENERATION_FAILED` 예외를 올린다. 현재 데이터(20종, 장착 최대 5 + 잠금 1)에서는 후보가 14개 이상이라 생기지 않는다.
- 반환: `slots[]`(`slot_index`, `relic_id`, `is_purchased`, `is_locked`, `is_new_slot`), `new_legendary_count`, `is_triple_legendary`(새로 뽑은 3개가 모두 전설).

#### 내부 함수 `_shop_auto_refresh`

```sql
_shop_auto_refresh(p_user uuid, p_is_first_sale_ether boolean) returns jsonb
```

- 호출처: `_sell_core`. 판매 1회(일괄 포함)에 최대 1번 부른다(§7.2, 판매 ADR 2.5 10단계).
- 호출 조건(에테르 지급 자격, `level >= 15`이고 `level > initial_level`)은 판매가 판정한다. 에테르 999개로 실제 지급량이 0이어도 부른다(§7.2).
- `p_is_first_sale_ether`는 `_sell_core`가 에테르 지급 결과의 `is_first_sale_ether`를 그대로 전달한 값이다. 지급 자격과 실지급 여부를 구분한다.
- 처리
  1. `p_guarantee = shop_config.guarantee_common_on_first_ether and p_is_first_sale_ether`. 999개 상한으로 실제 획득량이 0이면 보장 없이 갱신한다.
  2. `_shop_generate(p_user, 'auto', p_guarantee)`.
  3. `game_saves.shop_state.has_new = true`. 이미 true여도 그대로 true(§7.4 중복 없음).
  4. 비용을 받지 않고 통계를 바꾸지 않는다.

#### 공개 RPC `refresh_shop`

현재 상품 버전을 payload로 받는다. 불일치하면 `SHOP_CHANGED`를 반환하고 재화·무료 횟수를 차감하지 않는다.

- 처리 순서 (§8.3)
  1. `processed_requests` 확인(§0-3.3), `_run_assert_in_progress`.
  2. 무료 잔여량이 있으면 무료를 선택한다. 없으면 에테르가 `refresh_cost` 이상인지 확인하고 부족하면 `INSUFFICIENT_ETHER`.
  3. `_shop_generate(auth.uid(), 'manual', false)`가 실패하면 `SHOP_GENERATION_FAILED`를 반환한다. 무료 횟수·에테르·목록·발견 기록은 그대로다. 확정 실패 후 새 시도는 새 요청 ID를 쓴다(§0-3.3).
  4. 무료이면 잔여 1회만 차감하고, 유료이면 `_currency_spend(auth.uid(), 'ether', refresh_cost, 'refresh_shop')`.
  5. `refresh_count + 1`. 유료일 때만 `spent_ether + refresh_cost`.
  6. 응답 저장 후 반환.
- 생성(3)을 차감(4)보다 먼저 해서, 생성이 실패하면 차감 자체가 일어나지 않는다. 같은 트랜잭션이라 4 이후 실패도 전체 롤백된다(§19.5).

#### 공개 RPC `toggle_shop_lock`

잠글 상품 슬롯을 payload로 받고 유효 범위와 현재 구매 상태를 검사한다.

- 검증: 슬롯 범위, 구매 완료가 아님(`CANNOT_LOCK_PURCHASED`).
- 대상이 잠겨 있으면 해제. 아니면 모든 슬롯 잠금 해제 후 대상 잠금(§9.2, §18.4). 즉시 저장한다(I-12).

#### 공개 RPC `purchase_relic`

상품 슬롯, 유물 ID, 교체할 때만 교체 대상 슬롯을 받는다. 단독 제거 RPC는 허용하지 않는다. 교체 실패 시 환급·구매·도감·효과 변경을 모두 되돌린다.

- `p_replace_relic_slot`이 null이면 정상 구매, 값이 있으면 그 유물 슬롯의 유물을 제거하는 교체 구매다(§10.3).
- 처리 순서 (§10.4, §10.5)
  1. `processed_requests` 확인, `_run_assert_in_progress`.
  2. 상점 슬롯을 `for update`로 잠근다. 상품 존재, 구매 완료 아님, 같은 유물 미보유를 확인한다.
  3. 가격 = 유물 기획 테이블 가격.
  4. 정상 구매: 빈 유물 슬롯이 있고 에테르 ≥ 가격이어야 한다. 빈 슬롯이 없으면 `RELIC_SLOT_FULL`, 에테르가 부족하면 `INSUFFICIENT_ETHER`. 클라이언트는 이 두 코드로 교체 구매 절차를 연다.
  5. 교체 구매: 빈 슬롯이 없거나 에테르 < 가격일 때만 허용(그 외 `REPLACE_NOT_ALLOWED`). 대상 슬롯에 유물이 있어야 한다(`INVALID_REPLACE_SLOT`). `refund = _relic_refund_amount(p_user, p_replace_relic_slot)`, `에테르 + refund ≥ 가격`이어야 한다.
  6. `active_before = _synergy_active(p_user).active_ids`.
  7. `delta = refund - price`로 계산한다. 정상 구매의 반환액은 0이다. 음수면 `_currency_spend(p_user, 'ether', -delta, 'relic_purchase')`, 양수면 `_currency_earn(p_user, 'ether', delta, 'relic_refund')`를 호출한다. 0이면 생략한다. 순액에 한 번만 상한을 적용해 `min(999, 현재 + 반환 - 가격)`을 지킨다(§10.6).
  8. 교체면 `_relic_remove(p_user, p_replace_relic_slot, 'replace')`로 기존 유물을 제거한다. 이어서 `_relic_equip(p_user, relic_id, p_replace_relic_slot, price)`로 장착한다. 정상 구매에서 슬롯 인자는 null이므로 첫 빈 슬롯을 쓴다.
  9. `_synergy_record(p_user, relic_id, active_before)`. 교체로 시너지가 꺼져도 같은 플레이에 이미 지급된 SB01~SB04는 유지한다. 유물·시너지 변동 후 `state_changes.buffs`와 다음 강화 미리보기를 갱신한다.
  10. 상점 슬롯 `is_purchased = true`, `is_locked = false`(§9.2). `purchase_count + 1`, `spent_ether + greatest(0, -delta)`.
  11. `_codex_register_purchase`로 유물 등록을 모으고 `_codex_finalize`를 한 번 실행해 시너지 등록과 함께 완성·보상을 계산한다. 무료 횟수 증가분을 반영하고 도감 스냅샷·이벤트와 응답을 저장한 뒤 반환.
- 구매 완료 슬롯은 다시 채우지 않는다(§10.8).

#### 3단계 연결 계약

- `refresh_shop`의 payload에는 `shop_version`을 넣는다. `toggle_shop_lock`과 `purchase_relic`은 `slot_index`와 `relic_id`도 보낸다. 교체 구매만 `replace_relic_slot`을 더한다. 가격·환급·무료 잔량은 서버 값만 쓴다.
- 이어하기와 판매는 `_shop_snapshot(p_user)`으로 저장된 `products`를 `slots`로 변환한다. `ShopManager.Restore`는 이 스냅샷을 받아 기존 목록을 덮어쓴다. 재접속과 판매로 팝업을 열지 않는다.
- `ShopManager.StateChanged`로 공용 입력 차단을 연결한다. 팝업이 열린 동안 B02 정지 토큰 하나를 보유한다. 화면은 `UI/Cancel` 참조와 상점 버튼·축소 칸의 Open, 닫기·외부 클릭의 Close를 연결한다. 유물 이동 뒤에는 UpdateContext로 교체 후보를 다시 계산한다.
- 구매 응답에 `_buff_snapshot`과 `_enhance_preview`를 포함한다. 시너지 상태의 pending은 활성 장비 기준이다. 저장된 대기 효과는 구매로 삭제하지 않는다.
- 도감 구현 전에는 성장 보너스와 최초 무료 횟수가 0이다. CDX-10·11에서 회차 시작 지급, 실제 보너스, 최종 목록 발견과 구매 등록 및 완성 보상을 같은 거래에 연결한다.

#### 상점 NEW 확인

팝업을 열면 화면에 표시한 상품의 NEW만 해제한다. 같은 상품의 중복 확인은 상태를 바꾸지 않는다.

확인은 별도 RPC 없이 주기 저장 `update_play_state`의 `{"shop": {"seen_version": 상품 버전}}`으로 보낸다. `supabase/migrations/20261223220500_shop_seen.sql`에 있고 시험은 [verify-seen.sql](./verify-seen.sql)이다.

- 회차는 요청의 `run_id`로 확인한다. 진행 중인 회차가 아니면 저장 전체를 `INVALID_GAME_STATE`로 거절한다.
- 상품 버전이 다르면 오류 없이 무시한다. 확인을 보내는 동안 판매로 상품이 바뀔 수 있고, 거절하면 함께 보낸 플레이 시간까지 저장되지 않기 때문이다.
- 정수가 아닌 버전은 `INVALID_REQUEST`다. 저장 버전은 비교하거나 올리지 않는다.
- 화면은 표시한 버전을 `Displayed`로 알리고 `OpenShopUseCase.MarkSeen`이 받는다. `ShopManager`는 NEW를 바로 끄고, 저장이 성공할 때까지 `UnsavedSeen`에 남긴다. 실패하면 다음 저장에 다시 보낸다.
- 확인을 저장하기 전에 만들어진 응답이 늦게 와도 같은 상품 버전이면 NEW를 되살리지 않는다. 상품 버전은 회차마다 다시 시작하므로 회차를 드나들 때 이 기억을 지우고 서버 값을 따른다.
- 저장하기 전에 게임이 강제로 끝나면 NEW가 남는다. 다시 열어 확인하면 꺼지므로 따로 복구하지 않는다.

#### 응답 (§0-3.3 공통 형식)

| RPC | 위치 | 필드 |
| --- | --- | --- |
| 공통 | `state_changes` | `shop`(`slots[]`, `has_new`, `free_refresh_remaining`, `free_refresh_granted_max`, 통계), `codex` |
| `refresh_shop`, `purchase_relic` | `state_changes` | `currency`(재화 스냅샷) |
| `refresh_shop` | `result` | `refreshed_slots[]`, `new_legendary_count`, `is_triple_legendary`, `codex_events[]` |
| `purchase_relic` | `result` | `relic_id`, `price`, `refund`, `replaced_relic_id`, `relic_slot`, `ether_delta`, `ether_overflow`, `synergy`(`_synergy_record` 결과), `codex_events[]` |
| `purchase_relic` | `state_changes` | `relics`, `synergy_records`, `synergy`, `buffs`, `enhance.preview` |

`_sell_core`의 응답에는 자동 갱신이 일어났을 때 `state_changes.shop`이 들어간다(판매 ADR).

#### 내부 판정 사유와 공개 오류

| 코드 | 조건 |
| --- | --- |
| `INVALID_GAME_STATE` | 회차가 진행 중이 아님 |
| `INSUFFICIENT_ETHER` | 새로고침 비용 부족, 정상 구매 가격 부족, 교체 반환을 더해도 부족 |
| `SHOP_GENERATION_FAILED` | 상품 생성 실패. 에테르 미차감 |
| `INVALID_SHOP_SLOT` | 슬롯 번호 범위 밖 |
| `ALREADY_PURCHASED` | 구매 완료 상품 재구매 |
| `CANNOT_LOCK_PURCHASED` | 구매 완료 상품 잠금 |
| `RELIC_ALREADY_OWNED` | 같은 유물 보유 중 |
| `RELIC_SLOT_FULL` | 정상 구매인데 빈 유물 슬롯 없음 |
| `INVALID_REPLACE_SLOT` | 교체 대상 슬롯이 범위 밖이거나 비어 있음 |
| `REPLACE_NOT_ALLOWED` | 빈 슬롯과 충분한 에테르가 있는데 교체 구매 요청 |

### 2.6 저장 시점

| 기획서 조항 (§19.2) | 구현 |
| --- | --- |
| 최초 상품 생성 | `start_game` 트랜잭션 안의 `_shop_generate('initial')` |
| 상품 구매, 유물 교체 | `purchase_relic` 트랜잭션 하나. 에테르·유물·시너지 기록·상점 슬롯을 함께 확정(§19.5) |
| 상품 잠금 및 해제 | `toggle_shop_lock`으로 즉시 저장 (기획서는 "다음 저장 시점", I-12로 변경) |
| 자동 갱신 | 판매·강화 RPC 트랜잭션 안의 `_shop_auto_refresh` |
| 수동 새로고침 | `refresh_shop` 트랜잭션 하나. 생성과 에테르 차감을 함께 확정(§19.5) |
| NEW 표시 제거 | 실제 확인한 상품에만 적용한다. |
| 상점 닫기 | 저장 없음 |
| §19.3 이어하기 | `load_game`으로 슬롯과 상태를 받는다. 불러오기만으로 상품을 만들지 않는다 |
| §15 연출 | RPC 응답 `await` 후 연출(§0-3.6) |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `ShopButtonView` | 메인 화면 상점 버튼과 NEW 표시, 자동 갱신 반동·발광(§7.4, §15.5) |
| UI | `ShopMiniSlotsView` | 축소 상품 3개, 툴팁, 클릭 시 팝업 열기(§14.3, §14.4) |
| UI | `ShopPopupView` | 팝업 열기·닫기(X, ESC는 `InputSystem_Actions`, 외부 클릭), 배경음 감소·복구(§2.3, §15.2) |
| UI | `ShopCardView` | 상품 카드, 구매 버튼 상태 5종, 잠금 버튼, 시너지 완성 가능 강조, 부족 에테르 표시(§14.6~§14.11) |
| UI | `ShopReplaceView` | 교체 대상 슬롯 강조·선택, 반환량, 구매 전후 능력치·시너지 비교, 교체 확인(§10.5, §12.3) |
| UI | `ShopRefreshView` | 새로고침 버튼과 비용 |
| UI | `ShopProbabilityInfoView` | 등급별 현재 확률(§14.12) |
| UI | `ShopEffectView` | 새로고침 분해·등장, 전설 등장, 전설 3개, 구매 도장, 잠금 연출(§15.3~§15.9) |
| UseCase | `OpenShopUseCase` | 팝업 전환과 해당 상품 NEW 확인을 처리한다. |
| UseCase | `RefreshShopUseCase` | 새로고침 가능 확인 → RPC → 상태 반영 → 연출 요청 |
| UseCase | `ToggleShopLockUseCase` | 잠금 토글 RPC와 상태 반영 |
| UseCase | `PurchaseRelicUseCase` | 정상·교체 구매 RPC, 응답을 재화·유물·시너지·상점 Manager에 반영, 연출 순서(유물 획득 → 시너지 완성 → 통합 도감 완성, §15.11·ADR-010) 결정 |
| UseCase | `GetShopViewUseCase` | 카드별 구매 상태, 교체 후보와 반환량, 시너지 완성 가능 여부, 표시 확률 제공 |
| Manager | `ShopManager` | `ShopConfigDto`, `ShopProbabilityDto`, 슬롯·NEW·통계 상태, `ShopState` 관리, Domain 계산, `ShopRepository` 호출 |
| Domain | 2.2의 클래스와 DTO | `ShopConfigDto`, `ShopProbabilityDto`, `ShopSlotDto`, `ShopStateDto`, `ShopResponseDto` |
| Repository | `ShopRepository` | `refresh_shop`, `toggle_shop_lock`, `purchase_relic`을 호출한다. NEW 확인은 요청 형식을 정한 뒤 연결한다. |

- 시너지 완성 가능 표시와 교체 전후 시너지 비교는 `GetSynergyCandidatesUseCase`, `PreviewSynergyChangeUseCase`(유물 시너지)를 쓴다. 유물 능력치 변화와 반환량은 `RelicManager`의 표시용 계산을 쓴다.
- 자동 갱신 결과는 판매 응답의 `state_changes.shop`으로 들어온다. 판매·강화 UseCase가 `ShopManager`에 넘기고, `ShopButtonView`가 NEW와 반동 연출을 보여 준다. 팝업은 자동으로 열지 않는다(§15.5).
- 입력 잠금: `ShopState`가 `Requesting` 또는 `Animating`이면 구매, 새로고침, 잠금, 유물 교체·이동, 상점 종료, 강화, 판매, 다른 팝업을 막는다. 입력 예약은 없다(§15.12, §0-3.8).
- 팝업이 열려 있을 때 강화·판매·보관함·도감 입력은 막는다(§2.4). 유물 위치 변경은 허용한다(`move_relic`, 유물 ADR). 상점을 열 때 B02 정지 토큰을 받고 닫을 때 돌려준다. 획득 연출 등 다른 정지 사유가 남으면 재개하지 않는다. 판매로 인한 백그라운드 갱신 자체는 상점 이용에 해당하지 않는다.
- 일시적인 통신 실패만 I-07에 따라 재시도한다. `SHOP_CHANGED`는 상품을 다시 조회한다. 실패 시 상태를 바꾸지 않는다(§10.7).
- 참조 방향: `UI/Shop` → `Shop` UseCase → `ShopManager`, `CurrencyManager`, `RelicManager`, `SynergyManager` → 각 Domain. `ShopRepository`는 `ShopManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §19.2 | 잠금·해제는 즉시 저장하지 않음 | `toggle_shop_lock` RPC로 즉시 저장 | I-12. §25 "잠금 직후 강제 종료 복구 정책"이 사라진다 |
| 유물 §4.3 | 진행도별 확률 초기안 | 상점 §5.2 표 사용 | I-11 |
| §5.1 6단계 | 관련 유물·도감 확률 보정 | ADR-010 도감 가중치 보정 후 후보별 재분배 | ADR-010. 현재 유물 자체에는 등장 확률 보정 효과가 없다 |
| §13, §16 | 회생과 위험 경고 | 실제 갱신 비용과 교체 구매 차액으로 검사하고 마지막 기회 소진을 경고한다. | ADR-011 |
| §17.1 | `MinimumRescueAether` | 무료 잔량·실제 유료 비용·구매 가능 여부로 판정 | ADR-011 |
| §17.3 | 상점 화면 상태 | `ShopState`와 회생 안내를 구분한다. | 최종 판정은 서버가 수행 |
| §17.5 | `ShopRefreshType.FirstAether` | 따로 두지 않고 `auto` + 보장 인자 | 최초 에테르 보장은 자동 갱신 안에서만 생긴다 |
| §18.3 | 클라이언트가 상품 생성 후 저장 | 서버 `_shop_generate`. 클라이언트는 결과만 받음 | I-02 |
| §10.5 | 교체 절차를 단계별로 진행 | 대상 선택·비교·확인은 클라이언트, 확정은 `purchase_relic` 한 번(`p_replace_relic_slot`) | 한 거래로 처리(§10.7) |
| §8.2 | 상점 팝업이 열려 있어야 새로고침 가능 | 서버는 팝업 상태를 검사하지 않는다. 클라이언트 UI만 막는다 | 서버가 팝업 상태를 알 수 없음 |
| §25 | 통계의 회차·영구 구분 미정 | 회차 통계만 둔다. 새 회차에 초기화 | I-08 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 등급 확률표 | 상점 §5.2 | I-11 |
| 잠금 저장 | 즉시 RPC 저장 | I-12 |
| 직전 목록 비교 범위 | 잠금 슬롯만 빼고 비교한다. 구매 완료 슬롯은 비교에 넣는다 | I-13, §5.6 |
| 무한 재추첨 방지 | 다른 조합이 없으면 재추첨하지 않고, 있어도 `max_reroll_attempts`(20)번까지만 | §5.6 구현안, 횟수는 임시 |
| 최초 에테르 일반 보장 | `game_runs.run_statistics.run_sale_ether_earned`가 0에서 양수로 바뀔 때만 적용한다. 초기 지급·도감·교체 반환은 제외한다. 상점에 플래그를 저장하지 않는다 | I-13, §19.1 |
| 일반 보장 방식 | 결과(잠금 포함)에 일반이 없을 때 새로 뽑은 슬롯 하나를 일반 후보로 바꾼다. 잠금된 일반 유물이 있으면 충족(§5.4) | §25 "보장 추첨 방식"에 대한 구현 결정 |
| 에테르 999개에서의 자동 갱신 | 지급 자격이 있으면 갱신 | I-13, §7.2 |
| NEW 표시 | 서버 `game_saves.shop_state.has_new`에 저장 | I-13, §7.4 |
| 도감 확률 보정 | 희귀 최대 +10%p, 전설 최대 +5%p, 일반에서 차감 | ADR-010 |
| 회차 통계 | 회차 종료 후 새 회차 시작 시 초기화 | I-08 |
| 회생·게임 오버 | 구매·갱신의 최종 상태를 진행 기능이 검사한다. 단독 제거와 환급 선사용은 배제한다. | ADR-011 |
| 네트워크 | 온라인 전용, 실패 시 일시 오류만 동일 ID로 최대 3회 재시도 후 수동 복구 | I-07 |
| 새로고침 실패 | 상품 생성 실패 시 에테르를 차감하지 않는다 | §8.3, §21 |
| 확률 정보 표시 | 다음 갱신의 첫 신규 슬롯 기준(보유·잠금 제외 후 재분배)으로 표시 | §14.12 |

## 3. 결과

- 장점
  - 상품 추첨, 구매, 반환을 조작할 수 없다. 구매와 에테르 정산, 새로고침과 차감이 한 트랜잭션이라 중복 지급이나 차감 취소가 생기지 않는다(§19.5, §23.9).
  - 확률표와 설정은 테이블 값만 바꾸면 된다.
  - 자동 갱신이 판매 트랜잭션 안에서 일어나 판매 결과와 상점 상태가 항상 같이 맞는다.
- 단점
  - 잠금 클릭마다 네트워크 왕복이 생긴다(I-12).
  - 구매 버튼 상태(C#)와 실제 구매 가능 여부(SQL)를 따로 판정한다. 유물 반환 규칙이 바뀌면 두 곳을 같이 고쳐야 한다.
  - `purchase_relic`이 재화, 유물, 시너지 내부 함수에 의존한다. 구현 순서상 상점은 유물 시너지 뒤에 온다(§0-3.9).
- 위험
  - 첫 판매에서 상한으로 전액 소멸하는 경우와 일부만 지급되는 경우를 나눠 보장 여부를 검증한다.
  - 강화 RPC가 `game_saves.highest_level`을 `_sell_core`(자동 판매)보다 먼저 갱신하지 않으면, 자동 갱신이 한 구간 낮은 확률을 쓴다.

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 회생 검증 | 무료 횟수와 유료 갱신 비용, 마지막 기회 소진을 실제 구매와 대조 | 게임 진행 (SYS-11) |
| 전설 3개 연출의 잠금 포함 여부 | 지금은 새로 뽑은 3개가 모두 전설일 때만 | 게임필 테스트 |
| 연출 세부 시간, 카드 크기·좌표, 색상·재질 | §14, §15 권장값 사용 | 전체 UI 기획, 게임필 테스트 |
| 구매·갱신 빈도 | 경제 밸런스 확인 | 경제 밸런스 테스트 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 상품 생성은 최고 단계 기본 확률 → 도감 희귀·전설 가산 및 일반 차감 → 후보 제외·등급 재분배 → 일반 보장·반복 방지 → 최종 상품 발견 순서다. 기존·잠금 상품은 유지하며 폐기 후보는 발견시키지 않는다.
- 수동 성공에만 무료 잔여 1회를 먼저 쓰고 없으면 1에테르를 쓴다. 유물 완성·전체 완성으로 각각 1회, 최대 2회다. 회차 도중 최대치 증가분만 즉시 지급하고 재접속은 유지, 새 회차는 이월 없이 최대치로 초기화한다. 실패는 상품·횟수·재화를 모두 보존한다.
- 구매의 유물·시너지 등록과 보상을 먼저 저장한 뒤 유물 획득 → 시너지 완성 → 통합 도감 완성 → 상점 복귀 순서로 연출한다. 두 카테고리 완성은 3초, 전체까지 완성하면 5초에 포함한다. 상점 NEW와 도감 카테고리 NEW는 별개다.

## LOG-01 분석 연동

서버는 확정된 상품과 갱신 원인·무료 여부·잠금을 기록한다. 클라이언트는 방문·체류·미구매 종료를 기록한다. 재조회는 상품 생성에서 제외한다.

선택적 기록은 참여자에 한정한다. 이벤트 ID로 중복을 제거하고 분석 전송 실패와 관계없이 게임 저장은 완료한다.

## 게임필 연동 · 상품 갱신과 전설 구매

ShopEffectView에서 갱신된 슬롯 목록만 UI28을 사용한다. 전설 획득 1초 안에 강조 0.6초와 이동 0.4초를 배치한다. 기존 유물 획득 → 시너지 → 통합 도감 완성 순서를 지킨다. 닫힌 상점의 자동 갱신은 NEW와 축소 아이콘으로 알린다.

공통 재생과 회수는 [ADR-014](../game-feel/adr.md)를 따른다.
