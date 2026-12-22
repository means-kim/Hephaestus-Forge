# 데이터베이스 설계 및 테이블 명세서

> 원본: https://app.notion.com/p/43eb823fa21080258f1cff099fd486a7 (Notion, 2026-12-22 기준)

# DB-01. 데이터베이스 설계 및 테이블 명세서

## 0. 문서 정보

| 항목 | 내용 |
| --- | --- |
| 프로젝트 | 헤파이스토스의 대장간 |
| 버전 | v1.0 |
| 데이터베이스 | Supabase PostgreSQL |
| 테이블 수 | 20개 |
| 작성일 | 2026.12.22 |
| 구현 상태 | 미구현 |

## 1. 공통 설계 규칙

- 영어 snake\_case 사용
- 데이터베이스 시간은 UTC 기준
- 클라이언트 표시는 대한민국 시간 기준
- 골드는 BIGINT
- 에테르는 INTEGER
- 강화 단계는 SMALLINT
- 확률은 NUMERIC
- 시간 기록은 BIGINT 밀리초
- 복합 상태는 JSONB
- 플레이어 및 플레이 ID는 UUID
- 대량 로그의 기본키는 BIGINT
- 이벤트 중복 방지 ID는 UUID
- 필수 컬럼은 NOT NULL 적용
- 생성 시각은 서버에서 자동 기록
- 자원 및 강화 단계 범위 검사 적용

표기 규칙

- PK 기본키
- FK 외래키
- UQ 고유 제약조건
- NN 필수 입력
- NULL 선택 입력
- DEFAULT 기본값
- CHECK 값 범위 검사

NULL로 명시한 컬럼을 제외한 필수 데이터는 NN을 기본으로 한다.

## 2. 전체 테이블 목록

| 번호 | 테이블 | 목적 |
| --- | --- | --- |
| 01 | profiles | 계정 기본 정보 |
| 02 | player\_progress | 영구 진행 상태 |
| 03 | codex\_entries | 도감 기록 |
| 04 | player\_statistics | 개인 누적 통계 |
| 05 | analytics\_preferences | 분석 참여 설정 |
| 06 | game\_runs | 개별 플레이 |
| 07 | game\_saves | 현재 게임 저장 |
| 08 | save\_backups | 직전 정상 백업 |
| 09 | processed\_requests | 중복 요청 방지 |
| 10 | active\_sessions | 활성 세션 |
| 11 | game\_versions | 게임 버전 |
| 12 | balance\_versions | 밸런스 버전 |
| 13 | balance\_rules | 밸런스 데이터 |
| 14 | enhancement\_logs | 강화 분석 |
| 15 | sale\_logs | 장비 판매 분석 |
| 16 | currency\_logs | 재화 분석 |
| 17 | destruction\_logs | 파괴 및 복구 분석 |
| 18 | game\_events | 일반 행동 분석 |
| 19 | network\_logs | 네트워크 분석 |
| 20 | error\_logs | 오류 분석 |

## 3. profiles

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| player\_id | UUID | PK, FK auth.users |
| login\_id | TEXT | UQ, 4\~16자 |
| analytics\_player\_id | UUID | UQ |
| is\_developer | BOOLEAN | DEFAULT FALSE |
| created\_at | TIMESTAMPTZ | 생성 시간 |
| last\_login\_at | TIMESTAMPTZ | NULL |
| updated\_at | TIMESTAMPTZ | 수정 시간 |

개발자 권한은 일반 플레이어가 변경할 수 없다.

## 4. player\_progress

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| player\_id | UUID | PK, FK profiles |
| tutorial\_state | JSONB | DEFAULT \{\} |
| presentation\_state | JSONB | DEFAULT \{\} |
| completed\_categories | JSONB | DEFAULT \[\] |
| is\_codex\_complete | BOOLEAN | DEFAULT FALSE |
| last\_codex\_category | TEXT | NULL |
| target\_level | SMALLINT | NULL, 1\~99 |
| target\_enabled | BOOLEAN | DEFAULT FALSE |
| updated\_at | TIMESTAMPTZ | 수정 시간 |

## 5. codex\_entries

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| entry\_id | BIGINT | PK |
| player\_id | UUID | FK profiles |
| category | TEXT | 콘텐츠 분류 |
| content\_id | TEXT | 콘텐츠 ID |
| status | TEXT | discovered 또는 registered |
| highest\_level | SMALLINT | NULL, 1\~5 |
| acquired\_levels | JSONB | DEFAULT \[\] |
| is\_new | BOOLEAN | DEFAULT FALSE |
| updated\_at | TIMESTAMPTZ | 수정 시간 |

