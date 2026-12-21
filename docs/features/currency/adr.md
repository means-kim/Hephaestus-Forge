# ADR-004. 재화 시스템

- 상태: 기획 결정 반영 완료 (2026-12-21, 구현 전)
- 날짜: 2026-12-21
- 원본 기획서: [spec-original.md](./spec-original.md) (SYS-04 v1.0) · [확정 기획서](./spec-fixed.md)
- 관련 ADR: [ADR-001. 강화](../enhance/adr.md) · [ADR-002. 장비](../equipment/adr.md) · [ADR-003. 판매](../sell/adr.md) · [ADR-005. 보관함](../storage/adr.md) · [ADR-006. 유물](../relic/adr.md) · [ADR-007. 유물 시너지](../relic-synergy/adr.md) · [ADR-008. 상점](../shop/adr.md) · [ADR-009. 버프](../buff/adr.md)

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
| 보류 (I-06) | 긴급 복구(§10, SYS-11), 진행 불가 상태와 게임 오버 판정(§9.3, §16.2, SYS-11) |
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
| `CurrencyChange` | 서버 변동 결과(요청량, 실제량, 초과량, 변경 전후 보유량)를 연출·알림용으로 묶음 (§20.4) |

- 클라이언트는 재화 값을 계산해 확정하지 않는다. `CurrencyBalance`는 서버 응답의 `state.currency`로만 바뀐다.

### 2.3 기획 데이터

`currency_config` (1행) → `CurrencyConfigDto`

| 컬럼 | 타입 | 값 | 비고 |
| --- | --- | --- | --- |
| `id` | int pk | 1 | |
| `initial_gold` | bigint | 1000 | BaseGold (§7.2) |
| `initial_ether` | int | 0 | BaseEther (§7.3) |
| `max_gold` | bigint | 99999999999 | §5.8 |
| `max_ether` | int | 999 | §6.8. **에테르 상한의 유일한 출처** |
| `gold_warning_multiplier` | int | 5 | §9.2 |
| `display_decimal_places` | int | 2 | 클라이언트 전용 (§0-3.5) |
| `notice_duration` | numeric | 1.5 | 클라이언트 전용. 기획서 "미정"(§20.1) → 임시값 |
| `is_placeholder` | boolean | true | `notice_duration` 임시값 때문 |

- `min_gold`, `min_ether`(§20.1)는 컬럼으로 두지 않는다. 최소값 0은 규칙이므로 `user_currency`의 `check (gold >= 0)`, `check (ether >= 0)`으로 고정한다.
- 판매의 `sell_config`, 상점 설정에는 에테르 상한을 두지 않는다. 다른 기능이 상한이 필요하면 `currency_config.max_ether`를 읽는다(판매 ADR 2.3과 같은 결정).
- 레벨별 에테르 지급량(§6.5, §6.6)은 재화가 아니라 판매가 소유한다(`sell_price_table.base_ether_reward`). 재화는 받은 수량을 지급만 한다.
- 강화 비용(§5.4)과 대성공 반환율 30%(§5.6)는 강화 기능의 기획 데이터다. 재화는 금액을 받아 차감·지급만 한다.

### 2.4 유저 데이터

회차 데이터와 영구 데이터를 테이블 두 개로 나눈다(§0-3.6 "영구 데이터는 별도 테이블"). `start_new_run`은 `user_currency`만 지우고 다시 만들며, `user_currency_lifetime`은 건드리지 않는다(I-08, §16.1).

`user_currency` (회차 데이터, 유저당 1행)

