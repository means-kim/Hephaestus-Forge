# 플레이 데이터 수집 이벤트 명세서

> 원본: https://app.notion.com/p/43eb823fa210809894b2fcdadd15fc58 (Notion, 2026-12-22 기준)

# LOG-01. 플레이 데이터 수집 이벤트 명세서

## 1. 수집 목적

- 게임 밸런스 검증
- 강화 확률 검증
- 경제 구조 분석
- 플레이 진행 단계 분석
- 플레이어 이탈 구간 분석
- 네트워크 성능 검증
- QA 결과 및 개선 전후 비교

## 2. 공통 이벤트 정보

| 필드 | 설명 |
| --- | --- |
| event\_id | 이벤트 고유 ID |
| analytics\_player\_id | 플레이어 분석 ID |
| run\_id | 개별 플레이 ID |
| event\_sequence | 이벤트 발생 순번 |
| event\_type | 이벤트 종류 |
| event\_source | 발생 위치 |
| occurred\_at | 발생 시각 |
| elapsed\_ms | 전체 진행 시간 |
| active\_ms | 실제 플레이 시간 |
| game\_version | 게임 버전 |
| balance\_version | 밸런스 버전 |
| test\_round | 테스트 회차 |
| test\_group | 테스트 그룹 |
| is\_test | 개발 테스트 여부 |

게임 버전과 테스트 분류 정보는 연결된 플레이 기록에서 조회할 수 있다.

## 3. 게임 진행 이벤트

| 이벤트명 | 발생 조건 | 주요 데이터 |
| --- | --- | --- |
| run\_start | 새 게임 시작 | 시작 재화, 도감, 영구 성장 |
| run\_resume | 이어하기 | 이어하기 횟수 |
| run\_suspend | 저장 후 중단 | 진행 상태 |
| run\_abandon | 자발적 포기 | 강화 단계, 재화 |
| run\_game\_over | 게임 오버 | 종료 원인, 회생 상태 |
| run\_clear | +100 달성 | 클리어 시간 |
| run\_end | 플레이 종료 | 통계 및 최종 상태 |
| run\_interrupted | 비정상 중단 감지 | 마지막 활동 |
| run\_restarted | 다시 도전 | 이전 플레이 ID |

## 4. 강화 이벤트

| 이벤트명 | 발생 조건 |
| --- | --- |
| enhance\_attempt | 강화 판정 실행 |
| enhance\_blocked | 강화 입력 차단 |
| enhance\_success | 일반 성공 |
| enhance\_great\_success | 대성공 |
| enhance\_failure | 일반 실패 |
| enhance\_slip | 미끄러짐 |
| enhance\_great\_failure | 대실패 |
| enhance\_destroyed | 실제 파괴 |
| destruction\_protected | 파괴 방어 |
| level\_drop\_protected | 단계 하락 방어 |
| equipment\_evolved | 장비 진화 |
| milestone\_reached | 주요 강화 구간 도달 |
| final\_charge\_start | 최종 홀드 시작 |
| final\_charge\_cancel | 최종 홀드 취소 |
| final\_attempt | 최종 강화 판정 |

강화 성공과 실패에 대한 결과 이벤트는 enhancement\_logs의 결과값을 통해 파생할 수 있다.

동일 강화 행동을 중복 집계하지 않는다.

### 개별 강화 수집 항목

- 장비 고유 ID 및 종류
- 강화 순번
- 이전 및 이후 단계
- 실제 변화량
- 시작 강화 단계
- 강화 이전 및 이후 골드
- 기본 비용 및 실제 비용
- 무료 강화 여부 및 원인
- 콤보 변화
- 최초 판정과 최종 결과
- 방어 발생 여부
- 기본 확률 6종
- 최종 적용 확률 6종
- 유물 및 시너지 확률 변화량
- 버프 확률 변화량
- 확률 상한 및 하한 적용 여부
- 보유 효과 및 실제 발동 효과
- 성공 및 대성공 보장 여부
- 튜토리얼 보정 여부
- 강화 입력 간격
- 요청 응답 시간

## 5. 장비 및 보관함 이벤트

| 이벤트명 | 주요 데이터 |
| --- | --- |
| equipment\_sell | 판매 단계, 가격, 소요 비용 |
| equipment\_batch\_sell | 판매 수량, 총 판매 가격 |
| equipment\_auto\_sell | 자동 판매 원인 |
| equipment\_store | 보관 장비 및 슬롯 |
| equipment\_swap | 이전 및 교체 장비 |
| inventory\_open | 진입 시각 |
| inventory\_close | 체류 시간 |
| inventory\_full | 보관함 최대 수용량 도달 |
| target\_set | 설정 목표 단계 |
| target\_reached | 목표 달성 |
| target\_auto\_store | 자동 보관 |
| target\_99\_protected | +99 자동 판매 방지 |

## 6. 재화 이벤트

| 이벤트명 | 발생 조건 |
| --- | --- |
| gold\_earned | 골드 획득 |
| gold\_spent | 골드 소모 |
| ether\_earned | 에테르 획득 |
| ether\_spent | 에테르 소모 |
| currency\_refund | 재화 환급 |
| gold\_insufficient | 골드 부족 |
| recovery\_available | 회생 가능 |
| recovery\_success | 강화 재개 |

변경 전 수량, 변화량, 변경 후 수량 및 원본 행동 ID를 기록한다.

## 7. 상점 이벤트

