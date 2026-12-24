# ADR-013. 플레이 데이터 수집과 분석

- 2026-12-22 · LOG-01 설계 결정 · [구현 작업](./tasks.md)
- [이벤트 원문](./spec-original.md) · [확정본](./spec-fixed.md) · [QA-01 지표 정의](../../qa/metrics.md) · [QA-02 비교 보고서](../../qa/report-template.md)
- [저장 ADR](../data-save/adr.md) · [DB-01 §16~27](../data-save/db-original.md) · [API-01](../data-save/api-fixed.md) · [게임 진행과 시간](../game-flow/spec-fixed.md) · [프로젝트 규칙](../../../CLAUDE.md)

## 1. 결정과 책임

**게임을 계속하는 데 필요한 기록과 선택적 분석 기록의 수명과 실패 처리를 분리한다.** 필수 도감·보상·개인 통계는 SYS-12가 보장한다. 분석은 참여자의 실제 행동과 서버 판정을 연결해 난이도·경제·이탈·통신 지연을 평가한다. 분석 누락 때문에 강화 요청을 다시 실행하지 않는다.

서버는 자신이 확정한 결과를 기록한다. Unity는 로컬 입력·표시·체류·관측 지연을 보낸다. 예를 들어 파괴 판정이 R11로 방어된 경우 서버는 시도 한 건과 방어 사실을 남긴다. 클라이언트가 방어 연출을 두 번 표시해도 실제 파괴 수는 0이다.

## 2. 참여 상태와 데이터 최소화

| 상태 | 수집과 전송 |
| --- | --- |
| `pending` | 꺼짐으로 표시한다. [Q22 안내문과 상세 보기](./spec-fixed.md)는 타이틀 설정에서만 연다. 열람하거나 닫아도 선택을 저장하지 않는다. 선택 전에는 선택적 이벤트를 만들거나 대기열에 넣거나 전송하지 않는다. |
| `accepted` | 서버가 참여를 확인한 뒤 발생한 이벤트만 수집한다. `analytics_preferences`에 안내문 버전과 선택 시각을 기록한다. |
| `declined` 및 철회 | 모든 게임 기능을 유지한다. 신규 수집과 전송을 즉시 멈추고 미전송분을 폐기한다. 서버는 확정 시점의 참여 상태를 다시 확인한다. 재참여해도 과거 미수집 구간을 소급 생성하지 않는다. |

참여 변경은 타이틀에서 가능하다. 변경 요청의 형식은 아래 "구현 계약"에 있다. 철회 요청의 응답이 늦으면 로컬 수집 중단을 유지하고 서버 상태를 재확인한다. 계정·세션 전환 시 이전 사용자의 대기열을 다른 사용자로 보내지 않는다. 참여 철회 이후 기존 서버 원본에는 §7의 보관 정책을 적용한다.

`analytics_player_id`는 서버에서 결정한다. 로그인 ID, 내부 인증 식별자, 비밀번호, 토큰, 인증 헤더, 요청·응답 전문을 보내지 않는다. 오류 문구와 호출 스택도 허용한 진단 항목만 남긴다. 전체 버튼 클릭이나 마우스 이동 경로는 수집하지 않는다. 로그인 전 참여를 확인할 수 없다면 해당 구간은 측정 불가로 표시한다.

### 구현 계약 (참여 변경)

`supabase/migrations/20261223100000_analytics_participation.sql`에 있다. 시험은 [verify-participation.sql](./verify-participation.sql)이다.

| 요청 | payload | `result` |
| --- | --- | --- |
| `update_analytics_participation` | `{"status": "accepted"\|"declined", "notice_version": "YYYY-MM-DD", "sequence": 1}` | `{"participation_status", "notice_version"}` |

- 공통 요청 형식을 쓰되 `run_id`와 `expected_version`은 비운다. 게임 저장과 무관하므로 저장 버전을 비교하거나 올리지 않고 `processed_requests`에도 남기지 않는다. 계정 행 대신 `analytics_preferences` 행을 잠가 게임 요청과 서로 기다리지 않는다.
- **`sequence`는 이번 로그인에서 몇 번째 선택인지다.** 다시 보낼 때는 같은 값을 쓴다. 서버는 마지막 순번보다 작거나 같은 요청을 반영하지 않고 지금 저장된 상태를 돌려준다. 그래서 먼저 보낸 참여 요청이 철회보다 늦게 도착해도 참여로 되돌아가지 않는다. 이전 로그인의 요청은 세션 검사에서 거절된다. 이를 위해 `analytics_preferences`에 `last_session_id`와 `last_sequence`를 더했다.
- 이미 저장된 선택을 다시 고르면 `selected_at`을 바꾸지 않는다.
- 안내문 버전은 `AnalyticsPreference.NoticeVersion`에 있다. 안내나 상세 내용을 바꾸면 함께 바꾼다.
- 수집 항목이 바뀌면 `AnalyticsPreference.ItemsVersion`을 새 `NoticeVersion`과 같게 올린다. 이보다 옛 버전으로 저장된 선택은 미선택으로 보고 타이틀 설정에서 다시 참여할 때까지 수집하지 않는다. 문구만 고쳤으면 `ItemsVersion`은 그대로 두고 이전 선택을 유지한다.
- 이 판단은 클라이언트만 한다. 다시 고르기 전까지 서버에는 옛 선택이 남아 있으므로, 서버가 직접 남기는 기록(ANA-06~13)의 항목을 바꿀 때는 그 마이그레이션에서 옛 버전의 선택을 `pending`으로 되돌려야 한다.

클라이언트는 `AnalyticsConsentManager`가 맡는다. `IsCollecting`이 참일 때만 이벤트를 만들고 보낸다. 참여는 서버가 확인한 뒤에, 거절과 철회는 누른 즉시 적용한다. 통신에 실패하면 1초, 2초, 4초 뒤에 같은 요청을 다시 보내고, 끝내 실패하면 화면에 알린다. 이때도 철회는 되돌리지 않는다. 전송은 `RequestStatusManager`를 거치지 않아 게임 입력을 막거나 로그아웃시키지 않는다.