| 컬럼 | 타입 | 설명 (§17.1, §20.2, §20.3) |
| --- | --- | --- |
| `user_id` | uuid pk | `auth.users` 참조 |
| `gold` | bigint | 현재 골드. `check (gold between 0 and 99999999999)` |
| `ether` | int | 현재 에테르. `check (ether between 0 and 999)` |
| `run_initial_gold` | bigint | 이번 회차 초기 지급 골드 (§14.4 계산용) |
| `run_initial_ether` | int | 이번 회차 초기 지급 에테르 |
| `is_initial_reward_granted` | boolean | 초기 재화 지급 완료 여부 |
| `run_gold_earned` | bigint | 회차 골드 획득량(실제 지급분) |
| `run_gold_spent` | bigint | 회차 골드 소비량(실제 차감분) |
| `run_ether_earned` | bigint | 회차 에테르 획득량 |
| `run_ether_spent` | bigint | 회차 에테르 소비량 |
| `run_sale_ether_earned` | bigint | 회차 **판매로 얻은** 에테르 실제 지급량. 사유가 `equipment_sale` / `auto_sale` / `bulk_sale`인 에테르 지급만 더한다. 판매에 붙는 유물 추가 에테르도 같은 판매 지급에 합쳐 들어오므로 포함된다 |
| `updated_at` | timestamptz | |

`user_currency_lifetime` (영구 데이터, 유저당 1행)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| `user_id` | uuid pk | |
| `total_gold_earned` | bigint | 전체 누적 골드 획득량 |
| `total_gold_spent` | bigint | 전체 누적 골드 소비량 |
| `total_ether_earned` | bigint | 전체 누적 에테르 획득량 (999 초과 가능, §15.3) |
| `total_ether_spent` | bigint | 전체 누적 에테르 소비량 |
| `updated_at` | timestamptz | |

- RLS: 두 테이블 모두 자기 행 `select`만 허용, 쓰기는 `security definer` 함수만 한다(§0-3.6).
- 통계는 재화가 바뀔 때마다 회차와 누적을 같은 트랜잭션에서 함께 갱신한다. 회차 종료 때 다시 더하지 않는다(§16.3 마지막 문단, CUR-EX-39).
- `run_sale_ether_earned`를 `run_ether_earned`와 따로 두는 이유: 회차 에테르 획득량에는 초기 지급(도감 성장에 따라 0~8)이 들어가므로 "최초 에테르 획득"을 판정할 수 없다(상점 기획서 §19.1 "초기 에테르와 도감 지급 에테르의 구분"). 상점은 이 값이 0에서 0보다 커지는 판매를 최초 에테르 획득으로 본다.
- 누적 통계가 `bigint` 상한에 닿으면 상한에서 멈춘다(`least`). 실제로는 닿지 않는 값이지만 연산 오류로 트랜잭션이 깨지지 않게 한다(§17.4 마지막 항목, §22.2).
- 회차 통계는 결과 화면이 끝나고 `start_new_run`이 불릴 때까지 남아 있다. 결과 화면에서 종료하고 재접속해도 같은 값을 보여 준다(I-08, §13.3).

### 2.5 서버 RPC / 내부 함수

재화에는 공개 RPC가 없다(§0-3.4). 모든 변동은 다른 기능의 공개 RPC 트랜잭션 안에서 아래 내부 함수로만 일어난다. 네 함수 모두 `security definer`이고 `authenticated`·`anon` 실행 권한을 회수한다(§0-3.3).

#### 공통 규칙

- `p_currency`는 `gold` 또는 `ether`다. `p_reason`은 `initial_reward`, `equipment_sale`, `auto_sale`, `bulk_sale`, `enhancement_cost`, `great_success_refund`, `relic_purchase`, `relic_refund`, `shop_refresh`, `relic_effect`, `synergy_effect`, `emergency_recovery`(예약) 중 하나다. 목록 밖 값이면 `INVALID_CURRENCY_REASON`.
- 금액이 음수면 `INVALID_AMOUNT`(CUR-EX-01, CUR-EX-11). 0이면 보유량과 통계를 바꾸지 않고 결과만 돌려준다(CUR-EX-02).
- 함수 시작 시 `user_currency` 행을 `for update`로 잠근다. 행이 없으면 `CURRENCY_NOT_INITIALIZED`.
- 오류는 `raise exception using errcode = 'P0001', message = '<코드>'`로 던진다. 공개 RPC의 공통 예외 처리 블록이 재화·통계를 포함한 행동 전체를 되돌리고 오류 응답을 기록한다(§0-3.3, CUR-EX-20).
- 계산은 `numeric`으로 하고 결과만 `bigint`/`int`로 넣는다(§0-3.2). 재화 함수 자체에는 반올림이 없다. 금액 반올림(판매가, 대성공 반환 `round(cost × 0.3)`)은 호출하는 기능이 `numeric round()`로 끝낸 정수를 넘긴다.

