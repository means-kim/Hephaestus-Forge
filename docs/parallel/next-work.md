# 지금 할 일 (2026-12-23 오후)

규칙은 [CLAUDE.md](../../CLAUDE.md)와 세션별 지시문을 따른다. 여기에는 이번에 할 일과 달라지는 범위만 적고, 세션별 지시문과 다르면 이 문서를 따른다. 이전 상황은 `C:/Users/k_ms9/Documents/Hephaestus-Forge-Claude-Handoff-20261223.md`(이하 인수인계 문서)에 있다. 작업 조율은 원래 폴더의 클로드 세션이 맡는다.

## 모든 세션

- **원래 폴더(`C:/Users/k_ms9/Hephaestus Forge`)와 그곳에 열린 Unity Editor를 건드리지 않는다.** 사용자가 에셋과 사운드를 만들고 있다. 읽기 명령도 보내지 않는다. 사용자가 끝났다고 알릴 때까지 프리팹 제작과 화면 확인은 보류한다.
- `Assets/03_Sprite/`와 `Assets/05_Audio/`는 사용자만 추가하고 고친다.
- 막히면 이유를 PR에 적고 다음 순서로 넘어간다. 실행하지 않은 시험을 통과했다고 적지 않는다.

## 통합 브랜치 `integration/next`