2026-12-24 결정(B안)에 따라 로그인할 때는 계정의 저장된 선택만 읽고 안내창을 열지 않는다. 타이틀에는 참여 중일 때만 켜짐을 표시한다. 설정은 저장 실패 시에도 닫을 수 있으며 다음 로그인에서도 자동으로 열리지 않는다. 기존 참여·거절·철회와 안내 본문, 수집 항목은 그대로 유지한다.

## 3. 기록과 전송 경계

### 식별자와 시간

- `event_id`는 개별 이벤트 UUID다. 재전송에도 유지한다. `request_id`는 행동과 통신 기록을 연결한다. 같은 요청이 판매 여러 건과 재화 변동을 만들 수 있어 요청 ID만으로 이벤트를 제거하지 않는다.
- LOG-01 §2의 `run_id`, `event_sequence`, `event_type`, `event_source`, `occurred_at`, `elapsed_ms`, `active_ms`를 사용한다. 서버 발생과 클라이언트 발생을 구분한다. 수신 순서가 뒤바뀌어도 발생 시각·출처·순번을 유지한다. 순번만으로 서로 다른 이벤트를 병합하지 않는다.
- 게임·밸런스 버전, `test_round`, `test_group`, `is_test`는 서버가 회차와 대조한다. 개발자 조작이 포함된 회차 전체를 구분한다. 플레이 시간은 SYS-12 I-06~08을 따르고 통신 지연은 실제 관측한 밀리초를 쓴다.

### 서버 판정

1. [저장 ADR §4](../data-save/adr.md)의 신규 행동에서 필수 변경과 응답을 먼저 확정할 준비를 한다. 중복 응답 반환 경로에서는 분석 결과를 다시 쓰지 않는다.
2. 참여 여부를 확인하고 선택적 쓰기를 별도 예외 처리 범위에 둔다. 분석 쓰기만 실패하면 해당 쓰기를 취소하고 필수 변경과 응답은 커밋한다. 상위 게임 거래가 취소되면 그 결과 로그도 남지 않는다. 필수 저장 오류를 분석 오류로 처리하지 않는다.
3. 이 방식에서는 분석 일부가 누락될 수 있다. 분석 장애를 필수 기록의 재실행으로 복구하지 않고 보고서에 누락 구간과 표본 제한을 표시한다.

#### ANA-06·07 서버 거래와 회차

- 공통 `_run_request`가 참여자에 한해 행동 직전의 판정 입력과 도감 상태를 임시로 읽는다. 응답 전문이나 임시 값은 분석 테이블에 복사하지 않는다. 필수 저장과 응답 저장이 성공하면 참여를 다시 확인하고 선택 행이 잠긴 경우 수집을 생략한다. 분석만 별도 예외 범위에서 처리한다. 재전송은 이 경로 전에 반환한다.
- 서버 순번은 전용 시퀀스로 발급한다. 발생 시각은 거래 시각, 전체·실제 시간은 직전 확정 누계다. 게임과 밸런스 버전 및 테스트 조건은 회차에서 조회한다. 보관 정책은 기존 7종 그대로다.
- 새 회차에는 시작 재화·적용 도감 성장과 함께 run_start를 기록한다. 결과 단계에서 바로 새로 시작할 때만 run_restarted에 직전 회차 ID를 담는다. 교체는 기존 회차의 run_end에 replaced로 남긴다. 포기·게임 오버·클리어는 사유 사건과 별도로 run_end 한 건만 종료로 센다. load_game의 resume만 run_resume을 만든다.
- **정상 중단**은 타이틀 이동 저장이 성공하고 payload의 suspend가 JSON 불리언 true일 때만 run_suspend로 기록한다. `update_play_state`는 내부 저장 함수가 성공한 뒤 같은 거래에서 `_log_suspend`에 요청 ID와 payload를 넘긴다. 누락·false는 주기 저장이다. 클라이언트의 타이틀 이동과 실제 서버 연결은 별도 확인한다.
- **비정상 중단**은 다음 check 또는 resume에서 실행 ID가 달라졌으며 마지막 참여 기록이 시작·재개였을 때 한 번 추정한다. 정상 중단 후에는 추정하지 않는다. run_interrupted의 occurred_at과 last_activity_at은 마지막으로 확정된 게임 요청 시각이다. 단순 조회·가상 검사와 processed_requests에 없는 주기 저장은 제외한다. estimated=true와 detected_at을 남긴다. 최초 파괴 후 30초 내 추정만 있는 사람은 감지 시점부터 estimated30으로 분리해 확정 비율에서 제외한다.

### Unity 전송

- 참여가 확인된 클라이언트 전용 이벤트만 대기열에 넣는다. 30건 단위로 `submit_events`를 호출하고 탭 비활성화·타이틀 이동·중단·종료 때 잔여분 전송을 시도한다. 게임 저장을 먼저 처리하고 분석 응답이 화면 전환을 막지 않게 한다.
- Q23에 따라 대기열은 실행 중 메모리에 최대 1,000건을 보관한다. 한도 초과 시 발생 순서가 가장 오래된 미전송 건부터 제거한다. 전송 중인 묶음은 변경하지 않는다. 종료 시 남은 이벤트를 디스크나 브라우저 저장소에 기록하지 않는다.
- Q24에 따라 서버는 유효한 묶음의 처리 결과를 이벤트 ID별로 돌려준다. 성공·중복은 대기열에서 제거하고 형식 오류 등 확정 거절은 폐기한다. 일시 실패한 항목만 다시 묶을 때는 새 요청 ID와 원래 이벤트 ID를 쓴다. 응답 자체를 잃어 결과를 알 수 없으면 동일 요청 ID와 원래 내용으로 재전송한다. 어느 경우에도 참여 상태를 재확인한다.
- 서버는 현재 인증·세션·참여·회차 소유권과 허용한 출처·종류·필드를 검사한다. 서버 판정을 클라이언트가 등록할 수 없다. 이벤트 ID 중복은 한 번만 반영한다. 로그 등록은 `save_version`을 변경하지 않는다. `submit_events` 자체의 성공·실패·재시도로 추가 이벤트를 생성하지 않는다.