#### 내부 함수 `_currency_earn`

```sql
_currency_earn(p_user uuid, p_currency text, p_amount bigint, p_reason text) returns jsonb
```

- `_sell_core`(판매), `enhance_equipment`(대성공 반환 등), `_currency_init_run`(초기 지급), `shop_purchase`(교체 순반환)가 호출한다.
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

- 호출처: `enhance_equipment`(`enhancement_cost`), `shop_purchase`(`relic_purchase`), `shop_refresh`(`shop_refresh`, 유료 새로고침만).
- 처리 순서 (§8.3)
  1. 인자 검증, 행 잠금.
  2. `current < p_amount`이면 골드는 `NOT_ENOUGH_GOLD`, 에테르는 `NOT_ENOUGH_ETHER`(CUR-EX-12·13). 같으면 정상 차감해 0이 된다(CUR-EX-14).
  3. 보유량에서 빼고, 회차 소비량과 누적 소비량에 더한다(§13.5).
- 반환: `{ currency, reason, requested, actual, overflow: 0, previous, current }`.
- 무료 강화, 99강 최종 강화, 판매로 인한 무료 상점 갱신은 호출하는 기능이 `_currency_spend`를 부르지 않는다. 그래서 소비 통계도 늘지 않는다(§8.5, CUR-EX-15·16·17).
- 대성공은 강화 RPC가 `_currency_spend(p_user, 'gold', 비용, 'enhancement_cost')` 후 `_currency_earn(p_user, 'gold', 반환액, 'great_success_refund')`을 같은 트랜잭션에서 부른다. 소비와 획득을 각각 기록한다(§13.6, CUR-EX-31). 무료 강화에는 두 호출이 모두 없다(CUR-EX-09). 유료 대성공의 반환액은 실제 지불액의 30%를 반올림한다. R12는 환급 전 지불액이 양수인 강화만 집계한다. +99·R12·SB02·R08은 모두 무료다.
- 유물 교체 구매는 반환액에서 가격을 뺀 순액 기준이다. 양수면 `relic_refund`로 지급하고 음수면 절댓값을 `relic_purchase`로 차감한다. 0이면 두 함수 모두 생략한다. 회차 판매 에테르 누계에는 포함하지 않는다.

#### 내부 함수 `_currency_init_run`

```sql
_currency_init_run(p_user uuid) returns jsonb
```

- 호출처: `start_new_run`(Core)만. 이어하기는 `start_new_run`을 부르지 않으므로 초기 재화가 다시 지급되지 않는다(§7.5, CUR-EX-30).
- 처리 순서 (§7.5, §16.2)
  1. `user_currency_lifetime` 행이 없으면 0으로 만든다(`insert ... on conflict do nothing`).
  2. `user_currency` 행을 지우고 골드 0, 에테르 0, 회차 통계 0, `is_initial_reward_granted = false`로 다시 만든다(§0-3.6, CUR-EX-34). 이전 보유량을 지우는 것은 소비가 아니므로 통계에 넣지 않는다(CUR-EX-33).
  3. `initial_gold = least(max_gold, base_gold + dex_gold_bonus)`, `initial_ether = least(max_ether, base_ether + dex_ether_bonus)` (§7.2, §7.3). 도감 등록 기록에서 `_codex_growth`로 골드 최대 4000·에테르 최대 8 보너스를 계산한다(ADR-010).
  4. `run_initial_gold`, `run_initial_ether`를 기록한다.
  5. `_currency_earn(p_user, 'gold', initial_gold, 'initial_reward')`. 에테르가 0보다 크면 에테르도 같은 사유로 지급한다. 초기 지급은 회차·누적 획득량에 들어간다(§7.5, CUR-EX-29). 사유가 판매가 아니므로 `run_sale_ether_earned`는 0으로 남는다.
  6. `is_initial_reward_granted = true`.
