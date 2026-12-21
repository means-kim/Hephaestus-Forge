# ADR-005. 보관함 시스템

- 상태: 기획 결정 반영 완료 (2026-12-21, 구현 전)
- 날짜: 2026-12-21
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-05 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 보관함은 활성 장비 1개 외에 장비 5개를 더 들고 있게 하는 회차 한정 공간이다(§2.1). 보관, 교체, 슬롯 이동, 보관 장비 판매, 자동 보관이 있다.
- 보관 한 번에 장비 위치, 신규 장비 생성, 강화 콤보가 함께 바뀐다(§4.5). 판매 후 보관은 판매 보상까지 한 처리 단위로 묶여 있다(§7.3).
- 기획서는 로컬에서 0.00초에 확정하고 0.2초(보관)·0.3초(교체) 연출을 하는 처리를 전제한다(§12.3, §12.5). §0은 모든 값 변경을 서버 RPC 한 트랜잭션으로 처리하도록 정했다(§0-3.2).
- 장비 데이터는 장비 기능이 소유한다(§0-3.4). 보관함은 별도 테이블 없이 `equipment_instances`의 위치 컬럼을 쓴다.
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
| 연동 | 보관 장비 개별·일괄 판매는 판매 기능의 `sell_equipment`(`stored`, `bulk`)를 그대로 쓴다. 보관함은 UI와 선택 상태만 맡는다 |
| 구현 | B04·B07 귀속 해제와 경고, +99 재장착 시 입력 정지, 보관함 이용 중 B02 정지 |
| 보류 (I-06) | 게임 진행 가능 여부 확인(§4.5-12, §6.6-12, §13.3, SYS-11) |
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

