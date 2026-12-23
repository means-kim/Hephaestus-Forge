# 튜토리얼·일시정지 입력 점검 (claude-stage2)

FLW-34·35·50의 화면 부분을 점검한 기록이다. 기준은 `855384a9`, 날짜는 2026-12-23이다. [작업표](../features/game-flow/tasks.md)는 codex-flow가 이 근거로 갱신한다.

## 찾은 문제와 수정

씬의 캔버스 순서는 상점·보관함·도감 2, 일시정지 창 5, 튜토리얼이 있는 `Overlay` 10, 도감 완성 연출 20, 저장 안내 25, 통신 상태 30이다. 아래 원인은 씬·프리팹 값과 코드를 읽어 찾았다. 실제 Play로 재현한 것은 아니다.

| 상황 | 수정 전 | 수정 |
| --- | --- | --- |
| 첫 강화 안내 중 ESC, 또는 탭을 나갔다가 복귀 | 전체 화면 `FirstStrike`(10)가 일시정지 창(5)을 덮는다. 입력 잠금 때문에 강화도 되지 않고 계속하기도 눌리지 않는다. ESC로만 빠져나온다. | 선택이 필요한 상태에서 일시정지 창을 22로 올린다. 결과를 기다리는 `Waiting`에서는 엔딩과 결과 연출을 가리지 않도록 5를 유지한다. |
| 다른 안내가 떠 있을 때 일시정지 | 안내 창(아래에서 297~497)이 계속하기·저장 버튼(369~443)을 가린다. | 위와 같다. |
| 첫 강화 안내 중 일시정지 버튼 클릭 | 클릭이 첫 강화로 바뀐다. | `TutorialStrikeArea`가 버튼 자리의 클릭을 통과시킨다. **아래 연결 1이 있어야 동작한다.** |
| 도감을 연 채 T13 등 안내가 표시됨 | 열람 잠금 때문에 다음·건너뛰기가 반응하지 않는다. | 안내 닫기는 거래가 아니므로 잠금 중에도 받는다. 첫 강화 중에는 계속 막는다. |
| 자동 안내와 같은 항목의 도움말 열기 | 같은 문구를 두 번 닫아야 한다. | 겹쳐 열지 않는다. 분석에도 도움말 열기로 남지 않는다. |
| 도움말을 읽는 중 상태 재수신 | 도움말이 닫힌다. | 유지한다. 회차를 벗어나면 닫는다. |
| 버튼으로 일시정지 → ESC로 계속 → Enter | 버튼 선택이 남아 다시 일시정지된다. | 누른 뒤 선택을 해제한다. |
| 상점·보관함 위의 도감에서 ESC | 아래 메뉴가 먼저 닫힌다. | codex-stage2의 로컬 커밋 `c8f5dbe8`과 같은 두 줄을 반영했다. 그 커밋의 시험 `EscapeClosesBookBeforeUnderlyingMenu`와 작업표 기록은 여기 없다. |

첫 강화 전 거래 차단(판매·유물·보관함·도감 입력, 상점 열기)은 기존 `TutorialInputBinder`와 `AllowsOtherInput`에서 처리한다. 코드에서 새 결함은 찾지 못했다.

## 통합 요청 (codex-integration)

`GameInstaller`에서 연결한다.

1. `tutorialTargets` 목록에 `[TutorialView.PauseTarget] = _pauseRunBinder == null ? null : _pauseRunBinder.PauseButton`을 넣는다.
2. `PauseRunUseCase`의 마지막 콜백을 `() => (_tutorialBinder != null && _tutorialBinder.TryDismissHelp()) || _pauseRunBinder.TryDismissMenu()`로 바꾼다. ESC가 열린 도움말을 먼저 닫는다.
3. T06의 강조 대상 `_targetLevelPanel`은 안내가 뜰 때 닫혀 있어 강조 틀이 나오지 않는다. 목표 단계 창을 여는 `EnhanceInfoView/TargetButton`으로 바꾼다.

## 화면 요청 (codex-visual)

**안내 창 위치** — `Tutorial.prefab`의 `Panel` Anchored Position X를 0에서 **340**으로 바꾼다. codex-stage2가 전달한 1440×1080 캡처 `local-store.png`에서 창(왼쪽 308, 위 653)이 보관함 슬롯 3~5(아래 약 680)를 가린다. 1920×1080에서도 창 왼쪽 480이 보관함 오른쪽 약 680보다 왼쪽이라 겹친다. 아래는 캡처와 프리팹 값으로 계산한 결과이며 화면 확인이 필요하다.

| 해상도 | 보관함 오른쪽 | 옮긴 창의 좌우 | 여유 |
| --- | ---: | ---: | --- |
| 1440×1080 | 590 | 599~1430 | 왼쪽 9, 화면 끝까지 10 |
| 1920×1080 | 약 680 | 820~1780 | 왼쪽 140, 화면 끝까지 140 |

높이는 그대로다. 위의 상점 축소 상품, 아래의 판매 영역과 세로로 겹치지 않는다.

**도움말 버튼**


시스템별 도움말 버튼이 씬과 프리팹에 하나도 없다. `TutorialView.ShowHelp`를 부르는 곳은 시험뿐이다. 버튼의 `OnClick`에 `TutorialView.ShowHelp`와 안내 번호를 지정하면 코드 추가 없이 동작한다. 판매 T02, 보관함 T05, 상점 T07, 유물 T08, 버프 T12가 후보이며 위치는 정해지지 않았다. 도감은 열람 중 입력이 잠기므로 책 바깥에 두어야 한다.

## 시험

| 확인 | 결과 |
| --- | --- |
| lint | 통과 |
| `Assets/01_Script` 전체 컴파일(.NET, Unity 참조) | 오류 0 |
| NUnitLite: TutorialTests·TutorialVisualTests·PlayTimeTests 39건 | 31건 통과. 8건은 Unity 엔진 호출이 필요해 실행 오류. 단언 실패 0 |

**Unity에서 실행해야 하는 새 시험 4건** — `TutorialVisualTests`의 `StrikeAreaLeavesPauseButtonClickable`, `HelpDoesNotRepeatActiveGuideAndSurvivesReload`, `GuideClosesWhileBookHoldsInputLock`, `ScenePausePanelStaysAboveGuideOnlyWhenChoiceIsNeeded`. 나머지 4건은 기존 PlayTimeTests다.

**Play 확인**

1. 새 회차의 첫 안내에서 ESC → 계속하기 클릭 → Space로 첫 강화.
2. 같은 안내에서 탭 이탈 → 복귀 → 계속하기 클릭. 이후 클릭 강화가 한 번만 되는지 확인.
3. 첫 안내에서 일시정지 버튼 클릭. 강화되지 않고 창만 열려야 한다(통합 요청 1 이후).
4. +15 직후 안내가 떠 있을 때 일시정지. 안내가 창을 가리지 않아야 한다.
5. 첫 도감 열람에서 T13의 다음 버튼.
6. 엔딩이나 결과 연출 중 탭 복귀. 대기 창이 연출을 덮지 않아야 한다.

codex-visual의 격리 Play(`f99e700d`, 19:22~23 KST)는 첫 강화를 마친 뒤 포커스를 잃고 돌아와도 일시정지가 유지되고 계속하기가 보임을 확인했다. 첫 강화 안내 중의 복귀는 포함하지 않는다.