- 반환: `_currency_snapshot(p_user)`.

#### 내부 함수 `_currency_snapshot`

```sql
_currency_snapshot(p_user uuid) returns jsonb
```

- 응답의 `state.currency`에 넣는 값이다. 판매 ADR 응답이 이미 이 이름을 쓴다.
- 모양: `{ gold, ether, run_initial_gold, run_initial_ether, run_stats: { gold_earned, gold_spent, ether_earned, ether_spent, sale_ether_earned }, lifetime_stats: { gold_earned, gold_spent, ether_earned, ether_spent } }`.
- 재화를 바꾸는 모든 공개 RPC와 `get_game_state`, `start_new_run`이 이 값을 응답에 넣는다. 클라이언트는 받은 값으로 통째로 덮어쓴다.

#### 실패 코드

| 코드 | 조건 |
| --- | --- |
| `NOT_ENOUGH_GOLD` | 골드 부족 (CUR-EX-12, CUR-TC-21) |
| `NOT_ENOUGH_ETHER` | 에테르 부족 (CUR-EX-13, CUR-TC-40) |
| `INVALID_AMOUNT` | 음수 금액 (CUR-EX-01, CUR-EX-11, CUR-TC-26) |
| `INVALID_CURRENCY_REASON` | 허용되지 않은 재화 종류 또는 사유 |
| `CURRENCY_NOT_INITIALIZED` | `user_currency` 행 없음(회차 시작 전) |

### 2.6 저장 시점

| 기획서 조항 | 구현 |
| --- | --- |
| §17.2 신규 회차 초기 재화 지급 | `start_new_run` 트랜잭션 안의 `_currency_init_run` |
| §17.2 강화 비용 차감·대성공 반환 | `enhance_equipment` 트랜잭션 하나. 차감과 반환을 함께 확정 (§17.2 마지막 문단) |
| §17.2 정상·자동·일괄 판매 | `sell_equipment` / `enhance_equipment` 안의 `_sell_core` (판매 ADR 2.6) |
| §17.2 유물 구매, 유료 상점 새로고침 | `shop_purchase`, `shop_refresh` 트랜잭션 |
| §17.2 유물에 의한 재화 획득 | 그 효과가 발동한 행동의 RPC 트랜잭션 |
| §17.2 게임 오버, 엔딩 도달 | 재화는 이미 매 변동 때 확정되어 있다. 따로 저장하지 않는다. 회차 상태는 Core가 바꾼다 |
| §17.2 긴급 복구 | 보류 (I-06) |
| §17.3 처리 원자성 | RPC 하나 = 트랜잭션 하나. 오류 시 전체 롤백 (§0-3.2) |
| CUR-EX-06·19, CUR-TC-18·27 중복 요청 | `rpc_requests`의 요청 ID로 저장된 응답을 돌려준다 (§0-3.3, I-07) |
| CUR-EX-38, CUR-TC-73·74 연출 중 강제 종료 | 커밋된 값이 원본. 재접속 시 임시 효과를 초기화한 뒤 `get_game_state`의 `state.currency`로 복원 |

### 2.7 클라이언트 계층 설계

