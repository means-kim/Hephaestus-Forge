# ADR-007. 유물 시너지 시스템

- 상태: 기획 결정 반영 완료 (2026-12-21, 구현 전)
- 날짜: 2026-12-21
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-07 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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

- 시너지는 정해진 유물 3개를 모두 장착하면 자동으로 켜지는 추가 효과다. 6종(S01~S06)이 있고 최대 2종이 동시에 켜진다(§2.1, §7.2).
- 시너지 효과는 대부분 강화 판정 안에서 쓰인다. 성공·대성공·파괴 확률 보정, 성공 상한 98%, 하락 방어, 보호 횟수 미소모, 콤보 유지, 파괴 장비 계승이 있다(§4.1, §5). §0은 모든 확률 판정과 시너지 효과 계산을 서버가 하도록 정했다(I-02).
- 시너지는 "다음 강화 1회" 효과 4종(SB01~SB04)을 남긴다(§9.4). 같은 플레이에서 이 효과는 시너지가 꺼져도 유지되고, 그중 SB04는 장비에 귀속된다(§9.5).
- 발견·완성 기록은 회차가 바뀌어도 남는 영구 데이터다(§12.4, §18.2). 최초 등록 보상은 ADR-010에 따라 다음 회차 시작 에테르에 반영한다.
- 버프 인터뷰 §3·5·8에서 보장 효과와 확률 증가의 소비 순서 및 재접속 초기화 범위를 확정했다.

## 2. 결정

### 2.1 범위

| 구분 | 항목 |
| --- | --- |
| 구현 | 시너지 6종 데이터, 장착 유물 기준 자동 활성화·해제, 복수 시너지 동시 적용(§2, §7, §8) |
| 구현 | S01~S06 효과 전부, 최종 강화 예외(§11), 소모성 유물 소멸 시 "행동 시작 시점 기준" 처리(§10) |
| 구현 | 일회성 효과 SB01~SB04 지급·갱신·소비·귀속 규칙(§9.4, §9.5) |
| 구현 | 발견·완성 기록 저장(§12), 상점 완성 가능 표시와 교체 미리보기용 계산(§13), 메인 화면·유물 팝업 표시(§14), 완성·이중 시너지·발동 연출(§15) |
| 구현 | SB04·B05와 SB01·SB03의 소비 조합, SB02 우선순위와 재접속 초기화(확정본 §2~3) |
| 보류 (I-06) | 무료 강화 기회의 게임 오버 판정 반영(SYS-11) |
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