### 구현 계약 (클라이언트 이벤트)

`supabase/migrations/20261223110000_analytics_events.sql`에 있다. 시험은 [verify-events.sql](./verify-events.sql)이다.

`submit_events`의 payload는 `{"participation_sequence", "events": [1~30건]}`이고 `run_id`와 `expected_version`은 비운다. 회차 밖의 이벤트도 함께 보내므로 회차는 이벤트마다 적는다.

| 이벤트 필드 | 내용 |
| --- | --- |
| `event_id`, `event_type`, `event_sequence`, `occurred_at` | 필수. 순번은 실행 중 계속 커지고 시각은 UTC다. |
| `run_id`, `elapsed_ms`, `active_ms` | 회차 밖이면 null. `run_id`가 있으면 두 시간도 필수다. |
| `content_id`, `request_id` | 없으면 null |
| `data` | 아래 표의 종류별 값. 쓰지 않는 필드는 넣지 않는다. |

`result`는 `{"events": [{"event_id", "status", "reason"}]}`이고 보낸 순서와 같다.

| `status` | 뜻 | 클라이언트 처리 |
| --- | --- | --- |
| `saved`, `duplicate` | 저장함, 이미 받음 | 완료 |
| `rejected` | `UNKNOWN_TYPE`, `UNKNOWN_FIELD`, `INVALID_FIELD`, `INVALID_RUN` | 폐기 |
| `retry` | 일시 실패(`TEMPORARY`) | 그 이벤트만 새 요청 ID로 다시 보낸다. |

- **묶음 전체의 거절은 오류 코드로 온다.** 참여 중이 아니면 `ACCESS_DENIED`, 형식이 틀리면 `INVALID_REQUEST`다. 클라이언트는 `INVALID_REQUEST`면 그 묶음만 버린다. `ACCESS_DENIED`와 세션 오류면 대기열을 모두 버리고 수집을 멈추며, 게임은 그대로 둔다.
- **`participation_sequence`는 이번 로그인에서 마지막으로 저장한 선택의 순번이다.** 고른 적이 없으면 0이다. 서버의 값과 다르면 거절하므로, 철회하고 다시 참여한 뒤에 늦게 도착한 이전 묶음도 저장되지 않는다.
- **서버는 허용한 종류와 필드만 받는다.** `analytics_player_id`, `is_test`, `event_source`는 서버가 채운다. 강화 결과 같은 서버 판정은 목록에 없어 등록할 수 없다.
- 글자 값은 영문으로 시작하는 32자 이하의 식별자만 받는다. UUID, 토큰, 이메일, 문장은 들어오지 못한다. 로그인 ID는 형식만으로 구분할 수 없으므로 클라이언트에 넣을 필드를 두지 않는다. 오류 문구와 호출 스택을 담는 필드도 없다.
- 계정 행을 잠그지 않아 게임 요청을 기다리게 하지 않는다. 저장 버전과 `processed_requests`를 바꾸지 않고, 중복은 `event_id`로 막는다.

클라이언트는 `AnalyticsEventManager`가 맡는다. 화면은 `RecordAnalyticsEventUseCase.Execute(종류, content_id, data, request_id)`만 부른다. 응답을 받지 못하면 같은 요청을 1초, 2초, 4초 뒤에 다시 보내고, 그래도 실패하면 묶음을 그대로 둔 채 이벤트가 30건 더 쌓이거나 잔여 전송을 할 때 같은 요청을 먼저 보낸다. 일시 실패한 이벤트도 같은 간격으로 세 번까지만 바로 다시 보낸다. 서버가 다시 보내도 같은 오류로 답하면(408·429를 뺀 HTTP 4xx, 해석할 수 없는 응답) 그 묶음만 버린다. 붙들고 있으면 뒤의 이벤트를 보내지 못하기 때문이다. 1,000건에는 보내는 중인 묶음도 포함한다. 이 묶음은 버리지 않고, 기다리는 이벤트 중 가장 오래된 것부터 버린다. 탭 이탈, 회차에서 나올 때, 종료할 때 `AnalyticsFlushBinder`가 잔여 전송을 시도하며 화면 전환은 기다리지 않는다. 브라우저를 닫는 순간의 전송은 보장하지 않는다.

#### 철회, 계정 전환, 재참여

- **철회:** 누른 즉시 대기열과 응답을 기다리던 묶음을 버리고, 재전송도 멈춘다. 이미 서버로 떠난 요청은 되돌릴 수 없다. 철회보다 먼저 도착하면 저장되고, 나중에 도착하면 서버가 거절한다.
- **재참여:** 철회하기 전과 철회한 동안의 이벤트를 보내지 않는다. 다시 참여한 뒤에 생긴 이벤트부터 새 `participation_sequence`로 보낸다.
- **계정 전환:** 로그아웃하거나 다른 계정으로 로그인하면 대기열을 버린다. 두 계정이 모두 참여 중이어도 같다. 로그아웃할 때 남은 이벤트를 보내려고 기다리지 않는다.
- **관측하지 못한 구간:** 참여는 타이틀에서만 바꾸므로 철회하거나 다시 참여한 회차는 이어하기를 거친다. 철회한 채 이어서 한 횟수는 `game_runs.resume_count`에만 남으므로, 기록된 `run_resume`이 더 적으면 부분 관측이다. 다만 철회가 재전송으로 늦게 저장되면 기록된 이어하기 뒤에 철회될 수 있다. 이때 누계에 섞인 시간은 이미 수집한 기록의 `elapsed_ms` 간격으로 나눈다. 참여 중에는 5초마다 보내는 저장의 `network_request`가 남으므로, 간격이 15초(저장 간격 5초 + 제한 시간 10초)보다 벌어진 구간은 관측하지 못한 것으로 본다. 참여를 바꾼 시각을 따로 수집하지 않고, 비참여 구간의 이벤트도 만들지 않는다.
  - 저장의 통신 기록이 없는 회차는 0이 아니라 측정 불가다. 전송하지 못하고 사라진 기록도 같은 구간으로 보이므로 원인을 철회로 단정하지 않는다. 구간의 양 끝은 최대 15초까지 어긋날 수 있다.
