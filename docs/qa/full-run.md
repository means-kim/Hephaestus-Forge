# 전체 회차 P0 검증 기록

2026-12-23 · [FullRunTests](../../Assets/01_Script/Tests/EditMode/FullRunTests.cs) · [인수 기준](../features/game-feel/tasks.md) · [진행표](../parallel/progress.md)

## 실제 Play Mode와 차단 지점

**후보 회차 화면 인수 0/15 확인.** visual이 조작한 GameScene의 원본과 후보를 구분한다. 시작 화면에서 폼을 닫은 것은 회차 복귀로 세지 않는다. 캡처와 로컬 기록은 `codex-visual/Logs/visual-play/`에 있으며 아래 식별값은 파일 SHA-256의 앞 12자리다.

| 실행본·해상도 | 실제 입력 또는 관찰 지점 | 관찰 결과 | 캡처·기록 |
| --- | --- | --- | --- |
| 원본 `7972111` 1920×1080 | 19:08:55 KST Play 시작, 계정 입력 없음 | 로그인 폼 표시, 자동 회차 진입 없음. visual 보고 오류·경고 각 0건 | `original.png` 1280×720 축소본 `905D1FF969F2` |
| 같은 원본 | Create Account로 폼만 열기 | 분실 안내 앞 두 줄과 한글 제목이 겹친다. 입력·제출 없음 | `original-form.png` `BCD9E0B429D3` |
| 같은 원본 | Back으로 닫기 | 로그인 폼으로 복귀. 회차·동의 화면에 진입하지 않았다 | `original-back.png` `D638D360DCB5` |
| 같은 원본 | 포커스 이탈 표본 | `away=true`, 수집 꺼짐, 순번·대기 각 0, 미결 요청·전송 중 상태 없음. 단일 표본으로 제출 호출 횟수와 전후 증감은 판단할 수 없다 | `original.txt` |
| 후보 `be893a9` 1920×1080 | 19:12:23 KST 로그인 → 가입 폼 → Back | 안내 겹침 재현. 처음과 복귀 후 로그인 화면 파일 해시 동일 | `candidate-1920-form.png` `BCD9E0B429D3` · `candidate-1920-back.png` `7782AB8AAFAA` |
| 후보 `be893a9` 1440×1080 | 19:12:52 KST 같은 입력 | 같은 안내 겹침. Back 후 로그인 버튼 두 개 복원 | `candidate-1440-form.png` `5EBF8D13ABE1` · `candidate-1440-back.png` `0E204E804E8E` |
| 후보 재진입 1920×1080 | 로그인 화면에서 포커스 유지 → 이탈 → 복귀 | focused 참 → 거짓 → 참, away 거짓 → 참 → 거짓. 세 표본 모두 수집 꺼짐, 순번·대기 0, 미결·전송 중 상태 없음 | `candidate-reentry.png` `A3EEF82C618B` · `reentry.txt` · `reentry-focus.txt` |

visual은 EventSystem에서 버튼 중앙을 Raycast하고 OpenSignUpButton과 BackButton에 PointerDown → Up → Click을 보냈다. `candidate-1920.txt`와 `candidate-1440.txt` 각각 세 표본에서 로그인 → 가입 → 로그인 버튼 전환을 확인했다. 두 기록 모두 포커스 이탈 상태로 유지돼 복귀 판정에는 재진입 기록만 썼다. 제출 함수의 호출 횟수는 미확인이다. 후보 콘솔 오류·경고 각 0건이다.

두 Play 버전에는 #269·#275가 없다. `be893a9`는 아래 #274 통합 트리와 다르다. 로그인 전 자동 회차 진입이 없고 격리 대역을 받지 못했다. 외부 로그인·가입·동의 제출 없이 중단했다. forge의 GF-04·06·07·08·13과 SE39, stage2의 상점·보관함·도감, flow의 최종·엔딩·결과·풀 회수는 실제 입력 미도달이다.

### 실제 플레이 재개 순서

아래 범위는 모두 후보 회차의 입력·결과·캡처 미수신 상태다. visual이 확보한 구간부터 실행 SHA, 해상도, 입력 방식, 최초 차이 프레임이나 영상 시각을 붙인다. 격리 응답을 쓴 Play는 응답 출처를 명시한다.

