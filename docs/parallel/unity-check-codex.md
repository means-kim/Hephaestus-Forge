# Unity 운영과 검증 인계

[현재 배정](next-work.md)과 [프로젝트 규칙](../../CLAUDE.md)을 따른다. 모든 세션과 후속 배정에서 컴퓨터 직접 제어를 금지한다. CUA, OS 마우스·키보드 입력, 창 포커스 강제 전환, 데스크톱 캡처, 브라우저 직접 조작을 하지 않는다. 코드 편집·셸·Git·테스트·로그 분석은 계속하되 이 수단으로도 금지한 조작을 하지 않는다.

격리 Play와 Game View 캡처는 main Claude가, 컴파일과 EditMode 배치는 `codex-integration`이 맡는다. 두 담당자는 Editor 시작과 종료를 서로 알린다. Unity 조작은 두 담당자만 대상 프로젝트 경로와 PID를 확인한 뒤 Unity MCP·Unity CLI·Unity 자체 배치로 수행한다. 입력은 게임 내부 시뮬레이션만, 캡처는 Game View 캡처만 허용한다. 실제 음향 청취와 브라우저 조작 등 수행할 수 없는 항목은 미확인으로 기록한다.

## 동시에 여는 프로젝트

| 담당 | 대상 | 작업 |
| --- | --- | --- |
| main Claude | 통합 담당에게 인계받은 격리 프로젝트 한 개 | Play Mode에서 내부 입력, 해상도, Game View와 오디오 소스 상태를 기록 |
| codex-integration | codex-integration 워크트리의 별도 Editor 한 개 | Unity 6000.3.22f1 배치 컴파일, EditMode, 씬 참조 확인과 조건 충족 후 빌드. 한 번에 한 작업 |

- 원본을 포함해 Editor는 최대 두 개다. 원본이 열려 있으면 main Claude와 통합 담당이 두 번째 슬롯을 번갈아 쓴다. 시작 전에 대상 경로와 기존 PID를 대조하고 새 실행 직후 반환된 PID와 경로를 기록한다. 종료와 잠금 해제를 확인한 뒤 다음 담당에게 인계한다. 같은 프로젝트를 두 번째로 열지 않고 Library·Temp·Logs·빌드 출력을 공유하지 않는다. 임포트 작업자와 메인 Editor를 구분한다. CLI나 MCP는 대상 프로젝트 경로 또는 인스턴스를 명시한다.
- 최초 병행 시험에서 가용 메모리가 9.7GB에서 약 3.5GB로 내려갔다. 두 번째 Editor는 시작 전 가용 메모리가 6GiB 이상일 때만 실행한다. 실행 중 4GB 미만이면 새 임포트·빌드를 겹치지 않는다. 첫 임포트와 WebGL 빌드 동안에는 큰 화면 갱신을 미룬다. 다른 프로세스를 강제 종료하지 않는다.
- Editor 사용 중지 요청 시 새 실행과 조작을 중지한다. 사용자 세션의 창을 닫거나 변경을 버리지 않는다. 작업 전후의 프로젝트 경로·커밋·변경 상태를 기록한다.

## 화면 검증 절차

1. Git으로 대상 브랜치·변경·미푸시 커밋을 확인한다. 원본은 그대로 두고 지정된 격리 프로젝트의 씬 상태만 확인한다. 다른 작업이 있으면 해당 원본은 그대로 보존한다. stash·reset·강제 체크아웃을 하지 않는다.
2. 원본 main과 통합 후보는 버전이 다를 수 있다. 현재 커밋에서 확인한 범위만 인정한다. 후보 확인이 필요하면 배치 종료 후 통합 담당과 조율해 해당 버전을 준비한 별도 프로젝트를 사용한다. 원본을 임의로 후보 브랜치로 전환하지 않는다.
3. 타이틀 → 첫 타격 → 연타 → 거래 → 최종 도전 → 엔딩·결과 경로와 회생·포기를 나눠 본다. 음원은 게임 내부 재생 이벤트·시간·소스 상태로 대조하고 청취 결과와 구분한다. 포커스 이탈과 복귀는 자연 발생한 경우만 관찰한다. [게임필 QA](../features/game-feel/tasks.md)에 증거를 공유한다.
4. 1920×1080과 1440×1080에서 입력·잘림·정렬을 대조한다. 화면 변경은 visual의 전용 작업 사본에서만 저장한다. GameScene·GameInstaller는 integration이 저장한다. 새 원본 그림이나 음원은 수정하지 않는다.
5. 재생을 마치면 시작 전 상태로 돌리고 콘솔과 Git 변경을 대조한다. 자동 변경과 사용자 변경을 구분한다. 보고에는 시험한 커밋과 미확인 범위를 남긴다.

## 배치 검증 기준

