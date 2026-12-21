# ADR-002. 장비 시스템

- 상태: 기획 결정 반영 완료 (2026-12-21, 구현 전)
- 날짜: 2026-12-21
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-02 v1.1) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

## 0. 공통 결정

> SYS-01~08의 ADR은 이 절을 동일하게 유지한다. [버프 ADR](../buff/adr.md)도 이 결정을 참조한다. 각 기능의 원문과 다른 규칙은 해당 `spec-fixed.md`를 따른다.

### 0-1. 맥락

- 8개 상세 기획서(`spec-original.md`)는 로컬 저장과 클라이언트 판정을 전제로 쓰였다. 저장 방식은 아직 없는 "데이터 저장 시스템" 기획서로 미뤄져 있다.
- CLAUDE.md는 Supabase 2티어 구조, 서버 RPC 검증, 5계층 구조를 요구한다.
- 배포 대상은 itch.io 웹 빌드(WebGL)다.
- 기능 사이 의존이 강하다. 강화 1회가 판매, 보관, 상점, 유물, 시너지, 장비 생성, 버프에 모두 영향을 준다.

### 0-2. 인터뷰 확정 사항

| # | 주제 | 결정 |
| --- | --- | --- |
| I-01 | 플랫폼 | itch.io WebGL 빌드 |
| I-02 | 확률 판정 | 모든 확률 판정과 유물·시너지 효과 계산은 서버(Postgres RPC)가 한다 |
| I-03 | 강화 응답 지연 | 응답 대기 연출. 망치를 들어 올리는 동안 응답을 기다리고, 응답이 오면 내려치며 결과를 공개한다. 입력 간격 0.2초는 응답 시점부터 센다 |
| I-04 | 구현 범위 | 기존 8개 기능과 SYS-09 버프·SYS-10 도감(P0~P2) 전체 |
| I-05 | 빈 수치 | 확률표, M(L), R(L), S(L)은 기획서 예시 기반 임시값으로 넣고 나중에 테이블 값만 바꾼다 |
| I-06 | 후속 기획 | 게임 진행(게임 오버 판정·엔딩)과 데이터 저장의 미정 사항은 SYS-11~12에서 다룬다. 버프는 ADR-009, 도감은 ADR-010에 따라 구현한다 |
| I-07 | 네트워크 | 온라인 전용. RPC 실패 시 입력을 막고 "재시도 / 타이틀로" 팝업. 같은 요청 ID로 재시도한다 |
| I-08 | 회차 종료 | 게임 오버·클리어 모두 결과 화면 후 새 회차. 장비·보관함·유물·상점·재화·임시 효과는 초기화하고 도감·시너지 기록·누적 통계·클리어 횟수는 유지한다. 결과 화면에서 종료하면 재접속 시 결과 화면부터 시작한다 |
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
| 공통 기반 | (따로 없음, 각 `adr.md` §0) | `Core/` (Supabase 연결, 인증, 회차, 기획 데이터 로딩, Installer) | `UI/Core/` |

- 기능 사이 참조는 같은 계층 또는 아래 계층으로만 한다. 예: `EnhanceUseCase`가 `EquipmentManager`를 쓰는 것은 허용, `EquipmentManager`가 `EnhanceUseCase`를 쓰는 것은 금지.
- Domain은 순수 C#이다. Unity API, Supabase, UniTask를 참조하지 않는다.

#### 0-3.2 서버가 판정의 원본이다

- 값이 바뀌는 모든 행동(강화, 판매, 보관, 교체, 구매, 새로고침, 잠금, 유물 이동, 새 회차)은 공개 RPC 하나로 처리한다. RPC 하나가 한 트랜잭션이다.
- 확률(난수)은 Postgres 안에서만 굴린다. 클라이언트는 결과를 받아서 보여 주기만 한다.
- 클라이언트 Domain은 판매가, 반환액, 시너지 변화 등을 미리 보여 주고 버튼 활성화 여부를 판단한다. 서버 결과와 다르면 서버 상태를 다시 불러온다.
- 강화 확률과 비용은 서버의 `_enhance_preview`가 계산한다. 진행 중인 회차를 읽거나 다음 시도 조건이 바뀌면 공개 RPC가 모든 처리를 마친 뒤 `state.enhance.preview`에 담는다. 종료된 회차는 `preview = null`이다.
- 반올림: 기획서의 "0.5 이상 올림"을 지킨다. C#은 `MidpointRounding.AwayFromZero`, Postgres는 `numeric` 타입의 `round()`를 쓴다(`double precision` 금지).