| 차수 | 대상 | 첫 차단과 재개 조건 |
| --- | --- | --- |
| 1차 | QA01~03·06~09 | 타이틀 다음에 오프라인 회차가 필요하다. 첫 강화·연타·오류 → 콤보·성장 → 판매·구매·보관·교체 순으로 아래 판정표와 대조한다 |
| 1차 | QA02·15 | 강화 확정 전 이탈과 회차 중 포커스 이탈을 각각 재현한다. 같은 검·재화·잠금 복귀와 타이틀 재진입을 구분한다 |
| 2차 | QA04·05·10~12 | 보호·계승과 +99 분기, 엔딩·결과를 재현 가능한 저장에서 시작한다. 취소·방어·파괴와 성공·중단 후 같은 구간의 영상 및 소리를 대조한다 |
| 2차 | QA07·13~15 | 중첩 효과, 변경 묶음, 줌 도중 종료와 풀 회수를 확인한다. 두 화면 비율과 세 플랫폼 60초 측정은 별개다 |

### 결함과 담당 전달

- **가입 안내 겹침** — 원본과 후보 두 해상도에서 폼을 열면 제목과 안내가 분리되어야 하나 겹친다. UI/Core·씬 담당 integration에 두 해상도 재현을 전달했다. 수정 후 visual이 같은 입력을 재확인한다. 등록을 제출하지 않고 Back으로 닫는다.
- **QA07·13·15 공통 효과** — flow 제보와 `f024de16` GameScene을 대조했다. GameInstaller가 가리키는 GameFeelView(2086096486)의 `_hit`·`_particles`·`_flash`가 모두 fileID 0이다. 씬 담당에게 의도와 연결 확인을 요청했다. 일반 망치 정지나 ForgeSparkView만으로 공통 Animator·풀·섬광을 판정하지 않는다. 연결 후 flow·visual이 타격 중 이탈과 복귀를 확인한다.

## #272 이후 통합 EditMode