| 계층 | 클래스 | 책임 |
| --- | --- | --- |
| UI | `GoldView` | 골드 축약 표시, 획득 시 카운팅, 소비 시 즉시 갱신과 아이콘 반동, `GoldState`별 색상·경고 아이콘 (§9.4, §11.2, §11.4, §11.5). 카운팅 중 값이 바뀌면 최신 값으로 이어서 센다(CUR-EX-27) |
| UI | `EtherView` | 에테르 정수 표시, 연출 없이 즉시 갱신 (§11.3, §11.8) |
| UI | `CurrencyNoticeView` | 재화 UI 주변 안내 문구(부족, 상한 도달, 초과 소멸량). `CurrencyNoticePolicy`로 중복 생성 방지 (§12) |
| UI | `CurrencyResultStatsView` | 결과 화면의 이번 회차·전체 누적 4항목 표 (§15.2, §15.3) |
| UseCase | `GetCurrencyDisplayUseCase` | 표시 문자열과 `GoldState` 제공. 강화 비용 미리보기와 무료 여부는 `EnhanceManager`에서 받는다(§0-3.2 서버 미리보기 값) |
| UseCase | `ShowCurrencyChangesUseCase` | 다른 기능 응답의 변동 결과(초과량 등)를 받아 알림과 연출 요청을 만든다 |
| UseCase | `GetRunCurrencyStatisticsUseCase` | 결과 화면용 회차·누적 통계 제공 |
| Manager | `CurrencyManager` | `CurrencyConfigDto`, `CurrencyBalance`, 회차·누적 `CurrencyStatistics` 보관. `ApplySnapshot(CurrencySnapshotDto)`, `CanSpend`, 변경 이벤트. 서버 값과 어긋남이 의심되면 `CurrencyRepository`로 다시 읽는다 |
| Domain | 2.2의 클래스와 DTO | `CurrencyConfigDto`, `CurrencySnapshotDto`, `CurrencyRunStatsDto`, `CurrencyLifetimeStatsDto`, `CurrencyChangeDto` |
| Repository | `CurrencyRepository` | `user_currency`, `user_currency_lifetime` 자기 행 `select`(RLS 읽기 허용, §0-3.6). 쓰기 메서드는 없다 |

- `CurrencyConfigDto`는 `Core`의 `MasterDataManager`가 받아 `GameInstaller`가 `CurrencyManager` 생성자로 넘긴다(§0-3.5).
- 응답 반영: 판매·강화·상점 UseCase가 응답의 `state.currency`를 `CurrencyManager.ApplySnapshot`에 넘긴다(판매 ADR 2.7과 같은 방식). 재화 쪽 UseCase는 다른 기능을 부르지 않는다.
- 부족 사전 차단: 강화·구매 UI는 `CurrencyManager.CanSpend`로 버튼 상태와 "부족합니다" 알림을 정한다. 부족하면 RPC를 보내지 않는다. 새로고침 UI는 상점 무료 잔여량을 먼저 확인하고 무료가 없을 때만 에테르 부족으로 차단한다. 서버가 `NOT_ENOUGH_*`를 돌려주면 같은 알림을 띄우고 상태를 다시 불러온다(§0-3.2).
- 판매 버튼·보관함 버튼 강조(§9.4 아래 문단)는 `GoldState`를 받아 판매 UI(`SellPriceView`)와 보관함 UI가 정한다.
- 금화 이동 파티클과 판매 연출은 판매의 `SellEffectView`가 맡고, `GoldView`는 숫자 카운팅만 한다(§11.4).
- 참조 방향: `UI/Currency` → `Currency` UseCase → `CurrencyManager`, `EnhanceManager` → 각 Domain. `CurrencyRepository`는 `CurrencyManager`만 부른다.

### 2.8 기획서와 다르게 구현하는 부분

