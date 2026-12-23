# 분석 참여·전송 작업 지시: 클로드 (claude-analytics)

> 2026-12-23 인계 담당은 `codex-analytics`다. 이 문서의 과거 단계·브랜치·세션 배정과 Editor 지시는 종료됐다. 현재 작업은 [9개 워크트리 배정표](next-work.md)와 [Unity 운영 절차](unity-check-codex.md)를 따른다. 아래는 기존 기능 범위와 검증 절차 참고용이다. 클로드 워크트리를 사용하지 않는다.

규칙은 [CLAUDE.md](../../CLAUDE.md)를 따른다. [분석 작업표](../features/analytics/tasks.md) 중 다른 기능의 함수를 고치지 않고 만들 수 있는 부분을 맡는다.

## 작업 순서

| 순서 | 브랜치 | 작업 |
| --- | --- | --- |
| 1 | `feat/analytics-consent` | ANA-01·02: 참여 안내, 상세 보기, 참여·거절·철회의 서버 저장 |
| 2 | `feat/analytics-queue` | ANA-14·17·18과 ANA-05의 클라이언트 이벤트 부분: 메모리 대기열, 30건 묶음 `submit_events`, 항목별 응답과 재전송 |
| 3 | `feat/analytics-withdraw` | ANA-19: 철회, 계정 전환, 재참여 |

- **이번에 하지 않는 것:** 강화·판매·재화 등의 서버 기록(ANA-06~13), 화면별 이벤트 연결(ANA-15·16), 집계와 보고(ANA-21~30), 자동 삭제(ANA-31).
- 참여를 확인하기 전, 거절했을 때, 철회한 뒤에는 이벤트를 만들지도 보내지도 않는다. 참여 여부가 게임 결과와 저장에 영향을 주지 않아야 한다.
- 이벤트에 로그인 ID, 인증 식별자, 비밀번호, 토큰을 넣지 않는다. 서버는 허용한 종류와 필드만 받고, 클라이언트가 서버 판정을 등록하지 못하게 한다.
- 문서에 없는 형식(참여 변경 요청 등)은 정한 뒤 분석 ADR에 적는다. 수집 항목이나 보관 기간처럼 기획 결정이 필요한 것은 사용자에게 묻는다.
- 할 수 없는 부분이 있는 항목은 체크하지 않고, 끝낸 범위와 남은 범위를 그 아래에 적는다.

## 수정할 수 있는 곳

- `Assets/01_Script/Analytics/`, `Assets/01_Script/UI/Analytics/`, `Assets/02_Prefab/Analytics/`
- `docs/features/analytics/`
- `supabase/migrations/`의 새 파일과 `Assets/01_Script/Tests/EditMode/`의 새 테스트 파일

그 밖의 변경(`GameInstaller` 연결, 씬 배치, 타이틀의 설정 버튼, `Core/` 수정)은 PR 설명의 "claude-stage2에게 요청"에 적는다.

## Supabase 적용 요청

직접 적용하거나 데이터를 바꾸지 않는다. Supabase MCP는 현재 구조를 보는 데만 쓴다.

1. 마이그레이션과 롤백 시험 SQL(`do` 블록 끝에서 `raise exception`)을 준비해 초안 PR을 올린다. `drop`과 `delete`는 쓰지 않는다.
2. `claude-stage2`가 적용하고 결과를 댓글로 남기면 병합한다. 적용된 파일은 고치지 않고 새 파일을 추가한다.
3. 새 함수는 `search_path = ''`로 만들고 실행 권한을 회수한다. 공개 함수만 `authenticated`에 다시 준다.

## 확인

- lint, Unity 컴파일, EditMode 테스트를 통과한 뒤 `main`에 합친다. 실행하지 못한 검사는 PR에 그대로 적는다. WebGL 빌드는 하지 않는다.
- Unity는 이 워크트리 경로로만 띄운다. 남은 메모리가 4GB보다 적으면 기다리고, 확인이 끝나면 닫는다. 다른 폴더의 Editor는 조작하지 않는다.