고유 조건은 player\_id와 content\_id의 조합이다.

콘텐츠를 처음 발견하거나 등록한 시점에 행을 생성한다.

## 6. player\_statistics

| 컬럼 | 자료형 | 기본값 |
| --- | --- | --- |
| player\_id | UUID | PK, FK profiles |
| total\_runs | BIGINT | 0 |
| total\_play\_ms | BIGINT | 0 |
| total\_attempts | BIGINT | 0 |
| total\_destructions | BIGINT | 0 |
| total\_game\_overs | INTEGER | 0 |
| total\_abandons | INTEGER | 0 |
| total\_clears | INTEGER | 0 |
| highest\_level | SMALLINT | 0 |
| highest\_sale\_price | BIGINT | 0 |
| max\_combo | INTEGER | 0 |
| fastest\_clear\_ms | BIGINT | NULL |
| updated\_at | TIMESTAMPTZ | 수정 시간 |

완료된 플레이의 통계는 중복 없이 한 번만 반영한다.

## 7. analytics\_preferences

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| player\_id | UUID | PK, FK profiles |
| participation\_status | TEXT | pending, accepted, declined |
| notice\_version | TEXT | 안내문 버전 |
| selected\_at | TIMESTAMPTZ | NULL |
| updated\_at | TIMESTAMPTZ | 수정 시간 |

초기 상태는 pending이다.

참여 선택이 완료되기 전에는 선택적 분석 데이터를 생성하지 않는다.

## 8. game\_runs

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| run\_id | UUID | PK |
| player\_id | UUID | FK profiles |
| game\_version\_id | TEXT | FK game\_versions |
| balance\_version\_id | TEXT | FK balance\_versions |
| test\_round | INTEGER | NULL |
| test\_group | TEXT | NULL |
| is\_test | BOOLEAN | DEFAULT FALSE |
| status | TEXT | 진행 상태 |
| end\_reason | TEXT | NULL |
| started\_at | TIMESTAMPTZ | 시작 시간 |
| ended\_at | TIMESTAMPTZ | NULL |
| elapsed\_ms | BIGINT | DEFAULT 0 |
| active\_ms | BIGINT | DEFAULT 0 |
| clear\_ms | BIGINT | NULL |
| initial\_state | JSONB | 시작 상태 |
| final\_state | JSONB | NULL |
| run\_statistics | JSONB | DEFAULT \{\} |
| resume\_count | INTEGER | DEFAULT 0 |
| statistics\_applied | BOOLEAN | DEFAULT FALSE |

계정당 진행 중인 플레이는 최대 1개로 제한한다.

분석 참여 여부와 관계없이 필수 게임 저장에 필요한 최소 정보만 유지한다.

## 9. game\_saves

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| player\_id | UUID | PK, FK profiles |
| run\_id | UUID | UQ, FK game\_runs |
| save\_version | BIGINT | DEFAULT 1 |
| schema\_version | INTEGER | 저장 구조 버전 |
| game\_state | TEXT | 현재 상태 |
| current\_gold | BIGINT | 0\~99,999,999,999 |
| current\_ether | INTEGER | 0\~999 |
| current\_level | SMALLINT | 0\~100 |
| highest\_level | SMALLINT | 0\~100 |
| current\_combo | INTEGER | 0 이상 |
| forge\_stage | SMALLINT | 1\~8 |
| equipment\_state | JSONB | 현재 장비 |
| inventory\_state | JSONB | 보관함 |
| relic\_state | JSONB | 장착 유물 |
| destruction\_buffs | JSONB | 파괴 버프 |
| pending\_effects | JSONB | 대기 효과 |
| shop\_state | JSONB | 현재 상점 |
| play\_state | JSONB | 시간 및 진행 정보 |
| ending\_phase | TEXT | NULL |
| updated\_at | TIMESTAMPTZ | 수정 시간 |

current\_level과 highest\_level의 일관성을 검사한다.

보관함 및 유물 슬롯은 각각 최대 5개로 제한한다.

### equipment\_state 내부 구조 예시

\{<br />"instance\_id": "장비 UUID",<br />"equipment\_id": "E11",<br />"initial\_level": 0,<br />"current\_level": 52,<br />"used\_effects": \[\]<br />\}

### inventory\_state 내부 구조 예시