`main`에 초안 PR 30개(#74~#112)를 번호순으로 합친 브랜치다. 충돌 없이 합쳐졌고 lint를 통과했다. Unity 컴파일과 EditMode 테스트는 `claude-stage2`가 확인한다.

- 아직 `main`에 없는 코드가 필요한 새 작업은 `origin/integration/next`에서 브랜치를 만들고, PR의 기준 브랜치도 `integration/next`로 한다. 필요 없으면 지금처럼 `main`에서 만든다.
- `integration/next`에는 `claude-stage2`만 푸시한다. 화면 확인을 통과하면 `codex-visual`이 이 브랜치를 `main`에 합친다. 화면을 바꾸지 않는 PR은 `claude-stage2`가 컴파일과 테스트를 확인해 먼저 합친다.
- 기존 PR의 버그는 그 PR의 브랜치에서 담당 세션이 고친다. `claude-stage2`가 통합 브랜치에 다시 합친다.
- `integration/next`가 기준인 PR은 `claude-stage2`가 배치 모드로 컴파일과 테스트를 확인한 뒤 통합 브랜치에 합칠 수 있다. `main` 병합은 화면 확인 뒤에 한다.

## 배정

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `claude-stage2` | 1 | - | #89, #93의 서버 적용과 롤백 시험. 인수인계 문서 1절을 따른다. #74는 다시 적용하지 않는다 |
| | 2 | `integration/next` | 배치 모드로 컴파일과 전체 EditMode 테스트. 실패는 담당 PR에 댓글로 적는다 |
| | 3 | `feat/core-wiring` | 공용 파일 연결. 결과 화면 복원(`RunEntryDto`, `TitleBinder`) → 저장·일시정지·튜토리얼 → 최종 홀드 → 상점·보관함·도감 순서. 기능별 Binder는 아래 코덱스 세션이 만들고, 여기서는 `Core/`, `GameInstaller`, `UI/Core/`만 고친다 |
| `claude-verify` | 1 | `test/server-logs` | 실제 서버에서 분석 기록 확인: 참여한 계정만 기록되는지, 재전송으로 행이 늘지 않는지, 강화·판매·상점 행동과 기록이 맞는지. 이미 서버에 있는 #74의 안내 이력 저장도 확인한다 |
| | 2 | `test/server-suspend` | #89, #93에 서버 적용 댓글이 달린 뒤 정상 중단 기록과 유물 이동 뒤 비용 갱신, 계정 권한, 동시 요청 확인 |
| `claude-analytics` | 1 | `feat/analytics-gap` | 참여를 철회한 동안의 시간이 재참여 뒤 누계에 섞이는 문제(인수인계 문서 3절): 관측할 수 없는 구간을 나누는 방법을 ADR에 정하고 반영한다. #101이 `main`에 합쳐진 뒤 시작한다 |
| | 2 | `feat/analytics-screens` | ANA-15의 튜토리얼, 일시정지, 엔딩, 결과 화면 기록. `integration/next`에서 시작한다. #101이 아직이면 이것부터 한다 |
| `codex-kpi` | 1 | - | Unity 파일이 없는 #110, #101을 다시 시험해 `main`에 병합. #89는 서버 적용 댓글과 md5를 확인한 뒤 병합 |
| | 2 | `test/shop-storage-cases` | SHP-22, STO-17: 원본 사례를 PGlite로 실행해 `docs/qa/cases/shop.md`, `storage.md`에 기록. 결함은 담당 세션에 PR로 알린다 |
| `codex-stage2` | 1 | `feat/storage-screen` | STO-10~13의 남은 화면 코드: 드래그 규칙, 교체 확인, 가득 찼을 때의 선택, 일괄 판매 연결 |
| | 2 | `feat/content-binders` | 상점, 보관함, 도감, 튜토리얼, 일시정지의 Binder. 각 `UI/<기능명>/`에 두고, `Initialize`가 받을 UseCase를 PR에 적는다 |
| `codex-flow` | 1 | `feat/flow-binders` | 결과, 엔딩, 최종 도전, 대장간 음악의 Binder. 인수인계 문서 3절의 "최종 강화와 엔딩 연결 순서"를 따른다. `TitleBinder`와 `Core/`는 `claude-stage2`가 맡는다 |
| | 2 | `feat/flow-ending-exit` | FLW-60의 PC와 WebGL 종료 처리, FLW-58의 배경·조명 중 남은 코드 |
| `codex-forge` | 1 | `feat/forge-buff-seen` | BUF-35·36: 획득 연출의 시청 기록과 반복 연출 건너뛰기. 서버나 `Core/` 변경은 PR에 요청한다 |
| | 2 | `feat/forge-enhance-info` | ENH-25의 남은 화면 코드와, `integration/next` 시험에서 나온 담당 PR의 실패 수정 |
| `codex-visual` | 1 | `docs/needed-assets` | 사용자가 만들 **에셋 목록**: 기획서, 코드의 카탈로그와 PR이 요구하는 그림·소리를 저장소의 파일과 대조해 `docs/parallel/needed-assets.md`에 정리. 이름, 크기나 길이, 쓰이는 곳, 우선순위를 적고 이미 있는 것은 뺀다 |
| | 2 | `docs/prefab-plan` | 상점, 보관함, 도감, 결과, 일시정지, 최종 도전의 프리팹 제작 준비서: 오브젝트 구조, 연결할 참조, 쓸 스프라이트, 확인할 동작. 보류가 풀리면 바로 만들 수 있게 한다 |

## Unity 확인 시작 (15:05부터)

사용자가 Editor 보류를 풀었다. 이 절이 아래의 보류 문구보다 먼저다.

- `codex-visual`은 아스트라 6.3 높음의 새 세션이 맡고, [절차서](unity-check-codex.md)의 "이번 확인"을 가장 먼저 한다. 이 세션만 원래 폴더와 열린 Editor를 쓴다. 다른 세션은 계속 건드리지 않는다.
- `claude-stage2`는 확인이 끝날 때까지 `integration/next`에 수정만 합치고, 새 기능 PR은 기다리게 한다. `main` 병합 뒤 씬 연결을 맡는다.
- 다른 세션은 하던 일을 계속한다. 자기 PR에 확인 결과가 달리면 그 수정부터 한다.
- 유물·시너지·재화의 게임필(`feat/game-feel-relic`)은 Unity 확인이 끝난 뒤 `codex-visual`이 이어서 한다.

## 이어서 할 일 (14:40부터)

앞의 배정은 `claude-stage2`의 공용 연결을 빼고 모두 끝났다. 화면 없는 PR 9개도 `main`에 합쳤다.

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `claude-stage2` | 1 | - | `integration/next` 기준 새 PR(#129, #131~#137)을 합쳐 시험하고, #133의 공용 연결 요청을 반영 |
| | 수시 | - | 아래에서 나오는 마이그레이션 적용. `fix/save-recovery`를 가장 먼저 한다. `feat/log-retention`과 `feat/dev-tools`는 사용자 허락 전에는 적용하지 않는다 |
| `claude-verify` | 1 | `test/server-first` | 새 테스트 계정 `CoreTestD` 하나를 게임의 가입 절차로 만들어 첫 강화 0G, 일반 성공, 잔액 유지, 두 번째 강화부터의 비용, 재전송을 확인. 사용자가 허락했다. 이 계정 하나만 만든다 |
| | 2 | `test/server-recovery` | 저장 복구와 상점 NEW의 서버 적용 댓글이 달린 뒤 실제 서버 확인. 저장을 일부러 손상시키는 시험은 하지 않는다 |
| `claude-analytics` | 1 | `feat/shop-seen` | 상점을 확인하면 NEW가 재접속 뒤에도 꺼져 있게 한다. 도감 읽음처럼 `update_play_state`의 변경분으로 보내고 서버의 `_shop_mark_seen`을 부른다. 회차와 상품 버전이 맞을 때만 끈다. 이 작업 동안 `Shop/`의 해당 코드를 고칠 수 있다 |
| `codex-kpi` | 1 | `fix/save-recovery` | **최우선.** CORE-14: 현재 저장을 먼저 검증하고, 손상됐으면 정상 백업을 덮어쓰지 않고 같은 계정·회차의 유효한 백업으로만 복구해 알린다. 유효한 백업이 없으면 바꾸지 않고 중단한다. #138의 재현 3건이 통과해야 한다 |
| | 2 | `feat/save-reset` | CORE-14의 `reset_game_data` 서버 함수: 본인 계정만, 확인값이 있을 때만 초기화하고 이전 세션과 백업을 무효로 한다 |
| | 3 | `feat/log-retention` | ANA-31: 보관 기간이 지난 분석 원본의 자동 삭제. SQL과 PGlite 시험까지만 하고 적용은 사용자 허락 뒤에 한다 |
| `codex-stage2` | 1 | `feat/save-screens` | CORE-14의 클라이언트: 복구 안내, 백업이 없을 때의 안내, 경고와 3초 홀드 뒤 초기화. 새 폴더 `DataSave/`와 `UI/DataSave/`에 만들고 공용 연결은 PR에 요청한다. 응답 형식은 `codex-kpi`의 PR과 맞춘다 |
| `codex-forge` | 1 | `fix/destruction-time` | 파괴·축복 연출을 공통 타격 1초 뒤 2초로 줄여 합계 3초로 맞춘다(#133의 요청) |
| | 2 | `feat/dev-tools` | SAV-27: 개발자 확인 도구. 서버가 개발자 계정인지 확인하고 일반 계정은 모두 거절한다. 조작한 회차는 `is_test`로 표시한다. 화면은 Editor와 개발 빌드에만 넣는다. 새 폴더 `DevTools/`, `UI/DevTools/`를 쓰고, 적용은 사용자 허락 뒤에 한다 |
| `codex-flow` | 1 | `docs/webgl-check` | CORE-12의 빌드 전 점검: 코드 제거(IL2CPP)로 빠질 수 있는 DTO, 브라우저의 소리 자동 재생 제한, 탭 전환과 종료, 스레드·소켓 사용, 매 프레임 메모리 할당. 결과를 `docs/qa/webgl-check.md`에 적고 담당 폴더의 문제는 고친다. 빌드는 하지 않는다 |
| `codex-visual` | 1 | `feat/prefab-scripts` | [프리팹 제작 준비서](prefab-plan.md)의 여섯 화면을 만드는 Editor 실행용 스크립트. `Assets/` 밖의 `Tools/Prefab/`에 두고 보류가 풀리면 `unity command script eval --file`로 실행한다. 지금은 실행하지 않는다 |
| | 2 | `docs/audio-map` | 저장소에 올라온 음원을 어느 카탈로그의 어느 필드에 연결할지 표로 정리 |

- 서버 함수를 새로 만들거나 바꾸면 롤백 시험 SQL을 같이 올리고, `search_path = ''`와 실행 권한 회수를 확인한다.
- `codex-kpi`는 이번에 한해 저장·불러오기 서버 함수를 바꿀 수 있다. 확정된 거래, 영구 기록, 저장 버전을 되돌리지 않는다.

## 게임필 (15:00부터)

사용자가 게임필 기준을 새로 정했다(#149). 화면 연출을 만지는 세션은 [적용 명세](../features/game-feel/spec-fixed.md)와 [ADR-014](../features/game-feel/adr.md), 자기 기능 문서의 "게임필 연동" 절을 먼저 읽는다. 기존 연출과 다르면 적용 명세를 따른다. 지금 하던 배정을 마친 뒤 시작한다.

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `codex-flow` | 1 | `feat/game-feel-core` | **다른 세션이 기다리므로 가장 먼저.** GF-02·03의 공통 코드: 회차·요청별 중복 제거, 대표 연출 선택, 확대·섬광·흔들림 한 번, 취소와 복원. 새 폴더 `GameFeel/`, `UI/GameFeel/`. 다른 세션이 부를 이름과 입력값을 PR 설명 맨 위에 적는다 |
| | 2 | `feat/game-feel-flow` | GF-09, GF-11의 대장간 배경, GF-16 |
| `codex-forge` | 1 | `feat/game-feel-combo` | GF-07의 클라이언트: 콤보 표시 구간 7행과 이전 버전 회차의 조회. 서버 데이터는 `codex-kpi`가 만든다 |
| | 2 | `feat/game-feel-hit` | GF-06·08의 강화·버프 부분, GF-11의 장비 부분, GF-13의 판매 부분 |
| `codex-visual` | 1 | `docs/game-feel-audit` | GF-01: 기존 카탈로그와 재생 코드를 원문 §00과 대조. [에셋 목록](needed-assets.md)에 신규 그림 46종과 게임필에 필요한 소리를 P0 → P1 → P2 순으로 추가하고, "새로 그려야 할 필수 그림은 없다"는 문장을 고친다. 이미 올라온 것은 뺀다. 프리팹 스크립트(#147)에 필요한 자리도 확인한다 |
| | 2 | `feat/game-feel-relic` | GF-08·12의 유물·시너지 부분, GF-13의 재화 부분 |
| `codex-stage2` | 1 | `feat/game-feel-content` | GF-13의 보관함 부분, GF-14의 상점·도감 |
| `codex-kpi` | 1 | `feat/combo-tiers` | GF-07의 서버: 새 밸런스 버전의 콤보 표시 구간 7행. 기존 버전과 확률·비용·콤보 계산은 바꾸지 않는다. 진행 중인 회차는 이전 버전을 그대로 읽는지 PGlite로 확인한다. 이미 적용된 SQL은 고치지 않는다 |
| `claude-stage2` | 수시 | - | `feat/combo-tiers`의 서버 적용, `GameFeelUseCase`의 공용 연결, 통합 시험 |
| `claude-verify` | 이어서 | `test/server-combo` | `feat/combo-tiers` 적용 뒤 이전 버전 회차와 새 회차의 조회 확인 |
| `claude-analytics` | - | - | 배정 없음. 게임필 때문에 새로 수집할 항목은 없다 |

- 공통 코드가 나오기 전에는 자기 화면 안에서 끝나는 부분부터 한다. 확대, 섬광, 화면 흔들림을 각자 따로 만들지 않는다.
- **새 그림은 사용자가 만들고 있고, 승인한 뒤에만 연결한다.** 지금은 참조가 비어 있어도 오류 없이 넘어가는 코드까지만 만든다. 임시 그림을 새로 만들지 않는다.
- 시간 상한을 지킨다: 일반 파괴와 새 검 공개 1.5초, 최종 방어 2.5초, 최종 파괴 3초. 연출 때문에 입력 잠금을 늘리지 않는다.
- 명세 §7의 보류 항목은 정하거나 바꾸지 않는다: 타격음 시점(현행 0.08초), 엔딩 클릭 진행과 독백 순서, FX29 규격, 보상 규모별 금액 경계.
- Unity에서 재생해야 하는 GF-04·05·10·15·17과 QA01~15는 보류가 풀린 뒤에 한다. 확인하기 전에는 GF 항목에 체크하지 않는다.

## 범위

- 새 폴더 `GameFeel/`과 `UI/GameFeel/`은 `codex-flow`만 고친다.
- 화면 폴더: `codex-forge`는 `UI/Equipment/`, `UI/Enhance/`, `UI/Sell/`, `UI/Buff/`. `codex-flow`는 `UI/GameFlow/`(튜토리얼과 일시정지 제외). `codex-stage2`는 `UI/Shop/`, `UI/Storage/`, `UI/Codex/`와 `UI/GameFlow/`의 튜토리얼·일시정지. `codex-visual`은 `UI/Relic/`, `UI/RelicSynergy/`, `UI/Currency/`. `claude-analytics`는 `UI/Analytics/`.
- 기능 코드: `codex-stage2`는 `Shop/`, `Storage/`, `Codex/`, `Relic/`, `RelicSynergy/`, `GameFlow/`. `codex-forge`는 `Equipment/`, `Enhance/`, `Sell/`, `Buff/`. 다른 세션의 폴더를 고쳐야 하면 PR에 요청한다.
- `Core/`, `UI/Core/`, 씬, 입력 설정, Supabase 적용은 `claude-stage2`만 한다.
- 배치 모드는 CLAUDE.md의 조건(클로드 전체에서 한 번에 하나, 남은 메모리 4GB 이상)을 지킨다. 이번에는 `claude-stage2`를 먼저 쓰게 한다.
- `claude-verify`는 [verify-claude.md](verify-claude.md)의 허용 범위를 지킨다. 허락받은 `CoreTestD` 외에는 새 계정을 만들지 않는다. 서버 설정 변경과 부하 시험은 하지 않는다.
- 분석은 참여를 고른 사용자만 기록한다. 문서에 없는 수집 항목이 필요하면 사용자에게 묻는다.

## 사용자 결정을 기다리는 것

- 게임필 명세 §7의 보류 항목. 타격음은 지금 0.08초라 망치 접촉(0.14초)보다 약 0.06초 먼저 난다. 정해질 때까지 바꾸지 않는다.
- 분석 기록 자동 삭제와 개발자 확인 도구의 서버 적용
- 게임 오버 빈도와 한 판 길이. 플레이 테스트 뒤에 정한다.