`storage_config` (1행) → `StorageConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int pk | 1 | |
| `slot_count` | int | 5 | 서버 검증과 UI 슬롯 수. 확장 미지원(§2.1) |
| `store_duration` | numeric | 0.2 | 클라이언트 전용 (§0-3.5, §12.2) |
| `swap_duration` | numeric | 0.3 | 클라이언트 전용 (§12.4) |
| `drag_return_duration` | numeric | 0.15 | 클라이언트 전용. 기획서 미정(§9.4), 임시값 |
| `drag_threshold_px` | int | 8 | 클라이언트 전용. 기획서 미정(§22), 임시값 |
| `is_placeholder` | boolean | true | 드래그 수치 2개가 임시값 |

- 보관·교체 연출의 세부 타임라인(§12.3, §12.5)은 연출 코드(Animation/Timeline)에 둔다. 테이블에는 총 시간만 둔다.
- 슬롯 단축키 매핑(1~5)은 `InputSystem_Actions`에 둔다. 테이블에 두지 않는다.

### 2.4 유저 데이터

보관함은 장비 기능의 `equipment_instances` 위치 컬럼을 사용한다(ADR-002 §2.4). 별도 보관함 테이블은 없다.

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `location` | text not null | `active` / `storage` |
| `slot_index` | smallint not null | `storage`이면 0~4, `active`이면 항상 0 |

- 제약: `unique (user_id, location, slot_index) deferrable initially deferred`. 활성 장비의 `slot_index`를 0으로 고정해 같은 제약이 "활성 장비 1개"(§2.2)도 지킨다. 교환은 트랜잭션 안에서 두 행을 바꾸므로 지연 검사가 필요하다.
- 체크 제약: `(location = 'active' and slot_index = 0) or (location = 'storage' and slot_index between 0 and 4)`.
- 같은 장비가 활성과 보관함에 동시에 있을 수 없다(§2.2, §17.4). 한 장비가 한 행이라 구조적으로 보장된다.
- 위치 컬럼 변경은 장비 내부 함수 `_equipment_move(p_user, p_equipment_id, p_location, p_slot_index)`로 한다. 판매로 장비를 지우면 슬롯이 빈다. 다른 장비는 당겨지지 않는다(§2.3).
- 장비 고유 ID, 최초 지급 단계, 최고 단계, 외형 진화·특수 강화 도전·파괴 보호 이력(§6.7, §15.2)은 장비 행에 있으므로 이동해도 그대로다.
- 새 회차(I-08): `start_new_run`이 장비 기능의 초기화로 `equipment_instances`를 지우면 보관함도 함께 빈다(§0-3.6). 보관함 전용 초기화는 없다.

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

```sql
store_equipment(p_request_id uuid, p_session_id uuid, p_slot_index int, p_sell_equipment_id uuid default null) returns jsonb
```

- 수동 보관(§4.5)과 판매 후 보관(§7.3)을 함께 처리한다. `p_sell_equipment_id`가 있으면 판매 후 보관이다.
- 처리 순서
  1. `rpc_requests`에 같은 요청 ID가 있으면 저장된 응답을 돌려준다(§0-3.3).
  2. `_run_assert_in_progress`.
  3. `p_slot_index`가 0~4인지 확인한다.
  4. 활성 장비를 `for update`로 잠그고 `_equipment_is_profitable(p_user, id)`로 `initial_level < current_level < 100`을 확인한다(§4.1).
  5. 판매 후 보관이면 대상 슬롯의 장비가 `p_sell_equipment_id`인지 확인하고 `_sell_core(auth.uid(), 'stored', array[p_sell_equipment_id])`를 호출한다. 판매 검증이 실패하면 전체를 롤백한다(§7.3 "판매 실패 시 보관 안 함").
  6. 일반 보관이면 대상 슬롯이 비었는지 확인한다.
  7. `_storage_store_active(auth.uid(), p_slot_index)` 호출.
  8. 응답을 `rpc_requests`에 저장하고 돌려준다.

#### 공개 RPC `swap_equipment`

```sql
swap_equipment(p_request_id uuid, p_session_id uuid, p_slot_index int, p_equipment_id uuid) returns jsonb
```

- `p_equipment_id`는 클라이언트가 확인 팝업에서 본 보관 장비 ID다. 슬롯의 장비가 바뀌었으면 `EQUIPMENT_CHANGED`로 실패한다(§6.6-5, §18 "처리 대상 장비가 변경됨").
- 처리 순서
  1. 요청 ID 확인, `_run_assert_in_progress`.
  2. 활성 장비와 대상 장비를 `for update`로 잠근다. 활성 장비가 `_equipment_is_profitable(p_user, id)`를 만족해야 한다(§6.2).
  3. `_buff_on_equipment_left`로 활성 장비의 B04·B07만 해제한다. `_equipment_move`로 활성 장비를 `storage, p_slot_index`로, 대상 장비를 `active, 0`으로 바꾼다.
  4. `_enhance_reset_combo(auth.uid())`로 콤보와 이전 장비의 입력 정지를 해제한다(§14.1). 새 활성 장비가 +99라면 같은 함수가 해당 ID로 입력 정지를 다시 설정한다. ‘최종 강화 도전’을 선택해야 강화할 수 있다(I-10).
  5. 신규 장비는 만들지 않는다(§6.1). 응답 저장 후 반환.

#### 공개 RPC `move_storage_slot`

```sql
move_storage_slot(p_request_id uuid, p_from_slot int, p_to_slot int) returns jsonb
```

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
| `result` | `action` | `store` \| `sell_and_store` \| `swap` \| `move` |
| `result` | `stored_equipment_id`, `slot_index` | 보관된 장비와 슬롯 |
| `result` | `new_equipment_id` | 신규 활성 장비 ID 또는 null |
| `result` | `is_combo_reset` | 콤보 초기화 여부 |
| `result` | `sale` | 판매 후 보관일 때 `_sell_core` 결과(판매 ADR 응답의 `result`와 같은 모양) |
| `state` | `active_equipment`, `storage` | 활성 장비와 슬롯 5칸 |
| `state` | `enhance` | 활성 장비 변경 시 콤보, `paused_equipment_id`, 다음 강화 `preview` |
| `state` | `buffs` | 활성 장비 변경 후 남은 효과 |
| `result` | `buff_events[]` | 보관·교체로 종료된 귀속 효과 |
| `state` | `currency`, `relics`, `shop` | 판매 후 보관일 때만 |

#### 실패 코드

| 코드 | 조건 |
| --- | --- |
| `RUN_NOT_IN_PROGRESS` | 회차가 진행 중이 아님 |
| `INVALID_SLOT_INDEX` | 슬롯 번호가 0~4가 아님 (§18 "존재하지 않는 슬롯") |
| `SAME_SLOT` | 이동 출발과 도착이 같음 |
| `ACTIVE_EQUIPMENT_NOT_FOUND` | 활성 장비가 없음 |
| `NOT_STORABLE` | 활성 장비가 `current_level <= initial_level`이거나 100강(§4.6, §6.2) |
| `LEVEL_NOT_STORABLE` | 100강 (방어용, I-09로 정상 흐름에서는 없음) |
| `SLOT_OCCUPIED` | 보관 대상 슬롯에 장비가 있음 |
| `SLOT_EMPTY` | 교체·이동 출발 슬롯이 비어 있음 (§18 "빈 슬롯 교체 요청") |
| `EQUIPMENT_CHANGED` | 교체 대상 또는 판매 대상이 슬롯의 장비와 다름 |
| 판매 실패 코드 | 판매 후 보관에서 `_sell_core`가 돌려준 코드를 그대로 전달 (ADR-003) |

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §17.2 수동 보관, 교체, 슬롯 이동 | 각 RPC 트랜잭션 하나 |
| §17.2 자동 보관 | `enhance_equipment` 트랜잭션 안의 `_storage_store_active`. 강화 결과와 함께 확정 |
| §17.2 보관 장비 판매, 일괄 판매 | `sell_equipment` 트랜잭션 (ADR-003) |
| §7.3, §17.2 판매 후 보관 통합 저장 | `store_equipment(p_sell_equipment_id)` 트랜잭션 하나 |
| §17.2 보관 취소, 드래그 취소, 팝업 열고 닫기 | RPC를 부르지 않는다 |
| §17.3 저장 제외(선택, 드래그, 팝업 상태) | 클라이언트 메모리에만 둔다 |
| §17.4 확정 후 연출, 강제 종료 복구 | 응답 `await` 후 연출. 재접속 시 `get_game_state`로 복원. 재시도는 같은 요청 ID(I-07) |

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
| Repository | `StorageRepository` | `store_equipment`, `swap_equipment`, `move_storage_slot` 호출과 응답 역직렬화 |

- 응답 반영: UseCase가 응답의 `state`를 `EquipmentManager`, `StorageManager`, `EnhanceManager`에 넘긴다. 판매 후 보관이면 `CurrencyManager`, `RelicManager`, `ShopManager`에도 넘기고, 판매 연출은 `SellManager`로 `SaleSummary`를 만들어 요청한다.
- 자동 보관 결과는 `EnhanceUseCase`가 강화 응답 안의 보관 결과를 `StorageManager`에 반영하고 `StorageEffectView`에 연출을 요청한다.
- 보관 장비 개별·일괄 판매 버튼은 판매 기능의 `SellStoredEquipmentUseCase`, `BulkSellUseCase`를 호출한다(ADR-003).
- 입력 잠금: `StorageState`가 `Requesting` 또는 `Animating`이면 강화, 판매, 보관, 교체, 드래그, 보관함 팝업, 상점, 유물, 목표 강화 설정 입력을 막는다(§12.7, §0-3.8). `Dragging` 중에는 강화와 판매 입력을 막는다(§9.2). 입력 예약은 하지 않는다.
- 입력 범위: 메인 화면과 상세 팝업은 다른 Action Map을 쓴다(§11). 팝업이 열린 동안 메인 화면의 강화·판매 입력을 막는다(§10.3).
- `InputSystem_Actions`에 `StorageSlot1`~`StorageSlot5`(숫자키), `Store`, `OpenStorage`(Tab) 액션을 추가한다.
- 응답 대기 중에는 입력만 막고, 응답을 받은 뒤 연출을 시작한다(보관 0.2초, 교체 0.3초는 응답 시점부터).
- RPC 실패는 I-07 팝업으로 처리한다. 검증 실패 코드(`NOT_STORABLE` 등)는 안내 문구를 띄우고 `get_game_state`로 상태를 다시 받는다.
- 참조 방향: `UI/Storage` → `Storage` UseCase → `StorageManager`, `EquipmentManager`, `EnhanceManager`, `SellManager`, `CurrencyManager`, `RelicManager`, `ShopManager` → 각 Domain. `StorageRepository`는 `StorageManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §5.5, §5.6 | 강화 결과 100강이면 엔딩 진입 분기 | 일반 강화 결과는 최대 99강. 분기에서 100강 경로를 빼고 99강 → 활성 장비 유지만 둔다 | I-09 |
| §5.7 | `+97 / 목표 +98 / 결과 +100 → 엔딩 진입` 행 | 이 행은 일어나지 않는다. 같은 입력은 결과 최대 +99 → 활성 장비 유지 | I-09 |
| §16.5 | `afterLevel >= 100`이면 `EnterEnding()` | 자동 보관 판정에서 100강 분기를 두지 않는다. 100강은 최종 강화 성공으로만 생기고, 그때 강화 RPC가 회차를 `cleared`로 바꾼다 | I-09, §0-3.7 |
| §4.2, §7.4, §18 | 100강 보관 불가, 엔딩 우선 | 서버에 `LEVEL_NOT_STORABLE` 방어 검사만 둔다. 클리어 후에는 `_run_assert_in_progress`가 먼저 막는다 | I-09 |
| §4.5-5, §6.5, §6.6-6 | 장비 귀속 일시 버프 제거와 경고 문구 | 기존 확인창에 실제 해제 대상만 표시한다. 취소·실패 시 보존한다 | 확정본 §3 |
| §4.5-12, §6.6-12, §13.3 | 게임 진행 가능 여부 확인 | 하지 않는다 | I-06 (SYS-11) |
| §4.5-9, §12.3, §12.5 | 0.00초에 확정·저장 후 연출 | RPC 응답을 기다린 뒤 연출. 대기 중 입력 잠금 | §0-3.6, I-03과 같은 방식 |
| §7.3 | 판매 후 보관을 하나의 처리 단위로 | `store_equipment`에 `p_sell_equipment_id`를 넘겨 한 트랜잭션으로 처리. 판매 계산은 `_sell_core`를 재사용 | 판매 규칙을 한곳에 둠 |
| §6.6-5, §18 | 확인 후 상태 재확인, 대상 변경 시 취소 | `swap_equipment`에 `p_equipment_id`를 넘겨 서버가 비교. 다르면 `EQUIPMENT_CHANGED` 후 상태 재수신 | 서버가 원본 |
| §15.1, §15.3 | `InventoryData.Slots` 배열 저장 | `equipment_instances.location`, `slot_index` 컬럼. 선택·드래그·팝업 상태는 저장하지 않음 | §0-3.4, §0-3.6 |
| §15.4 | `AutoStoreEquipment`, `SellAndStore` 등 클라이언트 기능 | 자동 보관은 강화 RPC 안의 `_storage_store_active`, 판매 후 보관은 `store_equipment` | 판정을 서버로 이동 |
| §17 | 로컬 저장 | Supabase RPC 트랜잭션만 사용 | §0-3.6, I-01 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 100강 도달 | 99강 최종 강화로만. 자동 보관 판정에 100강 분기 없음 | I-09 |
| 99강 도달·재장착 | 자동 보관·자동 판매 모두 하지 않고 강화 입력을 멈춘다. 수동 보관·교체·개별 판매(특별 경고)는 허용 | I-10, §5.5 |
| 보관·교체 응답 지연 | 응답을 기다린 뒤 연출. 대기 중 입력 잠금 | I-03 방식, §0-3.8 |
| B02 | 보관함 이용·교체 확인·보관 및 교체 연출 중 정지한다. 마지막 정지 사유 해제 후 재개한다 | 확정본 §3 |
| 네트워크 실패 | "재시도 / 타이틀로" 팝업, 같은 요청 ID로 재시도 | I-07 |
| 회차 종료 | 새 회차 시작 시 보관함은 장비와 함께 비워진다 | I-08 |
| 장비 귀속 버프 | 보관·교체로 떠난 장비의 B04·B07은 다시 꺼내도 복구하지 않는다. 보관 슬롯 이동에는 영향이 없다 | 확정본 §3 |
| 드래그 복귀 시간, 감지 거리 | 임시값(0.15초, 8px), `is_placeholder = true` | §22 구현안 |
| 판매 후 보관의 판매 보상 | 판매 기능 규칙 그대로(유물 효과, 에테르, 상점 자동 갱신 포함). 신규 장비 생성·콤보 초기화는 보관 쪽에서 한 번만 | §7.3, ADR-003 |

## 3. 결과

- 장점
  - 장비 복제와 유실이 구조적으로 막힌다. 장비 한 개가 한 행이고, 위치 유일성은 DB 제약이 지킨다(§17.4, §20.7).
  - 수동 보관과 자동 보관이 `_storage_store_active` 하나를 쓴다. 신규 장비 생성·콤보 초기화 규칙이 한곳에 있다.
  - 판매 후 보관이 한 트랜잭션이라 "판매만 되고 보관이 안 된" 상태가 생기지 않는다(§7.3).
- 단점
  - 보관·교체·슬롯 이동마다 네트워크 왕복이 생긴다. 슬롯 이동처럼 값이 안 바뀌는 조작도 RPC를 거친다.
  - 보관함 자체 테이블이 없어 장비 기능의 컬럼과 내부 함수에 의존한다. 구현 순서상 장비 다음, 강화 전이다(§0-3.9).
- 위험
  - 지연 검사 유일 제약(`deferrable initially deferred`)은 트랜잭션 끝에서 검사한다. 함수 안에서 일시적으로 위치가 겹쳐도 바로 실패하지 않으므로, 커밋 전에 오류가 나는 경우를 테스트로 확인한다.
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