#### 0-3.3 RPC 규칙

- 이름은 `snake_case` 동사형이다. 공개 RPC는 `authenticated` 역할만 실행할 수 있고 `security definer`로 만들며 `auth.uid()`로 유저를 정한다. 클라이언트가 user_id를 넘기지 않는다.
- 내부 함수는 이름 앞에 `_`를 붙이고 `PUBLIC`·`anon`·`authenticated`의 실행 권한을 회수한다. 공개 RPC도 기본 실행 권한을 회수한 후 `authenticated`에만 부여한다. `security definer` 함수는 `search_path`를 고정하고 객체 이름에 스키마를 명시한다.
- 모든 공개 RPC의 첫 인자는 `p_request_id uuid`다. 쓰기 요청은 유저별로 직렬화한다. 첫 회차도 잠글 수 있도록 `user_profiles` 행을 확보해 `for update`로 잠근 뒤, 회차 검사보다 먼저 `rpc_requests`를 조회한다.
- `rpc_requests`의 기본 키는 `(user_id, request_id)`다. RPC 이름, 입력 인자, 응답 JSON, 생성 시각을 기록한다. 동일 요청은 저장한 응답을 반환하고 다른 요청이 같은 키를 쓰면 `REQUEST_ID_CONFLICT`로 거절한다. 새 회차에서도 이전 요청을 다시 실행하지 않는다. 조회 전용 `get_game_state`는 매번 현재 상태를 읽는다.
- 응답은 `jsonb` 하나다. 공통 형식: `{ "ok": bool, "error": string|null, "state": {...변경된 상태...}, "result": {...행동별 결과...} }`. 클라이언트 DTO는 이 모양 그대로 받는다.
- 실패 코드는 `UPPER_SNAKE` 문자열이다. 공개 RPC는 모든 게임 상태 변경을 하나의 예외 처리 블록 안에서 수행한다. 내부 함수의 `P0001` 오류가 나면 블록 안의 변경을 모두 되돌리고, 블록 밖에서 허용한 오류 코드와 빈 `state`, `result`를 담아 `ok: false` 응답을 기록한다. 성공 시에는 변경과 응답을 함께 커밋한다. 예기치 않은 오류는 트랜잭션 전체를 취소한다.
- 응답 수신 여부가 불명확하면 동일 ID와 인자로 재시도한다(I-07). 확정된 거절을 받은 뒤 조건을 고쳐 새로 시도할 때는 새 ID를 쓴다. 재접속하거나 지난 회차의 응답을 받으면 `get_game_state`로 복원한다.
- 새로고침·게임 재실행·타이틀 재입장은 `begin_buff_session`을 한 번 호출한 뒤 상태를 조회한다. 탭 복귀·통신 재시도·단순 조회는 기존 세션을 사용한다. 버프 상태에 영향을 주는 진행 중 행동은 중복 확인 후 `p_session_id`를 검증한다. 이전 세션의 신규 요청은 `STALE_STATE`로 거절하고 오래된 응답은 화면에 적용하지 않는다.

#### 0-3.4 기능별 서버 소유권

