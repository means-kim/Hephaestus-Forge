# Unity 확인과 프리팹 제작: 코덱스 (codex-visual)

> **상태: 보류 (2026-12-23부터).** 사용자가 원래 폴더의 `main`에서 그림과 사운드 에셋을 만들고 있다. 사용자가 끝났다고 알리기 전에는 Editor와 원래 폴더를 건드리지 않는다. 읽기 명령도 보내지 않는다.

코덱스가 올린 "Unity 확인 필요" PR을 원래 폴더(`C:/Users/k_ms9/Hephaestus Forge`)에 이미 열려 있는 Editor에서 한 건씩 확인한다. 필요한 프리팹도 이때 만든다.

## 지킬 것

- Editor를 새로 띄우지 않는다. `unity test`는 새 Editor를 띄우므로 쓰지 않는다. 배치 모드도 쓰지 않는다.
- 시작하기 전에 사용자의 허락을 받는다. 원래 폴더에 커밋하지 않은 변경이나 푸시하지 않은 커밋이 있으면 시작하지 않고 알린다. stash나 되돌리기로 치우지 않는다.
- `GameScene`을 저장하지 않는다. 화면은 저장하지 않는 임시 씬에서 확인한다. Unity가 자동으로 바꾼 `ProjectSettings/`와 `Assets/Settings/`는 커밋하지 않는다.
- 끝나면 원래 폴더를 최신 `main`으로 되돌리고 `GameScene`을 연 뒤, 사용자에게 에셋 작업을 해도 된다고 알린다.

## Editor 조작

```sh
unity command --project-path "C:/Users/k_ms9/Hephaestus Forge" <명령> --json --no-banner
```

자주 쓰는 명령은 `editor status`, `asset refresh`, `script recompile_status`, `script eval --file <파일>`, `test run --mode editor`, `console get --level error`, `editor.playmode start`, `editor.playmode stop`이다.

- 뒤에 있는 Editor는 갱신이 느려 명령이 멈춘 것처럼 보인다. 확인하는 동안 `editor set_auto_tick --enabled true`를 쓰고 끝나면 `false`로 되돌린다.
- 씬이 열린 채 브랜치를 바꾸면 "씬이 바깥에서 바뀌었다"는 창이 떠서 모든 명령이 멈춘다. 저장하지 않은 변경이 없는지 확인하고 빈 씬을 연 다음 브랜치를 바꾼다.

## 한 건을 확인하는 순서

1. 빈 씬을 열고 PR 브랜치를 분리된 HEAD로 받아 최신 `main`과 합친다.
2. `asset refresh`를 하고 `recompile_status`의 `id`가 바뀐 뒤 `completed`인지 본다. `id`가 그대로면 이전 DLL로 테스트한 결과일 수 있다. 컴파일에 실패하면 테스트 결과를 쓰지 않는다.
3. 전체 EditMode 테스트와 lint를 실행한다.
4. 화면이 있으면 프리팹을 만들고 필요한 참조를 연결한다. 씬에서 받을 참조는 비워 두고 PR에 적는다.
5. 플레이 모드에서 1920×1080과 1440×1080으로 재생한다. 글자 잘림과 겹침, 입력 잠금과 해제, 비활성화 뒤 복원을 본다. 캡처는 저장소 밖에 둔다.
6. `tasks.md`에 확인한 범위와 남은 범위를 적는다. PR에 결과, 씬에 연결할 것, 확인하지 못한 것을 댓글로 남긴다.
7. 통과하면 병합 커밋까지 PR 브랜치에 올려 합치고 브랜치를 정리한다. 작은 오류는 고치고 PR에 적는다. 다른 기능의 동작을 바꿔야 하면 합치지 않고 담당 세션에 요청한다.

DB 적용이 필요한 PR은 `claude-stage2`가 적용했다고 남긴 댓글을 확인한 뒤에 합친다.