통합 워크트리에서 실행한다. 실행 전 프로젝트 잠금, 메모리, 코드 버전, 작업 트리 변경을 확인한다. 아래 예시는 해당 프로젝트의 EditMode 전용이다.

```powershell
$project = (Get-Location).Path
if ((Split-Path -Leaf $project) -ne 'codex-integration') { throw '통합 워크트리에서 실행' }
$logs = Join-Path $project 'Logs'
[void][IO.Directory]::CreateDirectory($logs)
$tag = "$(git rev-parse --short HEAD)-$(Get-Date -Format yyyyMMdd-HHmmss)"
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.3.22f1\Editor\Unity.exe'
$arguments = '-batchmode -nographics -projectPath "{0}" -runTests -testPlatform EditMode -testResults "{1}\{2}.xml" -logFile "{1}\{2}.log"' -f $project,$logs,$tag
$run = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -PassThru
Write-Output "$project PID $($run.Id)"
$run.WaitForExit()
if ($run.ExitCode -ne 0) { throw "Unity 종료 코드 $($run.ExitCode)" }
[xml]$report = Get-Content -LiteralPath (Join-Path $logs "$tag.xml") -Raw -Encoding UTF8
$result = $report.'test-run'
if ($result.result -ne 'Passed' -or [int]$result.total -eq 0) { throw '시험 XML 확인 필요' }
$result | Select-Object total,passed,failed,skipped,inconclusive
```

실제 플레이와 서버·WebGL 확인은 별도로 기록한다. 브라우저 직접 조작이 필요한 스모크는 미확인으로 남긴다. 로컬 HTTP 시험은 브라우저 실행 근거로 쓰지 않는다. 재생 결과를 다른 커밋에 그대로 적용하지 않는다.

## 검증 이력

### 이번 마감 배정의 통합 절차

1. 9개 `release/codex-*`의 완료 통보를 직렬로 처리한다. 원격 저장소, 브랜치, PR 대상, 변경 범위와 SHA를 확인한다. 로컬 전용으로 완료한 경우 보류 여부를 확인하고 해당 SHA만 같은 이름으로 푸시한다. 사용 중인 브랜치는 보존하고 #152·#158은 제외한다.
2. 최신 `integration/next`에서 모의 병합하고 변경분 검사와 전체 EditMode 통과를 확인한다. Game View 확인 결과와 실청 미확인을 분리한다. 새 SHA의 차이를 재검사한다. 코드가 같은 문서 갱신은 기존 결과를 재사용한다. 실패·충돌은 해당 건만 보류하고 담당자에게 재현 절차와 재개 조건을 전달한다.
3. 확인한 HEAD를 지정해 병합하고 결과 트리를 대조한다. 검증된 묶음으로 일회용 브랜치를 만들고 최신 main과의 모의 병합을 확인한 뒤 PR로 반영한다. 원격 main에 각 SHA가 포함됐는지 확인한다. 재개 시 이미 반영된 건을 건너뛰고 열린 PR을 다시 대조한다.

### 2026-12-23 통합 배치

모두 `codex-integration`의 Unity 6000.3.22f1 EditMode다. XML은 로컬 Logs에 있다. 글꼴 SDF와 NuGet 메타데이터 자동 변경은 커밋에서 제외했다.