| 기능 | 소유 테이블 (유저 데이터) | 소유 내부 함수 | 공개 RPC |
| --- | --- | --- | --- |
| Core | `user_runs`, `user_profiles`, `rpc_requests` | `_run_assert_in_progress`, `_run_record_enhance` | `start_new_run`, `get_game_state` |
| 재화 | `user_currency`, `user_currency_lifetime` | `_currency_earn`, `_currency_spend`, `_currency_init_run`, `_currency_snapshot` | 없음 |
| 장비 | `equipment_instances` | `_equipment_create`, `_equipment_delete`, `_equipment_is_profitable`, `_equipment_apply_enhance`, `_equipment_move`, `_equipment_snapshot`, `_equipment_initial_level`, `_equipment_init_run` | 없음 |
| 보관함 | 장비의 위치 컬럼 사용 | `_storage_first_empty_slot`, `_storage_store_active` | `store_equipment`, `swap_equipment`, `move_storage_slot` |
| 유물 | `user_relics`, `user_relic_contract_uses` | `_relic_modifiers`, `_relic_after_action`, `_relic_amplify_multipliers`, `_relic_protect`, `_relic_equip`, `_relic_remove`, `_relic_refund_amount`, `_relic_recalculate`, `_relic_reset_run` | `move_relic` |
| 유물 시너지 | `user_synergy_records`, `user_pending_effects` | `_synergy_active`, `_synergy_apply`, `_synergy_record`, `_synergy_init_run` | 없음 |
| 상점 | `user_shop_state`, `user_shop_slots` | `_shop_generate`, `_shop_auto_refresh` | `shop_refresh`, `shop_toggle_lock`, `shop_purchase`, `shop_clear_new` |
| 판매 | 없음 | `_sell_core` | `sell_equipment` |
| 강화 | `user_enhance_state` | `_enhance_probabilities`, `_enhance_reset_combo`, `_enhance_preview`, `_enhance_init_run` | `enhance_equipment`, `set_enhance_target`, `resume_enhance` |
| 버프 | `user_buff_sessions`, `user_buffs`, `user_buff_seen`, `user_buff_stats` | `_buff_init_run`, `_buff_modifiers`, `_buff_consume`, `_buff_clear_destruction`, `_buff_generate`, `_buff_on_equipment_left`, `_buff_snapshot` | `begin_buff_session`, `sync_buff_time`, `mark_buff_seen` |

- 다른 기능의 테이블은 그 기능의 내부 함수로만 바꾼다.
- 마이그레이션 파일은 소유 기능의 커밋에 넣는다. 다른 기능의 RPC가 새 내부 함수를 부르게 바꾸는 변경은 호출하는 기능의 커밋에 넣는다.

도감은 [ADR-010](../codex/adr.md)의 영구 표와 내부 등록·성장 함수를 소유한다. 시너지 기록은 시너지, 회차 무료 새로고침은 상점이 소유한다. `get_game_state`와 관련 행동 응답에 도감 스냅샷·이벤트를 포함한다. 도감 등록·보상·발견·레벨 변경은 원인 행동과 같은 트랜잭션이며 UI 확인 상태도 즉시 저장한다. 새 회차 첫 상품 생성에서 무료 횟수 초기화와 최종 상품 발견을 처리한다.

#### 0-3.5 기획 데이터

- 모든 기획 데이터 테이블은 RLS를 켜고 `select`만 허용한다(`anon`, `authenticated`).
- 게임 시작 시 `Core`의 `MasterDataManager`가 `MasterDataRepository`를 통해 기획 테이블을 한 번 읽는다. Installer가 DTO를 각 기능의 Manager에 생성자로 넘기고 게임 도중에는 다시 받지 않는다.
- Unity 에셋(Sprite, 프리팹, VFX, SFX)은 서버에 두지 않는다. 기획 테이블에 `asset_key` 문자열을 두고, 클라이언트는 기능별 ScriptableObject 카탈로그(`Assets/07_Data/`)에서 `asset_key`로 찾는다. 카탈로그는 에셋 참조만 담고 수치는 담지 않는다.
- 클라이언트 전용 연출 수치(연출 시간, 입력 간격 등)는 기획 테이블에 두되 서버 판정에는 쓰지 않는다.
- 임시값(I-05)으로 채운 행은 테이블에 `is_placeholder boolean` 컬럼을 두어 표시한다.

#### 0-3.6 유저 데이터와 저장 시점

- 유저 데이터 테이블은 RLS를 켜고 `select`만 자기 행(`user_id = auth.uid()`)에 허용한다. `insert/update/delete`는 클라이언트에 열지 않는다. 모든 쓰기는 `security definer` RPC가 한다.
- 저장 시점은 각 기획서를 따른다. 기획서의 "즉시 저장"은 "그 행동의 RPC 트랜잭션 안에서 확정"으로 바꿔 읽는다. 기획서의 "데이터 확정 후 연출"은 "RPC 응답을 `await`한 뒤 연출"로 구현한다.
- 회차 데이터에는 `run_id`를 두지 않고 유저당 현재 회차 한 벌만 둔다. 새 회차 시작 시 `start_new_run`이 회차 데이터를 지우고 다시 만든다. 영구 데이터(도감·버프 획득 레벨·시너지 기록, 누적 통계, 클리어 횟수)는 별도 테이블에 둔다.
- 새 플레이 진입 시 B01~B08과 SB01~SB04를 초기화한다. 계승 장비, 재화, R12 적립분·진행도, 시너지 발견·완성 및 계정별 연출 시청 기록은 유지한다. `state.buffs`는 각 소유 기능의 상태를 통합 표시한다. 버프를 변경한 행동은 다음 미리보기와 함께 갱신한다.

