# ADR-001. 강화 시스템

- 상태: 기획 결정 반영 완료 (2026-12-21, 구현 전)
- 날짜: 2026-12-21
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-01 v1.1) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-004. 재화](../currency/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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
| 보류 (I-06) | 게임 오버 판정·엔딩 연출(SYS-11), 저장 형식(SYS-12) |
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
| `EnhanceCooldownPolicy` | 결과로 입력 제한 시간 결정: 기본 0.2초, 최초 외형 진화 0.5초, 특수 연출이 있으면 연출 시간과 비교해 큰 값(§4.3, §10.2) |
| `EnhancePresentationPlan` | 응답을 연출 단계 목록으로 변환: 특수 강화(시작 전/결과 공개 시), 결과별 연출, 보호 발동, 외형 진화, 자동 보관·판매, 신규 장비, 클리어 |
| `ComboTier` | 콤보 값으로 연출 단계(§8.5) 결정. 수치는 기획 데이터 |
| `TargetLevelRule` | 목표 단계 입력 검증(1~99), 보관함이 가득 찼을 때 자동 판매 안내 여부(§12.6) |
| `ProbabilityBreakdown` | 서버 미리보기의 단계별 확률(기본 → 유물 → 시너지 → 최종)을 상세 화면용 행으로 변환(§15.2) |

- **확률과 비용은 C#에서 계산하지 않는다.** 표시 확률과 판정 확률이 같아야 하므로(§1.3 일관성, ENH-TC-30) 서버 미리보기 값만 쓴다(§0-3.2). 판매가와 달리 표시용 C# 계산을 두지 않아 어긋날 일이 없다.
- 반올림이 필요한 표시 변환(백분율 소수 첫째 자리)은 `MidpointRounding.AwayFromZero`, `decimal`을 쓴다.

### 2.3 기획 데이터

`enhance_config` (1행) → `EnhanceConfigDto` (기획서 §20.1)

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int pk | 1 | |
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
| `hammer_strike_time` | numeric | 0.08 | 클라이언트 전용. 응답 후 타격까지 |
| `special_interval` | int | 10 | |
| `special_effect_duration` | numeric | 0.8 | 클라이언트 전용, 임시값(게임필 기획서) |

- `baseInitialLevel`, `maxInitialLevel`, `evolutionInterval`은 장비 기능의 `equipment_config`에 둔다(ADR-002). 값의 출처를 하나로 한다.

`enhance_probabilities` (100행, level 0~99) → `EnhanceProbabilityDto`

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `level` | int pk | 0~99 |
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
| `level` | int pk | 0~99 |
| `section_multiplier` | numeric(10,6) | M(L). 임시값 1.0 (§7.3 가정, I-05) |
| `cost` | bigint | `round(10 × 1.1^L × M(L))`, numeric 계산. 99행은 0(§7.3 무료) |
| `cumulative_cost` | bigint | B(L) = Σ_{i<L} cost(i). 판매 `sell_price_table.base_cumulative_cost`와 같은 값 |
| `is_placeholder` | boolean | 0~98행 true |

- 결과 예시: +0 10 G, +10 26 G, +50 1,174 G, +98 113,889 G(§7.3과 같다).

`enhance_level_deltas` (8행) → `EnhanceLevelDeltaDto` (기획서 §20.4 초기 데이터 그대로)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `result_type` | text | `great_success` / `great_failure` |
| `level_delta` | int | +2~+5, -2~-5 |
| `weight` | numeric(6,4) | 0.25×4, 0.50/0.30/0.15/0.05 |

`enhance_combo_tiers` (5행, 클라이언트 전용) → `EnhanceComboTierDto`: `min_combo`(0, 3, 5, 7, 10), `tier`, `is_placeholder = true` (§8.5 제안값).

연출 에셋(망치·불꽃·충격파 VFX, 결과별 SFX)은 `Assets/07_Data/Enhance/EnhanceEffectCatalog.asset`에 결과 종류별로 둔다(§0-3.5).

### 2.4 유저 데이터

`user_enhance_state` (유저당 1행, 강화 소유) → `EnhanceStateDto` (기획서 §20.6)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `user_id` | uuid pk | `auth.users` 참조 |
| `combo` | int | 현재 콤보 |
| `consecutive_failure_count` | int | 실패·미끄러짐·대실패(방어되지 않은 것) +1, 성공·대성공·실제 파괴 시 0 |
| `attempt_count` | int | 이번 회차 강화 시도 수 |
| `free_attempt_count` | int | 이번 회차 무료 강화 수(§17.1 "무료 강화 누적 횟수") |
| `target_level` | int null | 1~99 |
| `is_target_enabled` | boolean | |
| `paused_equipment_id` | uuid null | 99강 도달·재장착·파괴 방어로 입력을 멈춘 활성 장비 ID(I-10) |
| `updated_at` | timestamptz | |

- 자기 행만 읽는다(§0-3.6). `start_new_run`이 `_enhance_init_run(p_user)`으로 콤보·카운터·입력 정지를 초기화한다. 기존 목표 설정은 유지한다(2.9).
- 유물별 진행 기록(R07 누적 실패, R12 주기, R14 파괴 누적, R18 충전량, R11 남은 횟수)은 `user_relics`에 둔다(유물 소유). 강화는 행동 내역을 `_relic_after_action`에 넘기기만 한다.
- 장비별 기록(현재·최고 단계, 외형 최초 도달, 특수 강화 도전, 보호 사용)은 `equipment_instances`에 있다(ADR-002, §20.5 "중복 저장하지 않는다").

강화가 바꾸는 다른 기능의 데이터

| 바뀌는 데이터 | 소유 기능 | 쓰는 내부 함수 |
| --- | --- | --- |
| 골드 차감, 대성공 반환 | 재화 | `_currency_spend`, `_currency_earn` |
| 장비 단계·기록, 파괴, 신규 장비 | 장비 | `_equipment_apply_enhance`, `_equipment_delete`, `_equipment_create`, `_equipment_is_profitable` |
| 자동 보관 | 보관함 | `_storage_first_empty_slot`, `_storage_store_active` |
| 자동 판매(재화, 상점 갱신, 신규 장비, 콤보 포함) | 판매 | `_sell_core(p_user, 'auto', ...)` |
| 유물 효과, 보호 판정, 사용 횟수, 성장·충전 | 유물 | `_relic_modifiers`, `_relic_protect`, `_relic_after_action` |
| 시너지 효과, 다음 강화 대기 효과, 파괴 계승 | 유물 시너지 | `_synergy_active`, `_synergy_apply` |
| 최고 단계, 클리어 | Core | `_run_record_enhance` |

### 2.5 서버 RPC / 내부 함수

#### 내부 함수 `_enhance_probabilities`

```sql
_enhance_probabilities(p_level int, p_mods jsonb, p_success_cap numeric) returns jsonb
```

- 순수 계산 함수다(테이블을 읽기만 한다). `enhance_equipment`의 판정과 `_enhance_preview`의 미리보기가 같은 함수를 써서 표시 확률 = 판정 확률을 보장한다(ENH-TC-30).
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
- `_enhance_preview`는 아래 5~9단계와 같은 입력으로 `pre_roll`과 확률 계산만 수행한다. 난수 추첨, 비용 차감, 효과 소비는 없다. 골드가 부족해도 필요 비용을 반환한다. `state.enhance.preview`에는 확률, `cost`, `is_free`, `free_source`, `emergency_free_available`, `is_special_attempt`를 담는다. 회차 종료 시에는 null이다. B02가 남아 있으면 B02 제외 미리보기도 함께 반환해 만료 시 즉시 전환한다.

#### 공개 RPC `enhance_equipment`

```sql
enhance_equipment(p_request_id uuid, p_equipment_id uuid, p_session_id uuid, p_b02_id uuid, p_elapsed_ms bigint) returns jsonb
```

- `p_equipment_id`: 클라이언트가 보고 있는 활성 장비. 서버 상태와 다르면 `STALE_STATE`로 거절하고 클라이언트는 상태를 다시 불러온다.
- 처리 순서 (한 트랜잭션, §4.2·§19.5·유물 §13.2 순서를 합친 것)
  1. `rpc_requests`에 같은 요청 ID가 있으면 저장된 응답을 돌려준다(§0-3.3).
  2. `_run_assert_in_progress` 후 현재 세션을 확인한다. 이전 세션의 신규 입력은 `STALE_STATE`로 거절한다.
  3. `user_enhance_state`와 활성 장비 행을 `for update`로 잠근다. 동시 요청은 여기서 직렬화된다(ENH-EX-12).
  4. 검증: 활성 장비 존재(C01), `p_equipment_id` 일치, 단계 < 100(C03, ENH-EX-43), `paused_equipment_id`가 이 장비가 아님(C10).
  5. `_relic_modifiers(p_user, context, combo_before)`로 행동 시작 시점의 유물 수치와 `synergy`를 고정한다. `context`는 일반 `enhance`, 최종 `final_enhance`다. `synergy`에는 `_synergy_active`의 활성 목록과 대기 효과가 있다. 일반 강화에서만 S01 상한 0.98을 적용한다.
     - 최초 지급 단계와 현재 단계, 활성 버프를 고정한다. B02의 입력 시점 표본은 본인 인스턴스, 누적 시간의 비음수·단조 증가를 검증한다. B02가 없을 때만 두 값 모두 null이다. 만료 시 적용하지 않으며 재시도는 최초 표본을 유지한다(ADR-009 §2.6).
  6. 비용: L = 99이면 0(최종 강화, C02 면제). 아니면 `round(cost(L) × max(0.2, Π(1−감소율)) × Π(1+증가율))`(유물 §12.5).
  7. `_synergy_apply(p_user, 'pre_roll', context_json)`이 확률 가산값과 이번에 쓸 효과를 정한다. 비용 처리 순서는 최종 강화 → R12 → SB02 → 골드 지불 → 부족 시 R08이다. 무료인 경우 `free_source`는 원천에 따라 `final_enhance`, `R12`, `SB02`, `R08` 중 하나이며 유료면 null이다. 지불액은 무료이면 0, 아니면 6단계 비용이다. 지불액이 골드보다 크면 `NOT_ENOUGH_GOLD`다.
  8. 지불액이 양수일 때만 `_currency_spend(p_user, 'gold', 지불액, 'enhancement_cost')`를 호출한다.
  9. `_enhance_probabilities`에 유물·시너지·버프 보정을 넘겨 최종 분포와 유효 소비 후보를 얻는다.
  10. 판정: 일반 강화에 SB04가 적용되면 대성공. 아니면 `random()` 한 번을 누적 확률(대성공 → 성공 → 실패 → 미끄러짐 → 대실패 → 파괴)에 대응(§6.4). 대성공·대실패면 `enhance_level_deltas` 가중치로 두 번째 난수(§6.4 끝).
  11. 결과 변경
      - 대성공: `L_new = min(99, L + Δ + 유물·시너지 추가량 + B06 추가량)`(유물 §12.7, I-09).
      - 성공: L < 99이면 `L_new = min(99, L + 1 + B07 추가량)`. L = 99이면 `L_new = 100`(최종 강화 성공).
      - 미끄러짐·대실패는 S04가 없을 때만 `_relic_protect(p_user, 'drop', id, L, false)`로 R16을 판정한다. 방어되지 않으면 `L_new = max(안전 구간, 0, L − 하락량)`이다. 안전 구간 적용 후에도 실제 하락이 남으면 B08로 방어한다. S04 → R16 → B08 중 첫 방어만 발동하고 R19 대체 하락에는 관여하지 않는다.
      - 파괴는 `_relic_protect(p_user, 'break', id, L, L = 99)`로 슬롯 순서상 첫 유효 보호를 고른다. `full`은 단계 유지, `replace_drop`은 `max(0, L − drop_level)`이다. R19 장비별 제한은 `user_relic_contract_uses`로 판정한다. 보호가 없으면 실제 파괴다.
  12. `_synergy_apply(p_user, 'resolve', context_json)`에 시작 상태와 판정 결과를 넘긴다. 실제 파괴 시 `_equipment_initial_level(p_user)`도 넘긴다. S04 방어, S03 미소모, S06 콤보, S05 계승 단계를 계산한다. 방어 원천을 구분한다. S04·R16·B08 방어 시 `drop_prevented = true`로 단계와 콤보를 유지한다.
  13. 콤보는 대성공 +2, 성공 +1, 완전 보호·하락 방어 시 유지, 일반 실패 시 S06이 있으면 `floor(combo_before × 0.5)`, 나머지 실패·실제 하락·파괴는 0이다.
  14. 대성공이고 지불 비용 > 0이면 `_currency_earn(p_user, 'gold', round(지불 비용 × 0.3), 'great_success_refund')`(§7.6). 무료면 0(ENH-EX-18).
  15. `_buff_consume`으로 이번 입력에 고정된 효과만 정산한다. B06은 SB04 포함 실제 대성공, B08은 직접 방어한 경우만 1회 차감한다. 마지막 횟수도 이번에 적용하고 장비를 반영한다.
      - 실제 파괴: 기존 파괴 버프를 모두 지우고 장비 삭제 → 기본 또는 S05 계승 장비 생성 → `_buff_generate` 순으로 처리한다. 파괴 직전 단계가 최초 지급 단계보다 높을 때만 추첨한다. 추첨 전체를 도감에 일괄 등록하고 레벨 기록·완성·성장을 계산한 뒤 이번 버프 지급량을 확정한다. 신규 장비 ID로 B04·B07을 귀속한다. 방어·대체는 재지급하지 않는다.
      - 그 외에는 `_equipment_apply_enhance(p_user, id, L, L_new, 보호 유물 ID 또는 null)`로 단계와 기록을 반영한다. B07 목표 이상 도달 시 성공 종류와 무관하게 종료하고 초과 상승을 유지한다. 상승 결과로 `_codex_register_equipment`와 `_codex_finalize`를 실행해 자동 처리 전에 영구 등록·보상을 확정한다.
      - `_synergy_apply(p_user, 'commit', context_json)`에 새 장비 ID와 판정 내역을 넘겨 대기 효과를 소비·지급한다. 계승 시 SB04는 새 장비에 귀속한다.
      - 이어서 `_relic_after_action(p_user, 'enhance', payload)`에 `is_final`, `result`, `is_real_break`, `equipment_id`, `protection`, `drop_prevented`, `preserve_protection`, `free_source`, `paid_gold`(환급 전 실제 지불액)를 전달한다. 유물 소모·성장·충전과 소진 유물 제거를 마친 뒤 활성 시너지를 다시 계산한다.
  16. `_run_record_enhance(p_user, 기록 단계, 클리어 여부)`로 **자동 판매 전에** 회차 최고 단계를 갱신한다. 실제 파괴는 파괴 직전 단계, 그 외는 `L_new`를 쓴다. 100강 성공은 `cleared`로 처리하고 17단계를 건너뛴다.
  17. 실제 파괴가 아니면 다음 순서로 처리한다.
      - `L_new = 99`이면 신규 도달과 최종 강화 파괴 방어 모두 `paused_equipment_id = id`를 기록하고 자동 보관·판매를 건너뛴다(I-10).
      - 99강 미만에서는 `is_target_enabled`, `L < target_level ≤ L_new`, `_equipment_is_profitable(p_user, id)`가 모두 참일 때만 아래 두 분기 중 하나를 실행한다.
      - `_storage_first_empty_slot(p_user)`이 슬롯을 반환하면 `_storage_store_active(p_user, 슬롯)`로 보관·신규 지급·콤보 초기화를 처리한다.
      - 빈 슬롯이 없으면 `_sell_core(p_user, 'auto', [id])`. 판매가 신규 장비 생성과 콤보 초기화까지 한다(ADR-003).
  18. `attempt_count + 1`, 무료면 `free_attempt_count + 1`, `consecutive_failure_count` 갱신.
  19. 진행 중이면 `_buff_snapshot`과 `_enhance_preview(p_user)`로 활성 효과 및 다음 시도 미리보기를 만들고, 클리어면 null로 둔다.
  20. 응답을 `rpc_requests`에 저장하고 돌려준다.

#### 공개 RPC `set_enhance_target`, `resume_enhance`

```sql
set_enhance_target(p_request_id uuid, p_target_level int, p_enabled boolean) returns jsonb
resume_enhance(p_request_id uuid, p_session_id uuid, p_equipment_id uuid) returns jsonb
```

- `set_enhance_target`: `p_enabled = true`이면 `p_target_level`이 1~99인지 확인한다. 설정만으로는 자동 보관이 일어나지 않는다(ENH-EX-36). 해제해도 `paused_equipment_id`는 그대로다.
- `resume_enhance`는 ‘최종 강화 도전’을 직접 선택했을 때 현재 세션·활성 장비 ID·정지 ID·99강을 대조하고 일치할 때만 정지를 해제한다. 새로 +99에 도달하거나 보관함에서 +99를 꺼내거나 최종 파괴를 방어할 때마다 다시 선택해야 한다. 재도전도 무료다.

#### 응답 (`enhance_equipment`, §0-3.3 공통 형식, 기획서 §20.7)

| 위치 | 필드 | 설명 |
| --- | --- | --- |
| `result` | `result_type`, `rolled_delta`, `applied_delta` | 판정 결과와 변동량(제한 전·후) |
| `result` | `previous_level`, `new_level`, `equipment_id` | |
| `result` | `paid_cost`, `refund_gold`, `is_free`, `free_source` | |
| `result` | `previous_combo`, `new_combo` | |
| `result` | `protection` | `type`(`full`/`replace_drop`/`drop_nullify`/null), `relic_id`, `slot_index`, `drop_level`. S04·B08은 `drop_nullify`와 null 유물 ID를 반환하고 방어 원천을 별도 `source_id`로 구분한다 |
| `result` | `is_destroyed`, `new_equipment_id` | |
| `result` | `evolution` | `is_evolution`, `first_reached_indices[]`, `is_grade_changed` |
| `result` | `special` | `boundaries[]`(이번에 처음 도전·통과한 10단위), `is_pre_strike`(시도 전 연출 여부) |
| `result` | `auto_action` | `stored`(슬롯) / `sold`(`_sell_core`의 `result`) / `paused` / null |
| `result` | `is_cleared` | |
| `result` | `relic_events[]`, `synergy_events[]` | 발동한 유물·시너지(연출용) |
| `state` | `currency`, `active_equipment`, `storage`, `relics`, `synergy`, `pending_effects`, `shop`, `run` | 바뀐 것만 |
| `state` | `buffs` | 소모·종료·지급·자동 처리 후 활성 효과 |
| `result` | `buff_events[]` | 이번 행동의 획득·발동·소모·종료 내역 |
| `state` | `enhance` | `combo`, 카운터, 목표, `paused_equipment_id`, `preview` |

#### 실패 코드

| 코드 | 조건 |
| --- | --- |
| `RUN_NOT_IN_PROGRESS` | 회차가 진행 중이 아님(클리어 후 포함) |
| `NO_ACTIVE_EQUIPMENT` | 활성 장비 없음(ENH-EX-01) |
| `STALE_STATE` | 세션 또는 활성 장비 불일치, 잘못된 B02 인스턴스·시간 표본 |
| `MAX_LEVEL_REACHED` | 100강(ENH-EX-43) |
| `ENHANCE_PAUSED` | 99강에서 멈춘 장비(C10) |
| `NOT_ENOUGH_GOLD` | 무료가 아니고 골드 부족(ENH-EX-04) |
| `INVALID_TARGET_LEVEL` | 목표 1~99 밖 |
| `NOT_PAUSED` | 멈춘 상태가 아닌데 `resume_enhance` |

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §17.1 강화 결과 판정 후 즉시 저장(19개 항목) | `enhance_equipment` 트랜잭션 하나. 버프·도감 등록·영구 보상을 함께 정산한다(ADR-009·010) |
| §4.1 "하나의 강화 처리 단위로 확정" | 파괴, 반환, 자동 보관·판매, 신규 장비, 유물·시너지 변경을 같은 트랜잭션에서 처리 |
| §17.2 강화 도중 종료 | 응답 전 종료: 커밋됐으면 재접속 시 임시 효과 초기화 후 `get_game_state`로 결과 상태 복원, 연출은 다시 하지 않는다. 재시도는 같은 요청 ID로 저장된 응답(I-07) |
| §17.3 무결성(중복 차감·재추첨 방지) | `rpc_requests` 멱등성 + 행 잠금. 클라이언트가 결과를 고를 수 없다(I-02) |
| 목표 설정, 입력 중단·재개 | `set_enhance_target`, `resume_enhance` 즉시 저장(§20.6의 `isTargetPaused` 포함) |
| §4.3 0.00초 판정 → 0.08초 타격 | 응답 `await` 동안 망치 들어 올림 → 응답 후 0.08초 타격·결과 공개 → 응답 시점 + 0.2초에 입력 허용(I-03) |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `EnhanceInputView` | `InputSystem_Actions`의 Enhance 액션(좌클릭, Space, `press`만) 수신. UI 위 포인터면 무시(§3.2). 같은 프레임 중복 입력 1회 처리 |
| UI | `HammerView` | 응답 대기 중 들어 올림 반복, 응답 후 타격(0.08초), 반동·복귀(§4.3, I-03) |
| UI | `EnhanceResultEffectView` | 결과별 파티클·흔들림·사운드(§15.4~15.6), 콤보 단계 연출(§8.5), 보호 발동 연출 |
| UI | `SpecialEnhanceEffectView` | 10강 특수 연출(§10.3). 시도 전이면 타격 전에, 건너뛴 구간이면 결과 공개 시 |
| UI | `EnhanceInfoView` | 단계, 비용, 성공·대성공·파괴 확률, 콤보, 목표(§15.1) |
| UI | `ProbabilityDetailPopup` | 6개 결과 최종 확률과 단계별 보정 내역(§15.2) |
| UI | `TargetLevelPanel` | 목표 설정·해제, 자동 판매 가능성 안내(§12.6) |
| UI | `FinalEnhancePanel` | 99강 입력 중단 안내와 "최종 강화 도전" 재개 버튼(§12.5) |
| UI | `GoldShortageFeedbackView` | 안내 문구, 골드 UI 흔들림, 판매 버튼·보관함 강조(§15.3) |
| UseCase | `EnhanceUseCase` | 게이트 검사 → 상태 `Requesting` → RPC → 응답 `state`를 각 Manager에 반영 → 연출 계획 반환 |
| UseCase | `SetEnhanceTargetUseCase` | 목표 검증과 RPC |
| UseCase | `ResumeEnhanceUseCase` | 입력 중단 해제 RPC |
| UseCase | `GetEnhanceDisplayUseCase` | 메인 화면·상세 화면 표시 값 제공 |
| Manager | `EnhanceManager` | 기획 DTO 보관, `user_enhance_state`·미리보기 보관, `EnhanceStateMachine` 보유, `EnhanceRepository` 호출 |
| Domain | 2.2의 클래스와 DTO | `EnhanceConfigDto`, `EnhanceProbabilityDto`, `EnhanceCostDto`, `EnhanceLevelDeltaDto`, `EnhanceComboTierDto`, `EnhanceStateDto`, `EnhancePreviewDto`, `EnhanceResponseDto`, `EnhanceResultDto` |
| Repository | `EnhanceRepository` | 3개 RPC 호출과 응답 역직렬화 |

- 입력 흐름: `EnhanceInputView` → `EnhanceUseCase.TryEnhance()`. 게이트 실패 중 골드 부족이면 RPC 없이 `GoldShortageFeedbackView`(ENH-TC-31). 나머지 실패는 무시.
- 응답 반영: `EnhanceUseCase`가 `state`를 `CurrencyManager`, `EquipmentManager`, `StorageManager`, `RelicManager`, `SynergyManager`, `ShopManager`, `BuffManager`에 넘긴다. 자동 판매 결과는 `SellManager`로 `SaleSummary`를 만들어 판매 연출을 요청한다(ADR-003 2.7). B02는 일반 결과 연출 중 흐르고 강화 통신 대기·특별 연출 중 멈춘다. 중첩 정지는 마지막 사유 해제 후 재개한다.
- 클리어 응답이면 상태를 `Cleared`로 두고 장비 UI의 최종 진화 연출(ADR-002)을 요청한다. 엔딩 이후 결과 화면은 Core(I-08).
- 입력 잠금: `Requesting`, `Animating`, `SpecialAnimating` 동안 강화·판매·보관·교체·유물·상점 입력을 막는다. `Cooldown`은 강화만 막는다(§4.5, ENH-EX-08~11).
- RPC 오류는 I-07 팝업. 업무 오류(`NOT_ENOUGH_GOLD`, `STALE_STATE`)는 망치를 내리고 `get_game_state`로 다시 불러온다.
- 참조 방향: `UI/Enhance` → `Enhance` UseCase → `EnhanceManager`와 다른 기능 Manager → Domain. `EnhanceRepository`는 `EnhanceManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §1.3 즉시성, §4.3 | 입력 0.00초에 판정, 0.08초 타격 | 응답을 기다리며 망치를 들고, 응답 후 0.08초에 타격·공개. 0.2초는 응답 시점부터 | I-03 |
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
| §4.1 V·X, §7.6, §15.3, §16, ENH-EX-22·45 | 강화 후 게임 진행 가능 여부 검사, 게임 오버 | 검사하지 않는다. `user_runs.status`만 둔다 | I-06, §0-3.7 |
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
| 99강 도달·재장착·최종 파괴 방어 | 자동 보관·판매 없이 `paused_equipment_id` 설정, "최종 강화 도전"으로 재개 | I-10 |
| 파괴·대성공 확률 증가 | 파괴는 일반 성공에서, 대성공은 일반 실패·미끄러짐·대실패에서 비례 차감한다(§2.5의 4~5단계) | I-14 |
| 성공 계열 상한 초과분 | 실패로 이전(§6.8, §22.2 제안 채택) | I-13 |
| 확정 성공 | 일반 95%, B05는 대성공 포함 100%. SB04가 B05보다 우선 | 확정본 §2 |
| 성공 계열 40% 하한 | 실패·미끄러짐·대실패에서 비례 차감(모자라면 파괴) | 인터뷰 |
| S01 98% 상한 | `_enhance_probabilities`의 `p_success_cap`. 95% 초과분은 실패·미끄러짐·대실패·파괴에서 비례 차감해 남은 2%를 네 결과가 나눈다. 최종 강화는 95% 유지(시너지 §11.2) | 인터뷰 |
| 최종 강화 확정 성공 | 성공 95%, 파괴 5% | I-13, §22.2 |
| 0~98강 확률표, M(L) | 2.3 기준점 보간 임시값, M = 1, `is_placeholder = true` | I-05 |
| 확률·변동량·보호 판정 | 서버 `random()`만 사용 | I-02 |
| 반올림 | 비용·반환 numeric `round()`(0.5 올림) | §0-3.2 |
| 강화 연출 | 응답 대기 연출, 입력 간격은 응답 시점부터 | I-03 |
| 네트워크 실패 | "재시도 / 타이틀로", 같은 요청 ID | I-07 |
| 게임 오버 | SYS-11에서 판정 확정. 도감 연동은 ADR-010 적용 | I-06, ADR-010 |

## 3. 결과

- 장점
  - 확률·변동량·보호 판정을 조작하거나 강제 종료로 재추첨할 수 없다(§17.3). 강화 1회의 모든 변경이 한 트랜잭션이다.
  - 표시 확률과 판정 확률이 같은 SQL 함수에서 나온다(ENH-TC-30). C# 확률 계산이 없다.
  - 확률표·비용표는 테이블 값만 바꾸면 된다.
- 단점
  - 강화마다 네트워크 왕복이 있다. 실제 입력 간격은 0.2초 + 응답 시간이라 초당 5회(§3.1)를 보장하지 못한다.
  - `enhance_equipment`가 재화·장비·보관함·판매·유물·시너지·Core 내부 함수에 모두 의존한다. 구현 순서상 마지막이다(§0-3.9).
  - 유물 20종·시너지 6종의 강화 효과가 `_relic_modifiers`·`_synergy_apply` 키 계약에 묶인다. 키를 바꾸면 세 기능을 같이 고쳐야 한다.
- 위험
  - 응답이 느리면 망치 들어 올림이 길어져 게임필이 떨어진다. WebGL 첫 검증(§0-3.8)에서 왕복 시간을 측정한다.
  - `enhance_costs.cumulative_cost`와 판매 `sell_price_table.base_cumulative_cost`가 같은 M(L)을 써야 한다. 밸런스 변경 체크리스트에 넣는다.
  - 2.3 확률 임시값은 추정치다. 목표 플레이 타임(§3.1 10~20분)은 확정값이 나온 뒤 시뮬레이션으로 확인한다(§22.3).

## 4. 보류·후속 과제

| 항목 | 내용 | 대기 |
| --- | --- | --- |
| 0~98강 확률표, M(L) 확정값 | `enhance_probabilities`, `enhance_costs` 값 교체, `is_placeholder = false`. 판매 테이블 재계산 | 경제·밸런스 기획서 |
| 게임 오버 판정 | 강화·판매 후 진행 가능 여부 검사(§16) | 게임 진행 (SYS-11) |
| 특수 강화·콤보·최종 시네마틱 연출 시간 | `special_effect_duration`, `enhance_combo_tiers` 확정 | 게임필 기획서 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 직접 강화의 최종 상승 단계가 확정되면 자동 보관·판매 전에 `max(강화 직전 단계, initial_level) < 등록 기준 단계 ≤ 최종 단계`를 만족하는 장비를 일괄 등록한다. 강화 확률에 별도 도감 보정은 없다.
- 강화 RPC에 파괴 버프 일괄 등록·성장 반영과 도감 저장을 통합한다. +100 성공은 등록·보상 저장 → 성공 연출 → 통합 도감 완성 → 엔딩 순서다. +13→+26 다중 등록과 최초 +40 장비의 +38→+46에서 +45만 등록을 검증한다.
