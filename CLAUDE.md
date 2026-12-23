# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 프로젝트 개요

- Unity **6000.3.22f1** 2D 게임 프로젝트 "Hephaestus Forge". 렌더링은 URP 2D(`Assets/Settings/Renderer2D.asset`)를 쓴다.
- 입력은 **새 Input System만** 켜져 있다(`activeInputHandler: 1`). `UnityEngine.Input` 같은 옛 입력 API는 쓰지 말고 `Assets/Settings/InputSystem_Actions.inputactions`를 쓴다.
- 메인 씬은 `Assets/00_Scenes/GameScene.unity`이다.

## 작업 순서

기능마다 `docs/features/<기능명>/` 폴더를 만들고, 문서를 그 안에 둔다.

1. 같은 폴더의 `spec-original.md`와 `spec-fixed.md`를 읽고 `adr.md`를 만든다.
2. `tasks.md`를 만든다.
3. 그다음에 코드 구현을 시작한다.
4. `tasks.md`의 작업을 하나 끝낼 때마다 그 항목에 체크 표시(`- [x]`)를 한다.
5. 커밋과 푸시는 기능별로 나눠서 한다. 서로 다른 기능의 변경을 한 커밋에 섞지 않는다.
6. 플레이어 빌드(WebGL 등)는 기능 하나가 완료됐을 때만 한다. `docs/features/<기능명>/tasks.md`에서 빌드가 필요한 확인 항목만 남은 상태를 완료로 본다. 그 전에는 작업(예: CORE-02)을 끝내거나 코드를 고칠 때마다 빌드하지 않고, lint, Unity 컴파일, 에디터 플레이 모드로 확인한다.

## 병렬 작업 규칙 (클로드·코덱스)

클로드와 코덱스는 각자 다른 git worktree와 브랜치에서 작업한다. 공통 기반(CORE-01~08)이 `main`에 합쳐진 뒤에 병렬 작업을 시작한다.

| 단계 | 클로드 | 코덱스 |
| --- | --- | --- |
| 1. 기반 | CORE-01~08 | - |
| 2. 첫 병렬 | 재화 → 장비 → ENH-01~04 | 유물 → 유물 시너지 |
| 3. 연결 | 버프 기반 → 강화 확률과 비용 | 상점 |
| 4. 핵심 거래 | 판매 → 강화 RPC | 도감 → 보관함 |
| 5. 통합 | 게임 진행, CORE-09~12 | 테스트, 버그 수정 |

- 단계가 끝나면 양쪽 브랜치를 `main`에 합치고, 최신 `main`에서 다음 단계를 시작한다. 2단계의 유물 작업 중 장비 테이블이 필요한 것은 EQ-01~03이 `main`에 합쳐진 뒤에 한다.
- 자기가 맡은 기능의 코드 폴더(`<기능명>/`, `UI/<기능명>/`)와 `docs/features/<기능명>/`만 수정한다.
- 화면·프리팹은 세 번째 워크트리(`codex-visual`)의 코덱스가 단계와 별개로 맡는다. 범위는 `docs/parallel/visual-codex.md`에 적힌 작업이고, 그 작업의 UI 폴더와 프리팹은 다른 에이전트가 수정하지 않는다.
  - 프리팹까지만 만든다. `GameScene` 배치와 `GameInstaller` 연결은 PR 설명에 적어 클로드에게 요청한다.
- 클로드 세션은 워크트리마다 맡는 일이 다르다. 이 규칙에서 공용 파일 수정과 Supabase 적용을 맡는 "클로드"는 `claude-stage2`만 뜻한다. 다른 클로드 세션은 코덱스처럼 PR 설명에 적어 요청한다.
  - `claude-verify`: 실제 서버 검증. 문제를 찾아 기록만 하고 고치지 않는다. 범위는 `docs/parallel/verify-claude.md`에 있다. 가짜 응답을 쓰는 Unity 테스트와 버그 수정은 `codex-stage2`가 맡는다.
  - `claude-analytics`: 분석 참여 동의와 이벤트 전송. 범위는 `docs/parallel/analytics-claude.md`에 있다.
