# 마감 전 Codex 9개와 Claude 5개 워크트리 배정

2026-12-23 17:35 KST 인계 · 남은 약 20시간을 기준으로 12월 24일 13:35 KST를 계획상 마감으로 잡았다. 실제 마감이 달라지면 마지막 2시간의 검증 여유를 먼저 확보한다.

[프로젝트 규칙](../../CLAUDE.md) · [기능별 현황](progress.md) · [Unity 사용](unity-check-codex.md) · [게임필 작업표](../features/game-feel/tasks.md) · [서버 확인](../qa/server-check.md) · [WebGL](../qa/webgl-check.md)

## 시작 방법

1. 현재 워크트리 이름과 아래 표의 행을 맞춘다. 각 브랜치는 `release/<워크트리 이름>`이다. 첫 작업과 관련된 기능 폴더에서 spec-original, spec-fixed, ADR, tasks 및 가장 최근의 미확인 사유를 확인한다. 실행된 시험을 다시 만들지 않는다.
2. 기준 코드 `77a678b`는 원격 `integration/next`의 `dde9ab5`와 `main`의 `7972111`을 합쳤다. [#232](https://github.com/means-kim/Hephaestus-Forge/pull/232) 음원 48종·음악 8단계, [#233](https://github.com/means-kim/Hephaestus-Forge/pull/233) 도감 표시 순서, [#235](https://github.com/means-kim/Hephaestus-Forge/pull/235) 상점 음악 감쇠와 최신 음원 9종을 포함한다. 이전 작업 브랜치를 다시 합치지 않는다.
3. 19:20 KST 협업 재개 기준은 origin/integration/next의 855384a9다. 원본 main은 Unity에서 사용 중이므로 총괄은 원격 커밋을 읽어 검토한다. Claude 총괄은 세 담당자의 후속 배정과 교차 검토, Codex 총괄은 전체 일정과 담당 경계 조율을 맡는다. 기존 세션을 재사용한다.

## 담당자별 첫 작업과 완료 조건

| 워크트리 | 바로 시작할 일 | 통합에 넘길 기준과 후속 작업 |
| --- | --- | --- |
| codex-integration | [CORE-09a·09b·10~14](../features/currency/tasks.md). 배치 컴파일·전체 EditMode 기준선 확보. GameScene의 GameInstaller, 저장 복구, 음원·화면 참조 확인 | 실패를 담당별로 나누고 진행을 막는 수정부터 통합한다. 승인된 46종과 음원 참조 누락 검사 후 CORE-12 빌드 조건 확인. 테스트와 빌드 결과에 커밋 명시 |
| codex-save | [SAV-07·08·10·19·29](../features/data-save/tasks.md). 이전 회차 응답, 동일 ID 재전송, 저장과 탭 이탈 경합을 기존 GameRequestSessionTests·SaveScreenTests와 대조 | 로그아웃·재접속, +99 미완료 홀드, +100 본편/크레딧, 미확인 결과에서 보상 중복과 진행 손실이 없어야 한다. CORE-10·11·13·14 변경은 재현 자료와 함께 통합에 전달 |
| codex-analytics | [ANA-15~20](../features/analytics/tasks.md). #227과 AnalyticsWiringTests·AnalyticsWebGlTests부터 확인. 거절·철회·계정 전환 후 대기열, 중복 전송, WebGL DTO 보존 점검 | 참여자에게만 화면 기록이 한 번 남고 전송 실패가 플레이·저장을 막지 않아야 한다. 새 수집 항목·외부 테스트 없이 결함 수정만 진행 |
| codex-forge | [ENH-21·22·25·26·31](../features/enhance/tasks.md), [EQ-11·12](../features/equipment/tasks.md). 연타·지연·+99 도전에서 입력 중복과 잘못된 결과음부터 재현 | [BUF-31~37](../features/buff/tasks.md) 중 미완료 항목과 [SEL-13·14·18](../features/sell/tasks.md)의 보호·파괴·축복·판매 후 잠금 해제 점검. 전용 연출은 각 한 번만 재생 |
| codex-flow | [FLW-32·36~40·51~56·58·60·62](../features/game-flow/tasks.md). 최종 공통 1초, 방어 총 2.5초, 파괴 총 3초, 성공 시 초심 7초 이후 상세·도감·엔딩 순서 확인 | 포기·게임 오버·재도전 분리, 중단 뒤 본편/크레딧 복구. 대장간 음악 8단계와 상점 감쇠 복원, 화면 이탈 시 공통 카메라·음향·입자 복원 확인 |
| codex-stage2 | [STO-10~13·17](../features/storage/tasks.md) 만석·교체·일괄 판매 취소와 [SHP-14~17·22](../features/shop/tasks.md) 잠금·구매 중 재입력 점검 | [CDX-27~29·33](../features/codex/tasks.md) 유물 → 시너지 → 도감 → 상점 복귀와 +100 동시 완성 확인. |
| codex-visual | [REL-16·19](../features/relic/tasks.md), [SYN-15·19](../features/relic-synergy/tasks.md), [CUR-15](../features/currency/tasks.md). 승인 그림·음원·HUD 참조와 실제 발동 슬롯을 대조한다 | 대상 커밋과 재현 절차를 main Claude에 전달해 1920×1080·1440×1080에서 잘림·중복음·풀 회수를 확인한다. 새 음원의 미연결 목록은 [연결표](audio-map.md)에 기록. 씬 변경은 통합에 전달 |
| codex-kpi | [기존 미확인 사례](../qa/cases/remaining.md)와 [서버 기록](../qa/server-check.md)을 대조한다. #220·#230 결과를 재사용하고 SAV-06·08·10 및 ANA-07~13의 남은 서버 조건만 맡는다 | PGlite와 실제 서버 근거를 구분한다. 권한·재전송·복구 결함은 재현 절차로 전달한다. [서버 시험 범위](verify-claude.md)를 유지한다. 실제 시험은 기존 허가 계정만 사용 |
| codex-game-feel | 전체 회차 QA 담당. 기존 FullRunTests와 [QA01~15](../features/game-feel/tasks.md)를 매핑한다. 첫 회차 → 강화 → 판매 → 구매 → 보관·교체 → 최종 → 결과 → 재도전, 포기와 중단·복귀 경로부터 확인 | 재현 가능한 통합 시험과 결함 목록을 만든다. 해당 빌드·입력·기대값·실제값·담당을 기록한다. 화면 근거는 visual, 배치 결과는 integration에서 받아 같은 시험을 재사용한다. 마지막으로 진행표와 릴리스 미확인 목록 갱신 |
| claude-storage | STO-09~13 보관함 | UI/Storage·Storage 전담, 공용 연결은 통합 |
| claude-enhance | ENH-25·26 일반 목표와 확률·결과 표시 | 일반 강화 표시 전담, 최종 도전 입력과 분리 |
| claude-stage2 | FLW-34·35·50 일반 튜토리얼과 일시정지의 입력 충돌 및 사용성 | UI/GameFlow의 Tutorial*·PauseRun*과 TutorialTests.cs·TutorialVisualTests.cs 전담. 일반 코드는 codex-stage2, 공용 연결은 통합, 프리팹은 visual에 요청하고 작업표 근거는 flow에 전달 |
| claude-verify | QA01~15의 후보 버전과 실제 플레이 기록, 모의 시험 및 예외 경로 독립 대조 | docs/qa/claude-play-review.md와 별도 ClaudePlayRegressionTests.cs만 담당. 재현 조건과 미확인 범위를 game-feel과 기능 담당에 전달 |
| claude-analytics | 분석 이벤트와 SQL·KPI 집계의 동의·재전송·회차 경계 대조 | docs/qa/claude-analytics-review.md와 Tools/KpiCheck/claude-contract.cjs만 담당. 클라이언트 수정은 codex-analytics, 서버 시험은 codex-kpi에 전달 |

## 편집 범위와 합치는 순서

- integration만 공용 파일과 씬을 저장한다. save는 DataSave·UI/DataSave와 저장 전용 시험, analytics는 Analytics·UI/Analytics와 분석 전용 시험, kpi는 Tools/CaseCheck·ServerCheck·KpiCheck 및 서버 검증 기록을 맡는다. 공용 Core 내부 코드는 통합 담당에게 요청한다.
- forge는 Enhance·Equipment·Sell·Buff와 해당 UI, flow는 GameFeel·UI/GameFeel·UI/GameFlow(튜토리얼·일시정지 제외), codex-stage2는 Shop·Storage·Codex·Relic·RelicSynergy·GameFlow의 일반 코드와 UI/Shop·Storage·Codex를 맡는다. visual은 UI/Relic·RelicSynergy·Currency와 화면 프리팹을 맡는다. 화면 공통 부분은 integration이 조정한다.
- game-feel은 전체 회차 전용 시험, QA 기록, progress.md를 맡는다. 기능별 tasks.md는 기능 담당자, CORE 항목은 integration, CUR 항목은 visual이 기록한다. 분석 작업표는 analytics, 저장 작업표는 save가 서버 증거를 받아 갱신한다. 테스트 파일도 한 명만 수정한다.
- GF-02·03·09·11·16·17은 flow, GF-04·06·07·08·13은 forge, GF-14는 stage2, GF-01·05·10·12·15는 visual이 완료를 기록한다. QA01~15 기록은 game-feel이 모은다. 같은 작업표는 담당 구간만 수정한다. 기능별 GF 링크를 체크박스로 복원하지 않는다. UX-01~03은 visual이 화면과 글꼴을 대조하고 flow가 게임 진행 작업표에 기록한다. AUD-01~03은 flow가 맡고 공통 설정과 씬 변경은 integration에 요청한다. [범위 대조표](task-scope.md)에서 기존 기능과의 경계를 확인한다.
- 기능별 커밋과 lint 후 완료 커밋·시험 근거·미확인 내용만 통합에 전달한다. 최초 공통 기준점은 로컬 release/codex-integration이다. 아직 공유되지 않은 기준 커밋을 포함하는 기능 PR을 먼저 올리지 않는다. 통합 담당이 기준점을 integration/next에 반영한 뒤 그 브랜치로 PR을 모은다. 강제 푸시, 다른 작업 폴더의 변경 정리, 검증 전 main 병합은 하지 않는다.

## 남은 시간 운영 · KST

| 목표 시각 | 통과 기준 |
| --- | --- |
| 12/23 19:35 | 기준선 시험과 병목 목록 확보. 시작 불가·저장 손실·이중 지급·입력 고착·빌드 실패가 최우선 |
| 12/24 01:35 | 한 회차와 중단 복구가 이어지는 후보 통합. 기능 완료 및 빌드 검사만 남았는지 확인하고 가능한 첫 시점에 WebGL 후보 검증 |
| 12/24 07:35 | WebGL에서 실제 로그인·저장·재접속·조작·사운드 점검. 미확인 이유와 재현 자료를 같은 커밋에 연결 |
| 12/24 11:35 | 신규 기능 동결. 출시 차단 결함만 수정하고 후보 커밋 고정 |
| 12/24 13:35 | 마지막 2시간은 재검증과 전달에 사용. 빌드 위치·버전·남은 위험과 복귀 가능한 이전 커밋 기록 |

## 유지할 제한

- Editor 사용은 허용됐다. 사용자가 중지하면 두 Editor의 신규 작업을 멈춘다. 사용자 원본 변경을 보존한다. 플레이어 빌드는 CLAUDE.md의 완료 조건을 지킨다.
- [12월 23일 결정](approved-scope-1223.md)을 우선한다. 기존 30종과 FX21~30·MK01~06을 합친 46종의 연결이 승인됐다. visual이 FX 카탈로그와 프리팹, 통합이 씬을 맡는다. FX29는 64×16 네 칸이며 MK는 선형 Texture2D로 연결한다. 원본은 보존한다.
- 음향과 판매 보상 구간은 조정 가능한 표시 초기값이다. 전역 음량을 두 번 곱하지 않는다. 엔딩은 현행 순서를 유지하며 PC는 종료하고 WebGL은 안내 후 타이틀로 돌아간다.
- SAV-07·CDX-14·BUF-35·ANA-12는 [검토 순서](sql-review-1223.md)에 따라 격리 DB에서만 확인한다. #268 원본은 병합하지 않는다. 활성 SQL과 실제 서버를 유지하고 적용·예약·배포하지 않는다. ANA-07 추가 SQL은 별도 검토한다. 미참여 구간과 분리할 수 없는 혼합 누계는 집계에서 제외한다.
- [게임필 §7](../features/game-feel/spec-fixed.md)의 타격음 0.08초, 엔딩 진행, FX29 규격, 보상 단계 경계 결정을 유지한다. 입력 제한과 연출 상한을 늘리지 않는다.
- #152 개발자 도구와 #158 분석 원본 자동 삭제의 병합·적용·예약은 계속 보류한다. 서버 설정 변경, 부하 시험, 신규 계정 생성, 외부 테스트 초대와 공개 배포는 이번 인계에 포함되지 않는다. 실제 시험에 필요한 승인 계정이 없으면 로컬 검증을 먼저 하고 구분해 남긴다.