#### 0-3.7 회차 상태 (Core)

- `user_runs(user_id pk, status, started_at, ended_at, highest_level)`에 현재 회차를 둔다. 상태는 `in_progress / game_over / cleared`다. 누적 클리어 횟수는 `user_profiles.clear_count`에 남긴다.
- 진행 중 행동은 요청 중복 검사 후 `_run_assert_in_progress`로 검증한다. `get_game_state`는 회차가 없어도, 종료됐어도 허용한다. 종료된 회차는 결과 화면을 복원하고 새 회차 시작 전까지 유지한다.
- `start_new_run`은 첫 시작 또는 종료 후에만 허용한다. 한 트랜잭션에서 회차를 열고 `_buff_init_run`, `_synergy_init_run`, `_relic_reset_run`, `_currency_init_run`, `_enhance_init_run`, `_equipment_init_run`을 호출한다. 도감 영구 기록으로 시작 재화 보너스를 계산하고 최초 +0을 등록한다. 첫 장비 단계로 최고 단계를 초기화한 뒤 `_shop_generate(p_user, 'initial', shop_config.guarantee_common_at_start)`를 호출한다.
- `_run_record_enhance(p_user, p_level, p_cleared)`가 자동 판매 전에 회차 최고 단계를 갱신한다. 100강이면 `cleared`와 종료 시각을 기록하고 누적 클리어 횟수를 한 번 늘린다. 게임 오버 판정은 SYS-11까지 보류한다(I-06).

#### 0-3.8 클라이언트 구조

- **Supabase 연결**은 NuGet Supabase C# 라이브러리를 사용한다. WebGL 전송 호환성은 첫 빌드에서 확인한다. 필요하면 `Core`에 UnityWebRequest 기반 전송 어댑터를 둔다. Realtime은 쓰지 않는다.
  - 첫 구현 작업은 WebGL 빌드에서 로그인과 RPC 1회 호출을 확인하는 검증이다. 라이브러리가 WebGL에서 쓸 수 없으면 구현을 멈추고 대안(REST 직접 호출)을 기획자와 다시 정한다.
- **인증**은 `Core`에서 이메일 회원가입·로그인과 세션 복원을 맡는다. 클라이언트에는 anon key만 넣는다. 브라우저 세션 보관 방식은 WebGL 검증 때 정한다.
- **비동기**: 모든 Repository·UseCase 메서드는 `UniTask`를 반환한다. UniTask는 OpenUPM/Git URL로 설치한다.
- **입력 잠금**: RPC 대기 중에는 해당 화면 입력을 막는다. 연출 중 입력 차단과 같은 장치를 쓴다.
- **Installer**: `GameScene`에 `GameInstaller` 하나. Repository → Manager → UseCase 순서로 만들고 UI에 주입한다. 로그인 씬을 따로 두면 `LoginInstaller`를 만든다.

#### 0-3.9 구현 순서

공통 기반 → 재화 → 장비 → 강화 선행 함수 → 유물 → 유물 시너지 → 버프 기반 → 상점 → 판매 → 보관함 → 강화·버프·도감 통합. 도감 데이터·등록·성장 함수는 상점·강화 통합 전에 준비한다.
강화 RPC가 다른 기능을 호출하므로 마지막에 통합한다. 판매와 보관함이 참조하는 강화 초기화·콤보 함수처럼 먼저 필요한 의존성은 소유 기능의 별도 선행 커밋으로 준비한다. 전체 기능 연결 후 새 회차와 미리보기를 검증한다.

### 0-4. 결과

- 좋은 점: 확률과 재화를 조작할 수 없다. 강제 종료나 재시도에도 결과가 한 번만 적용된다. 기획서의 "확정 후 연출" 순서를 그대로 지킨다.
- 나쁜 점: 유물 20종과 시너지 6종의 효과 로직이 Postgres 함수에 들어가 작업량이 크다. 표시용 C# 계산과 서버 SQL 계산이 둘 다 생겨 어긋날 수 있다. 강화 1회마다 네트워크 왕복이 생긴다.
- 위험: NuGet Supabase 라이브러리의 WebGL 호환성. §0-3.8의 첫 검증 작업으로 확인한다.

