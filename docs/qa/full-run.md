# 전체 회차 P0 검증 기록

2026-12-23 · 인계 `3620f8e` (#236) · [PR #240](https://github.com/means-kim/Hephaestus-Forge/pull/240) · 시험 `d6bb98c` · [FullRunTests](../../Assets/01_Script/Tests/EditMode/FullRunTests.cs) · [인수 기준](../features/game-feel/tasks.md)

**통합 후보 `07294b7`의 Unity EditMode 1,192/1,192 통과.** 통합 담당의 확인과 `Logs/core-07294b7-20261223-181716.xml`을 대조했다. 실패·건너뜀·미결은 모두 0건이다. 해당 SHA의 FullRunTests 원본과 XML에 공통으로 있는 8건만 아래 기존 시험 표에 집계했다. 후속 `bfc3326`의 2건은 이 배치에 없다. 화면 인수 15건은 별도 미확인이다.

**후속 후보 `447e275`의 Unity EditMode 1,217/1,217 통과.** 통합 담당과 `Logs/core-447e275-20261223-182803.xml`에서 `faa2316`의 회차 10건을 확인했다. 아래 후속 두 건과 기존 여덟 건을 합한 수다. 이후 늦은 완료 시험에서 새 회차 종료 여부를 회생 상태보다 먼저 확인하도록 단언 순서를 보완했다. 이 진단 변경은 해당 XML에 포함되지 않는다.

## 배치 검증 이력

- `93ac8a0`은 #240의 `96a4fb0`을 포함한다. `Logs/core-93ac8a0-20261223-180736.xml`에서 회차 8건 통과, 전체 1,173건 중 1,172건 통과. 유일한 실패는 `ContentEventTests.CardClickPublishesIdButRestoringSelectionDoesNot`였다. R20 카드 클릭 시 열람 상태가 없어 `OpenCodexUseCase.ReadingSuspended`에서 NullReferenceException이 발생했다.
- `5674968`은 `integration/next`의 `6fea4b0`과 #240만 합친 후보다. `Logs/core-5674968-20261223-180925.xml`에서 회차 8/8 통과. 도감 시험은 포함하지 않았다.
- stage2가 `4d6b68a`에서 시험에 열람 상태를 연결했다. `Logs/core-64cb762-20261223-181114.xml`에서 회차 8건과 도감 카드 클릭 시험을 포함해 1,175/1,175 통과했다. R20 알림이 한 번만 발생해 도감 시험 실패 건은 종결한다. 배치 간 동일 시험은 중복 집계하지 않는다.

후속 `bfc3326`의 모의 상태 전환 10건은 Windows .NET 10.0.11에서 통과했다. 원본 FullRunTests와 EquipmentTestData는 통합 후보의 참조 목록과 게임 참조 DLL(SHA-256 앞 12자리 `5D66B921278D`)로 .NET SDK 10.0.400 Roslyn C# 9 독립 컴파일을 통과했다.

임시 별도 컴파일에서 NUnit 3.14와 실제 홀드 버튼·최종 강화 유스케이스·관리자·도메인 코드를 사용했다. 복사본의 UniTask를 Task로 바꾸고 프레임 대기는 수동 큐로 진행했다. Unity 컴포넌트·포인터·Mathf, 요청 관리자와 기획 데이터 로딩은 대역으로 교체했다. 각 시험마다 SetUp 후 열거자를 끝까지 실행했다. 이 검사는 Unity의 실제 프레임 순서나 직렬화 보존을 보증하지 않는다. 재검증 기준은 저장소의 원본 시험이다.

## 릴리스 미확인 목록

| 우선순위·담당 | 확인한 근거 | 재개 조건과 남은 판정 |
| --- | --- | --- |
| integration | `447e275`에서 후속 두 경로까지 통과. 진단 보완 후 독립 컴파일과 `ced719f` 기능 코드를 사용한 .NET 대역 10/10 통과 | 다음 통합 배치에서 진단 변경을 포함한 SHA와 회차 결과를 대조한다 |
| P0 · visual·flow·forge·stage2 | [#242](https://github.com/means-kim/Hephaestus-Forge/pull/242) 입력·잠금, [#243](https://github.com/means-kim/Hephaestus-Forge/pull/243) 거래 복귀, [#246](https://github.com/means-kim/Hephaestus-Forge/pull/246) 최종·종료 경계의 기능 시험과 대조 | 같은 후보의 두 해상도 녹화 수령 시 QA01~12·15 대조. 실제 홀드·잔여음·늦은 콜백과 중복 보상부터 확인한다 |
| 화면·성능 · visual·flow | [#245](https://github.com/means-kim/Hephaestus-Forge/pull/245) 및 visual `0d7e44a`에서 음원 139종 중 74종 직접 참조. 두 해상도 유물·배지 미리보기는 원본 `7972111` 기준 | QA14는 변경된 후보 화면에서 가림·경계와 실제 출력 확인. QA13은 동일 후보의 세 플랫폼 60초 측정 대기 |
| 저장·서버 · save·kpi | 모의 응답은 저장 결과를 주입한다. [기존 서버 사례](cases/data-save.md)의 SAV-TC-19는 확정 요청 재전송을 다룬다 | 동일 버전 서버 근거 수령 시 포기 응답 유실, 최종 판정·보상 중복 여부를 대조한다. 실서버 직접 검증은 수행하지 않았다 |

첫 배치 `2c74d64`의 공용 요청 시험 실패 2건은 `5faa254`의 개별 값 비교 수정 후 1,093/1,093 통과했다. 이 두 배치의 회차 시험은 이전 3건이므로 위 8건 집계에서 제외했다.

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

후보 `93ac8a0`의 XML에서 아래 표의 기존 기능 시험 클래스 18개를 중복 없이 집계해 390/390 통과를 확인했다. 회차 8건은 별도다. 결과는 클래스 전체의 자동 시험 수이며 각 화면 인수 조건의 통과 횟수로 환산하지 않는다.

codex-visual에 같은 후보의 1920×1080·1440×1080 기록을 요청한다. 아래 입력으로 기대값과 비교해 후보 SHA·플랫폼·해상도·실제값·영상 시각 또는 로그를 남긴다. 불일치하면 해당 행 담당에게 같은 입력과 최초 차이 프레임을 전달한다.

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
| QA11 | 첫 두 시험. 도감 완료는 신호 대역. EndingVisualTests·CodexTests | 초심 7초 → 입력 해제 후 상세 확인 → 동시 완성 5초 한 번 → 본편 20초 → 자동 크레딧 → 결과. 각 구간 중단 후 위 복귀 기준과 비교, 보상 재지급 0 | flow·stage2·save |
| QA12 | 종료 세 시험과 포기 응답 유실 후 타이틀 확인. RecoveryVisualTests | 회생 가능·불가·포기 비교. 불가만 3초 차단, 포기 직행, 재도전 승인 후 재점화 | flow |
| QA13 | 미포함 | PC·모바일·웹 동일 60초 강화·판매 입력. 효과량과 프레임 시간·GC·풀 최고치 기록 | flow·visual |
| QA14 | 미포함. [#204](https://github.com/means-kim/Hephaestus-Forge/pull/204) 임시 Canvas 104/104 재사용 | 변경된 실제 화면에서 마지막 컷·피벗·행 순서·가림과 셰이더 경계 확인. 미승인 마스크 별도 보류 | visual |
| QA15 | 이탈 잠금·늦은 게임 오버 완료. ForgeTeardownTests·ContentTeardownTests | 확대 도중 타이틀 후 재진입. 카메라·색·음량·속도·풀·입력 복원, 이전 콜백 영향 없음 | flow·visual |

첫 시작은 빈 저장 조회부터 검증한다. T01 화면, 실제 홀드와 입력 장치, 도감 표시 시간, 서버 지급·동일 요청 재전송은 모의 시험의 판정 대상에서 제외했다. 재도전 응답 유실은 기존 RunManagerTests.RetryStartsOnceAndRecoversLostReplyWithCheckAndResume을 재사용한다.