[#272](https://github.com/means-kim/Hephaestus-Forge/pull/272) 최종 `031b525bd24ad5fc31fb044ef212001a35f8c035`가 아래 두 후보의 조상임을 확인했다. XML 파일명의 후보를 Git 이력과 대조했고, 각각의 FullRunTests 13개 이름이 최종 코드와 일치했다. 실패·건너뜀·미결은 모두 0건이다. 같은 시험은 한 번만 센다.

| 통합 로그 | 전체 통과 | 회차 통과 | 적용 범위 |
| --- | ---: | ---: | --- |
| `Logs/core-743c0ec2-20261223-190715.xml` | 1,254/1,254 | 13/13 | 통합 담당 확인. `integration/next` `d57f3e8b` 및 [#274](https://github.com/means-kim/Hephaestus-Forge/pull/274) `main` `7d5e6586`과 트리 `f4f077d05370` 동일 |
| `Logs/core-71d357a7-20261223-190603.xml` | 1,257/1,257 | 13/13 | 주기 저장 변경 `e8087bd1` 포함 별도 후보. #274 전체 결과로 사용하지 않는다 |

### 이전 기준선

**[#267](https://github.com/means-kim/Hephaestus-Forge/pull/267) 기준 Unity EditMode 전체 1,242/1,242, 회차 10/10 통과.** 통합 담당의 회신과 `Logs/core-09c76aa-20261223-183918.xml`을 대조했다. 실패·미결·건너뜀은 0건이다. `09c76aa`와 `integration/next` `df4fdca`의 차이는 재화 작업표와 통합 확인 문서뿐이며 `main` `7b198c2`와 후자의 트리가 같다. 원본 시험명과 XML이 일치한 아래 기존 8건과 후속 2건만 포함한다.

`07294b7`은 1,192건 중 회차 8건, `447e275`는 1,217건 중 회차 10건을 포함해 모두 통과했다. 늦은 완료 진단 순서를 보완한 뒤 `ecfb210`에서도 전체 1,225건과 회차 10건이 통과했다. 배치 간 같은 시험은 합산하지 않는다.

## 배치 검증 이력

- `93ac8a0`은 #240의 `96a4fb0`을 포함한다. `Logs/core-93ac8a0-20261223-180736.xml`에서 회차 8건 통과, 전체 1,173건 중 1,172건 통과. 유일한 실패는 `ContentEventTests.CardClickPublishesIdButRestoringSelectionDoesNot`였다. R20 카드 클릭 시 열람 상태가 없어 `OpenCodexUseCase.ReadingSuspended`에서 NullReferenceException이 발생했다.
- `5674968`은 `integration/next`의 `6fea4b0`과 #240만 합친 후보다. `Logs/core-5674968-20261223-180925.xml`에서 회차 8/8 통과. 도감 시험은 포함하지 않았다.
- stage2가 `4d6b68a`에서 시험에 열람 상태를 연결했다. `Logs/core-64cb762-20261223-181114.xml`에서 회차 8건과 도감 카드 클릭 시험을 포함해 1,175/1,175 통과했다. R20 알림이 한 번만 발생해 도감 시험 실패 건은 종결한다. 배치 간 동일 시험은 중복 집계하지 않는다.

## #267 이후 추가한 회차 시험 · #274 EditMode 통과

| 시험 | 입력과 재현 순서 | .NET 대역 관찰 | 경계 |
| --- | --- | --- | --- |
| StaleReplacementReturnsToUpdatedRun | +1에서 이탈 → 타이틀 조회 → 같은 검 +2와 저장 버전 증가 주입 → 새 게임 거절 → 재조회·이어하기 | 새 회차·결과 생성 없이 같은 ID와 검으로 +2 복원 후 +3 | SAV-09의 VERSION_CONFLICT 응답을 모의했다. SAV-07의 불완전한 밸런스 규칙 거절은 별도다 |
| SpentCodexRefreshReturnsOnlyOnRetry | 유물 20종 등록 계정에서 무료 1회 사용 → 강화 → 관리자 재생성·복귀 → 포기 → 재도전 | 최대 1회·미열람 1건 유지, 잔량 0 → 새 회차 1. 등록 20종 유지 | [도감 §6](../features/codex/spec-fixed.md)의 확정 잔량을 응답에 주입했다. 서버 지급 계산과 중복 보상은 미확인 |
| CompletedSpecialBlessingSurvivesRetry | +99 파괴·특별 획득 → 완료 신호 → 타이틀 복귀·포기 → 같은 로그인으로 재도전 → +99 재개·다시 파괴 | 첫 특별 스킵 불가, 다음 특별 허용, 일반 미시청·특별 저장 대기 유지 | [버프 확정본](../features/buff/spec-fixed.md)의 완료 신호를 대신 보냈다. 실제 스킵 입력·저장·재로그인은 미확인 |

`243c74d`의 모의 상태 전환 13건은 Windows .NET 대역에서 통과했다. 원본 FullRunTests와 EquipmentTestData는 통합 후보의 참조 DLL(SHA-256 앞 12자리 `5D66B921278D`)로 .NET SDK 10.0.400 Roslyn C# 9 독립 컴파일을 통과했다.

임시 별도 컴파일에서 NUnit 3.14와 실제 홀드 버튼·최종 강화 유스케이스·관리자·도메인 코드를 사용했다. 복사본의 UniTask를 Task로 바꾸고 프레임 대기는 수동 큐로 진행했다. Unity 컴포넌트·포인터·Mathf, 요청 관리자와 기획 데이터 로딩은 대역으로 교체했다. 각 시험마다 SetUp 후 열거자를 끝까지 실행했다. 이 검사는 Unity의 실제 프레임 순서나 직렬화 보존을 보증하지 않는다. 재검증 기준은 저장소의 원본 시험이다.

## 릴리스 미확인 목록

| 우선순위·담당 | 확인한 근거 | 재개 조건과 남은 판정 |
| --- | --- | --- |
| integration | #272 최종 SHA 포함 회차 13/13 통과 | 같은 시험 재실행 없이 격리된 회차 진입 환경과 실제 Play 근거 대기 |
| P0 · visual·flow·forge·stage2 | [#242](https://github.com/means-kim/Hephaestus-Forge/pull/242) 입력·잠금, [#243](https://github.com/means-kim/Hephaestus-Forge/pull/243) 거래 복귀, [#246](https://github.com/means-kim/Hephaestus-Forge/pull/246) 최종·종료 경계의 기능 시험과 대조 | 같은 후보의 두 해상도 녹화 수령 시 QA01~12·15 대조. 실제 홀드·잔여음·늦은 콜백과 중복 보상부터 확인한다 |
| 화면·성능 · visual·flow | [#245](https://github.com/means-kim/Hephaestus-Forge/pull/245) 후 [#267 정적 대조](../parallel/audio-map.md)에서 음원 75/139종과 승인 그림 30/30종 참조. 두 해상도 유물·배지 미리보기는 원본 `7972111` 기준 | QA14는 변경된 후보 화면에서 가림·경계와 실제 출력 확인. QA13은 동일 후보의 세 플랫폼 60초 측정 대기 |
| 저장·서버 · save·kpi | 모의 응답은 저장 결과를 주입한다. [기존 서버 사례](cases/data-save.md)의 SAV-TC-19는 확정 요청 재전송을 다룬다 | 동일 버전 서버 근거 수령 시 포기 응답 유실, 최종 판정·보상 중복 여부를 대조한다. 실서버 직접 검증은 수행하지 않았다 |

첫 배치 `2c74d64`의 공용 요청 시험 실패 2건은 `5faa254`의 개별 값 비교 수정 후 1,093/1,093 통과했다. 이 두 배치의 회차 시험은 이전 3건이므로 현재 13건 집계에서 제외했다.

## 후속 회차 두 건 · bfc3326

기존 HoldButtonViewTests의 시간 경계, EnhanceStorageTests의 단일 요청, FinalChallengeSequenceTests의 방어 연출은 다시 시험하지 않는다. 두 경로 모두 HoldButtonView.Completed로 FinalEnhanceUseCase를 실행한다. 모의 저장소에서 생략한 RunEnded 신호는 타격 시작 때 전달한다.

임시 복사본에서 취소 호출을 생략하면 복귀 후 요청이 1건 발생했다. 별도로 최종 완료 시 회차 ID 대조를 제거하면 새 회차가 종료됐다. 후자는 회생 상태를 읽기 전에 종료 여부를 단언해 원인을 표시한다. 두 변경은 제품 코드에 적용하지 않았다.

| 시험 | 재현 입력 | 447e275 EditMode·독립 .NET 관찰 | 실제 화면에서 추가 확인 |
| --- | --- | --- | --- |
| CancelledHoldResumesThroughDefenseAndRetry | +99에서 1.2초 홀드 취소 → 타이틀 → 이어하기 → 무입력 2초 → 새 홀드로 R11 마지막 방어 → 다시 홀드해 성공 → 엔딩 완료 신호 → 재도전 | 취소·복귀까지 요청 0건, 같은 검과 R11 유지. 방어·성공 시도 ID 두 개, 게임 오버 0회, 새 회차 +1 가능 | QA10·11·12·15. 게이지·선택 초기화, 방어 2.5초 뒤 새 입력, 상세와 도감 이후 본편·크레딧, 재도전 시 재점화 한 번 |
| LateFinalRevealCannotLeaveNewRunAfterTitle | 홀드 완료 → 성공 응답 반영 후 결과 연출 대기 → 취소·타이틀 이탈 → 본편 전 저장 조회 → 새 게임 → 이전 연출 완료 | 타이틀 조회 뒤 birth 없음. 시도·이탈 각 1회, 새 회차 +0 유지, 이전 엔딩 저장 0회, 입력과 타이머 복원 후 +1 가능 | QA11·15. 실제 종료 시 남은 확대·입자·재생 속도와 이전 음원 정리, 새 장비 표시와 입력 확인 |

## 07294b7에 포함된 회차 시험 8건

재현 시 EditMode 필터 `FullRunTests`를 사용한다. 각 시험은 새 모의 저장으로 시작한다. 판매는 기존 SellManager 처리기에 전송 함수만 주입하고 나머지 거래는 저장소 대역이 공유한 스냅샷을 쓴다. 아래 금액과 판정은 시험 입력이다. 요청 중단 두 건은 예외 후 회차 이탈을 직접 호출하며 실제 통신 재시도는 검증하지 않는다.

| 시험 | 입력과 중단 지점 | 기대값 | EditMode·독립 .NET 관찰 |
| --- | --- | --- | --- |
| ClearAfterTradeResumeAndRetry | 저장 없음 조회 → 첫 시작 → +1 판매 → R01 구매 → +5를 세 번째 칸에 보관 → 타이틀·이어하기 → 새 검 +1과 교체 → +50 이어하기 → +99 요청 전 재실행 | 에테르 3→2, R01 한 개와 구매 표시 유지. +5 보관 뒤 배경 2, 원래 검으로 +99, 보관 검 +1, 배경 7. 일반 강화 차단·최종 0G 허용 | UUID·단계·잔액·입력 단언 통과 |
| 같은 시험 후반 | 최종 성공 → 초심 → 상세 → 55종 도감 완료 신호 → 본편 8초·크레딧 5초·결과 선택 전 각각 관리자 재생성 및 조회 → 재도전 두 번 | 본편·크레딧은 해당 단계, 결과는 선택 가능 상태로 복구. 단계 저장은 ending → credits → result 각 한 번. 새 회차 하나에서 보관함·유물·상품·에테르 초기화 후 +1 가능 | 단계 순서·재시작 횟수·다음 강화 통과 |
| QuitBeforeStoryReturnsToTitleAfterClear | +99 저장 이어하기 → 성공 후 birth에서 종료 → 재조회 → 새 게임 | [Q20](../features/data-save/spec-fixed.md)에 따라 조회 응답에서 birth 결과 제외. 엔딩·재도전 없이 새 회차 진입 | 이전 결과 없음, 단계 저장 0회, 새 ID 확인 |
| ExhaustionEndsOnce | 강화 후 이탈 → 회생 불가로 복귀 → 입력 잠금 해제 → 재도전 | 잠금 중 게임 오버 0회, 해제 후 1회, 결과 game_over | 횟수와 새 회차 +1 통과 |
| AbandonSkipsGameOver | 회생 가능으로 복귀 → 포기 두 번 → 결과 미확인 종료·재조회 → 재도전 | 포기 한 번만 수락, 게임 오버 0회, abandoned 결과 복귀 | 중복 거절·결과·다음 강화 통과 |
| InterruptedGameOverRestoresOnlyResult | 게임 오버 완료 대기 중 타이틀 → 같은 실행에서 조회 → 재도전·+1 → 이전 연출 완료 | 종료 결과 한 번만 선택, 이전 완료로 새 회차 이탈·결과 재개 없음 | 이탈 횟수 유지, 결과 없음, 입력 가능 |
| DefenseThenDestructionResumesWithInheritedSword | +99 R11 마지막 방어 → 타이틀·이어하기 → 새 시도 실제 파괴 → S05 +49 계승 → 완전 재실행 → 대성공 +2 | 방어 시 검 유지·R11 소진·재도전 0G, 파괴 시 새 UUID에 SB04 귀속. 최고 +99와 배경 7 유지 | +49 복구 및 같은 검 +51, 귀속과 시너지 대기 효과 모두 해제 |
| LostAbandonReplyRestoresResultUntilTitleConfirmation | 포기 저장 직후 응답 유실 → 재실행 → 결과에서 타이틀 선택 → 재실행 → 새 게임 | 미확인 abandoned만 복구하고 확인 뒤 재표시·자동 재도전 없음 | 포기 요청 1회, 새 ID로 +1 통과 |
| InterruptedFinalBeforeCommitWaitsForFreshAttempt | +98→99 → 최종 확정 전 요청 중단 → 이어하기 → 새 시도 | 첫 시도 타격·공개 0회, 같은 검 +99 대기, 재접속으로 요청 추가 없음 | 서로 다른 시도 ID 두 개, 새 시도에만 타격 → 공개 순서와 birth 확인 |

## QA01~15 대응과 화면 요청

`743c0ec2` XML에서 아래 기능 시험 클래스 18개를 중복 없이 집계해 401/401 통과했다. 회차 13건과 별도다. #267의 같은 클래스는 399건이었다. 아래 입력은 실제 화면에서 확인할 절차다.

visual에 두 해상도의 기록과 구간별 재개 요청을 전달했다. 원본 캡처·정적 음원 연결·EditMode 결과를 후보의 화면 통과로 집계하지 않는다.

| QA | 회차 시험이 다루는 범위와 기존 근거 | 추가 재현 입력과 기대값 | 담당 |
| --- | --- | --- | --- |
| QA01 | 순차 강화만. EnhanceTests·RunVersionTests | 0·100·300ms 지연에서 0.2초 연타·재전송. 예약 0, 접촉·결과 각 1회. SE01과 접촉 프레임 비교 | forge·flow |
| QA02 | 최종 확정 전 중단과 콜백 0회. EnhanceTests | 타격 직전 통신 중단 후 복귀. 실패·파괴음 없이 다시 입력 가능 | forge·save |
| QA03 | 성공만. ForgeFeelTests | 무음 8종 비교. 방향·형태로 판독하고 실제 파괴만 검 분리 | forge |
| QA04 | 미포함. BuffEffectVisualTests | R19와 S05 동시 조건에서 감소만 표시, 파괴·계승·축복 0회 | forge·visual |
| QA05 | +99→49와 SB04 복구. BuffPresentationTests | S05 기본 +0, +51→25·+99→49. 지급 0~4개, 새 검 한 번, 일반 1.5초 이내 | forge |
| QA06 | 교체만, 콤보 0 고정. ComboVersionTests | 1·5·10·20·30·50 전후와 건너뛰기, S06 잔여·교체 비교. 도착 구간만 강조 | forge |
| QA07 | 중첩 없음. GameFeelTests | 대성공·50콤보·승급·기록 동시 달성. 확대·섬광 각 한 번, 슬롯·알림 전부 표시 | flow·visual |
| QA08 | 첫 시험 거래·복귀. EnhanceStorageTests·SellTests | 같은 경로에 4→5칸, 만석 판매 후 보관, 교체 취소, 5개 일괄·자동·연속 판매, 상한·0 보상·재전송 추가. 슬롯·실수령·B02 복원과 입자 중복 확인 | stage2·forge |
| QA09 | 최고 단계와 활성 검 구분. RunManagerTests·ForgeMotionTests | +13→26 뒤 자동 판매·하락·교체·복귀. 최고 배경 유지, 오라만 현재 검 추종 | flow·forge |
| QA10 | +99 중단·성공·방어·파괴 후 장비와 입력 상태. HoldButtonViewTests·FinalChallengeSequenceTests | 홀드 도중 이탈 후 복귀. 소모·자동 시도 0, 새 홀드 필요. 성공·방어·파괴 첫 1초 동일, 방어 2.5초·파괴 3초 | flow·forge·save |
| QA11 | ClearAfterTradeResumeAndRetry·QuitBeforeStoryReturnsToTitleAfterClear. 도감 완료는 신호 대역. EndingVisualTests·CodexTests | 초심 7초 → 입력 해제 후 상세 확인 → 동시 완성 5초 한 번 → 본편 20초 → 자동 크레딧 → 결과. 각 구간 중단 후 위 복귀 기준과 비교, 보상 재지급 0 | flow·stage2·save |
| QA12 | 종료 세 시험과 포기 응답 유실 후 타이틀 확인. RecoveryVisualTests | 회생 가능·불가·포기 비교. 불가만 3초 차단, 포기 직행, 재도전 승인 후 재점화 | flow |
| QA13 | 미포함 | PC·모바일·웹 동일 60초 강화·판매 입력. 효과량과 프레임 시간·GC·풀 최고치 기록 | flow·visual |
| QA14 | Play에서 가입 안내 겹침 확인. 승인 효과의 회차 재생은 미확인. [#204](https://github.com/means-kim/Hephaestus-Forge/pull/204) 임시 Canvas 104/104 재사용 | 변경된 실제 화면에서 마지막 컷·피벗·행 순서·가림과 셰이더 경계 확인. 미승인 마스크 별도 보류 | visual |
| QA15 | Play는 로그인 포커스 복귀까지만 관찰. 모의 회차는 이탈 잠금·늦은 게임 오버 및 최종 성공 완료. ForgeTeardownTests·ContentTeardownTests | 확대 도중 타이틀 후 재진입. 카메라·색·음량·속도·풀·입력 복원, 이전 콜백 영향 없음 | flow·visual |

첫 시작은 빈 저장 조회부터 검증한다. T01 화면, 실제 홀드와 입력 장치, 도감 표시 시간, 서버 지급·동일 요청 재전송은 모의 시험의 판정 대상에서 제외했다. 재도전 응답 유실은 기존 RunManagerTests.RetryStartsOnceAndRecoversLostReplyWithCheckAndResume을 재사용한다.
