# ADR-006. 유물 시스템

- 상태: 기획 결정 반영 완료 (2026-12-21, 구현 전)
- 날짜: 2026-12-21
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-06 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 유물은 에테르로 상점에서 사서 5칸에 장착하는 회차 한정 성장 요소다(§2.1). 20종이 강화 확률·비용, 판매 수익, 파괴·하락 보호, 무료 강화, 성장, 충전, 인접 증폭에 영향을 준다(§8).
- 유물 효과는 강화와 판매 결과를 직접 바꾼다. §0은 모든 확률 판정과 유물 효과 계산을 서버가 하도록 정했다(I-02, §0-3.2). 그래서 유물 20종의 효과 로직이 Postgres 함수에 들어간다.
- 효과 처리 순서(§13.2)는 강화 RPC 흐름 안에 끼어 있다. 강화 비용 계산 전, 확률 계산 전, 결과 판정 후(보호), 결과 확정 후(소모·충전·성장)에 유물이 관여한다.
- 구매와 교체는 상점 화면에서 일어나고 상점 RPC `shop_purchase`가 처리한다(§0-3.4). 유물 기능은 장착, 제거, 반환액 계산을 내부 함수로 제공한다.
- R19 충전·증폭, 증폭 해제와 반환은 I-13·15를 따른다. R12는 버프 인터뷰 §2에 따라 골드를 실제로 지불한 강화만 센다.
- 상점 등장 확률은 유물 기획서 §4.3과 상점 기획서 §5.2가 다르다. 상점 기획서 표를 쓴다(I-11).

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 유물 20종 기획 데이터와 효과, 장착 슬롯 5칸, 중복 소유 방지, 위치 변경(드래그, 빈 슬롯 이동·교환) |
| 구현 | 인접 증폭(R15), 소모·충전·성장·주기 상태 관리, 파괴·하락 보호 슬롯 순서 판정, 긴급 무료 강화, 주기 무료 강화 |
| 구현 | 강화·최종 강화·판매용 효과 집계, 행동 후 상태 갱신과 소진 유물 제거, 교체 반환액 계산 |
| 구현 | 메인 슬롯 바, 상세 관리 팝업(R키), 툴팁, 종합 능력치, 인접 효과 미리보기, 획득·발동·보호·소멸 연출 |
| 연동 | 구매·교체 거래는 상점의 `shop_purchase`가 처리하고 유물 내부 함수(`_relic_equip`, `_relic_remove`, `_relic_refund_amount`)를 부른다 |
| 연동 | 등장 확률과 후보 추첨은 상점이 소유한다(상점 기획서 §5.2, I-11) |
| 보류 (I-06) | 긴급 무료 강화와 게임 오버 연동(§17.4, SYS-11) |
| 제외 | `RelicData` ScriptableObject에 수치 저장(§24.3), 로컬 저장(§26) → §0-3.5, §0-3.6으로 대체 |

### 2.2 도메인 모델

열거형 (`Relic/4.Domain/`)

```cs
public enum RelicGrade { Common, Rare, Legendary }
public enum RelicEffectType
{
    SuccessRate, GreatSuccessRate, SlipReduction, GreatFailReduction, BreakReduction, BreakRateAdd,
    CostReduction, CostIncrease, SaleBonus, SaleExtraChance, ExtraEther, AdditionalLevel,
    BreakProtectionUses, BreakProtectionCharge, BreakReplacement, DropProtectionChance,
    EmergencyFreeEnhance, PeriodicFreeEnhance, AdjacentAmplification,
    GrowthOnFail, GrowthOnBreak, ComboGreatSuccess, ComboAdditionalLevel
}
public enum RelicState { Idle, Dragging, Requesting, Animating }
```

- `RelicEffectType`은 `relic_effects.effect_type` 문자열(`snake_case`)과 1:1로 대응한다. 기획서 §24.3의 `Growth`는 실패 누적(`GrowthOnFail`)과 파괴 누적(`GrowthOnBreak`)으로, `ComboBonus`는 확률과 추가 상승 둘로 나눴다.