- shop\_open
- shop\_close
- shop\_generated
- shop\_refresh
- shop\_free\_refresh
- shop\_lock
- shop\_unlock
- shop\_exit\_without\_purchase

### 수집 데이터

- 등장 상품 목록
- 상품 슬롯
- 상품 등급
- 구매 가격
- 적용 등장 확률
- 상품 생성 원인
- 잠금 유지 시간
- 이용 시간
- 진입 및 종료 에테르

## 8. 유물 이벤트

- relic\_purchase
- relic\_remove
- relic\_move
- relic\_trigger
- relic\_amplified
- relic\_charge\_changed

### 수집 데이터

- 유물 ID 및 등급
- 구매 순서
- 구매 당시 강화 단계
- 구매 당시 최고 강화 단계
- 획득 이후 보유 시간
- 제거 및 위치 변경
- 발동 횟수
- 절약한 골드
- 추가 획득 골드
- 추가 강화 단계
- 파괴 방어 횟수
- 엔딩 당시 보유 여부

## 9. 유물 시너지 이벤트

- synergy\_discovered
- synergy\_activated
- synergy\_deactivated
- synergy\_triggered

### 수집 데이터

- 구성 유물
- 최초 발견 및 활성화 시점
- 활성화 강화 단계
- 구성 유물 구매 순서
- 활성 및 비활성 상태
- 활성화 누적 시간
- 실제 효과 기여량
- 동시 활성화 조합
- 엔딩 당시 활성 여부

## 10. 장비 파괴 및 복구 이벤트

- destruction\_occurred
- recovery\_50
- recovery\_80
- recovery\_100
- recovery\_interrupted

### 복구 목표

50% 목표 = 파괴 단계 × 0.5의 내림값

80% 목표 = 파괴 단계 × 0.8의 내림값

100% 목표 = 파괴 당시 강화 단계

### 기록 항목

- 파괴 당시 장비 및 등급
- 파괴 당시 최고 강화 단계
- 보유 골드 및 에테르
- 활성 유물, 시너지 및 버프
- 지급된 파괴 보상
- 계승 단계
- 첫 재강화 시간
- 목표별 복구 도달 시간
- 강화 횟수
- 골드 소모량
- 재파괴 횟수
- 종료 및 게임 오버 여부

기준 단계 50% 및 80% 내림 처리는 측정용 구현 기준안이다.

복구에 도달하지 못한 기록은 0초로 처리하지 않는다.

## 11. 버프 이벤트

- buff\_acquired
- buff\_triggered
- buff\_consumed
- buff\_expired
- buff\_removed

### 수집 데이터

- 버프 ID 및 레벨
- 획득 시점
- 최초 지급 횟수 및 시간
- 실제 사용 횟수 및 시간
- 미사용 횟수 및 시간
- 종료 원인
- 영구 성장 적용 여부
- 추가 강화 기여량
- 방어 성공 횟수
- 적용 중 대성공 및 최고 강화 단계

## 12. 도감 이벤트

- codex\_open
- codex\_close
- codex\_discovered
- codex\_registered
- codex\_content\_viewed
- codex\_category\_completed
- codex\_completed
- permanent\_bonus\_updated
- buff\_level\_recorded

### 수집 데이터

- 콘텐츠 ID
- 등록 및 발견 시각
- 최초 등록 플레이 회차
- 카테고리 수집률
- 전체 수집률
- 완성 소요 시간
- 열람 횟수 및 체류 시간
- 영구 성장 변화량
- 버프 레벨 획득 기록

## 13. 튜토리얼 이벤트

- tutorial\_start
- tutorial\_step\_shown
- tutorial\_step\_completed
- tutorial\_skip
- tutorial\_completed
- tutorial\_help\_open
- tutorial\_invalid\_input

### 주요 분석 항목

- 최초 강화 소요 시간
- 최초 판매 소요 시간
- 최초 상점 진입 시간
- 최초 유물 구매 시간
- 단계별 안내 시간
- 튜토리얼 중단 단계
- 도움말 재확인 횟수

## 14. UI 및 조작 이벤트

- screen\_open
- screen\_close
- mouse\_enhance
- keyboard\_enhance
- shortcut\_used
- input\_blocked
- final\_charge\_cancel
- pause
- resume
- return\_title
- presentation\_skip
- browser\_inactive
- browser\_active

전체 버튼의 무차별 클릭 기록과 마우스 이동 경로는 수집하지 않는다.

## 15. 네트워크 및 오류 이벤트

- request\_sent
- request\_completed
- request\_failed
- request\_timeout
- request\_retried
- session\_refreshed
- save\_version\_conflict
- state\_resynchronized
- connection\_lost
- connection\_restored
- game\_error

요청 ID를 사용하여 강화 기록과 네트워크 성능 기록을 연결한다.

분석 로그 전송 자체가 반복적인 로그 전송을 생성하지 않도록 처리한다.

## 16. 전송 정책

- 서버 판정 결과는 서버에서 직접 기록
- 클라이언트 전용 이벤트는 30건 단위 전송
- 주요 종료 및 중단 시 잔여 기록 전송 시도
- 이벤트 ID를 활용한 중복 방지
- 네트워크 장애 시 임시 보관
- 선택적 분석 미참여 시 분석 이벤트 수집 중단

## 17. 데이터 활용 및 삭제

- 개발자 테스트 플레이는 별도 구분
- 원본 분석 기록은 테스트 종료 이후 30일 보관
- 보관 기간 만료 이후 원본 기록 삭제
- 개인을 식별하기 어려운 통계 자료만 장기 보관
