# 최종 도전과 회차 종료 검사

2026-12-23 · 기준 `3620f8e` → 검사 코드 `74c76b8` · Windows .NET 10 / NUnitLite 3.14

## FLW-30 상태 대응표

2026-12-24 · `711972d7` 기준으로 [원문 §23](spec-original.md)과 [ADR §1](adr.md)의 전환을 [GameInstaller](../../../Assets/01_Script/Core/GameInstaller.cs)에서 각 화면까지 추적했다. 아래 표는 코드 대조 결과다. 제목의 상태 이름은 기획 용어이고, 실제 분기는 회차·강화·안내·결과 담당 코드에 나뉜다.

| 상태 | 진입 조건과 코드 | 다음 전환과 복귀 |
| --- | --- | --- |
| Title | `TitleBinder.OpenAsync`에서 `CheckRunUseCase`로 저장을 조회한다. | 미확인 엔딩·결과를 먼저 연다. 그 외에는 `HasRunInProgress`로 이어하기와 시작을 구분한다. 이어하기는 `RunManager.ResumeAsync`로 시작 보상과 연출을 건너뛴다. |
| Starting | 새 게임·교체 성공 시 `TitleBinder.NewRunStarted`가 `RunOpeningView.Play`를 호출한다. 재도전은 `RunResultBinder.CheckRetry`가 새 회차 ID를 확인한다. | 시작 연출이 끝나면 입력을 돌려주고 T01 이력에 따라 Tutorial 또는 Playing으로 간다. 이탈 때는 시작 연출을 취소한다. |
| Tutorial | `TutorialManager.Restore`가 이력을 읽고 `Mandatory`가 T01 미완료를 판정한다. | 첫 성공 확정 후 `FirstSucceeded`가 안내를 넘기고 다른 입력을 허용한다. |
| Playing | `RunManager.EnterAsync`가 상태를 복원하고 회차 밖 잠금을 해제한 뒤 `Entered`를 알린다. | 강화는 Enhancing으로 간다. 복원·판매·교체·구매 뒤에는 활성 장비와 최신 회생 판정으로 다시 분기한다. |
| Enhancing | `EnhanceManager`가 일반 요청을 접수하면 `Requesting`으로 바뀐다. | `PresentAsync`가 일반 결과는 즉시, 입력을 막는 결과는 타격 뒤 반영한다. 대기 종료 후 일반 강화·최종 대기·회생·소진을 구분한다. |
| FinalReady | `EnhanceDisplay.FinalEquipmentId`는 최종 미리보기가 준비되고 정지한 장비 ID가 일치해야 생긴다. `FinalChallengeBinder.Refresh`가 화면을 연다. | 새 입력만 받는다. `Exit` 뒤에는 이전 장비로 재진입하지 않고 `Resume`에서 복원된 장비를 확인한다. |
| FinalCharging | `HoldButtonView.OnPointerDown` 또는 선택 뒤 `ReadSpace`에서 새 홀드를 시작한다. | 단순 해제는 진행도만 초기화한다. 메뉴·이탈은 `CancelHold`로 선택도 지운다. 1.5초에 `Completed`를 한 번 보낸다. |
| FinalResolving | `FinalEnhancePanel`이 완료를 받아 `FinalEnhanceUseCase.ExecuteAsync`를 호출한다. | `FinalImpactSequence`의 공통 1초를 포함해 방어 2.5초 뒤 같은 장비로 대기하고 파괴 3초 뒤 신규 장비로 재판정한다. 성공은 `Leave`를 거쳐 Ending으로 간다. |
| Recoverable | `GameFlowManager.ApplyAsync`가 잠금 해제 뒤 최신 판정을 적용한다. `SetRecovery`는 실제 시간과 B02를 정지하고 `RecoveryView`는 첫 행동을 표시한다. | 새 판정 대기 중 이전 포기 확인을 닫는다. 회복·이탈 시 자체 정지를 해제한다. 포기 성공은 Result로 직행하고 소진만 GameOver로 간다. |
| Paused | `PauseRunManager.Pause` 또는 `SetAway`에서 진입한다. 요청·연출 중 이탈하면 `Refresh`가 입력 반환을 기다린다. | 계속하기는 기존 회차로, 중단 저장 성공은 Title로 간다. 실패하면 재시도 또는 손실 확인을 거친다. |
| GameOver | 최신 판정이 `exhausted`일 때만 `GameFlowManager.EndAsync`가 `PlayGameOver`를 기다린다. | `GameOverView`의 3초 뒤 유효한 판정이면 이탈한다. `RunEndManager`가 보관한 결과를 전달한다. 중단 후 미확인 결과는 조회로 복원한다. |
| Ending | `EndingBinder.StartPhase`가 새 성공의 `birth`와 조회된 `ending`을 구분한다. | 새 성공은 초심 7초 → 상세 입력 해제와 새 확인 → 해당 도감 연출 → 본편 순서다. 본편 복귀는 본편 처음부터 재생한다. |
| Credits | `EndingSequence`에서 본편 20초 뒤 자동 진입한다. 저장 단계가 `credits`이면 처음부터 다시 스크롤한다. | 종료 시 `EndingProgressManager.AdvanceAsync`가 단계별로 저장한다. 결과 저장 실패 시 재시도를 제공한다. |
| Result | `RunResultSummary.CanChoose`는 `result`에서만 참이다. `RunResultView.Refresh`가 종료 기록을 표시한다. | `RunResultChoiceManager.ChooseAsync`는 타이틀 이동 시 `confirmed`, 재도전 시 새 게임을 요청한다. 응답 유실 시 `RecoverAsync`가 확인 여부와 새 ID를 조회한다. |

