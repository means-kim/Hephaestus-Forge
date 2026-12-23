# CORE-12 · itch.io WebGL 빌드 전 점검

2026-12-23 기준 `integration/next`의 `97a730b`를 정적으로 검사했다. 대상은 Unity 6000.3.22f1, `Assets/01_Script`에서 Tests를 제외한 C# 468개 파일과 저장소의 빌드 설정이다. Editor, 빌드, 브라우저 실행, 서버 호출, Profiler 측정은 하지 않았다. [CORE-01의 이전 로그인·ping 결과](../features/currency/tasks.md)는 현재 버전의 전체 회차를 보증하지 않는다.

**빌드 전 우선 확인할 항목은 엔딩 저장 요청의 직렬화와 두 화면 수정본의 반영이다.** 아래 [#92](https://github.com/means-kim/Hephaestus-Forge/pull/92)와 [#100](https://github.com/means-kim/Hephaestus-Forge/pull/100)의 후속 수정은 점검 기준 커밋에 포함되지 않았다.

## 1. IL2CPP 코드 제거와 JSON

- [Assets/link.xml](../../Assets/link.xml)은 Supabase 계열 7개 어셈블리와 System.Text.Json을 보존한다. 게임 DTO는 각 선언의 속성을 확인했다. [Unity의 Preserve 규칙](https://docs.unity3d.com/6000.3/Documentation/Manual/managed-code-stripping-preserving.html)에 따라 형식과 속성을 따로 검사했다.
- DTO 96개 중 95개 형식과 `JsonPropertyName`을 쓰는 속성 601개에 각각 `[Preserve]`가 있다. [RpcRequestDto](../../Assets/01_Script/Core/4.Domain/RpcRequestDto.cs)는 예외다. [GameRpcRepository](../../Assets/01_Script/Core/5.Repository/GameRpcRepository.cs)가 읽기 전용 속성 5개를 직접 읽어 전송 매개변수를 만든다. `RpcResponseDto<TResult>.RunResult`도 `[JsonIgnore]`이며 `RpcResponseReader`가 별도로 채운다.
- **코드 제거 위험이 남는 곳**은 `RpcRequestDto` 생성자의 `JsonSerializer.SerializeToElement(payload)`에 넘기는 익명 객체다. [EndingProgressRepository.SaveAsync](../../Assets/01_Script/GameFlow/5.Repository/EndingProgressRepository.cs)와 [GameFlowRepository.ConfirmResultAsync](../../Assets/01_Script/GameFlow/5.Repository/GameFlowRepository.cs)의 `update_ending_phase` 요청은 익명 속성 `run_id`, `phase`를 쓴다. GameFlow 담당자에게 보존 표시가 있는 요청 DTO나 기존 방식의 명시적 키 사전으로 바꾸도록 요청한다. `ShopReplacement`의 익명 객체는 화면 비교용이다. 실제 제거 여부는 미확인이다.
- 배포 설정으로 로그인과 기획 데이터 로드, 장비·보관함·유물·시너지 상태 복원, `RpcResponseDto<TResult>` 중첩 결과 역직렬화를 확인한다. 엔딩은 `ending → credits → result → confirmed`마다 두 키와 같은 회차 ID가 전송되는지 확인한다. 인증값과 실제 계정 식별자는 기록하지 않는다.

## 2. 첫 입력과 소리

[Unity Web 오디오 안내](https://docs.unity3d.com/6000.3/Documentation/Manual/webgl-audio.html)에 따라 브라우저가 첫 입력 전 자동 재생을 막는 환경에서 시험한다.

- `TitleView.OnEnable`은 로그인 전에도 음악을 요청하고 Update는 첫 입력 전부터 타격음을 재생했다. #92의 `5a4d554`에서 두 소스의 자동 재생을 끄고 WebGL은 포커스가 있는 상태에서 첫 포인터 또는 키 입력을 받은 뒤 음악을 시작한다. 첫 입력 전 타격음은 버린다. 브라우저가 실제로 소리를 허용했는지는 별도로 확인해야 한다.
- 새 브라우저 프로필에서 itch.io 내장 프레임을 열고 5초간 입력 없이 기다린다. 클릭·터치·키보드를 각각 첫 입력으로 시험한다. 로그인 후 대장간 전환, 탭 왕복, 타이틀 재진입에서 이전 소리가 몰리거나 루프가 두 겹으로 들리지 않아야 한다. 프리팹에 실제 클립이 연결됐는지도 먼저 확인한다.
- `ForgeMusicView`는 같은 시작 시각에 레이어를 예약한다. 누락된 클립과 중복 슬롯을 제외하고 단계 변경 시 기존 루프를 유지한다. +99 전용 음악, 일반 복귀, 게임 오버와 엔딩에서 이전 루프가 남지 않는지 듣는다. 강화 타격음 0.08초는 유지한다.

## 3. 탭 이탈, 복귀와 종료

`ProjectSettings/ProjectSettings.asset`의 `runInBackground: 0`, `webGLCloseOnQuit: 0`을 확인했다. [Unity의 종료 콜백 제한](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/MonoBehaviour.OnApplicationQuit.html)과 [브라우저의 visibilitychange](https://developer.mozilla.org/en-US/docs/Web/API/Document/visibilitychange_event)를 고려해 종료 직전 전송 성공을 전제하지 않는다.

- `PlayTimeBinder`는 포커스 손실과 앱 일시정지를 합쳐 `TrackPlayTimeUseCase.SetAway`에 전달한다. `PlayTimeManager`의 5초 주기 저장과 이탈 저장, `AnalyticsFlushBinder`와 `CodexView`의 이탈 전송이 있다. 저장소에 브라우저 가시성 전용 jslib는 없다. 실제 iframe에서 포커스와 탭 가시성이 다르게 전달되는지 확인한다.
- 초심 상세에서 이미 버튼이 활성화된 뒤 탭을 떠나면 복귀 입력으로 도감이 시작될 수 있었다. #100의 `93e674b`는 이탈 시 클릭 대기와 입력 해제 상태를 비운다. 독립 .NET에서 실제 `EndingSequence`에 숨김 프레임을 넣고 수정 전 복귀 입력만으로 Codex 진입, 수정 후 Detail 유지와 해제 후 새 입력에서 Codex 진입을 확인했다. Update가 멈추는 경우의 콜백 경로도 EditMode 시험에 추가했다. 실제 Unity 시험은 남았다.
- +99 홀드 1.49초, 방어, 파괴·축복, 초심 상세, 본편, 크레딧, 미확인 결과에서 각각 탭 전환과 새로고침을 구분해 시험한다. 포커스·일시정지 해제 순서도 바꿔 본다. 이전 홀드 완료, 복귀 입력 자동 처리, 중복 음향·지급, 입력 잠금 잔류, 비활성 시간 누적이 없어야 한다. `FinalImpactView`와 별도 `BuffEffectView.Update`의 진행률이 어긋나지 않는지 확인한다.
- WebGL의 `TitleView.RequestExit`는 탭 닫기 안내를 표시하며 PC만 종료 요청을 전달한다. 안내 중 새 게임 교체를 차단하고 닫은 뒤 확인 문구와 버튼을 복원해야 한다. 저장 응답 전 탭을 닫은 경우 마지막 서버 확정값과 재접속 결과를 비교하고 손실 구간을 기록한다.

## 4. 스레드와 네트워크

[Unity Web 실행 제한](https://docs.unity3d.com/6000.3/Documentation/Manual/webgl-technical-overview.html)과 [네트워크 제약](https://docs.unity3d.com/6000.3/Documentation/Manual/webgl-networking.html)을 기준으로 점검했다. `webGLThreadsSupport: 0`이며 런타임 소스에서 직접 스레드 생성, Task.Run, ThreadPool, 동기 Wait/GetResult, TCP·UDP·WebSocket 직접 호출은 찾지 못했다. 패키지 내부 실행은 미확인이다.

[SupabaseClientFactory](../../Assets/01_Script/Core/5.Repository/SupabaseClientFactory.cs)는 자동 토큰 갱신과 Realtime 자동 연결을 끄고 [UnityWebRequestHandler](../../Assets/01_Script/Core/5.Repository/UnityWebRequestHandler.cs)를 주입한다. 인증 SDK의 Task를 기다리는 경로와 HTTP 핸들러의 TaskCompletionSource가 있으며 실제 전송은 메인 스레드 전환 뒤 UnityWebRequest로 한다. itch.io 원본에서 가입·로그인·갱신·RPC의 CORS 응답과 지연·취소·재시도 중 화면 응답성 및 동일 요청 ID 재사용을 확인한다.

## 5. 프레임 할당

런타임의 Update·LateUpdate 31곳에서 문자열 생성, 배열·컬렉션 생성, LINQ, 반복문을 검색하고 주요 호출부를 대조했다. 정적 검색으로 GC 할당량을 확정할 수 없다.

| 위치 | 관찰 | 실행 시 확인 |
| --- | --- | --- |
| GoldView.Update → GoldFormatter.Format | 숫자가 변하는 동안 매 프레임 ToString과 문자열 보간을 수행한다. | 재화 담당자가 만·억 단위에서 같은 표시값이 반복되는 프레임을 측정한다. 반복되면 표시 단위 변경 때만 갱신한다. |
| BuffIconView.Update, BuffEffectView.Update | 초가 바뀔 때 카운터를 갱신하고 효과는 풀을 순회한다. | 버프 4개 동시 획득과 반복 스킵에서 인스턴스 수와 GC.Alloc을 비교한다. |
| EndingView, EndingCreditsView | 자막은 줄 변경 때 교체하고 크레딧은 뷰포트 크기가 변할 때 다시 측정한다. | 긴 크레딧 스크롤과 전체 화면 전환을 따로 측정한다. |
| ForgeStageView, ForgeMusicView, FinalImpactView | 벡터·색상은 값 형식이다. 음악 클립 배열과 중복 제거 집합은 루프 예약 때 만든다. | 연속 타격과 단계 복원 때 메시 재생성 비용, 루프 재예약 횟수, 입력 잠금 해제 후 메모리를 확인한다. |

개발 빌드 측정이 허용되면 첫 로드와 예열 후를 구분하고 대기·연속 강화·파괴·도감·엔딩을 같은 해상도에서 반복한다. Profiler의 프레임별 GC.Alloc 바이트, 할당 호출 위치, 프레임 시간과 반복 후 메모리 추이를 기록한다. 최초 생성 비용과 지속 할당을 분리한다.

## 통합 확인 기록

실행 시 빌드 커밋, 브라우저와 버전, itch.io 내장·전체 화면 여부, 재현 단계, 기대값, 관찰값을 함께 남긴다. 가입 → 시작 → 강화 → 보관·교체 → 판매 → 구매 → 최종 강화 → 재접속 → 새 회차를 기준으로 클리어·게임 오버 복원, 누적 통계·시너지 기록을 대조한다. 분석 참여·거절·철회·전송 장애 각각에서 필수 저장 결과가 같은지도 확인한다. 이 기록 전까지 CORE-12와 SAV-28은 미확인으로 유지한다.
