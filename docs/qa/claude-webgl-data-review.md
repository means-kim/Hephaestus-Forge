# 웹 빌드의 데이터 형식 사전 점검

- 점검일: 2026-12-23, 기준: `integration/next` `57d15625`
- 배정: 메인 Claude의 "웹 빌드의 데이터 형식 사전 점검"
- 다시 실행: `node Tools/KpiCheck/claude-dto-contract.cjs`(약 7초, 로컬 메모리 PGlite만 쓴다)

**결함은 찾지 못했다.** 담당 세션에 넘길 제품 수정은 없다. Unity 컴파일, WebGL 빌드, 브라우저, 실제 서버는 확인하지 않았다. 코드 제거가 실제로 일어나는지는 빌드해야만 알 수 있다.

## 1. 보존 표시

`Assets/01_Script`에서 Tests를 뺀 DTO 99개, JSON 속성 607개를 원본에서 읽어 대조했다.

| 확인한 것 | 결과 |
| --- | --- |
| `[Preserve]`가 없는 DTO | `RpcRequestDto` 하나. 속성을 코드로 직접 읽어 전송 매개변수로 옮기므로 JSON 변환 대상이 아니다. |
| `[Preserve]`나 JSON 이름이 없는 속성 | 없음. `RpcResponseDto.RunResult`는 `[JsonIgnore]`이고 `RpcResponseReader`가 채운다. |
| 받는 형식 79개의 생성자와 setter | 모두 인수 없는 생성자와 공개 setter가 있다. 생성자에 인수가 필요한 `EndingPhaseRequestDto`, `RpcRequestDto`는 보내기 전용이다. |
| 익명 객체 | 전송에는 없다. `ShopReplacement.cs`는 화면 비교용이다. [이전 점검](webgl-check.md)이 지적한 엔딩 저장 요청은 `EndingPhaseRequestDto`로 바뀌었다. |
| 사용자 변환기, `JsonSerializerOptions`, `JsonConstructor` | 쓰지 않는다. |
| `Assets/link.xml` | Supabase 어셈블리 7개와 `System.Text.Json`을 `preserve="all"`로 지킨다. |

### 빌드에서 확인할 위험