- **저장하지 못한 철회:** 서버에는 아직 참여로 남아 있다. 실행 중에는 계정별로 기억해 두었다가 그 계정으로 다시 로그인하면 거절 상태로 시작하고 철회를 다시 보낸다. 게임을 완전히 끄면 이 기억도 사라지므로, 실패했을 때 화면에서 다시 시도하도록 알린다.
- 서버에 저장된 원본은 어느 경우에도 바꾸지 않는다. 만료 시각은 ANA-31에서 정한다.

#### 통신 기록

`AnalyticsNetworkManager`가 맡는다. `GameRequestManager`가 서버로 보낼 때마다 `StartAttempt`를 부르고, 끝나면 돌려받은 함수를 부른다. 참여 중이 아니면 아무것도 만들지 않고, 참여하기 전에 보낸 요청의 결과도 남기지 않는다. 분석 전송은 `GameRequestManager`를 거치지 않으므로 통신 기록을 만들지 않는다. 로그인과 기획 데이터 요청도 거치지 않아 남지 않는다.

- **`attempt_index`는 같은 요청 ID로 서버에 보낸 횟수다.** 1부터 센다. 토큰을 갱신하고 다시 보낸 것도 한 번이다. `retry_count`는 여기서 1을 뺀 값이다.
- **`is_success`는 서버가 요청을 받아들였을 때만 참이다.** 골드 부족 같은 거절은 거짓이고 `response_code`는 200, `error_type`은 거절 코드다. 그래서 통신 실패는 `response_code`가 비었거나 200이 아닌 것으로 센다.
- 응답을 받지 못하면 `received_at`, `latency_ms`, `response_code`가 비고 `error_type`이 `NETWORK_TIMEOUT`(제한 시간 초과) 또는 `NETWORK_ERROR`(서버에 닿지 못함)다. 제한 시간이 지난 뒤에 온 응답은 게임이 쓰지 않으므로 시간 초과로 남긴다. 그 밖에 `HTTP_ERROR`, `INVALID_RESPONSE`가 있다.
- `latency_ms`는 기기 시계와 무관한 시간으로 재고 줄이거나 자르지 않는다. `received_at`은 `sent_at`에 이 값을 더한 것이다.
- `input_block_ms`는 요청이 입력을 막기 시작해서 풀 때까지다. 재시도 간격과 다시 시도할지 묻는 시간을 포함하고, 그 요청의 마지막 시도에만 적는다. 연출이 막은 시간은 넣지 않는다. 입력을 막지 않는 저장(`update_play_state`)은 비운다.
- `connection_lost`는 자동 재시도까지 모두 응답을 받지 못했을 때 한 번만 남긴다. 한 번의 시간 초과는 `network_logs`에만 있다. 그 뒤 처음으로 응답을 받으면 `connection_restored`를 남기고, `duration_ms`는 두 이벤트 사이의 시간이다.
- `state_resynchronized`는 어긋난 화면을 `load_game`의 `sync`로 다시 맞춘 것이다. 이어하기는 넣지 않는다. `save_version_conflict`는 `VERSION_CONFLICT` 거절이다.

#### 오류 기록

`RecordErrorUseCase`가 맡는다. `AnalyticsErrorBinder`가 유니티의 예외 로그를 받아 처리하지 못한 예외를 `game_error`로 남긴다. UniTask의 `Forget`에서 난 예외도 이 로그로 온다.

- **예외 문구와 호출 스택은 보내지 않는다.** 로그인 ID, 토큰, 요청 본문이 섞일 수 있다. 기기 안에서 읽어 아래 값만 꺼내고 버린다.
- `error_type`은 예외 형식 이름이다. 다시 던진 예외는 맨 처음 원인을 쓴다. 이름으로 읽을 수 없으면 `unknown`이다.
- `error_system`은 호출 스택에서 예외가 난 곳에 가장 가까운 기능이다. 공통 코드에서만 났으면 `other`, 빌드가 호출 스택을 주지 않으면 `unknown`이다.
- `game_state`는 `playing`과 `outside_run`(타이틀, 결과 화면)이다. `network_state`는 게임 요청의 상태 `idle`, `waiting`, `delayed`, `failed`다. `previous_action`은 직전에 남긴 클라이언트 행동 이벤트의 이름이고 통신 기록은 뺀다. `build_type`은 `editor`, `development`, `release`다. `response_code`는 통신 기록에 있으므로 비운다.
- 같은 회차, 기능, 형식의 오류가 10초 넘게 끊기지 않고 되풀이되면 한 건이다. 매 프레임 나는 오류가 대기열을 채우지 않게 한다.
- 플레이어가 타이틀로 돌아가기를 고른 것(`RequestAbandonedException`)과 세션이 끝난 것(`AuthFailureException`)은 오류로 세지 않는다. 분석이 낸 오류도 되풀이를 막으려고 남기지 않는다.
- WebGL은 지금 설정(`webGLExceptionSupport: 1`)에서 코드가 직접 던진 예외만 알린다. null 참조나 배열 범위 오류는 남지 않을 수 있으므로 0건을 오류가 없었다는 뜻으로 읽지 않는다.

#### 입력과 화면 기록

다른 기능의 화면을 고치지 않고 `UI/Analytics/`의 컴포넌트가 입력 액션과 공개된 상태를 지켜본다. 회차 밖의 입력은 남기지 않는다.

