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