제네릭 변환기는 `System.Text.Json`이 실행 중에 리플렉션으로 만든다. Unity 문서는 IL2CPP가 [어떤 형식 인수에도 동작하는 제네릭 코드를 만든다](https://docs.unity.com/en-us/engine/6000.3/manual/scripting-backends/il2cpp/scripting-restrictions)고 적지만, 값 형식 인수의 변환기가 모두 동작하는지는 이 점검으로 확인할 수 없다. 첫 WebGL 빌드에서 값 형식 인수를 쓰는 다음 요청을 한 번씩 보낸다.

| 형식 | 확인할 행동 |
| --- | --- |
| `Dictionary<string, Guid>` | 장비 판매 |
| `Dictionary<string, long>` | 상점 새로고침 |
| `Dictionary<string, int>` | 유물 이동 |
| `Dictionary<string, bool>` | 데이터 초기화 |
| `Dictionary<string, object>` 안의 `Guid`, `int`, `long` | 강화, 보관, 구매 |
| `IReadOnlyList<Guid>` | 일괄 판매 |
| `int?`, `long?`, `decimal?`, `bool?`, `Guid?`, `List<int>`, `int[]` | 불러오기 응답 하나에 대부분 들어 있다 |

실패하면 브라우저 콘솔에 `ExecutionEngineException`, `MissingMethodException` 또는 `NotSupportedException`이 남는다. 그때는 `codex-integration`에 형식 이름과 함께 넘긴다.

## 2. 요청과 응답

로컬 DB에 저장소의 마이그레이션을 모두 올리고 한 계정으로 회차를 진행했다. RPC 21개의 응답 122건과 기획 데이터 546행, `initialize_player`를 DTO와 대조했다.

| 구간 | RPC |
| --- | --- |
| 시작·불러오기 | `start_game`, `load_game`(check·sync·resume), `reset_game_data` |
| 강화 | `enhance_equipment`, `enhance_final`, `update_target_level` |
| 판매·보관 | `sell_equipment`, `sell_equipment_batch`, `store_equipment`, `swap_equipment`, `move_storage_slot` |
| 상점·유물 | `purchase_relic`(교체 포함), `refresh_shop`, `toggle_shop_lock`, `move_relic` |
| 저장·도감·튜토리얼 | `update_play_state` |
| 종료·결과 | `check_recovery`, `finish_run`, `update_ending_phase` |
| 분석 | `update_analytics_participation`, `submit_events` |

드문 응답인 파괴 방어, 유물 소진, S05 계승, 자동 보관·판매, 회생 제안, 포기, 게임 오버, 클리어, 새 게임 교체, 손상된 저장의 복구와 거절 응답 3종도 포함했다.

- **보내는 키:** 저장소 코드의 키와 서버 함수가 읽는 키가 일치한다. 키 집합이 정확히 같아야 하는 곳은 `move_storage_slot`과 `reset_game_data`이고 둘 다 맞다.
- **받는 키:** DTO의 모든 속성이 한 번 이상 같은 이름으로 왔다. 예외는 `RecoveryActionDto`의 `relic_id`와 `replace_relic_slot`이다. 회생 제안이 유물 구매일 때만 오며 `20261223030000_flow_judge.sql`에서 이름만 확인했다.
- **값의 형식:** 정수 자리에 null이나 `1.0`처럼 소수점이 붙은 값이 온 곳은 없다. `System.Text.Json`은 둘 다 오류로 처리한다.
- **응답에 따라 빠지는 키:** `EnhanceStateDto`는 보관·교체·구매에서 일부 키가 없다. `EnhanceManager.Merge`가 키가 있을 때만 덮어쓰므로 목표와 시도 횟수가 0으로 바뀌지 않는다. `ShopResponseDto.CodexEvents`가 없을 때도 `ShopEffectView`가 배열인지 먼저 확인한다.

DTO가 읽지 않는 서버 키는 `--verbose`로 볼 수 있다. 무시되므로 오류가 되지 않는다.

### 실제 C#으로 교차 확인

응답 122건을 `--dump`로 저장하고, 제품의 DTO와 `RpcResponseReader`를 .NET 10에서 컴파일해 읽었다. 역직렬화 오류는 없었다. 다시 쓴 값 44,854개도 원문과 같았다. 3건은 비교를 마치지 못했다. 응답에 없는 `JsonElement`를 비교 코드가 다시 쓰지 못해서이며 읽기는 성공했다. 게임이 쓰는 8.0.6이 아니라 .NET 10에 포함된 `System.Text.Json`으로 돌린 결과다.

## 3. 검사가 잡는 것

사본에 결함을 하나씩 넣어 모두 실패(exit 1)하는 것을 확인했다.

| 넣은 결함 | 검출 |
| --- | --- |
| DTO의 `[Preserve]` 제거 | 형식 이름 출력 |
| 받는 속성의 JSON 이름 변경 | 그 이름으로 온 응답이 없음 |
| setter를 `private`으로 변경 | 공개 setter 없음 |
| 요청을 익명 객체로 변경 | 파일 이름 출력 |
| `link.xml`에서 `Supabase.Postgrest` 제거 | 보존 없음 |
| 서버가 정수를 `9733.0`으로 반환 | 정수로 읽지 못함 |
| 서버가 정수 자리에 null 반환 | 정수가 아님 |
| 요청 키 이름 변경 | 검사에 없는 요청 키 |

새 RPC나 요청 키를 추가하면 이 검사도 실패한다. `rpcs` 표와 시나리오에 함께 추가한다.
시험은 단계·재화·상품을 저장에 직접 넣어 준비한다. 확률과 경제 규칙은 검사하지 않는다.
실행에는 `@electric-sql/pglite` 0.6.4가 필요하다. 저장소에는 넣지 않았으므로 [설치 방법](sql/README.md)대로 받고 그 `node_modules`를 `NODE_PATH`로 지정한다.

## 4. 웹 확인 전 서버 준비

기준은 `main` `61c49f4e`다. 저장소의 기록만 비교했고 실제 서버는 조회하지 않았다.

**기록으로는 웹 확인을 막는 항목이 없다.** 클라이언트가 부르는 RPC와 기획 데이터에 필요한 마이그레이션 63개가 모두 적용된 것으로 적혀 있다. 적용 허락 전인 네 가지는 `main`의 클라이언트가 쓰지 않는다. 기록 뒤에 서버가 바뀌었는지는 아래 조회로만 알 수 있다.

### 적용 상태

| 구분 | 항목 | 근거와 웹 확인에 미치는 영향 |
| --- | --- | --- |
| 적용 기록 있음 | 저장소의 63개 전부 | [서버 검증](server-check.md) 순서 17에 "모두 63개, 마지막 `log_recovery`"로 적혀 있고 저장소의 개수, 마지막 이름과 같다. 63개의 이름을 하나씩 적은 기록은 없다. |
| 적용 기록 없음 | 없음 | - |
| 적용 허락 전 | #152 개발자 도구 | 클라이언트도 `main`에 없다. 막지 않는다. |
| 적용 허락 전 | #158 분석 원본 자동 삭제 | 서버에서만 도는 작업이다. 막지 않는다. |
| 적용 허락 전 | #268 축복 시청 이력 | `main`의 클라이언트는 이 기록을 보내지 않는다. 막지 않는다. 저장 연결은 [SQL 적용 뒤에](claude-analytics-review.md) 내보낸다. |
| 적용 허락 전 | `run_end` 동의 조건 | 분석 기록만 바뀐다. 막지 않는다. |

### 기능별로 필요한 마이그레이션

"바꾼 것"은 RPC 본문을 마지막으로 바꾼 마이그레이션이다. 내부 함수까지 이어지므로 63개 중 일부만 있으면 안 된다.

| RPC | 만든 것 | 바꾼 것 |
| --- | --- | --- |
| `initialize_player` | `initialize_player` | `save_reset` |
| `get_balance_rules` | `balance_rules` | - |
| `start_game`, `load_game` | `run_start_load` | - |
| `update_play_state` | `play_state` | `save_recovery` |
| `enhance_equipment`, `enhance_final`, `update_target_level` | `enhance_transactions` | - |
| `sell_equipment`, `sell_equipment_batch` | `sell_transactions` | - |
| `store_equipment`, `swap_equipment` | `storage_transactions` | - |
| `move_storage_slot` | `storage_move` | - |
| `purchase_relic`, `refresh_shop`, `toggle_shop_lock` | `shop_transactions` | - |
| `move_relic` | `relic_slots` | - |
| `check_recovery`, `finish_run` | `flow_requests` | - |
| `update_ending_phase` | `run_finish` | - |
| `reset_game_data` | `save_reset` | - |
| `update_analytics_participation` | `analytics_participation` | - |
| `submit_events` | `analytics_events` | - |

`ping_auth`(`core_ping`)는 저장소 코드에 남아 있지만 게임이 부르지 않는다.
기획 데이터는 회차의 밸런스 버전으로 한 번에 받는다. 새 회차는 `0.1.1`(546행), 그 전에 시작한 회차는 `0.1.0`(544행)을 쓴다. `0.1.1`은 `combo_tiers`가 만든다.

### 사용자 허락 뒤에 돌릴 조회

모두 읽기만 한다. 로컬 DB에서 정상일 때의 값과, 함수 삭제·권한 변경·규칙 변경·보류 SQL 적용을 넣었을 때 달라지는 것을 확인했다. 기대값은 63개만 적용한 상태의 것이며 새 마이그레이션을 적용하면 바뀐다.

**1. 빠진 마이그레이션.** 기대값은 0행이다.

```sql
select e.name as missing
from unnest(string_to_array('core_ping core_tables initialize_player run_request run_record balance_rules currency equipment_data relic_rules relic_slots relic_actions equipment_core relic_contract enhance_base buff_base synergy_rules synergy_state synergy_actions synergy_relic_modifiers buff_snapshot_pending enhance_probability shop_rules shop_generation shop_transactions sale_rules sell_transactions buff_snapshot_stored codex_rules codex_entries shop_codex_reward codex_growth shop_codex synergy_codex_seen codex_progress buff_enhance_link enhance_transactions sell_codex storage_core storage_transactions run_start_load play_state run_finish ending_birth flow_judge flow_requests enhance_interval analytics_participation analytics_events codex_lore first_enhance log_run log_enhance log_economy tutorial_history log_content log_suspend relic_move_preview save_recovery shop_seen save_reset combo_tiers storage_move log_recovery',' ')) e(name)
where not exists (select from supabase_migrations.schema_migrations m where m.name = e.name);
```

**2. 없거나 권한이 다른 RPC.** 기대값은 0행이다. 나온 이름이 있으면 그 기능은 웹에서 멈춘다.

```sql
select e.name,
       count(p.oid) as functions,
       coalesce(bool_and(has_function_privilege('authenticated', p.oid, 'execute')), false) as player_can_call,
       coalesce(bool_or(has_function_privilege('anon', p.oid, 'execute')), false) as anon_can_call
from unnest(string_to_array('check_recovery enhance_equipment enhance_final finish_run get_balance_rules initialize_player load_game move_relic move_storage_slot ping_auth purchase_relic refresh_shop reset_game_data sell_equipment sell_equipment_batch start_game store_equipment submit_events swap_equipment toggle_shop_lock update_analytics_participation update_ending_phase update_play_state update_target_level',' ')) e(name)
left join pg_proc p on p.proname = e.name and p.pronamespace = 'public'::regnamespace
group by e.name
having count(p.oid) <> 1 or not bool_and(has_function_privilege('authenticated', p.oid, 'execute'))
    or bool_or(has_function_privilege('anon', p.oid, 'execute'));
```

**3. 함수 본문.** 기대값은 214개, `685d8f01c3f62655fdd7f4778d2e7634`이다. 이름은 맞고 내용이 옛것인 경우를 찾는다. Supabase가 만든 함수가 `public`에 있어도 값이 달라지므로, 다르면 결함으로 단정하지 말고 이름별 `md5(prosrc)`를 비교한다.

```sql
select count(*) as functions,
       md5(string_agg(p.proname || ' ' || md5(p.prosrc), ',' order by p.proname collate "C", md5(p.prosrc) collate "C")) as body
from pg_proc p
where p.pronamespace = 'public'::regnamespace and p.prolang <> (select oid from pg_language where lanname = 'c')
  and p.prosrc <> '' and not exists (select from pg_depend d where d.objid = p.oid and d.deptype = 'e');
```

**4. 기획 데이터.** 기대값은 다음 두 행이다.

| 버전 | 활성 | 행 | 본문 |
| --- | --- | --- | --- |
| `0.1.0` | false | 544 | `e996785334bfdb65f6247b3cc9916963` |
| `0.1.1` | true | 546 | `a76ae6bc885b0de529748282731ea011` |

```sql
select b.balance_version_id, v.is_active, count(*) as rules,
       md5(string_agg(concat_ws('|', b.system_type, b.content_id, b.rule_level, b.rule_data::text), ','
           order by b.system_type collate "C", b.content_id collate "C", b.rule_level)) as body
from public.balance_rules b join public.balance_versions v using (balance_version_id)
group by b.balance_version_id, v.is_active order by 1;
```

**5. 게임 버전.** 기대값은 `0.1.0`, 스키마 1, 활성 한 행이다. 없으면 새 회차를 시작할 수 없다.

```sql
select version_id, schema_version, is_active from public.game_versions;
```

**6. 허락 전 SQL이 이미 적용됐는지.** 기대값은 0행이다.

```sql
select e.name as applied
from unnest(string_to_array('dev_tools log_retention buff_presentation log_run_end_consent',' ')) e(name)
join supabase_migrations.schema_migrations m on m.name = e.name;
```

## 5. 회차 종료와 이탈의 집계

`node Tools/KpiCheck/claude-ends.cjs`(약 4초). 기존 시험은 포기와 교체를 가짜 행으로만 확인했다. 여기서는 한 계정이 실제 RPC로 다섯 회차를 끝내거나 떠나게 했다. 클리어는 결과를 보지 않고 닫은 경우다.

| 종료 | 21 표본 | 22 시간 | `run_end` | 결과 |
| --- | --- | --- | --- | --- |
| 클리어, 게임 오버 | 각 1회 | 각 1회, 완료 합계 2회 | 각 1건 | 맞음 |
| 포기, 새 게임으로 교체 | 각 1회 | 각 1회 | 각 1건 | 맞음 |
| 탭을 닫고 돌아오지 않음 | 진행 중 1회 | 진행 중 1회 | 0건 | 맞음 |
| 하루 뒤 이어하기 | 회차 수 그대로, 재개 1·추정 중단 1 | 그대로 | 0건 | 맞음 |
| 하루 뒤 새 게임 | - | 교체 1회로 끝남 | - | 맞음 |

첫 엔딩은 세 번째 회차, 24시간 미복귀와 최종 미복귀는 1명, 게임 오버 뒤 재도전과 엔딩 뒤 추가 플레이도 1명으로 한 번씩 나왔다.

### 찾은 문제: 첫 파괴 직후 떠난 사람이 중단으로 잡히지 않는다

- **재현:** 첫 파괴 직후 탭을 닫고 25시간 동안 돌아오지 않았다. `25-return.sql`의 결과는 `final_absent` 1, `base30` 1, `stopped30` 0, 중단율 0%다.
- **원인:** 탭을 닫으면 시간 저장만 요청하고 중단 표시는 보내지 않는다. 추정 중단은 다시 접속해야 남는다. 기록이 없는 채 30초가 지나면 계속 플레이한 것으로 센다.
- **영향:** 이 지표의 목표는 10% 이하다. 파괴를 겪고 바로 그만둔 사람이 많을수록 실제보다 좋게 나온다. 게임 진행과 저장에는 영향이 없다.
- **제안:** 파괴 뒤 30초 안에 마지막 유효 행동이 있고 그 뒤 5분 넘게 행동이 없으면 확정 표본에서 빼 `estimated30`에 둔다. 돌아온 사람에게 이미 쓰는 기준과 같다. 중단으로 확정해 셀지는 기준 결정이 필요하다.
- **담당:** codex-kpi. 고치면 위 검사의 `quit-after-break`가 `GAP closed`로 바뀐다. `--strict`를 붙이면 문제가 남았을 때 실패한다.

## 6. 모의 서버와 실제 연결의 차이

기준은 `integration/next` `e68a120c`의 `Tools/CaseCheck/web-mock.cjs`와 `Tools/LocalPlay/web-serve.cjs`다. 제품의 저장소 코드와 Supabase 8.19.0을 .NET 10에서 모의 서버에 연결해 실제로 보내는 요청을 기록했다. 실제 서버의 오류 형식은 [Supabase Auth 소스](https://github.com/supabase/auth/tree/master/internal/api)와 [PostgREST 문서](https://docs.postgrest.org/en/stable/references/errors.html)를 기준으로 만들어 같은 코드에 넣었다. 실제 서버와 브라우저는 쓰지 않았다.

### 고칠 것

| 번호 | 문제 | 영향 | 담당 |
| --- | --- | --- | --- |
| 1 | 모의 서버가 `GET /auth/v1/user`를 거절한다. 라이브러리는 토큰을 갱신한 직후 이 주소를 부른다. | 로그인하고 59분이 지나면 게임이 토큰을 갱신하다 실패해 로그아웃된다. **모의 서버에서만 생기는 실패다.** 긴 웹 확인에서 게임 결함으로 오해할 수 있다. | codex-kpi(`web-mock.cjs`), codex-integration(`web-serve.cjs`) |
| 2 | `UnityWebRequestHandler.CreateResponse`가 `GetResponseHeaders()`의 null을 검사하지 않는다. [Unity 소스](https://github.com/Unity-Technologies/UnityCsReference/blob/6000.3/Modules/UnityWebRequest/Public/UnityWebRequest.bindings.cs)는 읽을 헤더가 없으면 null을 돌려준다. | 주소가 다른 서버의 응답은 브라우저가 일부 헤더만 보여 준다. 본문이 없는 로그아웃 응답(204)에서 null이 될 수 있다. 다른 곳에서 로그인해 세션이 끝난 경우에는 안내 대신 `NullReferenceException`이 나온다. 같은 주소를 쓰는 모의 서버에서는 드러나지 않는다. 실제로 null이 되는지는 **미확인**이다. | codex-integration |

- **1번 재현:** 로그인 → `RefreshSessionAsync` → `AuthFailure.Unknown`(405). 사본에서 이 주소가 토큰의 사용자를 돌려주게 하면 갱신이 성공한다. 브라우저는 같은 주소의 GET에 `Origin`을 보내지 않으므로 `web-serve.cjs`의 `Origin` 검사와 POST 제한도 이 주소에서는 풀어야 한다.
- **2번 재현:** 로그아웃 응답에서 이 예외를 내면 `AuthRepository.SignOutAsync`를 그대로 통과한다. 로그아웃 버튼은 모든 예외를 받아 로그인 화면으로 돌아가지만 `AuthManager.ThrowIfSessionEndedAsync`는 막지 못한다. null이면 빈 목록으로 바꾸면 된다.

### 모의로 확인됨

| 항목 | 결과 |
| --- | --- |
| 주소와 방식 | 로그인, 가입, 갱신, 로그아웃, RPC의 주소와 POST가 모의 서버의 허용 목록과 같다. 빠진 것은 `GET /auth/v1/user` 하나다. |
| 헤더 | `apikey`, `Authorization`, `X-Client-Info`, `traceparent`, `Content-Type`을 보내고 RPC에는 `Content-Profile`을 더한다. 로그인 전 `Authorization`은 공개 키다. |
| 본문 | RPC의 인자 5개와 null, 가입의 `data.login_id`를 모의 서버가 같은 이름으로 읽는다. |
| 성공 응답 | 로그인, 가입, 계정 초기화, 규칙, 회차 시작, 로그아웃을 제품 코드가 읽는다. 만료 시각은 1시간 뒤로 계산된다. |
| 인증 거절 | 틀린 비밀번호와 중복 가입이 각각 맞는 안내로 바뀐다. |

### 실제 서버에서만 확인됨

"처리 확인"은 실제 형식의 응답을 제품 코드에 넣어 본 결과다. 서버가 그렇게 응답하는지까지 확인한 것은 아니다.

| 항목 | 모의 서버와 다른 점 | 처리 확인 |
| --- | --- | --- |
| CORS 사전 요청 | 모의 서버는 게임과 주소가 같아 생기지 않는다. | 같은 8.19.0으로 로그인과 RPC의 POST가 2026-12-22 WebGL 빌드에서 통과했다(CORE-01). 토큰 갱신 뒤의 GET, 로그아웃, itch.io 주소에서는 미확인이다. |
| 만료된 토큰 | 모의 토큰은 시간이 지나도 만료되지 않는다. | 401 `PGRST303`은 갱신 뒤 한 번 더 보내는 오류로 분류된다. |
| 로그아웃하거나 갱신한 뒤의 옛 토큰 | 모의는 바로 401이다. 실제 서버는 만료 전까지 RPC를 받고, 로그아웃했으면 `AUTH_REQUIRED`로 거절한다([서버 검증](server-check.md) 순서 3). | 두 형식 모두 처리 코드가 있다. |
| 권한 거절 `42501` | 모의에는 없다. 로그인 전 401, 로그인 뒤 403이다. | 401은 갱신, 403은 재시도 없는 실패로 분류된다. |
| 없는 함수 | 모의는 자체 404다. 실제는 `PGRST202`다. | 재시도 없는 실패다. |
| 약한 비밀번호, 요청 한도 | 모의에는 없다. | 가입과 로그인은 맞는 안내로 바뀐다. 갱신 중 429를 받으면 잠시 뒤 다시 시도하지 않고 로그아웃된다. |
| 서버 오류와 시간 초과 | 모의는 요청을 하나씩 처리하고 늦지 않는다. SQL 오류는 모두 400이다. | 500, 502(HTML), 504, 522, 연결 실패는 모두 재시도 대상으로 분류된다. |
| 갱신 토큰 재사용 | 모의는 한 번 쓰면 바로 거절한다. 실제 서버는 설정한 짧은 시간 동안 다시 받을 수 있다. | 거절되면 세션 만료로 안내한다. |

라이브러리는 `X-Supabase-Api-Version`을 보내지 않으므로 Auth 오류는 `error_code`가 있는 형식으로 온다. 모의 서버도 이 이름을 쓴다. 라이브러리를 올려 새 형식(`code`만 있음)을 받게 되면 틀린 비밀번호도 알 수 없는 오류로 바뀌므로 다시 확인한다.

## 7. 오늘 바뀐 저장·판매·결과 응답

기준은 `57d15625`에서 `c4127ad1`까지이고, 로컬 DB에서 확인했다. 어긋난 것은 없다. 그 뒤 `b75f0269`까지는 문서만 바뀌었다.

| 대상 | 결과 |
| --- | --- |
| 형식 검사(`claude-dto-contract.cjs`) | 문제 0건 |
| 종료 검사(`claude-ends.cjs`) | 다섯 종료가 한 번씩 집계된다. 5절의 `quit-after-break` GAP 1건은 그대로다. 수정(`699cd7e7`)이 codex-kpi의 로컬 브랜치에만 있고 통합되지 않았기 때문이다. |
| 서버 SQL, DTO, `link.xml` | 바뀌지 않았다. |
| 판매 | 확인창을 연 뒤 대상이나 정산이 바뀌면 보내지 않는 조건만 늘었다. 요청과 응답 형식은 같다. |
| 끝난 회차 조회(`load_game`의 `check`) | 본편 전(`birth`)과 결과 확인 뒤에는 `run_result`가 없고, 엔딩·크레딧·결과에서는 상태와 단계가 맞는 결과가 온다. 게임 오버와 포기도 같다. `SaveScreenManager`의 일치 검사가 이 응답을 모두 받는 조건임을 코드로 대조했다. |

열린 PR #353의 저장 결과 단계 검증은 통합본에 없어 확인하지 않았다.