\[<br />\{<br />"slot": 1,<br />"instance\_id": "장비 UUID",<br />"equipment\_id": "E07",<br />"initial\_level": 0,<br />"current\_level": 32,<br />"stored\_order": 1,<br />"used\_effects": \[\]<br />\}<br />\]

### relic\_state 내부 구조 예시

\[<br />\{<br />"slot": 1,<br />"relic\_id": "R11",<br />"remaining\_uses": 3,<br />"charge\_count": 0,<br />"accumulated\_value": 0<br />\}<br />\]

### shop\_state 내부 구조 예시

\{<br />"products": \[<br />\{<br />"slot": 1,<br />"relic\_id": "R01",<br />"purchased": false,<br />"locked": true<br />\}<br />\],<br />"free\_refresh\_remaining": 1,<br />"refresh\_count": 3<br />\}

실제 장비 및 현재 강화 단계 정보가 중복되는 경우 서버의 기준 컬럼을 우선하고 일관성을 검사한다.

## 10. save\_backups

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| player\_id | UUID | PK, FK profiles |
| run\_id | UUID | FK game\_runs |
| save\_version | BIGINT | 백업 버전 |
| snapshot | JSONB | 직전 정상 상태 |
| created\_at | TIMESTAMPTZ | 백업 시각 |

계정당 직전 정상 백업 1개를 보관한다.

## 11. processed\_requests

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| request\_id | UUID | PK |
| player\_id | UUID | FK profiles |
| run\_id | UUID | NULL, FK game\_runs |
| request\_type | TEXT | 요청 종류 |
| request\_fingerprint | TEXT | 요청 내용 일치 확인 |
| response\_data | JSONB | 확정 결과 |
| save\_version | BIGINT | NULL |
| processed\_at | TIMESTAMPTZ | 처리 완료 시각 |

동일 ID의 다른 요청은 거부한다.

## 12. active\_sessions

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| player\_id | UUID | PK, FK profiles |
| session\_id | UUID | UQ |
| session\_version | BIGINT | 세션 버전 |
| created\_at | TIMESTAMPTZ | 생성 시각 |
| last\_active\_at | TIMESTAMPTZ | 마지막 활동 |

새로운 로그인 세션이 생성되면 이전 세션의 상태 변경 요청을 차단한다.

## 13. game\_versions

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| version\_id | TEXT | PK |
| schema\_version | INTEGER | 저장 구조 버전 |
| description | TEXT | 변경 설명 |
| is\_active | BOOLEAN | 사용 가능 여부 |
| released\_at | TIMESTAMPTZ | 출시 시각 |

## 14. balance\_versions

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| balance\_version\_id | TEXT | PK |
| previous\_version\_id | TEXT | NULL |
| change\_reason | TEXT | 변경 사유 |
| change\_summary | JSONB | 변경 내역 |
| is\_active | BOOLEAN | 현재 적용 여부 |
| created\_at | TIMESTAMPTZ | 생성 시각 |

새로운 게임에 적용되는 활성 밸런스 버전은 하나만 유지한다.

## 15. balance\_rules

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| rule\_id | BIGINT | PK |
| balance\_version\_id | TEXT | FK balance\_versions |
| system\_type | TEXT | 시스템 분류 |
| content\_id | TEXT | 콘텐츠 식별자 |
| rule\_level | INTEGER | 기본 0 |
| rule\_data | JSONB | 세부 규칙 |
| created\_at | TIMESTAMPTZ | 생성 시각 |

고유 조건은 balance\_version\_id, system\_type, content\_id, rule\_level의 조합이다.

### 관리 대상

- enhancement
- equipment
- sale
- currency
- relic
- synergy
- buff
- shop
- codex
- game\_start
- input

## 16. 분석 로그 공통 컬럼

DB-14부터 DB-20까지의 분석 테이블은 필요한 범위에서 다음 공통 컬럼을 사용한다.

| 컬럼 | 자료형 | 조건 |
| --- | --- | --- |
| log\_id | BIGINT | PK |
| event\_id | UUID | UQ |
| analytics\_player\_id | UUID | 분석용 식별자 |
| run\_id | UUID | 플레이 ID |
| event\_sequence | BIGINT | 발생 순번 |
| event\_source | TEXT | client 또는 server |
| occurred\_at | TIMESTAMPTZ | 발생 시각 |
| elapsed\_ms | BIGINT | 전체 시간 |
| active\_ms | BIGINT | 실제 시간 |
| is\_test | BOOLEAN | 테스트 여부 |
| created\_at | TIMESTAMPTZ | 서버 기록 시각 |

