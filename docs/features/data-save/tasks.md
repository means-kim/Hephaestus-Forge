# 데이터 저장 시스템 구현 작업

[12월 23일 결정](../../parallel/approved-scope-1223.md) · SAV-07은 불완전한 규칙을 차단한다. 기존 저장과 백업을 바꾸지 않는지 격리 DB에서 검증한다.

> [진행 현황](../../parallel/progress.md) · 고유 ID별로 한 번 집계한다. 확인 기록은 당시의 검증 범위이며, 추가 확인과 보류 조건은 해당 항목을 닫기 전에 대조한다.

2026-12-22 · [ADR-012](./adr.md) · [SYS-12 원문](./spec-original.md)과 [확정본](./spec-fixed.md) · [DB-01](./db-fixed.md) · [API-01](./api-fixed.md) · [분석 작업](../analytics/tasks.md)

항목 아래의 ‘조건’은 그 항목을 체크하기 전에 함께 확인할 내용이다. 괄호 안은 합치기 전의 작업 번호이며, 다른 문서에서 그 번호를 가리키면 이 조건을 뜻한다.

## 구현 순서와 책임

가입·로그인·로그아웃과 `initialize_player`는 구현했다(CORE-02). `ping_auth`는 연결 시험용이다. [재화 작업표의 CORE-01~14](../currency/tasks.md)은 공통 기반 구현을 추적한다. 아래 SAV 번호는 공통 기반과 겹치지 않는 저장 작업과 인수 기준이다. 겹치던 기준은 CORE와 게임 진행 항목의 조건으로 옮겼다.

| 순서 | 연계 작업 | 통과 조건 |
| --- | --- | --- |
| 1. 공통 기반 | CORE-01~08, ANA-01~04 | 인증·쓰기 권한·버전·공통 응답과 DB-01의 테이블 20개를 검증한다. |
| 2. 기능 연결 | SYS-01~10, [게임 진행 작업](../game-flow/tasks.md), CORE-09~10 | 새 게임과 이어하기에서 같은 거래 결과를 재현한다. |
| 3. 중단과 복구 | CORE-10~14, FLW-10·11·27 | 동시 요청·응답 유실·종료·초기화 경계를 검증한다. |
| 4. 통합 검증 | CORE-12, [분석 작업표](../analytics/tasks.md) | 참여 여부와 분석 장애가 필수 저장 결과를 바꾸지 않는다. |

공통 Core·Installer·테스트 asmdef와 Supabase 적용은 [프로젝트 분담](../../../CLAUDE.md)을 따른다. DB 변경은 `supabase/migrations/`에 SQL로 남긴다. 아래 항목은 구현과 검증 증거를 모두 확인한 뒤 체크한다.

## P0. 계정·스키마·권한

- [x] SAV-01 Q14~16에 따라 내부 전용 예약 도메인으로 Supabase Auth 가입·로그인을 검증한다. `KimMinsu` 가입 후 `kimminsu` 로그인은 성공하고 중복 가입은 거절하며 화면에는 `KimMinsu`를 유지한다. 가입 전에 비밀번호 분실 시 새 계정이 필요하고 진행 이전은 불가함을 알린다.
- [x] SAV-02 CORE-02의 가입·로그인·로그아웃 UI를 연결한다. 영문·숫자 4자와 16자는 허용하고 3자·17자·허용 외 문자·중복 ID·비밀번호 불일치는 거절한다. 비밀번호 확인·표시, 가입 직후 로그인, 재실행 후 로그인 화면을 확인한다.
- [x] SAV-03 [DB-01 §26](./db-original.md) 순서로 공통 13개를 정의하고 ANA-03의 분석 7개와 CORE-03에 통합한다. 빈 DB에서 테이블 → 인덱스 → 권한 → RLS → RPC 순으로 적용하고 필수값·자료형·고유 제약을 대조한다.
- [x] SAV-04 계정별 진행 회차·현재 저장·직전 백업·쓰기 세션 각각 최대 한 건, 계정과 콘텐츠별 도감 한 건, 활성 밸런스 한 버전을 강제한다. 다른 계정의 회차 참조와 중복 행을 거절한다.
  - **확인 근거** 빈 PGlite에서 여섯 중복 삽입과 다른 계정으로 저장·백업 소유자 변경 두 건이 제약으로 거절됐다.
- [x] SAV-05 `initialize_player`를 반복 호출해 기본 행을 한 번만 만들고 기존 계정의 설정·도감·개인 기록·참여 상태를 유지한다. 새 로그인 후 이전 세션 쓰기는 `SESSION_REPLACED`로 거절한다.
  - **확인 근거** PGlite에서 설정·도감·통계·참여를 포함한 재초기화 결과와 새 로그인 결과가 같고 이전 세션 저장은 SESSION_REPLACED였다.