### 0-5. 보류 (I-06)

| 보류 항목 | 대기 중인 기획서 | 지금 하는 것 |
| --- | --- | --- |
| 게임 오버 판정, 긴급 구제, 엔딩 연출 | 게임 진행 (SYS-11) | `user_runs.status`만 둔다 |
| 로컬 저장 형식, 도감 외 미정 저장 빈도 | 데이터 저장 (SYS-12) | §0-3.6을 적용하고 기획서가 나오면 대조한다 |

## 1. 맥락

- 장비는 강화 대상인 검 하나하나의 상태(단계, 최초 지급 단계, 최고 단계, 기록)를 가진다. 이름·외형·등급은 현재 단계로 정해지는 공통 정의다(§3.2, §15.6).
- 장비 인스턴스는 강화(단계 변경·파괴), 판매(제거), 보관함(위치·교체), 유물(시작 단계·보호 기록), 유물 시너지(파괴 계승)가 모두 읽고 바꾼다(§16). §0-3.4는 테이블 `equipment_instances`를 장비 기능이 소유하고, 다른 기능은 장비의 내부 함수로만 바꾸도록 정했다.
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
| 보류 (I-06) | 직렬화 방식(§19.1, SYS-12) |

### 2.2 도메인 모델

열거형 (`Equipment/4.Domain/`)

```cs
public enum EquipmentGrade { Common, Uncommon, Rare, Epic, Legendary, Mythic, Transcendent }
public enum EquipmentLocation { Active, Storage }
```

- 기획서 §15.5 `EquipmentState` 7개 중 서버에 남는 것은 위치(`Active`, `Stored`)뿐이다. `Sold`, `Destroyed`는 행 삭제, `Completed`는 `current_level = 100`, `Created`, `Enhancing`은 클라이언트 연출 상태다(2.8).