`synergies` (6행) → `SynergyDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `synergy_id` | text pk | `S01`~`S06` |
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
| `id` | int pk | |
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

`user_synergy_records` (영구, `start_new_run`이 지우지 않는다, §0-3.6)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `user_id` | uuid | pk 1 |
| `synergy_id` | text | pk 2 |
| `is_discovered` | boolean | 정보 공개(§12.1) |
| `has_completed` | boolean | 1회 이상 완성(§12.2) |
| `is_new` | boolean | 최초 도감 등록 시 true. 도감 카테고리 진입 시 소유 함수로 해제 |
| `has_received_reward` | boolean | 도감 최초 등록 보상 처리 완료. 해당 구매 트랜잭션에서 true로 설정(ADR-010) |
| `first_discovered_at`, `first_completed_at` | timestamptz null | |
| `last_activated_at` | timestamptz null | 마지막으로 꺼짐 → 켜짐이 된 시각 |

- §16.2의 `IsCompletedThisRun`은 저장하지 않는다. `last_activated_at >= user_runs.started_at`이면 이번 회차에 완성한 것으로 본다.

`user_pending_effects` (플레이 세션 데이터, §9.4)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `user_id` | uuid | pk 1 |
| `effect_id` | text | pk 2. `SB01`~`SB04`. 같은 효과는 한 행만 있어 누적되지 않는다(§9.4 중첩 규칙) |
| `source_synergy_id` | text | 지급한 시너지 |
| `effect_type` | text | |
| `value` | numeric(10,4) | 지급 시점 수치 |
| `remaining_uses` | int | 항상 1. 같은 효과를 다시 받으면 1로 갱신 |
| `owner_type` | text | `player` / `equipment` |
| `equipment_instance_id` | uuid null | SB04만. `equipment_instances(id)` 참조, `on delete cascade` |
| `granted_at` | timestamptz | |
| `acquired_order` | bigint | 버프 표시용 공통 획득 순서 |

- 장비가 판매·파괴로 삭제되면 SB04가 FK로 함께 지워진다(§9.5). 보관·교체는 계승 직후 불가하므로(§5.5) 따로 처리하지 않는다. 그래도 서버는 SB04를 `equipment_instance_id`가 현재 활성 장비일 때만 적용한다.
- 활성 시너지 목록은 저장하지 않는다. 항상 `user_relics`에서 계산한다(§18.1, §18.4).

### 2.5 서버 RPC / 내부 함수

공개 RPC는 없다(§0-3.4). 시너지 상태는 Core의 `get_game_state`가 `user_synergy_records`, `user_pending_effects`를 함께 돌려준다.

#### 내부 함수 `_synergy_active`

```sql
_synergy_active(p_user uuid) returns jsonb
```

- `_relic_modifiers`가 강화·미리보기의 시작 상태를 읽고 `shop_purchase`와 `_synergy_record`가 구매 전후를 비교한다. 소모성 유물 제거 뒤에는 갱신된 목록을 다시 구한다.
- 읽기 전용. `user_relics`의 장착 유물 ID로 활성 시너지를 계산한다.
- 반환: `active_ids[]`, 활성 시너지의 `synergy_effects` 행 묶음(`modifiers`), `pending[]`(현재 활성 장비 기준으로 유효한 일회성 효과).
- 강화 RPC는 행동 시작 시점에 한 번 호출해 결과를 그 강화의 끝까지 쓴다(§10.1). 도중에 유물이 소멸해도 다시 계산하지 않는다.

#### 내부 함수 `_synergy_apply`

```sql
_synergy_apply(p_user uuid, p_phase text, p_context jsonb) returns jsonb
```

- `enhance_equipment`가 `pre_roll` → `resolve` → `commit` 순서로 호출한다. `_enhance_preview`는 상태 변경과 난수가 없는 `pre_roll`만 사용한다.
- `p_context`는 행동 시작 시점의 `synergy` 스냅샷, 최종 강화 여부, B05 적용 가능 여부, 판정 전 콤보, 비용과 R12 보유 여부로 시작한다. 판정 후에는 결과·실제 방어 원천·보호 유물·파괴 직전 단계·기본 지급 단계를, 장비 반영 후에는 신규 장비 ID를 추가한다.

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

- 호출처: `shop_purchase`. 유물 장착(`_relic_equip`) 뒤에 부른다.
- 처리
  1. `p_acquired_relic_id`가 들어 있는 모든 시너지를 `is_discovered = true`로 바꾼다(§12.1). 행이 없으면 만든다.
  2. `_synergy_active`로 현재 활성 목록을 구해 `p_active_before`와 비교한다.
  3. 새로 켜진 시너지마다 활성화 등급을 정한다. `has_completed = false` → `first_completion`, `last_activated_at < user_runs.started_at` → `completed_before`, 그 외 → `reactivated_this_run`(§15.4).
  4. 새로 켜진 시너지의 `has_completed = true`, `last_activated_at = now()`. 최초 완성만 `is_new = true`, `has_received_reward = true`로 기록한다. 같은 구매의 `_codex_finalize`가 이 기록과 유물 등록을 함께 읽어 보상을 확정한다. 재활성화는 NEW·보상을 다시 지급하지 않는다.
- 반환: `discovered[]`(처음 공개된 것), `activated[]`(`synergy_id`, `tier`), `deactivated[]`, `is_dual`(구매 후 활성 2개 이상이고 새로 켜진 것이 있음, §15.6).
- 해제는 기록하지 않는다. 해제 알림도 없다(§8.3).

도감의 `enter_codex_category`는 시너지 소유 내부 함수 `_synergy_mark_codex_seen(p_user)`로 시너지 카테고리의 기존 `is_new`만 일괄 해제한다. 등록·보상 상태는 유지한다.

#### 내부 함수 `_synergy_init_run`

```sql
_synergy_init_run(p_user uuid) returns void
```

- `start_new_run`과 `begin_buff_session`에서 `user_pending_effects`의 SB01~SB04만 지운다. 장비 계승 단계와 `user_synergy_records`는 유지한다. 탭 복귀·재시도·단순 조회에서는 호출하지 않는다.

#### 실패 처리

공개 RPC가 없다. 내부 함수의 오류는 호출한 RPC가 §0-3.3에 따라 처리하고 해당 행동의 변경을 모두 되돌린다.

### 2.6 저장 시점

| 기획서 조항 (§18.3) | 구현 |
| --- | --- |
| 시너지 최초 발견, 최초 완성, 구성 유물 구매 | `shop_purchase` 트랜잭션 안의 `_synergy_record` |
| 유물 교체 | `shop_purchase`(교체 구매) 트랜잭션 |
| 소모성 유물 소멸 | `enhance_equipment` 트랜잭션. 해제는 기록할 것이 없다 |
| 일회성 효과 지급·소비, 계승 장비 지급 | `enhance_equipment` 트랜잭션 안의 `_synergy_apply('commit')` |
| 도감 보상 지급 | 구매 트랜잭션에서 기록·성장 계산, 시작 에테르는 다음 회차 적용(ADR-010) |
| §18.4 데이터 복구 | 재접속은 대기 효과 초기화 후 `get_game_state`로 기록을 읽는다. 같은 플레이의 재조회는 대기 효과도 유지한다. 복원만으로 완성 연출을 재생하지 않는다 |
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
| Repository | 없음 | 공개 RPC가 없다. 기획 데이터는 Core `MasterDataManager`, 유저 데이터는 Core `get_game_state` 응답으로 받는다(§0-3.5) |

- 응답 반영: `PurchaseRelicUseCase`(상점)가 구매 응답의 `result.synergy`를 `SynergyManager`에 넘기고, 연출 순서(유물 획득 → 시너지 완성 → 통합 도감 완성, 상점 §15.11·ADR-010)를 정한다. `EnhanceUseCase`는 강화 응답의 `state.pending_effects`와 발동 정보를 넘긴다.
- 활성 시너지 표시는 `RelicManager`의 장착 목록이 바뀔 때마다 `SynergyEvaluator`로 다시 계산한다. 매 프레임 계산하지 않는다(§17.3).
- 참조 방향: `UI/RelicSynergy` → `RelicSynergy` UseCase → `SynergyManager`, `RelicManager` → 각 Domain. 상점·유물 UseCase는 `SynergyManager`를 쓸 수 있다(같은 계층 아래 방향, §0-3.1).

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §16.1, §16.5 | `SynergyData` ScriptableObject에 Sprite·VFX·SFX 포함 | 수치는 Supabase 기획 테이블, 에셋은 `asset_key`로 카탈로그에서 조회 | §0-3.5 |
| §17 | 조건 판정·효과 적용을 클라이언트 함수로 | 판정과 적용은 SQL 내부 함수. C#은 표시와 미리보기만 | I-02, §0-3.2 |
| §16.2 | `IsCompletedThisRun` 런타임 저장 | 저장하지 않고 `last_activated_at`과 회차 시작 시각 비교 | 회차 데이터 한 벌 원칙(§0-3.6) |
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
  - 시너지 효과와 일회성 효과를 조작할 수 없다. 지급과 소비가 강화 트랜잭션 안에서 함께 확정되어 재시도해도 두 번 적용되지 않는다(§22.10, I-07).
  - 효과 수치가 테이블에 있어 밸런스 조정 시 코드를 바꾸지 않는다.
  - 활성 시너지를 저장하지 않고 장착 유물에서 계산하므로 유물과 시너지 상태가 어긋날 수 없다(§18.4).
- 단점
  - 강화 RPC가 `_synergy_apply`를 세 번 부르고 문맥(jsonb)을 넘겨야 해서 강화 SQL이 복잡해진다.
  - 교체 미리보기(C#)와 실제 결과(SQL)를 따로 계산한다. 규칙이 바뀌면 두 곳을 같이 고쳐야 한다.
  - 같은 플레이의 효과 보존과 재접속 초기화를 혼동하면 계승 장비의 첫 대성공이 중복되거나 사라질 수 있다. SYN-17에서 두 경로를 나눠 검증한다.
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

- 구성 유물 하나를 구매하면 관련 시너지를 모두 발견하고 같은 회차에서 실제 조합이 활성화될 때만 등록한다. `user_synergy_records`를 도감 원본으로 재사용하며 별도 시너지 등록 행을 복제하지 않는다.
- `has_received_reward`는 최초 등록 보상 처리 후 true이며 시너지당 시작 에테르 1, 6종 완성 추가 2를 다음 새 회차에 반영한다. NEW를 추가하고 발견·등록·보상은 구매와 함께 저장한다. 발견 힌트는 공개하되 정확한 수치·세계관은 등록 후 공개한다. 해제·재활성화·재접속은 중복 보상을 주지 않으며 S05 계승 자체는 장비 도감을 등록하지 않는다.
