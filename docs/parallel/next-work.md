# 지금 할 일 (2026-12-23 오후)

규칙은 [CLAUDE.md](../../CLAUDE.md)와 세션별 지시문을 따른다. 여기에는 이번에 할 일과 달라지는 범위만 적고, 세션별 지시문과 다르면 이 문서를 따른다. 이전 상황은 `C:/Users/k_ms9/Documents/Hephaestus-Forge-Claude-Handoff-20261223.md`(이하 인수인계 문서)에 있다. 작업 조율은 원래 폴더의 클로드 세션이 맡는다.

## 모든 세션

- **원래 폴더(`C:/Users/k_ms9/Hephaestus Forge`)와 그곳에 열린 Unity Editor를 건드리지 않는다.** 사용자가 에셋과 사운드를 만들고 있다. 읽기 명령도 보내지 않는다. 사용자가 끝났다고 알릴 때까지 프리팹 제작과 화면 확인은 보류한다.
- `Assets/03_Sprite/`와 `Assets/05_Audio/`는 사용자만 추가하고 고친다.
- 막히면 이유를 PR에 적고 다음 순서로 넘어간다. 실행하지 않은 시험을 통과했다고 적지 않는다.

## 통합 브랜치 `integration/next`

`main`에 초안 PR 30개(#74~#112)를 번호순으로 합친 브랜치다. 충돌 없이 합쳐졌고 lint를 통과했다. Unity 컴파일과 EditMode 테스트는 `claude-stage2`가 확인한다.

- 아직 `main`에 없는 코드가 필요한 새 작업은 `origin/integration/next`에서 브랜치를 만들고, PR의 기준 브랜치도 `integration/next`로 한다. 필요 없으면 지금처럼 `main`에서 만든다.
- `integration/next`에는 `claude-stage2`만 푸시한다. 이 브랜치를 `main`에 통째로 합치지 않는다. 화면 확인을 통과한 원래 PR부터 하나씩 `main`에 합친다. 화면을 바꾸지 않는 PR은 `claude-stage2`가 컴파일과 테스트를 확인해 먼저 합친다.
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

## 이어서 할 일 (위 배정을 끝낸 세션부터)

| 세션 | 순서 | 브랜치 | 작업 |
| --- | --- | --- | --- |
| `claude-stage2` | 먼저 | - | 화면을 바꾸지 않는 PR 9개(#74, #79, #88, #90, #93, #102, #103, #106, #109)를 화면 확인 없이 `main`에 병합. 사용자가 허락했다. 9개만 최신 `main`에 합친 상태로 컴파일, 전체 EditMode 테스트, lint를 통과해야 한다. 그다음 `integration/next`를 갱신하고 원래 순서로 돌아간다 |
| `codex-visual` | 3 | `fix/visual-null-refs` | Unity 객체의 직렬화 참조에 `?.`, `??`를 쓴 곳과 테스트의 `SendMessage`를 `integration/next` 전체에서 찾는다. 담당 폴더는 고치고, 나머지는 담당 PR에 파일과 줄을 댓글로 적는다. #92와 #95의 시험이 이 두 가지로 실패했다 |
| | 4 | `test/visual-cases` | `docs/qa/cases/`의 유물, 시너지, 재화에서 미확인인 화면 규칙 중 EditMode로 확인할 수 있는 것의 테스트 |
| `codex-forge` | 3 | `feat/forge-buff-time` | BUF-18~20의 남은 클라이언트 코드(정지 사유별 시간 관리, B02 만료와 미리보기), BUF-37의 입자 재사용과 정리 |
| | 4 | `test/forge-cases` | 강화, 장비, 판매, 버프의 미확인 사례 중 EditMode로 확인할 수 있는 것의 테스트 |
| `codex-stage2` | 3 | `feat/codex-screen` | CDX-23~28·33의 남은 화면 코드: 페이지 이동, 공개 규칙, NEW 표시, 등록·완성 연출과 정리 |
| | 4 | `test/content-cases` | 상점, 보관함, 도감의 미확인 사례 중 EditMode로 확인할 수 있는 것의 테스트. STO-06의 슬롯 이동 요청 형식은 안을 PR에 적어 사용자 결정을 받는다 |
| `codex-kpi` | 3 | `test/verify-t01` | 유물, 시너지, 버프 롤백 시험에 T01 완료 이력이 빠져 판정표와 어긋나는 문제 수정(#123에 적은 것). 시험 파일만 고친다 |
| | 4 | `test/save-cases` | SAV-29, CDX-22: 저장 실패, 응답 유실, 백업 복구, 두 계정 접근을 PGlite로 실행해 `docs/qa/cases/data-save.md`에 기록 |
| `claude-verify` | 3 | `test/server-content` | `docs/qa/cases/`의 상점, 보관함, 도감 미확인 사례 중 실제 서버에서만 드러나는 것 |
| `claude-analytics` | 3 | `test/analytics-queue` | ANA-17~19: 30건 묶음과 1,000건 한도, 일부 실패 재전송, 전송 중 철회의 남은 검증 |

- 테스트 작업은 이미 통과한 사례를 다시 만들지 않는다. 결함이 나오면 자기 기능은 고치고, 다른 기능은 담당 PR에 알린다.

## 범위

- 화면 폴더: `codex-forge`는 `UI/Equipment/`, `UI/Enhance/`, `UI/Sell/`, `UI/Buff/`. `codex-flow`는 `UI/GameFlow/`(튜토리얼과 일시정지 제외). `codex-stage2`는 `UI/Shop/`, `UI/Storage/`, `UI/Codex/`와 `UI/GameFlow/`의 튜토리얼·일시정지. `codex-visual`은 `UI/Relic/`, `UI/RelicSynergy/`, `UI/Currency/`. `claude-analytics`는 `UI/Analytics/`.
- 기능 코드: `codex-stage2`는 `Shop/`, `Storage/`, `Codex/`, `Relic/`, `RelicSynergy/`, `GameFlow/`. `codex-forge`는 `Equipment/`, `Enhance/`, `Sell/`, `Buff/`. 다른 세션의 폴더를 고쳐야 하면 PR에 요청한다.
- `Core/`, `UI/Core/`, 씬, 입력 설정, Supabase 적용은 `claude-stage2`만 한다.
- 배치 모드는 CLAUDE.md의 조건(클로드 전체에서 한 번에 하나, 남은 메모리 4GB 이상)을 지킨다. 이번에는 `claude-stage2`를 먼저 쓰게 한다.
- `claude-verify`는 [verify-claude.md](verify-claude.md)의 허용 범위를 지킨다. 새 계정을 만들지 않는다. 서버 설정 변경과 부하 시험은 하지 않는다.
- 분석은 참여를 고른 사용자만 기록한다. 문서에 없는 수집 항목이 필요하면 사용자에게 묻는다.

## 사용자 결정을 기다리는 것

- 강화 타격음을 망치 접촉 시점(0.14초)에 맞출지. 지금은 0.08초라 약 0.06초 먼저 난다. 정해질 때까지 바꾸지 않는다.
- 첫 강화 0G를 실제 서버에서 확인할 새 테스트 계정
- 게임 오버 빈도와 한 판 길이. 플레이 테스트 뒤에 정한다.