회차 수명은 `RunSummaryDto.Status`와 `RunResultDto.Status`로 구분한다. 진행 중 회차의 교체는 이전 회차를 `replaced`로 마감하고 새 ID를 받는다. 접속 이력은 `RunRepository`의 실행 ID, 이어하기 모드와 `PlayTimeManager`의 중단 저장으로 구분한다. 메뉴는 `GameInstaller`의 창별 열림·닫힘 처리와 `HoldCancelBinder`가 담당한다. 메뉴 닫기나 탭 이탈만으로 포기 요청을 보내지 않는다.

## FLW-40 종료 재화 표시

[재화 원문 §15.2](../currency/spec-original.md)에는 회차와 전체 누적을 각각 표시하도록 되어 있다. [재화 확정본 §5](../currency/spec-fixed.md)는 회차 수입·지출과 판매 에테르 실수령 누계를 구분하며 마감 때 중복 합산하지 않는다.

KPI 담당이 `711972d7`에서 메모리 PGlite로 관찰한 값이다. 각 칸은 골드 획득 / 골드 소비 / 에테르 획득 / 에테르 소비 순이다.

| 종료 경로 | 결과의 회차 통계 | 해당 응답의 별도 `state_changes.currency.lifetime_stats` |
| --- | --- | --- |
| 최종 성공 | 2550 / 113899 / 2 / 2 | 5100 / 113909 / 4 / 4 |
| 강화 실패로 소진 | 2550 / 20 / 2 / 2 | 5100 / 30 / 4 / 4 |
| 동기화로 소진 | 2550 / 10 / 2 / 2 | 5100 / 20 / 4 / 4 |
| 포기 | 2550 / 10 / 2 / 2 | 미수신 |

엔딩 단계 저장과 네 경로의 재조회·새 로그인 조회에는 누적 재화가 없다. 종료 뒤 동기화·이어하기는 거절된다. [RunResultText.Details](../../../Assets/01_Script/UI/GameFlow/RunResultText.cs)는 이번 회차의 네 값만 표시한다. 별도 `CurrencyResultStatsView`는 씬에서 비활성이고 초기화 뒤 표시 호출이 없다. 누적값이 없을 때 0을 표시하는 경로는 코드에서 발견되지 않았다. 재접속까지 같은 누적값을 표시하려면 종료 시점의 네 값이 결과와 함께 보존되고 재조회에서도 제공되어야 한다. 실제 WebGL 화면은 미확인이다.

## 격리 GameScene Play 후속 관찰 · FLW-59·62

12월 23일 visual의 `f99e700d` 보고다. 모의 인증과 Play마다 초기화되는 메모리 RPC를 사용했다. #269 포함, #275 및 CPR-01 기록음 수정 전이다. 이전 로그인 차단 캡처와 별도로 집계한다.