- **강화 입력은 막힌 것도 `mouse_enhance`나 `keyboard_enhance`로 남기고, 막혔으면 `enhance_blocked`를 하나 더 남긴다.** 차단률은 `enhance_blocked` ÷ 두 입력의 합이다. UI 위의 클릭과 다른 창이 강화 입력을 끈 동안의 입력은 세지 않는다. `interval_ms`는 수단과 관계없이 직전 강화 입력과의 간격이고, 회차에 들어온 뒤 첫 입력은 비운다.
- `final_charge_cancel`은 1.5초를 채우기 전에 떼거나 벗어나거나 버튼이 사라졌을 때 홀드마다 한 번 남긴다.
- `shortcut_used`와 `input_blocked`는 단축키만 대상으로 하고, 버튼 클릭은 남기지 않는다. 막힌 입력에도 `content_id`에 단축키를 적는다.
- 창은 열린 시간을 닫을 때 적는다. 참여하기 전에 연 창은 닫을 때도 남기지 않는다. 타이틀은 창으로 세지 않고 `return_title`로 본다.
- `browser_inactive`와 `browser_active`는 포커스를 잃거나 일시정지된 때를 하나로 묶는다. 이탈을 남긴 뒤에 잔여 전송을 하므로 이 기록도 함께 나간다.
- `return_title`은 회차에서 나온 모든 경우에 남긴다. 통신 실패와 회차 종료도 포함하고, 이때는 이미 회차 밖이라 `run_id`가 비어 있다.
- `pause`는 일시정지 상태가 된 때, `resume`은 계속하기로 돌아온 때 남긴다. 멈춘 채 타이틀로 나가면 `resume`이 없고 `return_title`만 있다. 탭을 떠나 멈췄다면 `resume`의 `duration_ms`에 떠나 있던 시간도 들어간다. 저장 실패는 `network_logs`로 본다.
- `tutorial_step_shown`과 `tutorial_step_completed`의 `content_id`는 T01~T14다. `tutorial_start`는 T01이 나올 때 남기므로, 첫 강화 전에 다시 접속하면 또 남는다. 계정마다 첫 건을 쓴다.
- `tutorial_completed`는 보내지 않는다. 안내는 여러 회차에 걸쳐 나와 클라이언트가 전체 시간을 알 수 없으므로 T01~T14의 `tutorial_step_completed`에서 파생한다. 일부 단계를 관측하지 못한 계정은 판단하지 않는다.
- 첫 강화 안내 중에 누른 단축키는 `input_blocked` 대신 `tutorial_invalid_input`으로 남긴다. 안내가 보이지 않을 때 건너뛰면 `tutorial_skip`의 `content_id`는 `none`이다.
- 엔딩의 각 장면과 회차 결과는 창으로 센다. 이미 회차 밖이라 `run_id`가 비어 있고, 같은 접속의 순서로 앞의 회차와 잇는다. 시간에는 탭을 떠나 있던 동안도 들어간다.
- 상점, 보관함, 도감의 `duration_ms`는 화면이 열려 있던 시간이다. 확인창, 응답 대기, 연출, 탭을 떠나 있던 동안도 들어간다. 도감은 표지를 보여 주는 시간부터 센다.
- `shop_exit_without_purchase`는 상점을 연 때와 닫은 때의 회차 구매 횟수가 같으면 `shop_close`에 이어 남긴다. 갱신과 잠금만 하고 닫은 것도 들어간다. 회차가 끊겨 닫혔으면 보낸 구매의 결과를 알 수 없으므로 `shop_close`만 남긴다. 이때 `run_id`는 비어 있다.
- `inventory_open`은 관리 화면이나 보관할 칸을 고르는 화면을 연 것이다. 항상 보이는 보관함 칸, 드래그, 단축키로 바로 보관한 것은 세지 않는다.
- `codex_content_viewed`는 도감 카드를 직접 고르거나 관련 항목 링크를 누를 때마다 남긴다. 같은 카드를 다시 골라도 한 건씩 더하고, 화면을 다시 그리며 선택을 되돌린 것은 세지 않는다. 카드별로 머문 시간은 재지 않아 `duration_ms`가 비어 있다.
- `tutorial_help_open`은 다시 열린 도움말마다 한 건이다. 입력이 막혔거나 같은 도움말이 이미 열려 있으면 남기지 않는다.
- 엔딩과 게임 오버는 건너뛸 수 없으므로 `presentation_skip`의 대상은 반복된 버프 획득 연출뿐이다. 아직 보내지 않는다. `BuffEffectView`가 특별 축복을 건너뛴 것만 알려, 그것만 남기면 건너뛴 횟수가 실제보다 적게 나온다. 받아들인 건너뛰기마다 한 번 알리는 이벤트가 생기면 연결한다.

| 값 | 쓰는 것 |
| --- | --- |
| `pause`의 `reason` | `manual`(버튼, ESC), `inactive`(탭이나 창을 떠남) |
| `tutorial_invalid_input`의 `reason` | 누른 단축키 |
| `enhance_blocked`의 `reason` | `insufficient_gold`, `requesting`, `presentation`, `cooldown`, `target_reached`(99강 대기), `unavailable`(판매 등 다른 행동 중이거나 장비 없음) |
| `input_blocked`의 `reason` | `requesting`, `unavailable` |
| 단축키 | `sell`(F), `relic`(R) |
| 화면 | `relic_manage`, `sell_confirm`, `probability_detail`, `ending_birth`, `ending_detail`, `ending_codex`, `ending_story`, `ending_credits`, `run_result` |

목표 설정은 2026-12-24부터 보관함 창 안에 있어 `target_level` 화면을 따로 남기지 않는다. 보관함 체류로 집계한다.

#### 클라이언트가 보내는 이벤트

LOG-01 §2~15 중 클라이언트가 맡는 것만 적는다. 나머지는 서버가 기록한다(ANA-06~13). `!`는 필수 값이고, `content_id`는 표시한 이벤트에서만 필수다.

