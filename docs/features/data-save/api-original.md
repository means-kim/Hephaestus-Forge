# Supabase RPC 및 통신 명세서

> 원본: https://app.notion.com/p/43eb823fa21080ed9fade4bee6074e20 (Notion, 2026-12-22 기준)

# API-01. Supabase RPC 및 통신 명세서

## 1. 기본 정책

- Unity WebGL과 Supabase 직접 통신
- HTTPS 기반 JSON 요청 및 응답
- 인증된 사용자의 게임 상태 소유권 검사
- 모든 상태 변경 요청에 request\_id 적용
- 저장 버전 기반 동시성 검사
- 상태 변경 결과 서버 확정
- 재시도 시 동일 요청 ID 유지

## 2. 공통 요청 데이터

| 필드 | 자료형 | 설명 |
| --- | --- | --- |
| request\_id | UUID | 요청 고유 ID |
| run\_id | UUID | 현재 플레이 ID |
| session\_id | UUID | 현재 게임 세션 |
| expected\_version | BIGINT | 예상 저장 버전 |
| payload | JSON | 요청별 추가 데이터 |

새 게임 생성 등 기존 플레이가 없는 요청은 run\_id를 생략할 수 있다.

플레이어 신원은 인증 세션을 기준으로 서버에서 확인한다.

## 3. 공통 응답 데이터

| 필드 | 자료형 | 설명 |
| --- | --- | --- |
| success | BOOLEAN | 처리 성공 |
| request\_id | UUID | 요청 ID |
| save\_version | BIGINT | 처리 이후 저장 버전 |
| result | JSON | 처리 결과 |
| state\_changes | JSON | 변경된 게임 상태 |
| error\_code | TEXT | 오류 코드 |
| message | TEXT | 사용자 안내 문구 |

## 4. RPC 함수 목록

| ID | 함수명 | 주요 입력 | 주요 반환 |
| --- | --- | --- | --- |
| RPC-01 | initialize\_player | 계정 초기화 요청 | 플레이어 기본 상태 |
| RPC-02 | start\_game | 새 게임 확인 | 신규 플레이 ID 및 상태 |
| RPC-03 | load\_game | 플레이 ID | 현재 게임 상태 |
| RPC-04 | enhance\_equipment | 장비 ID | 강화 결과 및 변경 데이터 |
| RPC-05 | enhance\_final | 장비 ID, 최종 시도 ID | 최종 강화 판정 |
| RPC-06 | sell\_equipment | 장비 ID | 판매 보상 |
| RPC-07 | sell\_equipment\_batch | 장비 ID 목록 | 일괄 판매 결과 |
| RPC-08 | store\_equipment | 장비 ID | 보관함 및 신규 장비 |
| RPC-09 | swap\_equipment | 보관함 슬롯 | 교체 결과 |
| RPC-10 | purchase\_relic | 상품 슬롯 및 유물 ID | 구매 결과 |
| RPC-11 | remove\_relic | 장착 슬롯 | 제거 및 환급 |
| RPC-12 | move\_relic | 이전 및 대상 슬롯 | 배치 결과 |
| RPC-13 | refresh\_shop | 현재 상품 버전 | 갱신 상품 |
| RPC-14 | toggle\_shop\_lock | 상품 슬롯 | 잠금 상태 |
| RPC-15 | update\_target\_level | 목표 단계, 활성 여부 | 변경 설정 |
| RPC-16 | check\_recovery | 현재 플레이 | 회생 가능 여부 |
| RPC-17 | finish\_run | 종료 유형 | 확정 기록 및 결과 |
| RPC-18 | update\_play\_state | 시간 및 진행 정보 | 저장 결과 |
| RPC-19 | submit\_events | 이벤트 목록 | 이벤트 수신 결과 |
| RPC-20 | reset\_game\_data | 초기화 확인값 | 초기화 결과 |

함수명 및 필드명은 개발용 명세 기준이다.

## 5. 일반 강화 요청 예시

\{<br />"request\_id": "01900000-0000-4000-8000-000000000001",<br />"run\_id": "01900000-0000-4000-8000-000000000002",<br />"session\_id": "01900000-0000-4000-8000-000000000003",<br />"expected\_version": 152,<br />"payload": \{<br />"equipment\_id": "01900000-0000-4000-8000-000000000004"<br />\}<br />\}

