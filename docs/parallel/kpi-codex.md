# 분석 집계 작업 지시: 코덱스 (codex-kpi)

> 2026-12-23 인계 담당은 `codex-kpi`다. 이 문서의 과거 단계·브랜치·세션 배정과 Editor 지시는 종료됐다. 현재 작업은 [9개 워크트리 배정표](next-work.md)와 [Unity 운영 절차](unity-check-codex.md)를 따른다. 아래는 기존 기능 범위와 검증 절차 참고용이다. 클로드 워크트리를 사용하지 않는다.

규칙은 [CLAUDE.md](../../CLAUDE.md)를 따른다. [분석 작업표](../features/analytics/tasks.md)의 ANA-21~27을 맡는다. 지표의 뜻과 공식은 [QA-01](../qa/metrics.md)과 [분석 확정본](../features/analytics/spec-fixed.md)이 기준이다.

## 작업 순서

| 순서 | 작업 |
| --- | --- |
| 1 | ANA-21: 표본 분리(개발자 조작 회차, 중복 전송, 부분 관측 제외) |
| 2 | ANA-22·23: 플레이 시간, 구간별 도달률과 최초 도달 시간 |
| 3 | ANA-24·25: 파괴 복구, 최초 엔딩, 이탈 |
| 4 | ANA-26·27: 확률 대조와 보조 지표 |

위 1~4는 끝났다. 이어서 원본 문서의 QA 사례를 서버 함수와 대조한다.

| 순서 | 브랜치 | 작업 |
| --- | --- | --- |
| 5 | `test/case-enhance` | [ENH-31](../features/enhance/tasks.md), [CUR-15](../features/currency/tasks.md) |
| 6 | `test/case-equipment` | [EQ-16](../features/equipment/tasks.md), [SEL-18](../features/sell/tasks.md) |
| 7 | `test/case-relic` | [REL-19](../features/relic/tasks.md), [SYN-19](../features/relic-synergy/tasks.md) |
| 8 | `test/case-buff` | [BUF-39](../features/buff/tasks.md) |
| 9 | `test/balance-sim` | 모의 플레이로 구간별 버프 지급 빈도와 복구 속도(BUF-38), 회차 시간과 엔딩까지의 도전 횟수(FLW-61), 도감 완성 회차(CDX-35)를 추정 |

- 기능마다 `docs/qa/cases/<기능명>.md`에 사례 ID, 기대값, 실제값, 판정(통과·실패·미확인)을 적는다. 확정본이 원본과 다르면 확정본을 기대값으로 쓰고 차이를 적는다. 화면이나 실제 서버가 필요한 사례는 미확인으로 둔다.
- 시험은 PGlite에 마이그레이션을 적용해 공개 RPC와 내부 함수로 실행한다. 스크립트는 `Tools/CaseCheck/`에 두고, 기능마다 나눠 한 번 실행이 1분 안에 끝나게 한다. 각 기능 폴더의 기존 `verify*.sql`이 확인한 사례는 다시 만들지 않고 근거로 적는다.
- 확률은 정해진 추첨값으로 경계를 확인한다. 모의 플레이는 시행 수와 신뢰 구간, 가정한 플레이 방식을 적고 실제 플레이 결과처럼 쓰지 않는다.
- 상점·보관함·도감의 사례(SHP-22, STO-17, CDX-36)는 `codex-stage2`가 맡는다.
- 문제를 찾으면 고치지 않는다. 재현 방법과 함께 PR의 "수정 요청"에 담당 세션별로 적는다.

## 방법

- 집계는 읽기 전용 `select` 파일로 `docs/qa/sql/`에 만든다. 마이그레이션이나 DB 함수는 만들지 않는다.
- 테이블 구조는 `supabase/migrations/`에서 읽는다. 실제 Supabase에는 접속하지 않는다.
- PC 안의 시험용 Postgres(PGlite 등)에 마이그레이션과 가짜 데이터를 넣어 검증한다. 받은 패키지는 저장소 밖 임시 폴더에 두고 커밋하지 않는다. 시험 스크립트는 `Tools/KpiCheck/`에 두고 한 번 실행이 1분 안에 끝나게 한다.
- 작업표에 적힌 수기 계산 예시(전체 평균 15분, 복구 성공률 2/3, 기대 횟수 0.8 등)를 모두 시험에 넣는다. 기대값은 SQL과 따로 손으로 계산해 적는다.
- 분모가 0인 경우와 관측할 수 없는 구간은 0이 아니라 구분해서 표시한다.
- 서버 기록(ANA-06~13)은 아직 없다. 필요한 필드가 현재 테이블이나 문서에 없으면 임의로 정하지 말고 PR의 "기록에 필요한 필드"에 적는다. 문서끼리 다르면 사용자에게 묻는다.
- 가짜 데이터로 얻은 값을 실제 플레이 결과처럼 적지 않는다. 실제 데이터로 확인할 부분이 남은 항목은 체크하지 않고 끝낸 범위를 적는다.

## 범위

- 수정할 수 있는 곳은 `docs/qa/sql/`, `docs/qa/cases/`, `Tools/KpiCheck/`, `Tools/CaseCheck/`, 분석 작업표의 ANA-21~27 항목뿐이다. 다른 기능의 작업표는 고치지 않고, 체크해도 되는 항목과 근거를 PR에 적는다. 나머지 분석 문서와 코드는 `claude-analytics`가 맡는다.
- Unity는 쓰지 않는다. 순서마다 PR을 올리고, 시험을 통과하면 `main`에 합친다.