로그인 이전 오류에는 플레이 및 분석 식별자가 없을 수 있다.

버전 및 테스트 그룹은 game\_runs와 연결하여 조회한다.

원본 분석 데이터와 필수 게임 진행 데이터의 보관 기간이 달라질 수 있으므로 삭제 시 참조 관계를 별도로 관리한다.

## 17. enhancement\_logs

공통 컬럼과 다음 컬럼을 사용한다.

| 컬럼 | 자료형 |
| --- | --- |
| request\_id | UUID |
| attempt\_number | BIGINT |
| equipment\_instance\_id | UUID |
| equipment\_id | TEXT |
| initial\_level | SMALLINT |
| level\_before | SMALLINT |
| level\_after | SMALLINT |
| level\_delta | SMALLINT |
| gold\_before | BIGINT |
| gold\_after | BIGINT |
| base\_cost | BIGINT |
| actual\_cost | BIGINT |
| is\_free | BOOLEAN |
| free\_source | TEXT |
| combo\_before | INTEGER |
| combo\_after | INTEGER |
| initial\_result | TEXT |
| final\_result | TEXT |
| destruction\_protected | BOOLEAN |
| drop\_protected | BOOLEAN |
| is\_final | BOOLEAN |
| is\_tutorial | BOOLEAN |
| highest\_level | SMALLINT |
| input\_interval\_ms | BIGINT |
| base\_probabilities | JSONB |
| final\_probabilities | JSONB |
| active\_effects | JSONB |
| triggered\_effects | JSONB |
| probability\_modifiers | JSONB |

적용되지 않는 조건부 항목은 NULL을 허용한다.

네트워크 응답 시간은 request\_id로 network\_logs와 연결한다.

## 18. sale\_logs

| 컬럼 | 자료형 |
| --- | --- |
| equipment\_instance\_id | UUID |
| equipment\_id | TEXT |
| sale\_level | SMALLINT |
| equipment\_grade | TEXT |
| initial\_level | SMALLINT |
| equipment\_lifetime\_ms | BIGINT |
| equipment\_attempts | BIGINT |
| equipment\_total\_cost | BIGINT |
| base\_price | BIGINT |
| final\_price | BIGINT |
| bonus\_data | JSONB |
| ether\_earned | INTEGER |
| gold\_before | BIGINT |
| gold\_after | BIGINT |
| sale\_source | TEXT |
| batch\_id | UUID |
| is\_auto | BOOLEAN |
| is\_batch | BOOLEAN |
| has\_reward | BOOLEAN |

## 19. currency\_logs

| 컬럼 | 자료형 |
| --- | --- |
| source\_event\_id | UUID |
| currency\_type | TEXT |
| change\_type | TEXT |
| amount\_before | BIGINT |
| delta\_amount | BIGINT |
| amount\_after | BIGINT |
| source\_system | TEXT |
| source\_content\_id | TEXT |

변경 전 수량과 변화량, 변경 후 수량의 일관성을 검사한다.

재화 상한으로 소실된 수량은 별도로 구분한다.

## 20. destruction\_logs

| 컬럼 | 자료형 |
| --- | --- |
| equipment\_instance\_id | UUID |
| destroyed\_level | SMALLINT |
| equipment\_grade | TEXT |
| highest\_level | SMALLINT |
| gold\_at\_destruction | BIGINT |
| ether\_at\_destruction | INTEGER |
| active\_relics | JSONB |
| active\_synergies | JSONB |
| previous\_buffs | JSONB |
| reward\_buffs | JSONB |
| new\_initial\_level | SMALLINT |
| inherited | BOOLEAN |
| first\_retry\_ms | BIGINT |
| recovery\_50\_ms | BIGINT |
| recovery\_80\_ms | BIGINT |
| recovery\_100\_ms | BIGINT |
| recovery\_attempts | BIGINT |
| recovery\_gold\_cost | BIGINT |
| recovery\_details | JSONB |
| repeated\_destructions | INTEGER |
| recovery\_status | TEXT |

아직 도달하지 못한 복구 기록은 NULL로 관리한다.

각 장비 파괴는 독립적인 복구 기록을 생성한다.

## 21. game\_events

| 컬럼 | 자료형 |
| --- | --- |
| event\_type | TEXT |
| system\_type | TEXT |
| content\_id | TEXT |
| request\_id | UUID |
| event\_data | JSONB |

상점, 유물, 시너지, 버프, 보관함, 도감, 튜토리얼 및 UI 이벤트를 관리한다.

