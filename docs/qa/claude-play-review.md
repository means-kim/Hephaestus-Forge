# 실제 Play 독립 검토

2026-12-23 20:40 KST · 담당 `claude-verify` · [회차 검증 기록](full-run.md) · [인수 기준 QA01~15](../features/game-feel/tasks.md) · [재현 시험](../../Assets/01_Script/Tests/EditMode/ClaudePlayRegressionTests.cs)

Editor는 `codex-visual`만 조작했다. 이 문서는 visual이 남긴 캡처와 기록, 같은 커밋의 코드, EditMode XML을 따로 읽고 대조한 결과다. 직접 플레이하거나 실제 서버에 접속하지 않았다.

**지금까지 본 범위에서 진행이 막히거나 저장을 잃거나 보상이 겹치는 결함은 남아 있지 않다. 다만 최종 도전의 결과가 타격 전에 드러나는 CPR-16은 확정본과 달라 출시 전에 고쳐야 한다. QA01~15 중 끝까지 확인된 항목은 아직 없다.** 첫 안내 중 일시정지(#285)와 보관함 상세·만석 창의 교체(CPR-07)는 `7ced9867`에서 고쳐진 것을 확인했다. `72d1cd62`에서는 +99 방어·파괴·계승, +100 엔딩과 새 게임, 게임오버와 구제, 응답 유실 복구, 자동 판매까지 진행됐다. `678e7de6`에서는 본편과 크레딧 도중 씬을 다시 불러온 뒤 각 구간이 처음부터 재생되는 것을 확인했다. 결과 화면 뒤의 새 게임과 WebGL은 아직 보지 못했으므로 출시해도 된다는 뜻은 아니다. 이전 버전 `f99e700d`의 회차는 유물 구매·이동을 거쳐 +22까지 도달했다.

## 검토한 버전

| 구분 | 커밋 | 다른 점 | 쓸 수 있는 범위 |
| --- | --- | --- | --- |
| 원본 | `7972111` | 통합 전 | 로그인·가입 화면만 |
| 후보 | `be893a9` | #269·#275·#280 없음 | 로그인·가입 화면, 포커스 복귀 |
| 격리 후보 | `f99e700d` | #274에 가입 폼 위치 수정 추가. #275·#280 없음. 인증은 고정 모의, 서버는 메모리 PGlite | 회차 화면과 입력. Play를 다시 시작하면 DB가 초기화되므로 재실행 복구와 실제 서버 저장은 판정하지 않는다 |
| 격리 후보 2 | `7ced9867` | 전체 EditMode 1,306건을 통과한 `dd4f0dcc`와 제품 코드·씬이 같다. #293·#299 없음. 인증과 서버는 위와 같은 모의 | 19:51부터의 `qa2-*` 기록. 입력은 실제 마우스가 아니라 Unity 이벤트로 넣었다 |
| 격리 후보 3 | `72d1cd62` | #275·#291 포함. 인증과 서버는 위와 같은 모의이고, 상태는 아래 `cases.cjs`로 만들었다 | 20:04부터의 `qa3-*` 기록을 Play가 끝난 20:17:10까지 봤다. 20:09:21부터의 입력은 플레이어 프레임에 맞춰 넣었다. 실제 키보드와 마우스는 아니다 |
| 격리 후보 4 | `678e7de6` | CPR-10~15 수정 포함. 인증과 서버는 위와 같은 모의다. 같은 Play에서 GameScene을 다시 불러오면 메모리 DB를 유지한다 | `qa4-*` 기록을 20:37:44까지 봤다. 크레딧 5.85초에서 창이 포커스를 잃어 멈췄고, 결과 화면과 새 게임 없이 Play가 끝났다. 캡처 31장은 모두 1920×1080이고 1440×1080은 없다. 씬을 다시 불러와도 정적 변수는 남으므로 브라우저 새로고침과 같다고 보지 않는다 |
| EditMode | `743c0ec2` | #274와 같은 트리 | 1,254/1,254, FullRun 13/13, 대응 기능 시험 401/401. 화면 통과로 세지 않는다 |

아래 파일은 모두 `codex-visual/Logs/visual-play/`에 있다. 19:33:12에 Play를 끝낸 시점까지의 기록을 봤다. CPR-01을 고친 #291과 CPR-02를 고친 #287은 `local-*`를 남긴 이 Play에 들어 있지 않다. `qa2-*`는 19:55:58까지 봤으며 두 수정이 모두 들어 있다.

## 찾은 문제

| ID | 문제 | 근거 | 담당 |
| --- | --- | --- | --- |
| CPR-07 · 해결 | 보관함 상세 창에서 연 교체 확인의 교체 버튼을 눌러도 뒤쪽 상세 창이 클릭을 가져간다 | `local-hitdepth.txt`, `local-swapped.png`, 아래 설명 | #280과 통합 수정으로 해결 |
| CPR-01 | 다음 타격이 0.32초 안에 오면 앞 타격의 기록음(SE25)이 나지 않는다 | 아래 설명과 재현 시험 | #291에서 해결. 실제 청취는 미확인 |
| CPR-02 | 콤보 장식 틀(UI26)이 글자보다 작고 글자 앞에 그려져 `COMBO`의 가운데를 가린다. 두 해상도와 1·5·8콤보에서 같다 | `local-first.png`, `local-hud1440.png`, `local-high.png`, `local-high2.png` | 1콤보 두 해상도에서 해결(`qa2-first.png`, `qa2-first1440.png`). 5콤보 이상 확인 대기 |
| CPR-03 | 시너지 목록의 설명이 카드 오른쪽 노란 장식 위까지 이어져 줄 끝 글자가 겹친다. 두 해상도에서 같다 | `local-relic.png`, `local-shop1440.png` | visual |
| CPR-04 | 공통 효과의 입자·섬광·정지 참조 세 개가 씬에서 비어 있다. `f99e700d`에도 남아 있다. 승인된 공통 그림이 없어 비워 둔 것이다 | GameScene의 GameFeelView(2086096486) `_particles`·`_flash`·`_hit` | 사용자 결정 대기 |
| CPR-05 | 보관함에서 고른 칸의 노란 선택 표시가 칸보다 작게 그려져 검 끝, 칸 번호, 이름 끝을 가린다 | 선택 전 `local-openstorage.png`, 선택 후 `local-choice.png`(1440×1080). `qa2-cancel.png`에도 남아 있다 | visual |
| CPR-06 | 안내 창이 안내 대상의 조작부를 가린다. 보관 안내는 3~5번 칸의 아래쪽을, 첫 구매 뒤의 유물 안내는 상점의 구매·잠금 버튼 줄을 덮는다. ‘다음’을 누르면 사라진다 | `local-store.png`, `local-bought.png`(1440×1080) | claude-stage2 |
| CPR-08 | 산 상품의 그림 위에 `품절` 글자가 배경 없이 겹쳐 읽기 어렵다. 상점 카드와 하단 작은 카드가 같다 | `local-bought.png`, `local-high.png` | visual |
| CPR-09 | 1920×1080에서 장비 이름이 모루 받침과 겹쳐 글자 가운데에 줄이 지나간다 | `local-high.png`, `local-high2.png` | 해결(`qa2-first.png`) |
| CPR-10 | 초심을 처음 등록할 때 도감 등록 창과 본편 첫 문장이 동시에 나온다 | `qa3-newstory.png`, 아래 설명 | flow. 등록 1초를 보인 뒤 본편을 시작하기로 총괄이 정했다. `678e7de6`에 수정 포함, 화면 확인 대기 |
| CPR-11 | 도감 등록 창에 초심 그림이 없고 이름 대신 `EQ-021`이 나온다. `ContentIcons`가 찾는 `equipment_021`이 카탈로그에 없다. 도감 책의 E21 카드도 비어 있다 | `qa3-newstory.png`, `qa3-e21detail.png`, 콘솔 오류 3건 | integration. `678e7de6`에 수정 포함, 도감 완성 화면에서 그림과 이름 확인(`qa4-badge55.png`). 도감 책의 E21 카드는 확인 대기 |
| CPR-12 | 신화의 완성 결과에서 ‘버프 지속’ 줄과 ‘+100 초심 엔딩 달성’ 줄이 겹친다. `RunResult.prefab`의 Growth 칸 높이는 112인데 글은 7줄이다 | `qa3-result.png` | visual. `678e7de6`에 수정 포함, 화면 확인 대기 |
| CPR-13 | +99 대기 화면의 어두운 테두리(`FinalChallenge.prefab`의 `Surroundings`로 보임)가 왼쪽 위의 골드와 에테르를 가린다. 9,988.61만 G가 ‘51만 G’만 남는다 | `qa3-target99.png`, `qa3-manual99.png`(1920×1080) | visual. `678e7de6`에 수정 포함, 1920×1080에서 해결 확인(`qa4-prewin.png`) |
| CPR-14 | 통신 지연과 끊김 안내가 영어로 나온다. 게임 화면은 한국어이고 영어로 정한 문서는 찾지 못했다. `RequestStatusView.cs`의 문장 세 개와 씬의 버튼 글자다 | `qa3-lost.png`, `qa3-lost4.png` | integration. `678e7de6`에 수정 포함, 화면 확인 대기 |
| CPR-15 | +100 성공에서 1초 길이의 최종 타격음(SE29)이 약 0.12초 만에 끊긴다. 파괴에서는 끝까지 난다 | `qa3-win-events.txt`, `qa3-rehold-events.txt`, 아래 설명 | flow. `678e7de6`에 수정 포함(#336), 바로 성공한 경로는 재생 상태로 해결 확인(`qa4-win-events.txt`, SE29 1.01초). 방어 뒤 성공 경로와 청취는 미확인 |
| CPR-16 | 최종 도전에서 타격 전에 결과가 드러난다. 홀드가 끝난 직후 이름이 ‘초심 +100’으로 바뀌고 검 그림도 바뀐다 | `qa4-win0.png`~`qa4-win2.png`, 아래 설명 | forge. 출시 전 |
| CPR-17 | +99 대기 화면의 ‘성공 80%’ 글자가 검 손잡이와 모루 윗선에 겹쳐 ‘성공’을 읽기 어렵다. 도전 버튼의 첫 글자도 모서리 장식에 닿는다. 확률은 왼쪽 아래 칸에도 나온다 | `qa4-prewin.png`, `qa4-cancel.png`(1920×1080) | visual. 출시 뒤 |
| CPR-18 | 로그인 화면만 `ID`, `Password`, `Sign In`, `Create Account`로 영어다. 영어로 정한 문서는 찾지 못했다. 통신 안내(CPR-14)를 한국어로 바꿨으므로 여기도 맞춘다. 글자는 GameScene에 있다 | `qa4-reopen.png`, `qa4-storyReload.png`(1920×1080) | integration. 출시 전 권장 |

### 초심 상세 정지 (출시 차단 후보에서 내림)

- **관찰**: `72d1cd62`의 첫 +100에서 초심 상세의 계속하기가 켜지지 않았다. Space, Enter, 창 전환으로도 풀리지 않았고 Esc를 한 번 누른 뒤 풀렸다.
- **판정**: 시험용 키 입력의 뗌이 게임에 전달되지 않은 것으로 본다. 뗌이 사라진 순간을 직접 기록하지는 못했으므로 강한 추정이다.
- **근거**: 화면 시간은 계속 흘렀다. 이때 계속하기가 꺼져 있으려면 코드상 게임이 읽은 입력이 계속 눌림이어야 한다. 당시의 `held=False`는 에디터 명령으로 읽은 값이고, Input System은 에디터용과 플레이어용 상태를 따로 두므로 반증이 되지 않는다.
- **비교**: 같은 Play에서 마우스만 쓴 두 번째 +100은 상세가 바로 풀렸다(`qa3-mouseDetail-frames.txt`). 플레이어 프레임에 넣은 Space는 51208에서 눌려 본편으로 넘어갔고 51209에서 떼어졌다(`qa3-newSpace-frames.txt`).
- **추가 확인**: `678e7de6`에서 Space를 누른 채 상세까지 가도 넘어가지 않았다. 떼면 계속하기가 켜지고 새로 누르면 진행됐다(`qa4-released-frames.txt`, `qa4-fresh-frames.txt`).
- **남은 확인**: 실제 키보드, WebGL의 탭 전환.

### CPR-10 도감 등록과 본편 겹침

[도감 원문](../features/codex/spec-original.md) 17.5는 일반 등록 연출 다음에 엔딩을 두고, [도감 ADR](../features/codex/adr.md)도 도감 연출 다음이 엔딩이다. `CodexManager.PlayAsync`는 완성이 아닌 등록을 기다리지 않고 끝내므로 본편이 바로 시작된다. 이미 등록한 두 번째 엔딩에서는 나오지 않았다(`qa3-secondstory.png`). 진행과 보상에는 영향이 없다.

`678e7de6`에서는 등록 창이 닫힐 때까지 기다린 뒤 본편을 시작하고, 기다리는 동안 엔딩의 검은 배경을 켜 둔다. 코드로만 확인했다. 화면에서는 등록 창이 뜬 동안 대장간이 비치거나 음악이 끊기지 않는지도 함께 본다.

### CPR-15 최종 타격음 끊김

SE29는 0.9초에 시작하고 공통 타격은 1초에 끝난다. +100이면 이때 회차가 끝나 `GameFeelView.ResetEffects`가 불린다. 이 함수는 초심으로 넘어갈 때 기록음(SE25)은 남기지만 `_audio.Clear()`는 조건 없이 불러 SE29를 멈춘다. 새 회차와 일반 취소에서는 지금처럼 멈춰야 한다. 잘림은 visual이 녹음으로 들었고, 여기서는 재생 기록과 코드로 원인을 확인했다.

`678e7de6`에서는 초심으로 넘어갈 때 기록음과 최종 타격음을 모두 남긴다. 바로 성공한 +100과 방어 뒤 다시 성공한 +100에서 SE25와 SE29가 모두 나는지 소리로 확인한다.

### CPR-16 최종 결과가 먼저 드러남

- **기준**: [게임 진행 확정본](../features/game-flow/spec-fixed.md)은 최종 공통 1초 동안 결과 단서를 숨기고, [게임필 확정본](../features/game-feel/spec-fixed.md) §6은 성공·방어·파괴의 첫 1초가 같은 화면이어야 한다고 정한다.
- **화면**: 홀드 완료는 15811 프레임, 최종 타격음은 15898 프레임이다. 캡처를 요청한 15842, 15868, 15897 프레임의 세 장에 모두 ‘초심 +100’과 낡은 철검 그림이 나온다. 세 장 모두 타격음보다 앞선다.
- **원인**: `EnhanceManager.PresentAsync`는 `StrikeAsync`가 끝나면 바로 응답을 반영한다. `StrikeAsync`가 기다리는 `hammer_strike_time`은 0.08초이고, 최종 도전도 같은 값을 쓴다. 공통 타격 1초는 그 뒤의 `RevealAsync`에서 재생된다.
- **범위**: 방어와 파괴도 같은 코드를 지난다. `72d1cd62`의 `qa3-defhit.png`와 `qa3-breakhit.png`에도 번개가 치는 동안 ‘파괴 방지!’와 +0이 나온다. 진행과 저장에는 영향이 없다.
- **재현**: `final-success`, `final-protect`, `final-destroy`에서 홀드가 끝난 뒤 0.2초와 0.5초의 이름, 단계, 검 그림, 유물 칸을 비교한다.

### CPR-07 교체 확정

- **원인**: 씬에서 보관함의 상세·만석·교체 확인 창 캔버스가 모두 순서 2다. 순서가 같으면 Unity는 화면의 앞뒤가 아니라 창 안의 깊이로 클릭 대상을 고른다. 실제 기록에서 상세 창의 `Details`는 18, 교체 버튼은 6이었다.
- **범위**: 상세 창에서 교체하는 경로에서 확인했다. 만석 창에서 교체하는 경로도 순서 값이 같았다. 하단 보관함에서 바로 교체하면 뒤에 상세 창이 없어 성공한다(`local-rackaccept.txt`, `swap_equipment` 응답 1건). `14292dcf`와 #280의 씬도 같은 값이다. 판매 확인 창은 순서 10이라 해당하지 않는다.
- **수정 확인**: 교체 확인 창의 순서가 3이 됐다. `qa2-swap.txt`에서 `Accept:6:3`이 `Details:18:2`보다 앞에 있고 `swap_equipment` 응답이 1건 나왔다. 두 +1 검의 ID가 서로 바뀌었고, 취소하면 상세 창의 선택이 유지됐다. 저장 후 이어하기 뒤에도 바뀐 ID와 990G가 같았다. 만석 창에서도 `Accept:6:3`이 `Full:0:2`보다 앞에서 눌려 응답이 1건 늘고 ID가 서로 바뀌었다(`qa2-fullswap.txt`).
- **시험**: 통합 담당이 순서 값을 올리고 `GameSceneWiringTests`에 순서 검사를 넣는다. 겹치지 않도록 여기에는 시험을 두지 않는다. 실제 클릭은 수정된 화면에서 다시 확인한다. 최초 발견과 기록은 visual과 game-feel이 했다.

### 첫 안내 중 일시정지 (#285)

1920×1080에서 ESC, 에디터의 Scene 탭으로 나갔다 복귀, 일시정지 버튼의 세 경로를 봤다. 모두 `Resume:3:22`가 `FirstStrike:0:10`보다 앞에서 눌리고 +0 안내로 돌아왔다. 그동안 강화 요청은 0건이었고 이후 Space 한 번으로 +1이 됐다(`qa2-esc.txt`, `qa2-pause.txt`, `qa2-first.png`). 출시를 막지 않는다. 브라우저 탭 전환과 1440×1080은 보지 않았다.

### CPR-01 기록음 누락

- **원인**: `GameFeelView`는 일반 타격 0.32초 뒤에 기록음을 낸다. 다음 타격이 그 전에 오면 `Play`가 앞 계획을 지우면서 기록음도 함께 사라진다. 일반 강화는 연출이 끝나기를 기다리지 않고, 최소 입력 간격은 0.2초다.
- **실제 기록**: `audio-first.txt`에서 타격음은 0.278초, `GameFeelFrame`의 소리는 0.586초에 시작했다. 0.31초 차이로, 입력 간격보다 길다. 누락 자체가 실제 Play에서 관찰된 것은 아니다. 0.2초 간격 입력 5회(`burst.txt`)도 응답을 기다리는 동안의 입력이 무시되어 타격은 약 0.4초 간격으로 3회였고, 기록음이 끊기지 않았다(`audio-burst.txt`).
- **기대**: [음원 연결표](../parallel/audio-map.md)는 SE25를 기록이 있는 공통 타격마다 한 번으로 정한다. QA07은 알림 누락 0건을 요구한다.
- **재현**: 기록을 세운 타격 0.2초 뒤에 기록 없는 타격을 보내고 0.6초를 진행한다. `RecordSoundSurvivesNextStrikeAtMinimumInterval`이 실패한다.
- **수정 확인**: #291의 `ff5e01ec`를 읽고 `GameFeelView.cs`를 엔진 대역으로 실행했다. 재현 시험 3건이 모두 통과했다. 기록음을 화면 연출과 따로 예약하고, 새 회차와 일반 취소에서는 지운다. 그래서 `Ignore`를 지웠다. #291보다 먼저 합치면 이 시험이 실패한다.
- **새 Play**: `7ced9867`의 단발 강화에서 기록음이 한 번 났다(`qa2-first-events.txt`). Space를 0.008초와 0.202초에 눌렀을 때는 두 번째 입력이 받아들여지지 않아 강화가 1회였다(`qa2-pair.txt`). 0.012초와 0.269초에 눌렀을 때는 강화 응답이 2건이었고, 첫 타격의 기록음이 0.367초에 시작해 0.946초까지 재생됐다(`qa2-pair26.txt`). 두 번째 응답 시각은 기록에 없다. 첫 응답과 같은 0.05초가 걸렸다면 기록음보다 앞선 약 0.32초여서, 수정 전에 소리가 지워지던 순서다. 소리는 재생 표시로만 확인했다.
- **함께 볼 것**: +100 성공 직후 회차를 나갈 때 기록음이 멈추던 순서도 #291이 고쳤다. 최종 도전 재생에서 소리로 확인한다.

### CPR-02 콤보 장식

`ForgeArtLayer.Draw`가 그림의 원본 크기 96×48을 그대로 쓰고, 틀을 글자의 자식으로 붙인다. 자식은 글자보다 앞에 그려진다. [에셋 목록](../parallel/needed-assets.md)은 UI26을 콤보 숫자 뒤에 두도록 정한다. UI27 월계관도 같은 함수를 쓰므로 50콤보에서 함께 확인한다.

## QA01~15 대조

‘일부’는 실제 화면에서 본 것이 있으나 인수 조건을 채우지 못했다는 뜻이다.

| QA | 실제 Play에서 본 것 | 판정과 남은 조건 |
| --- | --- | --- |
| QA01 | 0.2초 간격 입력 5회 → 강화 3회, 991 → 956G(11+12+12), +1 → +3. 남은 입력이 뒤늦게 실행되지 않았다 | 일부. `7ced9867`에서는 0.26초 간격 2회가 모두 처리됐다. 늦은 응답·재전송과 접촉 프레임은 없다. 서버가 메모리 DB라 실제 지연과 다르다 |
| QA02 | 요청이 네 번 끊긴 동안 +40과 100만 G가 그대로였고, 다시 시도하면 +41, 비용 453G 한 번. 응답만 유실된 경우도 자동 재전송 뒤 +41, 453G 한 번(`qa3-retried.txt`, `qa3-restored.txt`) | 일부. 상태는 통과다. 끊긴 동안의 소리와 실제 네트워크는 보지 않았다. CPR-14가 있다 |
| QA03 | 일반 성공과 유지로 보이는 결과 1회(비용 11·12·12, 콤보 1). 결과별 화면은 일반 성공만 있다 | 일부. 나머지 결과의 화면이 없다 |
| QA04·05 | +99 파괴에서 S05로 +49 계승, 대성공 100% 표시, 파괴와 새 검 공개 각 1회(`qa3-legacy.txt`, `qa3-legacydone.png`). R19는 +50 → +40, 파괴 없음, R19 0/1, 비용 1,702G 한 번(`qa3-r19input.txt`, `qa3-r19done.png`) | 일부. 일반 파괴의 연출은 없다 |
| QA06 | 콤보 1·5·8 표시. +19 → +22에서 콤보 5 → 8, 비용 202G가 맞다 | 일부. CPR-02가 있고 구간 도착 순간은 없다 |
| QA07 | 없음 | 미확인. CPR-01 수정과 CPR-04 결정 뒤 확인한다 |
| QA08 | 잠금 1칸, +1 판매 1회, 빈칸 보관 1회, 하단 교체 1회, +15 판매 1회(646 → 1,171G, 에테르 0 → 1), 유물 구매 1회(에테르 1 → 0), 유물 1번 → 4번 칸 이동. `7ced9867`에서 상세 교체와 취소, 만석 교체, 판매 후 보관(904 → 915G, 들고 있던 검이 5번 칸으로, 새 검 +0, 이어하기 뒤 유지), 5개 일괄 판매(표시 67G, 915 → 982G) 각 1회. `72d1cd62`에서 자동 판매와 일괄 판매, 각각의 이어하기, +99 자동 판매 제외 | 일부. 에테르 0·1의 입자 차이, 무료 교체, 연속 판매가 없다 |
| QA09 | 없음 | 미확인 |
| QA10 | 파괴 뒤 강화는 +0 → +4, 비용 10G로 이어졌다. B07의 추가 3단계와 맞다. 계승 뒤 강화는 확정 대성공으로 +49 → +70(기본 3, R17 10, B06 8), 비용 1,067G와 반환 320G다. 방어는 +99 유지, 계속 눌러도 도전 1회, 다시 누르면 +100. 파괴는 +0과 축복 4개, 계승은 +49와 축복 4개. 골드는 모두 그대로다 | 미충족. 첫 1초가 결과마다 달라 CPR-16이 막는다. 0.9까지 채우고 취소하면 요청 0건, 골드 변화 없음은 확인했다(`qa4-cancel-events.txt`) |
| QA11 | 두 번 모두 상세 → 본편 → 크레딧 → 결과까지 진행. 첫 번째는 본편 음악 20.0초, 크레딧 음악 20.0초. 크레딧 중 Space·Esc·탭 왕복으로 건너뛰어지지 않았다. 새 게임은 타이틀과 다시 도전 두 경로에서 시작 골드 1,300G | 일부. `678e7de6`에서 도감 전체 완성 4.99초 뒤 본편 시작, 독백 세 문장의 순서, 본편과 크레딧 도중 다시 불러온 뒤 각 구간의 처음부터 재생을 확인했다. 일반 등록 뒤 본편(CPR-10), 결과 화면(CPR-12), 새 게임이 남았다 |
| QA12 | 0G에서 실패 뒤 `exhausted`, 차단 중 Space로 강화 요청이 늘지 않음, ‘불꽃이 꺼졌다’ 결과, 다시 도전으로 새 회차. `rescue`는 `recoverable`로 게임오버 없이 부족액 10G와 상점 2번 구매를 안내했다. 포기는 아니요에서 요청 0건, 예에서 `finish_run` 1건 뒤 결과로 갔다. 안내한 불씨를 사면 에테르 1 → 0, 0G에서 비용 0으로 +0 → +1이 됐다 | 일부. 새 회차의 색과 음량은 화면으로 남지 않았다 |
| QA13 | 없음 | 미확인. 세 플랫폼 60초 측정이 필요하다 |
| QA14 | 성공 효과, 10단위 도전 연출과 HUD 일부 | 일부. CPR-03·05·08이 있다. 가입 폼 겹침은 QA14가 아니라 로그인 화면 결함이다 |
| QA15 | 이탈 뒤 일시정지와 계속하기, 저장 후 타이틀 → 이어하기로 회차 화면 복귀 | 일부. 확대 도중 이탈이 아니고 같은 Play 안의 복귀다 |

## 기록을 읽을 때 주의할 점

- **`local-shop1440.png`는 상점 화면이 아니다.** 유물 관리 화면이다. 열린 시너지 창이 상점 버튼을 막았다. 상점은 `local-shop4.png`에 있다.
- **잠금은 다섯 번째부터 성공했다.** `local-locks.txt`와 `local-locks2.txt`의 네 시도는 포커스를 잃어 뜬 일시정지 창에 막혔다. 19:26:08 `local-locking.txt`에서 1번, 2번 상품을 차례로 눌렀고 `local-lockB.png`에는 2번만 잠겨 있다. 한 칸만 잠그는 규칙과 같다. 재접속 뒤 유지는 보지 않았다.
- **`local-swapped.png`는 교체된 화면이 아니다.** 확인 창이 그대로 열려 있다. 원인은 CPR-07이다. 성공한 교체는 `local-rackdone.png`인데, 두 검이 모두 +1이라 화면만으로는 구분되지 않는다. 응답 1건을 함께 봐야 한다.
- **동전을 산 뒤에도 +0의 성공 확률은 90%다.** 결함이 아니다. 일반 강화의 성공과 대성공은 합쳐서 95%까지이고 +0이 이미 95%다.
- **`local-high.png`의 흐린 `+20`은 결과가 아니다.** +19에서 처음 +20에 도전할 때 타격 전에 나오는 연출이다.
- **소리 기록 하나는 비어 있다.** `local-store.txt`의 최고값은 0이다. CPR-01 판단에 쓰지 않는다.
- **가입 폼 겹침은 `f99e700d`에서 해결됐다.** 제목과 안내가 두 해상도에서 분리됐다. 안내 글자 뒤에 밝은 망치 그림이 남아 일부 글자가 읽기 어렵다.
- **가입 폼의 첫 시도 두 번은 전환되지 않았다.** `initial-view.txt`와 `first-1440.txt`다. visual은 검사 스크립트의 빈 Raycast 목록 오류로 확인했다.
- **콘솔 0건은 Play 중 새로 생긴 항목 기준이다.** 누적 수는 원본 오류 19·경고 1, 후보 오류 2·경고 1이다. 모두 Play 전부터 있었다는 visual의 회신을 받았고 원본 19건의 종류는 모른다. 격리 Play에서는 진입할 때 Unity 검색 색인 예외 1건이 있었다.
- **`be893a9`의 가입 화면 입력은 포커스가 없는 창에 이벤트를 보낸 것이다.** 실제 마우스 입력 통과로 쓰지 않는다.

## 재개 조건

1. 자동·연속 판매와 실패·하락·파괴 화면이 기록되면 QA03·08을 다시 대조한다.
2. `678e7de6`의 새 게임 기록(6번), 일반 등록 엔딩과 결과 화면(1번, CPR-10·12), 방어 뒤 성공(CPR-15) 순서로 판정한다. CPR-16은 고친 버전에서 다시 본다. CPR-13·14는 해당 화면이 있으면 함께 본다.
3. CPR-01은 실제 청취, CPR-02는 5콤보 이상에서 다시 본다. CPR-03·05·06·08은 고쳐진 버전에서 같은 화면으로 확인한다.

## 출시 전과 출시 뒤로 나눈 남은 확인

진행이 막히거나, 저장을 잃거나, 보상이 두 번 들어갈 수 있는 것을 출시 전으로 뒀다. 출시 전 필수 9가지는 총괄이 확정했다. 범위를 줄이려면 사용자에게 묻는다. 격리 Play 기록은 1 → 2 → 3 → 9 순서로 판정한다.

### 출시 전 반드시 볼 것

| 순서 | 볼 것 | 막는 조건 | 방법 |
| --- | --- | --- | --- |
| 1 | +99 → +100 → 초심 → 엔딩 → 결과 → 새 게임 (QA10·11) | 중간에 멈춤, 결과나 보상이 두 번 처리됨 | `final-success` |
| 2 | +99 방어, 파괴, 계승 뒤 계속 진행 (QA10·05) | 입력이 돌아오지 않음, 방어 잔량이나 축복이 틀림 | `final-protect`, `final-destroy`, `final-inherit` |
| 3 | 게임오버와 구제 (QA12) | 구제할 수 있는데 끝남, 새 게임을 시작할 수 없음 | `over`, `rescue` |
| 4 | 강화 응답을 잃은 뒤 복구 (QA02) | 골드가 두 번 빠짐, 입력이 계속 잠김 | `qa02-before`, `qa02-after` |
| 5 | R19와 S05가 겹친 파괴 (QA04) | 막아야 할 파괴가 일어남 | `qa04` |
| 6 | 엔딩 도중 나갔다가 이어하기 | 본편이 20초 처음부터, 크레딧이 크레딧만 처음부터 재생되지 않음. +100 판정·도감 등록·시작 골드 보상이 두 번 반영됨 | `final-success` 뒤 본편 도중 GameScene을 다시 불러와 로그인하고 이어하기. 크레딧 도중 한 번 더 |
| 7 | WebGL의 실제 로그인·저장·재접속·브라우저 탭 전환·마우스·소리, 계정 전환, 일반 플레이 중 새로고침 뒤 이어하기 | 저장을 잃음, 조작이나 소리가 되지 않음, A에서 로그아웃하고 B로 로그인했을 때 A의 회차나 재화가 보임 | 빌드한 뒤 통합 일정에서. 새 계정은 만들지 않고 기존 시험 계정만 쓴다. 격리 Play로 대신할 수 없다. 크레딧에서 브라우저를 닫는 확인은 실제로 엔딩까지 간 경우에만 한다 |
| 8 | WebGL에서 60초 연속 강화 (QA13 일부) | 멈추거나 계속 느려짐 | 7과 함께 |
| 9 | 자동 판매와 일괄 판매, 각각 저장 후 이어하기 (QA08) | 팔리면 안 되는 장비(보관 중인 장비, 목표에 닿지 않은 장비, +99)가 팔림, 표시 금액과 잔액이 다름, 이어하기 뒤 금액이나 장비가 달라짐 | `auto-sale`, `auto-99` |

장비 잠금은 [보관함 원문](../features/storage/spec-original.md)에서 지원하지 않으므로 9번의 조건에 넣지 않았다.

### 출시 뒤에 봐도 되는 것

- 글자와 장식 겹침: CPR-03(시너지 설명), CPR-05(선택 표시), CPR-08(품절 글자)
- CPR-06: 안내 창이 버튼을 가리지만 ‘다음’으로 닫힌다. #300이 `678e7de6`에 들어 있어 해당 화면이 기록되면 함께 본다
- CPR-02의 5콤보 이상과 콤보 구간 강조(QA06), 여러 효과가 겹칠 때의 확대·섬광 횟수(QA07)
- 연속 판매와 무료 교체의 연출(QA08)
- 결과 8종을 소리 없이 구분하는지(QA03), 하락 뒤 배경과 오라(QA09), 시트 경계(QA14), 타격 확대 도중 이탈(QA15)
- 기록음의 실제 청취(CPR-01, +100은 #299 이후), WebGL 외 플랫폼의 성능(QA13 나머지)
- +100과 도감 전체 완성이 겹치는 5초 연출. 보상은 연출보다 먼저 지급되므로 표시 문제로 본다

CPR-04(공통 효과 그림)는 사용자 결정이 먼저다.

### 진행 상황

6번은 `678e7de6`, 나머지는 `72d1cd62` 기준이다. `678e7de6`에서 더 볼 것은 1번과, 6번의 새 게임이다.

| 순서 | 결과 |
| --- | --- |
| 1 | 끝까지 진행됐다. +100 처리는 회차마다 1건이고 보상 +300G도 한 번만 붙었다. 화면 문제 CPR-10~12의 수정을 `678e7de6`에서 재확인한다 |
| 2 | 통과. 방어 뒤 재도전, 파괴 뒤 강화(`qa3-postDnext.txt`), 계승 뒤 강화(`qa3-postI2.txt`)를 확인했다 |
| 3 | 통과. 게임오버와 새 게임, 구제 안내와 구매 뒤 강화, 포기를 확인했다 |
| 4 | 통과. 두 경우 모두 비용이 한 번만 빠지고 입력이 돌아왔다. 실제 네트워크는 7번에서 본다 |
| 5 | 통과. R19가 파괴를 막고 S05 계승은 일어나지 않았다 |
| 6 | 재생은 통과, 보상은 확인 대기(`678e7de6`). 본편 7.86초에서 다시 불러오면 본편이 0초부터 재생됐다. 첫 표본의 본편 7.162초와 음악 위치 7.15초가 같고 로그인부터 크레딧까지 20초다. 크레딧 3.04초에서 다시 불러오면 본편 없이 크레딧 0.000초부터 재생됐다(`qa4-credittrack-order.txt`). +100 처리 1건, 등록 55, 클리어 1은 두 번 모두 그대로다. 시작 골드 보상이 한 번인지는 새 게임에서 본다. 씬을 다시 불러온 것이라 브라우저 새로고침의 근거로는 쓰지 않는다 |
| 7·8 | 미확인 |
| 9 | 통과. 자동 판매는 비용 67G, 판매 1,550G로 1,001,483G와 에테르 2가 됐고 보관된 다섯 개는 남았다. 일괄 판매는 표시한 1,429G만큼 늘어 1,002,912G가 됐다. 두 번의 이어하기 뒤에도 같다. 목표 +99에서는 팔리지 않았고 보관함 다섯 개도 그대로다 |

### 55종 완성 뒤 새 게임의 기대값

| 항목 | 기대값 | 계산 |
| --- | --- | --- |
| 시작 골드 | 5,000G | 기본 1,000 + 장비 21종 1,700 + 장비 완성 300 + 전체 완성 2,000 |
| 시작 에테르 | 8 | 시너지 6종 6 + 시너지 완성 2 |
| 무료 새로고침 | 2회 | 유물 완성 1 + 전체 완성 1 |

[도감 원문](../features/codex/spec-original.md) §8.3~8.5와 `codex_rules` 데이터가 같다. 완성 화면의 +4,000G는 기본 1,000G를 뺀 증가분이라 5,000G와 맞다. 최신 SQL을 메모리 DB에서 실행해 55종 등록 뒤 새 회차의 5,000G, 8, 2회를 확인했다. 54종일 때는 2,400G, 8, 1회다. 완성한 회차에는 골드와 에테르를 더하지 않고 무료 새로고침만 늘어난다. 종료와 시작은 내부 함수를 직접 불러 계산했으므로 화면 확인을 대신하지 않는다.

새 게임에서 9,000G나 16이 나오면 보상이 두 번 들어간 것이다. 초심을 처음 등록한 일반 엔딩의 시작 골드는 그 전에 등록한 장비에 따라 다르다.

## 아직 보지 못한 항목의 준비 절차

격리 Play에서 +99, 파괴, 방어, 계승, 게임오버 상태를 바로 만든다. 메모리 DB에만 쓰고 제품 코드와 SQL은 바꾸지 않는다. `7ced9867`의 SQL로 13가지 사례를 모두 실행해 아래 서버 결과를 확인했다. 화면으로 본 사례는 위의 진행 상황에 적었다. 결과를 정해 놓는 방식이므로 확률의 근거로는 쓰지 않는다.

### 붙이기

1. Play를 멈춘다. 접은 코드를 `cases.cjs`로 저장하고 `node cases.cjs <격리 복사본 경로>`를 한 번 실행한다. `INSTALLED`가 나와야 한다. 복사본의 `memory.cjs`와 `SupabaseRpc.cs`(통신 끊김 표현)만 바뀐다.
2. Unity 컴파일이 끝나면 Play하고 로그인 → 새 게임 → 강화 1회로 첫 무료 강화를 끝낸다. 안내는 전체 건너뛰기를 누른다.

### 사례마다 반복

1. 일시정지 → 저장하고 타이틀로 나간다. 엔딩이나 게임오버로 회차가 끝났으면 새 게임을 시작한 뒤 나간다.
2. 복사본 폴더에 `case.txt`를 만들고 사례 이름만 적는다.
3. 이어하기를 누른다. `case-log.txt`에 `READY <사례>`가 있어야 한다. `FAILED`면 그 기록은 쓰지 않는다.
4. 아래 순서대로 입력한다. 적힌 횟수보다 많이 강화하면 그다음 결과는 실제 확률을 따른다.

| QA | 사례 | 입력 | 기대값 | 남길 것 |
| --- | --- | --- | --- | --- |
| QA02 | `qa02-before` | Space 1회. 재시도 안내가 나오면 다시 시도 | 자동 재전송까지 네 번 끊긴다. 파괴음과 실패음이 없고 망치·장비·+40이 그대로다. 다시 시도하면 +41, 비용 453G 한 번 | 끊긴 동안과 복원 화면, 소리 시각 |
| QA02 | `qa02-after` | Space 1회 | 서버는 처리했고 응답만 한 번 사라진다. 자동 재전송 뒤 +41, 비용 453G 한 번, 타격 한 번 | 결과 화면, 골드 |
| QA04 | `qa04` | Space 1회 | R19가 파괴를 대신해 +50 → +40. 장비는 그대로이고 파괴와 부활 연출이 없다. S05 계승도 없다 | 타격부터 2초 녹화 |
| QA05 | `qa05` | Space 1회 | +51 파괴 한 번, 새 장비 +25, 축복 획득 | 타격부터 새 장비 낙하까지 녹화 |
| QA09 | `qa09` | Space 3회 | +29 → +30에서 대장간 4단계. 이어 두 번 하락해 +20대가 되어도 배경은 4단계 그대로이고 장비 오라만 낮아진다 | 세 번의 결과 화면 |
| QA10 | `final-success` | Space 1회로 +99 → 도전 버튼을 1초 누르고 놓기 → 1.5초 유지 | 놓았을 때 요청 0건, 진행도 0. 다시 누르면 +100 | 놓은 순간과 타격 뒤 1초 녹화 |
| QA10 | `final-protect` | Space 1회 → 1.5초 유지 → 손을 떼고 다시 1.5초 유지 | 첫 도전은 R11 방어로 +99 유지, 계속 누르고 있어도 다시 도전하지 않는다. 두 번째는 +100 | 타격 뒤 2.5초 녹화 |
| QA10 | `final-destroy` | Space 1회 → 1.5초 유지 | 파괴 뒤 +0, 축복 4개. 첫 1초는 위의 성공·방어와 같다 | 타격 뒤 3초 녹화 |
| QA10·05 | `final-inherit` | Space 1회 → 1.5초 유지 | 파괴 뒤 +49 계승, 축복 4개와 확정 대성공 | 타격 뒤 3초 녹화 |
| QA08 | `auto-sale` | 목표가 +21인지 확인하고 Space 1회 → 저장하고 이어하기 → 상세에서 전체 선택 후 판매 → 다시 저장하고 이어하기 | +20 → +21에서 확인 창 없이 자동 판매. 비용 67G, 판매 1,550G로 잔액 1,001,483G, 에테르 0 → 2, 새 검 +0. 보관된 +10~+14 다섯 개는 그대로다. 일괄 판매는 표시 금액만큼 늘고 두 번의 이어하기 뒤에도 같다 | 자동 판매 순간, 판매 전후 잔액, 이어하기 두 번의 화면 |
| QA08 | `auto-99` | 목표가 +99인지 확인하고 Space 1회 | +99에서 팔리지 않고 멈춘다. 보관된 다섯 개도 그대로다 | +99 화면, 보관함 |
| QA11 | `final-success` 두 번 | 두 번 모두 +100 뒤 손을 떼고, 초심 탄생 7초가 끝나 상세가 나오면 계속하기·Space·Enter 중 하나를 한 번 누른다. 도감 연출이 나오면 끝까지 기다린다. 본편부터 첫 번째는 입력하지 않고, 두 번째는 새 게임에서 다시 만들어 문장마다 클릭한다 | 상세는 새로 누를 때까지 유지된다. 이후 문장 순서가 같고 강조는 두 곳, 크레딧은 자동으로 흐른다. 본편과 크레딧 전체를 건너뛸 수는 없다 | 상세 화면, 문장별 화면, 크레딧 시작과 끝 시각 |
| QA12 | `rescue` | Space 1회 | 0G이지만 R08(1에테르)을 사면 강화할 수 있다. 3초 차단과 게임오버가 없고 가능한 행동을 안내한다 | 안내 화면, 상점 구매 뒤 강화 |
| QA12 | `over` | Space 1회, 차단 중 Space와 클릭 | 3초 동안 입력이 막히고 ‘불꽃이 꺼졌다’ 뒤 결과로 간다. 새 게임을 시작하면 색·배경·음량이 원래대로다 | 0·1·2·3초 화면, 새 게임 첫 화면 |
| QA15 | 사례 없음 | 일반 강화의 타격 확대 중에 타이틀로 나갔다가 이어하기 | 카메라·색·음량·재생속도가 원래대로다. 효과 풀의 개수가 나가기 전과 같다 | 확대 순간, 복귀 화면, 전후 풀 개수 |

**+100의 기록음(SE25)은 #299가 들어간 버전에서만 판정한다.** `7ced9867`에는 #291만 있다. 응답이 온 시점에 따라 +100에서 기록음이 빠질 수 있어, 이 버전에서 들리지 않아도 새 결함으로 세지 않는다.

`final-success`는 도감 완성을 만들지 않는다. +100과 도감 전체 완성이 겹칠 때의 5초 통합 연출은 이 절차로 확인되지 않으며 미확인으로 남긴다.

각 사례의 `case-log.txt`도 함께 남긴다. 순서는 QA10·11, QA12, QA08 자동 판매, QA02·04, QA09다. 이미 예전 도구를 붙인 복사본은 `cases.cjs`만 새 내용으로 바꾸면 된다.

<details><summary>cases.cjs</summary>

```js
// 격리 Play 복사본의 memory.cjs에 붙여 case.txt에 적힌 상태를 메모리 DB에 만든다. 실제 서버와 저장소에는 쓰지 않는다.
const fs = require('node:fs')
const path = require('node:path')
const S05 = ['R08', 'R14', 'R17']
const cases = {
    'qa02-before': {level: 40, gold: 1e6, rolls: 'success', drop: ['enhance_equipment', 'before', 4]},
    'qa02-after': {level: 40, gold: 1e6, rolls: 'success', drop: ['enhance_equipment', 'after', 1]},
    'qa04': {level: 50, gold: 1e8, relics: [...S05, 'R19'], rolls: 'destroy'},
    'qa05': {level: 51, gold: 1e8, relics: S05, rolls: 'destroy'},
    'qa09': {level: 29, gold: 1e8, rolls: 'success,great_failure,great_failure'},
    'final-success': {level: 98, gold: 1e8, rolls: 'success,success'},
    'final-protect': {level: 98, gold: 1e8, relics: ['R11'], rolls: 'success,destroy,success'},
    'final-destroy': {level: 98, gold: 1e8, rolls: 'success,destroy'},
    'final-inherit': {level: 98, gold: 1e8, relics: S05, rolls: 'success,destroy'},
    'auto-sale': {level: 20, gold: 1e6, stored: 5, target: 21, rolls: 'success'},
    'auto-99': {level: 98, gold: 1e8, stored: 5, target: 99, rolls: 'success'},
    'over': {level: 0, gold: 10, rolls: 'failure', shop: ['R01', 'R04', 'R05']},
    'rescue': {level: 0, gold: 10, ether: 1, rolls: 'failure', shop: ['R01', 'R08', 'R11']}
}
let drop, hooked

async function setup(db, c) {
    const q = (sql, args) => db.query(sql, args)
    if (!hooked) {
        // 예약한 결과가 없으면 원래 추첨을 그대로 쓴다.
        await db.exec(`alter function public._enhance_roll(jsonb) rename to _enhance_roll_real;
            create function public._enhance_roll(p_rates jsonb) returns text language plpgsql set search_path = '' as $f$
            declare q text[] := string_to_array(nullif(current_setting('play.rolls', true), ''), ',');
            begin
                if q is null then return public._enhance_roll_real(p_rates); end if;
                perform set_config('play.rolls', array_to_string(q[2:], ','), false);
                return q[1];
            end $f$;`)
        hooked = true
    }
    const put = level => q(`update public.game_saves set current_level=$1::int, highest_level=greatest(highest_level,$1::int),
        equipment_state=equipment_state||jsonb_build_object('current_level',$1::int,'highest_level',$1::int,
            'initial_level',0,'equipment_id',$2::text)`, [level, 'EQ-' + String(1 + Math.floor(level / 5)).padStart(3, '0')])
    await q(`update public.game_saves g set current_level=$1::int, highest_level=$1::int, current_gold=$2, current_ether=$3,
        current_combo=0, inventory_state='[]', relic_state='[]', destruction_buffs='[]', pending_effects='[]',
        play_state=play_state-'paused_equipment_id',
        forge_stage=(select max(b.rule_level) from public.balance_rules b where b.system_type='game_start'
            and b.content_id='forge_stage' and (b.rule_data->>'required_level')::int<=$1::int),
        equipment_state=equipment_state||jsonb_build_object('current_level',$1::int,'highest_level',$1::int,
            'initial_level',0,'equipment_id',$4::text)`,
        [c.level, c.gold, c.ether || 0, 'EQ-' + String(1 + Math.floor(c.level / 5)).padStart(3, '0')])
    // 보관함을 +10~+14로 채우고 다시 준비할 단계로 맞춘다.
    for (let slot = 0; slot < (c.stored || 0); slot++) {
        await put(10 + slot)
        await q('select public._storage_store_active(auth.uid(),$1)', [slot])
    }
    if (c.stored) await put(c.level)
    await q('update public.player_progress set target_enabled=$1, target_level=coalesce($2::int,target_level) where player_id=auth.uid()',
        [!!c.target, c.target || null])
    for (const [slot, relic] of (c.relics || []).entries())
        await q('select public._relic_equip(auth.uid(),$1,$2,$3)', [relic, slot, 1])
    if (c.shop)
        await q("update public.game_saves set shop_state=jsonb_set(shop_state,'{products}',$1::jsonb)", [JSON.stringify(
            c.shop.map((relic_id, slot_index) => ({slot_index, relic_id, is_locked: false, is_new_slot: true, is_purchased: false})))])
    const valid = (await q('select public._save_valid(g) ok from public.game_saves g')).rows[0].ok
    if (!valid) throw Error('준비한 저장이 올바르지 않다')
    await q("select set_config('play.rolls',$1,false)", [c.rolls])
    drop = c.drop && [...c.drop]
}

// 이어하기(load_game)에서만 상태를 넣는다. 결과는 case-log.txt에 남긴다.
async function handle(db, name, run) {
    const log = text => fs.appendFileSync('case-log.txt', new Date().toTimeString().slice(0, 8) + ' ' + text + '\n')
    if (name === 'load_game' && fs.existsSync('case.txt')) {
        const key = fs.readFileSync('case.txt', 'utf8').replace(/^\uFEFF/, '').trim()
        fs.unlinkSync('case.txt')
        try {
            if (!cases[key]) throw Error('없는 사례')
            await setup(db, cases[key])
            log('READY ' + key)
        } catch (error) {
            log('FAILED ' + key + ' ' + error.message)
        }
    }
    const when = drop && drop[0] === name ? drop[1] : null
    if (when) {
        // 자동 재전송까지 모두 끊으려면 네 번이다.
        if (--drop[2] === 0) drop = null
        if (when === 'after') await run()
        log('DROP ' + name + ' ' + when)
        return 'DROP'
    }
    const text = await run()
    if (/^enhance_/.test(name)) {
        const v = JSON.parse(text), r = v.result || {}
        log([name, v.success, r.initial_result, r.final_result, r.level_before + '->' + r.level_after, 'destroyed=' + r.is_destroyed,
            'inherited=' + r.inherited_level, 'cost=' + r.actual_cost, 'auto=' + (r.auto_action?.type ?? null), 'sold=' + (r.auto_action?.sale?.total_gold ?? null),
            'gold=' + v.state_changes?.currency?.gold, 'flow=' + v.state_changes?.flow?.status].join(' '))
    }
    return text
}

if (require.main === module) {
    const root = process.argv[2]
    const file = path.join(root, 'memory.cjs')
    if (!/^hf-play-/.test(path.basename(path.resolve(root)))) throw Error('격리 Play 복사본이 아니다')
    const line = 'console.log(await call(db, name, params))'
    const source = fs.readFileSync(file, 'utf8')
    if (source.split(line).length !== 2) throw Error('이미 붙였거나 memory.cjs가 다르다')
    // 응답 끊김을 실제 통신과 같은 일시 오류로 전달한다.
    const rpc = path.join(root, 'Assets/01_Script/Core/5.Repository/SupabaseRpc.cs')
    const swap = [['if (process != _process || json == null', 'if (json == "DROP") throw new TimeoutException();\n            if (process != _process || json == null'],
        ['RequestFailure.Unexpected, error', 'error is TimeoutException ? RequestFailure.Transient : RequestFailure.Unexpected, error']]
    let text = fs.readFileSync(rpc, 'utf8')
    for (const [from, to] of swap) {
        if (text.split(from).length !== 2) throw Error('SupabaseRpc.cs가 다르다')
        text = text.replace(from, to)
    }
    fs.writeFileSync(rpc, text)
    fs.copyFileSync(__filename, path.join(root, 'cases.cjs'))
    fs.writeFileSync(file, source.replace(line, "console.log(await require('./cases.cjs').handle(db, name, () => call(db, name, params)))"))
    console.log('INSTALLED')
}
module.exports = {cases, handle}
```

</details>

## 이 문서의 시험

`ClaudePlayRegressionTests` 3건은 엔진 부분만 대역으로 바꾸고 실제 `GameFeelView.cs`로 실행했다. 수정 전 코드에서는 2건 통과, CPR-01 1건 실패였고 #291의 코드에서는 3건 모두 통과했다. Unity EditMode 실행은 통합 담당이 한다. #291과 함께 합쳤을 때 3건 통과가 기대 결과다.