| LOG-01 | 이벤트 | `content_id` | `data` | 저장 테이블 |
| --- | --- | --- | --- | --- |
| §4 | `enhance_blocked` | | `reason!` | `game_events` |
| §4, 14 | `mouse_enhance`, `keyboard_enhance` | | `interval_ms` | `game_events` |
| §4 | `final_charge_start` | | | `game_events` |
| §4, 14 | `final_charge_cancel`(한 번만 만든다) | | `duration_ms!` | `game_events` |
| §5 | `inventory_open`, `inventory_close` | | 닫을 때 `duration_ms!` | `game_events` |
| §7 | `shop_open`, `shop_close` | | `ether`, 닫을 때 `duration_ms!` | `game_events` |
| §7 | `shop_exit_without_purchase` | | `duration_ms!` | `game_events` |
| §12 | `codex_open`, `codex_close` | | 닫을 때 `duration_ms!` | `game_events` |
| §12 | `codex_content_viewed` | 콘텐츠 | `duration_ms` | `game_events` |
| §13 | `tutorial_start`, `tutorial_help_open` | | | `game_events` |
| §13 | `tutorial_step_shown`, `tutorial_skip` | 단계 | | `game_events` |
| §13 | `tutorial_step_completed` | 단계 | `duration_ms!` | `game_events` |
| §13 | `tutorial_completed`(보내지 않고 파생한다) | | `duration_ms!` | `game_events` |
| §13 | `tutorial_invalid_input` | 단계 | `reason` | `game_events` |
| §14 | `screen_open`, `screen_close` | 화면 | 닫을 때 `duration_ms!` | `game_events` |
| §14 | `shortcut_used`, `presentation_skip` | 단축키, 연출 | | `game_events` |
| §14 | `input_blocked` | | `reason!` | `game_events` |
| §14 | `pause`, `resume` | | `reason`, `duration_ms` | `game_events` |
| §14 | `return_title`, `browser_inactive`, `browser_active` | | `browser_active`에 `duration_ms` | `game_events` |
| §15 | `session_refreshed`, `state_resynchronized`, `connection_lost` | | | `game_events` |
| §15 | `connection_restored` | | `duration_ms` | `game_events` |
| §15 | `save_version_conflict` | | `request_type!` | `game_events` |
| §15 | `network_request`(전송 시도 하나에 한 건, `request_id` 필수) | | `request_type!`, `attempt_index!`, `sent_at!`, `is_success!`, `is_timeout!`, `retry_count!`, `received_at`, `latency_ms`, `response_code`, `input_block_ms`, `error_type` | `network_logs` |
| §15 | `game_error` | | `error_system!`, `error_type!`, `game_state`, `current_level`, `response_code`, `network_state`, `previous_action`, `build_type` | `error_logs` |

#### 서버가 기록하거나 파생하는 이벤트

LOG-01 §3~15의 이벤트 111종은 위 표(36종), 아래의 서버 기록과 파생 중 한 곳에만 속한다. `network_request`는 LOG-01에 없는 전송용 이름이다. 서버 기록은 행동을 확정한 거래 안에서 남기고, 파생은 전문 테이블의 행을 읽어 센다.

| LOG-01 | 서버가 `game_events`에 남기는 이벤트 | 전문 테이블에서 파생하는 이벤트 |
| --- | --- | --- |
| §3 | `run_start`, `run_resume`, `run_suspend`, `run_abandon`, `run_game_over`, `run_clear`, `run_end`, `run_interrupted`, `run_restarted` | |
| §4 | `equipment_evolved`, `milestone_reached` | `enhancement_logs`: `enhance_attempt`, 결과 6종, `destruction_protected`, `level_drop_protected`, `final_attempt` |
| §5 | `equipment_batch_sell`, `equipment_store`, `equipment_swap`, `inventory_full`, `target_set`, `target_reached`, `target_auto_store`, `target_99_protected` | `sale_logs`: `equipment_sell`, `equipment_auto_sell` |
| §6 | `gold_insufficient`, `recovery_available`, `recovery_success` | `currency_logs`: `gold_earned`, `gold_spent`, `ether_earned`, `ether_spent`, `currency_refund` |
| §7 | `shop_generated`, `shop_refresh`, `shop_free_refresh`, `shop_lock`, `shop_unlock` | |
| §8~9 | `relic_purchase`, `relic_remove`, `relic_move`, `relic_trigger`, `relic_amplified`, `relic_charge_changed`, `synergy_discovered`, `synergy_activated`, `synergy_deactivated`, `synergy_triggered` | |
| §10 | | `destruction_logs`: `destruction_occurred`, `recovery_50`, `recovery_80`, `recovery_100`, `recovery_interrupted` |
| §11~12 | `buff_acquired`, `buff_triggered`, `buff_consumed`, `buff_expired`, `buff_removed`, `codex_discovered`, `codex_registered`, `codex_category_completed`, `codex_completed`, `permanent_bonus_updated`, `buff_level_recorded` | |
| §15 | | `network_logs`: `request_sent`, `request_completed`, `request_failed`, `request_timeout`, `request_retried` |

공통 필드 14개 중 `event_type`은 `game_events`에만 있고, 나머지 6개 테이블은 테이블이 곧 종류다. `event_id`, `analytics_player_id`, `run_id`, `event_sequence`, `event_source`, `occurred_at`, `elapsed_ms`, `active_ms`, `is_test`는 로그 행에 저장한다. `game_version`, `balance_version`, `test_round`, `test_group`은 `run_id`로 `game_runs`에서 조회한다. 서버와 클라이언트의 `event_sequence`는 따로 세므로 `event_source`와 함께 쓴다.

`request_sent`, `request_completed`, `request_failed`, `request_timeout`, `request_retried`는 따로 보내지 않고 `network_logs`에서 파생한다. `enhance_attempt`와 `final_attempt`는 `enhancement_logs`에서 파생하므로 클라이언트가 보내지 않는다.

## 4. 이벤트와 테이블

공통 컬럼은 DB-01 §16, 상세 컬럼은 §17~23, 이벤트명과 조건은 LOG-01 §3~15를 사용한다. 전문 테이블에서 파생 가능한 결과는 집계 시 한 번만 센다.

