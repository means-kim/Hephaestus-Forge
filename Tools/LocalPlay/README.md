# GameScene 격리 Play

Windows에서 [CaseCheck](../CaseCheck/README.md)의 Node 24와 임시 PGlite 0.6.4를 준비한다. 저장소 루트에서 검토한 커밋을 체크아웃하고 `node Tools/LocalPlay/prepare.cjs`를 실행한다. Git에 커밋한 HEAD의 Assets, Packages, ProjectSettings와 테스트 SQL만 새 임시 경로로 내보낸다. 기존 에디터와 워크트리는 바꾸지 않는다.

- `LOCAL_PLAY_OK`와 출력 경로를 확인한다. 이 검사는 모의 사용자 초기화, 새 게임, 규칙 546행과 이어하기 및 미등록 RPC 차단을 확인한다. Unity 실행 결과는 별도로 기록한다.
- 두 번째 슬롯과 가용 6GiB를 확인한 담당자만 출력 경로를 Unity 6000.3.22f1에서 연다. GameScene을 Play하고 Console에 `[LOCAL PLAY]` 메모리 표식이 있을 때만 시험 문자열 `case01`과 `LocalPlay01`을 입력한다. 다른 프로젝트에는 입력하지 않는다.
- 가입은 거절한다. 프로세스 표준 입출력만 사용하며 실제 Supabase 클라이언트와 전송 구현은 복사본에서 제거한다. 기존 CaseCheck의 auth.sql과 player.sql이 만드는 단일 모의 사용자로 게임 RPC를 실행한다. 분석도 메모리 안에만 남는다. Play 종료 시 DB가 사라진다.
- 실제 인증·RLS·통신·재실행 복구 근거로 쓰지 않는다. Editor와 패키지 관리자의 자체 통신은 게임 대역 범위 밖이다. 출력물은 Editor 전용이며 빌드와 배포에 쓰지 않는다.
- 같은 Play에서 GameScene을 다시 불러오면 실행 중인 메모리 DB를 재사용한다. 이전 씬의 대기 요청과 늦은 응답은 폐기한다. 정적 변수가 남으므로 브라우저 새로고침과 구분해 기록한다.

## CORE-12 격리 WebGL

저장소 루트의 PowerShell에서 통합된 커밋을 사용한다. 실제 인증, 배포와 브라우저 조작은 이 도구에 포함되지 않는다. 빌드 전에는 다음 검사만 실행한다.

```powershell
git fetch origin integration/next
node Tools/TaskCheck/check.cjs
node Tools/LocalPlay/web-build.test.cjs
$env:NODE_PATH = "$env:TEMP\hf-kpi-pglite-064\node_modules"
node Tools/CaseCheck/web-mock-test.cjs
node Tools/LocalPlay/web-prepare.cjs
# LOCAL_WEB_SOURCE가 출력한 경로를 지정한다.
$project = '<임시 프로젝트>'
node Tools/LocalPlay/web-build.cjs "$project"
```

- WEB_MOCK_OK는 소켓을 열지 않은 메모리 대역 검사다. 준비본은 커밋의 Assets·Packages·ProjectSettings를 내보내고 SupabaseApi만 127.0.0.1:18742와 모의 키로 치환한다. Editor 대역이나 SQL을 넣지 않는다. 제품 트리가 바뀌면 새로 준비한다.
- LOCAL_WEB_CHECK 뒤에 기능별 남은 비빌드 항목 수와 첫 ID가 나온다. 코드와 화면 등 다른 조건을 모두 확인한 항목만 작업표에 하위 줄 `  - **빌드 전용** 남은 플레이어 확인과 선행 근거`로 구분한다. 작업표를 통합한 뒤 다시 검사한다. 문구에 WebGL만 들어간 항목은 자동으로 제외하지 않는다. 플레이어 확인 전까지 해당 체크박스는 열어 둔다.

### 전제를 충족한 뒤에만 실행

기능 하나에 빌드 확인만 남았다는 근거를 검토하고 visual과 슬롯을 조율한다. 위 검사에서 ready인 기능의 폴더명을 쓴다.

```powershell
node Tools/LocalPlay/web-build.cjs "$project" --build "<기능폴더명>"
# LOCAL_WEB_BUILT 확인 후에만 실행한다.
node Tools/LocalPlay/web-serve.cjs "$project"
```

빌드 명령은 가용 6GiB와 Editor 수·경로·PID를 검사한다. Unity 6000.3.22f1에서 임시 프로젝트에만 Editor 진입점을 추가하고 GameScene을 LocalWeb으로 출력한다. 로컬 HTTP 허용은 이 빌드 동안만 적용한다. 기록은 임시 프로젝트의 local-build.log에 남는다. 실패한 프로젝트는 재사용하지 않는다.

서버는 http://127.0.0.1:18742/ 에서만 모의 인증과 RPC를 처리한다. 같은 출처 POST와 토큰 갱신 직후의 GET /auth/v1/user를 허용한다. 기본은 오류 주입 없음이다. 타이틀 이탈 저장 응답 유실을 재현할 때만 서버 프로세스에 HF_WEB_MOCK_RETRY_SUSPEND=1을 지정한다. 서버를 내리면 메모리 DB도 사라진다. 실제 계정·토큰·요청 원문을 남기지 않는다. [통신 점검](../../docs/qa/claude-webgl-data-review.md)과 [화면 점검](../../docs/qa/claude-webgl-review.md)의 실제 브라우저 및 itch.io 판정은 별도다.
