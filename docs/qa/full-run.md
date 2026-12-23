# 전체 회차 P0 검증 기록

2026-12-23 · 인계 `3620f8e` (#236) · 시험 `13c4879` · [FullRunTests](../../Assets/01_Script/Tests/EditMode/FullRunTests.cs) · [인수 기준](../features/game-feel/tasks.md)

**화면 인수 15건 모두 미확인.** Windows .NET 10.0.11에서 아래 5개 경로의 모의 상태 전환이 통과했다. Unity 빌드·EditMode·화면·실서버는 실행하지 않았다. 이 실행에서 재현된 진행 차단 결함은 없다.

임시 별도 컴파일에서 NUnit 3.14와 실제 관리자·도메인 코드를 사용했다. 복사본의 UniTask를 Task로 바꾸고 프레임 대기는 수동 큐로 진행했다. Unity 속성·Mathf, 요청 관리자와 기획 데이터 로딩은 대역으로 교체했다. 각 시험마다 SetUp 후 열거자를 끝까지 실행했다. 이 검사는 Unity의 실제 프레임 순서나 직렬화 보존을 보증하지 않는다. 재검증 기준은 저장소의 원본 시험이다.

## 재현과 관찰

codex-integration에 위 시험 커밋을 포함한 후보에서 EditMode 필터 `FullRunTests` 5건 실행을 요청한다. 실패 시 후보 SHA·시험명·첫 실패 단언·스택과 XML을 남긴다. 각 시험은 새 모의 저장으로 시작한다. 판매는 기존 SellManager 처리기에 전송 함수만 주입하고 나머지 거래는 저장소 대역이 공유한 스냅샷을 쓴다. 아래 금액과 성공 연속 응답은 시험 입력이다.

| 시험 | 입력과 중단 지점 | 기대값 | 독립 .NET 관찰 |
| --- | --- | --- | --- |
| ClearAfterTradeResumeAndRetry | 저장 없음 조회 → 첫 시작 → +1 판매 → R01 구매 → +5를 세 번째 칸에 보관 → 타이틀·이어하기 → 새 검 +1과 교체 → +50 이어하기 → +99 요청 전 재실행 | 에테르 3→2, R01 한 개와 구매 표시 유지. +5 보관 뒤 배경 2, 원래 검으로 +99, 보관 검 +1, 배경 7. 일반 강화 차단·최종 0G 허용 | UUID·단계·잔액·입력 단언 통과 |
| 같은 시험 후반 | 최종 성공 → 초심 → 상세 → 55종 도감 완료 신호 → 본편 8초·크레딧 5초·결과 선택 전 각각 관리자 재생성 및 조회 → 재도전 두 번 | 본편·크레딧은 해당 단계, 결과는 선택 가능 상태로 복구. 단계 저장은 ending → credits → result 각 한 번. 새 회차 하나에서 보관함·유물·상품·에테르 초기화 후 +1 가능 | 단계 순서·재시작 횟수·다음 강화 통과 |
| QuitBeforeStoryReturnsToTitleAfterClear | +99 저장 이어하기 → 성공 후 birth에서 종료 → 재조회 → 새 게임 | [Q20](../features/data-save/spec-fixed.md)에 따라 조회 응답에서 birth 결과 제외. 엔딩·재도전 없이 새 회차 진입 | 이전 결과 없음, 단계 저장 0회, 새 ID 확인 |
| ExhaustionEndsOnce | 강화 후 이탈 → 회생 불가로 복귀 → 입력 잠금 해제 → 재도전 | 잠금 중 게임 오버 0회, 해제 후 1회, 결과 game_over | 횟수와 새 회차 +1 통과 |
| AbandonSkipsGameOver | 회생 가능으로 복귀 → 포기 두 번 → 결과 미확인 종료·재조회 → 재도전 | 포기 한 번만 수락, 게임 오버 0회, abandoned 결과 복귀 | 중복 거절·결과·다음 강화 통과 |
| InterruptedGameOverRestoresOnlyResult | 게임 오버 완료 대기 중 타이틀 → 같은 실행에서 조회 → 재도전·+1 → 이전 연출 완료 | 종료 결과 한 번만 선택, 이전 완료로 새 회차 이탈·결과 재개 없음 | 이탈 횟수 유지, 결과 없음, 입력 가능 |

## QA01~15 대응과 화면 요청

codex-visual에 같은 후보의 1920×1080·1440×1080 기록을 요청한다. 아래 입력으로 기대값과 비교해 후보 SHA·플랫폼·해상도·실제값·영상 시각 또는 로그를 남긴다. 불일치하면 해당 행 담당에게 같은 입력과 최초 차이 프레임을 전달한다. 표의 기존 시험은 재사용 대상이며 이번에 별도 실행하지 않았다.

| QA | 회차 시험이 다루는 범위와 기존 근거 | 추가 재현 입력과 기대값 | 담당 |
| --- | --- | --- | --- |
| QA01 | 순차 강화만. EnhanceTests·RunVersionTests | 0·100·300ms 지연에서 0.2초 연타·재전송. 예약 0, 접촉·결과 각 1회. SE01과 접촉 프레임 비교 | forge·flow |
| QA02 | 오류 모의 없음. EnhanceTests | 타격 직전 통신 중단 후 복귀. 실패·파괴음 없이 다시 입력 가능 | forge·save |
| QA03 | 성공만. ForgeFeelTests | 무음 8종 비교. 방향·형태로 판독하고 실제 파괴만 검 분리 | forge |
| QA04 | 미포함. BuffEffectVisualTests | R19와 S05 동시 조건에서 감소만 표시, 파괴·계승·축복 0회 | forge·visual |
| QA05 | 미포함. BuffPresentationTests | S05 기본 +0, +51→25·+99→49. 지급 0~4개, 새 검 한 번, 일반 1.5초 이내 | forge |
| QA06 | 교체만, 콤보 0 고정. ComboVersionTests | 1·5·10·20·30·50 전후와 건너뛰기, S06 잔여·교체 비교. 도착 구간만 강조 | forge |
| QA07 | 중첩 없음. GameFeelTests | 대성공·50콤보·승급·기록 동시 달성. 확대·섬광 각 한 번, 슬롯·알림 전부 표시 | flow·visual |
| QA08 | 첫 시험 거래·복귀. EnhanceStorageTests·SellTests | 같은 경로에 4→5칸, 만석 판매 후 보관, 교체 취소, 5개 일괄·자동·연속 판매, 상한·0 보상·재전송 추가. 슬롯·실수령·B02 복원과 입자 중복 확인 | stage2·forge |
| QA09 | 최고 단계와 활성 검 구분. RunManagerTests·ForgeMotionTests | +13→26 뒤 자동 판매·하락·교체·복귀. 최고 배경 유지, 오라만 현재 검 추종 | flow·forge |
| QA10 | +99 요청 전 복귀와 성공. HoldButtonViewTests·FinalChallengeSequenceTests | 홀드 도중 이탈 후 복귀. 소모·자동 시도 0, 새 홀드 필요. 성공·방어·파괴 첫 1초 동일, 방어 2.5초·파괴 3초 | flow·forge·save |
| QA11 | 첫 두 시험. 도감 완료는 신호 대역. EndingVisualTests·CodexTests | 초심 7초 → 입력 해제 후 상세 확인 → 동시 완성 5초 한 번 → 본편 20초 → 자동 크레딧 → 결과. 각 구간 중단 후 위 복귀 기준과 비교, 보상 재지급 0 | flow·stage2·save |
| QA12 | 종료 세 시험. RecoveryVisualTests | 회생 가능·불가·포기 비교. 불가만 3초 차단, 포기 직행, 재도전 승인 후 재점화 | flow |
| QA13 | 미포함 | PC·모바일·웹 동일 60초 강화·판매 입력. 효과량과 프레임 시간·GC·풀 최고치 기록 | flow·visual |
| QA14 | 미포함. [#204](https://github.com/means-kim/Hephaestus-Forge/pull/204) 임시 Canvas 104/104 재사용 | 변경된 실제 화면에서 마지막 컷·피벗·행 순서·가림과 셰이더 경계 확인. 미승인 마스크 별도 보류 | visual |
| QA15 | 이탈 잠금·늦은 게임 오버 완료. ForgeTeardownTests·ContentTeardownTests | 확대 도중 타이틀 후 재진입. 카메라·색·음량·속도·풀·입력 복원, 이전 콜백 영향 없음 | flow·visual |

첫 시작은 빈 저장 조회부터 검증한다. T01 화면, 실제 홀드와 입력 장치, 도감 표시 시간, 서버 지급·동일 요청 재전송은 모의 시험의 판정 대상에서 제외했다. 재도전 응답 유실은 기존 RunManagerTests.RetryStartsOnceAndRecoversLostReplyWithCheckAndResume을 재사용한다.
