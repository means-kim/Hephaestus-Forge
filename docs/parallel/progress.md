# 기능별 진행 상황

2026-12-23 · `integration/next` `0585f630` · [배정과 보류 범위](next-work.md) · [서버 확인 기록](../qa/server-check.md)

**14개 작업표의 451개 항목 중 240개 완료, 211개 미확인 또는 진행 중**이다. 상위 항목 384개와 하위 항목 67개를 구분했다. 시험 건수는 작업표 완료 수에 더하지 않았다.

## 전체 회차 P0

[회차 검증과 실제 플레이 차단 목록](../qa/full-run.md) · **최신 통합 후보 `dd4f0dcc` EditMode 1,306/1,306 통과.** #272의 회차 13건, QA 대응 기능 시험 421건, #284의 독립 기록음 시험 3건이 포함된다. 실제 화면 인수 완료는 0/15다.

**최초 실패와 재검증** · `7ced9867`에서 1,295/1,303 통과, AnalyticsQueueTests 5건·AnalyticsWiringTests 1건·PlayTimeTests 2건 실패. 제품 코드와 씬은 그대로 두고 시험 조건을 수정했다. `dd4f0dcc`에서 같은 8건 모두 통과했고 독립 시험 3건이 추가됐다. 두 배치 모두 FullRunTests 13/13 통과다.

**격리 Play** · `f99e700d`는 #274의 가입 폼을 내린 씬과 모의 인증·메모리 PGlite를 사용했다. 첫 Space로 +0 → +1, 1,000G 유지, 포커스 복귀 시 일시정지 유지, 같은 Play의 Save → 타이틀 → Resume 후 +1·1 COMBO 복원을 확인했다. Play 종료 시 초기화되므로 재실행 복구는 미확인이다. 콤보 테두리와 장비명 가림은 담당에게 전달했다.

