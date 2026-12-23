# 2단계 작업 지시: 코덱스 (유물 → 유물 시너지)

> 2026-12-23 인계 담당은 `codex-stage2`다. 이 문서의 과거 단계·브랜치·세션 배정과 Editor 지시는 종료됐다. 현재 작업은 [9개 워크트리 배정표](next-work.md)와 [Unity 운영 절차](unity-check-codex.md)를 따른다. 아래는 기존 기능 범위와 검증 절차 참고용이다. 클로드 워크트리를 사용하지 않는다.

규칙은 [CLAUDE.md](../../CLAUDE.md)를 따른다. 이 문서는 2단계에만 필요한 내용을 적는다. 클로드는 같은 시간에 재화, 장비, 강화 선행 작업을 만든다.

## 작업 순서

기능마다 최신 `main`에서 브랜치를 만들고 PR을 따로 올린다. 에이전트 리뷰 없이, lint·Unity 컴파일·EditMode 테스트를 확인한 뒤 `main`에 합친다.

| 순서 | 브랜치 | 작업 |
| --- | --- | --- |
| 1 | `feat/relic` | [유물](../features/relic/tasks.md) REL-01~12, REL-14~15 |
| 2 | `feat/relic-synergy` | [유물 시너지](../features/relic-synergy/tasks.md) SYN-01~14와 유물 REL-13 |

- 다음은 EQ-01~03이 `main`에 합쳐진 뒤에 한다: R19의 장비별 사용 이력(REL-02, REL-09, REL-10, REL-12의 해당 부분), SB04의 귀속 장비(SYN-02, SYN-05, SYN-10의 해당 부분).
- 화면 에셋이 필요한 REL-16과 SYN-15, 도감·분석 작업표로 옮긴 연동은 이번에 하지 않는다.
- 강화 RPC와 상점이 아직 없다. 유물과 시너지 함수에 입력을 직접 넣어 확인한다. `move_relic` 응답의 강화 미리보기도 `_enhance_preview`가 생긴 뒤 연결한다.
- 할 수 없는 부분이 있는 항목은 체크하지 않고, 끝낸 범위와 남은 범위를 그 아래에 적는다. 항목 아래의 ‘조건’도 같은 기준으로 확인한다.

## 수정할 수 있는 곳

- `Assets/01_Script/Relic/`, `Assets/01_Script/RelicSynergy/`, `Assets/01_Script/UI/Relic/`, `Assets/01_Script/UI/RelicSynergy/`
- `docs/features/relic/`, `docs/features/relic-synergy/`
- `supabase/migrations/`의 새 파일. 이미 있는 마이그레이션은 고치지 않는다.
- `Assets/01_Script/Tests/EditMode/`의 새 테스트 파일. `.asmdef`는 고치지 않는다.

그 밖의 변경(`GameInstaller` 연결, 씬, asmdef 등)은 PR 설명의 "클로드에게 요청"에 적는다.

## 서버 함수 만들기

`20261222080000_run_request.sql` 맨 위 주석이 기준이다.

1. 처리 함수 `_handle_move_relic(p_player_id, p_run_id, p_payload)`가 `game_saves`를 고치고 `result`와 `state_changes`를 돌려준다. `save_version`은 건드리지 않는다.
2. 공개 함수 `move_relic`은 `_run_request('move_relic', true, ...)`만 부른다.
3. 거절은 `errcode = 'P0001'`과 API-01 §8의 공개 코드로 던진다.
4. 새 함수는 모두 `search_path = ''`로 만들고 실행 권한을 회수한다. 공개 함수만 `authenticated`에 다시 준다.
5. 유물과 시너지 규칙은 밸런스 버전 `0.1.0`에 추가한다.

파일 이름은 `YYYYMMDDHHMMSS_<설명>.sql`이고, 이미 있는 파일보다 늦은 시각을 쓴다.

## Supabase 적용 요청

코덱스는 Supabase에 직접 적용하거나 SQL을 실행하지 않는다.

1. 마이그레이션 파일과 시험 SQL을 준비한다. 시험 SQL은 `do` 블록 끝에서 `raise exception`으로 결과를 내보내 모두 롤백되게 한다. `drop`과 `delete`는 쓰지 않는다.
2. PR을 초안으로 올리고 설명에 시험 SQL과 기대 결과를 적는다.
3. 클로드가 적용하고 결과를 알려 준다. 고칠 때는 적용된 파일을 바꾸지 말고 새 파일을 추가한다.

## 클라이언트 만들기

- 서버 호출은 `GameRequestManager.SendAsync(rpc 이름, payload)`를 쓴다. 이미 지난 응답이면 null이 온다. 요청 ID와 재시도는 그 안에서 처리한다.
- ADR과 REL-14의 `RelicRepository`는 만들지 않는다. Core의 `GameRpcRepository`가 모든 게임 RPC를 대신 호출하므로 `RelicManager`가 `GameRequestManager`를 부른다. 유물 ADR도 이에 맞게 고친다.
- `GameRequestManager`는 아직 `GameInstaller`에 연결돼 있지 않다. 클로드가 `feat/currency`에서 연결한다. 그 전에는 생성자로 받는 코드만 만든다.
- 입력을 받기 전에 `RequestStatusManager.IsInputLocked`를 확인한다.
- 기획 데이터는 `MasterDataManager.Rules`의 `Get<T>`와 `GetAll`로 읽고 따로 복사해 두지 않는다.
- 서버 응답 DTO에는 `[Preserve]`와 `[JsonPropertyName]`을 붙인다(`ProfileDto.cs` 참고).

## Unity Editor

이 워크트리를 별도 Unity 프로젝트로 연다. Unity MCP를 쓸 때는 먼저 연결된 프로젝트 경로가 이 폴더인지 확인한다. 클로드가 쓰는 Editor에 연결돼 있으면 조작하지 않는다. Unity가 자동으로 바꾼 `Assets/Settings/`와 `ProjectSettings/`는 커밋하지 않는다.

## 끝나는 조건

- 위 작업의 결과를 `tasks.md`에 적고 PR 두 개가 `main`에 합쳐진다.
- lint, Unity 컴파일, EditMode 테스트를 통과한다. 실행하지 못한 검사는 PR에 그대로 적는다. WebGL 빌드는 하지 않는다.
