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

## 이어서 할 일 (16:45부터)

**원래 폴더와 열린 Unity Editor는 사용자가 쓴다.** 모든 세션은 읽기 명령도 보내지 않는다. 앞의 배정(15:45, 16:00, 16:20)은 끝났다. 화면 6종 배치와 게임필 통합(#211), 그림 30종 등록(#204), 음원 5개 연결(#215)이 `main`에 있다.

이번 목표는 **등록만 된 그림과 음원이 실제 화면에서 쓰이게 하는 코드**다.

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `codex-forge` | 1 | `feat/forge-art` | #204에 적힌 요청대로 `HammerView`, `EnhanceResultEffectView`, `BuffDestructionView`, `EvolutionEffectView`, `SellEffectView`에 `_gameFeelArt` 필드와 재생 코드를 넣는다 |
| | 2 | `feat/forge-audio` | 연결표의 타격·성공·파괴 보조음과 콤보 진입 겹침음, 콤보 종료음(SE11)을 재생할 필드와 코드. 겹치는 조건이 명세에 없으면 정하지 말고 필드만 두고 PR에 적는다 |
| `codex-flow` | 1 | `feat/flow-art` | `GameFeelView`, `FinalImpactView`, `ForgeStageView`의 `_gameFeelArt` 필드와 재생 코드. 집중선 FX20은 공통 화면에서 한 번만 재생한다 |
| | 2 | `feat/flow-audio` | 대장간 환경음 8개(반복 3개, 단발 5개), 성장음 SE27, 최고 기록음 SE25, 타이틀 버튼 소리의 재생 코드. 환경음은 음악과 소스를 나누고 화면을 떠나면 멈춘다. 음악 2~8단계 배치는 사용자 결정 전이라 바꾸지 않는다 |
| `codex-stage2` | 1 | `feat/content-art` | #206을 먼저 마무리한다. `ShopCardView`, `CodexView`, `CodexPresentationView`의 `_gameFeelArt` 필드와 재생 코드. 잠근 상점 칸은 뒤집지 않는다 |
| | 2 | `feat/content-audio` | 상점 7개, 보관함 5개, 일시정지·설정·확인·거절음의 재생 코드. 음악용 소스를 함께 쓰지 않고, 실패한 요청과 화면 복원에서는 소리를 내지 않는다 |
| `codex-visual` | 1 | `feat/audio-assign` | 위 세 세션의 소리 필드가 올라오는 대로 한 번에 할당하는 Editor 스크립트와 빠진 참조를 찾는 시험을 만든다(그림 할당 도구와 같은 방식). 판매가 아닌 골드 획득의 재화 HUD 소리도 맡는다. 스크립트는 실행하지 않는다 |
| | 2 | `docs/audio-map-3` | 연결표를 새 필드에 맞춰 고치고, 명세만으로 정할 수 없는 음원을 사용자 결정 목록으로 모은다 |
| `claude-stage2` | 1 | - | `main`과 `integration/next`를 맞추고, 그림 필드 PR 세 건이 준비되면 통합한다 |
| | 2 | `feat/scene-art` | 자기 워크트리의 배치 모드에서 그림 할당 도구를 실행하고, 씬에 있는 5개 화면과 `SellEffectView`의 SE16을 연결한다. 이번 할당에 한해 대상 프리팹을 저장해도 된다. 빠진 참조 시험과 전체 EditMode 시험을 돌린다. 소리 필드도 같은 방식으로 이어서 한다 |
| `codex-kpi` | 1 | `test/case-remaining` | `docs/qa/cases/`의 재화 36건, 보관함 37건 등 미확인 사례와 `server-check.md` §5 중에서 PGlite로 상태를 만들 수 있는 것을 확인한다. +99 정지, 최종 강화, +100 뒤 저장, 게임 오버 뒤 저장을 먼저 한다. 화면이 필요한 것은 미확인으로 둔다 |
| `claude-verify` | 1 | `test/server-recovery` | #212가 서버에 적용됐는지 확인하고, +0 파괴 뒤의 복구 기록을 실제 서버에서 다시 본다(#193의 결함). 앞으로 새로 적용되는 SQL도 이 세션이 확인한다 |
| `claude-analytics` | 1 | `test/analytics-wiring` | `progress.md`의 분석 미완료 20건 중 코드로 끝낼 수 있는 것을 마친다. 상점·보관함·도감 체류, 도움말, 게임 오류 기록이 `GameInstaller` 연결 뒤 한 번씩만 만들어지는지 시험한다. 새 수집 항목은 넣지 않는다 |

- 새 코드는 `origin/integration/next`에서 시작하고 그 브랜치를 기준으로 PR을 올린다. 서버 시험과 문서는 `main`에서 시작한다.
- 그림과 소리 필드가 비어 있어도 오류 없이 지금처럼 동작해야 한다. 연출 시간과 입력 잠금을 늘리지 않는다.
- 자기 폴더의 화면만 고친다. 프리팹과 씬 저장은 위에 적은 `claude-stage2`만 한다.
- 화면 재생 확인은 "Unity 확인 필요"로 남긴다. `integration/next`를 `main`에 합치는 일은 사용자가 Editor를 다시 허락한 뒤에 한다.
- 배치 모드는 `claude-stage2`가 먼저 쓴다. 다른 클로드 세션은 실행 중인 Unity와 남은 메모리를 확인하고 기다린다.

### 게임필 작업표 규칙

**모든 세션이 지킬 것**

- 기능별 `tasks.md`의 GF 링크는 참조용이다. 그곳에 GF 체크 항목을 다시 만들지 않는다. 충돌하면 `main`의 정리된 문장을 남기고, 브랜치에 적은 진행 기록과 "Unity 확인 필요"는 해당 GF 항목 아래로 옮긴다.
- 같은 동작을 기능별 작업과 GF에서 두 번 시험하지 않는다. 기존 시험을 GF·QA 번호에서 참조하고 빠진 경우만 더한다.

**GF마다 대표 한 세션만 완료를 기록한다.** 다른 세션은 자기 화면의 상태와 완료 알림을 넘긴다.

| 대표 | GF |
| --- | --- |
| `codex-flow` | 02, 03, 09, 11, 16, 17 |
| `codex-forge` | 04, 06, 07, 08, 13 |
| `codex-stage2` | 14 |
| `codex-visual` | 01, 05, 10, 12, 15 |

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

- 대장간 음악 2~8단계의 악기 배치와 남는 두 곡(MU03_03, MU03_04)의 쓰임. 연결표에는 파일 번호순 배치안이 있다.
- 게임필 명세 §7의 보류 항목. 타격음은 지금 0.08초라 망치 접촉(0.14초)보다 약 0.06초 먼저 난다. 정해질 때까지 바꾸지 않는다.
- 분석 기록 자동 삭제와 개발자 확인 도구의 서버 적용
- 게임 오버 빈도와 한 판 길이. 플레이 테스트 뒤에 정한다.