| 후보 | 결과 | XML |
| --- | --- | --- |
| 2c74d64 | 사용자 실행 1,091/1,093. GameRequestSessionTests의 nullable 버전 튜플 비교 2건 실패 | parallel-2c74d64-20261223-180257.xml |
| 5faa254 | 회차와 버전 단언 분리 후 1,093/1,093 | core-5faa254-20261223-180526.xml |
| 93ac8a0 | 1,172/1,173. ContentEventTests의 null 도감 대역에서 ReadingSuspended 접근 실패 | core-93ac8a0-20261223-180736.xml |
| 5674968 | 6fea4b0에 #240만 합친 후보. FullRunTests 8/8 | core-5674968-20261223-180925.xml |
| 64cb762 | 4096ed1에 저장 c5babe8, 분석 0ae7611, 강화 269519d, 상점·도감 4d6b68a, 화면 e10a3f5, 진행 f99ef3d, 통합 5faa254. 전체 1,175/1,175, 건너뜀·미결 0. 도감 클릭 회귀와 분석 182건 포함 | core-64cb762-20261223-181114.xml |
| 07294b7 | 분석 dd0f9a4, 저장 8361588, 강화 076a30a, 상점 ecac34b, 화면 e10a3f5, 진행 36a176b, 통합 fb76f34. 전체 1,192/1,192 | core-07294b7-20261223-181716.xml |
| bffd57a | 화면 0d7e44a로 교체 후 1,192/1,192. 통합 ced719f 및 main #254 3c31655와 동일 트리 | core-bffd57a-20261223-181931.xml |
| 3dbfd0f | #255~258과 통합 01427f4. 전체 1,207/1,207. 시작 연출 공유, 용암 기준점 5칸, 콤보 규칙 누락, 주기 저장 세션 교체 포함 | core-3dbfd0f-20261223-182529.xml |
| 447e275 | #255~261 순서로 1a94b19, 031f680, 0e8822f, c05db8d, faa2316, 7792067, 528f192 및 통합 e7e2d72. 1,217/1,217. FullRunTests 10건, GameRequestSessionTests 16건, SaveRequestLifecycleTests 5건 포함 | core-447e275-20261223-182803.xml |
| 8443387 | 도감 저장 순서와 장비 교체 시험 추가 후 1,220/1,220 | core-8443387-20261223-182941.xml |
| ecfb210 | 전체 1,225/1,225. #259 진행표 한 파일 외에 통합 81c9818 및 main #264 25b62e8과 일치 | core-ecfb210-20261223-183128.xml |
| 33e6678 | #265의 19b14af 합본 1,238/1,238 | core-33e6678-20261223-183411.xml |
| c105d4d | #265의 def41d6 합본 1,240/1,240. 통합 9119082와 동일 트리 | core-c105d4d-20261223-183542.xml |
| 44ada9f | 1,240/1,242. 추가한 종료 시험 두 건에서 편집 모드 SendMessage 호출이 ShouldRunBehaviour 단언에 걸렸다 | core-44ada9f-20261223-183746.xml |
| 09c76aa | 종료 콜백 직접 호출로 수정. 전체 1,242/1,242, 실패·미결·건너뜀 0 | core-09c76aa-20261223-183918.xml |

### 후속 확인

- CORE-09~11 · 2926e6e의 새 회차와 교체는 성공 후 시작 연출을 요청한다. 재도전은 결과 화면에서만 시작한다. 이어하기와 S05 파괴에서 첫 장비 연출이 나오지 않는지, 이탈 전후 입력과 타이머가 복원되는지 확인한다. 9afffcb에서 콤보 규칙이 빠진 응답을 캐시하지 않았다. 서버 교체 차단은 [재현 SQL](../features/data-save/verify-version.sql)로 별도 확인한다.
- CORE-13 · bbb5700에서 이전 회차의 저장 완료와 로그아웃 대기 중 재로그인을 분리했다. e7e2d72에서 주기 저장이 401로 갱신 대기 중 10초 만료 → 다음 저장 성공 → 이전 갱신 완료 순서로 RPC 총 2회였다. 실제 탭 이탈과 이미 전송된 요청의 서버 처리 순서는 미확인이다. ac6754e는 버프 시청 이력을 로그인별로 분리한다. 재로그인 복원은 저장 계약이 필요하다.
- 신규 9종 중 MU04·06·07, SE28·28_02·30·39는 화면 프리팹, SE29는 GameScene에 연결했다. SE40은 배치 근거가 없어 비워 뒀다. [음원표](audio-map.md)와 함께 최종 타격 중복과 축복 종료음의 재생 이벤트를 확인한다. 판매 시 보관함 강조·에테르·실루엣과 강화 결과 콤보 글자·오라는 전용 참조가 없다. 보관함 일괄 판매와 콤보 진입·파쇄에서 상시 표시와 구분해 확인한다.

- 2026-12-23 17:38 KST · `77a678b` · codex-integration · 원본 Editor와 병행한 EditMode 1,087건 통과. 실패·건너뜀·미결 0건. 배치 정상 종료. 로컬 보고서 `Logs/handoff-77a678b-173617.xml`. 최초 임포트에 따른 파일 변경은 제외했다.

### 이전 확인 기록

- #211에서 `22dd8e1`을 통합했다. 전체 EditMode 1,000개 통과. `GameScene`에서 시험 데이터로 상점·보관함·도감·결과·일시정지·최종 도전과 강화 성공 연출, 도중 닫기와 다시 열기를 확인했다. 당시 공통 카메라 연결이 없어 이후 통합분의 확대·흔들림은 미확인이다.
- #204에서 승인 그림 30종을 카탈로그에 연결했다. 두 해상도에서 임시 Canvas 표시와 시트 104칸, 반복·종료를 확인했다. UI25와 R17 슬롯 5곳을 연결했고 나머지 화면 필드와 씬 연결은 담당 세션에 요청했다. [게임필 작업표](../features/game-feel/tasks.md)에 남은 범위를 기록했다.
- #215에서 강화·콤보 음원 5개를 연결하고 임시 씬에서 결과별 선택과 출력 신호를 확인했다. 전체 EditMode 1,004개 통과. SE16은 씬 연결이 필요하다. [음원 연결표](audio-map.md)에 미연결 54개를 기록했다. 실제 서버와 플레이어 빌드는 이번 범위에서 제외했다.