- 분석 집계 SQL과 게임 행동의 서버 기록(ANA-06~13)은 `codex-kpi`의 코덱스가 맡는다. 범위는 `docs/parallel/kpi-codex.md`와 `docs/parallel/next-work.md`에 있다.
- 세션마다 지금 할 일은 `docs/parallel/next-work.md`에 있다. 세션별 지시문과 다르면 이 문서를 따른다.
- 코덱스 세션은 Unity Editor를 새로 띄우지 않는다(배치 모드 포함). 코드와 lint까지 끝내고 초안 PR에 "Unity 확인 필요"와 확인할 내용을 적는다. Unity 파일을 바꾸지 않은 PR은 Unity 확인 없이 합친다.
  - Unity 확인과 프리팹 제작은 `codex-visual`이 맡는다. 원래 폴더에 이미 열려 있는 Editor를 이 세션만 쓰고, 코덱스 PR을 한 건씩 확인해 통과한 것만 합친다. 절차는 `docs/parallel/unity-check-codex.md`에 있다.
  - 원래 폴더는 사용자가 에셋을 만들어 `main`에 올리는 곳이기도 하다. 시작하기 전에 사용자의 허락을 받고, 그 문서에 보류라고 적혀 있으면 시작하지 않는다.
- 클로드 세션은 자기 워크트리에서 Unity 배치 모드를 쓸 수 있다. 창이 뜨는 Editor는 새로 열지 않는다. 배치 모드는 **모든 클로드 세션을 합쳐 한 번에 하나만** 돌린다.
  - 띄우기 직전에 실행 중인 `Unity.exe`의 명령줄을 보고, `-projectPath`가 `orca/workspaces` 아래인 것이 있으면 끝날 때까지 기다린다. 다른 세션의 Unity를 강제로 끄지 않는다.
  - 남은 메모리가 4GB보다 적을 때도 기다린다. 확인이 끝나면 바로 닫는다.
- 다음 공용 파일은 클로드만 수정한다. 코덱스는 필요한 변경을 PR 설명에 적는다.
  - `CLAUDE.md`, `AGENTS.md`, `GameScene.unity`, `GameInstaller`, `Assets/01_Script/Core/`, `Assets/01_Script/UI/Core/`
  - `Assets/Settings/`(입력 설정 포함), `Packages/`, `ProjectSettings/`, NuGet 설정, `.asmdef`
- DB는 브랜치를 나눠도 하나를 함께 쓴다. 둘 다 마이그레이션 SQL을 `supabase/migrations/`에 파일로 남기고, Supabase 적용은 클로드만 한다.
- 다른 기능의 함수는 직접 고치지 않는다. 그 기능의 ADR에 적힌 이름과 입출력대로 호출하고, 바꿔야 하면 담당 에이전트에게 요청한다.
- 에이전트끼리 PR을 리뷰하지 않는다. 담당 에이전트가 lint, Unity 컴파일, EditMode 테스트를 확인한 뒤 상대의 리뷰를 기다리지 않고 `main`에 합친다.
- PR이 `main`에 합쳐지면 그 브랜치를 원격과 로컬에서 지운다. 사용자에게 다시 묻지 않아도 된다.
  - 지우기 전에 PR 상태가 `MERGED`인지, 커밋하지 않은 변경과 푸시하지 않은 커밋이 없는지 확인한다. 하나라도 있으면 지우지 않고 사용자에게 알린다.
  - 로컬 브랜치는 `git branch -d`로만 지운다. 거절되면 `-D`로 강제하지 않는다.
  - `main`과 다른 에이전트가 작업 중인 브랜치는 지우지 않는다.
- 새 worktree에서는 첫 커밋 전에 `dotnet tool restore`와 `dotnet husky install`을 실행한다.

## 코드 작성 규칙