Domain 클래스 (순수 C#)

| 클래스 | 책임 |
| --- | --- |
| `EquipmentInstance` | 인스턴스 값(ID, 위치, 슬롯, 최초·현재·최고 단계, 기록 목록). 서버 DTO에서 만든다. 변경 메서드 없음(서버 응답으로 교체) |
| `EquipmentAppearanceResolver` | 단계 → 외형 인덱스 `L / 5`(정수 나눗셈, 100 → 20), 정의, 등급(§6.2, §7.1) |
| `EquipmentGlowCalculator` | `Progress = (L mod 5) / 4`, `Emission = Base × (1 + 0.4 × Progress)`, `AuraScale = Base × (1 + 0.2 × Progress)`(§10.2). 희귀 이상에만 적용, 초월 제외. 계수는 기획 데이터 |
| `EquipmentEvolutionDiff` | 강화 전후 단계로 외형 변경·등급 변경 여부 계산(연출 예고용). 최초 도달 여부는 서버 응답을 따른다 |
| `EquipmentActionPolicy` | 상태별 행동 가능 여부(§4.3): 100강은 강화·판매·보관·교체 불가, 보관 장비는 강화 불가 |

- 정상 판매 판정(`CurrentLevel > InitialLevel`, §11.1)은 판매 Domain의 `SaleKindJudge`가 맡는다(ADR-003). 장비 Domain에 같은 계산을 두지 않는다.

### 2.3 기획 데이터

`equipment_definitions` (21행) → `EquipmentDefinitionDto` (기획서 §8.1, §8.2, §9, §15.1)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `equipment_id` | text pk | `EQ-001` ~ `EQ-021` |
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
| `grade` | text pk | `common`, `uncommon`, `rare`, `epic`, `legendary`, `mythic`, `transcendent` |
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
| `id` | int pk | 1 | |
| `min_level`, `max_level` | int | 0, 100 | |
| `base_initial_level` | int | 0 | L_base |
| `max_initial_level` | int | 10 | 일반 지급 상한(§5.2) |
| `appearance_interval` | int | 5 | 외형 변화 주기 |
| `glow_emission_gain` | numeric | 0.4 | 클라이언트 전용(§10.2 제안) |
| `glow_scale_gain` | numeric | 0.2 | 클라이언트 전용 |
| `new_equipment_duration` | numeric | 0.25 | 클라이언트 전용(§5.5 0.2~0.3초 제안의 중간값) |

에셋 카탈로그 (§0-3.5)

- `EquipmentVisualCatalog` (ScriptableObject, `Assets/07_Data/Equipment/EquipmentVisualCatalog.asset`): `asset_key` → 스프라이트, 오라 프리팹, 파티클 프리팹. `frame_asset_key` → 테두리 스프라이트. 초심 전용 공간 왜곡·최종 진화 연출 프리팹도 여기에 둔다(§19.3).
- 카탈로그에는 수치를 넣지 않는다. 크기·발광 수치는 `equipment_definitions`에서 온다.
- 카탈로그 클래스는 UI만 쓰므로 `Assets/01_Script/UI/Equipment/`에 둔다(2.9).

### 2.4 유저 데이터

`equipment_instances` (장비 소유, 회차 데이터) → `EquipmentInstanceDto` (기획서 §15.2, §15.7)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `id` | uuid pk | `gen_random_uuid()`. 진화·교체에도 유지(§6.1) |
| `user_id` | uuid | `auth.users` 참조 |
| `location` | text not null | `active` / `storage` |
| `slot_index` | smallint not null | 활성은 0, 보관은 0~4 |
| `initial_level` | int | 최초 지급 단계. 생성 후 바꾸지 않는다(§5.4) |
| `current_level` | int | 0~100 |
| `highest_level` | int | 이 장비의 최고 단계 |
| `evolution_history` | int[] | 최초 도달한 외형 인덱스 |
| `special_attempt_history` | int[] | 최초 도전·통과한 10단위 경계(10, 20, …) |
| `protection_history` | text[] | 이 장비에서 발동한 보호 유물 ID(사용마다 1개) |
| `created_at`, `updated_at` | timestamptz | |

- 제약(§15.8 "활성과 보관함에 동시에 존재할 수 없다", §3.1 최대 6개)
  - `unique (user_id, location, slot_index) deferrable initially deferred`로 트랜잭션 종료 시 위치 중복을 막는다. 교환 중간에는 두 행이 같은 위치에 있을 수 있다.
  - `check ((location = 'active' and slot_index = 0) or (location = 'storage' and slot_index between 0 and 4))`로 활성 최대 1개, 보관 최대 5개를 보장한다.
  - `0 ≤ initial_level`, `0 ≤ current_level ≤ 100`, `highest_level ≥ current_level`을 검사한다.
- RLS: 자기 행 `select`만(§0-3.6). 쓰기는 2.5의 내부 함수만 한다.
- 위치 컬럼의 의미(슬롯 번호, 빈 슬롯 찾기)는 보관함 기능이 정한다(§0-3.4). 실제 쓰기는 장비의 `_equipment_move`로 한다.
- 새 회차에 `start_new_run`이 `_equipment_init_run(p_user)`을 호출한다. 이 함수는 이전 회차의 장비(클리어 장비 포함)를 정리하고 `_equipment_create(p_user, null)`로 첫 장비를 만든다. 진행 중 장비 삭제와 구분한다(I-08).

### 2.5 서버 RPC / 내부 함수

장비는 공개 RPC가 없다(§0-3.4). 장비 상태는 다른 기능의 RPC 응답과 `get_game_state`로만 클라이언트에 간다.

#### 내부 함수 `_equipment_create`

```sql
_equipment_create(p_user uuid, p_inherited_level int default null) returns jsonb
```

- `_equipment_init_run`, `enhance_equipment`(파괴), `_sell_core`(활성·자동 판매), `_storage_store_active`(수동·자동 보관)가 호출한다(§5.1).
- 처리 순서 (§5.3)
  1. 이미 활성 장비가 있으면 예외(`ACTIVE_EQUIPMENT_EXISTS`). 호출자가 먼저 제거·이동한다.
  2. 시작 단계
     - `p_inherited_level`이 있으면(시너지 S05 파괴 계승) 그 값을 쓴다. 상한(+49)은 시너지 기능이 계산해서 넘긴다.
     - 일반 지급과 S05 계승은 `_equipment_initial_level(p_user)`의 기본값을 공유한다. 이 함수는 `clamp(base_initial_level + L_relic + L_dex, 0, max_initial_level)`을 반환한다. `L_relic`은 `_relic_modifiers(p_user, 'equipment_create')`의 `initial_level_bonus`, `L_dex = 0`이다(ADR-010에서 시작 단계 성장을 제외).
  3. `location = 'active'`, `slot_index = 0`, `initial_level = current_level = highest_level = 시작 단계`, `evolution_history = {시작 단계 / 5}`로 생성한다. 나머지 기록은 빈 배열이다(§5.4).
  4. `_equipment_snapshot` 형식의 jsonb를 돌려준다.
- 유물 잔여 횟수, 시너지 기록, 영구 데이터는 건드리지 않는다(§5.4 끝, §15.8).

#### 내부 함수 `_equipment_delete`

```sql
_equipment_delete(p_user uuid, p_equipment_ids uuid[]) returns void
```

- 호출처: `_sell_core`, `enhance_equipment`(실제 파괴). 실제 파괴 시 기존 파괴 버프를 모두 지우고, 판매 시 해당 장비의 B04·B07만 해제한 뒤 삭제한다. 귀속된 SB04는 장비 삭제와 함께 종료한다.
- 모든 ID가 이 유저의 행이 아니면 예외(`EQUIPMENT_NOT_FOUND`). 행을 지우므로 보호 기록도 같이 사라진다(§9.5 "판매·파괴 시 기록 제거", §4.2).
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

- `_equipment_apply_enhance` (호출처: `enhance_equipment`)
  - `current_level = p_to_level`, `highest_level = greatest(highest_level, p_to_level)`(§13.3).
  - 상승이면 `p_from_level / 5 + 1` ~ `p_to_level / 5` 인덱스 중 `evolution_history`에 없는 것을 추가하고 `first_reached_indices`로 돌려준다(§6.1, §10.2, EQ-TC-15). 하락은 기록하지 않는다.
  - 10단위 경계: 시도 전 단계가 `10k − 1`이면 경계 `10k`를, 상승으로 통과한 경계도 함께 `special_attempt_history`에 없을 때 추가하고 돌려준다(강화 §10.3).
  - `p_protection_relic`이 있으면 `protection_history`에 추가한다. 이 목록은 표시용 이력이고 R19 사용 가능 판정은 유물의 `user_relic_contract_uses`를 따른다(§9.5).
  - 반환: `appearance_changed`, `grade_changed`, `first_reached_indices[]`, `special_boundaries[]`, 장비 스냅샷.
- `_equipment_move`는 `_storage_store_active`, `swap_equipment`, `move_storage_slot`이 호출한다.
  - 위치와 슬롯만 바꾼다. 단계·기록은 그대로다(§12.3). 100강은 보관 불가(예외 `LEVEL_NOT_STORABLE`, §12.1).
  - 교체할 때는 두 장비에 대해 한 번씩 목적지를 지정한다. 활성 장비는 대상 슬롯으로, 보관 장비는 `active, 0`으로 이동한다. 보관 슬롯 간 교환도 같은 방식이다. 보관·교체 호출자가 이동 전 활성 장비의 B04·B07을 해제한다. 보관 슬롯끼리 이동할 때는 해제하지 않는다.
- `_equipment_snapshot`: 활성 장비와 보관함 장비 목록을 응답 `state.active_equipment`, `state.storage` 형식으로 만든다. 모든 RPC가 같은 모양을 쓴다(§0-3.3).

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §5.3 생성 처리(최초 지급 단계 저장) | 생성을 일으킨 RPC(새 회차·강화·판매·보관) 트랜잭션 안의 `_equipment_create` |
| §12.4 교체 후 데이터 자동 저장 | `swap_equipment` 트랜잭션(보관함 ADR) |
| §15.7 저장 범위 | 저장 O 항목은 `equipment_instances` 컬럼. 저장 X 항목(이름, 이미지, 등급, 판매가, 비용, 확률)은 기획 데이터와 서버 미리보기에서 계산 |
| §15.8 생성·제거 결과 자동 저장 | 생성·제거가 그 행동의 RPC와 같은 트랜잭션. 중간 상태가 남지 않는다 |
| EQ-EX-25 재접속 | `get_game_state`의 `_equipment_snapshot`으로 활성·보관 장비 복원 |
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
| Manager | `EquipmentManager` | 기획 DTO 3종 보관, 현재 활성·보관 인스턴스 보관, 응답 `state`의 장비 스냅샷 반영, 변경 이벤트 발행 |
| Domain | 2.2의 클래스와 DTO | `EquipmentDefinitionDto`, `EquipmentGradeDto`, `EquipmentConfigDto`, `EquipmentInstanceDto`, `EquipmentSnapshotDto` |
| Repository | 없음 | 장비 전용 RPC가 없다. 기획 데이터는 Core `MasterDataManager`, 인스턴스는 다른 기능 응답과 `get_game_state`로 받는다 |

- `EquipmentManager`는 다른 기능 UseCase(강화, 판매, 보관함, Core)가 응답 `state.active_equipment`, `state.storage`를 넘겨 주면 갱신한다(§0-3.1 허용 방향).
- 연출 트리거는 강화·판매·보관함 UseCase가 만든 연출 계획이 정한다. 장비 UI는 요청받은 연출만 재생한다.
- 등급 색상은 `color_hex`를 `ColorUtility.TryParseHtmlString`으로 UI에서 바꾼다(Domain은 문자열만 다룬다).
- 참조 방향: `UI/Equipment` → `Equipment` UseCase → `EquipmentManager` → Domain.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §15.1 | `sprite`, `auraPrefab`, `particlePrefab` 필드 | `asset_key` + `EquipmentVisualCatalog` | §0-3.5 |
| §15.3 | `gradeColor`(Color), `frameSprite` | `color_hex` 문자열, `frame_asset_key` | §0-3.5 |
| §7.5, §15.3 | 등급 데이터에 `sellMultiplier` | 넣지 않는다. `sell_price_table.grade_multiplier`가 원본 | 값의 출처를 하나로 |
| §15.5, §4.2 | `EquipmentState` 7개 저장 | `location`만 저장. 판매·파괴는 행 삭제, 완성은 단계 100 | 서버가 아는 상태만 저장 |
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
| §15.7 끝, §19.1 | 직렬화·복원 방식은 데이터 저장 기획서 | `equipment_instances` 행 = 원본, `get_game_state`로 복원 | §0-3.6 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 장비 수치·문구 | `equipment_definitions`, `equipment_grades`, `equipment_config`(Supabase). 게임 시작 시 한 번 로드 | §0-3.5 |
| 장비 에셋 | `asset_key` + `EquipmentVisualCatalog`(ScriptableObject) | §0-3.5 |
| 카탈로그 클래스 위치 | `UI/Equipment/`. Unity 에셋 타입이라 Domain·Manager에 둘 수 없고 UI만 쓴다 | CLAUDE.md 계층 규칙 |
| 테이블 소유 | `equipment_instances`는 장비 소유. 슬롯·교체 RPC는 보관함 소유, 위치 쓰기는 `_equipment_move` | §0-3.4 |
| 외형 최초 도달 기록 | 생성 시 시작 외형 인덱스를 넣는다. 상승으로 처음 닿은 인덱스만 추가, 하락은 기록하지 않는다 | §10.2(강화), §5.4 |
| 100강 도달 | 99강 최종 강화로만 | I-09 |
| 99강과 자동 보관 | 자동 보관·판매 없이 입력 중단 | I-10 |
| 발광·오라 공식 | §10.2 제안식 채택, 계수는 `equipment_config` 임시값 | §10.2 구현안 |
| 파괴 보상 | 파괴 직전 단계가 최초 지급 단계를 넘을 때만 파괴 버프를 추첨한다. S05 계승과 SB04 지급은 별도다. 재접속 시 계승 단계와 장비 ID만 유지하고 임시 효과는 초기화한다 | 확정본 §2 |

## 3. 결과

- 장점
  - 장비 행 하나가 장비 상태의 유일한 원본이다. 강화·판매·보관함이 같은 행을 내부 함수로만 바꾸므로 복제·유실(§15.8)이 생기지 않는다.
  - 활성 1개·보관 5개 제약을 DB 인덱스가 지킨다. 클라이언트나 RPC 버그로 장비가 7개가 될 수 없다.
  - 이름·등급·색상·문구는 테이블만 바꾸면 되고, 스프라이트 교체는 카탈로그만 바꾸면 된다.
- 단점
  - 장비에 공개 RPC가 없어서 장비 기능 단독으로는 동작을 확인할 수 없다. 새 회차·강화·판매가 구현돼야 검증된다.
  - 표시용 이름·등급은 클라이언트가 `appearance_index`로 다시 찾는다. 기획 테이블과 카탈로그의 `asset_key`가 어긋나면 빈 스프라이트가 나온다. 로딩 시 모든 키를 검사한다.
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
