# 전체 회차 P0 검증 기록

2026-12-23 · [FullRunTests](../../Assets/01_Script/Tests/EditMode/FullRunTests.cs) · [인수 기준](../features/game-feel/tasks.md) · [진행표](../parallel/progress.md)

## 실제 Play Mode와 차단 지점

**QA01~15 중 실제 화면 인수 완료 0건.** visual이 조작한 GameScene의 원본과 후보를 구분한다. 시작 화면에서 폼을 닫은 것은 회차 복귀로 세지 않는다. 캡처와 로컬 기록은 `codex-visual/Logs/visual-play/`에 있으며 아래 식별값은 파일 SHA-256의 앞 12자리다.

| 실행본·해상도 | 실제 입력 또는 관찰 지점 | 관찰 결과 | 캡처·기록 |
| --- | --- | --- | --- |
| 원본 `7972111` 1920×1080 | 19:08:55 KST Play 시작, 계정 입력 없음 | 로그인 폼 표시, 자동 회차 진입 없음. 누적 오류 19건·경고 1건, 출처 미확인 | `original.png` 1280×720 축소본 `905D1FF969F2` |
| 같은 원본 | Create Account로 폼만 열기 | 분실 안내 앞 두 줄과 한글 제목이 겹친다. 입력·제출 없음 | `original-form.png` `BCD9E0B429D3` |
| 같은 원본 | Back으로 닫기 | 로그인 폼으로 복귀. 회차·동의 화면에 진입하지 않았다 | `original-back.png` `D638D360DCB5` |
| 같은 원본 | 포커스 이탈 표본 | `away=true`, 수집 꺼짐, 순번·대기 각 0, 미결 요청·전송 중 상태 없음. 단일 표본으로 제출 호출 횟수와 전후 증감은 판단할 수 없다 | `original.txt` |
| 후보 `be893a9` 1920×1080 | 19:12:23 KST 로그인 → 가입 폼 → Back | 안내 겹침 재현. 처음과 복귀 후 로그인 화면 파일 해시 동일 | `candidate-1920-form.png` `BCD9E0B429D3` · `candidate-1920-back.png` `7782AB8AAFAA` |
| 후보 `be893a9` 1440×1080 | 19:12:52 KST 같은 입력 | 같은 안내 겹침. Back 후 로그인 버튼 두 개 복원 | `candidate-1440-form.png` `5EBF8D13ABE1` · `candidate-1440-back.png` `0E204E804E8E` |
| 후보 재진입 1920×1080 | 로그인 화면에서 포커스 유지 → 이탈 → 복귀 | focused 참 → 거짓 → 참, away 거짓 → 참 → 거짓. 세 표본 모두 수집 꺼짐, 순번·대기 0, 미결·전송 중 상태 없음 | `candidate-reentry.png` `A3EEF82C618B` · `reentry.txt` · `reentry-focus.txt` |

visual은 EventSystem에서 버튼 중앙을 Raycast하고 OpenSignUpButton과 BackButton에 PointerDown → Up → Click을 보냈다. `candidate-1920.txt`와 `candidate-1440.txt` 각각 세 표본에서 로그인 → 가입 → 로그인 버튼 전환을 확인했다. 두 기록 모두 포커스 이탈 상태로 유지돼 복귀 판정에는 재진입 기록만 썼다. 제출 함수의 호출 횟수는 미확인이다. 두 성공 시도는 focused=false에서 직접 전달한 이벤트다. 물리 마우스 조작은 미확인이다.

**독립 검토 후 정정** — claude-verify와 대조했다. 앞선 두 시도(`initial-view.txt` 19:11:52, `first-1440.txt` 19:12:36)는 로그인 버튼이 그대로였다. visual에 따르면 Raycast 결과가 없어 Down 전에 중단됐으며 Back 대상도 없었다. 첫 시도 직전 화면은 512×748, 두 번째는 1440×1080이다. 원인은 미확정이며 앞선 캡처는 후속 시도에서 덮어썼다.

#277에서 콘솔 0건으로 적은 값은 조회 반환 수(`returned=0`)다. 원본 누적 오류 19건·경고 1건, 후보 2건·1건은 visual에 따르면 Play 전부터 같았다. 후보는 InputSystem Assert 두 건과 CS0618이다. 원본 오류의 출처는 미확인이다.

원본과 `be893a9`에는 #269·#275가 없다. 두 실행본은 외부 로그인·가입·동의 제출 없이 로그인 화면에서 멈췄다. 가입 경고 겹침은 타이틀 결함으로 관리하며 QA14의 승인 효과 검사를 대신하지 않는다.

## 4차 후보 · `678e7de6`

기준 `e410720d`와 main #342 `61c49f4e`의 트리는 같다. 4차 후보와 기준의 차이는 이 문서와 [진행표](../parallel/progress.md)뿐이다. #320 포기 취소, #336 최종 성공 타격음, `b252ca29` 도감 아이콘 수정이 포함된다. `Logs/core-678e7de6-20261223-202337.xml`의 EditMode 1,447/1,447 통과, 실패·미결·건너뜀 각 0건, FullRun 14개 시험명과 통과 상태를 대조했다.

### 4차 격리 Play · 1920×1080

동일 프로세스 안에서 모의 인증과 PGlite를 사용했다. 씬 재로드는 `reused: true`와 재로그인 뒤의 상태를 함께 확인했다. 프로세스 종료 후 복구 시험으로 세지 않는다.