Domain 클래스 (순수 C#, 표시와 버튼 활성화 판단용, §0-3.2)

| 클래스 | 책임 |
| --- | --- |
| `RelicSlots` | 슬롯 5칸의 장착 상태, 첫 번째 빈 슬롯, 보유 여부, 가득 참 여부 |
| `AmplificationCalculator` | 슬롯별 증폭 배율 `min(3, 1 + Σ 인접 증폭률)`. 증폭 유물끼리는 서로 증폭하지 않고, 빈 슬롯은 건너뛰지 않는다(§10 R15, §12.2) |
| `RelicEffectResolver` | 기본 수치 × 증폭 배율로 유물별 현재 적용 수치 계산. 정수 효과는 반올림, 주기는 `max(1, Round(기본 ÷ 배율))`(§12.1~§12.3) |
| `RelicUsesCalculator` | 남은 횟수 `max(0, 현재 최대 - 누적 소모)`, 현재 최대 충전량(§18.2, §18.3) |
| `RelicRefundCalculator` | 교체 반환액(2.9의 공식). 상점 교체 팝업 표시용 |
| `RelicStatSummary` | 종합 능력치(§20.5) 합계: 성공·대성공 증가, 파괴 감소, 비용 감소, 추가 단계, 판매 배율, 보호 잔여 |
| `RelicMovePreview` | 이동 전후 배치로 증폭 연결과 수치 변화를 계산(§21.3). 데이터는 바꾸지 않는다 |
| `RelicTooltipBuilder` | 툴팁 문자열 값(기본 효과, 현재 수치, 증폭 전후, 남은 횟수, §20.4) |

- 반올림은 `MidpointRounding.AwayFromZero`, 계산은 `decimal`을 쓴다(§0-3.2, §25.5).
- 시너지 미리보기는 유물 시너지 기능의 Domain이 `RelicSlots`를 받아 계산한다. 유물 Domain은 시너지를 참조하지 않는다.

### 2.3 기획 데이터

`relic_config` (1행) → `RelicConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int pk | 1 | |
| `slot_count` | int | 5 | 확장 미지원(§2.1) |
| `refund_rate` | numeric | 0.5 | 교체 반환 비율(§6.1) |
| `max_amplify_multiplier` | numeric | 3.0 | 증폭 배율 상한(§12.2) |
| `protect_duration` | numeric | 0.5 | 파괴 방지 연출 시간. 클라이언트 전용(§23.7) |

`relic_grades` (3행) → `RelicGradeDto`

| 컬럼 | 타입 | 값 |
| --- | --- | --- |
| `grade` | text pk | `common` / `rare` / `legendary` |
| `name` | text | 일반 / 희귀 / 전설 |
| `color_hex` | text | `#929292` / `#34D5BF` / `#FFC542` (§3.3) |
| `acquire_duration` | numeric | 0.2 / 0.5 / 1.0. 클라이언트 전용(§23.3) |

- 등급별 등장 확률(§3.1, §4.3)은 넣지 않는다. 상점의 확률 테이블이 원본이다(상점 기획서 §5.2, I-11).

`relics` (20행) → `RelicDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `relic_id` | text pk | `R01`~`R20` |
| `name` | text | 유물 이름 |
| `grade` | text | `relic_grades.grade` 참조 |
| `price` | int | 구매 가격(에테르). R19만 10 |
| `category` | text | 효과 유형 표시명(§7) |
| `lore` | text | 세계관 설명 |
| `effect_text` | text | 기본 효과 설명(툴팁, 상세) |
| `asset_key` | text | 아이콘·전용 이펙트·사운드 조회 키(§0-3.5) |
| `sort_order` | int | 도감·목록 순서 |
| `is_placeholder` | boolean | I-05 |

`relic_effects` (유물별 1~3행) → `RelicEffectDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `relic_id`, `effect_index` | pk | 복합 키 |
| `effect_type` | text | 2.2 열거형의 `snake_case` |
| `value` | numeric | 기본 수치(확률은 0~1, 배율은 비율) |
| `cap` | numeric null | 최대 수치(성장 상한, 확률 상한) |
| `interval` | int null | 주기·성장 단위 횟수 |
| `amount` | numeric null | 최대 사용 횟수, 주기별 지급량, 확률형 보상 배율 |
| `initial` | int null | 최초 충전량 |
| `threshold` | int null | 발동 기준(R20 콤보 10) |
| `is_amplifiable` | boolean | R15 증폭 대상 여부 |
| `is_negative` | boolean | 부정적 효과 표시용. 증폭은 똑같이 받는다(§10 R15) |
| `applies_final` | boolean | 최종 강화 적용 여부(§19.3) |

- 효과 수치는 이 테이블에만 둔다. 효과 유형별 동작은 SQL 함수에 있고, C#은 같은 규칙을 표시용으로만 계산한다(§0-3.2).
- 효과 유형만으로 표현할 수 없는 동작(R08, R12, R18, R19, R20)은 SQL에서 `relic_id`별 분기로 처리한다. 수치는 여전히 이 테이블에서 읽는다.
- 등급별 성능 배율(§3.4)은 데이터를 만들 때만 쓴 기준이다. 실행 중에 다시 적용하지 않는다.

#### 유물 20종 효과 표

훅: **M** = `_relic_modifiers`(강화·최종 강화 효과 집계), **P** = `_relic_protect`(파괴·하락 보호), **A** = `_relic_after_action`(소모·충전·성장·제거), **S** = `_relic_modifiers(…, 'sell')`(판매 효과 집계). 최종은 최종 강화 적용 여부(§19.3).

| ID | 이름 | 등급 | 가격 | 효과 요약 | `relic_effects` 행 | 최종 | 훅 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| R01 | 행운의 청동 동전 | 일반 | 1 | 성공 확률 +5%p | `success_rate` value 0.05 | O | M |
| R02 | 견습공의 망치 | 일반 | 1 | 강화 비용 15% 감소 | `cost_reduction` value 0.15 | X | M |
| R03 | 상인의 저울 | 일반 | 1 | 판매 가격 +25% | `sale_bonus` value 0.25 | - | S |
| R04 | 불씨의 결정 | 일반 | 1 | 대성공 확률 +3%p | `great_success_rate` value 0.03 | X | M |
| R05 | 단단한 숫돌 | 일반 | 1 | 미끄러짐·대실패 각각 25% 상대 감소, 감소분은 일반 실패로 | `slip_reduction` 0.25, `great_fail_reduction` 0.25 | X | M |
| R06 | 대장장이의 부적 | 일반 | 1 | 파괴 확률 25% 상대 감소, 감소분은 일반 성공으로 | `break_reduction` value 0.25 | O | M |
| R07 | 불굴의 쐐기 | 일반 | 1 | 실패 5회마다 성공 +1%p, 최대 +10%p | `growth_on_fail` value 0.01, interval 5, cap 0.10 | O | M, A(성장) |
| R08 | 꺼지지 않는 불씨 | 일반 | 1 | 골드 부족 시 무료 강화 3회, 소진 시 소멸 | `emergency_free_enhance` amount 3 | X | M(무료 후보), A(소모·제거). 전용 분기 |
| R09 | 황금 집게 | 일반 | 1 | 20% 확률로 판매 골드 50% 추가 | `sale_extra_chance` value 0.20, amount 0.5 | - | S |
| R10 | 헤라클레스의 망치 | 희귀 | 4 | 대성공 추가 상승 +5 | `additional_level` value 5 | X | M |
| R11 | 아테나의 방패 | 희귀 | 4 | 파괴 확정 방지 5회, 소진 시 소멸 | `break_protection_uses` amount 5 | O | P, A(소모·제거) |
| R12 | 헤르메스의 날개 | 희귀 | 4 | 유료 강화 3회마다 무료 강화 1회 | `periodic_free_enhance` interval 3, amount 1 | X | M(무료 후보), A(진행·적립). 전용 분기 |
| R13 | 미다스의 손 | 희귀 | 4 | 판매 가격 +75%, 에테르 지급 판매 시 +2 | `sale_bonus` 0.75, `extra_ether` value 2 | - | S |
| R14 | 프로메테우스의 불꽃 | 희귀 | 4 | 실제 파괴마다 대성공 +3%p, 최대 +18%p | `growth_on_break` value 0.03, interval 1, cap 0.18 | X | M, A(성장) |
| R15 | 공명의 수정 | 희귀 | 4 | 좌우 1칸 유물 수치 효과 +75%, 최대 3배 | `adjacent_amplification` value 0.75 | O | M·P·A·S 전체(배율 계산) |
| R16 | 운명의 실타래 | 희귀 | 4 | 미끄러짐·대실패 하락 75% 확률 무효화 | `drop_protection_chance` value 0.75, cap 1.0 | X | P(하락, 서버 난수) |
| R17 | 제우스의 번개 | 전설 | 8 | 대성공 +20%p, 추가 상승 +10, 파괴 +7.5%p | `great_success_rate` 0.20, `additional_level` 10, `break_rate_add` 0.075(부정) | X | M |
| R18 | 헤파이스토스의 심장 | 전설 | 8 | 강화 5회마다 파괴 보호 1 충전, 최초 2, 최대 3 | `break_protection_charge` interval 5, amount 1, initial 2, cap 3 | O(사용만) | P, A(사용·충전). 전용 분기 |
| R19 | 하데스의 계약서 | 전설 | 10 | 파괴를 현재 단계 20% 하락으로 대체(장비당 1회), 비용 +45% | `break_replacement` value 0.20, interval 10, amount 1, initial 1, cap 1, `cost_increase` 0.45(부정) | X | M(비용), P, A(사용·충전·장비 기록). 전용 분기 |
| R20 | 크로노스의 모래시계 | 전설 | 8 | 콤보당 대성공 +2%p(최대 +30%p), 10콤보 이상 추가 상승 +6 | `combo_great_success` value 0.02, cap 0.30, `combo_additional_level` value 6, threshold 10 | X | M(콤보 인자). 전용 분기 |

- 증폭 적용 범위(각 유물 상세 명세의 "증폭 적용" 행)는 `is_amplifiable`로 표현한다. R07·R14는 증가량과 상한을 증폭하고 성장 단위 횟수(5회, 1회)는 증폭하지 않는다. R12·R18·R19는 주기, 지급량, 최대·최초 충전량을 증폭한다(§12.2). R20의 콤보 기준 10은 증폭하지 않는다. R19의 하락 비율 20%는 증폭하지 않는다(2.9).
- 증폭 예시(배율 1.75): R01 +8.75%p, R11 최대 9회, R12 주기 2·지급 2, R13 +131.25%·에테르 4, R17 +35%p·+18단계·+13.125%p, R18 주기 3·지급 2·최대 5, R19 주기 6·최대 2·비용 +78.75%(§10~§11 예시와 같음).

### 2.4 유저 데이터

`user_relics` (유물 소유, 회차 데이터)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `id` | uuid pk | 유물 인스턴스 ID |
| `user_id` | uuid | `auth.users` 참조 |
| `slot_index` | smallint | 0~4 |
| `relic_id` | text | `relics` 참조 |
| `purchase_price` | int | 실제 구매 가격 |
| `consumed_uses` | int | 누적 소모 횟수(R08, R11) |
| `current_charges` | int | 현재 충전량(R18, R19) |
| `trigger_progress` | int | 주기 진행 횟수(R12, R18, R19) |
| `growth_count` | int | 누적 성장 기록(R07 실패 수, R14 파괴 수) |
| `free_stock` | int | R12가 적립한 무료 강화 수 |
| `free_stock_order` | bigint null | R12 적립분이 0에서 양수가 될 때 기록하는 공통 획득 순서. 모두 쓰면 비운다(ADR-009 §2.1) |
| `acquired_at` | timestamptz | |

- 제약: `unique (user_id, slot_index) deferrable initially deferred`(위치 교환용), `unique (user_id, relic_id)`(중복 소유 방지, §2.2), `check (slot_index between 0 and 4)`.
- `growth_count`는 상한까지만 센다. R07은 `interval × cap ÷ value` = 50회, R14는 6회.
- 기획서 §24.2의 `IsActive`, `IsPendingRemoval`은 두지 않는다. 장착된 행은 모두 활성이고, 소진 유물은 같은 트랜잭션에서 행을 지운 뒤 응답의 `removed`로 소멸 연출을 알린다.

`user_relic_contract_uses` (R19 장비별 사용 기록, 회차 데이터)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `user_id`, `equipment_id` | pk | `equipment_id`는 `equipment_instances` 참조, `on delete cascade` |
| `used_at` | timestamptz | |

- 기록은 장비 기준이라 R19를 제거하고 다시 사도 유지된다. 보관·교체 후에도 유지된다(§11 R19).

- RLS: 두 테이블 모두 자기 행 `select`만 허용(§0-3.6).
- 새 회차(I-08): `start_new_run`이 `_relic_reset_run(p_user)`을 불러 두 테이블의 행을 지운다.

### 2.5 서버 RPC / 내부 함수

#### 공개 RPC `move_relic`

```sql
move_relic(p_request_id uuid, p_session_id uuid, p_from_slot int, p_to_slot int) returns jsonb
```

- 처리 순서
  1. 요청 ID 확인(§0-3.3), `_run_assert_in_progress`.
  2. 두 슬롯이 0~4이고 다른지, 출발 슬롯에 유물이 있는지 확인한다.
  3. 도착 슬롯이 비었으면 이동, 유물이 있으면 교환한다(§21.1).
  4. `_relic_recalculate(auth.uid())`로 충전량을 새 최대치로 깎는다.
  5. 누적 소모, 성장, 진행 횟수, 적립 무료 강화는 바꾸지 않는다(§21.2). 최초 충전량을 다시 주지 않는다(§18.3).
- 실패 코드: `STALE_STATE`, `RUN_NOT_IN_PROGRESS`, `INVALID_SLOT_INDEX`, `SAME_SLOT`, `SLOT_EMPTY`.

#### 내부 함수 `_relic_amplify_multipliers`

```sql
_relic_amplify_multipliers(p_user uuid) returns table(slot_index int, multiplier numeric)
```

- 증폭 유물(`adjacent_amplification`)이 아닌 유물마다 `least(max_amplify_multiplier, 1 + Σ 좌우 1칸 증폭 유물의 value)`. 증폭 유물 자신은 1.
- 다른 모든 유물 함수가 이 결과로 현재 수치를 만든다. 정수 수치는 `round(numeric)`, 주기는 `greatest(1, round(interval / multiplier))`.

#### 내부 함수 `_relic_modifiers`

```sql
_relic_modifiers(p_user uuid, p_context text, p_combo int default 0) returns jsonb
```

- `p_context`는 `enhance`, `final_enhance`, `sell`, `equipment_create` 중 하나다. 최종 강화는 `applies_final = true`인 효과만 모은다. 신규 장비에는 `initial_level_bonus`를 반환한다. 현재 R01~R20에는 시작 단계 보너스가 없어 0이다.
- 반환 (`enhance`, `final_enhance`)

| 필드 | 출처 | 강화 쪽 사용 |
| --- | --- | --- |
| `success_add` | R01 + R07 성장 | 성공 확률 %p 합연산(§12.4) |
| `great_success_add` | R04 + R14 성장 + R17 + R20 | 대성공 확률 %p 합연산 |
| `slip_reductions[]`, `great_fail_reductions[]` | R05 | 상대 감소, 감소분은 일반 실패로 |
| `break_reductions[]` | R06 | 상대 감소, 감소분은 일반 성공으로 |
| `break_add` | R17 | 파괴 확률 %p |
| `cost_reductions[]`, `cost_increases[]` | R02, R19 | `max(0.2, Π(1-r)) × Π(1+i)` (§12.5) |
| `additional_level` | R10 + R17 + (콤보 ≥ 10이면 R20) | 대성공 상승량에 합산(§12.7) |
| `free_sources[]` | R12(`free_stock > 0`), R08(남은 횟수 > 0) | 무료 강화 선택(2.9) |
| `applied[]` | 효과를 준 유물 `relic_id`, `slot_index`, `multiplier` | 연출용 |

- 반환 (`sell`): `sale_bonuses[]`(R03, R13), `extra_chances[]`(R09: 확률, 보상 배율), `extra_ether`(R13), `consumable_sales[]`(현재 해당 유물 없음). 판매 쪽 사용법은 ADR-003.
- 상한(성공 95%, 파괴 20%, 최종 강화 파괴 최소 5%, 비용 감소 80%, 판매 3배)과 확률 재분배는 호출하는 강화·판매 쪽이 마지막에 적용한다(§12.1 "최종 상한은 마지막에").
- 강화 시 `_synergy_active(p_user)` 결과를 별도의 `synergy` 필드에 넣는다. 위 유물 수치에는 시너지 보정을 합치지 않는다. 강화가 이 스냅샷을 `_synergy_apply`에 넘겨 한 번만 반영한다. 현재 S01~S06에는 판매 효과가 없다.
- R20은 `p_combo`(판정 직전 콤보)로 계산한다(§11 R20).
- 이 함수는 상태를 바꾸지 않는다. 같은 값을 강화 미리보기(다음 시도 확률·비용, §0-3.2)에도 쓴다.

#### 내부 함수 `_relic_protect`

```sql
_relic_protect(p_user uuid, p_kind text, p_equipment_id uuid, p_level int, p_is_final boolean) returns jsonb
```

- 강화 RPC가 결과가 파괴(`p_kind = 'break'`) 또는 미끄러짐·대실패(`'drop'`)일 때 부른다(§13.2-10).
- `break`: 슬롯 0번부터 차례로 보고 처음 유효한 보호 하나만 고른다(§16.2).
  - R11: 남은 횟수 > 0 → `full`.
  - R18: 충전량 > 0 → `full`.
  - R19: `p_is_final = false`, `p_level < 99`, 충전량 > 0, `user_relic_contract_uses`에 이 장비가 없음 → `replace_drop`, `drop_level = max(1, round(p_level × 0.2))`.
  - `p_is_final = true`이면 `applies_final`인 R11, R18만 본다.
- `drop`은 미끄러짐·대실패에만 쓴다. S04가 활성이면 강화가 R16 추첨을 생략하고 시너지 `resolve`에서 확정 방어한다. 그 외에는 R16의 증폭 후 확률을 1로 제한해 한 번 판정한다. 성공하면 `drop_nullify`다. R19 대체 하락은 대상에서 제외한다. S04와 R16이 모두 막지 못하고 안전 구간을 반영해도 실제 하락이 남을 때만 B08을 사용한다.
- 반환: `{ "protected": bool, "relic_id", "slot_index", "type": "full"|"replace_drop"|"drop_nullify", "drop_level" }`.
- 상태는 바꾸지 않는다. 사용 차감은 `_relic_after_action`이 결과를 받아 한다.

#### 내부 함수 `_relic_after_action`

```sql
_relic_after_action(p_user uuid, p_context text, p_payload jsonb) returns jsonb
```

- `enhance` 입력은 `is_final`, `result`(`great_success`/`success`/`failure`/`slip`/`great_failure`/`destroy`), `is_real_break`, `equipment_id`, `protection`, `drop_prevented`, `preserve_protection`, `free_source`, `paid_gold`(환급 전 실제 지불액)다. `protection`은 `_relic_protect` 결과 또는 null이다. S04·R16·B08 중 하나가 막으면 `drop_prevented`가 참이다. `preserve_protection`은 S03 미소모 판정 결과다. `free_source`는 `final_enhance`/`R12`/`SB02`/`R08`/null 중 하나다.
- 처리 (§13.2-12~15, 좌측 슬롯부터)

| 유물 | 처리 |
| --- | --- |
| R07 | 결과가 `failure`·`slip`·`great_failure`이고 `drop_prevented = false`이면 `growth_count + 1`(§15.1) |
| R14 | `is_real_break`이면 `growth_count + 1`. 최종 강화의 실제 파괴도 센다(§19.3) |
| R08 | `free_source = 'R08'`이면 `consumed_uses + 1`. 실패·파괴여도 강화가 진행됐으면 차감(§17.3) |
| R11 | 보호에 쓰이고 `preserve_protection = false`이면 `consumed_uses + 1` |
| R18 | 보호에 쓰이고 `preserve_protection = false`이면 `current_charges - 1`. 미소모 여부와 무관하게 일반 강화 시 `trigger_progress + 1`, 주기에 도달하면 최대치까지 충전 후 진행 0 |
| R19 | 보호에 쓰였으면 `current_charges - 1`, `user_relic_contract_uses`에 장비 추가. 충전은 R18과 같은 방식 |
| R12 | `free_source = 'R12'`이면 적립분만 1회 차감한다. `paid_gold > 0`인 강화만 `trigger_progress + 1`하고 주기에 도달하면 적립 후 진행도를 0으로 만든다. 무료 강화 4종은 모두 진행도를 유지한다 |

- 강화에서는 시너지 `commit` 뒤에 이 함수를 호출한다. 이번 행동에서 사용해 소진된 R08·R11을 제거하고 슬롯은 비워 둔다. 이후 활성 시너지를 다시 계산한다. 이번 행동에서 지급한 일회성 효과는 유지한다(시너지 §10.2).
- 주기 도달 판정은 이 함수에서만 한다. 위치 변경으로 주기가 줄어도 다음 강화 때 한 번만 지급한다(§12.3).
- `sell` 페이로드: 장비별 적용 내역. 현재 소모성 판매 유물이 없어 바뀌는 상태가 없다(ADR-003 2.8).
- 반환: `changed[]`(바뀐 유물 행), `removed[]`(`relic_id`, `slot_index`, `reason`), `events[]`(연출용: `growth`, `charge`, `consume`, `protect`, `free_enhance`).

#### 상점용 내부 함수

`shop_purchase`(상점 소유)가 구매·교체 한 거래(§5.2, §5.3, §6) 안에서 부른다.

| 함수 | 동작 |
| --- | --- |
| `_relic_refund_amount(p_user, p_slot_index) returns int` | 2.9의 반환 공식. 빈 슬롯이면 0 |
| `_relic_remove(p_user, p_slot_index, p_reason) returns jsonb` | 행과 성장·적립 기록을 삭제하고 제거 정보를 반환한다. 교체(`replace`) 중에는 최종 장착까지 `_relic_recalculate`를 미룬다. |
| `_relic_equip(p_user, p_relic_id, p_slot_index, p_price) returns jsonb` | 보유 중이면 `RELIC_ALREADY_OWNED`. `p_slot_index`가 null이면 첫 번째 빈 슬롯, 없으면 `RELIC_SLOT_FULL`. 행 생성 후 초기 상태 설정, `_relic_recalculate` 호출 |

- 초기 상태: 소모·성장·진행·적립 0. R18·R19 충전량은 장착한 슬롯의 배율로 `least(현재 최대, round(initial × 배율))`(§11 R18 "구매 시점 기준").
- 반환액 계산, 에테르 증감(`min(999, 보유 + 반환 - 가격)`, §6.5), 구매 가능 판정, 구매 실패 시 롤백은 `shop_purchase`가 한다. 에테르는 재화 내부 함수로만 바꾼다.

#### 그 밖의 내부 함수

| 함수 | 동작 |
| --- | --- |
| `_relic_recalculate(p_user)` | 배치가 바뀐 뒤 R18·R19의 `current_charges`를 새 최대 충전량으로 깎는다. 소모성은 지우지 않는다(2.9) |
| `_relic_reset_run(p_user)` | `user_relics`, `user_relic_contract_uses` 삭제. `start_new_run`이 호출 |

#### 응답 (`move_relic`, §0-3.3 공통 형식)

| 위치 | 필드 | 설명 |
| --- | --- | --- |
| `result` | `from_slot`, `to_slot`, `is_swapped` | 이동 결과 |
| `state` | `relics[]` | 2.4 컬럼 + 서버가 계산한 `multiplier`, `max_uses`, `max_charges`, `interval` |
| `state` | `enhance` | 다음 강화 확률·비용(배치 변경으로 수치가 바뀜) |
| `state` | `synergy`, `buffs` | 재배치 후 활성 시너지와 일시 효과 |

- 강화·판매 응답에도 `state.relics`와 `result.relic_events`(위 `events`, `removed`)를 넣는다. 형식은 이 표와 같다.

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §26.2 유물 구매, 교체 | `shop_purchase` 트랜잭션 하나(상점) |
| §26.2 위치 변경 | `move_relic` 트랜잭션 |
| §26.2 소모, 보호 발동, 충전, 성장, 소멸 | 그 행동(`enhance_equipment`, `sell_equipment`)의 트랜잭션 안에서 `_relic_after_action`으로 확정 |
| §26.2 "하나의 처리 단위로 저장" | 강화·판매 RPC 하나 = 트랜잭션 하나 (§0-3.2) |
| §26.2 툴팁, 드래그 미리보기, 팝업 | RPC를 부르지 않는다 |
| §26.3 확정 후 연출, 강제 종료 시 횟수 복구 안 함 | 응답 `await` 후 연출. 재접속 시 `get_game_state`로 복원하고 증폭·시너지는 서버가 원본 데이터로 다시 계산 |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `RelicSlotBarView` | 메인 화면 슬롯 5칸: 아이콘, 등급 테두리, 남은 횟수, 충전량, 증폭 표시, 인접 연결, 시너지 표시(§20.1) |
| UI | `RelicSlotView` | 슬롯 하나의 표시와 클릭(상세 팝업 열기) |
| UI | `RelicDetailPopup` | R키·버튼·슬롯 클릭으로 열기. 상세 정보, 종합 능력치(§20.2, §20.3, §20.5) |
| UI | `RelicTooltipView` | 마우스 툴팁(§20.4) |
| UI | `RelicDragController` | 드래그·드롭, 인접 효과 미리보기, 잘못된 드롭 복귀(§21) |
| UI | `RelicEffectView` | 획득(등급별 0.2/0.5/1.0초), 발동, 파괴 방지(0.5초), 소멸 연출(§23) |
| UI | `RelicAssetCatalog` | ScriptableObject. `asset_key` → 아이콘, 전설 전용 이펙트, 사운드(§0-3.5, `Assets/07_Data/`) |
| UseCase | `MoveRelicUseCase` | 위치 변경 흐름: RPC → 결과 반영 |
| UseCase | `GetRelicMovePreviewUseCase` | 드래그 중 이동 전후 수치 비교 |
| UseCase | `GetRelicSummaryUseCase` | 종합 능력치, 툴팁 값 |
| UseCase | `GetRelicReplacePreviewUseCase` | 교체 대상의 반환액, 사라지는 성장량, 바뀌는 증폭 효과. 상점 교체 팝업이 호출(§22.1) |
| Manager | `RelicManager` | 기획 DTO와 유저 유물 상태 보관, `RelicState` 관리, Domain 호출, `RelicRepository` 호출, 서버 상태 반영 |
| Domain | 2.2의 클래스와 DTO | `RelicConfigDto`, `RelicGradeDto`, `RelicDto`, `RelicEffectDto`, `UserRelicDto`, `RelicEventDto`, `MoveRelicResponseDto` |
| Repository | `RelicRepository` | `move_relic` 호출과 응답 역직렬화 |

- `RelicAssetCatalog`는 Unity 에셋 참조라 Domain에 둘 수 없다. UI 폴더(`UI/Relic/`)에 둔다. MonoBehaviour가 아니라 ScriptableObject다.
- 강화·판매 응답의 `relic_events`는 `EnhanceUseCase`, 판매 UseCase가 `RelicManager`에 상태를 반영한 뒤 `RelicEffectView`에 넘긴다. 일반 효과 연출은 강화·판매 연출 안에서 동시에 재생하고, 파괴 방지만 별도 입력 잠금을 쓴다(§23.9).
- 표시 수치(툴팁, 종합 능력치)는 응답의 `multiplier`, `max_uses`, `max_charges`를 우선 쓴다. Domain 계산은 미리보기에만 쓴다(§12.1 "표시 수치와 실제 수치 일치").
- 입력 잠금: `RelicState`가 `Requesting` 또는 `Animating`이면 강화, 판매, 보관함, 상점, 유물 입력을 막는다. 강화·판매 연출 중에는 유물 드래그를 막는다(§21.1, §0-3.8). 상세 팝업이 열린 동안 강화·판매 입력을 막는다(§20.2).
- `InputSystem_Actions`에 `OpenRelic`(R키) 액션을 추가한다.
- RPC 실패는 I-07 팝업으로 처리하고, 드래그한 유물은 원래 슬롯으로 되돌린다.
- 참조 방향: `UI/Relic` → `Relic` UseCase → `RelicManager`, `EnhanceManager` → 각 Domain. `RelicRepository`는 `RelicManager`만 부른다. 상점 UseCase가 `RelicManager`를 쓰는 것은 허용(§0-3.1).

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §4.3 | 회차 최고 기록별 등장 확률 초기안 | 쓰지 않는다. 상점 기획서 §5.2 표를 상점이 소유 | I-11 |
| §4.2 | 도감 해금 효과로 등장 확률 증가 | ADR-010 가중치 보너스를 다음 상품 생성에 적용 | ADR-010 |
| §5.2, §5.3, §25.1 | 유물 시스템의 구매·교체 처리 | 상점 RPC `shop_purchase`가 처리. 유물은 내부 함수만 제공 | §0-3.4 |
| §13.2-3 | 버프 효과 확인 | R15는 인접 유물에만 적용한다. 강화에서 증폭된 유물·시너지·버프 효과를 한 번씩 반영한다 | ADR-009 §2.4 |
| §13.2 | 유물이 강화 처리 순서 전체를 관리 | 강화 RPC가 순서를 갖고, 유물은 M·P·A 훅 함수 세 개로 끼어든다 | 강화 판정의 원본을 한곳에 |
| §14.3 | 연쇄 발동 최대 1단계 | 현재 20종 중 다른 유물을 발동시키는 효과가 없다. R12 자기 순환만 2.9 규칙으로 막고, 일반 연쇄 처리 장치는 만들지 않는다 | 해당 사례 없음 |
| §17.4 | 긴급 무료 강화 가능 시 게임 오버 방지 | 게임 오버 판정이 보류라 구현하지 않는다. `free_sources`는 판정 기획서가 나오면 쓴다 | I-06 |
| §24.1, §24.3 | `RelicData` ScriptableObject에 수치와 아이콘 | 수치는 Supabase `relics`, `relic_effects`. 에셋은 `asset_key` 카탈로그 | §0-3.5 |
| §24.2 | `IsActive`, `IsPendingRemoval` 저장 | 저장하지 않음. 소진은 트랜잭션 안에서 행 삭제 | 2.4 |
| §26 | 로컬 저장 | Supabase RPC 트랜잭션만 사용 | §0-3.6, I-01 |
| §23.4 | 0.00초 구매 확정 후 연출 | `shop_purchase` 응답 후 연출 | §0-3.6 |
| §30.2 | 장비 시스템이 R19 사용 이력 관리 | 유물 소유 `user_relic_contract_uses`에 둔다. 장비 삭제 시 cascade | 장비 테이블에 유물 전용 컬럼을 넣지 않기 위해 |

### 2.9 세부 규칙과 결정 근거

| 규칙 | 결정 | 출처 |
| --- | --- | --- |
| 확률 판정 | R09 추가 보상, R16 하락 무효, 대성공 `Random(2,5)` 등 모든 난수는 서버 | I-02 |
| 100강 도달 | 일반 강화·대성공은 최대 99강(§12.7). 초과 상승분은 사라짐 | I-09 |
| R12 카운트 | 골드 지불만 집계한다. 대성공 환급은 집계를 취소하지 않는다. 재접속해도 `free_stock`과 `trigger_progress`를 유지한다 | 확정본 §2 |
| R19 충전 | 장비당 최초 1회 + 충전 방식. 최초 1, 최대 1, 강화 10회마다 +1. 등급 배율은 적용하지 않음 | I-13, §11 R19 권장안 |
| 증폭 해제 시 | 유물은 사라지지 않는다. 충전량은 새 최대치로 깎는다. 소모성은 `max(0, 새 최대 - 누적 소모)`가 0이어도 남고, 다시 증폭되면 쓸 수 있다 | I-13, §18.2 |
| 증폭 소모성 반환 | 기본 최대 횟수로 계산: `floor(P × 0.5 × max(0, 기본 최대 - 누적 소모) ÷ 기본 최대)`. 지속형은 `floor(P × 0.5)` | I-13, §6.3 권장안 |
| 소진 유물 반환 | 행이 없으므로 반환 없음 | §6.1 |
| 무료 강화 우선순위 | 최종 강화 → R12 적립분 → SB02 → 골드 결제 → 골드 부족 시 R08. 무료 원천은 하나만 소비한다 | 확정본 §2 |
| 보호 판정 | 좌측 슬롯부터 첫 유효 보호 하나만 발동, 나머지는 소모하지 않음 | §16.2 |
| R16 대상 | 미끄러짐·대실패만. 파괴와 R19 대체 하락은 제외 | §10 R16 권장안 |
| 같은 확률 효과 | 같은 조건·같은 보상이면 확률 합산 후 1회 판정, 상한 100% | §14.1 |
| 정수 효과 반올림 | `round(numeric)` (0.5 이상 올림) | §0-3.2, §12.1 |
| 최종 강화 | R01, R06, R07, R11, R15, R18만 적용. 최종 강화는 R12·R18·R19 주기 진행을 올리지 않는다 | §19.3, §27 |
| R18 최초 충전 | 장착 슬롯의 배율로 계산. 위치 변경으로 다시 주지 않음 | §11 R18, §18.3 |
| R19 하락 비율 | 증폭해도 20%로 고정한다. 비용 증가율과 충전 관련 수치만 증폭한다 | I-15, §11 |
| 회차 종료 | 새 회차 시작 시 유물, 성장, R19 사용 기록 초기화 | I-08 |
| 네트워크 실패 | "재시도 / 타이틀로" 팝업, 같은 요청 ID로 재시도 | I-07 |

## 3. 결과

- 장점
  - 유물 효과, 확률, 소모 횟수를 조작할 수 없다. 강제 종료나 재시도에도 소모·충전이 한 번만 적용된다(§26.3).
  - 효과 수치가 테이블에 있어 밸런스 변경이 데이터 수정으로 끝난다. 증폭은 항상 원본 수치에서 다시 계산해 중복 적용이 생기지 않는다(§12.1).
  - 강화·판매가 유물을 훅 함수 세 개(M, P, A)로만 만난다. 유물을 추가해도 강화 RPC의 흐름은 그대로다.
- 단점
  - 20종의 효과가 SQL과 C#(표시용)에 두 번 구현된다. 응답에 서버 계산 수치를 넣어 표시 차이를 줄이지만, 미리보기(드래그, 교체 비교)는 C# 값이다.
  - `relic_id`별 분기(R08, R12, R18, R19, R20)는 데이터만으로 바꿀 수 없다. 이 유물들의 동작 변경은 마이그레이션이 필요하다.
  - 강화 RPC가 `_relic_modifiers`, `_relic_protect`, `_relic_after_action`을 모두 불러 강화 1회의 서버 처리량이 늘어난다.
- 위험
  - R17·R20 등으로 대성공 확률이 크게 오를 때 강화 ADR §2.5의 차감 순서와 확률 상한을 함께 검증한다(I-14).
  - 미리보기(C#)와 서버 결과가 다르면 교체 팝업의 반환액이나 능력치 비교가 실제와 달라질 수 있다. 서버 결과를 따르고 상태를 다시 받는다(§0-3.2).

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 긴급 무료 강화와 게임 오버 | `free_sources`로 진행 가능 판정 | 게임 진행 (SYS-11) |
| 성공·대성공·파괴 확률 상한 검증 | I-14 적용 후 각 확률이 음수가 되지 않고 합계가 100%인지 확인 | 통합 테스트 |
| 유물 수치 확정 | `relic_effects` 값 교체, `is_placeholder = false` | 프로토타입·QA |
| 연출 세부 시간 | 획득·보호·소멸 타임라인 | 게임필 테스트 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 최종 상점 상품 등장으로 발견하고 최초 구매 확정으로 등록한다. 발견은 수집률에 넣지 않고 구매·교체 거래 실패는 등록과 보상을 롤백한다. 제거·소진·재구매·새 회차에도 등록은 유지한다.
- 등급별 희귀/전설 가중치는 일반 2/1, 희귀 3/2, 전설 4/5다. 도감은 등록 가중치로 최대 +10%p/+5%p를 계산하고 상점이 다음 상품 생성부터 반영한다. R15 증폭은 이 성장에 적용하지 않는다. 상세 효과·가격·증폭 정보는 기존 유물 데이터를 재사용한다.