## 6. 일반 강화 응답 예시

\{<br />"success": true,<br />"request\_id": "01900000-0000-4000-8000-000000000001",<br />"save\_version": 153,<br />"result": \{<br />"initial\_result": "success",<br />"final\_result": "success",<br />"level\_before": 50,<br />"level\_after": 51,<br />"actual\_cost": 1000<br />\},<br />"state\_changes": \{<br />"gold": 15000,<br />"combo": 3<br />\},<br />"error\_code": null,<br />"message": null<br />\}

수치는 통신 형식 설명용 예시이다.

## 7. 서버 검증 규칙

- 인증된 플레이어 확인
- 활성 세션 확인
- 요청 ID 중복 검사
- 요청 내용 일치 검사
- 플레이 상태 소유권 확인
- 저장 버전 확인
- 현재 게임 상태 확인
- 재화 보유량 확인
- 장비 고유 ID 확인
- 장비 및 유물 슬롯 확인
- 적용 가능한 효과 계산
- 데이터 범위 검사
- 변경 상태 저장
- 결과 반환

클라이언트에서 전달한 강화 결과, 지급 금액, 할인 수치 등을 서버 확정값으로 사용하지 않는다.

## 8. 오류 코드

| 코드 | 설명 | 처리 |
| --- | --- | --- |
| AUTH\_REQUIRED | 인증 필요 | 로그인 화면 |
| SESSION\_EXPIRED | 인증 만료 | 갱신 시도 |
| SESSION\_REPLACED | 중복 로그인 | 기존 세션 종료 |
| INVALID\_REQUEST | 유효하지 않은 요청 | 입력 확인 |
| VERSION\_CONFLICT | 저장 버전 불일치 | 재동기화 |
| REQUEST\_CONFLICT | 동일 ID의 다른 요청 | 요청 거부 |
| INSUFFICIENT\_GOLD | 골드 부족 | 회생 안내 |
| INSUFFICIENT\_ETHER | 에테르 부족 | 비용 안내 |
| INVALID\_EQUIPMENT | 장비 불일치 | 재동기화 |
| INVALID\_RELIC | 유물 불일치 | 재동기화 |
| INVENTORY\_FULL | 보관함 부족 | 기존 보관함 규칙 적용 |
| INVALID\_GAME\_STATE | 진행 상태 오류 | 상태 재조회 |
| SHOP\_CHANGED | 상점 상태 변경 | 상점 갱신 |
| ENHANCE\_COOLDOWN | 강화 간격 미충족 | 입력 제한 |
| NETWORK\_TIMEOUT | 요청 시간 초과 | 재시도 |
| SAVE\_FAILED | 저장 실패 | 복구 시도 |
| ACCESS\_DENIED | 권한 부족 | 요청 차단 |
| SERVER\_ERROR | 서버 오류 | 오류 기록 및 안내 |

## 9. 네트워크 처리

- 응답 지연 안내 기준 1초
- 최대 자동 재시도 3회
- 재시도 간격 1초, 2초, 4초
- 상태 변경 요청 중복 처리 금지
- 정상 확정 결과 재추첨 금지
- 일반 강화 추가 입력 예약 금지
- 오류 원인에 따라 재시도 가능 여부 구분

## 10. 오류 응답 예시

\{<br />"success": false,<br />"save\_version": 153,<br />"result": null,<br />"error\_code": "INSUFFICIENT\_GOLD",<br />"message": "강화에 필요한 골드가 부족합니다.",<br />"state\_changes": \{<br />"current\_gold": 500,<br />"required\_gold": 1000,<br />"recoverable": true<br />\}<br />\}

## 11. 접근 권한

- 게임 진행 RPC는 인증 사용자에게 필요한 범위만 허용한다.
- 관리자 기능은 일반 클라이언트에서 호출할 수 없도록 제한한다.
- 개발자 기능은 서버의 개발자 권한을 확인한다.
- 함수 실행 권한과 데이터 소유권을 각각 검증한다.
- 분석 이벤트 등록 시 현재 참여 상태를 확인한다.
- 실제 RPC 및 접근 권한 SQL은 개발 단계에서 작성한다.
