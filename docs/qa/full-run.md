# 전체 회차 P0 검증 기록

2026-12-23 · 인계 `3620f8e` (#236) · [PR #240](https://github.com/means-kim/Hephaestus-Forge/pull/240) · 시험 `d6bb98c` · [FullRunTests](../../Assets/01_Script/Tests/EditMode/FullRunTests.cs) · [인수 기준](../features/game-feel/tasks.md)

**[#267](https://github.com/means-kim/Hephaestus-Forge/pull/267) 기준 Unity EditMode 전체 1,242/1,242, 회차 10/10 통과.** 통합 담당의 회신과 `Logs/core-09c76aa-20261223-183918.xml`을 대조했다. 실패·미결·건너뜀은 0건이다. `09c76aa`와 `integration/next` `df4fdca`의 차이는 재화 작업표와 통합 확인 문서뿐이며 `main` `7b198c2`와 후자의 트리가 같다. 원본 시험명과 XML이 일치한 아래 기존 8건과 후속 2건만 포함한다.

`07294b7`은 1,192건 중 회차 8건, `447e275`는 1,217건 중 회차 10건을 포함해 모두 통과했다. 늦은 완료 진단 순서를 보완한 뒤 `ecfb210`에서도 전체 1,225건과 회차 10건이 통과했다. 배치 간 같은 시험은 합산하지 않는다.

## 배치 검증 이력

- `93ac8a0`은 #240의 `96a4fb0`을 포함한다. `Logs/core-93ac8a0-20261223-180736.xml`에서 회차 8건 통과, 전체 1,173건 중 1,172건 통과. 유일한 실패는 `ContentEventTests.CardClickPublishesIdButRestoringSelectionDoesNot`였다. R20 카드 클릭 시 열람 상태가 없어 `OpenCodexUseCase.ReadingSuspended`에서 NullReferenceException이 발생했다.
- `5674968`은 `integration/next`의 `6fea4b0`과 #240만 합친 후보다. `Logs/core-5674968-20261223-180925.xml`에서 회차 8/8 통과. 도감 시험은 포함하지 않았다.
- stage2가 `4d6b68a`에서 시험에 열람 상태를 연결했다. `Logs/core-64cb762-20261223-181114.xml`에서 회차 8건과 도감 카드 클릭 시험을 포함해 1,175/1,175 통과했다. R20 알림이 한 번만 발생해 도감 시험 실패 건은 종결한다. 배치 간 동일 시험은 중복 집계하지 않는다.

## #267 이후 추가한 회차 시험 · Unity 미확인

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
| integration | #267 기준 진단 변경 포함 10/10 통과 | `243c74d` 포함 후보의 EditMode XML에서 추가 3건을 포함한 13건과 실패·미결·건너뜀 대조 |
| P0 · visual·flow·forge·stage2 | [#242](https://github.com/means-kim/Hephaestus-Forge/pull/242) 입력·잠금, [#243](https://github.com/means-kim/Hephaestus-Forge/pull/243) 거래 복귀, [#246](https://github.com/means-kim/Hephaestus-Forge/pull/246) 최종·종료 경계의 기능 시험과 대조 | 같은 후보의 두 해상도 녹화 수령 시 QA01~12·15 대조. 실제 홀드·잔여음·늦은 콜백과 중복 보상부터 확인한다 |
| 화면·성능 · visual·flow | [#245](https://github.com/means-kim/Hephaestus-Forge/pull/245) 및 visual `0d7e44a`에서 음원 139종 중 74종 직접 참조. 두 해상도 유물·배지 미리보기는 원본 `7972111` 기준 | QA14는 변경된 후보 화면에서 가림·경계와 실제 출력 확인. QA13은 동일 후보의 세 플랫폼 60초 측정 대기 |
| 저장·서버 · save·kpi | 모의 응답은 저장 결과를 주입한다. [기존 서버 사례](cases/data-save.md)의 SAV-TC-19는 확정 요청 재전송을 다룬다 | 동일 버전 서버 근거 수령 시 포기 응답 유실, 최종 판정·보상 중복 여부를 대조한다. 실서버 직접 검증은 수행하지 않았다 |

첫 배치 `2c74d64`의 공용 요청 시험 실패 2건은 `5faa254`의 개별 값 비교 수정 후 1,093/1,093 통과했다. 이 두 배치의 회차 시험은 이전 3건이므로 현재 10건 집계에서 제외했다.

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

`09c76aa` XML에서 아래 기능 시험 클래스 18개를 중복 없이 집계해 399/399 통과를 확인했다. FullRun 10건과 별도다. 아래 표는 #267 기준이며 화면 인수 15건은 미확인이다.

visual 회신에 따르면 `7b198c2` 추출본에는 실행 파일·녹화·재생 로그가 없다. `7972111`의 화면과 SE29·SE31 정적 연결은 후보 재생 근거에서 제외했다. 같은 트리의 오프라인 플레이어나 1920×1080·1440×1080 녹화를 받으면 QA10~12·15부터 확인한다. 후보 SHA·플랫폼·해상도·실제값과 영상 시각을 남기고 차이가 난 첫 프레임을 담당에게 전달한다.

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
| QA14 | 미포함. [#204](https://github.com/means-kim/Hephaestus-Forge/pull/204) 임시 Canvas 104/104 재사용 | 변경된 실제 화면에서 마지막 컷·피벗·행 순서·가림과 셰이더 경계 확인. 미승인 마스크 별도 보류 | visual |
| QA15 | 이탈 잠금·늦은 게임 오버 및 최종 성공 완료. ForgeTeardownTests·ContentTeardownTests | 확대 도중 타이틀 후 재진입. 카메라·색·음량·속도·풀·입력 복원, 이전 콜백 영향 없음 | flow·visual |

첫 시작은 빈 저장 조회부터 검증한다. T01 화면, 실제 홀드와 입력 장치, 도감 표시 시간, 서버 지급·동일 요청 재전송은 모의 시험의 판정 대상에서 제외했다. 재도전 응답 유실은 기존 RunManagerTests.RetryStartsOnceAndRecoversLostReplyWithCheckAndResume을 재사용한다.
