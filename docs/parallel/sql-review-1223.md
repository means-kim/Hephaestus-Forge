# 12월 23일 저장과 분석 변경 검토

[승인 범위](approved-scope-1223.md)에 따라 로컬 검토용으로만 보관한다. 활성 마이그레이션은 63개다. 아래 파일은 supabase/migrations 안에서 모두 .sql.pending으로 끝난다. 기존 .sql, 서버 설정, 예약과 배포 경로는 변경하지 않는다. #268 원본과 #152·158은 병합하지 않는다.

## 격리 검토 순서

기존 63개와 Tools/CaseCheck/auth.sql을 사용하는 빈 메모리 PGlite에서만 조합한다. 별도 임시 사본에 아래 순서대로 마지막 .pending만 뗀 파일을 만들고 검증 파일도 그 사본에서만 교체한다. 원본 작업 폴더에서는 이름을 바꾸지 않는다. 각 변경의 함수 본문과 권한을 먼저 보관한다.

| 순서와 검토본 | 변경과 호환성 | 격리 검증 |
| --- | --- | --- |
| 1 · 20261223233000_save_rule_guard.sql.pending | SAV-07 · _save_require_rules가 규칙과 콤보 단계를 확인한다. _handle_start_game과 _handle_load_game은 기존 함수를 감싸며 정상 저장과 백업을 유지한다. | 1ade4571 · docs/features/data-save/verify-version.sql.pending. 기존 0.1.0과 0.1.1 재개, 누락 시 거절과 원본 보존 |
| 2 · 20261223233100_codex_bookmark_replay.sql.pending | CDX-14 · 공개 update_play_state의 같은 요청 재전송을 보호한다. 서명과 저장 버전은 유지한다. 마지막 분류를 보낸 성공 요청의 처리 이력이 늘어 KPI 25의 최종 시각에 영향을 줄 수 있다. | 8ab235de · 재인증과 오래된 요청 뒤 최신 분류 유지 |
| 3 · 20261223233200_buff_presentation.sql.pending | BUF-35 · _play_save_presentation을 추가하고 내부 _handle_update_play_state와 _run_state를 교체한다. 2의 공개 함수는 유지한다. 저장 열 추가는 없다. | 1109bdea · 2112e42b 클라이언트는 조회에서 presentation_state를 받은 계정만 전송한다. 미지원 서버에서는 로그인 중에만 유지한다. 이전 클라이언트가 키를 생략하는 조합은 코드 대조만 했다. |
| 4 · 20261224111000_log_recovery_inheritance.sql.pending | ANA-12 · _log_recovery가 계승으로 즉시 목표에 도달한 시점과 재파괴를 구분한다. 기존 자료의 누락된 표식을 추정하거나 소급하지 않는다. | d098e43f · docs/qa/sql/24-recovery.sql.pending과 Tools/KpiCheck/inherited-recovery.cjs.pending을 함께 사용한다. RPC와 저장은 유지한다. |

Tools/CaseCheck/boundaries.cjs all에서 67개를 조합해 함수 중복, 권한, 저장·도감·축복 동작과 롤백을 확인했다. 임시 사본에서 검토 파일과 원본 커밋의 내용을 대조하고 combined의 분류 충돌과 주기 저장, 재전송과 재개를 확인했다. inheritedHit와 inheritedBelow는 +51과 +52에서 각각 2초와 5초를 기록했다. 실제 서버와 재접속 시험은 미확인이다.

## 원복 검토

격리 사본을 버리고 기준 63개로 다시 만들 수 있다. 함수 단위 원복을 대조할 때는 의존성 역순으로 아래 정의와 권한만 복원한다. 과거 처리 이력과 저장된 JSON 값은 지우지 않는다.

1. ANA-12 검증 파일과 보고서 24를 기준본으로 돌린 뒤 20261223140000의 _log_recovery를 복원한다.
2. BUF-35는 한 거래에서 20261223220500의 _handle_update_play_state, 20261223160000의 _run_state를 복원하고 _play_save_presentation(uuid,jsonb)을 제거한다. 기존 접속은 재로그인 전까지 새 키를 보내도 서버가 저장하지 않으므로 이후 최초 시청으로 보일 수 있다.
3. CDX-14는 20261223220000의 공개 update_play_state와 권한을 복원한다.
4. SAV-07은 한 거래에서 조회와 시작의 래퍼를 제거하고 _save_load_game과 _save_start_game의 원래 이름과 권한을 복구한 뒤 _save_require_rules(text)를 제거한다.

## 별도 검토 중인 ANA-07

6a2ef1d4의 20261224100000_log_run_end_consent.sql은 위 네 건에 포함하지 않는다. 종료 누계에서 참여하지 않은 구간을 분리할 수 없는 사례가 있다. 로컬에서만 _log_end의 혼합 누계 제외와 2776758d의 표본 기준을 조합해 참여 변경 4건과 종료 6건을 확인했다. 종료만 관측된 회차는 첫 플레이로 세지 않는다. 실제 서버와 공통 보고서의 기존 동작은 변경하지 않았다.