| 관찰 | 실제 입력과 결과 | 판단 |
| --- | --- | --- |
| 일반 저장 | `qa4-reopen.txt`에서 Pause → Save → GameScene 재로드 → 로그인 폼. `qa4-relogin.txt`에서 모의 재인증 → `qa4-stowafter.txt` Resume | 활성 +0과 보관 1번 +5가 각각 같은 검이다. 2~5번은 비어 있고 회차·921G·0에테르가 유지됐다. 첫 입력 직전 추가 강화의 출처는 확인되지 않아 QA01 횟수에서 제외했다 |
| 최종 홀드 해제 | `qa4-complete.txt`에서 별도 `final-complete` 54종 준비 → +98 → +99 → `qa4-prewin.txt` 1.2초에 해제 → `qa4-cancel-events.txt` 게이지 0 → `qa4-win.txt` 새 홀드 1.63초로 +100 | 해제와 성공을 구분했다. 새 홀드 이전까지 최종 응답이 없다. 응답 줄만으로 전송 횟수나 R11 유지 여부를 단정하지 않는다 |
| 최종 첫 성공 | `qa4-win-events.txt`에서 hit 2.865~3.879초, record 2.960~3.482초 | CPR-15 수정(#336) 후 첫 성공에서 SE29 소스가 1.014초 유지됐다. SE25 시작과 동시에 끊기던 현상은 이 표본에서 재현되지 않았다. 소스 상태만으로 잔향 청취를 판정하지 않는다 |
| 초심 상세 | `qa4-stillheld-frames.txt` 16872 프레임에 Space 유지 중 Continue 비활성. `qa4-released-frames.txt` 18119 해제 후 활성 → `qa4-fresh-frames.txt` 18199 새 Space → Codex | `qa4-book55-order.txt`에서 초심 이름과 `E01_RustSword` 표시, 도감 4.993초까지 본편 자막 없음. 다음 18827 프레임에 본편 0.008초, 등록 배지 없음. 전체 완성 경로에서는 겹치지 않았다. 일반 등록 단독 CPR-10은 별도다 |
| 본편 | `qa4-storyReload.txt` 본편 7.862초에 재로드 → `qa4-storylogin.txt` 모의 인증 → `qa4-storyagain.txt`에서 등록 55·클리어 1 유지 | `qa4-second-order.txt` 첫 표본은 본편 7.162초·MU06 7.15초였다. 20:34:04 load_game부터 20:34:24 단계 갱신까지 20초여서 claude-verify와 본편 처음부터 재생으로 판정했다. 첫 7초 화면은 미관측이다. 10.005·13.075·16.007초에 독백 세 문장이 순서대로 나타났고 마지막은 ‘자네’와 ‘손’ 두 곳을 강조했다. `qa4-storykey-frames.txt`의 15.858초 Space로 건너뛰지 않았고 19.997초 다음 프레임에 크레딧으로 넘어갔다 |
| 크레딧 | `qa4-creditReload.txt` 크레딧 3.035초에 재로드, reused 확인 | `qa4-creditafter.txt`의 20:36:30 load_game에서 등록 55·클리어 1 유지. `qa4-credittrack-order.txt` 첫 연출은 본편 없이 Credits 0초, MU07 0.02초였다. `qa4-creditkey-frames.txt`의 1.338초 Space 뒤에도 재생됐다 |

**판정 보류** · `qa4-result.txt`는 결과 화면이 아니라 비포커스 상태인 크레딧 3.446초다. `qa4-checkcred.txt`에서도 비포커스로 5.852초에 멈췄다. `qa4-last.txt`도 63770 프레임에서 같은 상태였고 `qa4-end.txt`에서 Play가 종료됐다. 다음 격리 실행에서 결과 화면·미확인 결과 재로드·새 회차 재화를 대조한다. 4차 실제 청취와 브라우저 동작은 미확인이다. `GameFeelView`의 `_hit`·`_flash`·`_particles`가 모두 fileID 0이며 `pool=false`, `alive=0`은 활성 풀 회수 근거가 아니다.

[독립 검토](claude-play-review.md)와 같은 기준으로 등록 55·클리어 1 유지를 확인했다. 분석 이벤트 누계는 보상 횟수에 사용하지 않는다. KPI의 [#348](https://github.com/means-kim/Hephaestus-Forge/pull/348) PGlite 비교값은 새 회차 5,000G·8에테르·무료 갱신 2회다. 별도 모의 조건의 비교값으로만 사용한다.

캡처 SHA-256 앞 12자리 · `qa4-stow.png` `19D19D254FE2`, `qa4-stowafter.png` `B69BB356366F`, `qa4-cancel.png` `013E85563BA0`, `qa4-birth.png` `30D9AAC91FE6`, `qa4-detail.png` `1557EBA29839`, `qa4-badge55.png` `DF4B6735B66D`, `qa4-all55.png` `9235DD175DC5`, `qa4-firstline.png` `AD89676A2D4A`, `qa4-storyReload.png` `7782AB8AAFAA`, `qa4-storyagain.png` `EEDE42CA17D6`, `qa4-againline.png` `11478B63C24E`, `qa4-creditmid.png` `989D92769AB7`, `qa4-creditReload.png` `89CFFBA710D2`

### QA10 미충족 · 최종 타격 전 결과 노출

[독립 검토 #361의 CPR-16](https://github.com/means-kim/Hephaestus-Forge/pull/361)을 `qa4-win-times.txt`와 `qa4-win-events.txt`로 대조했다. 홀드 완료는 15811 프레임(1.892초), 첫 hit 재생은 15898 프레임(2.865초)이다. 그 사이 15842·15868·15897 프레임에 요청한 캡처에서 이미 ‘초심 +100’과 바뀐 검이 보였다. 마지막 표본은 타격음 시작보다 한 프레임 앞이다. 첫 성공에서 SE29가 끝까지 유지돼도 세 결과의 첫 1초가 같아야 한다는 기준은 충족하지 못한다.

forge에 수정 요청이 전달됐다. 수정 후보에서 `final-success`·`final-protect`·`final-destroy`의 홀드 완료 후 0.2초·0.5초와 결과 공개 직전의 이름·단계·검·유물 칸을 비교한다. 공통 1초가 끝나기 전에는 결과를 드러내지 않아야 한다.

캡처 SHA-256 앞 12자리 · `qa4-win0.png` `000C8173E333`, `qa4-win1.png` `0F3BB8E52542`, `qa4-win2.png` `6601AF538026`

### 기존 근거로 줄인 재검증 범위

[독립 검토](claude-play-review.md)와 claude-verify의 3차 로그 대조 결과다. 4차 관찰과 구분한다.

- **QA10** · `qa3-{win,rehold,def,break,legacy}-events.txt`에서 홀드 완료부터 SE29 시작까지 0.921~0.940초였다. 방어 후 도전 음악은 2.53초, 파괴·계승 후 SE39 종료는 3.13·3.12초였다. 음원 종료로 입력 복귀 시각을 확정할 수 없다. 기존 타격 캡처에는 이미 결과가 보이고 혼합음에는 배경 음악이 있다. 성공·방어·파괴의 첫 1초는 같은 시점의 영상과 음원 기록으로 비교해야 한다.
- **QA11** · 본편과 크레딧 음악 길이, 크레딧 중 Space·Esc·탭 왕복으로 건너뛰지 않는 동작은 관찰했다. stage2가 `e410720d` PGlite에서 54 → 55종일 때 EQ-021 신규 등록과 장비·전체 완성, 재전송 후 읽음 3건 보존을 확인했다. 화면에서는 초심 7초 뒤 상세 확인, 동시 완성 5초, 본편 20초의 세 문장과 두 강조를 대조한다. 본편·크레딧 재로드는 메모리 DB 재사용과 동일 회차를 확인한 뒤 해당 구간만 다시 시작하는지 판정한다.
- **QA12** · `qa3-overinput-frames.txt`의 70177 프레임 Space 뒤 추가 강화는 없었다. `qa3-rescue.png`는 저장·이어하기 이후라 재도전 승인 직후 복원 근거에서 제외했다. 소진 차단 시작과 결과 진입 시각, 재도전 직후 색·음량·입력을 확인한다.
- **QA15** · 확대 중 이탈 직전 배율이 1보다 큰 프레임을 기준으로 삼는다. 타이틀 복귀 후 배율·색·음량·재생 속도·활성 풀·잠금과 다음 화면에서 늦은 콜백 영향을 대조한다.
- **QA02·04·08** · [KPI의 독립 대조](cases/remaining.md)에서 처리 전후 요청 재시도와 자동 판매·재개 정산을 확인했다. 잔액 재시험은 생략한다. 차단 중 실패·파괴음 부재, R19 하락 구간의 재탄생·축복 부재, 0 보상 입자와 B02 복원은 화면·음원 근거가 필요하다.

## 이전 격리 Play 기록

### 격리 Play · `f99e700d`

[#274](https://github.com/means-kim/Hephaestus-Forge/pull/274)와 Git에서 비교하면 GameScene의 SignUpView 앵커 위치만 Y 0에서 −100으로 내려갔다. #275는 포함되지 않는다. visual 전용 실행 복사본에는 추가로 모의 인증과 CaseCheck의 메모리 PGlite가 연결됐다. 통합 담당이 보고한 로그인·새 게임·이어하기 SQL 모사 통과는 아래 화면 관찰과 구분한다.

Play를 종료하면 데이터가 초기화된다. 같은 Play에서 회차를 나갔다가 같은 저장을 다시 연 경우에만 이어하기로 기록한다. 포커스 복귀나 Play 재시작은 저장 복구 근거에서 제외한다.

아래는 12월 23일 KST의 실제 GameScene 관찰이다. 입력은 visual이 보냈다. #280의 보관함 변경도 포함되지 않는다.

| 시각·크기 | 입력 | 관찰 결과 | 근거 |
| --- | --- | --- | --- |
| 19:22:10·18 · 1920×1080·1440×1080 | 가입 폼 열기 → Back | 제목과 분실 경고 분리. 밝은 망치 위 글자의 대비는 낮다 | `local-signup1920.png` `C8A6A07ED5EA` · `local-signup1440.png` `F65AE670E95D` |
| 19:22:40~55 · 1920×1080 | 모의 인증 → 상세 → 닫기 → 참여하지 않기 | 관찰 시점마다 수집 꺼짐, 순번·대기 0. 호출 횟수 미확인 | `local-preconsent.txt` · `local-title.txt` · `local-consent.png` · `local-detail.png` · `local-title.png` |
| 19:23:10 | 초기화 경고에서 같은 프레임에 누르고 떼기 → 취소 | Warning → Holding → Warning, 진행량 0. 초기화 미실행 | `local-reset.txt` · `local-reset.png` |
| 19:23:19 | Start → 첫 안내 | +0, 1,000G, 에테르 0. 무료 강화 성공률 100% 표시 | `local-start.png` `1CEE711384D0` |
| 19:23:28 | InputSystem Space 1회 | 불꽃 → +1, 1 COMBO, 1,000G 유지, 다음 비용과 판매가 각각 11G. visual 보고 강화 응답 로그 1건·오디오 피크 0.547. 접촉 시각·중복 여부·SE01 동기는 미확인 | `local-strike.txt` · `audio-first.txt` · `local-hit.png` `FA059EF898E4` · `local-first.png` `01BBF12DF0DE` |
| 19:23:39~58 | Game → Scene → Game → Resume | 포커스 복귀만으로 자동 진행하지 않고 일시정지 유지. 이후 Resume 입력 | `local-away.png` `48813CAAAFD3` · `local-returned.png` `3D19DA00B22F` · `local-continue.txt` |

19:24:17~28 KST 같은 Play에서 Save로 타이틀에 나간 뒤 Resume을 눌렀다. `local-savetitle.txt`·`local-rejoin.txt`와 `local-saved.png` `5484FBED14BA` → `local-resumed.png` `A0DF04017535`에서 복귀 후 +1, 1 COMBO, 1,000G, 에테르 0, 판매가 11G를 확인했다. 화면 값이 유지됐으며 서버의 장비 ID 동일성은 판정하지 않았다.

### 격리 Play의 거래·보관 · 같은 실행 1440×1080

| 시각 | 입력과 근거 | 실제 결과와 판정 |
| --- | --- | --- |
| 19:24:53 | Mini0 → `local-shop4.png` `BC9E87AFAEA5` | 상점 열림. `local-shop1440.png`는 유물 관리 화면이므로 제외 |
| 19:25:08~19 | `local-locks.txt`·`local-locks2.txt` | 일시정지 중 네 번 모두 blocked Panel. 잠금 요청 성공으로 세지 않음 |
| 19:26:01~08 | Resume 후 Lock 두 번. `local-locking.txt` · `local-lockA.png` `0EEF689E2720` · `local-lockB.png` `46328EB094A2` | 첫 상품에서 두 번째 상품으로 잠금 이동. 두 번째에만 자물쇠와 잠금 해제 표시. 당시 에테르 0, 1 에테르 부족. 이후 +15 판매 뒤 구매 |
| 19:26:16 | SellButton → `local-sell.png` `61C3C13DAA8C` | +1 판매가 11G와 잔액 증가 일치. 1,000 → 1,011G, 활성 +0, 에테르 0, 두 번째 상품 잠금 표시 유지 |
| 19:26:31~54 | 다시 +1 → Store → T06 Next → Store → Slot0. `local-store.png` `8D014C57C47F` · `local-stored.png` `2E3F37F042C6` | 1,001G, 1번 칸 +1, 활성 +0. Next 전에는 T06이 3~5번 슬롯 하단과 겹쳤다. 입력 차단은 미확인. stage2가 튜토리얼 담당에게 전달 |
| 19:27:22~58 | 활성 +0에서 Swap 차단 → Space → Tab → Slot0 → Swap → Escape → Swap 재진입. `local-realconfirm.png` `14220B2BCE91` · `local-realcancel.png` `DBDDC1BCD65B` | +1 두 자루, 991G, 1콤보 초기화 경고. 취소 후 선택 화면 복귀. `local-accept.txt`의 blocked Details와 `local-swapped.png`는 여전히 확인창이다. 이 시도로 교체 확정을 판정하지 않는다 |

**상세창과 다른 직접 교체 경로** · 19:29:23 상세창을 닫고 보관대 Slot0 → Accept를 눌렀다. `local-rackaccept.txt`에서 Accept가 먼저 검출됐다. visual은 직접 교체 성공을 보고했고 `rpc-names.txt`에 `swap_equipment` 응답이 있다. `local-rackdone.png` `1AE6C2E35FFE`에서 확인창이 닫히고 콤보 표시가 사라졌다. 991G와 +1 두 자루가 보인다. 같은 외형·단계여서 이 화면만으로 개별 검의 위치 교환은 확인할 수 없다. 상세창 차단은 별개다.

19:29:40 visual이 약 0.2초 간격으로 Space 5회를 보냈다(`local-burst.txt`). 교체 뒤 `rpc-names.txt`의 강화 응답 로그는 3건 늘었고 `audio-burst.txt`의 피크는 0.6205였다. `local-burst.png` `0A909F8B8F5F`에서 +3, 956G, 1 COMBO가 보인다. 응답 순서만으로 나머지 두 입력의 처리 원인, 접촉 프레임, 예약·중복음은 판단할 수 없다. 이후 B → Next → Card0 → Escape 한 번에 도감만 닫히고 대장간 버튼 목록이 돌아왔다(`local-book.txt`, `local-book2.txt`, `local-cardclose.txt`). 도감 완성이나 엔딩 복귀로 집계하지 않는다.

### 후속 거래·성장 · 같은 격리 Play

| 시각·해상도 | 실제 입력과 결과 | 근거 |
| --- | --- | --- |
| 19:31:16~36 · 1440×1080 | +15 → Next → SellButton → Next. 646G에 판매가 525G를 더한 1,171G와 일치. 에테르 0 → 1, 활성 +0. 배경 유지, 검 주변 청록색 효과 해제 | `local-reached.png` `6246FC8A5B3C` · `local-ether.png` `B81C779C30D9` |
| 19:31:42~49 · 1440×1080 | Mini0 → 세 번째 카드 Buy. 행운의 청동 동전이 첫 슬롯에 표시됐다. 에테르 1 → 0, 1,171G와 두 번째 상품 잠금 유지 | `local-buyopen.png` `E23EA4E7D3EF` · `local-bought.png` `FA291C426016` |
| 19:32:04~22 · 1440×1080 → 1920×1080 | R → Next → 첫 슬롯에서 네 번째로 드래그 → 해상도 변경. 동전 이동과 `rpc-names.txt`의 sell_equipment → purchase_relic → move_relic 순서를 확인했다 | `local-beforemove.png` `305300E1723C` · `local-moved.png` `975B20D76AD2` · `local-moved1920.png` `A679B0D49254` |
| 19:32:59 · 1920×1080 | 관리창 종료 후 추가 강화. +22, 8 COMBO, 376G, 에테르 0, 판매가 1,600G. 네 번째 동전과 첫 칸 보관 검 +1 유지 | `local-high2.png` `9AA5B5AAF0A4` |

`local-end.txt`의 19:33:12 조회는 반환 0건, 누적 오류 1건·경고 1건이다. 개별 거래와의 관련성은 미확인이다.

[Claude 독립 검토 #284](https://github.com/means-kim/Hephaestus-Forge/pull/284) `28fdf72c`와 19:33:12까지의 기록을 대조했다. +19 → +22에서 578 → 376G로 202G를 썼고 콤보는 5 → 8이었다(`local-high.png` `FC081B0202D5`와 `local-high2.png`). 구매·이동 응답은 각각 1건이다. QA09의 정지 화면은 성장 전후 참고용이다. +13 → +26 다중 돌파와 자동 판매 전환은 미확인이다.

### 두 번째 격리 Play · `7ced9867` · 19:52~19:56 KST

visual의 GameScene에서 모의 인증과 메모리 PGlite를 사용했다. 키는 InputSystem 큐, 버튼은 중앙 적중 확인 후 EventSystem으로 전달했다. 물리 마우스와 프로세스 재시작은 미확인이다. 아래 응답은 로그 증가량이다. 실제 전송 횟수는 측정하지 않았다. [독립 검토 #308](claude-play-review.md)에서 상세·만석 교체와 두 판매의 변화량을 대조했다.

| 교체·판매 경로 | 시작과 입력 | 관찰과 한계 |
| --- | --- | --- |
| 하단 직접 | `f99e700d`에서 상세를 닫고 하단 첫 칸 → 교체 확인 | `local-rackaccept.txt`와 `local-rackdone.png`에서 응답과 창 닫힘 확인. `7ced9867` 재검증은 미확인 |
| 상세 · 1440×1080 | +1 두 검, Tab → Slot0 → Swap → Esc로 선택 유지 → 다시 Swap → 중앙 Accept | `qa2-{confirm,swap,resume}.txt`에서 Accept:6:3이 Details:18:2보다 앞섰다. 교체 응답 1건, 창과 콤보 표시가 사라졌다. 포커스 복귀 → 계속 → 저장 → 타이틀 → 이어하기 후에도 두 검의 위치가 서로 바뀐 채 같은 회차·990G·0에테르 유지 |
| 만석 · 1440×1080 | 5/5에서 Store → Slot0 → Swap → 중앙 Accept | `qa2-fullswap.txt`에서 Accept:6:3이 Full:0:2보다 앞섰다. 교체 응답 누계 1 → 2, +1 두 검의 위치 교환, 창과 콤보 표시 종료, 904G·0에테르 유지 |
| 만석 판매 후 보관 | Slot4 → SellAndStore → 포커스 복귀 후 저장·이어하기 | `qa2-{sellconfirm,sellresume}.txt`에서 보관 응답 누계 5 → 6. 활성 +1이 5번 칸으로 이동하고 새 +0 지급. 904 → 915G, 같은 회차·장비 위치·0에테르 유지 |
| 일괄 | Tab → 전체 5개 선택 → Sell | `qa2-{all,bulk,shop}.txt`에서 표시 67G와 915 → 982G 일치, 빈칸 5개, 일괄 응답 1건. 두 판매 모두 별도 확인창이 없어 취소·재시도와 고등급·귀속 효과 경고는 미확인 |

- **T01·QA15** · 1920×1080에서 Esc, Scene 탭 이탈·복귀, Pause 중앙 입력을 각각 실행했다. `qa2-{esc,pause}.txt`에서 Resume:3:22가 FirstStrike:0:10보다 앞섰다. 세 번 모두 +0 안내로 복귀했고 강화 응답은 0건이었다. 별도 Space로 +1을 만들자 1 COMBO와 틀이 분리됐다. 확대 중 타이틀 복귀는 별도다.
- **QA01·07** · 1440×1080 `qa2-pair.txt`의 Space 0.008·0.202초에 강화 응답 +1건, SE25 소스 재생 0.355~0.918초. `qa2-pair26.txt`와 `qa2-pair26-events.txt`의 0.012·0.269초 입력에서는 응답 +2건, +2 → +2, 기록 대기 0.061초와 전용 소스 재생 0.367~0.946초를 관찰했다. #291 포함, #299 제외다. 단독 청취·중복음·+100 판정은 남았다.
- **버전 경계** · #287의 `3f9eb71a`, #293과 #302가 빠졌다. `qa2-shop1440.png`와 `qa2-shop1920.png`의 현재 상품은 가격이 분리되지 않았다. 후속 수정의 인수 근거로 사용하지 않는다.

캡처 SHA-256 앞 12자리

- `qa2-esc.png` `93A5A0B83D0D`, `qa2-focus.png` `1693253AEE22`, `qa2-pause.png` `25B58CA5394E`, `qa2-afteresc.png` `C68BC7F28EA2`, `qa2-afterfocus.png` `E840DA290513`, `qa2-afterpause.png` `F2AC5B781C7C`, `qa2-first.png` `9BB64D5F3DD7`
- `qa2-confirm.png` `E79873CB88AA`, `qa2-cancel.png` `95A6B4C2B757`, `qa2-swap.png` `78ADE18ECAD4`, `qa2-resume.png` `257A3B0EF881`
- `qa2-fullopen2.png` `B6B9B7256C35`, `qa2-fullconfirm.png` `CF5059168A37`, `qa2-fullswap.png` `137AAA7A3071`, `qa2-sellconfirm.png` `DD11FE081159`, `qa2-all.png` `B1BC78EC2509`, `qa2-bulk.png` `937C658B1419`, `qa2-shop1440.png` `B867729C55B0`, `qa2-shop1920.png` `C1CEDEDB411F`

### 세 번째 격리 Play · `72d1cd62` · QA10·11

1920×1080 GameScene의 모의 인증·메모리 DB에서 visual이 관찰했다. 결과를 지정한 사례이므로 발생 확률은 판정하지 않는다.

| 구간 | 실제 입력과 관찰 | 근거 |
| --- | --- | --- |
| 최종 도전 | `final-success` 준비 후 +98 → +99 → +100. 별도 `final-protect`에서는 방어로 +99 유지 후 재홀드로 +100 | `qa3-{win,defense,rehold}.txt`. 첫 1초 시청각 일치와 방어 총 길이는 별도 확인 |
| **P0 · 초심 상세 정지** | 첫 성공 뒤 Space·Enter로 진행되지 않았다. 중앙 Continue는 먼저 적중했지만 비활성 상태였다. 포커스 왕복 후에도 상세에 머물렀다. 경과 84.75초와 98.71초 표본에서 Hidden과 Released가 모두 false였고 기록된 버튼은 눌리지 않았다 | `qa3-{story,continue,continueclick,press,focuscheck,edge}.txt`. 개별 표본만으로 연속 프레임의 입력 상태와 정지 원인을 확정할 수 없다 |
| 실제 해제 경로 | 20:07:41 KST Esc 한 번 뒤 상세 123.19초 표본에서 Released가 true로 바뀌고 Continue가 활성화됐다. 20:07:47 중앙 클릭으로 본편 진입 | `qa3-endblock.txt`, `qa3-newstory.txt`. Esc 직후에는 상세가 유지됐다. Esc를 필수 조작으로 판정하지 않는다 |
| 본편·크레딧 | EQ-021 일반 등록과 첫 자막이 함께 보였다. 일반 등록은 완성 연출과 구분한다. MU06 시작 0.261초, MU06 종료·MU07 시작 20.262초, MU07 종료 40.235초 | `qa3-newstory-events.txt`의 소스 상태다. 실제 청취와 도감 동시 완성 5초는 미확인 |
| 결과·타이틀 | 20:08:39 결과 화면에서 Home·Summary·Stats·Retry 표시, 단계 갱신 응답 누계 3건. Home → 타이틀 → Start → 새 회차 화면 진입 | `qa3-{result,newgame,newhud}.txt`. 결과에서 Retry를 누른 경로나 응답 유실을 재현한 기록은 아니다 |

**두 번째 성공에서는 정지 미재현** · 마우스만으로 +99에 도달해 4.35초 유지 중 방어 1회(5 → 4) 후 새 홀드로 성공했다. 키보드를 쓰지 않고 상세에 도달하자 Released와 Continue가 모두 true였다. `qa3-mouseDetail-frames.txt`와 `qa3-newSpace-frames.txt`에서 51207 무입력 → 51208 Space 누름과 동시에 Story → 51209 해제를 확인했다. Esc는 필요하지 않았다. `qa3-creditAway.txt`에서 크레딧 중 Esc와 탭 왕복으로 Save는 나타나지 않았다.

**미확인** · 첫 정지의 원인과 제품 재현 여부는 claude-verify 판정 대기다. 에디터 입력 큐의 해제 유실은 가설이다. visual은 콘솔 1건을 시작 시 UnityEditor.Search.SearchDatabase 인덱싱으로 분류했다. Enter와 중앙 클릭의 독립 진행은 같은 조건에서 별도 확인한다. FullRun은 `ReadInput`에 상태를 직접 전달하므로 화면의 입력 해제를 증명하지 않는다.

캡처 SHA-256 앞 12자리 · `qa3-winhit.png` `ED34A178A095`, `qa3-detail.png` `B1BF84168833`, `qa3-newstory.png` `A44200EB4D36`, `qa3-credit.png` `4CAFFF9AEA86`, `qa3-result.png` `F98564CACE1F`, `qa3-newhud.png` `420B1C6FBC04`, `qa3-defend.png` `49C35D22D95C`, `qa3-mouseDetail.png` `F8C812288EE5`, `qa3-secondstory.png` `BAC81F2BEB41`

### 파괴·계승·소진·회생 · 같은 `72d1cd62` 격리 Play

| 경로 | 입력과 관찰 | 근거와 한계 |
| --- | --- | --- |
| QA05·10 · 1440×1080 | `final-destroy`와 `final-inherit`의 +99에서 각각 파괴. 새 검은 +0과 S05 +49이고 계승 화면에 대성공 100%가 표시됐다. 축복은 각 4개 | `qa3-{break,legacy}.txt`의 파괴 응답은 두 경우 모두 99→99로 기록된다. 새 단계는 visual의 교체 후 화면 기준이다. `qa3-{break,legacy}-events.txt`에서 SE39의 피치 1 소스 활성 구간은 각각 4.164~4.994초와 4.150~4.984초다. 실제 청취나 연출 전체 길이로 환산하지 않는다 |
| **QA12** · 소진 | `over`에서 +0 강화 실패로 10G → 0G, exhausted → 결과 → Retry → Pause → Save → Resume으로 다음 사례 진입 | `qa3-{overinput,overend,rescue}.txt`. Retry는 `qa3-rescue.txt`의 첫 버튼이다. 게임 오버 3초 경계와 차단 중 입력 유실 여부는 별도 측정 필요 |
| **QA12** · 회생 | `rescue`에서 같은 실패 후 recoverable. 10G 부족과 상점 2번 안내 → Mini1로 상점 열기 | `qa3-{rescueinput,rescueui,prices}.txt`. `qa3-prices1440.png`와 `qa3-prices1920.png`에서 세 가격이 버튼과 분리됐다. 이 시도에서는 구매 없이 포기로 진행 |
| **QA12** · 포기 취소 | 1920×1080 상점 닫기 → GiveUp → Space → No에서 종료 응답 없음. 다시 GiveUp → Esc에서 일시정지 화면이 겹쳤고 Resume 뒤 Yes·No가 남았다 | `qa3-{prices2,no,yes}.txt`와 `qa3-giveEsc.png`. [#320](https://github.com/means-kim/Hephaestus-Forge/pull/320) 이전 후보로 flow에 전달했다. 포함 후보에서 Esc 취소와 같은 프레임의 일시정지·강화 입력 차단을 다시 확인한다 |
| **QA12** · 포기 확정 | Resume 뒤 Yes → 게임 오버 연출 없이 결과 화면. `finish_run` 응답 누계 1건 | `qa3-yes.txt`. 응답 줄 수로 전송 횟수를 확정할 수 없다. Play 종료 시 메모리 DB가 사라져 강제 종료 후 복원은 검증할 수 없다 |

**QA08 · 1920×1080** · `qa3-{auto,autoinput,autoret,batch}.txt`에서 +20 → +21 강화 비용 67G와 자동 판매 1,550G가 반영돼 1,001,483G가 됐다. 저장 후 이어하기 → 전체 선택 → Sell에서 1,002,912G로 1,429G 증가했고 일괄 판매 응답은 1건이다. 다시 저장·이어하기 후 1,002,912G와 에테르 2가 유지됐다. 자동 판매 한 번과 연속 판매는 따로 판정한다.

**QA02 · 확정 전 중단** · 1920×1080에서 `qa3-{beforeinput,lost,lost4,retried}.txt`의 `qa02-before`는 20:14:12·13·15·19의 네 차례 처리 전 차단 뒤 1,000,000G가 유지됐다. RetryButton을 누른 뒤 +40 → +41 성공, 453G 차감으로 999,547G가 됐다. 사용자 재입력과 요청 재시도를 구분한다. 통신 차단 중 효과음은 미확인이다.

캡처 SHA-256 앞 12자리 · `qa3-bless.png` `0CF026DBA3D9`, `qa3-legacybless.png` `968EAC6EDDAD`, `qa3-legacyhud.png` `6A064ECABD80`, `qa3-over1.png` `23EFBC46FFCD`, `qa3-overmid.png` `898D6399B3FE`, `qa3-overend.png` `0DDA7E5E272F`, `qa3-rescueui.png` `C9606E1DEDF5`, `qa3-prices1440.png` `40B3EC1DC7BD`, `qa3-prices1920.png` `F77AFED99C37`, `qa3-giveEsc.png` `DC19843FB514`, `qa3-no.png` `990943E7B390`, `qa3-yes.png` `180A1370EB2B`, `qa3-auto1.png` `9F6914B9E1F4`, `qa3-autoret.png` `7CDD1803102C`, `qa3-batchret.png` `3C26D1A9A077`, `qa3-lost4.png` `DF2B4D63427D`, `qa3-retried.png` `46A46AE382E5`

**QA10 · 성공 시 SE29 잔향 손실** · #299의 `ab76147f`를 포함한 `72d1cd62`에서 성공 두 번 모두 hit가 꺼진 프레임에 record가 켜졌다. 아래 시간은 `qa3-*-events.txt`의 소스 상태 표본이다.

| 사례 | hit 활성 구간(초) | 관측 길이 | 종료 프레임 |
| --- | --- | --- | --- |
| win · 성공 | 2.899~3.022 | 123ms | 14225, record 시작 |
| rehold · 방어 뒤 성공 | 2.780~2.893 | 113ms | 49114, record 시작 |
| def · 방어 | 2.787~3.784 | 997ms | 47527 |
| break · 파괴 | 2.803~3.816 | 1,013ms | 63041 |
| legacy · 계승 | 2.798~3.794 | 996ms | 66755 |

visual의 혼합 출력 청취에서 `qa3-win.wav`는 금속음이 짧게 끊기고 SE25가 끝까지 들렸다. `qa3-break.wav`에서는 잔향과 SE39가 들렸다. 첫 1초의 소리 일치 기준은 보류한다. 코드상 `RunManager.Left` → `GameFeelUseCase.EndRun` → `Cancelled` → `GameFeelView.ResetEffects`에서 기록음만 보호하고 `GameFeelAudioView.Clear`는 공통 소스를 정지한다. 실행 중 호출 스택은 미확인이다. flow의 [#336](https://github.com/means-kim/Hephaestus-Forge/pull/336) `b222628c`는 +100 직후 회차 종료에서만 두 소스의 정지를 건너뛴다. flow가 대역 12건 통과를 보고했다. `9865ee83`에는 이 수정이 없다. 4차에서는 소스 종료 프레임을 비교한다. 수정 후 직접 청취는 미확인이다.

**QA02·04·05 추가 대조** · `qa3-{afterinput,restored}.txt`에서 확정 후 응답 유실 뒤 +40 → +41, 999,547G로 복원됐다. `qa3-{r19input,r19done}.txt`의 `qa04`는 파괴 대신 +50 → +40, destroyed=false, 계승 없음이었다. `qa3-postDnext.txt`와 `qa3-postI2.txt`에서 파괴 뒤 다음 강화는 +0 → +4, 계승 뒤 다음 강화는 +49 → +70 대성공이었다. 이 표본만으로 효과음 누락이나 중복을 판정하지 않는다.

**QA12 별도 회생 성공** · 1920×1080 `qa3-{buyresinput,r08,free}.txt`에서 0G 회생 안내 후 Mini1 → Buy → 에테르 0 → 비용 0G로 +0 → +1 성공, 잔액 0G와 ready를 확인했다. 앞선 포기와 별도 사례다.

캡처 SHA-256 앞 12자리 · `qa3-restored.png` `0FCB033137E9`, `qa3-r19done.png` `BAC12851A9B9`, `qa3-r08.png` `2F14AC573FFD`, `qa3-free.png` `B96D6CF9CB56`, `qa3-postDnext.png` `858F4C3ECB74`

**사례 구분** · `qa3-cases.txt`의 READY 11종 14회와 응답 순서를 대조했다. 회생 구매와 파괴·계승 후 첫 강화는 각각 두 번째 rescue·final-destroy·final-inherit에서 확인했다. 첫 시도의 연속 기록으로 합치지 않는다. 자동 판매와 별도인 auto-99는 +98 → +99에서 자동 판매가 멈췄고 수동 판매 경고를 취소했다(`qa3-{targetinput,target99,before}.txt`).

**도감 아이콘 공백** · 1920×1080에서 도감 Tab0 → Next → Card8로 EQ-021을 열었다. visual이 카드·상세 아이콘 공백과 `equipment_021` 누락 오류 3건을 보고했다. stage2가 `b252ca29`에서 EQ-001과 같은 아이콘으로 연결했다. 이 수정이 포함된 후보에서 카드·상세·배지 표시와 오류 재발을 재확인한다. 근거는 `qa3-e21.txt`, `qa3-e21.png` `8B1E101707E5`, `qa3-e21detail.png` `8B0478216A1B`이다.

### 최종 도전부터 복귀까지 · visual에 전달한 최소 조건

[격리 사례 준비표](claude-play-review.md)의 첫 무료 강화 후 저장 → 타이틀 → 사례 준비 → 이어하기를 사용한다. 준비 로그의 READY와 화면 시작 상태를 대조한다. 아래는 요청한 절차이며 메모리 DB의 결과만으로 화면을 판정하지 않는다.

| 대상 | 시작 상태와 입력 | FullRun 밖에서 확인할 것 |
| --- | --- | --- |
| **QA10** |`final-success` +98 → Space → +99, 1초에 놓고 새로 1.5초 홀드. R11 `final-protect`는 방어 후 떼고 재홀드. `final-destroy`와 `final-inherit`는 파괴 후 +0과 +49 비교 | 취소 요청·소모 0, 성공·방어·파괴 첫 1초의 화면과 소리 일치, 방어 2.5초·파괴 3초 |
| **QA11** |+100 → 초심 7초 → 손을 떼고 상세에서 한 번 확인 → 본편 20초 → 자동 크레딧 → 결과 → 타이틀 → 새 회차 첫 강화 | 무입력과 문장별 입력 비교, 각 단계 중단·복귀. 일반 성공은 도감 전체 완성 5초를 재현하지 못한다. 동시 완성은 별도 저장 필요 |
| **QA12** |T01 완료 +0·10G에서 `over` 실패 → 3초 → 결과 → 재도전. `rescue`는 1에테르와 R08 판매를 추가해 구매 후 강화, 포기는 별도 시도 | 회생 안내와 실제 구매 후 입력 복구, 포기 시 3초 차단 생략, 재도전 재점화 |
| **QA15** |일반 대성공 확대가 보이는 회차에서 확대 중 허용된 타이틀 이탈 → 이어하기. 이탈 불가 시 해당 프레임 기록 | 이탈 전·복귀 후 카메라·색·음량·재생 속도·입력 잠금·활성 풀 수 비교. 늦은 콜백이 새 화면을 바꾸지 않는지 확인 |

### 일반 엔딩 회귀 · `51a7dd79` · Unity EditMode 통과

| 시험 | 기존 경로와 다른 전환 | 검증 |
| --- | --- | --- |
| LostResultReplyRestoresOnlyResultAfterNormalClear | 도감 신규 완성 없이 상세 → 본편 → 크레딧 → 결과 저장 직후 응답 유실 → 재접속 시 결과만 복원 → 타이틀 확인 → 다시 접속 → 새 회차 +1 | 최종 시도 1회, 각 단계 저장 1회, 결과 재조회 전 선택 차단과 확인 후 결과 소멸 |

원본 C#은 독립 Roslyn 컴파일을 통과했다. 임시 .NET 환경에서 Unity와 프레임 대기·요청 처리를 대역으로 바꿔 14/14 통과했다. 아래 `dd4f0dcc` XML은 기존 13건에만 해당한다.

### 실제 플레이 재개 순서

아래는 추가 확인 순서다. 첫 입력만으로 연타·지연·시청각 동기나 회차 전체를 통과 처리하지 않는다.

| 차수 | 대상 | 첫 차단과 재개 조건 |
| --- | --- | --- |
| 1차 | QA01~03·06~09 | 첫 강화 이후 연타·오류 → 콤보·성장 → 판매·구매·보관·교체 순으로 아래 판정표와 대조한다 |
| 1차 | QA02·15 | 강화 확정 전 이탈과 회차 중 포커스 이탈을 각각 재현한다. 같은 검·재화·잠금 복귀와 타이틀 재진입을 구분한다 |
| 2차 | QA04·05·10~12 | 보호·계승과 +99 분기, 엔딩·결과를 재현 가능한 저장에서 시작한다. 취소·방어·파괴와 성공·중단 후 같은 구간의 영상 및 소리를 대조한다 |
| 2차 | QA07·13~15 | 중첩 효과, 변경 묶음, 줌 도중 종료와 풀 회수를 확인한다. 두 화면 비율과 세 플랫폼 60초 측정은 별개다 |

### 결함과 담당 전달

- **가입 안내 겹침** — 원본과 후보 두 해상도에서 폼을 열면 제목과 안내가 분리되어야 하나 겹친다. UI/Core·씬 담당 integration에 두 해상도 재현을 전달했다. `f99e700d`에서 제목 겹침 해소를 확인했다. 등록을 제출하지 않고 Back으로 닫는다.
- **화면 가독성** — #284의 CPR-03 시너지 카드 줄 끝, CPR-05 보관함 선택 표시, CPR-06 안내판과 슬롯·구매 버튼 중첩, CPR-08 품절 문구, CPR-09 장비명과 모루 겹침은 같은 해상도의 수정 후 화면으로 다시 확인한다.
- **QA08 상품 표시** — 1440×1080의 `local-bought.png`에서 첫째·셋째 상품 가격의 마지막 글자 `르`가 한 줄에 홀로 남는다. stage2에 전달했다.
- **QA08 상세창 교체 차단(CPR-07)** — `f99e700d` 1440×1080에서 Tab → Slot0 → Swap → 중앙 확인 시 Details(깊이 18)가 Accept(깊이 6)보다 먼저 검출됐다. `local-blocked2.txt`와 `local-hitdepth.txt`로 stage2·integration에 전달했다. #280에서 모두 2였던 Swap·Detail·Full 중 `c532410e`가 Swap을 3으로 올렸다. 위 `7ced9867`에서 상세·만석 모두 Accept 우선과 위치 교환을 확인했다.
- **QA01·07 기록음** — [독립 검토 #284](https://github.com/means-kim/Hephaestus-Forge/pull/284)의 CPR-01은 0.32초 뒤 예정된 SE25가 0.2초 뒤의 다음 타격에 의해 취소되는 코드 재현이다. flow가 [#291](https://github.com/means-kim/Hephaestus-Forge/pull/291)에서 수정과 대역 11건 통과를 보고했다. `f99e700d` 연타는 수정 전이다. 수정 후 소스 재생 표본은 위 두 번째 격리 Play에 기록했다.
- **첫 강화 가독성(CPR-02)** — `local-first.png`의 1 COMBO 중앙에 금색 테두리가 겹치고 장비명 뒤로 모루 선이 지나간다. `local-hud1440.png`에서도 같은 현상을 visual이 확인했다. forge는 38pt 글자 위 고정 96×48 테두리를 확인했다. [#287](https://github.com/means-kim/Hephaestus-Forge/pull/287)의 `7e6ef0c5` 이후 `7ced9867` 1920×1080에서 1 COMBO 분리를 확인했다. 두 해상도 경계값은 재확인한다. 장비명은 visual이 씬 담당에게 전달한다.
- **QA07·13·15 공통 효과** — flow 제보와 `f024de16` GameScene을 대조했다. GameInstaller가 가리키는 GameFeelView(2086096486)의 `_hit`·`_particles`·`_flash`가 모두 fileID 0이다. 씬 담당에게 의도와 연결 확인을 요청했다. 일반 망치 정지나 ForgeSparkView만으로 공통 Animator·풀·섬광을 판정하지 않는다. 연결 후 flow·visual이 타격 중 이탈과 복귀를 확인한다.

## #272 이후 통합 EditMode

**`Logs/core-9865ee83-20261223-201755.xml` · 1,441/1,441 통과.** 실패·미결·건너뜀은 각각 0건이다. #312의 `2991673b`가 포함됐고 FullRunTests 소스와 XML에서 일반 엔딩 회귀를 포함한 14개 시험 이름과 통과 상태가 모두 일치했다. 이 후보는 #320의 `453c4de0`과 아이콘 수정 `b252ca29`를 포함한다. 포기 확인 중 Esc와 도감 아이콘의 실제 화면은 미확인이다.

`Logs/core-72d1cd62-20261223-195757.xml`은 1,402/1,402 통과, 기존 FullRun 13/13이다. 신규 `51a7dd79`는 포함되지 않았다. 위 격리 Play 관찰과 별도로 집계한다.

[#272](https://github.com/means-kim/Hephaestus-Forge/pull/272) 최종 `031b525bd24ad5fc31fb044ef212001a35f8c035`가 아래 두 후보의 조상임을 확인했다. XML 파일명의 후보를 Git 이력과 대조했고, 각각의 FullRunTests 13개 이름이 최종 코드와 일치했다. 실패·건너뜀·미결은 모두 0건이다. 같은 시험은 한 번만 센다.

| 통합 로그 | 전체 통과 | 회차 통과 | 적용 범위 |
| --- | ---: | ---: | --- |
| `Logs/core-743c0ec2-20261223-190715.xml` | 1,254/1,254 | 13/13 | 통합 담당 확인. `integration/next` `d57f3e8b` 및 [#274](https://github.com/means-kim/Hephaestus-Forge/pull/274) `main` `7d5e6586`과 트리 `f4f077d05370` 동일 |
| `Logs/core-71d357a7-20261223-190603.xml` | 1,257/1,257 | 13/13 | 주기 저장 변경 `e8087bd1` 포함 별도 후보. #274 전체 결과로 사용하지 않는다 |

### 통합 후보의 최초 실패 8건과 재검증

**재검증 결과** · `Logs/core-dd4f0dcc-20261223-194239.xml`에서 1,306/1,306 통과했다. 실패·미결·건너뜀은 각각 0건이다. 아래 최초 실패 8건을 전체 시험명과 매개변수로 대조해 각각 한 번씩 통과했음을 확인했다. FullRunTests는 두 배치 모두 13/13이다. QA08 상세 교체는 별도 격리 Play에서 확인했다.

`Logs/core-7ced9867-20261223-193407.xml`에서 전체 1,303건 중 1,295건 통과, 8건 실패, 미결·건너뜀 0건이다. #272 최종 `031b525b`가 포함됐고 FullRunTests 13건은 모두 통과했다. 아래는 이 XML의 실패만 분류한 것이다.

| 시험 | 최초 실패 | `dd4f0dcc`에서 바뀐 시험 조건 |
| --- | --- | --- |
| AnalyticsQueueTests 5건 | 인증 갱신 뒤 declined·rejoined·switched에서 예상 1회, 실제 2회. unchanged와 갱신 전 거절에서 NullReferenceException | 인증 대역의 `_refreshOwner`를 현재 플레이어로 지정 |
| AnalyticsWiringTests 1건 | 계정 전환 후 이벤트 목록에서 `tutorial_help_open` 누락 | 실제 로그아웃 흐름처럼 튜토리얼 이력을 초기화 |
| PlayTimeTests 2건 | 동시 포커스·일시정지의 두 순서에서 `ShouldRunBehaviour()` 단언 발생 | 전체 오브젝트에 SendMessage를 보내던 시험을 PlayTimeBinder의 해당 메서드만 호출하도록 변경 |

두 후보의 제품 코드와 씬은 동일하다. 재검증 후보에는 [#284](https://github.com/means-kim/Hephaestus-Forge/pull/284) `28fdf72c`의 독립 시험 3건과 검토 문서도 추가됐다. 기존 1,303건은 그대로이며 추가된 3건은 ClaudePlayRegressionTests의 단일 타격 기록음·기록 없는 타격·최소 간격 연타 시험이다. 모두 통과했으며 실제 오디오 청취와는 구분한다.

### 이전 기준선

**[#267](https://github.com/means-kim/Hephaestus-Forge/pull/267) 기준 Unity EditMode 전체 1,242/1,242, 회차 10/10 통과.** 통합 담당의 회신과 `Logs/core-09c76aa-20261223-183918.xml`을 대조했다. 실패·미결·건너뜀은 0건이다. `09c76aa`와 `integration/next` `df4fdca`의 차이는 재화 작업표와 통합 확인 문서뿐이며 `main` `7b198c2`와 후자의 트리가 같다. 원본 시험명과 XML이 일치한 아래 기존 8건과 후속 2건만 포함한다.

`07294b7`은 1,192건 중 회차 8건, `447e275`는 1,217건 중 회차 10건을 포함해 모두 통과했다. 늦은 완료 진단 순서를 보완한 뒤 `ecfb210`에서도 전체 1,225건과 회차 10건이 통과했다. 배치 간 같은 시험은 합산하지 않는다.

## 배치 검증 이력

- `93ac8a0`은 #240의 `96a4fb0`을 포함한다. `Logs/core-93ac8a0-20261223-180736.xml`에서 회차 8건 통과, 전체 1,173건 중 1,172건 통과. 유일한 실패는 `ContentEventTests.CardClickPublishesIdButRestoringSelectionDoesNot`였다. R20 카드 클릭 시 열람 상태가 없어 `OpenCodexUseCase.ReadingSuspended`에서 NullReferenceException이 발생했다.
- `5674968`은 `integration/next`의 `6fea4b0`과 #240만 합친 후보다. `Logs/core-5674968-20261223-180925.xml`에서 회차 8/8 통과. 도감 시험은 포함하지 않았다.
- stage2가 `4d6b68a`에서 시험에 열람 상태를 연결했다. `Logs/core-64cb762-20261223-181114.xml`에서 회차 8건과 도감 카드 클릭 시험을 포함해 1,175/1,175 통과했다. R20 알림이 한 번만 발생해 도감 시험 실패 건은 종결한다. 배치 간 동일 시험은 중복 집계하지 않는다.

## #267 이후 추가한 회차 시험 · #274 EditMode 통과

| 시험 | 입력과 재현 순서 | .NET 대역 관찰 | 경계 |
| --- | --- | --- | --- |
| StaleReplacementReturnsToUpdatedRun | +1에서 이탈 → 타이틀 조회 → 같은 검 +2와 저장 버전 증가 주입 → 새 게임 거절 → 재조회·이어하기 | 새 회차·결과 생성 없이 같은 ID와 검으로 +2 복원 후 +3 | SAV-09의 VERSION_CONFLICT 응답을 모의했다. SAV-07의 불완전한 밸런스 규칙 거절은 별도다 |
| SpentCodexRefreshReturnsOnlyOnRetry | 유물 20종 등록 계정에서 무료 1회 사용 → 강화 → 관리자 재생성·복귀 → 포기 → 재도전 | 최대 1회·미열람 1건 유지, 잔량 0 → 새 회차 1. 등록 20종 유지 | [도감 §6](../features/codex/spec-fixed.md)의 확정 잔량을 응답에 주입했다. 서버 지급 계산과 중복 보상은 미확인 |
| CompletedSpecialBlessingSurvivesRetry | +99 파괴·특별 획득 → 완료 신호 → 타이틀 복귀·포기 → 같은 로그인으로 재도전 → +99 재개·다시 파괴 | 첫 특별 스킵 불가, 다음 특별 허용, 일반 미시청·특별 저장 대기 유지 | [버프 확정본](../features/buff/spec-fixed.md)의 완료 신호를 대신 보냈다. 실제 스킵 입력·저장·재로그인은 미확인 |

`243c74d`의 모의 상태 전환 13건은 Windows .NET 대역에서 통과했다. 원본 FullRunTests와 EquipmentTestData는 통합 후보의 참조 DLL(SHA-256 앞 12자리 `5D66B921278D`)로 .NET SDK 10.0.400 Roslyn C# 9 독립 컴파일을 통과했다.

임시 별도 컴파일에서 NUnit 3.14와 실제 홀드 버튼·최종 강화 유스케이스·관리자·도메인 코드를 사용했다. 복사본의 UniTask를 Task로 바꾸고 프레임 대기는 수동 큐로 진행했다. Unity 컴포넌트·포인터·Mathf, 요청 관리자와 기획 데이터 로딩은 대역으로 교체했다. 각 시험마다 SetUp 후 열거자를 끝까지 실행했다. 이 검사는 Unity의 실제 프레임 순서나 직렬화 보존을 보증하지 않는다. 재검증 기준은 저장소의 원본 시험이다.

## 릴리스 미확인 목록

| 우선순위·담당 | 확인한 근거 | 재개 조건과 남은 판정 |
| --- | --- | --- |
| integration | 4차 `678e7de6` 회차 14/14 통과, 동일 DB 씬 재로드 확인 | `f99e700d`의 격리 Play에서 +22까지 확인했다. CPR-07 상세·만석은 `7ced9867`에서 확인했다. 종료 후 영속성은 별도 환경이 필요하다 |
| P0 · visual·flow·forge·stage2 | [#242](https://github.com/means-kim/Hephaestus-Forge/pull/242) 입력·잠금, [#243](https://github.com/means-kim/Hephaestus-Forge/pull/243) 거래 복귀, [#246](https://github.com/means-kim/Hephaestus-Forge/pull/246) 최종·종료 경계의 기능 시험과 대조 | 같은 후보의 두 해상도 녹화 수령 시 QA01~12·15 대조. 실제 홀드·잔여음·늦은 콜백과 중복 보상부터 확인한다 |
| 화면·성능 · visual·flow | [#245](https://github.com/means-kim/Hephaestus-Forge/pull/245) 후 [#267 정적 대조](../parallel/audio-map.md)에서 음원 75/139종과 승인 그림 30/30종 참조. 두 해상도 유물·배지 미리보기는 원본 `7972111` 기준 | QA14는 변경된 후보 화면에서 가림·경계와 실제 출력 확인. QA13은 동일 후보의 세 플랫폼 60초 측정 대기 |
| 저장·서버 · save·kpi | 모의 응답은 저장 결과를 주입한다. [기존 서버 사례](cases/data-save.md)의 SAV-TC-19는 확정 요청 재전송을 다룬다 | 동일 버전 서버 근거 수령 시 포기 응답 유실, 최종 판정·보상 중복 여부를 대조한다. 실서버 직접 검증은 수행하지 않았다 |

첫 배치 `2c74d64`의 공용 요청 시험 실패 2건은 `5faa254`의 개별 값 비교 수정 후 1,093/1,093 통과했다. 이 두 배치의 회차 시험은 이전 3건이므로 현재 13건 집계에서 제외했다.

## 후속 회차 두 건 · bfc3326

기존 HoldButtonViewTests의 시간 경계, EnhanceStorageTests의 단일 요청, FinalChallengeSequenceTests의 방어 연출은 다시 시험하지 않는다. 두 경로 모두 HoldButtonView.Completed로 FinalEnhanceUseCase를 실행한다. 모의 저장소에서 생략한 RunEnded 신호는 타격 시작 때 전달한다.

임시 복사본에서 취소 호출을 생략하면 복귀 후 요청이 1건 발생했다. 별도로 최종 완료 시 회차 ID 대조를 제거하면 새 회차가 종료됐다. 후자는 회생 상태를 읽기 전에 종료 여부를 단언해 원인을 표시한다. 두 변경은 제품 코드에 적용하지 않았다.

| 시험 | 재현 입력 | 447e275 EditMode·독립 .NET 관찰 | 실제 화면에서 추가 확인 |
| --- | --- | --- | --- |
| CancelledHoldResumesThroughDefenseAndRetry | +99에서 1.2초 홀드 취소 → 타이틀 → 이어하기 → 무입력 2초 → 새 홀드로 R11 마지막 방어 → 다시 홀드해 성공 → 엔딩 완료 신호 → 재도전 | 취소·복귀까지 요청 0건, 같은 검과 R11 유지. 방어·성공 시도 ID 두 개, 게임 오버 0회, 새 회차 +1 가능 | QA10·11·12·15. 게이지·선택 초기화, 방어 2.5초 뒤 새 입력, 상세와 도감 이후 본편·크레딧, 재도전 시 재점화 한 번 |
| LateFinalRevealCannotLeaveNewRunAfterTitle | 홀드 완료 → 성공 응답 반영 후 결과 연출 대기 → 취소·타이틀 이탈 → 본편 전 저장 조회 → 새 게임 → 이전 연출 완료 | 타이틀 조회 뒤 birth 없음. 시도·이탈 각 1회, 새 회차 +0 유지, 이전 엔딩 저장 0회, 입력과 타이머 복원 후 +1 가능 | QA11·15. 실제 종료 시 남은 확대·입자·재생 속도와 이전 음원 정리, 새 장비 표시와 입력 확인 |

## 07294b7에 포함된 회차 시험 8건

재현 시 EditMode 필터 `FullRunTests`를 사용한다. 각 시험은 새 모의 저장으로 시작한다. 판매는 기존 SellManager 처리기에 전송 함수만 주입하고 나머지 거래는 저장소 대역이 공유한 스냅샷을 쓴다. 아래 금액과 판정은 시험 입력이다. 요청 중단 두 건은 예외 후 회차 이탈을 직접 호출하며 실제 통신 재시도는 검증하지 않는다.

| 시험 | 입력과 중단 지점 | 기대값 | EditMode·독립 .NET 관찰 |
| --- | --- | --- | --- |
| ClearAfterTradeResumeAndRetry | 저장 없음 조회 → 첫 시작 → +1 판매 → R01 구매 → +5를 세 번째 칸에 보관 → 타이틀·이어하기 → 새 검 +1과 교체 → +50 이어하기 → +99 요청 전 재실행 | 에테르 3→2, R01 한 개와 구매 표시 유지. +5 보관 뒤 배경 2, 원래 검으로 +99, 보관 검 +1, 배경 7. 일반 강화 차단·최종 0G 허용 | UUID·단계·잔액·입력 단언 통과 |
| 같은 시험 후반 | 최종 성공 → 초심 → 상세 → 55종 도감 완료 신호 → 본편 8초·크레딧 5초·결과 선택 전 각각 관리자 재생성 및 조회 → 재도전 두 번 | 본편·크레딧은 해당 단계, 결과는 선택 가능 상태로 복구. 단계 저장은 ending → credits → result 각 한 번. 새 회차 하나에서 보관함·유물·상품·에테르 초기화 후 +1 가능 | 단계 순서·재시작 횟수·다음 강화 통과 |
| QuitBeforeStoryReturnsToTitleAfterClear | +99 저장 이어하기 → 성공 후 birth에서 종료 → 재조회 → 새 게임 | [Q20](../features/data-save/spec-fixed.md)에 따라 조회 응답에서 birth 결과 제외. 엔딩·재도전 없이 새 회차 진입 | 이전 결과 없음, 단계 저장 0회, 새 ID 확인 |
| ExhaustionEndsOnce | 강화 후 이탈 → 회생 불가로 복귀 → 입력 잠금 해제 → 재도전 | 잠금 중 게임 오버 0회, 해제 후 1회, 결과 game_over | 횟수와 새 회차 +1 통과 |
| AbandonSkipsGameOver | 회생 가능으로 복귀 → 포기 두 번 → 결과 미확인 종료·재조회 → 재도전 | 포기 한 번만 수락, 게임 오버 0회, abandoned 결과 복귀 | 중복 거절·결과·다음 강화 통과 |
| InterruptedGameOverRestoresOnlyResult | 게임 오버 완료 대기 중 타이틀 → 같은 실행에서 조회 → 재도전·+1 → 이전 연출 완료 | 종료 결과 한 번만 선택, 이전 완료로 새 회차 이탈·결과 재개 없음 | 이탈 횟수 유지, 결과 없음, 입력 가능 |
| DefenseThenDestructionResumesWithInheritedSword | +99 R11 마지막 방어 → 타이틀·이어하기 → 새 시도 실제 파괴 → S05 +49 계승 → 완전 재실행 → 대성공 +2 | 방어 시 검 유지·R11 소진·재도전 0G, 파괴 시 새 UUID에 SB04 귀속. 최고 +99와 배경 7 유지 | +49 복구 및 같은 검 +51, 귀속과 시너지 대기 효과 모두 해제 |
| LostAbandonReplyRestoresResultUntilTitleConfirmation | 포기 저장 직후 응답 유실 → 재실행 → 결과에서 타이틀 선택 → 재실행 → 새 게임 | 미확인 abandoned만 복구하고 확인 뒤 재표시·자동 재도전 없음 | 포기 요청 1회, 새 ID로 +1 통과 |
| InterruptedFinalBeforeCommitWaitsForFreshAttempt | +98→99 → 최종 확정 전 요청 중단 → 이어하기 → 새 시도 | 첫 시도 타격·공개 0회, 같은 검 +99 대기, 재접속으로 요청 추가 없음 | 서로 다른 시도 ID 두 개, 새 시도에만 타격 → 공개 순서와 birth 확인 |

## QA01~15 대응과 화면 요청

아래 기능 시험 18개 클래스를 중복 없이 대조했다. `7ced9867`과 `dd4f0dcc`는 각각 421/421, `743c0ec2`는 401/401 통과했다. 회차 13건과 별도다. #267의 같은 클래스는 399건이었다. 아래 입력은 실제 화면에서 확인할 절차다.

visual에 두 해상도의 기록과 구간별 재개 요청을 전달했다. 원본 캡처·정적 음원 연결·EditMode 결과를 후보의 화면 통과로 집계하지 않는다.

| QA | 모의 회차와 기능 시험 | Play에서 확인한 범위와 남은 판정 | 재현 입력과 기대값 | 담당 |
| --- | --- | --- | --- | --- |
| QA01 | 순차 강화만. EnhanceTests·RunVersionTests | 첫 +1, 약 0.2초 간격 5회에 응답 로그 +3건. 지연별 판정 미확인. CPR-01 수정 후 일반 기록음 소스 재생 관찰 | 0·100·300ms 지연에서 0.2초 연타·재전송. 예약 0, 접촉·결과 각 1회. SE01과 접촉 프레임 비교 | forge·flow |
| QA02 | 최종 확정 전 중단과 콜백 0회. EnhanceTests | 확정 전 재시도와 확정 후 응답 유실 복원 확인. 오류음 미확인 | 타격 직전 통신 중단 후 복귀. 실패·파괴음 없이 다시 입력 가능 | forge·save |
| QA03 | 성공·대성공·방어·파괴 상태만. ForgeFeelTests | 일반 성공과 실패, 최종 방어·파괴 관찰. 무음 8종 식별 미확인 | 무음 8종 비교. 방향·형태로 판독하고 실제 파괴만 검 분리 | forge |
| QA04 | 미포함. BuffEffectVisualTests | qa04에서 +50 → +40, 계승 없음. 연출 전 구간 미확인 | R19·S05 동시 +51 → +41은 하락만, 다음 파괴에서 +20 계승 1회. +51 → +25는 R19 없이 비교 | forge·visual |
| QA05 | +99→49와 SB04 복구. BuffPresentationTests | 최종 파괴 후 +0과 S05 +49, 축복 4개 관찰. 일반 파괴 미확인 | S05 기본 +0, +51→25·+99→49. 지급 0~4개, 새 검 한 번, 일반 1.5초 이내 | forge |
| QA06 | 교체만, 콤보 0 고정. ComboVersionTests | 1·5·8 COMBO 테두리 겹침(CPR-02). 후속 1 COMBO 분리, 경계별 강조 미확인 | 1·5·10·20·30·50 전후와 건너뛰기, S06 잔여·교체 비교. 도착 구간만 강조 | forge |
| QA07 | 중첩 없음. GameFeelTests | 중첩 미도달. `_flash` 미연결 | +49 검·최고 +49에서 대성공 +3. 콤보 48 → 50과 49 → 51을 구분한다. 확대·섬광 각 한 번, 슬롯·알림 전부 표시 | flow·visual |
| QA08 | ClearAfterTradeResumeAndRetry 거래·복귀. EnhanceStorageTests·SellTests | 판매·구매·이동·보관, 이전 하단 직접 교체, 후속 상세 취소·교체와 만석 교체, 판매 후 보관·5개 일괄과 자동 판매 1회 관찰 | 4→5칸 경고, 무료 교체, 연속 판매, 상한·0 보상·재전송, 취소·실수령·B02 복원과 입자 중복 확인 | stage2·forge |
| QA09 | 최고 단계와 활성 검 구분. RunManagerTests·ForgeMotionTests | +15 → 판매 후 +0 → +22 표본. 배경 유지·검 주변 효과 변화 관찰. 다중 돌파 시간 미확인 | +13→26 뒤 자동 판매·하락·교체·복귀. 최고 배경 유지, 오라만 현재 검 추종 | flow·forge |
| QA10 | +99 중단·성공·방어·파괴 후 장비와 입력 상태. HoldButtonViewTests·FinalChallengeSequenceTests | **미충족** · 4차 첫 성공 SE29 소스 1.014초. 타격 전 +100과 변경된 검이 노출됐다(CPR-16) | 홀드 도중 이탈 후 복귀. 소모·자동 시도 0, 새 홀드 필요. 성공·방어·파괴 첫 1초 동일, 방어 2.5초·파괴 3초 | flow·forge·save |
| QA11 | ClearAfterTradeResumeAndRetry·QuitBeforeStoryReturnsToTitleAfterClear. 일반 엔딩 응답 유실은 EditMode 통과. 도감 완료는 신호 대역. EndingVisualTests·CodexTests | 4차 상세 해제 → 전체 완성 5초 → 본편 재로드·세 문장·두 강조 확인. 크레딧 0초 재개 확인. 4차 결과 미도달 | 초심 7초 → 입력 해제 후 상세 확인 → 동시 완성 5초 한 번 → 본편 20초 → 자동 크레딧 → 결과. 각 구간 중단 후 위 복귀 기준과 비교, 보상 재지급 0 | flow·stage2·save |
| QA12 | 회생 불가·포기·게임 오버 중단·응답 유실 후 타이틀 확인. RecoveryVisualTests | 소진 결과·재도전, 회생 구매 후 강화·포기 확인. Esc 중첩 수정 후 재검증 필요 | 회생 가능·불가·포기 비교. 불가만 3초 차단, 포기 직행, 재도전 승인 후 재점화 | flow |
| QA13 | 미포함 | 플랫폼별 실측 없음 | PC·모바일·웹 동일 60초 강화·판매 입력. 효과량과 프레임 시간·GC·풀 최고치 기록 | flow·visual |
| QA14 | [#204](https://github.com/means-kim/Hephaestus-Forge/pull/204) 임시 Canvas 104/104 재사용 | 성공 효과·HUD 일부 관찰. 승인 효과 마지막 컷·경계 미확인 | 변경된 실제 화면에서 마지막 컷·피벗·행 순서·가림과 셰이더 경계 확인. 미승인 마스크 별도 보류 | visual |
| QA15 | 이탈 잠금·늦은 게임 오버 및 최종 성공 완료. ForgeTeardownTests·ContentTeardownTests | T01과 강화 후 포커스 복귀 시 일시정지 유지. Save → 타이틀 → Resume에서 +1 유지. 4차 일반 씬 재로드로 보관 검 유지. 줌·풀 미확인 | 확대 도중 타이틀 후 재진입. 카메라·색·음량·속도·풀·입력 복원, 이전 콜백 영향 없음 | flow·visual |

첫 시작은 빈 저장 조회부터 검증한다. T01 화면, 실제 홀드와 입력 장치, 도감 표시 시간, 서버 지급·동일 요청 재전송은 모의 시험의 판정 대상에서 제외했다. 재도전 응답 유실은 기존 RunManagerTests.RetryStartsOnceAndRecoversLostReplyWithCheckAndResume을 재사용한다.
