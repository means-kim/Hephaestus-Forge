# QA-01 집계

관리자용 읽기 전용 쿼리다. `sample.sql`의 공통 WITH 절 뒤에 번호 파일 하나를 붙인다. 아래 명령은 완성된 SELECT만 출력하며 DB에 연결하지 않는다.

```powershell
node Tools/KpiCheck/check.cjs --sql 21-samples.sql
```

로컬 시험은 저장소 루트에서 다음과 같이 실행한다. 패키지는 처음 한 번만 설치한다. 매 실행마다 메모리 PGlite에 최소 인증 모형, 저장소 마이그레이션, 가짜 데이터를 순서대로 넣고 수기 기대값과 대조한다. 실제 인증, 전송, 원본 데이터의 완전성은 검증하지 않는다.

```powershell
$dir = Join-Path $env:TEMP 'hf-kpi-pglite-064'
npm.cmd install --prefix $dir --ignore-scripts --no-audit --no-fund @electric-sql/pglite@0.6.4
$env:NODE_PATH = Join-Path $dir 'node_modules'
node Tools/KpiCheck/check.cjs
```

## 21 표본

- 7종 선택 로그가 한 건이라도 있는 회차만 분류한다. 회차 또는 한 이벤트라도 is_test면 회차 전체가 developer다. 필수 저장만 있는 회차와 현재 동의 상태는 과거 분석의 근거로 쓰지 않는다.
- 서버 run_start, 종료된 회차의 서버 run_end, 저장된 재개 횟수에 비해 부족한 재개 기록은 partial이다. 회차·소유자 불일치, 잘못된 시간, 중복 경계, 테이블 간 UUID 충돌은 invalid로 격리한다. 회차 없는 로그는 unlinked에서 건수만 센다.
- observed는 확인 가능한 누락이 없는 표본이다. 진행 중도 포함한다. 중단·비정상 중단 사건은 회차의 종료 사유와 독립이다. 중간 철회·재참여, 로그 장애, 보관 만료로 사라진 구간은 현 구조에서 모두 검출할 수 없다.
- 최초는 보존된 분석 ID별 비개발 참여 이력 중 첫 회차다. 부분 관측이 먼저라면 다음 회차는 반복이다. total, cohort, detail은 같은 표본의 서로 다른 집계 수준이다. 인원은 각 수준에서 중복 제거한다. cohort에는 게임·밸런스 버전, 테스트 회차·그룹을 담는다. 누락된 조건은 null로 남는다.
- 동일 원본의 재전송은 event_id 고유 제약으로 저장 시 제거된다. duplicates는 회차 내 원본 간 충돌로 중복된 건수다. 여러 이벤트가 같은 요청이나 순번을 공유할 수 있다.

## 22~23 시간과 구간

- 22의 completed는 게임 오버와 클리어 합계다. all은 최초와 반복을 합친 값이다. 회차별 비율을 평균하지 않고 합산 시간으로 계산한다. 포기, 교체, 진행 중과 중단 이력을 별도 표시한다.
- 23은 서버 강화 판정의 이전·이후 단계와 elapsed_ms를 사용한다. 판매 직전 건너뛴 단계도 센다. 도달률은 최초 회차만, 시간은 전체 도달 회차와 클리어 도달 회차를 각각 집계한다. 검토 기준은 목표보다 10%p 이상 낮은 도달률과 목표보다 30% 이상 긴 클리어 중앙값이다.
- 분모나 도달 시간이 없으면 NULL이다. 강화 로그 자체가 누락되면 미도달과 구분할 수 없다. clear_runs와 reached_clears의 차이도 확인한다.
