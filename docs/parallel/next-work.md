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

## 이어서 할 일 (15:45부터)

**원래 폴더와 열린 Unity Editor는 다시 보류다.** 사용자가 에셋을 만들고 있다. 통합 브랜치의 화면 확인과 `main` 병합(#166), 새 프리팹 6종, 음원 13개 연결은 끝났다. 앞의 배정도 모두 끝났다.

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `claude-stage2` | 1 | `feat/scene-content` | `integration/next`에 최신 `main`을 합친 뒤, 새 프리팹 6종(상점, 보관함, 도감, 결과, 일시정지, 최종 도전)을 `GameScene`에 배치하고 연결한다. 자기 워크트리의 배치 모드로만 한다. 비어 있는 참조를 찾는 시험을 넣는다 |
| | 2 | - | 고쳐진 #164와 아래 PR을 통합하고 시험. #152, #158은 사용자 허락 전에는 적용하지 않는다 |
| `claude-verify` | 1 | `test/server-storage-move` | `move_storage_slot`의 실제 서버 확인: 이동, 교환, 거절, 재전송, 동시 요청, 다른 계정 |
| | 2 | `test/server-analytics` | 1은 끝났다(#176). 서버가 남기는 분석 기록(ANA-04, ANA-06~13)이 실제 거래와 맞는지 확인한다. 테스트 계정으로 강화·판매·보관·구매·포기를 하고 확정 응답의 금액, 확률, 결과와 기록을 대조한다. 재전송해도 기록이 늘지 않는지, 거절한 계정은 0건인지, 다른 계정이 읽거나 위조할 수 없는지도 본다. 순서 9에서 이미 확인한 것은 다시 하지 않고 빈 부분만 채운다 |
| | 3 | `test/server-remaining` | `server-check.md` §5의 미확인 가운데 지금 확인할 수 있게 된 것을 다시 한다. +99처럼 자연스럽게 만들 수 없는 상태는 미확인으로 둔다 |
| `claude-analytics` | 1 | `feat/analytics-content` | ANA-15의 남은 부분: 상점, 보관함, 도감의 체류와 미구매 종료. 참여한 사용자만, 문서에 있는 항목만 기록한다 |
| | 2 | `fix/analytics-webgl` | 1은 끝났다(#178). 분석 요청과 응답의 DTO가 WebGL 빌드에서 필드를 잃지 않는지 점검하고 고친다. #177과 같은 문제다. `Analytics/`와 `UI/Analytics/`만 고친다 |
| | 3 | `feat/analytics-network` | ANA-16~19의 남은 부분: 통신 기록의 재시도·시간 초과·충돌 구분, 대기열 30건·1,000건 경계, 일부 실패와 응답 유실 뒤 재전송, 전송 중 철회와 계정 전환. 이미 있는 시험은 다시 만들지 않는다 |
| | 4 | `docs/playtest-guide` | ANA-28 준비: 외부 1차 테스트의 안내문, 진행 순서, 설문과 결과 기록 양식을 `docs/qa/`에 쓴다. QA-01·QA-02 문서의 기준을 따르고, 문서에 없는 수집 항목은 넣지 않는다. 테스트를 실제로 시작하거나 외부에 알리지 않는다 |
| `codex-kpi` | 1 | - | 서버 적용과 확인이 끝난 #162를 다시 시험해 `main`에 병합. #138은 손상 3건이 고쳐진 지금의 결과로 갱신하고, 강화 사례 시험의 기존 실패 3건도 해결 |
| | 2 | `docs/task-audit` | 모든 `tasks.md`를 실제 코드, 시험, 서버 확인 기록과 대조한다. 확인까지 끝난 항목만 체크하고, 나머지는 남은 확인을 한 줄로 적는다. 끝나면 기능별 완료 수와 남은 이유를 `docs/parallel/progress.md`에 정리 |
| `codex-stage2` | 1 | `fix/webgl-requests` | WebGL 빌드에서 필드가 사라질 수 있는 익명 요청 두 곳(`EndingProgressRepository.SaveAsync`, `GameFlowRepository.ConfirmResultAsync`)을 보존되는 DTO로 바꾼다. 같은 방식이 다른 Repository에도 있는지 찾는다 |
| | 2 | `test/session-guard` | 이전 회차, 로그아웃, 계정 전환 뒤 늦게 온 응답이 상점·보관함·도감·유물 상태를 덮지 않는지 시험하고 고친다 |
| | 3 | `feat/content-events` | 1과 2는 끝났다(#177, #181). 도감에서 카드를 고른 것과 도움말을 다시 연 것을 알리는 이벤트를 만든다. #178에서 `claude-analytics`가 요청한 것이고, 기록 연결은 그 세션이 한다. 이벤트 이름과 인자를 PR에 적는다 |
| | 4 | `fix/content-teardown` | 상점, 보관함, 도감, 튜토리얼, 일시정지 화면을 연출 도중에 닫거나 씬을 끝내도 파괴된 참조에 접근하지 않고, 입력 잠금과 색·크기·위치가 원래대로 돌아오는지 시험하고 고친다. 다시 열 때 이벤트가 두 번 연결되지 않는지도 본다 |
| | 5 | `test/content-chain` | CDX-29의 상점 쪽 순서: 구매 → 유물 → 시너지 → 도감 → 상점 복귀. 연출이 겹치거나 빠지지 않고, 중간에 건너뛰거나 닫아도 상점으로 돌아오는지 화면 코드 수준에서 시험한다. 한 판 전체의 거래 순서는 `codex-flow`의 `test/full-run`이 맡으니 겹치지 않게 한다 |
| `codex-forge` | 1 | `feat/game-feel-hit` | #164의 판매 시험 실패 수정 |
| | 2 | `fix/effect-teardown` | 플레이를 끝낼 때 `EnhanceResultEffectView`가 파괴된 참조에 접근하는 오류(#94 댓글) 수정. 담당 폴더의 다른 화면도 종료 순서와 관계없이 정리되는지 확인 |
| `codex-flow` | 1 | `test/full-run` | 가짜 서버로 한 판 전체를 잇는 시험: 시작 → 강화 → 판매 → 구매 → +99 → 최종 도전 → 엔딩 → 결과 → 재도전. 게임 오버, 포기, 중간 이탈 뒤 복귀도 포함. 찾은 문제는 담당 세션에 알린다 |
| | 2 | `fix/flow-teardown` | `UI/GameFlow/`와 `UI/GameFeel/`의 종료·재진입 정리, 재생 중 메모리 할당 줄이기 |
| `codex-visual` | 1 | `feat/game-feel-relic` | #159의 남은 코드. Editor 없이 끝낼 수 있는 부분까지 |
| | 2 | `docs/audio-map-2` | 그 뒤 `main`에 올라온 음원(환경음, 음악 레이어, 결과음 등)의 연결 위치를 연결표에 추가하고, 에셋 목록에서 완성된 것을 뺀다. 실제 연결은 보류가 풀린 뒤에 한다 |

- 새 코드는 `origin/integration/next`에서 시작하고 그 브랜치를 기준으로 PR을 올린다. 서버 시험과 문서는 `main`에서 시작한다.
- `integration/next`의 새 내용은 화면 확인 뒤에 `main`에 합친다.

### 게임필 작업표 정리 적용 (16:00부터)

사용자가 게임필 작업의 중복을 정리했다(#188). 기능별 `tasks.md`에 있던 GF 확인 항목 13개가 빠졌고, 연출 확인은 [게임필 작업표](../features/game-feel/tasks.md)의 GF-01~17과 QA01~15에서 한 번만 한다. 이미 만든 코드를 버리는 것이 아니다.

**모든 세션이 지킬 것**

- 기능별 `tasks.md`의 GF 링크는 참조용이다. 그곳에 GF 체크 항목을 다시 만들지 않는다. 충돌하면 `main`의 정리된 문장을 남기고, 브랜치에 적은 진행 기록과 "Unity 확인 필요"는 해당 GF 항목 아래로 옮긴다.
- 같은 동작을 기능별 작업과 GF에서 두 번 시험하지 않는다. 기존 시험을 GF·QA 번호에서 참조하고 빠진 경우만 더한다.
- `claude-stage2`가 `main`을 `integration/next`에 합친 뒤, 각자 열린 브랜치에 `origin/integration/next`를 합친다. `git merge-base --is-ancestor 8abe676 origin/integration/next`로 확인한다. 아직이면 아래 작업부터 하고 끝내기 전에 합친다.

**GF마다 대표 한 세션만 완료를 기록한다.** 다른 세션은 자기 화면의 상태와 완료 알림을 넘긴다.

| 대표 | GF |
| --- | --- |
| `codex-flow` | 02, 03, 09, 11, 16, 17 |
| `codex-forge` | 04, 06, 07, 08, 13 |
| `codex-stage2` | 14 |
| `codex-visual` | 01, 05, 10, 12, 15 |

**바뀐 연결 책임과 이번 작업**

| 세션 | 작업 |
| --- | --- |
| `claude-stage2` | 하던 씬 작업을 안전한 지점에서 커밋하고, 최신 `main`을 `integration/next`에 먼저 합쳐 푸시한다. 그 뒤 씬 배치를 마치고 열린 PR을 통합한다. #164 → #182 순서를 지킨다 |
| `codex-forge` | ① #164와 #182의 `enhance/tasks.md` 충돌을 위 규칙대로 푼다. 지금 그대로 합치면 지운 GF 항목 2개가 되살아난다 ② 최종 성공은 FLW-54·55에 한 번만 전달하고(ENH-26), 초심 공개가 끝나면 결과 화면이 아니라 FLW-55에 상세 확인을 요청하는지(EQ-12) 대조하고 고친다 ③ 실제 파괴는 특별 축복까지 총 3초, 새 검 공개는 한 번인지(GF-08) 시험한다 |
| `codex-flow` | ① GF-02: 타격 알림마다 ID를 새로 만드니, 같은 응답을 재전송해도 알림이 한 번만 오는지 호출 지점부터 확인하고 고친다 ② FLW-55: 초심 7초가 끝난 뒤 상세 화면을 한 번만 열고 FLW-39로 잇는다 ③ GF-09의 첫 1초 뒤 파괴는 GF-08, 성공은 GF-16으로 넘기고, 도감 완성은 직접 재생하지 않고 CDX-29에 맡긴다 |
| `codex-stage2` | 순서 3~5를 이어서 한다. 순서 5의 `test/content-chain`은 범위를 바꾼다: 구매 뒤, 초심 상세 확인 뒤, 파괴·축복 뒤의 **통합 도감 연출은 CDX-29 한 곳에서 한 번만** 재생하고, 끝나면 호출한 화면에 알린다. 상점이나 엔딩에서 따로 재생하는 코드가 있으면 없앤다. 이어서 #180에서 요청한 결함(로그아웃 뒤 같은 회차의 크레딧을 복원하면 결과로 넘어가지 못함)을 고친다 |
| `codex-visual` | ① #159의 GF-12 중복 정리 완료. 파괴와 재탄생은 GF-08에서만 합성한다 ② **연결 승인된 30종(FX15~20, SS05~20, UI25~32)**을 명세와 대조한다. 통과한 그림만 `feat/game-feel-art`에서 일괄 할당 도구와 누락 검사로 준비한다. 나머지 16종(FX21~30, MK01~06)은 제작 전으로 분류하고 연결 대상에서 뺀다. Editor 허락 전에는 실행·할당·재생하지 않는다 |
| `codex-kpi` | 하던 작업표 대조를 새 기준(전체 392개)으로 마친다. GF와 QA는 재생 확인 전까지 완료로 세지 않는다 |
| `claude-verify` | 배정은 그대로다. 콤보 구간의 서버 조회(GF-07)는 이미 확인했으니 다시 하지 않는다 |
| `claude-analytics` | `feat/analytics-errors`: ANA-16에 남은 `game_error`(처리하지 못한 예외)를 LOG-01 문서의 필드만으로 기록한다. 로그인 ID, 토큰, 요청 본문이 들어가지 않게 시험한다 |

### 게임필에서 계속 지킬 것

- 공통 코드가 나오기 전에는 자기 화면 안에서 끝나는 부분부터 한다. 확대, 섬광, 화면 흔들림을 각자 따로 만들지 않는다.
- **사용자가 FX15~20, SS05~20, UI25~32 총 30종의 연결을 승인했다.** 나머지 16종(FX21~30, MK01~06)은 이번 배정에서 제작 전으로 취급한다. MK01~06 파일은 `6d722f2`에 등록됐지만 연결 승인은 없다. 미승인 자리와 누락 참조는 비어 있어도 안전하게 처리한다. 임시 그림을 만들거나 그림·`.meta`·`.anim` 원본을 고치지 않는다. Editor 사용 보류는 그대로다.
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