## 22. network\_logs

| 컬럼 | 자료형 |
| --- | --- |
| request\_id | UUID |
| request\_type | TEXT |
| attempt\_index | INTEGER |
| sent\_at | TIMESTAMPTZ |
| received\_at | TIMESTAMPTZ |
| latency\_ms | BIGINT |
| response\_code | INTEGER |
| is\_success | BOOLEAN |
| is\_timeout | BOOLEAN |
| retry\_count | INTEGER |
| input\_block\_ms | BIGINT |
| error\_type | TEXT |

응답이 없는 요청은 received\_at 및 response\_code에 NULL을 허용한다.

## 23. error\_logs

| 컬럼 | 자료형 |
| --- | --- |
| request\_id | UUID |
| system\_type | TEXT |
| game\_state | TEXT |
| current\_level | SMALLINT |
| error\_type | TEXT |
| error\_message | TEXT |
| response\_code | INTEGER |
| network\_state | TEXT |
| stack\_trace | TEXT |
| previous\_action | TEXT |
| build\_type | TEXT |

비밀번호, 인증 토큰, 내부 인증 식별자 등 불필요한 민감 정보가 포함되지 않도록 처리한다.

## 24. 주요 인덱스

| 대상 | 인덱스 기준 |
| --- | --- |
| profiles | login\_id |
| codex\_entries | player\_id, content\_id |
| game\_runs | player\_id, started\_at |
| game\_runs | balance\_version\_id, test\_round |
| game\_saves | run\_id |
| processed\_requests | player\_id, processed\_at |
| balance\_rules | balance\_version\_id, system\_type, content\_id |
| enhancement\_logs | run\_id, attempt\_number |
| enhancement\_logs | level\_before, initial\_result |
| sale\_logs | run\_id, sale\_level |
| currency\_logs | run\_id, currency\_type |
| destruction\_logs | run\_id, destroyed\_level |
| game\_events | run\_id, event\_type |
| network\_logs | request\_id, attempt\_index |
| error\_logs | occurred\_at, error\_type |

실제 인덱스는 조회 패턴과 성능 테스트 결과에 따라 조정한다.

## 25. RLS 및 접근 권한

| 대상 | 일반 플레이어 권한 |
| --- | --- |
| profiles | 본인 공개 범위 조회 |
| player\_progress | 본인 조회 및 검증된 변경 |
| codex\_entries | 본인 조회 |
| player\_statistics | 본인 조회 |
| analytics\_preferences | 본인 참여 설정 변경 |
| game\_runs | 본인 게임 기록 제한 조회 |
| game\_saves | 본인 게임 RPC를 통한 접근 |
| save\_backups | 직접 접근 금지 |
| processed\_requests | 직접 접근 금지 |
| active\_sessions | 서버 검증을 통한 접근 |
| game\_versions | 공개 버전 조회 |
| balance\_versions | 공개 버전 조회 |
| balance\_rules | 게임에 필요한 범위 조회 |
| 분석 로그 | 직접 조회 및 임의 수정 금지 |
| 분석 이벤트 | 검증된 등록 요청 허용 |

클라이언트에 관리자 권한 키를 포함하지 않는다.

공개 스키마의 테이블에는 접근 권한과 RLS를 함께 설정한다.

서버 함수 내부에서 호출자의 인증 및 데이터 소유권을 검사한다.

## 26. 테이블 생성 순서

1. game\_versions
2. balance\_versions
3. balance\_rules
4. profiles
5. player\_progress
6. codex\_entries
7. player\_statistics
8. analytics\_preferences
9. game\_runs
10. game\_saves
11. save\_backups
12. active\_sessions
13. processed\_requests
14. enhancement\_logs
15. sale\_logs
16. currency\_logs
17. destruction\_logs
18. game\_events
19. network\_logs
20. error\_logs

이후 인덱스, 접근 권한, RLS, RPC 함수 순서로 구현한다.

## 27. 데이터 삭제 정책

- 신규 게임 시작 시 이전 현재 저장 상태를 교체한다.
- 완료된 플레이의 필수 통계는 유지한다.
- 게임 초기화 시 개인 진행 데이터와 백업을 초기화한다.
- 개발자 분석 원본 데이터는 별도 보관 정책에 따라 관리한다.
- 테스트 종료 후 30일이 지나면 원본 분석 데이터를 삭제한다.
- 분석 데이터의 삭제로 게임 진행 데이터가 삭제되지 않도록 한다.