- 코드는 간결하게 작성한다.
- `&&`나 `||`는 한 조건식에 최대 1번만 쓴다.
- 설명이 필요한 부분에는 한국어 주석을 단다.
- 스크립트 1개는 기능 1개만 맡는다.
- 코드는 **UI, UseCase, Manager, Domain, Repository** 5계층으로 나눠 작성한다.
  - 참조 방향은 UI → UseCase → Manager → Domain 한쪽으로만 간다. 거꾸로 참조하지 않는다.
  - Repository는 데이터를 저장하고 불러오는 저장소이다. Supabase 호출은 Repository에서만 한다.
  - Repository는 Manager만 호출한다. UI, UseCase, Domain은 Repository를 직접 부르지 않는다.
- **UI만 MonoBehaviour**로 만든다. UseCase, Manager, Domain, Repository, DTO는 일반 C# 클래스로 만든다.
- 객체 생성과 연결은 씬마다 설치용 스크립트(Installer) 하나가 맡는다. 이 스크립트가 씬 시작 시 Repository → Manager → UseCase 순서로 객체를 만들고, 필요한 객체를 생성자로 넘긴다. 싱글톤은 쓰지 않는다.
  - Installer는 씬에 붙여야 하므로 MonoBehaviour로 만든다. "UI만 MonoBehaviour" 규칙의 유일한 예외다.
- 비동기 처리는 **UniTask**를 쓴다. 코루틴이나 `Task`는 쓰지 않는다.
- DTO는 서버 데이터 모양 그대로 받는 클래스이다. 별도 스크립트 파일로 만들어 `4.Domain/`에 두고, 클래스 이름 끝에 `Dto`를 붙인다.
- 클래스 이름 끝에는 계층 이름을 붙인다(`XxxUseCase`, `XxxManager`, `XxxRepository`). 파일 이름은 클래스 이름과 같게 한다.

## 서버 연동 (Supabase)

- 서버 연동이 필요하면 Unity와 Supabase를 직접 연결하는 2티어 구조로 만든다.
- 인증(회원가입, 로그인)은 반드시 구현한다.
- 유저 데이터(강화, 장비, 재화, 유물 등)는 Supabase 서버와 연동해 저장하고 불러온다.
- 기획 데이터(유물, 업그레이드 비용, 시너지 정보 등)는 Supabase 서버에 두고, DTO로 받아 온다.
  - 기획 데이터는 게임 시작 시 한 번만 받아 메모리에 두고 쓴다. 게임 도중에는 다시 받지 않는다.
- 유저 데이터를 언제 저장할지는 기능마다 기획 스펙(`spec-*.md`)에서 정한다. 스펙을 따른다.
- Supabase 연결은 NuGet으로 받은 Supabase C# 라이브러리를 쓴다.
- Supabase 테이블은 Supabase MCP로 만든다.

### 보안

클라이언트가 DB에 직접 접근하는 2티어 구조라서, 보안은 Supabase 쪽에서 지킨다.

- 모든 테이블에 RLS(행 단위 접근 권한)를 켠다. 유저 데이터 테이블은 로그인한 유저가 자기 행만 읽고 쓰게 한다. 기획 데이터 테이블은 읽기만 허용한다.
- Supabase URL과 공개 키는 `Assets/01_Script/Core/5.Repository/SupabaseApi.cs`에서만 관리한다. 다른 파일에 직접 적지 않고, `.env`로 빼지 않는다.
- 클라이언트에는 publishable key(`sb_publishable_...`)만 넣는다. secret key와 service_role key는 절대 넣지 않는다.
- 재화 사용, 강화처럼 값이 바뀌는 작업은 클라이언트가 값을 직접 덮어쓰지 않는다. Supabase RPC(Postgres 함수)를 호출하고, 서버가 비용과 조건을 확인한 뒤 처리한다.

## 폴더 구조

`Assets/` 아래 폴더는 번호를 붙여 종류별로 나눈다. `00_Scenes`, `01_Script`, `02_Prefab`, `03_Sprite`, `04_Animation`, `05_Audio`, `06_Font`, `07_Data`가 있다.