| 확인 구간 | 실제 관찰 | visual 보관 자료 |
| --- | --- | --- |
| 1920×1080 | 같은 Play에서 저장 후 이어하기 시 1,000G와 +1 유지 | local-saved, local-resumed |
| 1440×1080 | 잠금 이동, 판매 후 1,011G, 첫 칸에 +1 보관. 교체 확인에서 Esc 후 상세 유지 | local-lockA/B, sell, stored, realconfirm/realcancel |
| 교체 경로 | 상세 교체는 Details가 클릭을 가렸다. 하단 직접 교체는 성공했다. | local-hitdepth.txt, local-rackaccept.txt, rackdone.png |
| 도감 | Esc 한 번에 도감만 닫힘 | local-card0, closecard |
| 연속 입력 | 약 0.2초 간격으로 Space 5회, 강화 응답 로그 3건 증가, 혼합 오디오 피크 0.6205 | burst.txt, audio-burst.txt, rpc-names.txt |

응답 로그 순서로 요청 수나 나머지 입력의 처리 원인을 판정하지 않는다. SE25 단독 재생·최종 도전·엔딩·크레딧과 Play 재실행 복구는 이 관찰에서 미확인이다.

### 일반 타격과 +100 기록음의 판정 범위

visual의 `7ced9867` 격리 Play(1440×1080, #291 포함·#299 제외)에서 [CPR-01의 두 입력 사례](../../qa/claude-play-review.md)와 `qa2-pair26-events.txt`를 대조했다. 0.194초 간격은 응답이 1건만 늘어 연타 근거에서 제외한다. 0.257초 간격은 응답 누계가 3→5로 늘었다. 0.061초에 기록음 대기를 관찰했고 두 번째 입력(0.269초) 뒤 0.367초에 SE25 전용 소스가 활성화됐다. 0.946초에는 비활성 상태였다.

두 번째 응답이 재생보다 앞섰는지, 개별 재생 횟수와 실제 청취 결과는 미확인이다. +100은 #299 포함 후보에서 성공 직후 화면을 떠날 때 SE25가 시작되고 끝까지 들리는지 별도로 확인한다.

## 초기 격리 시험 결과

격리 프로젝트에서 137건 통과, 실패 0건. 아래 131건은 저장소의 시험 메서드를 사용했고 6건은 임시 모의 검사다. 순수 C#과 DTO를 사용하고 Unity 수학 함수, 컴포넌트, 시계, 입력과 오디오 장치는 대역을 썼다. 뷰의 정적 메서드는 원문에서 발췌했다. 임시 프로젝트는 저장소에 포함하지 않았다. Unity 컴파일·EditMode·실제 프레임·청취·WebGL·서버는 미확인이다.

| 대상 | 실행한 검사와 결과 |
| --- | --- |
| FLW-37·38·53·54 / GF-09 | HoldButtonViewTests 13건, FinalChallengeSequenceTests 27건. 1.49초에 해제·이탈·비활성화·포커스 상실·일시정지·외부 취소 후 진행도 0과 새 누름 필요, 30~144fps 표본에서 1.5초 완료 1회. 진입 3초·1초, 중단을 제외한 공통 1초, 성공 인계 및 방어 2.5초·파괴 3초 종료 경계 통과. |
| FLW-32 / GF-02·09 | GameFeelTests 7건. 미확정·복원·이전 회차·동일 요청 배제, 슬롯과 알림 보존, 세 최종 결과의 SE29 키·줌·진동 동일, 섬광 없음. 실제 요청 재전송과 낮은 버전 응답 차단은 미확인. |
| FLW-39·40·55·56·60 / GF-16 | EndingVisualTests 33건, FlowBinderTests 10건. 초심 7초 → 기존 입력 해제와 새 확인 → 필요할 때만 도감 완료 신호 1회 → 본편 20초 → 자동 크레딧 20초 이상 → Done. 중단 시 본편·크레딧 시작점, 재시작 시 다른 회차 ID 필요. 실제 도감 3초·5초와 결과 저장은 미확인. |
| FLW-36·40·52 / GF-16 | RecoveryVisualTests 20건, RunResultTextTests 6건. 첫 행동 6종과 위험 문구, 부족액 강조 복원, 게임 오버 맥동·암전, 포기와 소진의 결과 분리, 중복 선택·지난 회차 실패 무시. GameFlowManager의 포기 성공 시 Leave와 소진 시 PlayGameOver 대기 분기는 코드 대조만 했다. |
| FLW-51·58 / GF-11 | ForgeMusicMixTests 15건. 누락·중복 트랙, 단계 건너뛰기, 복원과 정지 검사. ForgeStageView는 이전 단계 이하 성장 요청을 거르고 최종 타격 중 8단계 배경을 보류한다. 장비 현재 단계와 배경 최고 단계의 실제 동시 표시는 미확인. |

## 수정 전후와 모의 검사 6건

- **방어·파괴 2건** — FinalChallengeBinder에 +99 → Requesting → Animating → 타격 종료 → Cooldown → 같은 장비 TargetReached 또는 Idle을 전달했다. 방어 시 기존에는 진입 차단이 1초 더 붙었다. `b188dea` 이후 같은 장비만 즉시 대기하고 다른 +99는 진입을 다시 시작한다. 파괴 시 대장간 음악 배율은 1로 복귀했다. 실제 입력 토큰과 축복 종료의 합산은 미확인이다.
- **GF-03·09 두 건** — 성공과 기록 갱신을 함께 전달하고 0.9초에 일시정지 또는 포커스 이탈 후 복귀했다. 기존에는 일시정지 복귀 첫 프레임에 기록음 1회가 발생했다. `74c76b8`에서 복귀 프레임 0회, 다음 0.1초 후 1회였다. 확대 중 ResetEffects 호출 뒤 위치·배율과 재생 속도 원복을 확인했다.
- **GF-11 두 건** — ForgeMusicView에 서로 다른 8개 모의 트랙을 연결했다. 1~8단계의 활성 트랙, 상점 0.5배와 도전 무음의 해제 순서 두 가지, Stop 후 재진입 시 원래 음량을 확인했다.

같은 브랜치의 `ab233a2` 담당자가 별도로 보고한 격리 검사에서 게임 오버 3초 경계 완료가 10·30·60fps에서 0회였고, 수정 후 10·30·60·120fps에서 완료 1회와 입력 해제를 확인했다. 해당 세션의 97건은 중복 가능성이 있어 위 합계에서 제외했다.

## 인계와 재현 절차 · FLW-62

1. **forge·integration** — +99 진입 전부터 Space 유지 → 해제 → 도전 버튼 선택 후 새 Space 1.5초 → 1.49초에 ESC·메뉴·탭 전환을 각각 시험한다. HoldButtonView의 시작은 포인터 경로만 확인됐고 FinalEnhancePanel은 확률만 그린다. 선택 키보드 홀드, 방어 잔량·적용 효과, 취소 소모 0과 전송 후 재요청 방지는 실제 입력에서 확인해야 한다.
2. **visual·integration** — 동일 +99에서 성공·R11/R18 방어·실제 파괴를 녹화한다. GameScene의 GameFeelView._audio와 _particles, FinalChallenge 프리팹의 _chargeSound와 _cancelSound, EnhanceEffectCatalog._finalStrike는 직렬화 값이 비어 있다. 승인 음원과 실제 재생 경로를 대조한다. 공통 1초 동안 HUD·장비·슬롯·소리에 단서가 없어야 한다. PlayEnhanceEffectUseCase는 HammerStrikeTime 뒤 상태를 반영하므로 타격 도중의 HUD도 확인한다. 방어 2.5초와 생략 없는 특별 축복 포함 파괴 3초에 새 입력을 시도한다.
3. **GF-03·11·17** — +13 → +26 자동 판매 후 등록과 최고 단계, 교체·파괴 뒤 배경 유지, 줌 중 타이틀 복귀 후 카메라·음량·입자 잔류를 확인한다. GameFeelParticleView.Clear의 자식 포함 정지는 코드로만 확인했다. QA13 풀 최고치·할당과 QA15 실제 회수는 미측정이라 상한과 풀 크기는 유지했다.
4. **stage2·integration** — 회생 가능 상태에서 포기 취소·확정, 수단 소진 시 3초 뒤 결과, 결과에서 Space 무반응과 명시적 재도전·타이틀을 구분한다. +100 단독·분류 완성·전체 동시 완성 후 상세를 두 번 눌러 도감 0·3·5초와 본편·크레딧 중단 복구, 결과 1회 및 중복 보상 없음을 확인한다. 일반 GameFlow 코드는 수정하지 않았다. 원문 72건과 추가 22건 전수 실행은 미확인이다.

## 후속 검사 · 5deca4f

2026-12-23 · [#246](https://github.com/means-kim/Hephaestus-Forge/pull/246)의 후속 코드. 위 기준선에 더해 서로 다른 60개 조건을 격리 실행했다. 수정 전 실패와 같은 조건의 재실행은 한 번만 셌다. .NET 10 NUnitLite에서 Unity 장치·저장소·화면 의존성을 대역으로 바꾸고 비동기 경로는 UniTask를 Task로 치환했다. 아래 수치는 Unity에서 측정한 재생 시간이 아니다. 새 EditMode 사례는 통합 실행이 필요하다.

| 대상 | 통과 | 확인한 기준 |
| --- | ---: | --- |
| FLW-32·39·40·55·56, RunResultTests | 13 | 본편과 크레딧의 저장 단계 재전송 없음. 빠른 전환도 저장 순서를 유지. 거절 후 재시도, 로그아웃 후 같은 크레딧 재조회와 이전 회차 저장 응답 격리. 미확인 포기·게임 오버 결과를 다시 열고 확인 후 제거. |
| FLW-40·49, RunOpeningView | 10 | 재도전 60·120·144fps와 최초 30fps에서 종료 경계에 잠금이 남던 4건을 4c71d75로 수정했다. 828aa87에서 최초·재도전 각각 정상 완료, Started 중 취소, EquipmentRequested 중 취소를 검사했다. 중복 Play를 무시하고 시작 시점 또는 2초 타격 직전에 장비 요청 1회, 종료 시 입력 해제 뒤 Finished 또는 Cancelled 한 쪽만 호출한다. |
| FLW-38·53, GF-03·09·17, FinalChallengeView | 2 | 포커스와 일시정지 해제 순서를 서로 바꿨다. 복귀 시 불꽃이 꺼지고 즉시 재홀드하면 취소음이 겹치던 두 경로를 f99ef3d에서 수정했다. 카메라 배율·음량 원복, 대기 불꽃 재개 1회, 재홀드 때 방출 입자와 취소음 정지를 확인했다. |
| FLW-39·56·60, GF-16, EndingView | 4 | 본편·크레딧 각각 두 가지 복귀 순서로 검사했다. 숨겨진 동안 음악이 계속 진행되던 네 경우를 5deca4f에서 수정했다. 숨긴 상태로 재생을 시작해도 유지하고 두 조건 해제 후 재시작 없이 이어 간다. 중단 후 Stop, 새 재생 시 해당 단계 0초, 완료 1회와 입력 해제를 확인했다. 크레딧은 유효한 뷰포트 대역이다. |
| FLW-32, GF-02, EnhanceFeelInputTests·RunVersionTests | 23 | 동일 버전·이전 회차 거절, 같은 회차 재개 뒤 중복 요청 무시, 내용이 같아도 새 요청은 전달. 보호·대체·승급·기록·축복 분류 검사. |
| GF-03·17, GameFeelParticleView·GameFeelAudioView | 2 | 유효 슬롯 3개와 빈 참조 1개에서 오래된 배경 우선 회수, 전경만 남으면 방출 거절. 공통 취소와 화면 비활성화 각각 음향 정지, 입자 전부 정지 후 슬롯 재사용. 실물 풀 크기와 상한은 변경하지 않았다. |
| FLW-51·58, GF-11, ForgeStageView | 6 | 2~7단계에서 전환 절반에 낮은 단계 요청을 보내도 원래 도착 단계에서 전환 종료. 공통 타격 중 7단계 유지, 종료 전 비활성화 시 늦은 8단계 무시, 1단계 복원 시 실루엣 제거. |

같은 작업 브랜치의 다른 세션은 비동기 경계 11건을 별도 대역으로 5회 반복 통과했다고 보고했다. 포기 후 재도전·타이틀 성공과 실패, 응답 유실 후 새 회차·같은 회차 조회, 결과 교체, 잠금 대기 중 판정 교체·이탈과 늦은 게임 오버 완료를 포함한다. 위 60건에 합산하지 않았다.

### FLW-62 인수 조건별 근거

[원문](spec-original.md) §27 표와 §29 체크박스, [확정본](spec-fixed.md) §8 표를 각각 위에서부터 1번으로 센다. 행마다 근거가 있는 조건만 판정한다.

12월 23일 통합 담당의 `core-678e7de6-20261223-202337.xml`에서 EditMode 1,447건 통과를 대조했다. 아래 시험 이름은 이 XML 기준이다. 4차 후보는 `integration/next e410720d`와 문서 두 개만 다르고, `e410720d`와 `main 61c49f4e`는 동일 트리다. visual의 실제 Play는 인증·통신을 대체한 로컬 프로젝트다. `qa4-compare.txt`의 C#·프리팹·씬 795개 중 차이 5개는 Core 저장소 파일이다. 동일 Play의 씬 재로드와 프로세스 종료 후 재접속은 구분한다.

| §27 | §29 | §8 | 근거와 재개 조건 |
| --- | --- | --- | --- |
| 1 | 1~8 | 4 | 일부. RunOpeningView의 중복 시작과 1초 경계 통과. 통합에서 첫 장비와 타이머를 연결한 뒤 실제 연타, 메뉴, 새 회차 교체·보상·목표 유지 확인. |
| 2 | 9~16 | 1~3 | TutorialTests의 +15 안내 순서와 응답 유실 뒤 미시청 목록 복구 통과. T01·스킵·도움말 실기는 [안내 점검](../../qa/claude-tutorial.md)을 따른다. |
| 8 | 17~22 | — | ForgeMotionTests 14건에서 마지막 단계 적용, 조명·장식 원복, 비활성화와 최종 타격 전 BG08 보류를 확인했다. +13 → +26 자동 판매와 중간 도감 등록·배경 동기화 실기는 남았다. |
| 3~7 | 23~34 | 5~6, 13~16 | [기존 회생 검사](verify-recovery.sql)의 ZERO_SALE·PAID_REFRESH·FREE_REFRESH·FREE_NO_ETHER·REFUND_ONLY와 [재화 사례](../../qa/cases/currency.md)의 SB02·SELL_STORED를 대조했다. [3차 Play](../../qa/full-run.md)에서 0G에 R08 구매 후 +1, 포기 직행, 소진 후 재도전 확인. RecoveryVisualTests에서 3초 경계 통과. 확률 판매 실패와 판정 중 단절은 별도다. |
| 9~12 | 35~40 | 7~11 | HoldButtonViewTests에서 30·60·90·120·144fps의 1.5초 완료 1회와 중단 뒤 새 입력 대기 통과. FinalChallengeSequenceTests에서 진입 3초·1초와 이전 입력 차단 확인. 실제 브라우저 탭 이탈과 메뉴 취소 후 저장은 남았다. |
| 13~14 | 41~47 | 12, 21 | FinalChallengeSequenceTests에서 성공 1초·방어 2.5초·파괴 3초 경계, FullRunTests에서 방어 뒤 회차 복귀와 계승 +49·SB04·7단계 유지 통과. 3차 Play의 R11 5→4, 파괴 +0과 계승 +49, 각각 축복 4개를 대조했다. 강제 추첨으로 확률 상하한은 판정하지 않는다. |
| 15~18 | 48~61 | 22 | 아래 4차 Play와 EndingPanelTests 15건을 대조했다. FullRunTests.ClearAfterTradeResumeAndRetry는 저장소 대역으로 본편 8초·크레딧 5초 중단과 결과 재조회, LostResultReplyRestoresOnlyResultAfterNormalClear는 결과 응답 유실 후 복구를 확인한다. 실제 키보드의 결과 Space와 두 해상도 가독성은 별도다. |
| 19~20 | 62~72 | 17~20 | PlayTimeTests에서 메뉴·연출 시간 구분, 응답 대기 첫 1초, 5초 주기 저장, 회차 밖 시간 제외 통과. RunResultTests에서 이전 회차 응답 격리 확인. 실제 브라우저의 장시간 공백·B02와 SB02 소비 후 재접속은 별도다. |

### 4차 격리 Play · 678e7de6

visual의 1920×1080 GameScene에서 게임 내부 입력을 사용했다. 아래 파일은 `Logs/visual-play/qa4-` 뒤에 붙는 이름이다. 재생 시간은 소스 상태로 읽었으며 실제 청취는 미확인이다.

| 구간 | 관측과 판정 |
| --- | --- |
| QA10 홀드와 성공 | `prewin.txt`·`cancel-events.txt`에서 1.2초에 놓고 채움이 0으로 돌아갔다. `win.txt`의 새 홀드로 +100에 도달했다. `win-events.txt`에서 #336 전 첫 성공 123ms였던 SE29가 2.865~3.879초(1.014초)로 늘었고 SE25(2.960~3.482초)와 함께 재생됐다. 방어 후 재홀드 성공은 별도다. |
| QA11 초심 상세 | `spacehold-frames.txt`·`stillheld-frames.txt`에서 탄생 중 누른 Space가 상세까지 유지됐다. 18118 프레임까지 확인 불가, `released-frames.txt`의 18119에서 해제와 버튼 활성화, `fresh-frames.txt`의 18199에서 새 Space로 도감에 진입했다. 7초 경계는 EndingPanelTests에서 확인했다. |
| 55종 완료 | `book55-order.txt`의 18199에서 초심 등록, 18826에서 도감 표시 종료(경과 4.993초), 18827에서 본편 첫 문장이 나왔다. `all55.png`·`firstline.png`에서 두 화면이 겹치지 않았다. MU06 위치는 12.97→17.94→17.98초였다. 일반 등록 1초와 카테고리만 완성한 3초의 실측은 남았다. |
| 본편 복귀 | `storyReload.txt`의 본편 7.862초에 씬을 다시 불러왔다. `storyagain.txt`에서 재인증 후 본편을 확인했으나 0초 프레임은 없다. `storykey-frames.txt`의 22864에서 Space로 건너뛰지 않았다. `second-order.txt`에서 본편 19.997초 다음 크레딧 0초로 넘어가며 MU06이 MU07로 바뀌었다. |
| 크레딧 복귀 | `creditReload.txt`에서 3.035초에 재로드했다. `credittrack-order.txt`에서 크레딧 0초·MU07 0.02초로 재시작했다. 비포커스 2.057초에서 멈춘 뒤 같은 위치로 돌아왔다. `creditkey-frames.txt`의 40965에서 Space를 눌러도 계속됐다. `cases.txt`의 두 재조회 모두 등록 55·클리어 1이었다. |
| 결과 복귀 한계 | `result.txt`는 크레딧 화면이다. `checkcred.txt`에서 비포커스로 5.85초에 멈췄고 `end.txt`에서 Play가 끝났다. 다음 격리 실행에서 자연 종료 후 결과 화면을 같은 DB로 다시 불러와 정산 횟수와 표시 단계를 확인한다. Stop 후에는 메모리 DB가 사라진다. |
| QA15 잔여 조건 | 최종 성공 후 확대율 1.06→1.00을 확인했다. 일반 대성공 확대 중 타이틀 이탈과 이어하기는 미확인이다. GameScene의 GameFeelView 공통 타격·입자·섬광 참조가 비어 있어 잔여 입자 0만으로 풀 반환을 판정할 수 없다. 공용 대상 연결 후 이탈 전후를 비교한다. |

### 후속 통합 조건

- [#245](https://github.com/means-kim/Hephaestus-Forge/pull/245)의 변경에서 MU04·SE28·SE28_02와 MU06·MU07·SE30·첫 타격 기본음 연결을 확인했다. 위 기준선의 빈 참조 기록은 해당 PR 적용 전이다. SE29 연결과 중복 재생은 통합 씬에서 확인한다.
- [#242](https://github.com/means-kim/Hephaestus-Forge/pull/242)의 변경 목록에는 HoldButtonView와 FinalEnhancePanel이 없다. 키보드 경로와 방어 잔량 표시는 해당 담당과 확인해야 한다.
- [#240](https://github.com/means-kim/Hephaestus-Forge/pull/240)의 FullRunTests가 본편·크레딧 재시작 및 결과 확인을 다룬다. 동일한 전체 회차 시험을 복제하지 않았다. 통합 담당은 최종 SHA의 RunOpeningTests·EndingPanelTests와 이 시험의 결과를 대조한다.

## #246 이후 크레딧 종료와 복귀 · FLW-60

통합 담당이 보고한 07294b7의 EditMode 1192건 통과(EndingPanelTests 8건 포함)는 이번 수정 전 결과다. 이번에는 .NET 10 NUnitLite에서 EndingView·EndingCreditsView·EndingSequence를 사용했다. Unity·TMP의 높이와 시간·오디오 장치는 대역이며 UniTask는 Task로 치환했다.

- 수정 전 6건 실패 → 수정 후 6건 통과. 1920·1440 × 1080에서 마지막 위치가 2160 대신 2154.6에 남았고, 19.92초에 명단 높이가 1080에서 4320으로 바뀌면 즉시 종료됐다. 이제 갱신한 30초 기준으로 남은 시간을 진행하고 마지막 위치를 적용한 뒤 완료한다. 초기 크기 0과 재생 중 크기 소실 두 경우(포커스 상실 동반 여부)에는 음악과 시계가 함께 멈춘다.
- 추가 2건 통과. 두 너비에서 30초 명단의 29.95초에 크기 소실 → 일시 중단·복귀 → 비활성화 시 완료 0회와 입력 해제, 다시 열어 처음부터 재생 후 위치 5400·완료 1회·음악 정지·입력 해제를 확인했다.
- 새 EndingPanelTests 2건은 통합 EditMode 실행 대기. 실제 두 해상도에서 감사 문구가 위로 완전히 나가고 결과로 한 번 전환되는지, 복귀 시 음악이 이어지는지 화면·청취 확인이 필요하다.

## 후속 인수 대조 · FLW-62

- §27 결과 화면 Space 입력. ced719f의 RunResult 프리팹에서 _retry의 파일 ID 8164321567165582235가 RetryButton 스크립트 GUID와 일치한다. RunResultView·RetryButton·ResultChoice 격리 시험 2건 통과. 선택 가능 상태와 실패 복구 직후 Submit은 요청 0회, 명시적 재도전·타이틀 클릭은 각각 해당 요청 1회였다. 대기 중 추가 클릭과 다른 회차 실패는 잠금을 풀지 않았다. 버튼 이벤트는 대역이다. 실제 키보드로 결과에서 재도전 버튼에 포커스를 두고 Space를 눌렀을 때 새 회차가 열리지 않는지 확인해야 한다.
- §29 최종 타격. GameScene의 SE29 키가 SE29_FinalHit.wav 메타 GUID와 일치하며 해당 씬과 프리팹 폴더에서 이 GUID의 클립 참조는 총 1개다. GameSceneWiringTests의 기존 연결 검사를 재사용한다. 실제 공통 타격의 재생 횟수·음량은 청취 대기다.
- 플랫폼 종료 분기는 기존 TitleExitTests가 PC와 WebGL 안내·확인 복귀를 다룬다. 07294b7에서 ced719f까지 해당 시험과 TitleView 변경 없음. 실제 플랫폼에서의 종료·안내는 미확인이다.

## 12월 23일 실제 Play 관찰과 회차 진입 차단 · FLW-62

visual의 GameScene Play 보고를 기록했다. flow는 Git 이력을 대조했으며 두 버전 모두 #269와 #275를 포함하지 않는다. 아래 결과는 해당 수정의 통과 근거에 포함하지 않는다.

| 대상 | 해상도 | 관찰 |
| --- | --- | --- |
| 원본 7972111 | 1920×1080 | 분실 경고와 타이틀 겹침 |
| 후보 be893a9 | 1920×1080, 1440×1080 | 두 해상도 모두 같은 겹침. 후보 Play 콘솔 오류 0건, 경고 0건 |

후보 관찰 시각은 19:12:23·19:12:52 KST다. 로그인 화면에서 EventSystem으로 버튼 중심을 레이캐스트하고 PointerDown → PointerUp → PointerClick 순으로 OpenSignUpButton과 BackButton을 눌렀다. 가입 화면과 돌아온 화면을 비교한다. 자료는 visual의 `Logs/visual-play/candidate-{1920,1440}-{form,back}.png`와 `candidate-{1920,1440}.txt`다. 공용 씬 담당에게 재현 경로를 전달했다.

회차 진입은 별도로 차단됐다. 자동 진입과 격리 대역이 없어 로그인·가입 제출 없이 회차까지 진행할 수 없었다. #269·275 포함 오프라인 회차 진입 환경 또는 동일 버전의 조작·음향 녹화 확보 후 두 해상도에서 일반 대성공 0.15초와 최종 타격 0.8초 이탈·복귀, SE29 1회, 상세 확인 후 도감 유무에 따른 MU06, 본편·크레딧 탭 복귀와 중단 후 재시작, MU07·감사 문구·결과 1회를 확인한다. 이 경로의 실제 플레이와 청취는 미확인이다.
