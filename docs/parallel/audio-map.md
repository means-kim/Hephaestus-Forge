# 음원 연결표

현재 파일 기준은 [음원 폴더](../../Assets/05_Audio/)의 WAV 139개다. BGM 15개, 환경음 8개, 효과음 113개, 대사 3개다. 아래 커밋별 수치는 당시 표본이다. 파일 등록이나 AudioSource 재생 로그만으로 실제 청취를 완료 처리하지 않는다. [AUD-01~03](../features/game-feel/tasks.md#공통-사운드와-믹싱)에서 공통 설정과 감쇠, 환경음을 관리한다.

## 2026-12-23 격리 Play 3차 · GF-01, QA02·04·08·10~12

`72d1cd62` GameScene, Unity 6000.3.22f1, 20:03~20:17 KST. 모의 인증과 PGlite 메모리 DB에 #313 `0e08afed`와 일치하는 cases.cjs를 사용했다. 시작 상태와 판정은 모의 설정이다. 이어하기에서 READY 11종을 확인한 뒤 Game View에서 Input System 키·마우스와 EventSystem 포인터로 조작했다. 아래 파일은 로컬 `Logs/visual-play/`에만 있다. 응답은 `qa3-cases.txt`, 콘솔 누계는 `qa3-boot.txt`와 `qa3-end.txt`를 대조한다.

| 구간 | 관찰 및 재현 | 근거 |
| --- | --- | --- |
| 1920×1080 최종 도전 | +98 → +99. 1초 홀드를 놓자 게이지 0, 최종 응답 없음. 새 1.62초 홀드에서 +100. R11 방어는 4.35초간 누른 채로 5/5 → 4/5 한 번, +99 유지. 다시 누르면 +100. | qa3-cancel99-events.txt, qa3-win.txt, qa3-defense.txt, qa3-rehold.txt |
| 최종음 | 성공 두 번 모두 공통 타격 소스가 0.123초와 0.113초 만에 꺼진 프레임에 SE25 전용 소스가 켜졌다. 첫 성공 혼합음에서 SE29 잔향이 끊기고 SE25가 들렸다. 방어와 파괴에서는 타격 소스가 약 1초 유지됐다. #336 전 관찰이다. | qa3-win.wav, qa3-break.wav, qa3-{win,rehold,def,break,legacy}-events.txt |
| 1440×1080 파괴 | 일반 파괴는 새 +0, S05는 +49와 대성공 100%. 축복 4개, SE39 피치 1 활성 구간 각 0.830초와 0.834초. 파괴 혼합음에서 축복음 확인. 1920×1080 후속 강화는 각각 10G로 +4, 대성공으로 +70. | qa3-newblade.png, qa3-legacybless.png, qa3-legacyhud.png, qa3-postDnext.txt, qa3-postI2.txt |
| 엔딩 | 첫 상세에서 입력이 풀리지 않아 Esc 후 계속하기로 진행했다. 다음 회차에서 마우스 입력만으로 상세까지 진행하니 계속하기가 활성화됐다. 플레이어 프레임 51208에 새 Space로 본편 진입, 51209에 해제. 첫 정지는 제품 결함으로 확정할 수 없다. 첫 본편 MU06 소스 20초, MU07 소스 약 19.97초, 감사 문구 → 결과 → 타이틀 → 새 게임. 크레딧에서 Esc와 탭 왕복 시 저장 메뉴 없음. Play 종료 시 DB가 사라져 강제 종료 복원은 미확인. | qa3-mouseDetail-frames.txt, qa3-newSpace-frames.txt, qa3-newstory-events.txt, qa3-thanks2.png, qa3-result.png, qa3-creditAway.txt |
| 회생과 소진 | 1440×1080 소진 결과와 재도전 확인. 회생에서는 부족액 10G와 상점 2번 안내. 두 해상도에서 가격은 별도 줄이고 구매와 잠금 버튼이 보였다. 1920×1080 포기 중 Esc로 일시정지 중첩, 계속하기 뒤 포기 확인 유지. 승인하면 finish_run 응답 1건. 별도 회생에서 R08 구매 후 0G 무료 강화 +1. | qa3-overend.png, qa3-prices1440.png, qa3-prices1920.png, qa3-giveEsc.png, qa3-yes.txt, qa3-free.txt |
| 거래·복귀 | +21 자동 판매 1,001,483G와 2에테르, 보관 +10~14 유지. 5개 일괄 판매 1,429G 추가 후 재진입 1,002,912G와 2에테르. +99는 자동 판매 정지. 처리 전 4회 유실 뒤 수동 재시도, 처리 후 1회 유실 뒤 자동 재시도 모두 +41, 999,547G. R19와 S05 동시 보유 시 파괴 대신 +50 → +40. | qa3-autobatch.png, qa3-batch.txt, qa3-target99.png, qa3-retried.txt, qa3-restored.txt, qa3-r19input.txt |

시작 오류·경고 0건에서 종료 오류 4건과 경고 1건으로 늘었다. 검색 인덱싱 예외 1건, equipment_021 키 누락 3건, 폰트 임포트 경고 1건이다. 장비 도감 두 번째 페이지 E21 그림 공백은 `qa3-e21detail.png`, +99 재화 가림은 `qa3-target99.png`, 결과 성장과 엔딩 겹침은 `qa3-result.png`에 남겼다. 이 후보 이후 수정분은 재생 검증에 포함하지 않았다.

## 2026-12-23 격리 Play 2차 · GF-01 일부

Unity 6000.3.22f1에서 `7ced9867`의 GameScene을 19:51~19:56 KST에 재생했다. 인증은 고정 대역, RPC는 PGlite 메모리 DB였다. 입력은 Input System 키 큐와 EventSystem 중앙 레이캐스트 후 포인터 이벤트 전달을 사용했다. 아래 파일은 codex-visual의 로컬 `Logs/visual-play/`에 있다.

| 화면과 입력 | 실제 관찰 | 근거 |
| --- | --- | --- |
| 1920×1080 첫 강화 안내 | Esc, Scene 탭 왕복, 일시정지 버튼에서 각각 계속하기가 안내보다 먼저 적중했다. 강화 응답 없이 +0 유지 후 새 Space로 +1. 두 해상도에서 콤보 테두리가 1 COMBO를 가리지 않았다. | qa2-esc.txt, qa2-pause.txt, qa2-first.png, qa2-first1440.png |
| 1440×1080 연속 Space | 간격 0.194초에서 강화 응답 1건, 0.257초에서 2건 증가했다. 두 번째 표본에서 SE25 전용 소스는 첫 입력 0.012초, 다음 입력 0.269초 뒤 0.367~0.946초에 재생 상태였다. | qa2-pair.txt, qa2-pair26.txt, qa2-pair26-events.txt |
| 1440×1080 보관함 | 상세에서 Esc로 확인만 취소 후 다시 교체했다. 상세와 만석 모두 Accept 정렬 3이 뒤 패널 2보다 먼저 적중했고 각각 교체 응답 1건, 활성과 첫 칸 +1 ID 교차 일치, 콤보 표시 해제. 상세 교체 후 저장과 이어하기에서 회차·위치·990G 유지. 만석 5번 판매 후 보관과 이어하기에서 새 +0과 5번 +1 및 915G 유지. 5개 일괄 판매 뒤 982G. | qa2-confirm.txt, qa2-swap.txt, qa2-resume.txt, qa2-fullswap.txt, qa2-sellresume.txt, qa2-all.png, qa2-bulk.png |
| 상점 | 1920×1080과 1440×1080 첫 상품 3개의 가격 끝 글자가 단독 줄로 떨어지지 않았다. #293 적용 전 표본이다. | qa2-shop1920.png, qa2-shop1440.png |

첫 연타의 혼합 출력 `qa2-pair.wav`에서 금속 타격과 배경 음악을 들었다. SE25 단독 청취와 개별 재생 횟수, 두 번째 응답 시각은 미확인이다. RPC 수는 응답 로그 줄 수다. 콘솔 오류는 시작 전 0건, 종료 직후 1건으로 검색 인덱싱 중 UnityEditor.Search.SearchDatabase에서 ArgumentOutOfRangeException이 기록됐다. `qa2-boot.txt`와 `qa2-end.txt`의 누적 수를 사용했다.

## 2026-12-23 마감 후보 · GF-01

#267의 `7b198c2`와 `df4fdca`는 같은 트리다. 전용 추출본 `hf-visual-7b198c2`의 Assets·Packages·ProjectSettings 3,595개 파일을 Git 객체와 비교했다. 줄바꿈 정규화 후 차이는 0건이다. WAV 139종의 .meta GUID를 Assets 전체의 .unity, .prefab, .asset, .anim과 대조했다. 직접 참조는 **75종**, 미참조는 **64종**이다. 중복 GUID는 한 번만 세었다. 동적 로드와 실제 출력은 미확인이다. 아래의 108종 표는 과거 기록이다.

| 폴더 | 연결 / 전체 | 직접 참조가 없는 음원 |
| --- | ---: | --- |
| BGM/Layers | 8 / 10 | MU03_03 Fate, MU03_04 Risk는 배치 미정 |
| BGM 직속 | 3 / 5 | MU01 Title, MU05 Over |
| SFX/Buff | 0 / 10 | SE23 Buff, SE23 B01~08 Blessing, SE24 BuffEnd |
| SFX/Codex | 1 / 4 | SE14_06 Tome, SE26 Dex, SE26_02 Register |
| SFX/Enhancement | 23 / 27 | SE03 Fail 원본과 02~04. 01만 결과음으로 연결 |
| SFX/Relic | 0 / 31 | SE14_07 Aura, SE21 공통·A~E·R01~20, SE37 01~03, SE38 Dissolve |
| SFX/Special | 8 / 9 | SE40 Rekindle. SE29는 `e8ff52b`에서 GameScene 전용 Clip에 연결 |
| SFX/Synergy | 0 / 8 | SE14_08 Rune, SE22 Synergy, SE22 S01~06 Seal |
| Voice | 0 / 3 | VO01 Hephaestus 01~03 |
| Ambience, SFX의 Combo·Economy·Shop·Storage·UI | 32 / 32 | 없음 |

기존 [ScreenAudioPlan](../../Assets/01_Script/UI/GameFeelArt/ScreenAudioPlan.cs)의 48종을 파일과 필드로 대조했다. 타이틀 버튼 6곳과 음악 8개 소스의 순서·반복·자동 시작 해제도 확인했다. [게임필 원문 §12](../features/game-feel/spec-original.md)에 따라 `3eae089`에서 다음 7개 필드를 연결했다. 모두 자동 시작을 끄고 MU04만 기존 반복 설정을 유지했다.

| 프리팹 | 필드 순서 | 음원과 재현 |
| --- | --- | --- |
| FinalChallenge | FinalChallengeView의 _music, _chargeSound, _cancelSound | MU04, SE28, SE28_02. 진입 → 홀드 → 중도 해제 → 재홀드 시 이전 소리 잔류 확인. 완주 후 SE29는 통합 담당이 GameScene에서 별도 확인 |
| Ending | EndingBirthView의 _strike, _music, _birthSound 및 EndingView의 _creditsMusic | SE01_Hammer_01, MU06, SE30, MU07. 첫 타격 기록 유무를 나눠 5.3초에 회상 또는 기본음 하나, 5.8초에 초심음 한 번, 크레딧 전환 시 MU06 정지 확인 |
| BuffEffects | BuffDestructionView의 _blessing | `e10a3f5`에서 SE39 연결. 최종 실제 파괴·획득 1~4개·미스킵일 때 문구가 나타난 첫 프레임에 1회. 무획득·보호·대체·일반 파괴 제외 |
| GameOver | GameOverView의 _extinguish | `7bec162`에서 SE31 연결. 회생 소진으로 Play 진입 시 재생하고 진행 중 추가 요청은 무시한다. 자발적 포기 및 회생 가능 시 무음 확인 필요 |

2026-12-24에 FinalChallenge의 `_music`을 `MU04_FinalLoop`(8초)로 바꿨다. 원본 `MU04_Final`은 1초이고 끝에서 약 18dB 줄어 매초 끊겼다가 다시 시작하는 것처럼 들렸다. 새 파일은 원본의 배음을 늘인 지속음에 원본 타건을 4초마다 겹쳐 만들었고 원본은 그대로 보존한다. 파일 구간별 음량만 측정했으며 실제 청취는 미확인이다.

### #267 후보 확인 범위

- **파일 청취** — 추출본 MU04·06·07, SE28·28_02·29·30·31·39를 48 kHz 24비트 PCM에서 16 kHz 16비트 모노로 변환해 개별 청취했다. SE28의 상승음·취소음과 SE29 타격음을 구별할 수 있었고 MU07은 20초 파일 끝에서 감쇠했다. MU06 40초와 MU07은 8초 단위로 나눠 들었다. 게임 내 전환·음량·반복은 판단하지 않았다.
- **SE39** — `528f192`에서 정상 종료 시 0.82초 소스를 풀 루트로 옮겨 표시 종료(최대 0.75초) 뒤에도 유지한다. BuffEffects에서 전용 소스의 부모가 BuffDestructionView인 조건을 확인했다. 최종 파괴 후 축복 획득 → 1.25초 이후 첫 표시 → 2초 정상 종료와 도중 스킵을 나눠 꼬리음과 재사용 시 중복을 비교한다.
- **GF-05·10·15** — 승인 그림 30종 모두 직접 참조가 있다. 아래 시트 검사와 구분한다. **GF-12**의 R18은 `01427f4`에서 다섯 슬롯의 _lava를 연결했다. QA13 공통 GameFeelView의 _hit·_particles·_flash는 GameScene 29026~29033에서 여전히 0이다. 개별 연출과 별도로 공통 타격에서 Emit 호출과 복원을 확인해야 한다.
- **SYN-15·19** — 후속 `ab67046`에서 S02 이름의 Galmuri11 advance 합계가 20에서 148.33으로 HUD 폭 140을 넘어 두 칸 모두 18~20 자동 크기를 사용한다. 18에서 최대 133.5다. S01 활성 → S03 추가 시 두 배지를 보이고 S03만 효과 대상으로 전달한다. 완성 전용 소스와 클립은 미연결이며 실제 중복음을 관찰한 것은 아니다.
- **후보 Play 미확인** — 12월 23일 18:59 KST 지정 경로에 실행 파일과 녹화가 없고 대화형 원본은 `7972111`이다. 동등한 오프라인 실행본이나 녹화에서 1920×1080·1440×1080 각각 HUD·슬롯 교환·이중 완성, +99 홀드 1.49초 이탈 및 재시도, 0.8초 확대 중 포커스·정지 교차, 공통 SE29 1회, 상세에서 도감 유무에 따른 MU06, 크레딧 재접속 및 MU07 종료, 소진·포기·재시도와 타이틀 복귀를 확인한다. 아래 원본 미리보기는 후보 재생 근거에서 제외한다.

### 승인 그림과 HUD 검증 근거

원본 `C:\Users\k_ms9\Hephaestus Forge`의 대화형 Unity 6000.3.22f1(PID 85360)은 전후 모두 main `7972111`, 변경·미푸시 없음, GameScene 1개 저장 상태, 프리팹 모드와 플레이 꺼짐이었다. 아래 정적 검사와 후속 미리보기 결과를 구분한다.

- **GF-05·10·15** — GameFeelArtTests의 승인 목록과 대조해 FX15~20, SS05~20, UI25~32 총 30종의 카탈로그 GUID를 확인했다. SS 16개 시트에서 메타의 내부 ID, 카탈로그, 애니메이션의 104칸 순서가 일치했다. SS13은 아래 중앙 피벗, SS17은 위 왼쪽부터 288×148 네 칸씩 두 행, 반복은 SS11·16·18이다. UI25는 FinalChallenge에 직접 연결되고 나머지 29종은 UI 코드의 ID 사용처가 있다. FX21~30·MK01~06은 연결하지 않았다. QA14 마지막 컷·루프·셰이더 경계와 실제 출력은 미확인이다.
- **GF-12 / REL-16·19** — RelicBar의 Slot0~4 형제 순서와 각 _effects → _slot 역참조, 장비·메시지·방패 등 레이어 필드를 확인했다. RelicEffectCue는 응답 SlotIndex로 선택하고 강화 보호음은 결과 쪽에 맡긴다. 슬롯별 _audio와 클립이 비어 있어 유물 전용음은 들을 수 없다. 개별 SE21은 등급 획득음까지 대체하므로 기존 보류를 유지한다. 재현은 R키 → 슬롯 교환 → R17 발동과 보호·마지막 소진 동시 응답 → 창 닫기 순이다. AN36 출발점, SE08 한 번, 잔상과 잠금 회수, 이동 실패 복원을 확인한다.
- **GF-12 / SYN-15·19** — HUD 2칸·팝업 6행·발동 레이어 2개가 서로 다른 참조다. `a25e808`에서 강조 5개 중심을 상단 기준 -92에서 슬롯의 -100으로 맞추고 연결선을 그리기 전에 실제 형제 좌표를 읽는다. 완성용 _audio와 _accents는 비어 있다. SynergyActivationFrameTests의 최초 1.5초·이전 회차 0.5초·재활성 0.3초, 이중 완성 중 닫기·재개를 재생하고 S05가 강화 발동과 중복되지 않는지 확인한다.
- **CUR-15** — GameScene의 HUD CanvasScaler(1920×1080, 일치율 0.5) 기준 1440×1080에서 유물 바 왼쪽은 논리 좌표 419.38이다. 기존 지출 영역 444~724가 첫 슬롯과 겹쳤다. `f53e01d`에서 증감은 264~414, 알림은 24~412로 조정했다. 1920×1080의 바 왼쪽은 548이다. 두 해상도에서 증감 4행과 관리 팝업 양 끝(중앙 ±788)이 계산상 범위 안이다. CurrencyHudRefreshTests의 상한 초과·비활성 후 복원에 대성공 비용과 환급 동시 표시를 더해 글자 잘림과 풀 회수를 확인한다. SE16은 비판매 골드 실증가만 HUD가 재생하고 개별·자동·일괄 판매는 SellEffectView가 맡는다. 각 판매와 실수령 0에서 중복·오재생 여부는 청취가 필요하다.

### 후속 미리보기와 시험 · 18시 KST

**원본 7972111** — 대화형 Editor에서 NewPreviewScene에 원본 프리팹을 복제하고 카메라로 1920×1080과 1440×1080을 렌더했다. 원본 GameScene은 저장하거나 재생하지 않았다. 유물 5칸, R18 툴팁과 상세, 활성 배지 2개, 목록 6행을 확인했다. 원본의 조립 검사에서는 BuffEffects·FinalChallenge·ForgeStage·Shop 3곳·Codex 2곳의 카탈로그 필드가 없었다. 후보에는 이 8곳과 RelicBar 5곳, 씬 5곳 모두 GUID가 있다. GF-05·10·15의 실제 타격·상점·도감·배경 재생은 후보에서 확인해야 한다.

| 범위 | 재현 및 완료한 확인 |
| --- | --- |
| SYN-15·19 | 기획표 R01·06·07·11·18을 보유하고 모든 시너지가 발견된 상태에서 관리창을 연다. S02·05·06 설명이 카드 밖으로 나가고 4:3에서 잘렸다. `e6a18ad`의 줄바꿈과 12~16 자동 크기를 임시 복사본에 적용했다. 재료 미보유 문구까지 포함해 두 해상도 모두 여섯 행의 실제 글자 경계가 462×69 안에 들어왔다. |
| REL-16·19 / GF-12 | `8bb51e4`에서 5개 슬롯에 FX01·02, SS02 4컷, 실제 카운터를 연결했다. R20은 모래시계 아이콘을 잔상에 사용한다. `c9966fa`에서 S01·02·03·04·06의 두 발동 레이어에 기존 그림을 지정했다. 최대 1.2배 확대 시 배지 간격을 -28에서 12로 수정했다. S05는 제외했다. R18 용암 시작점은 씬 연결이 필요하다. 미승인 FX23·27은 사용하지 않았다. |
| CUR-15 | `78dddce`의 에테르 궤적은 FX07을 쓰고 자동 표시와 입력을 껐다. `f870d0b`의 알림 설정을 적용한 임시 복사본에서 긴 소멸 문구의 마지막 음절이 따로 떨어지지 않았다. 양쪽 부족과 두 종류의 최대 long 소멸량을 동시에 넣어 387.2×66.13이 388×96 안에 들어왔다. 증감 4행, 경고, 두 발동 배지도 양 해상도에서 글자 영역을 확인했다. |

로컬 캡처는 `Logs/visual-managed/` 아래 `rules-*`(수정 전), `rows-*`(설명 수정안), `final-*`·`max-*`(긴 알림)이다. 임시 복사본의 설정 비교이며 후보 자체의 플레이 결과로 집계하지 않는다.

**GF-10·12 / AN36 후속** — 원본 `7972111`의 임시 복사본에서 R17 번개의 위끝과 실제 슬롯 중심, 아래 피벗과 장비 기준점을 비교했다. 5슬롯 × SS13 5컷 × 2해상도에서 최대 오차는 0.00037픽셀 미만이고 종료 직후 켜진 번개는 0개였다. 위치 검사용으로 5개를 함께 그리자 중앙 궤적이 시너지 배지 글자를 덮었다. 중앙 슬롯 한 개만 발동시킨 배치 시안에서 궤적을 RelicBar 첫 자식으로 옮겨 글자와 카운터가 보이고 좌표가 유지됨을 확인했다. `Logs/visual-managed/r17-*`와 `behind-*`에 비교 캡처를 남겼다. 후보에서는 SS13과 대체 궤적, R19 사슬만 이 순서를 쓰고 아이콘과 문구는 기존 위치를 유지한다. 실제 강화 응답 재생과 비활성화 후 회수는 후보에서 확인한다.

- 원본 시험 어셈블리의 메서드를 임시 씬 복제본과 모의 응답으로 직접 호출했다. RelicPanelCasesTests 4건, RelicDragResponseTests 11건, CurrencyHudRefreshTests 9건이 통과했다. 거절·취소·늦은 응답, 재활성화와 HUD 복원, 경고와 보상 이미지 재사용을 포함한다. 실제 키보드·포인터 입력과 재접속은 미확인이다.
- 작업 사본에서 Unity 참조 기반 Roslyn 컴파일과 변경 C# lint를 통과했다. 독립 NUnitLite에서 유물 19건, 시너지 12건, 재화 25건, 버프 12건, 회생 26건이 통과했다. 골드음 판정 메서드의 11개 입력은 별도 직접 확인했다. 네이티브 API가 필요한 유물 잠금 시험 1건은 독립 실행 오류였다. 통합 담당이 `e10a3f5` 포함 `93ac8a0`에서 RelicOverlayTests 8건과 GameSceneWiringTests 19건 통과를 전달했다. 이후 변경은 후보 배치에서 재확인한다.
- 원본과 작업 사본의 WAV 및 메타는 동일하다. Unity에서 MU04·SE01_01·08·16·28·28_02·29·30·31·39의 디코딩 신호를 읽었다. 무음 파일과 절댓값 1 이상 샘플은 없었다. 스트리밍 MU06·07은 WAV 원본 신호만 확인했다. 혼합 출력·중복음·실제 풀 회수와 셰이더는 후보 재생이 필요하다.

**R18 씬 연결 요청** — `ForgeStage/Background/LavaOrigin`은 `ForgeStageView.DrawLava`의 5단계 SS18 중심(0.25, 0.4)에 둔 빈 RectTransform이다. 원본 배경의 임시 복사본에서 아래 왼쪽 기준 1920×1080은 (480, 432), 1440×1080은 (240, 432)로 SS18 중심과 오차 0픽셀이었다. 통합 담당이 GameScene의 RelicEffectView 5개에 이 기준점을 _lava로 지정하고 R18 단독 충전과 보호를 구분해 확인한다. 이 연결 전에는 기존 슬롯 출발로 동작한다.

### 이전 연결표 · 10614ac

2026-12-23 `main`의 `10614ac` 기준 [음원 폴더](../../Assets/05_Audio/)의 WAV 108개를 대조했다. 모두 48 kHz다. 길이와 채널은 WAV 헤더를 기준으로 적었다.

| 구분 | 등록 | 연결 | 미연결 |
| --- | ---: | ---: | ---: |
| 강화 | 27 | 14 | 13 |
| 콤보·기록·성장 | 5 | 1 | 4 |
| 대장간 음악 | 10 | 1 | 9 |
| 대장간 환경음 | 8 | 0 | 8 |
| 조작·도감 | 9 | 2 | 7 |
| 금화·상점 | 8 | 0 | 8 |
| 보관함 | 5 | 0 | 5 |
| 타이틀·게임오버·대사 | 6 | 0 | 6 |
| 유물 | 30 | 0 | 30 |
| 합계 | 108 | 18 | 90 |

**연결**은 위 기준 커밋의 씬·프리팹·카탈로그에 해당 WAV의 GUID가 있다는 뜻이다. 한 파일을 여러 곳에서 써도 한 번만 센다. **할당 예정**은 [#217](https://github.com/means-kim/Hephaestus-Forge/pull/217)의 일괄 도구 대상, **씬**은 통합 담당자의 별도 연결 대상이다. **필드만**은 일괄 지정 대상이지만 재생 조건 또는 호출 연결이 남았다. **후보**와 **보류**는 일괄 도구에서 제외한다.

## 할당과 확인 순서

1. 통합 담당자가 #217·#221·#225·#228을 모아 컴파일한다. 프리팹은 `Assets/02_Prefab/` 아래의 Currency/CurrencyHud, GameFlow/ForgeMusic·Title·PauseRun, Shop/Shop, Storage/Storage 총 6개다. 강화 카탈로그를 합쳐 48종을 검사한다. 기존 리라 1종을 포함하며 타이틀 버튼 6곳의 반복 참조는 한 번만 센다.
2. `Tools/Hephaestus Forge/Screen Audio`의 1 Check Sources and Fields → 2 Assign Screen Audio → 3 Check Assigned Audio 순서로 실행한다. 다른 클립이 들어 있거나 필드가 없으면 저장 전에 멈춘다. 2를 다시 실행해 소스나 파일 변경이 늘지 않는지 확인한다.
3. `claude-stage2`가 씬의 SE25를 지정하고 판매 SE16과 함께 4 Check Loaded GameScene으로 확인한다. 전체 EditMode 외에 `ScreenAudioAssignmentTests.AllScreenAudioReferencesMatch`도 직접 선택한다. 실제 재생은 화면 확인이 허용된 뒤 확인한다.

16:45 배정에서 `codex-visual`은 코드와 음원 목록을 대조했다. 이 세션에서는 새 할당과 청취를 실행하지 않았다. 아래 필드명은 통합 예정 코드를 포함한다. 16:20 묶음에서는 새로 연결한 SE05·06·08·09·10을 확인했다. 임시 씬의 플레이 모드에서 합성 결과별로 `EnhanceSoundPlayback`이 선택한 클립과 중복 호출 차단을 확인했다. 각 클립을 `PlayOneShot`으로 재생해 5개 모두 `GetOutputData`의 신호를 확인했다. 실제 게임 내 음량 균형은 미확인이다. 전체 EditMode 시험은 1,004개 모두 통과했다.

## 사용자 결정이 필요한 음원

| 대상 | 결정할 내용 | 결정 전 동작 |
| --- | --- | --- |
| 강화·콤보 보조음 10개 | SE01 L1~6, SE02 L1, SE07 L1~2, SE10 L1의 동시 재생 조건, 시점과 음량 | [#225](https://github.com/means-kim/Hephaestus-Forge/pull/225)의 전용 필드만 할당한다. 기존 타격 0.08초를 유지한다 |
| SE03 실패음 | 현재 01을 유지할지, 기본 파일 또는 02~04로 교체할지 | 01 유지 |
| MU03_03·04 | 여덟 단계 밖에서 사용할 장면 또는 대체곡 여부 | 두 곡 모두 제외. 나머지 8곡의 배치는 확정 |
| 대장간 환경음 | BG별 반복음 조합·음량과 교차 감쇠, AM05·06·08에 대응하는 냉각·사슬·담금질 시점 | 반복은 아래 임시안으로 청취 확인. 세 단발음은 호출 전까지 무음 |
| 타이틀 버튼 | 6개 중 나무·종이 재질을 쓸 버튼 | 모두 기존 금속 클릭 유지 |
| MU05·VO01 | 게임오버와 결과 화면 중 음악 시작·종료 위치, 대사음의 적용 화면·간격·변형 선택 | 이번 할당 제외 |
| SE21 | 유물별 A~E 계열 대응, 공통·계열 대표음 선택과 R01~20 보조음을 겹칠 조건 | 개별 음원으로 등급별 획득음을 덮지 않는다 |

## 강화 결과와 타격

`SFX/Enhancement/`의 모노 음원이다. [EnhanceEffectCatalog.asset](../../Assets/07_Data/Enhance/EnhanceEffectCatalog.asset)의 `_results`는 아래 인덱스와 함께 `Type`을 확인한다. [결과별 명세](../features/game-feel/spec-fixed.md)에 따라 보호가 적용되면 원래 결과음 대신 보호음을 쓴다.

| 파일 | 길이 | 상태 | 필드와 재생 조건 |
| --- | ---: | --- | --- |
| `SE32_Swing.wav` | 0.08초 | 연결 | `_swingSound`. 휘두르기 시작 |
| `SE01_Hammer_01.wav` | 0.16초 | 연결 | `_strikeSound`. 기본 타격음 |
| `SE01_Hammer_02.wav`, `SE01_Hammer_03.wav`, `SE01_Hammer_04.wav`, `SE01_Hammer_05.wav` | 각 0.16초 | 연결 | `_strikeVariants[0]`부터 `[3]`까지 번호순. `_hammer`로 기본음 포함 다섯 개 중 하나 선택 |
| `SE04_Great.wav` | 0.48초 | 연결 | `_results[0].Sound` · GreatSuccess. 보장 효과와 겹쳐도 대성공 우선 |
| `SE02_Success.wav` | 0.19초 | 연결 | `_results[1].Sound` · Success |
| `SE03_Fail_01.wav` | 0.15초 | 연결 | `_results[2].Sound` · Failure. 현재 선택된 실패음 |
| `SE03_Fail.wav`, `SE03_Fail_02.wav`, `SE03_Fail_03.wav`, `SE03_Fail_04.wav` | 각 0.15초 | 후보 | 같은 Failure 행의 대안. 수정본과 기존 변형을 하나씩 비교하고 한 개만 지정 |
| `SE05_Slip.wav` | 0.23초 | 연결 | `_results[3].Sound` · Slip. 미끄러짐 |
| `SE06_Crack.wav` | 0.28초 | 연결 | `_results[4].Sound` · GreatFailure. 대실패 균열 |
| `SE07_Break.wav` | 0.70초 | 연결 | `_results[5].Sound` · Destruction. 실제 파괴 |
| `SE07_L1_Shards.wav` | 0.38초 | 필드만 | `_breakShards` · 실제 파괴의 파편 분리 시점에 쓸 보조음 |
| `SE07_L2_Rupture.wav` | 0.48초 | 필드만 | `_breakRupture` · 실제 파괴의 파열 시점에 쓸 보조음 |
| `SE08_Shield.wav` | 0.38초 | 연결 | `_protection.Sound`. 보호·대체 시 한 번만 재생하고 유물 슬롯에서 중복 재생하지 않는다 |
| `SE09_Guarantee.wav` | 0.50초 | 연결 | `_guaranteedSound`. 보장 효과가 적용된 일반 성공만 별도 분기. 공용 Success 행에 넣으면 모든 성공에 재생된다 |

[카탈로그 코드](../../Assets/01_Script/UI/Enhance/EnhanceEffectCatalog.cs)의 `Assign Enhancement Sounds`는 타격 5개, 휘두르기, 성공·대성공·파괴까지 9개만 지정한다. 이 메뉴는 실패음과 16:20에 연결한 5개를 지정하지 않는다. `EnhanceResultEffectView._audioSource`에서 `PlayOneShot`을 사용하므로 소스의 clip에 다시 넣지 않는다. 타격 시점은 현행 0.08초를 유지한다.

### 타격·성공 보조음

같은 폴더의 모노 음원이다. 아래 필드는 모두 `EnhanceEffectCatalog`에 있다. 무작위 타격 변형과 분리해 겹쳐 재생할 조건과 음량을 정해야 한다.

| 파일 | 길이 | 상태 | 용도 |
| --- | ---: | --- | --- |
| `SE01_L1_Edge.wav` | 0.10초 | 필드만 | `_strikeEdge` · 타격의 첫 소리 |
| `SE01_L2_Anvil.wav` | 0.18초 | 필드만 | `_strikeAnvil` · 모루 울림 |
| `SE01_L3_Body.wav` | 0.12초 | 필드만 | `_strikeBody` · 타격의 무게감 |
| `SE01_L4_Overtone.wav` | 0.20초 | 필드만 | `_strikeOvertone` · 배음 |
| `SE01_L5_Divine.wav` | 0.25초 | 필드만 | `_strikeDivine` · 신성 효과 |
| `SE01_L6_Fate.wav` | 0.23초 | 필드만 | `_strikeFate` · 운명 효과 |
| `SE02_L1_Bloom.wav` | 0.18초 | 필드만 | `_successBloom` · 성공의 잔향 |

## 콤보·기록·성장

`SFX/` 아래의 모노 음원이다.

| 파일 | 길이 | 상태 | 필드 또는 필요한 동작 |
| --- | ---: | --- | --- |
| `Combo/SE10_Combo.wav` | 0.15초 | 연결 | `EnhanceEffectCatalog._comboEntry`. `GetComboSound`에서 단계별 전용음이 없을 때 사용 |
| `Combo/SE10_L1_Chain.wav` | 0.16초 | 필드만 | `EnhanceEffectCatalog._comboChain` · 콤보 진입 보조음 |
| `Combo/SE11_ComboEnd.wav` | 0.18초 | 할당 예정 | `EnhanceEffectCatalog._comboEnd` · 일반 강화에서 `BreakCombo`가 참일 때 결과음 뒤 한 번. S06 잔여·교체·복원은 제외 |
| `Special/SE25_Reward.wav` | 0.55초 | 씬 | `GameFeelView._record` · `GameFeelEvent.Record`가 있는 공통 타격 종료 후 한 번 |
| `Special/SE27_Upgrade.wav` | 0.85초 | 할당 예정 | `ForgeMusicView._upgrade` · 성장으로 BG02~07에 진입할 때 한 번. 복원 제외 |

## 대장간 음악

`BGM/Layers/`의 스테레오 10곡은 각 60초다. [ForgeMusic.prefab](../../Assets/02_Prefab/GameFlow/ForgeMusic.prefab)의 `ForgeMusicView._layers`에는 AudioSource를 넣고 해당 소스의 clip에 WAV를 지정한다. Play On Awake는 끈다.

[회차 성장 단계](../features/game-flow/spec-original.md)와 [ForgeMusicMix](../../Assets/01_Script/UI/GameFlow/ForgeMusicMix.cs)는 8단계다. 사용자가 아래 8곡의 배치를 확정했다. 연결 상태는 표 상단의 `main` 기준이다. `claude-stage2`가 할당 도구를 실행하면 1단계 리라를 유지하고 2~8단계의 빈칸에 첫 소스의 설정을 복사해 각 곡을 지정한다. 반복을 켜고 Play On Awake를 끈다. 이미 채운 칸에는 소스를 추가하지 않는다.

| 파일 | 배치 상태 | 연결 상태 | 슬롯과 성장 단계 |
| --- | --- | --- | --- |
| `MU02_01_Lyre.wav` | 확정 | 연결 | `_layers[0]` · 1단계 +0, 리라 |
| `MU02_02_Bass.wav` | 확정 | 할당 예정 | `_layers[1]` · 2단계 +5, 저음 |
| `MU02_03_Pulse.wav` | 확정 | 할당 예정 | `_layers[2]` · 3단계 +15, 박동 |
| `MU02_04_String.wav` | 확정 | 할당 예정 | `_layers[3]` · 4단계 +30, 현악 |
| `MU02_05_Depth.wav` | 확정 | 할당 예정 | `_layers[4]` · 5단계 +50, 저음 보강 |
| `MU02_06_Variation.wav` | 확정 | 할당 예정 | `_layers[5]` · 6단계 +75, 변주 |
| `MU03_01_Brass.wav` | 확정 | 할당 예정 | `_layers[6]` · 7단계 +99, 금관 |
| `MU03_02_Choir.wav` | 확정 | 할당 예정 | `_layers[7]` · 8단계 +100, 합창 |
| `MU03_03_Fate.wav` | 보류 | 미연결 | 용도 결정 전까지 제외 |
| `MU03_04_Risk.wav` | 보류 | 미연결 | 용도 결정 전까지 제외 |

[ForgeMusicView](../../Assets/01_Script/UI/GameFlow/ForgeMusicView.cs)는 같은 DSP 시각에 모든 고유 클립을 예약하고, 단계가 오르면 앞 단계의 악기를 유지하며 0.72초 동안 음량을 바꾼다. 빈칸을 당겨 채우거나 같은 곡을 복제하지 않는다. 재생 확인 때는 60초 반복 경계, 성장·복귀 시 박자와 합산 음량, 최종 도전 진입과 회차 종료 시 감쇠·정지를 살핀다.

## 대장간 환경음

`Ambience/` 8개는 `ForgeMusicView`에 지정한다. [#221](https://github.com/means-kim/Hephaestus-Forge/pull/221)은 음악과 별개로 반복·단발 소스를 만들고, 복원 시 단발음을 생략한다. 최종 도전·게임오버·회차 퇴장·비활성화 때 정지한다. 아래 반복 배치와 0.72초 교차 감쇠는 청취 전 임시안이다.

| 파일 | 길이 | 상태 | 방식·필드·호출 조건 |
| --- | ---: | --- | --- |
| `AM01_FireLoop.wav` | 24초 | 할당 예정 | 스테레오 반복 `_fireLoop` · BG01~03 |
| `AM02_Ember.wav` | 0.60초 | 할당 예정 | 모노 단발 `_ember` · 성장으로 BG02 진입 시 `PlayEmber()` |
| `AM03_Bellows.wav` | 1.40초 | 할당 예정 | 모노 단발 `_bellows` · 성장으로 BG03 진입 시 `PlayBellows()` |
| `AM04_Lava.wav` | 25초 | 할당 예정 | 스테레오 반복 `_lavaLoop` · BG05 |
| `AM05_Cool.wav` | 0.54초 | 필드만 | 모노 단발 `_cool` · 냉각 시 `PlayCool()` 호출 필요 |
| `AM06_Chain.wav` | 0.91초 | 필드만 | 모노 단발 `_chain` · 장식 사슬 동작 시 `PlayChain()` 호출 필요 |
| `AM07_Sanctum.wav` | 24초 | 할당 예정 | 스테레오 반복 `_sanctumLoop` · BG04·06·07. BG08은 무음 |
| `AM08_Quench.wav` | 0.64초 | 필드만 | 모노 단발 `_quench` · 담금질 시 `PlayQuench()` 호출 필요 |

## 조작과 도감

`SFX/` 아래의 모노 음원이다. 연결된 두 곳은 필드가 참조하는 AudioSource의 clip을 사용한다.

| 파일 | 길이 | 상태 | 위치 또는 제안 |
| --- | ---: | --- | --- |
| `UI/SE12_Click.wav` | 0.09초 | 연결 | `GameFlow/Title.prefab`의 `TitleButtonFeedback._metal` 6곳이 소스 하나를 공유한다. 왼쪽 버튼을 누를 때 한 번만 재생 |
| `UI/SE12_02_Wood.wav` | 0.09초 | 할당 예정 | `TitleButtonFeedback._wood` · 6곳. `_surface`가 Wood일 때만 사용 |
| `UI/SE12_03_Paper.wav` | 0.09초 | 할당 예정 | `TitleButtonFeedback._paper` · 6곳. `_surface`가 Paper일 때만 사용 |
| `UI/SE12_04_Hover.wav` | 0.06초 | 할당 예정 | `TitleButtonFeedback._hoverSound` · 6곳. 포인터 진입 한 번. `_metal` 소스로 재생 |
| `UI/SE13_Deny.wav` | 0.13초 | 할당 예정 | `PauseRunView._denySound` · 다른 입력 잠금으로 직접 누른 일시정지 버튼이 거절된 경우. 요청 실패와 회생 경고 제외 |
| `UI/SE14_02_Gear.wav` | 0.18초 | 필드만 | `PauseRunView._settingsSound` · 설정 창의 닫힘 → 열림에서 `PauseRunBinder.PlaySettingsOpened()` 호출 필요. 최초 동의 안내 제외 |
| `UI/SE14_03_Pause.wav` | 0.22초 | 할당 예정 | `PauseRunView._pauseSound` · 버튼·ESC로 직접 일시정지에 진입한 때. 탭 복귀 제외 |
| `UI/SE14_04_Confirm.wav` | 0.12초 | 할당 예정 | `PauseRunView._confirmSound` · 저장 없이 나가기 확정 |
| `Codex/SE15_Book.wav` | 0.24초 | 연결 | `Codex/Codex.prefab`의 `CodexPageEffectsView._turnSound`. 책장 넘김을 등록·완성음과 구분 |

## 금화와 상점

`SFX/` 아래의 모노 음원이다. [판매 화면](../../Assets/01_Script/UI/Sell/SellEffectView.cs)은 금화 이동을 시작할 때 소스를 재생한다. [상점](../../Assets/01_Script/UI/Shop/ShopPopupView.cs)의 `_music`은 음악용이다. [#228](https://github.com/means-kim/Hephaestus-Forge/pull/228)에서 상점·보관함·일시정지 효과음은 화면별로 소스를 생성해 재사용한다.

| 파일 | 길이 | 상태 | 위치 또는 제안 |
| --- | ---: | --- | --- |
| `Economy/SE16_Gold.wav` | 0.24초 | 할당 예정 | `CurrencyHud.prefab`의 `CurrencyNoticeView._goldGainSound.clip` · `MotionRequested`로 받은 비판매 골드 실수령 증가만 재생. 소비·복원·에테르·실수령 0은 제외. 판매 3종은 [#218](https://github.com/means-kim/Hephaestus-Forge/pull/218)에서 `SellEffectView._sound.clip`에 별도로 연결했다. `summary.Gold > 0`일 때만 재생 |
| `Shop/SE14_05_Shop.wav` | 0.25초 | 할당 예정 | `ShopEffectView._shopOpenSound` · 상점 열림 한 번. 목록 복원 제외 |
| `Shop/SE18_Buy.wav` | 0.19초 | 할당 예정 | `ShopEffectView._buySound` · 구매 확정 후 한 번. 교체 확인·취소 제외 |
| `Shop/SE19_Refresh.wav` | 0.34초 | 할당 예정 | `ShopEffectView._refreshSound` · 무료·유료 갱신 성공 후 한 번 |
| `Shop/SE20_Lock.wav` | 0.16초 | 할당 예정 | `ShopEffectView._lockSound` · 선택 칸 잠금 성공 |
| `Shop/SE20_02_Unlock.wav` | 0.16초 | 할당 예정 | `ShopEffectView._unlockSound` · 선택 칸 잠금 해제 성공 |
| `Shop/SE36_Reveal.wav` | 0.38초 | 할당 예정 | `ShopEffectView._revealSound` · 신규 전설 카드 앞면 공개마다 한 번. 잠금 유지 상품 제외 |
| `Shop/SE36_03_Triple.wav` | 0.72초 | 할당 예정 | `ShopEffectView._tripleSound` · [상점 기준](../features/shop/spec-fixed.md)에 따른 새 전설 3개 동시 등장 시 개별음 대신 한 번 |

## 보관함

`SFX/Storage/`의 모노 5개를 `Storage.prefab`에 지정한다. [StorageSlotBarView](../../Assets/01_Script/UI/Storage/StorageSlotBarView.cs)의 열림·닫힘과 성공한 이동을 구분한다. 보관·교체 시점은 [보관함 명세](../features/storage/spec-original.md)를 따른다.

보관·교체는 기존 연출 길이를 넘기지 않고 중단하면 대기 중인 도착음을 취소한다. 실패와 복원은 제외한다.

| 파일 | 길이 | 상태 | 필드·재생 조건 |
| --- | ---: | --- | --- |
| `SE14_Panel.wav` | 0.19초 | 할당 예정 | `StorageSlotBarView._panelOpenSound` · 사용자가 상세 창을 열 때 |
| `SE14_01C_ChestClose.wav` | 0.20초 | 할당 예정 | `StorageSlotBarView._chestCloseSound` · 열린 상세 창을 직접 닫을 때 |
| `SE33_Store.wav` | 0.16초 | 할당 예정 | `StorageSlotBarView._storeSound` · 보관 성공 후 0.15초 |
| `SE34_Return.wav` | 0.20초 | 할당 예정 | `StorageSlotBarView._returnSound` · 교체 성공 후 0.20초 |
| `SE35_Glint.wav` | 0.24초 | 할당 예정 | `StorageSlotBarView._glintSound` · 칸 이동 성공 후 연출 종료 시점 |

## 타이틀·게임오버·대사

`23c26e4`에서 추가됐다. 이번 화면 일괄 할당에서는 제외했다.

| 파일 | 길이 | 상태 | 채널·연결 위치 |
| --- | ---: | --- | --- |
| `BGM/MU01_Title.wav` | 40초 | 후보 | 스테레오. `TitleView._music` 전용 소스의 clip. 반복과 종료 처리 확인 |
| `BGM/MU05_Over.wav` | 12초 | 보류 | 스테레오. `GameOverView._music`은 기존 음악을 감쇠한다. 이 곡의 시작 위치를 정한 뒤 별도 재생 경로 필요 |
| `SFX/Special/SE31_Out.wav` | 2초 | 후보 | 모노. `GameOverView._extinguish`의 clip. 회생 불가 시 화덕 소멸 |
| `Voice/VO01_Hephaestus_01.wav`, `Voice/VO01_Hephaestus_02.wav`, `Voice/VO01_Hephaestus_03.wav` | 각 0.085초 | 보류 | 모노. 대사 화면별 발음 간격과 변형 선택 규칙 필요 |

## 유물

`10614ac`에서 추가된 `SFX/Relic/`의 모노 30개다. 이번 일괄 할당에서는 제외했다. [RelicEffectView](../../Assets/01_Script/UI/Relic/RelicEffectView.cs)의 `Accent`는 [카탈로그](../../Assets/01_Script/UI/Relic/RelicAssetCatalog.cs)의 개별 소리가 있으면 획득과 발동 양쪽에서 기본음 대신 그 소리만 쓴다. 개별 보조음을 일괄 지정하면 등급별 획득음까지 대체된다. 대표음 1개와 보조음 1개 상한은 [게임필 원문 §12](../features/game-feel/spec-original.md)를 따른다.

| 파일 | 길이 | 상태 | 용도·연결 후보 |
| --- | ---: | --- | --- |
| `SE21_Relic.wav` | 0.28초 | 후보 | 공통 발동 `_trigger`. 보호 결과 SE08과의 중복 제외 |
| `SE21_A_Luck.wav` | 0.24초 | 보류 | 행운 계열 |
| `SE21_B_Trade.wav` | 0.20초 | 보류 | 거래 계열 |
| `SE21_C_Guard.wav` | 0.22초 | 보류 | 보호 계열 |
| `SE21_D_Fire.wav` | 0.26초 | 보류 | 불 계열 |
| `SE21_E_Time.wav` | 0.22초 | 보류 | 시간 계열 |
| `SE21_R01_Accent.wav`, `SE21_R02_Accent.wav`, `SE21_R03_Accent.wav`, `SE21_R04_Accent.wav` | 각 0.20초 | 보류 | R01~R04 개별 발동 보조음 |
| `SE21_R05_Accent.wav`, `SE21_R06_Accent.wav`, `SE21_R07_Accent.wav`, `SE21_R08_Accent.wav` | 각 0.20초 | 보류 | R05~R08 개별 발동 보조음 |
| `SE21_R09_Accent.wav`, `SE21_R10_Accent.wav`, `SE21_R11_Accent.wav`, `SE21_R12_Accent.wav` | 각 0.20초 | 보류 | R09~R12 개별 발동 보조음 |
| `SE21_R13_Accent.wav`, `SE21_R14_Accent.wav`, `SE21_R15_Accent.wav`, `SE21_R16_Accent.wav` | 각 0.20초 | 보류 | R13~R16 개별 발동 보조음 |
| `SE21_R17_Accent.wav`, `SE21_R18_Accent.wav`, `SE21_R19_Accent.wav`, `SE21_R20_Accent.wav` | 각 0.42초 | 보류 | R17~R20 개별 발동 보조음 |
| `SE37_01_Common.wav` | 0.25초 | 후보 | 일반 획득 `_common` |
| `SE37_02_Rare.wav` | 0.39초 | 후보 | 희귀 획득 `_rare` |
| `SE37_03_Legend.wav` | 0.60초 | 후보 | 전설 획득 `_legendary` |
| `SE38_Dissolve.wav` | 0.29초 | 후보 | 소진 `_deplete` |