- [x] SAV-06 CORE-08에서 비로그인 사용자·일반 계정 두 개·개발자 계정으로 DB-01 §25의 조회 및 실행 권한을 검사한다. 타인 저장 조회, 임의 장비·재화 변경, 권한 승격, 백업·내부 함수·분석 원본 직접 접근은 모두 거절해야 한다.
  - **확인 근거** [#237](https://github.com/means-kim/Hephaestus-Forge/pull/237) access와 [#244](https://github.com/means-kim/Hephaestus-Forge/pull/244) ROLE_OK·SESSION_REPLAY_OK를 각각 b6556f9, cc47110의 빈 PGlite에서 재실행했다. anon, 일반 A·B, 개발자 표식 B에서 허용된 행만 보이고 권한 승격·저장 직접 변경·백업 삭제는 42501이었다. 두 DB 역할 모두 public의 밑줄로 시작하는 내부 함수 실행 권한은 0개였다. 모의 JWT·DB 역할 검사 범위이며 실제 개발자 도구는 SAV-27에 남긴다.
- [ ] SAV-07 CORE-06과 `balance_rules`의 버전·종류·콘텐츠·단계 조합을 검증한다. A 버전으로 시작한 후 B를 활성화해도 이어하기는 A, 새 회차는 B를 한 번씩 로드한다. 저장 형식 불일치와 규칙 누락에서는 기존 저장을 보존한다.
  - **확인 근거** combo-tiers.cjs에서 A(0.1.0) 재개·B(0.1.1) 시작 및 17개 경계 통과. 두 get_balance_rules 응답을 임시 .NET의 MasterDataManager에 A→A→B→B 순으로 넣어 각 1회 로드, 빈 목록 거절 및 B 유지 확인. schema_version=999에서 백업이 없으면 원문 유지, sync 직후 동등한 유효 백업이 있으면 Q17에 따라 형식 1로 복구하고 v2→3이었다. 장비 규칙 전체 누락 시 SAVE_FAILED 및 저장·회차·백업·통계·진행 불변이었다.
  - **남은 확인 / integration 요청** [verify-version.sql](./verify-version.sql)을 verify-reconnect와 같은 빈 DB 준비 후 단독 실행한다. 빈 B는 차단하지만 0.1.1의 enhancement/enhance_combo_tiers 7행만 제외한 B는 FAIL PARTIAL(성공, v3, 회차 교체)이었다. 기존 회차에서 해당 규칙만 제거한 resume도 v2→3이 됐다. MasterDataManager.LoadAsync가 539행을 채택한 뒤 ComboTier.Read가 KeyNotFoundException을 던졌다. 정상 배포 규칙에는 누락이 없다. 불완전한 버전으로 교체·재개하기 전 서버와 Core에서 거절하도록 요청했다. 수정 후 VERSION_OK rollback과 실제 클라이언트 확인이 필요하다.
  - **4차 후보 대조** 위 539행 채택은 수정 전 동작이다. 678e7de6과 e410720d의 클라이언트는 필수 그룹별 단계 일치와 콤보를 검사한 뒤 규칙을 교체한다. KPI가 e8087bd1의 .NET 검증부에서 기본 546행과 별도 콘텐츠는 허용하고 대장간 4단계 누락·9단계 추가 및 tier 3.0·min_combo 10.0은 거절했다. 이후 변경은 로그인 소유자 검사다. A 재개와 B 실패 후 재조회 횟수는 아래 SAV-07 기록 참조. 현행 63개 마이그레이션은 df4fdca와 같아 콤보 한 행 누락 시 교체 전 거절은 여전히 미해결이다. 서버 검증 변경이 승인된 뒤 원본 보존을 다시 확인한다.

## P0. 요청 처리와 기능별 저장

- [x] SAV-08 CORE-04에 [API-01 §2~4](./api-original.md)의 요청 5필드·응답 7필드 DTO와 공개 호출 19종을 대조한다. `ping_auth` 응답을 분리하고 RPC-11 단독 제거 권한이 없음을 확인한다.
  - **확인 근거** cc47110의 EXPIRED_RPC_OK(19+3)에서 만료 거절 7필드와 요청 ID 유지, ROLE_OK에서 ping_auth 별도 4필드, access에서 remove_relic 실행 불가 확인. 성공 표본은 임시 PGlite에서 analytics/verify-participation-saves.sql의 행동 흐름에 swap_equipment·update_target_level·check_recovery를 추가하고 verify-events.sql의 참여 후 첫 전송과 초기화 두 호출을 합쳤다. 19종 모두 응답 7키와 임시 .NET의 실제 수신 DTO 역직렬화가 일치했다. WebGL 보존·실통신은 미확인이다.
  - [API 확정본](./api-fixed.md) 번호별 result 자료형은 01 PlayerStateDto, 02·03·17 RunEntryDto, 04·05 EnhanceResultDto, 06·07 SellResponseDto, 08·09 StorageResponseDto, 10·13·14 ShopResponseDto, 12 MoveRelicResponseDto, 15·18 JsonElement, 16 RecoveryCheckDto, 19 AnalyticsReceiptDto, 20 SaveResetDto다. 01만 단일 인자와 직접 역직렬화, 나머지는 5인자와 RpcResponseReader를 사용한다.
- [x] SAV-09 인증·세션·소유자 검증 → 계정 잠금 → 처리 이력 대조 → 신규 요청의 회차·버전·대상 검증 순서를 구현한다. 같은 ID·같은 내용은 최초 응답, 다른 내용은 `REQUEST_CONFLICT`, 신규 요청의 낡은 버전은 `VERSION_CONFLICT`다.
  - 결과(2026-12-22): CORE-04의 `_run_request`로 구현했다. 세션 검사도 계정 잠금 뒤에 해서, 검사 직후 세션이 바뀌는 틈을 없앴다. 검증 근거는 [CORE-04](../currency/tasks.md)와 같다.
- [x] SAV-10 변경·백업·버전 증가·확정 응답을 한 거래에 둔다. 업무 거절은 변경 없이 오류 응답만 남긴다. 처리 중 예외를 주입해 지급·소모·성공 응답이 모두 취소되고 분석 쓰기만 실패한 경우에는 필수 저장이 성공하는지 검사한다.
  - **거래 확인** [verify-autosale.sql](./verify-autosale.sql)을 verify-reconnect와 같은 준비에서 별도로 실행해 AUTOSALE_OK rollback을 확인했다. UUID 중복 일괄 판매 거절은 저장·백업을 보존하고 같은 오류를 돌려줬다. 보관함 만석에서 +59→60으로 자동 판매해 현재 +0, 회차·누적 최고 +60, EQ-013 등록, 골드·에테르 정산, 상점 갱신, 직전 원문 백업과 버전 +1을 확인했다. 같은 ID로 재전송해도 응답·저장·누적 통계·백업이 유지됐다.
  - **경계 확인** cc47110의 CaseCheck/run.cjs 9종과 storage-move.cjs를 실행했다. 강화 목표 100·활성 null, 잘못된 슬롯 거절, 유물·시너지·버프·상품·회생 판정의 DB 비교 실패 0건이다. 메모리 DB에서 단계 -1·101, 에테르 1000, 골드 100000000000 변경은 23514로 거절됐고 원문이 유지됐다. FIRST_OK와 FINISH_OK에서 T01 재전송 및 회차 수·종료 통계를 확인했다. 각 판정표의 미확인 화면은 포함하지 않는다.
  - **원복 및 분석 격리** 아래 교체 구매·도감 완성·최종 종료의 예외 주입 대조에 더해 [#249](https://github.com/means-kim/Hephaestus-Forge/pull/249) 병합본 6fea4b0의 remaining.cjs에서 lateLogFailure·batchRefund·consentReplay·interruptedFinal·saleRecovery가 통과했다. 일괄 판매 분석 도중 예외에도 필수 저장은 한 번만 확정됐다. 판매 전 백업으로 되돌리지 않고 판매 후 백업 복구·재전송은 잔액을 유지했다. [KPI 근거](../../qa/cases/remaining.md)는 모의 세션 및 PGlite 범위다.
  - 조건(SAV-12): SYS-01~05와 일반·최종 강화, 개별·일괄 판매, 보관·교체를 연결한다. 장비 UUID 중복, 잘못된 슬롯, 범위 밖의 재화·단계와 목표 설정을 거절한다. 자동 판매 전 최고 단계·도감 등록 및 판매 후 정산·상점 갱신이 같은 거래에 포함되는지 확인한다.
  - 조건(SAV-13): SYS-06~09의 유물 충전·배치·SB 귀속·B 잔량·상품 버전을 대조한다. 교체 구매 실패 시 반환액·유물·시너지·상품이 모두 원복돼야 한다. 단독 환급을 가정한 회생 경로도 제외한다.
  - 조건(SAV-14): SYS-10·11과 강화 시 T01 성공, 발견·등록·완성·영구 성장, 회생 판정과 종료 기록을 연결한다. `_run_record_enhance`와 `_run_finish`의 집계 범위를 분리해 재전송 후 회차 수·최고·누적값을 대조한다.

## P1. 저장 순서와 장애 대응

- [ ] SAV-19 CORE-07에서 지연 1초 안내와 요청별 5·10·15초 제한을 적용한다. API-01 §8 오류별로 재인증·동기화·회생 안내·거절·재시도를 구분한다. 일시 장애만 최초 요청과 동일한 ID·본문으로 1·2·4초 후 최대 세 번 재시도하고 최종 실패 시 수동 재시도와 손실 경고 후 타이틀 복귀를 제공한다. 복귀만으로 포기·결과 확인을 기록하지 않고 재연결 후 이미 확정한 거래를 복원한다.
  - #377 모의 5·10·15초 만료와 세션 전환, 401 응답을 대조했다. 72d1cd62의 1·2·4초 재시도와 수동 복귀는 같은 요청 본문 및 장기 장애 후 타이틀 재접속까지 입증하지 않는다.
  - **초기화 재시도** [SaveRequestLifecycleTests](../../../Assets/01_Script/Tests/EditMode/SaveRequestLifecycleTests.cs)에서 수동 재시도 후 AUTH_REQUIRED·SESSION_REPLACED를 받으면 AuthManager가 세션을 지운다. 종전에는 확인창이 닫히며 로그인 요청도 사라졌다. 초기화 결과 미확인 안내를 유지하고 확인할 때까지 로그아웃 상태인 경우만 한 번 로그인을 요청하도록 수정했다. 새 세션 진입 여부를 나눈 4건이 수정 전 실패, 수정 후 통과했다.
  - **제한 전후** #248 병합본 ced719f의 요청 코드와 임시 .NET 대역에서 판매·초기화·불러오기 제한 5·10·15초의 250ms 전후로 성공·취소를 주입했다. 12개 조합에서 0.75초에 안내 숨김, 1.25초에 안내 표시, 제한 전 완료 시 잠금 해제, 제한 후 늦은 결과 무시를 확인했다. 다음 시도에 수동 선택 오류를 주입한 뒤 손실 경고 취소 → 재시도 또는 타이틀 확인 시 안내·잠금이 해제됐다. 신규 5건과 기존 SaveScreenTests·SaveRaceTests를 합한 27건 통과. 이 12개 조합은 Task.WaitAsync와 버튼·시계 대역으로 확인했다.
  - **통합 검사와 화면 대조** ecfb210의 SaveRequestLifecycleTests 6건 통과에 ExpiredAttemptsCannotUnlockNextRequest가 포함됐다. 판매 5초·초기화 10초·조회 15초에서 지연 안내 각 1회, 만료 후 Idle, 다음 요청 중 이전 성공·취소가 와도 잠금 유지, 다음 성공 후 해제를 검사한다. e410720d까지 이 시험과 RequestPolicy·RequestManager는 동일하다. 아래 72d1cd62의 처리 전 차단 시각 차이 1·2·4초와 재시도 버튼은 모의 장애 근거다. 제한별 실제 화면과 장기 장애 뒤 타이틀 재접속은 별도 확인이 필요하다.
  - **로컬 확인** 통합 담당의 `22395af`에서 이전 회차 거절 검사를 확인했다. 해당 GameRequestManager와 GameRequestSessionTests를 아래 임시 .NET 환경에 적용해 기존 98건과 신규 3건이 통과했다. 이전 회차 VERSION_CONFLICT·SAVE_FAILED는 재조회 0회, 현재 회차 VERSION_CONFLICT는 1회다. 통합 담당은 이후 `5faa254`에서 nullable 버전 단언을 분리했다.
  - **키보드 선택** 통신 실패 안내는 다시 시도를, 손실 경고와 초기화 경고는 취소를 먼저 선택한다. 그 밖의 저장 안내는 확인을 선택한다. 방향키는 안내 안에서만 움직이고, 초기화를 취소하거나 거절 안내를 닫으면 타이틀 메뉴의 첫 버튼으로 돌아간다. 실제 View·Manager 코드를 화면 대역에 연결한 임시 .NET 확인은 통과했다. [SaveMenuFocusTests](../../../Assets/01_Script/Tests/EditMode/SaveMenuFocusTests.cs)를 포함한 EditMode 67건은 통합 담당의 a530db56에서 통과했다([#607](https://github.com/means-kim/Hephaestus-Forge/pull/607)). 저장 안내 버튼 6개의 선택 테두리는 [#606](https://github.com/means-kim/Hephaestus-Forge/pull/606)에서 연결했고, visual이 격리 Play의 모의 연결로 다시 시도·타이틀 버튼의 테두리를 1280×720·1920×1080에서 확인했다. 포커스가 있는 실제 화면에서 저장 실패 → 다시 시도, 손실 경고 → 취소가 자동으로 선택되는지는 미확인이다. 초기화 실행은 지금처럼 포인터로 3초간 눌러야 한다.
  - **남은 확인** 임시 .NET에서 판매 요청 4회에 일시 오류를 주입했다. 지연 알림 약 1초, 전송 간격 1.017·2.005·4.009초, 수동 재시도까지 같은 요청 객체 유지와 성공 후 잠금 해제를 확인했다. 타이틀 선택은 4회에서 멈추고 중단 1회였다. 버튼 대역에서 손실 경고 → 취소 시 대기 유지 → 재선택·확인 시 복귀 결정을 확인했다. Unity 시계·실통신·장기 장애 후 타이틀 재접속은 미확인이다.

## P2. 운영 도구와 최종 검증

- [ ] SAV-27 원문 §17의 재화·장비·유물·시너지·버프 지급, 강제 판정·종료, 도감·초기화, 계산·저장·전송 확인 도구를 개발 빌드와 서버 권한으로 제한한다. 조작 회차 전체를 `is_test`로 표시해 일반 분석에서 제외한다.
  - **남은 확인** #152는 사용자 승인 전이다. 적용 후 개발자 전용 실행과 조작 회차 제외를 대조한다.
- [ ] SAV-29 [원문 §19](./spec-original.md) 24개 항목과 [확정본 §4~6](./spec-fixed.md) 변경 기대값에 실행 환경·버전·재현 단계·기대값·실제값·미결 사유를 연결한다. 미실행 사례는 통과 처리하지 않는다.
  - **남은 확인** #138의 원문 24건 중 실제 인증·전송·초기화 화면 등 9건을 확인한다. #237에서 마이그레이션 수를 정정한 뒤 #244 병합본 `cc47110`에서 data-save.cjs 원본 비교가 통과했다. 원문 15건 및 백업·도감 15건 통과, 9건 미확인이다.
  - **QA10~12 · 저장 조회의 결과 단계** Q20과 게임 흐름 ADR에 맞춰 저장 조회에서 클리어는 본편·크레딧·결과, 게임 오버와 포기는 결과만 허용한다. 본편 진입 전과 결과 확인 후에는 결과 객체가 없어야 한다. 일반 조회에서 잘못된 단계 6건을 채택하던 문제를 수정했다. [SaveResultPhaseTests](../../../Assets/01_Script/Tests/EditMode/SaveResultPhaseTests.cs)로 일반·백업 복구 응답을 대조했다. 임시 .NET에서 수정 전 10건 중 6건 실패, 수정 후 기존 저장 검사 포함 45건 통과. 최종 강화 직후의 탄생 연출 응답은 변경하지 않았다.
  - **동일 DB 모의 재진입** e410720d의 기본 PGlite 63개와 verify-reconnect.sql의 +99 표본을 사용했다. 같은 모의 세션에서 단계마다 initialize_player → 새 실행 ID로 check → 진행 중일 때만 resume을 호출했다. +99에서 정지 장비 ID와 시도 0회 유지 → 최종 강화 1회 → 탄생 중에는 결과 없음 → 본편·크레딧은 각각 해당 단계 → 미확인 결과에서만 선택 가능 → 확인 후 결과 없음. 단계마다 재진입 전후 회차·장비·보관함·1,000G·0에테르가 같았다. +100 이후 누적 시도·클리어 각 1회와 EQ-021 등록을 포함한 도감·통계가 그대로여서 재지급은 0회였다. 수정한 저장 코드와 결과 관리자가 여섯 응답을 해석하는 임시 .NET 시험 1건 통과. 씬 재로드나 연출 시간은 이 시험으로 판정하지 않는다.
  - **QA12 · 종료 사유별 확인 전후** 같은 로컬 환경에서 consent-endings.cjs의 회생 가능(+1·0G) 포기와 회생 불가(+0·0G) 게임 오버를 분리했다. 모의 재인증 후 각각 result만 표시 가능한 상태였고 confirmed 후 재조회하면 결과가 없었다. 포기·게임 오버 누계는 각각 (1, 0)과 (0, 1)로 유지됐고 회차·장비·보관함·잔액·통계가 바뀌지 않았다. 네 응답을 읽은 임시 .NET 시험 1건 통과. 실제 화면의 3초 차단과 입력은 별도다.
  - **4차 격리 Play · 일반 저장** visual의 678e7de6, 1920×1080, 20:32:02~17. Pause → Save → 같은 Play에서 GameScene 재로드 → 로그인 폼 → 모의 재인증 → Resume. qa4-editor.log의 PGlite memory reused와 qa4-reopen.txt의 씬 1 → 2, initial 1 유지·reused 0 → 1·주입 0을 대조했다. qa4-relogin.txt와 qa4-stowafter.txt에서 같은 회차·활성 +0·첫 칸 +5의 두 장비 ID, 빈 네 칸, 921G·0에테르가 유지됐다. 근거 경로는 visual의 Logs/visual-play다. 첫 입력 횟수, TC-04 완전 재실행 및 실서버 복원은 판정하지 않는다.
  - **QA10·11 · final-complete** 같은 후보의 별도 주입 1회. qa4-at99.txt·prewin.txt·cancel-events.txt에서 +99, 99,886,111G·0에테르, 1.2초 홀드 취소 후 게이지 0을 확인했다. qa4-win.txt에서 새 1.63초 홀드 후 +100, 비용 0, 등록 54 → 55, 클리어 0 → 1이었다. 취소와 재입력 사이에는 씬 재로드가 없었다. qa4-book55-order.txt에서 상세 → 도감 → 본편 순이었다.
  - **QA11 · 본편 복귀** qa4-storyReload.txt의 본편 7.862초에서 씬 2 → 3, DB 재사용 1 → 2, 주입 1 유지. qa4-storyagain.txt와 qa4-second-order.txt에서 20:34:04 조회 직후 등록 55·클리어 1 유지, 첫 시간 표본은 본편 7.162초, 19.997초 뒤 크레딧 0초 전환을 확인했다. 20:34:24에 크레딧 단계가 저장됐다. 본편 첫 프레임과 재진입 직후 장비·잔액은 이 로그에 없다. qa4-creditReload.txt에서 크레딧 3.035초에 씬 3 → 4, 재사용 2 → 3, 주입 1 유지까지 확인했다. 별도 .NET 시험은 같은 DB의 본편·크레딧 응답을 EndingBinder.StartPhase 발췌 코드와 EndingSequence에 연결해 두 단계 모두 0초 시작, 숨김 중 시간 정지, 각각 크레딧·종료로 전환하는 것을 확인했다.
  - **QA11 · 크레딧 복귀** 같은 Play의 qa4-creditafter.txt와 qa4-credittrack-order.txt에서 20:36:30 조회 후 첫 연출은 Credits 0.000초였다. 본편은 다시 나오지 않았다. qa4-editor.log에서 최종 강화 응답은 +100 성공부터 이 조회까지 1건이었다. 두 번의 재로드 동안 DB 초기화와 표본 주입은 각각 누적 1회로 유지됐다. 등록 55종·클리어 1회에 추가 반영은 없었다. 이 두 구간에서 재조회 직후 회차·장비 ID와 잔액 전체를 비교할 표본은 없어 보상 전체의 재지급 여부는 로컬 모의 검사와 구분한다.
  - **홀드** 임시 .NET 환경에서 HoldButtonViewTests 13건과 EnhanceStorageTests 중 +99 재개·홀드 4건을 실행했다. GameObject·포인터·이미지·프레임 시간 대역을 사용했다. 1.49초 중단 후 자동 완료되지 않고 새 1.5초 홀드에 최종 시도 1건이었다. 실제 Unity 입력·포커스는 미확인이다.
  - **세션 교체** [verify-reconnect.sql](./verify-reconnect.sql)은 빈 PGlite에 Tools/CaseCheck/auth.sql → supabase/migrations 63개 → Tools/CaseCheck/player.sql 순으로 준비한 뒤 실행한다. RECONNECT_OK rollback을 확인했다. +99 미전송, +100 본편 전·본편·크레딧·결과·확인 후 각각 auth.sessions 행을 지우고 새 모의 세션과 실행 ID로 조회했다. +99는 동일 장비와 입력 정지를 유지했다. +100은 이전 세션 재전송 거절, 새 세션 동일 요청 재전송 후 시도·클리어 각 1회 및 도감·잔액 불변이었다. 5단계 check 응답을 임시 .NET의 RunResultManager와 EndingProgressManager에 전달해 없음 → ending → credits → 결과 선택 → 없음도 확인했다. EndingVisualTests 중 15건에서 20초 경계·백그라운드 정지·복귀 프레임·크레딧 진행을 수치로 대조했다. 실제 재생 시간은 미확인이다.

## 12월 23일 첫 검증 기록 (후속 판정은 위 항목 기준)

기준 `3620f8e` · Windows · .NET 10.0.400 / NUnitLite 3.14 / UniTask 2.5.10 · Node 24.21 / PGlite 0.6.4 메모리 DB · 마이그레이션 63개 · 게임 0.1.0 / 밸런스 0.1.1 / 스키마 1. 임시 .NET 프로젝트에서는 Unity 코루틴·시간 대기를 .NET 대기로 변환하고 네트워크 저장소를 대역으로 교체했다. Unity 컴파일·EditMode·실제 탭 입력·실서버는 미확인이다.

- **SAV-07 / 클라이언트** SaveEntryConsistencyTests에서 버전 누락·0, 회차 키·규칙 버전 공백, 알 수 없는 상태, 회차 없는 결과·진행 중 결과·다른 키·다른 상태 9건을 정상으로 처리하던 동작을 재현했다. 일반·복구 응답 모두 채택 전에 중단한다. 저장 없음·진행 중·완료 후 결과 없음·포기 결과는 유지한다. 임시 .NET에서 기존 시험 및 본편 전부터 확인 후까지 5단계 응답 표본을 포함해 36건 통과. 콤보 누락의 클라이언트 거부는 통합 담당 9afffcb에서 확인했고 서버 교체 차단은 별도다.
- **SAV-29 / TC-23** SaveResetFocusTests에서 초기화 2.9초에 포커스 이탈과 일시정지 → 한쪽만 복귀 → 지연된 누름 입력 → 나머지 복귀 → 3초 경과 시 초기화가 1회 전송됐다. 두 복귀 순서 모두 수정 후 0회, 완전 복귀 후 다시 3초 누르면 1회였다. 임시 .NET의 화면·시계 대역과 기존 경고 시험 포함 21건 통과. 실제 브라우저 이벤트 순서와 계정 유지는 미확인이다.
- **SAV-19 / 늦은 401** 통합 담당의 447e275 결과에서 7792067의 SaveRequestLifecycleTests 5건 통과. 후속 LateUnauthorizedCannotResendOlderBookmark는 equipment 저장 10초 만료 → relic 성공 → 첫 요청 401 → 갱신 완료 순이다. 임시 .NET에서 ced719f는 equipment를 다시 보냈고 e7e2d72는 두 요청만 전송했다. CodexManager 대기열을 거친 대역도 같은 결과였다. #257의 서버 직접 재전송과 실제 탭 입력은 별도다.
- **SAV-19 / CORE-11** [GameRequestSessionTests](../../../Assets/01_Script/Tests/EditMode/GameRequestSessionTests.cs)는 계정 전환, [SaveScreenTests](../../../Assets/01_Script/Tests/EditMode/SaveScreenTests.cs)는 연결 종료·복구 안내·초기화 3초 홀드를 다룬다. [SaveRaceTests](../../../Assets/01_Script/Tests/EditMode/SaveRaceTests.cs)에서 같은 세션 A v7의 판매 실패 → 탭 이탈용 시간 저장 → 수동 재시도 → 판매 응답 → 시간 저장 응답 순으로 완료했다. 재시도 ID·본문은 동일했다. A 유지 시 150G·교체 장비·v8로 한 번 반영, 응답 전 B v1 시작 시 70G·B 장비·v1 유지, 종료 통지 0회였다. 실제 탭 전환과 타이틀 저장 대기는 PlayTimeTests의 ReturningTabWaitsForRequestAndAnimationThenRequiresContinue, QueuedTitleSaveCannotSuspendResumedRun 등과 함께 재검증한다.
- **integration 변경 요청** 기존 GameRequestSessionTests의 SetUp 직후 `var pending = SendAsync(); _version.Start("run-new", 1); _rpc.Complete(RpcErrorCode.VersionConflict);` 순서로 실행한다. 임시 시험에서 `(await pending, _reloaded)`는 기대 (false, 0), 실제 (true, 1)이었다. 같은 세션의 이전 회차 거절이 새 회차를 재조회한다. GameRequestManager에서 거절 응답을 돌려주거나 ReloadState를 부르기 전에 회차를 검사하고 공용 시험에 추가하도록 통합 담당에게 요청했다. 실제 잔액 손실은 관찰하지 않았다.
- **SAV-19 / 복구 안내** A v7에서 복구 안내를 열고 확인 전에 타이틀 저장을 B v1 또는 A v9로 바꾼다. 두 경우 모두 기존 Normal을 Stop으로 수정했다. 비교 대상은 RunManager.Saved이며 안내 이전에 도착한 응답의 소유권은 Core가 판단한다. 기존 94건과 신규 4건이 임시 .NET 환경에서 통과했다.
- **SAV-07·08** 메모리 DB에서 현재 저장의 schema_version을 999로 바꿔 resume하면 SAVE_FAILED, 저장 원문은 유지됐다. [API 확정본](./api-fixed.md) 19종의 클라이언트 호출과 pg_proc 인자를 대조했다. initialize_player는 p_request_id만, 나머지 18종은 공통 5인자였다. 응답은 RpcResponseDto의 7필드로 받고 ping_auth는 PingResponseDto로 분리한다. authenticated에서 remove_relic 실행 가능 함수는 0개였다. 규칙 누락 시 실제 클라이언트 동작과 19종 실제 응답별 역직렬화는 미확인이다.
- **SAV-10** [save-probes](../../../Tools/CaseCheck/save-probes.cjs)의 seller 상태에서 판매 → update_play_state(같은 회차, 예상 버전 null, 전체 5000ms·실제 100ms) → 동일 판매 재전송을 추가 대조했다. 잔액·장비·버전 유지, 새 회차 시작 후 구 판매 재전송은 최초 응답, 구 시간 저장은 INVALID_GAME_STATE, 새 회차 snapshot은 불변이었다.
- **SAV-10 추가 예외 주입** 같은 모형의 R01·R06 보유 상태에 R17(슬롯 2, 가격 8)을 추가하고 0에테르로 R07 교체 구매한다. 별도로 +99에서 기존 성공 시드로 enhance_final을 호출한다. 각각 processed_requests INSERT 직후 기존 pg_temp.fail_save 트리거로 ZX001을 발생시켰다. 저장·회차·진행·통계·백업·도감·요청 snapshot이 직전과 같았다. 트리거 제거 후 같은 ID 재시도·재전송에서 반환 4, S01 활성·무료 갱신 1회, 최종 클리어 1회를 확인했다. 추가 대조는 임시 메모리 시험으로만 실행했다.
- **SAV-29** `node Tools/CaseCheck/data-save.cjs`는 [판정표](../../qa/cases/data-save.md)의 마이그레이션 수 62→63 한 줄 차이로 실패했다. 메모리에서 해당 숫자만 맞춰 재대조한 결과 원문 15건과 백업·도감 15건 통과, 기존 9건 미확인이다. 판정표 갱신은 KPI 담당 범위다. `node Tools/CaseCheck/remaining.cjs` 통과. 최종 시도 전 새 실행 ID로 resume하면 +99·같은 장비·정지 장비 ID·잔액이 유지됐다. +100 이후 check 결과는 본편 전 없음 → ending → credits → result → 확인 후 없음, 게임 오버 미확인 결과도 result → 확인 후 없음이었다.
- **통합 확인 대기** EnhanceStorageTests.ResumedFinalRequiresFreshHoldAndSendsOnlyOneAttempt에서 1.49초 중단 후 새로 1.5초를 채울 때만 한 번 전송되는지 확인한다. 본편 중단 시 20초 처음부터, 크레딧 중단 시 크레딧만 처음부터, 미확인 결과 재접속 시 결과만 표시하는지 확인한다. 실통신 1·2·4초 자동 재시도와 장기 장애 후 손실 경고·타이틀·로그아웃·재로그인은 미확인이다.

## 12월 23일 저장 화면과 포커스 복귀 검증

- **TC-04 · 실제 Play Mode** visual이 원본 7972111(1920×1080)과 후보 be893a9(1920×1080·1440×1080, #269·275 미포함)에서 로그인 화면 → 가입 폼 → 뒤로 이동했다. 두 버전 모두 분실 안내와 타이틀이 겹쳤다. 통합 담당이 f99e700d에서 위치를 조정했다. 후보 19:13:22 KST 재진입에서 두 입력은 비어 있고 자동 진입하지 않았다. 근거는 visual의 Logs/visual-play/reentry.txt 및 candidate-{1920,1440}-{form,back}.png다. 로그인·가입을 제출하지 않아 로그인 이력이 있는 상태의 완전 재실행은 미확인이다.
- **TC-11 · 임시 .NET** df4fdca와 e8087bd1의 PlayTimeTests에서 PlayTimeBinder와 PauseRunManager를 연결했다. 5초 주기 저장 → 4초 뒤 포커스 이탈·일시정지 → 14초 동안 두 순서로 복귀 → 계속 → 5초 경과 시 각 버전에서 즉시·지연 성공 4건 모두 누계 5000·9000·14000ms였다. 단 5초 주기 저장과 같은 시각에 이탈하면 두 버전 모두 5000·5000·10000ms로 전송했다. 후보의 앞 두 본문도 같았다. 공용 담당에게 수정 요청했다. KPI의 독립 SQL 함수 시험에서 누계는 10000ms였다. 실제 요청 수·종료 전달은 미확인이다.
- **TC-17·18 · 임시 .NET** d57f3e8b에서 A의 load_game(check) 대기 중 B로 교체 후 늦은 401을 주면 갱신 거절로 B가 사라졌다. 갱신 성공 또는 오류 화면 → 타이틀 손실 경고 → 취소 → 수동 재시도 시 A의 요청이 두 번 전송됐다. 같은 계정 대조군은 재시도 뒤 입력 잠금이 풀렸다. SaveRequestLifecycleTests.PreviousLoginCannotRetryLoad에서 새 세션·회차 유지와 추가 전송 금지를 검사한다. Core dabf8fa와 조합해 두 건 모두 요청 1회·갱신 0회·이전 오류 재시도 안내 없음·B 회차 유지로 통과했다. 화면 대역 2건과 초기화 인증 종료 4건도 통과했다. 실제 계정 전환이나 서버 수신 근거는 없다.
- **TC-23 · 화면 대역** d57f3e8b의 SaveScreenView에 버튼·시계 대역을 연결했다. 계정 유지 및 3초 안내 표시 → 2.9초에 게이지 약 97% → 포커스 이탈 시 0 → 취소 시 닫힘과 초기화 버튼 복귀를 확인했다. 초기화를 실행하지 않았다.
- **TC-23·11 · 격리 Play Mode** visual의 19:22~23 KST f99e700d(#280·275 제외, 고정 모의 인증·PGlite) 관측이다. 1920×1080과 1440×1080 가입 폼에서 안내와 로고는 분리됐고 망치 배경은 남았다. 1920×1080 타이틀의 초기화 경고에서 같은 프레임에 눌렀다 떼면 Warning → Holding → Warning, 게이지 0이 되고 취소할 수 있었다. 3초 유지·초기화 완료는 미실행이다. 새 회차 1000G 낡은 단검 +0 → Space 한 번 → +1·1000G·판매가 11G. Game → Scene → Game 복귀 후 일시정지 상태를 유지했다. visual의 Logs/visual-play/local-first.png, local-away.png, local-returned.png 및 응답 로그 1건만으로 강화 중복이나 저장 성공은 판정하지 않았다.
- **TC-11 · 같은 Play에서 이어하기** visual의 격리 f99e700d(1920×1080)에서 모의 로그인 → 새 회차 → +1 강화 → 포커스 이탈·복귀 → 일시정지 화면의 Save → 타이틀 Resume 순으로 진행했다. 저장 전과 이어하기 후 모두 1,000G와 +1이 표시됐다. 근거는 Logs/visual-play/local-saved.png, local-resumed.png와 [KPI의 화면 기록](../../qa/cases/remaining.md)이다. 장비 인스턴스 ID·주기 저장 간격·종료 시 전달·재실행 후 보존은 이 화면으로 판정하지 않는다.
- **관련 화면 · 1440×1080** 같은 격리 후보에서 잠금 이동, 판매 후 1,011G, 첫 칸 +1 보관을 관찰했다. 교체 확인에서 Esc로 취소하면 상세가 유지됐다. 상세의 교체 클릭은 Details에 가렸고 하단 직접 교체는 성공했다(local-hitdepth.txt, local-rackaccept.txt, local-rackdone.png). 도감에서 Esc 한 번으로 도감만 닫혔다. 약 0.2초 간격 Space 5회에 강화 응답 로그가 3건 늘었다(burst.txt). rpc-names.txt는 응답 순서만 보여 주므로 누락·중복이나 거래 횟수는 미확인이다.
- **TC-11 · 수정 전후** e6d1cd5a는 PauseRunManager.Enter가 일반 저장을 사용해 동시 이탈 2건에서 여전히 중복됐다. 83b35f9f의 PlayTimeBinder → TrackPlayTimeUseCase → PauseRunManager로 같은 시험을 진행해 6건 통과했다. 동시 이탈은 5000·10000ms 각 1회, 4초 뒤 이탈은 5000·9000·14000ms 각 1회였다.
- **TC-11 · 응답 대조** 83b35f9f의 임시 .NET 시계에서 첫 저장 응답을 복귀까지 지연했다. 5초 주기 → 9초 이탈 → 14초 정지 → 계속 후 5초 주기 → 2초 뒤 타이틀 저장으로 직렬화한 5·9·14·16초 본문을 순서대로 전달했다. 로컬 PGlite 63개 마이그레이션과 모의 세션에서 +1 강화 후 update_play_state 4회 동안 버전은 v2였다. check·resume 원문을 임시 .NET의 SaveScreenManager와 RunManager로 읽어 v3→4, 같은 회차·장비 ID·+1·1000G·에테르, 전체·실제·총 누계 증가 16000ms, 재개 1회를 확인했다. Play 로그를 재생한 시험이 아니며 미배포 저장 SQL은 제외했다.
- **TC-18 · 타이틀 연결** 임시 .NET에서 A 조회 중 로그아웃 → B 로그인 → A 성공 또는 늦은 401을 보냈다. dabf8fa의 요청 보호만으로는 TitleBinder에서 B를 다시 로그아웃했다. 68b44ff의 TitleBinder와 AccountView를 연결한 두 사례 모두 로그아웃 1회, 계정별 조회 1회, B 로그인 유지와 메뉴 복귀를 확인했다. 화면 요소와 인증·RPC는 대역이다.
- **QA08 · 같은 단계 장비의 교체 후 복원** [이전 화면](../../qa/full-run.md)의 991G·+1 두 자루는 외형만으로 구별할 수 없다. visual에 상세 교체 전 활성 A·첫 칸 B → 상세에서 교체 확정 후 B·A → 포커스 이탈·복귀 → Save → 같은 Play에서 Resume 직후 B·A 순으로 회차와 두 instance_id·강화 단계·골드·에테르를 대조하도록 전달했다. 하단 직접 교체나 같은 외형만으로 상세 경로와 ID 복원을 판정하지 않는다.
- **QA08 · 로컬 복원 검사** 기본 PGlite 63개와 CaseCheck의 모의 세션·request.cjs를 사용했다. 새 회차 → +1 판매(1011G) → 다시 +1을 첫 칸에 보관 → 활성 +1(991G) → swap_equipment를 실행했다. v6→7에서 B·A로 교체되고 콤보는 0이었다. 앞서 직렬화한 5·9·14·16초 누계(마지막 suspend) 반영 중 v7 유지, check v8 → resume v9에서 회차·장비 ID 두 개·슬롯·+1 두 자루·991G·0에테르 유지, 재개 1회였다. 원문 응답을 6c78fd6d의 저장·회차·장비 코드와 임시 .NET 대역으로 읽어 나머지 네 칸이 빈 것도 확인했다. 교체 요청을 같은 ID로 다시 보내도 응답과 저장이 같았다. 별도 실행에서 5초 표본만 재개 뒤에 전달해도 sync v10의 누계는 16초이고 B·A와 잔액은 유지됐다. 실제 상세 버튼·네트워크 지연을 재현한 결과는 아니다.
- **재개 조건** 기본 GameInstaller는 로그인부터 세션을 쓴다. 통합에서 별도 모의 인증과 PGlite 63개 마이그레이션을 연결한 f99e700d 후보를 visual에 전달했다. 이 경로에서 TC-11·17·18·23을 실제로 관찰한 범위만 판정한다. Play마다 대역이 초기화되므로 로그인 후 TC-04는 별도 이력 보존 환경이 필요하다. 대역의 update_play_state 로그는 응답 후에 찍히고 본문 구분과 성공 여부가 없다. 인증 만료와 일시 장애 자동 재시도도 이 환경으로는 판정할 수 없다. TC-01~03과 22는 가입 및 개발자 조작 제외로 보류한다. 판정표 9건은 미확인으로 유지한다.

### SAV-19·29 · TC-17 응답 유실 후 타이틀 재접속과 CORE-11 회차 교체

2026-12-24 · `400b3197` · Windows, .NET 10, NUnitLite 3.14. 임시 시험에서 Unity 시간 대기를 .NET 대기로 바꾸고 인증과 RPC를 대역으로 교체했다. 아래 세 경우 중 한 건 통과, 두 건 실패다.

- **타이틀 재접속 통과** 아래 QA08의 만석 판매 후 보관 표본을 재사용했다. v13에서 세 번째 칸 판매 후 보관을 요청하고 최초와 자동 재시도 세 번 모두 일시 오류를 반환했다. 네 호출의 요청 ID·본문이 같았고 수동 선택 대기 중 입력 잠금과 거래 전 상태가 유지됐다. 타이틀 복귀를 선택하자 중단 한 번 후 진행이 멈췄다. 새 모의 세션에서 확정 거래의 check → resume 응답을 전달하자 같은 회차 v16에서 961G·0에테르, 새 활성 장비와 세 번째 칸을 포함한 다섯 보관 ID가 일치했다. 입력이 풀렸고 추가 거래 호출은 없었다. 실제 서버의 확정 횟수와 손실 경고 화면은 이 시험으로 판정하지 않는다.
- **회차 교체 후 선택 두 건 수정 전후 대조** [SaveRaceTests](../../../Assets/01_Script/Tests/EditMode/SaveRaceTests.cs)의 판매 대역에서 첫 요청이 Unexpected로 실패한 뒤 수동 선택 **전에** 같은 세션 A v7을 B v1로 교체했다. 두 선택 모두 B v1 유지·중단 0회·판매 호출 총 1회를 기대했다. 재시도하면 A 판매 호출이 2회가 됐다. 타이틀 복귀를 선택하면 Interrupted가 1회 발생하며 B의 로컬 회차 ID와 버전이 모두 null이 됐다. 7593bac1의 GameRequestManager로 다시 실행해 두 선택 모두 B v1 유지·중단 0회·판매 호출 총 1회를 확인했다. 회차 교체는 RunVersion.Start로 주입했으며 실제 화면에서 이 순서가 가능한지와 서버 저장 영향은 미확인이다.

### SAV-29 · QA08 거래 직후 이탈과 재접속

- **기존 범위** #279는 같은 실행의 저장·이어하기와 시간 표본 지연을 확인했다. 이번에는 거래 직후 이탈 저장의 응답을 보류하고 새 세션으로 재접속한 뒤 완료했다. #279와 통합 보정이 포함된 dd4f0dcc의 EditMode 1306건 통과와 아래 별도 시험을 구분한다.
- **격리 Play 대조** 12월 23일 19:53 KST, 7ced9867, 1440×1080. visual이 상세 교체를 Esc로 취소하고 다시 확정했다. 중앙 Accept:6:3이 Details:18:2보다 앞이었다. Logs/visual-play/qa2-{confirm,swap,resume}.txt에서 distinct·runSame·balanceSame은 모두 true, swapped는 false → true → true였다. 활성과 첫 칸 모두 +1, 990G·0에테르였다. 포커스 이탈·복귀 → 계속 → Esc 저장 → 같은 Play의 이어하기 뒤에도 두 ID는 교체된 위치를 유지했다. swap_equipment 응답 로그는 교체와 재개 시점 모두 누적 1건이다. 하단 직접 교체와 별개이며 #287의 3f9eb71a와 공용 포인터 후속은 포함하지 않았다.
- **모의 세션 교체** 04b5fb30 기준 PGlite 63개와 CaseCheck의 모의 계정·요청 도구를 사용했다. 거래 직전 resume → 거래 확정 → 이전 세션의 시간 저장 → 같은 계정의 새 세션 초기화와 새 실행 ID로 check·resume → 이전 세션의 추가 쓰기 거절(SESSION_REPLACED) → 새 세션 저장 순서로 확인했다. 이전 세션이 보낸 쓰기는 당시 인증 정보로 검사했다. 저장 성공과 거절 모두 장비·재화·저장 버전을 바꾸지 않았다.
- **응답 순서 대조** 위 RPC 응답을 임시 .NET의 StorageManager·PlayTimeBinder·PlayTimeManager·RunManager에 연결했다. 거래 결과가 반영된 직후 포커스 이탈과 일시정지를 알리고 저장 응답을 보류했다. 재접속 후 새 주기 저장이 대기 중일 때 또는 성공한 다음에 이전 성공·세션 교체 거절을 각각 전달했다. 두 거래 × 두 응답 × 두 순서 8건 모두 새 세션과 입력이 유지됐다. 각 거래 호출 1회, 이탈·재접속 후 주기 저장 각 1회였다.

| 모의 거래 | 확정 직전 → 확정 → 재접속 버전 | 재접속과 지연 응답 후 대조 |
|---|---|---|
| +1 판매 후 다시 +1 보관, 활성 +1과 첫 칸 교체 | 7 → 8 → 10 | 활성 B·첫 칸 A의 ID와 나머지 빈칸 4개 유지. 991G·0에테르 유지. 앞선 판매 때문에 격리 Play와 시작 잔액이 다르다. |
| +1 다섯 칸 만석, 세 번째 칸 판매 후 활성 +1 보관 | 13 → 14 → 16 | 판매 장비 제외, 세 번째 칸에 직전 활성 ID, 새 활성 ID와 다른 네 칸 유지. 판매 후 보관 확정 1건, 950G → 961G·0에테르 유지. |

실제 Play에서 만석 판매 후 재접속과 늦은 응답의 순서는 미확인이다. 새 세션·응답 지연은 대역 결과이며 실제 인증 갱신이나 실서버 수신을 판정하지 않는다.

### SAV-29 · 만석 판매 후 같은 Play에서 이어하기

visual의 격리 Play 후보 7ced9867(1440×1080, #302 이전)에서 다섯 번째 칸 판매 후 보관을 누르면 추가 확인 없이 창이 닫혔다. 활성 +1이 다섯 번째 칸으로 이동하고 새 활성은 +0, 904G → 915G였다. 약 5초 뒤 포커스 이탈·복귀 → 계속 → 저장 → 이어하기 후에도 회차, 활성과 다섯 번째 칸의 장비 ID, 915G·0에테르가 일치했다. `store_equipment` 응답 로그는 누적 5 → 6이었다.

이어 다섯 칸 전체 판매 시 추가 확인 없이 982G와 빈 다섯 칸을 확인했다. `sell_equipment_batch` 응답 로그는 1건이었다. 근거는 `Logs/visual-play/qa2-{sellconfirm,sellresume,all,bulk}.txt`이다. 전송 횟수, 취소·재시도, 로그아웃 후 복원, #302 반영 화면은 이 기록으로 판정하지 않는다.

### SAV-19·29 · +99에서 타이틀 저장을 재시도한 뒤 새 회차 시작

ad84d4b1에 #304의 35b88395 TutorialManager를 조합한 임시 .NET 대역과 기본 PGlite 63개로 두 경우를 확인했다. #279의 로그인 교체와 달리 같은 세션을 유지했다. verify-reconnect.sql의 +99 표본(T01 완료)을 이어받아 T02·04·05·14가 복원된 A에서 타이틀 저장 실패 → 손실 경고 취소 → 다시 저장 → 10초 만료 → 손실 동의 → check → 새 회차 B 시작 → A 응답 전달 순으로 실행했다.

| A 재시도의 서버 처리 | B 시작 응답의 미완료 안내와 클라이언트 Queued | 지연 응답 전달 전후 |
| --- | --- | --- |
| B 시작 후 도착해 INVALID_GAME_STATE로 거절 | 비어 있음 | B 저장 행 불변, +0·1000G 유지 |
| B 시작 전에 저장하고 성공 응답만 지연 | T02·T04·T05·T14 | +0·1000G 유지 |

두 경우 모두 B의 회차·활성 장비 ID·저장 버전이 유지됐다. A의 저장 호출은 최초와 수동 재시도 두 번이며 B에서 PauseState.Playing, RequestStatus.Idle, SaveScreenState.Closed, 입력 잠금 해제를 확인했다. 두 번째 경우 T14는 B 시작 응답부터 들어 있었다. 실제 네트워크 전송 시각은 미확인이다.

**SAV-29 · T14 표시 기대 결과** 안내 이력은 계정 단위이므로 새 회차에서도 미완료 T14를 저장 이력의 `pending`에 유지한다. +0 화면에서는 T14를 숨기고 다른 안내를 막지 않는다. 다시 +99 장비가 최종 강화 대기 상태가 되면 T14를 한 번 표시한다. 닫으면 완료로 저장하고 이후 이어하기에서 다시 표시하지 않는다. #321 후보 c13d5eac의 `StoredFinalGuideWaitsForFinalEquipment`는 대기열의 보류와 해제를 다룬다. 실제 Play에서 표시·닫기와 재접속 후 완료 유지는 미확인이다.

### SAV-07 · 새 회차 규칙을 처음 받지 못한 경우

임시 .NET에서 RunManager와 MasterDataManager를 연결했다. A 재개 표본의 규칙 버전을 0.1.0으로 지정하고 B는 0.1.1로 두었다. A 두 번 이어하기 → 타이틀 조회 → B 신규 시작 응답 → 첫 B 규칙 조회만 빈 목록 반환 순으로 실행했다. 예외 후 플레이에 진입하지 않았고 메모리의 규칙은 A였다. B를 다시 시작하지 않고 check → resume으로 복구한 뒤 한 번 더 이어받았다.

규칙 요청 순서는 A 1회 → B 실패 1회 → B 성공 1회였고 신규 시작 호출은 총 1회였다. 마지막 이어하기에는 추가 조회가 없었다. 클라이언트의 재조회 경로만 확인했다. B 시작 전 서버의 교체 차단, 실제 재로그인 화면은 이 시험의 대상이 아니다.

### SAV-19·29 · 자동 판매 복귀와 강화 재시도

visual의 72d1cd62 격리 Play(1920×1080, #313 모의 사례)에서 확인했다. 근거 파일은 `Logs/visual-play/qa3-`로 시작한다.

| 사례 | 관찰 결과 | 로그 파일명 뒷부분 |
| --- | --- | --- |
| 자동 판매 후 이어하기 | +20 → +21, 1,000,000G − 67G + 1,550G = 1,001,483G. 이어하기 후 활성 +0, 보관 +10~14, 2에테르 유지. 회차·활성·보관·잔액 비교가 모두 일치했다. | `autoinput.txt`, `autoret.txt` |
| 전체 선택 후 일괄 판매 | 1,001,483G + 1,429G = 1,002,912G. 다시 저장하고 이어받은 뒤에도 1,002,912G·2에테르였다. 일괄 판매 응답 로그는 1건이었다. | `batch.txt` |
| 자동 판매 목표 +99 | +98 → +99, 비용 113,889G, 잔액 99,886,111G. 자동 판매는 paused, 판매액은 null이었다. 다섯 칸 유지와 수동 판매 경고 취소까지 관찰했다. 이 사례의 재접속은 미확인이다. | `targetinput.txt`, `target99.txt` |
| 강화 처리 전 차단 | 20:14:12·13·15·19에 각각 차단됐다. 재시도와 타이틀 버튼이 나타났을 때 1,000,000G였다. 수동 재시도 후 +40 → +41, 999,547G였다. | `beforeinput.txt`, `lost4.txt`, `retried.txt` |
| 강화 처리 후 응답 유실 | 20:14:47 응답 유실 후 20:14:48 성공 응답에서 +40 → +41, 비용 453G, 잔액 999,547G였다. | `afterinput.txt`, `restored.txt` |

두 재시도 모두 잔액 차이는 강화 한 번의 비용과 같았다. 로그의 초 단위 시각과 화면 잔액으로 요청 ID·본문 동일성, 실서버 처리 횟수 또는 실제 로그아웃 후 복원까지 판정하지 않는다.

## 다른 작업표에서 맡는 항목

내용이 겹쳐 한 곳으로 합쳤다. 아래 번호의 내용은 오른쪽 항목의 조건에 있다.

- SAV-11 → [CORE-09a](../currency/tasks.md)
- SAV-15 → [CORE-10](../currency/tasks.md)
- SAV-16 → [CORE-13](../currency/tasks.md)
- SAV-17 → [CORE-13](../currency/tasks.md)
- SAV-18 → [CORE-13](../currency/tasks.md)
- SAV-20 → [CORE-11](../currency/tasks.md)
- SAV-21 → [CORE-10](../currency/tasks.md)
- SAV-22 → [CORE-10](../currency/tasks.md)
- SAV-23 → [FLW-11](../game-flow/tasks.md)
- SAV-24 → [FLW-27](../game-flow/tasks.md)
- SAV-25 → [CORE-14](../currency/tasks.md)
- SAV-26 → [CORE-14](../currency/tasks.md)
- SAV-28 → [CORE-12](../currency/tasks.md)