| 조항 | 기획서 | 결정 | 근거 |
| --- | --- | --- | --- |
| §3.1, §3.2, §17.2, §17.4 | 재화 변동 결과를 자동 저장(WebGL 저장) | 로컬 저장 없음. 각 행동의 RPC 트랜잭션 안에서 확정 | §0-3.6, I-01 |
| §8.1, §8.3 | 클라이언트가 지급·차감 계산 후 저장, UI 갱신 | 서버 내부 함수가 계산·확정, 클라이언트는 `state.currency`로 덮어씀 | §0-3.2 |
| §11.5 | 강화 비용 소비 시 골드 즉시 감소 | 강화 RPC 응답이 온 시점에 감소(망치를 내려칠 때) | I-03 |
| §7.1~§7.4 | 초기 재화 = 기본 + 도감 보너스 | 골드 최대 4000·에테르 최대 8 보너스 | ADR-010 |
| §9.3 | `Unrecoverable` 상태 | 열거형에서 뺀다. 진행 불가 판정은 게임 진행 기획서 후 추가 | I-06 |
| §10 | 복구 수단 검사, 긴급 복구 유물 | 구현하지 않는다. `emergency_recovery` 사유만 예약 | I-06 |
| §16.2 | 게임 오버 판정 → 결과 → 재시작 | 결과 화면 후 `start_new_run`. 게임 오버 판정 자체는 보류. 클리어 결과 화면은 지금 동작 | I-08, I-06 |
| §20.1 | `minGold`, `minEther` 설정값 | DB `check` 제약으로 고정 | 최소값 0은 바뀌지 않는 규칙 |
| §20.1 | `notificationDuration` 미정 | 1.5초 임시값, `is_placeholder = true` | UI 검증 전 제안 |
| §20.2, §20.5 | `CurrencySaveData` 한 덩어리 | 회차(`user_currency`)와 영구(`user_currency_lifetime`) 테이블 분리 | §0-3.6 |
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
| 네트워크 실패 | "재시도 / 타이틀로" 팝업, 같은 요청 ID로 재시도. 실패 중에는 재화 표시를 바꾸지 않는다 | I-07 |
| 회차 종료 | 결과 화면 후 새 회차. 재화와 회차 통계는 초기화, 누적 통계는 유지 | I-08 |
| 반올림 | 서버 `numeric round()`, 클라이언트 `MidpointRounding.AwayFromZero`. 단 골드 표시 축약은 절삭 | §0-3.2, §11.2 |

## 3. 결과

- 장점
  - 재화를 조작할 수 없다. 클라이언트에는 쓰기 경로가 아예 없다(공개 RPC 없음, 테이블 쓰기 권한 없음).
  - 상한, 초과 소멸, 통계 규칙이 `_currency_earn`/`_currency_spend` 두 함수에만 있다. 판매·강화·상점이 같은 규칙을 쓴다(§3.2 "모든 시스템에서 공통 규칙").
  - 매 변동마다 회차와 누적 통계를 같은 트랜잭션에서 올리므로 결과 화면 재진입이나 재접속 때 중복 합산이 없다(CUR-EX-39, CUR-TC-64·75).
  - 회차 테이블을 지우고 다시 만드는 방식이라 이전 회차 값이 새 회차에 섞이지 않는다.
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
| 긴급 복구, 진행 불가 상태 | `emergency_recovery` 사유 사용, `GoldState.Unrecoverable` 추가, §10.2 검사 순서 | 게임 진행 (SYS-11) |
| 데이터 저장 기획서 대조 | §17의 저장 항목·빈도와 이 ADR 비교 | 데이터 저장 (SYS-12) |
| 경고 색상, 알림 시간, UI 배치 | §9.5 색상, `notice_duration` 확정값 | UI/UX 기획서 |
| 초기 골드·상한 적절성 | `currency_config` 값 교체 | 경제·밸런스 기획서 |

## SYS-10 연동 결정

[도감 확정본](../codex/spec-fixed.md) · [ADR-010](../codex/adr.md). 기존 도감 보류 결정을 해제하며 다음 계약을 적용한다.

- 새 회차 시작 골드는 1000 + 장비 등록 보상(최대 1700) + 장비 완성 300 + 전체 완성 2000으로 최대 5000이다. 시작 에테르는 시너지 등록 수 + 시너지 완성 2로 최대 8이다. 현재 회차 잔액에는 소급하지 않는다.
- 무료 새로고침 잔여량은 상점 소유 상태다. 무료 잔여량이 있으면 에테르 0에서도 수동 갱신을 허용하며 에테르 소비 통계는 유지한다. 초기 에테르는 판매 실수령 누계에 넣지 않는다.