**QA08 교체 확정 차단** · 1440×1080에서 +1 판매로 1,000 → 1,011G, 재강화 후 1번 칸 보관과 교체 취소까지 관찰했다. 상세창을 연 경로에서는 뒤쪽 Details가 교체 확인창 중앙의 입력을 먼저 받았다. 보관대에서 직접 열면 Accept 입력 후 교체 응답과 창 닫힘을 확인했다. 이어 약 0.2초 간격 Space 5회에서 강화 응답 로그가 3건 늘었다. 두 입력의 처리 원인과 타격음 중복은 미확인이다. 수정 후보에서 같은 경로 재확인이 필요하다. [#284 독립 검토](https://github.com/means-kim/Hephaestus-Forge/pull/284)와 대조해 QA01·06·08·15를 부분 관찰로 기록했다. 나머지 11건은 인수 근거가 부족하다.

14개 기능 중 작업표상 빌드 검사만 남았다고 확정할 수 있는 기능은 없다. CORE-12는 WebGL 후보가 필요하다. 원본 `7972111`과 `be893a9`의 가입 안내·제목 겹침은 `f99e700d`의 두 해상도에서 해소됐다. QA14 승인 효과 검사는 별도다. 공통 효과 참조, 거래 경계, 최종·엔딩·풀 회수는 추가 확인이 필요하다. SAV-07은 save의 `07878c2` 작업표에 로컬 VERSION_OK가 기록됐다. [#270](https://github.com/means-kim/Hephaestus-Forge/pull/270)과 함께 반영한 후보에서 거절 후 같은 저장으로 복귀하는지 확인한다. [#268](https://github.com/means-kim/Hephaestus-Forge/pull/268)은 버프 시청 이력의 저장·복원 경로를 추가했다. 5초 주기 저장 연결 후 같은 계정으로 재접속하는 검사는 남아 있다.

## 완료 수와 남은 이유

| 작업표 | 완료 / 전체 | 남음 | 상위 항목만 완료 / 전체 | 남은 확인 |
| --- | ---: | ---: | ---: | --- |
| [재화·공통 기반](../features/currency/tasks.md) | 19 / 27 | 8 | 19 / 27 | 오래된 응답 차단, 종료 직전 저장과 WebGL 전체 흐름 |
| [저장·인증](../features/data-save/tasks.md) | 9 / 13 | 4 | 9 / 13 | 회차별 규칙 버전, 재시도·복귀, 개발 도구 권한과 원본 24개 사례 대조 |
| [분석](../features/analytics/tasks.md) | 24 / 40 | 16 | 17 / 33 | 회차 종료 사유, 화면 체류와 철회·만료, 경험자 누락, 외부 1·2차 표본과 성능 실측 |
| [장비](../features/equipment/tasks.md) | 17 / 26 | 9 | 14 / 20 | 보관 슬롯과 외형 동기화, 진화·초심 연출 완료 통지 |
| [강화](../features/enhance/tasks.md) | 27 / 47 | 20 | 21 / 38 | B02 경계, 최종 홀드, 결과 효과 종료 오류와 입력·소리 동기화 |
| [판매](../features/sell/tasks.md) | 19 / 29 | 10 | 17 / 23 | 개별·일괄 경고창, 입력·시간 잠금, 정산 표시와 코인 도착점 |
| [보관함](../features/storage/tasks.md) | 18 / 25 | 7 | 18 / 25 | 신규 장비 지급 실패 후 원복, 슬롯 이동 화면, 만석과 드래그·취소 |
| [상점](../features/shop/tasks.md) | 13 / 20 | 7 | 11 / 18 | 장착 실패 원복, NEW 해제와 실제 구매·잠금·갱신 화면 |
| [유물](../features/relic/tasks.md) | 14 / 17 | 3 | 14 / 17 | 비용 증폭 이동 대조, 드래그·툴팁·발동과 소진 연출 |
| [유물 시너지](../features/relic-synergy/tasks.md) | 11 / 16 | 5 | 11 / 16 | 재접속 시 SB 보존, 실제 구매 응답과 미리보기, 발동 순서 |
| [버프](../features/buff/tasks.md) | 26 / 59 | 33 | 17 / 39 | B02 동시 요청, 계정별 첫 시청, 특별 축복과 반복 스킵, 풀 회수 |
| [도감](../features/codex/tasks.md) | 14 / 32 | 18 | 13 / 31 | 분류별 공개와 읽음 저장, 실제 동시 완성·재개, 완성 회차 실측 |
| [게임 진행](../features/game-flow/tasks.md) | 24 / 63 | 39 | 15 / 52 | 안내·일시정지·결과와 최종 도전 연결, 엔딩 완주·재개 및 플레이 시간 분포 |
| [게임필·VFX](../features/game-feel/tasks.md) | 5 / 37 | 32 | 0 / 32 | 화면 재생과 세 플랫폼 실측, 미승인 그림과 명세 §7의 보류 항목 |
| **합계** | **240 / 451** | **211** | **196 / 384** | 하위 체크 67개 중 44개 완료 |

- 작업표의 체크박스 한 줄을 한 건으로 셌다. 하위 코드 작성이 끝나도 화면 확인이 남은 상위 항목은 열어 뒀다. 번호를 통합한 ‘조건’과 단순 참조는 세지 않았다. [#188](https://github.com/means-kim/Hephaestus-Forge/pull/188)에서 기능별 중복 체크를 걷어낸 뒤의 수치다.
- 각 미완료 항목 아래에 남은 확인이나 참조할 시험을 적었다. 새로 닫은 항목에는 **확인 근거**를 붙였다. 과거 진행 메모는 당시의 확인 범위를 나타낸다.
- [#195](https://github.com/means-kim/Hephaestus-Forge/pull/195)의 그림 36종과 클립 16개 파일 대조는 QA14에 한 번만 기록했다. GF-05·10·15는 이 기록을 참조한다. [#198](https://github.com/means-kim/Hephaestus-Forge/pull/198)에서 연결을 승인한 30종(FX15~20·SS05~20·UI25~32)은 시트 104칸과 카탈로그 대조를 마쳤고 후보 화면에서 실제 재생 확인이 남았다. FX21~30과 MK01~06은 이번 연결 대상에서 제외한다.
- 분석 집계는 수기 기대값과 SQL 결과를 대조한 범위만 완료로 셌다. 실제 참여자 수, 목표 달성, 숨은 누락과 효과 크기는 외부 테스트에서 확인한다. 게임필 하위 완료 5건은 GF-09·11·17 각 1건과 GF-14의 2건이다. 상위 GF 17건과 화면 인수 QA 15건은 모두 열려 있다.

## 재화·보관함 시험 준비값 수정

| 원본 명령 | 수정한 준비값 | 재실행 결과 |
| --- | --- | --- |
| `node Tools/CaseCheck/run.cjs currency` | T01 완료 계정에서 일반 강화 비용과 환급을 검사한다. 첫 무료 강화는 별도 시험으로 유지한다. | [81건 통과, 0건 실패, 34건 미확인](../qa/cases/currency.md). 음수 재화 복구와 모의 재접속을 추가로 확인했다. |
| `node Tools/CaseCheck/run.cjs storage` | +10으로 지급된 장비가 +9로 하락해도 장비와 회차의 최고 단계는 +10 이상이다. | [44건 통과, 0건 실패, 37건 미확인](../qa/cases/storage.md). TC19의 두 교체 모두 `INVALID_EQUIPMENT`로 거절되고 위치가 유지됐다. |

첫 준비값 수정은 `main` e3ca858의 마이그레이션 61개로 확인했다. 이후 [미확인 사례 대조](../qa/cases/remaining.md)에서 62개로 다시 실행했다. 서버 함수와 기획 기대값은 유지했다.

## 로컬에서 재실행한 검사

첫 점검 이후 `main` 86a5cd8의 마이그레이션 62개로 [원본 사례](../../Tools/CaseCheck/README.md)를 다시 실행했다. 아래 숫자는 작업표 체크 수와 따로 센 사례 수다. [외부 1차 안내서](../qa/playtest-guide.md)는 준비 단계다.

| 원본 사례 | 통과 | 실패 | 미확인 |
| --- | ---: | ---: | ---: |
| [강화](../qa/cases/enhance.md) | 94 | 0 | 39 |
| [장비](../qa/cases/equipment.md) | 58 | 0 | 17 |
| [판매](../qa/cases/sell.md) | 48 | 0 | 26 |
| [유물](../qa/cases/relic.md) | 87 | 0 | 24 |
| [시너지](../qa/cases/relic-synergy.md) | 83 | 0 | 13 |
| [버프](../qa/cases/buff.md) | 37 | 0 | 28 |
| [상점](../qa/cases/shop.md) | 76 | 0 | 34 |

- [#179](https://github.com/means-kim/Hephaestus-Forge/pull/179)에서 첫 강화 무료와 유료 사례를 나눴다. 일반 시도의 지출은 10·26·100G, 실패 후 잔액은 0G, 대성공 환급은 각각 8·30G로 확인했다.
- [#138](https://github.com/means-kim/Hephaestus-Forge/pull/138)의 저장·도감 검사는 `integration/next`에 합쳐졌다. 통합 전 2f2850f와 37a2ae5에서 마이그레이션 62개로 각각 30건 통과, 0건 실패, 9건 미확인이다. 정상 백업 복구·백업 없음·손상 백업의 세 경우 모두 기대대로 동작했다. 11개 도감 사례는 저장 단계별 예외, 두 계정, 응답 유실, 게임 오버·엔딩 복원까지 포함한다.
- 별도 임시 계정으로 SAV-04·05의 유일성 제약 6개와 타인 회차를 연결한 저장·백업 2건의 거절을 확인했다. 초기화를 반복하고 새로 로그인한 뒤 설정·도감·통계·참여 결과를 비교했다. 이전 세션 쓰기는 거절됐다.
- [GF-07 시험](../../Tools/CaseCheck/combo-tiers.cjs)에서 구버전 5행과 신규 7행의 경계값을 각각 17개 대조했다. 구간 외 539행은 같았다. 저장·복구·초기화, 진행·콘텐츠, 분석과 콤보를 포함한 SQL 롤백 시험 24건에서 각각 지정한 성공 표식을 받았다.
- [KPI 집계](../qa/sql/README.md)는 `Tools/KpiCheck/check.cjs`의 회귀 9종과 읽기 전용 보고서 12개, `integration.cjs`의 참여 전환과 RPC 보고서 12개를 확인했다. `server.cjs run`의 분석 오류 주입은 해당 마이그레이션까지 적용한 별도 DB에서 실행했다.
- `node Tools/CaseCheck/sim.cjs`로 [버프](../qa/cases/buff-sim.md)·[플레이 시간](../qa/cases/game-flow.md)·[도감](../qa/cases/codex.md) 판정표를 재현했다. 모형의 전략과 조작 시간 가정이 있어 실제 플레이 목표는 미확인이다.

## 0단계 파괴 후 복구 기록

[서버 확인 순서 15와 문제 3](../qa/server-check.md)에서 +0 파괴 3건의 100% 복구가 다음 강화로 밀렸다. [분석 ADR](../features/analytics/adr.md)에 따르면 새 장비도 +0이므로 세 목표 모두 즉시 0회·0G·0ms로 도달해야 한다. ANA-12는 열어 두고 ANA-24의 산식 검증과 구분했다.

수정 전 PGlite의 임시 회차에서 T01 완료와 R17 장착을 준비하고 난수를 고정해 +0 파괴를 일으켰다. 파괴 직후 같은 상태에서 두 경로로 나눠 RPC와 [복구 집계](../qa/sql/24-recovery.sql)를 대조했다. 각 경로의 분모는 파괴 1건이다.

| 경로 | 50%·80% 도달 | 100% 도달 | 100% 복구 기록 |
| --- | --- | --- | --- |
| 추가 강화 없이 재화를 0으로 설정해 게임 오버 | 각각 1/1 | 0/1 | 종료 후에도 미도달(NULL) |
| 저장한 플레이 시간 60초 → 65초 후 유료 강화 성공과 같은 요청 재전송 | 각각 1/1 | 1/1 | 1회·10G·5초 |

두 경로 모두 50%·80%는 0회·0G·0ms였다. 수정 전 +0을 포함한 100% 복구율은 낮게, 소요 시간·비용은 높게 나올 수 있다. 5초는 시험에서 지정한 시간 차이다.

[수정 SQL](../../supabase/migrations/20261223232000_log_recovery.sql)을 로컬에 적용한 뒤 두 경로 모두 100% 도달 1/1, 0회·0G·0ms를 확인했다. 첫 재강화 시간은 게임 오버 경로에서 NULL, 재강화 경로에서 5초였다. 추가 강화 뒤에도 이 값이 유지됐다. `node Tools/KpiCheck/server.cjs recovery`로 [롤백 시험](../features/analytics/verify-log-recovery.sql)을 재현할 수 있다. 이후 [서버 확인 순서 17](../qa/server-check.md)에서 적용 후 정상 43건과 거절 3건을 확인했다.

## 서버와 화면의 근거 범위

- [실제 서버 기록 §3·5](../qa/server-check.md)에서 정상 중단과 로그, 재접속, 권한, 상점 NEW, 콤보 69회 검산과 보관함 이동·교환을 대조했다. [#141](https://github.com/means-kim/Hephaestus-Forge/pull/141)·[#151](https://github.com/means-kim/Hephaestus-Forge/pull/151)의 손상 복구와 초기화 성공은 임시 계정 롤백 범위다. 실제 화면의 안내와 홀드는 남았다.
- [#166](https://github.com/means-kim/Hephaestus-Forge/pull/166)은 기존 화면과 EditMode 795건의 기록이다. 마지막 종료 시 강화 효과의 파괴된 참조 접근이 보고됐다. [#167](https://github.com/means-kim/Hephaestus-Forge/pull/167)은 통합 브랜치에서 860건을 확인했다. [#175](https://github.com/means-kim/Hephaestus-Forge/pull/175)의 음원 13개 출력 확인은 실제 거래별 동기화까지 포함하지 않는다.
- [GameInstaller](../../Assets/01_Script/Core/GameInstaller.cs)와 [씬](../../Assets/00_Scenes/GameScene.unity)의 참조 및 [EditMode 시험 코드](../../Assets/01_Script/Tests/EditMode)를 읽어 코드·프리팹·씬 배치·실제 재생을 구분했다. 이번 점검에서 Unity나 실제 서버를 직접 실행하지 않았다.
- [#152](https://github.com/means-kim/Hephaestus-Forge/pull/152) 개발자 도구와 [#158](https://github.com/means-kim/Hephaestus-Forge/pull/158) 원본 만료 처리는 사용자 승인 전까지 서버 적용을 보류한다. 새 그림은 승인 뒤에만 연결하며 [게임필 §7](../features/game-feel/spec-fixed.md)의 보류 항목은 유지한다.