- 게임 C# 코드는 반드시 `Assets/01_Script/` 아래에 둔다. 코드 스타일 검사는 이 폴더만 본다.
- `Assets/01_Script/` 아래는 기능별 폴더로 나누고, 각 기능 폴더 안을 다시 계층별 폴더로 나눈다.
- UI 스크립트는 기능 폴더에 넣지 않는다. 대신 `Assets/01_Script/UI/<기능명>/`에 따로 모은다.
- DTO는 `4.Domain/`에 둔다.

  ```
  Assets/01_Script/
    UI/<기능명>/        ← UI 스크립트 (MonoBehaviour)
    <기능명>/
      2.UseCase/
      3.Manager/
      4.Domain/         ← Domain 클래스와 DTO
      5.Repository/
  ```
- 게임 코드는 `Assets/01_Script/HephaestusForge.asmdef` 하나로 컴파일된다. 다른 패키지를 쓰려면 이 파일의 `references`에 추가해야 한다. NuGet DLL은 추가하지 않아도 된다.
- 테스트는 `Assets/01_Script/Tests/EditMode/`에 두고, Unity Test Runner의 EditMode에서 실행한다.
- Unity 안에서 에셋을 추가하거나 옮기면 `.meta` 파일도 같이 커밋한다. 루트의 `*.sln`, `*.csproj`는 Unity가 만드는 파일이라 Git에서 제외된다. 예외는 `Tools/Lint/Lint.csproj` 하나다.

## 코드 스타일 검사 (lint)

규칙은 루트의 `.editorconfig`에 있고, `[Assets/01_Script/**.cs]`에만 적용된다.

- 들여쓰기는 공백 4칸이다. 여는 중괄호는 항상 새 줄에 둔다(Allman).
- 인터페이스가 아닌 멤버에는 접근 제한자(`private` 등)를 반드시 적는다. 검사 ID는 IDE0040이다.
- private 필드는 `_camelCase`, private `const`와 private `static readonly`는 `PascalCase`로 짓는다. 검사 ID는 IDE1006이다.
- 빈 줄에 공백이 남아 있으면 WHITESPACE 오류가 난다.

검사와 자동 수정 명령은 저장소 루트에서 실행한다.

```sh
# 검사만 (pre-commit 훅과 같은 명령)
dotnet format Tools/Lint/Lint.csproj --verify-no-changes --severity warn --include Assets/01_Script/

# 자동 수정
dotnet format Tools/Lint/Lint.csproj --severity warn --include Assets/01_Script/
```

`Tools/Lint/Lint.csproj`는 검사 전용 프로젝트다. Unity 참조 없이 `netstandard2.1`로 `Assets/01_Script/**/*.cs`만 묶는다. 그래서 스타일과 이름 규칙만 확인하고, 코드가 실제로 컴파일되는지는 확인하지 않는다. 컴파일 오류는 Unity Editor 콘솔에서 확인한다.

## Git 훅 (Husky.Net)

훅 스크립트는 `.husky/`에 있다. `core.hooksPath`는 `.husky`이다.

- **pre-commit**: 위 lint 검사를 돌린다. 스테이징 여부와 관계없이 `Assets/01_Script/` 전체를 검사한다. 하나라도 실패하면 커밋이 막힌다.
- **commit-msg**: 커밋 메시지를 검사한다.
  - 첫 줄은 `type(scope)?: 설명` 형식이어야 한다. 쓸 수 있는 type은 `asset build chore ci design docs feat fix hotfix perf refactor revert style test`이다.
  - 빈 줄 다음에 **본문이 한 줄 이상** 있어야 한다.
  - 통과하면 훅이 제목 앞에 type별 이모지(예: `feat` → ✨)를 자동으로 붙인다. 커밋 메시지에 이모지를 직접 쓰지 않는다.
  - merge나 revert 중에는 검사를 건너뛴다.
- `.husky/_/`(`husky.sh`)는 `dotnet husky install`이 만드는 폴더라 Git에서 제외된다. 훅들이 이 파일을 불러오므로, 지우면 모든 커밋이 실패한다. 처음 받은 뒤 다음 명령을 실행한다.

```sh
dotnet tool restore
dotnet husky install
```

- 급할 때 `HUSKY=0`을 설정하면 훅을 건너뛸 수 있다. 사용자가 요청한 경우에만 쓴다.