| 테이블 | 기록 단위와 해석 |
| --- | --- |
| `enhancement_logs` | 실제 판정 한 번에 한 행. 일반·최종, 장비 UUID와 종류, 단계·비용·무료 원인·콤보, 기본·최종 확률 6종, 보유·발동 효과, 보장·튜토리얼, 최초 판정·방어·최종 결과를 구분한다. 차단 입력과 홀드 취소는 시도에서 제외한다. |
| `sale_logs` | 판매한 장비마다 한 행. 지급 자격·무상 여부, 판매 경로, 투자 비용·가격·에테르를 기록한다. 일괄 판매는 `batch_id`로 연결한다. |
| `currency_logs` | `source_event_id`별 실제 재화 변동을 기록한다. 이전 잔액 + 실제 증감 = 이후 잔액이다. 상한 소실을 실수령에 합치지 않는다. 지불과 환급은 구분하고 묶음 판매 총액을 다시 더하지 않는다. |
| `destruction_logs` | 실제 파괴마다 독립된 복구 기록을 시작한다. 파괴 단계·당시 최고·효과·보상·계승, 첫 재강화와 50·80·100% 도달 시간, 비용·시도·재파괴·중단을 기록한다. |
| `game_events` | 진행·장비·보관함·상점·유물·시너지·버프·도감·튜토리얼·화면·조작의 개별 사건이다. `event_data`는 종류별로 허용한 항목만 사용한다. |
| `network_logs` | `request_id`와 `attempt_index`로 전송 시도를 구분한다. 발송·수신 시각, 원시 지연·재시도·입력 차단·결과를 보존한다. 응답이 없으면 수신 시각과 응답 코드는 NULL이다. |
| `error_logs` | 중복 전송을 제거한 장애 한 건마다 종류·기능·진행 상태·빌드·정제된 진단 정보를 연결한다. 일반 플레이어에게 원본 조회 권한을 주지 않는다. |

#### ANA-08·12 판정과 복구

- _log_plan이 판정 직전의 서버 확률 계산을 재사용한다. B02는 접수 시각 표본으로 활성 여부를 고른다. enhancement_logs 한 행에서 결과·방어·일반/최종 시도를 파생한다. steps에 기본·유물·시너지·버프 반영 후 확률을, 보장 여부는 최종 분포로 남긴다. 입력 간격과 통신은 클라이언트 관측값으로 구분한다.
- equipment_evolved는 장비별 5단위 상승 통과, milestone_reached는 회차 최고 기준 첫 통과다. 자동 처리 전의 level_after를 쓴다.
- 실제 파괴마다 destruction_logs 한 행을 만들고 기존 진행 건마다 재파괴 수와 시도·지불액을 누적한다. 첫 재시도와 각 목표의 최초 도달은 서버에 저장된 전체 시간 차이로 잰다. 계승으로 이미 도달하면 0이고 미도달은 NULL이다. recovery_details에 목표별 시간·시도·비용과 중단·종료를 남긴다. 중단 뒤 같은 회차에서 계속 추적하며 100% 또는 종료에서 닫는다.

### 기능별 이벤트 경계

| LOG-01 | 서버와 클라이언트가 나눠 기록할 내용 |
| --- | --- |
| §3 진행 | 새 ID의 `run_start`와 같은 ID의 `run_resume`을 나눈다. 중단·비정상 종료·자발적 포기·게임 오버·클리어·교체 사유를 구분한다. `run_end`와 사유 이벤트를 별도 종료 두 건으로 세지 않는다. 재도전은 이전 ID에 연결한다. |
| §4~6 강화·장비·재화 | 서버는 자동 판매 전 통과한 구간, 보관·교체·목표 처리, 부족·회생·재강화를 기록한다. 클라이언트는 입력 간격·차단·홀드·보관함 체류를 기록한다. §4와 §14의 `final_charge_cancel`은 한 번만 생성한다. |
| §7~9 상점·유물·시너지 | 확정 상품·확률·갱신 원인·무료·잠금, 구매·이동·충전·발동, 시너지 발견·활성·해제·기여를 서버가 기록한다. `relic_remove`는 교체 구매에 연결한다. 재조회·가상 회생 계산은 제외한다. 방문·미구매 종료·체류는 클라이언트가 맡는다. |
| §10~12 파괴·버프·도감 | 실제 파괴와 방어, 버프 지급·발동·소모·만료·제거를 구별한다. 재실행에 따른 제거는 사용으로 세지 않는다. 서버의 발견·등록·레벨·완성·성장 변경과 UI의 열람·확인을 구분한다. |
| §13~15 안내·조작·통신 | 튜토리얼 표시·완료·건너뛰기·도움말, 입력 수단·정지·복귀·탭 전환, 요청·재시도·충돌·재동기화·연결 장애를 기록한다. T01 성공은 서버 확정 건만 인정한다. |

#### ANA-11·13 서버 확정 콘텐츠

- 상점 버전 변경에서만 shop_generated를 만든다. 확정된 슬롯별 상품·등급·가격·잠금과 회차 최고 단계 및 도감 보정 후 등급 가중치를 기록한다. 잠금 해제 시간은 같은 상품·칸의 직전 잠금 이후 누계 차이다. 구매와 유료·무료 갱신은 ANA-10의 원인 사건을 공유한다. 교체 구매 성공만 relic_remove다.
- 배치와 충전은 동일 인스턴스의 차이로, 유물 발동은 확정된 효과별로 기록한다. 시너지 발견과 구성 전후 상태를 구분한다. 대기 효과의 지급과 실제 사용은 별도로 남긴다. 시너지 확률 기여는 그 조합의 지속 효과를 제외하고 같은 상한·하한을 적용했을 때와 다른 최종 확률만 기록한다. 동시 적용 시 각 효과의 차이를 합산하지 않는다.
- 파괴 버프는 인스턴스로 지급·발동·횟수 소모·만료·제거를 연결한다. B02·B04는 해당 효과를 제외한 최종 분포와 비교한다. 재실행 제거는 사용으로 집계하지 않는다. 잔량과 시간은 저장된 표본이 있을 때만 기록한다.
- 직전 도감의 상태·레벨 집합과 확정 스냅샷을 비교한다. 최초 발견·등록, 새로 얻은 버프 레벨, 카테고리와 전체 완성, 성장 갱신만 기록한다. 읽음·재조회는 제외한다.

## 5. 지표 계산과 비교 기준

분석 참여가 확인된 기록에서 중복과 개발자 테스트를 제외한다. 필수 저장만 있는 미참여 회차를 표본에 추가하지 않는다. 중간 참여·철회로 일부만 관측한 회차와 비정상 기록은 구분하고 지표별 제외 수를 밝힌다. 이어하기는 동일 회차다. 인원·회차·이벤트 수, 최초·반복, 버전과 테스트 조건을 분리한다. 분모가 0이면 측정 불가로 표시한다.

