# GameScene 격리 Play

Windows에서 [CaseCheck](../CaseCheck/README.md)의 Node 24와 임시 PGlite 0.6.4를 준비한다. 저장소 루트에서 검토한 커밋을 체크아웃하고 `node Tools/LocalPlay/prepare.cjs`를 실행한다. Git에 커밋한 HEAD의 Assets, Packages, ProjectSettings와 테스트 SQL만 새 임시 경로로 내보낸다. 기존 에디터와 워크트리는 바꾸지 않는다.

- `LOCAL_PLAY_OK`와 출력 경로를 확인한다. 이 검사는 모의 사용자 초기화, 새 게임, 규칙 546행과 이어하기 및 미등록 RPC 차단을 확인한다. Unity 실행 결과는 별도로 기록한다.
- 두 번째 슬롯과 가용 6GiB를 확인한 담당자만 출력 경로를 Unity 6000.3.22f1에서 연다. GameScene을 Play하고 Console에 `[LOCAL PLAY]` 메모리 표식이 있을 때만 시험 문자열 `case01`과 `LocalPlay01`을 입력한다. 다른 프로젝트에는 입력하지 않는다.
- 가입은 거절한다. 프로세스 표준 입출력만 사용하며 실제 Supabase 클라이언트와 전송 구현은 복사본에서 제거한다. 기존 CaseCheck의 auth.sql과 player.sql이 만드는 단일 모의 사용자로 게임 RPC를 실행한다. 분석도 메모리 안에만 남는다. Play 종료 시 DB가 사라진다.
- 실제 인증·RLS·통신·재실행 복구 근거로 쓰지 않는다. Editor와 패키지 관리자의 자체 통신은 게임 대역 범위 밖이다. 출력물은 Editor 전용이며 빌드와 배포에 쓰지 않는다.
- 같은 Play에서 GameScene을 다시 불러오면 실행 중인 메모리 DB를 재사용한다. 이전 씬의 대기 요청과 늦은 응답은 폐기한다. 정적 변수가 남으므로 브라우저 새로고침과 구분해 기록한다.

## 브라우저 전용 준비

기능 하나에 빌드 확인만 남았다는 근거가 있어야 플레이어를 빌드한다. 그 전에는 소스 분리와 서버 단위 검사까지만 한다.

1. 통합된 커밋에서 `node Tools/LocalPlay/web-prepare.cjs`를 실행한다. 출력된 임시 프로젝트는 Assets, Packages, ProjectSettings만 포함하며 SupabaseApi의 주소와 공개 키만 모의 값으로 교체한다. Editor용 Offline.cs.txt, 사례 주입 코드와 SQL은 넣지 않는다.
2. 조건을 충족하고 visual이 슬롯을 반환하면 가용 메모리 6GiB 이상과 Editor 수를 확인한다. 격리 프로젝트의 GameScene을 WebGL로 빌드해 그 루트의 LocalWeb에 출력한다. 이 출력은 공개하지 않는다.
3. KPI 담당의 Tools/CaseCheck/web-mock.cjs와 PGlite가 준비된 상태에서 저장소 루트에서 `node Tools/LocalPlay/web-serve.cjs "<임시 프로젝트>"`를 실행한다. 주소는 `http://127.0.0.1:18742/`로 고정한다. 모의 인증과 RPC는 같은 출처의 POST만 허용한다. 대역이 없으면 중지한다.
4. 외부 요청이 차단된 브라우저에서 모의 계정만 사용한다. 요청 원문·인증 정보는 기록하지 않는다. [통신 점검](../../docs/qa/claude-webgl-data-review.md)과 [화면 점검](../../docs/qa/claude-webgl-review.md)을 따른다. 서버를 종료하면 DB가 사라진다.