| 기준 | 집계 방법과 목표 |
| --- | --- |
| KPI-01 시간 | 완료 회차의 전체 시간 합계 ÷ 완료 회차 수, 실제 시간도 같은 분모를 쓴다. 핵심 플레이 비율은 실제 시간 합계 ÷ 전체 시간 합계다. 목표는 평균 10~20분과 60% 이상이다. 게임 오버·클리어를 나누고 포기·교체·중단은 별도로 표시한다. |
| KPI-02 난이도 | +5·15·30·50·75·99·100별 최초 회차 도달 인원 ÷ 최초 시작 인원이다. 건너뛴 단계도 최초 통과 시각에 도달로 센다. 전체 도달 회차와 클리어 회차의 시간을 분리한다. QA-01 §6 목표보다 10%p 이상 낮거나 시간이 30% 이상 길면 검토한다. |
| 복구 | 파괴 단계에 0.5·0.8을 곱해 내린 값과 원래 단계를 쓴다. +99면 +49·79·99다. 미도달 시간은 NULL로 두며 도달 건의 시간과 전체 실제 파괴 대비 복구율을 함께 낸다. S05 계승과 재파괴를 분리해 QA-01 §7의 구간별 목표와 비교한다. |
| 최초 엔딩 | 달성자별 첫 엔딩까지 회차 수의 평균·중앙값과 1·2·3회 이내 달성률을 낸다. 평균 목표는 2~3회다. 미달성 인원과 관찰 기간을 함께 표시한다. |
| KPI-03 이탈 | 5분 무행동·24시간 미복귀·테스트 종료까지 미복귀를 게임 종료 사유와 분리한다. 최초 파괴 후 30초 내 중단은 경험자 기준 10% 이하, +99 실제 파괴 후 재강화는 파괴 건 기준 80% 이상이다. 게임 오버 후 새 게임·엔딩 후 추가 플레이는 각 경험자 기준 70%·30% 이상이다. |
| KPI-04 비교 | 동일 초기 조건, 자연 진행, 동일 참여자, 신규 참여자의 최초 플레이를 나눠 1·2차를 비교한다. 변화량과 부작용, 숙련도·영구 성장의 영향을 함께 기록한다. |

#### ANA-09·10 판매와 재화의 서버 기록

- sale_logs에서 개별·자동 판매를 파생한다. 자동 판매는 판정 직후 단계와 직전 장비 UUID를 사용한다. 투자액과 시도 수는 해당 장비의 관측된 강화 기록 합계다. 미참여 구간의 비용은 알 수 없다.
- 일괄 판매는 equipment_batch_sell의 UUID를 batch_id로 공유한다. 장비별 가격·에테르는 상한 적용 전, 잔액은 거래 전체 기준이다. 실수령을 장비별로 나누지 않는다. currency_logs에만 단위별 거래 합계와 상한 소실분을 한 번 기록한다.
- source_event_id는 시작·강화·판매·구매·갱신의 이벤트를 참조한다. 강화 지출과 대성공 환급은 따로, 교체 구매는 서버 정산 차액만 재화로 기록한다. 회생 가능 판정 뒤 첫 강화에서 recovery_success를 남긴다. 가상 검사는 제외한다.
- 수동 보관·교체, 만석 도달, 목표 설정과 통과·자동 보관·+99 보호는 game_events로 구분한다.

### 판정과 성능 검증

- 결과별 기대 횟수는 시도마다 최종 적용한 확률의 합이다. 실제 횟수는 방어 전 최초 판정으로 센다. 일반과 최종, T01 보정, 성공·대성공 보장을 분리하고 개발자 강제 결과는 제외한다.
- 입력 접수 간격과 전송 지연을 분리한다. 요청별로 전송 시도를 먼저 묶어 강화 행이 복제되지 않게 한다. 일반 강화 응답 평균·중앙값·P95와 표본 수, 타임아웃·재시도를 따로 표시한다. 평균 100ms 이하·P95 200ms 이하가 목표다. 2초 응답은 2,000ms로 남긴다.
- QA-01 §11의 경제·판매·유물·시너지·버프·도감·튜토리얼·게임필·저장·오류 지표도 같은 표본 기준을 사용한다. 소표본은 추세로 표시하고 행동만으로 만족도나 인과관계를 확정하지 않는다.

## 6. Unity와 검증 도구

`UI/Analytics/`는 참여 안내와 설정을 표시한다. `Analytics/2.UseCase/`는 선택·전송 시점을 조율한다. `AnalyticsConsentManager`가 참여 상태를, `AnalyticsEventManager`가 대기열과 수신 확인을, `AnalyticsRequestManager`가 재전송을 담당하고 `AnalyticsRepository`만 Supabase를 호출한다. 이벤트 규칙과 서버 DTO는 `4.Domain/`에서 분리한다. UniTask와 기존 Installer를 사용한다. 공통 통신 계층에서 측정값을 전달할 때 분석 전송은 제외한다.

분석 SQL은 관리자 범위에서 실행한다. QA-02 §4~5에 환경·제외 기준·1차 수치를 기록하고 §6~8에 재현 단계·S1~S5·개선 가설·변경 이력을 적는다. §9~12에는 2차 조건별 비교, 부작용, 최종 검증과 미해결 항목을 남긴다. 원본 양식은 보존한다.

## 7. 보관과 만료 처리

Q25~26에 따라 서버가 매일 테스트 종료 시각에서 30일이 지난 대상을 찾아 7개 테이블의 해당 테스트 원본만 자동 삭제한다. 참여 철회·재참여는 기존 만료 시각에 영향을 주지 않는다. 개별 플레이 종료 시각과 테스트 종료 시각을 구분한다. 개인을 다시 식별하기 어려운 집계만 장기 보관한다. 게임 초기화와 분석 삭제가 서로 전파되지 않도록 참조 관계를 검사한다. 필수 진행·개인 기록은 분석 삭제로 바뀌지 않는다.

참여 변경 요청과 항목별 수신 결과의 필드, 테스트 종료 시각을 관리할 위치와 매일 삭제 작업을 실행할 시각은 [저장·분석 후속 항목](../data-save/spec-fixed.md)에서 추적한다. 테스트를 실행하기 전에는 목표값을 결과로 기입하지 않는다.
