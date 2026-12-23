# 음원 연결표

2026-12-23 `main`의 커밋 `3100220`에 아래 강화·콤보 음원 5개를 연결한 뒤 [음원 폴더](../../Assets/05_Audio/)의 WAV 72개를 대조했다. 모두 48 kHz다. 길이와 채널은 WAV 헤더를 기준으로 적었다.

| 구분 | 등록 | 연결 | 미연결 |
| --- | ---: | ---: | ---: |
| 강화 | 27 | 14 | 13 |
| 콤보·기록·성장 | 5 | 1 | 4 |
| 대장간 음악 | 10 | 1 | 9 |
| 대장간 환경음 | 8 | 0 | 8 |
| 조작·도감 | 9 | 2 | 7 |
| 금화·상점 | 8 | 0 | 8 |
| 보관함 | 5 | 0 | 5 |
| 합계 | 72 | 18 | 54 |

**연결**은 씬·프리팹·카탈로그에서 WAV의 GUID를 참조한다는 뜻이다. **빈칸**은 기존 필드에 지정할 수 있다. **후보**는 기존 음원과의 선택이나 배치 결정이 필요하다. **추가 필요**는 전용 재생 경로가 없다. 16:20 묶음에서는 새로 연결한 SE05·06·08·09·10을 확인했다. 임시 씬의 플레이 모드에서 합성 결과별로 `EnhanceSoundPlayback`이 선택한 클립과 중복 호출 차단을 확인했다. 각 클립을 `PlayOneShot`으로 재생해 5개 모두 `GetOutputData`의 신호를 확인했다. 실제 게임 내 음량 균형은 미확인이다. 전체 EditMode 시험은 1,004개 모두 통과했다.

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
| `SE07_L1_Shards.wav` | 0.38초 | 추가 필요 | 실제 파괴의 파편 분리 시점에 쓸 보조음 |
| `SE07_L2_Rupture.wav` | 0.48초 | 추가 필요 | 실제 파괴의 파열 시점에 쓸 보조음. 현재 Destruction은 한 칸이므로 두 보조음을 기본음 위에 자동으로 겹치지 않는다 |
| `SE08_Shield.wav` | 0.38초 | 연결 | `_protection.Sound`. 보호·대체 시 한 번만 재생하고 유물 슬롯에서 중복 재생하지 않는다 |
| `SE09_Guarantee.wav` | 0.50초 | 연결 | `_guaranteedSound`. 보장 효과가 적용된 일반 성공만 별도 분기. 공용 Success 행에 넣으면 모든 성공에 재생된다 |

[카탈로그 코드](../../Assets/01_Script/UI/Enhance/EnhanceEffectCatalog.cs)의 `Assign Enhancement Sounds`는 타격 5개, 휘두르기, 성공·대성공·파괴까지 9개만 지정한다. 실패음과 이번에 연결한 5개는 자동 지정 범위 밖이다. `EnhanceResultEffectView._audioSource`에서 `PlayOneShot`을 사용하므로 소스의 clip에 다시 넣지 않는다. 타격 시점은 현행 0.08초를 유지한다.

### 타격·성공 보조음

같은 폴더의 모노 음원이다. 기본 타격음을 무작위로 대체하는 변형 목록과 분리해 겹쳐 재생할 조건과 음량을 정해야 한다.

| 파일 | 길이 | 상태 | 용도 |
| --- | ---: | --- | --- |
| `SE01_L1_Edge.wav` | 0.10초 | 추가 필요 | 타격의 첫 소리 |
| `SE01_L2_Anvil.wav` | 0.18초 | 추가 필요 | 모루 울림 |
| `SE01_L3_Body.wav` | 0.12초 | 추가 필요 | 타격의 무게감 |
| `SE01_L4_Overtone.wav` | 0.20초 | 추가 필요 | 배음 |
| `SE01_L5_Divine.wav` | 0.25초 | 추가 필요 | 신성 효과 |
| `SE01_L6_Fate.wav` | 0.23초 | 추가 필요 | 운명 효과 |
| `SE02_L1_Bloom.wav` | 0.18초 | 추가 필요 | 성공의 잔향 |

## 콤보·기록·성장

`SFX/` 아래의 모노 음원이다.

| 파일 | 길이 | 상태 | 필드 또는 필요한 동작 |
| --- | ---: | --- | --- |
| `Combo/SE10_Combo.wav` | 0.15초 | 연결 | `EnhanceEffectCatalog._comboEntry`. `GetComboSound`에서 단계별 전용음이 없을 때 사용 |
| `Combo/SE10_L1_Chain.wav` | 0.16초 | 추가 필요 | 콤보 진입에 겹쳐 재생할 조건 |
| `Combo/SE11_ComboEnd.wav` | 0.18초 | 추가 필요 | 콤보 종료 판정과 단발 재생 |
| `Special/SE25_Reward.wav` | 0.55초 | 추가 필요 | 최고 기록 달성 시 재생 |
| `Special/SE27_Upgrade.wav` | 0.85초 | 추가 필요 | 대장간 성장 시 재생 |

## 대장간 음악

`BGM/Layers/`의 스테레오 10곡은 각 60초다. [ForgeMusic.prefab](../../Assets/02_Prefab/GameFlow/ForgeMusic.prefab)의 `ForgeMusicView._layers`에는 AudioSource를 넣고 해당 소스의 clip에 WAV를 지정한다. Play On Awake는 끈다.

[회차 성장 단계](../features/game-flow/spec-original.md)와 [ForgeMusicMix](../../Assets/01_Script/UI/GameFlow/ForgeMusicMix.cs)는 8단계다. 현재 리라만 연결되어 있다. **아래 2~8단계는 파일 번호순 배치안**이며 악기별 단계는 확정 전이다. 추가로 두 곡을 쓸 경우 기존 단계의 대체곡인지 별도 조건에서 쓰는지 먼저 정한다.

| 파일 | 상태 | 위치 또는 제안 |
| --- | --- | --- |
| `MU02_01_Lyre.wav` | 연결 | `_layers[0]` · 1단계 +0, 리라 |
| `MU02_02_Bass.wav` | 후보 | `_layers[1]` · 2단계 +5, 저음 |
| `MU02_03_Pulse.wav` | 후보 | `_layers[2]` · 3단계 +15, 박동 |
| `MU02_04_String.wav` | 후보 | `_layers[3]` · 4단계 +30, 현악 |
| `MU02_05_Depth.wav` | 후보 | `_layers[4]` · 5단계 +50, 저음 보강 |
| `MU02_06_Variation.wav` | 후보 | `_layers[5]` · 6단계 +75, 변주 |
| `MU03_01_Brass.wav` | 후보 | `_layers[6]` · 7단계 +99, 금관 |
| `MU03_02_Choir.wav` | 후보 | `_layers[7]` · 8단계 +100, 합창 |
| `MU03_03_Fate.wav` | 후보 | 후반부 대체곡 검토. 현재 9번째 칸은 없다 |
| `MU03_04_Risk.wav` | 후보 | 긴장 구간용 대체곡 검토. 현재 10번째 칸은 없다 |

[ForgeMusicView](../../Assets/01_Script/UI/GameFlow/ForgeMusicView.cs)는 같은 DSP 시각에 모든 고유 클립을 예약하고, 단계가 오르면 앞 단계의 악기를 유지하며 0.72초 동안 음량을 바꾼다. 빈칸을 당겨 채우거나 같은 곡을 복제하지 않는다. 재생 확인 때는 60초 반복 경계, 성장·복귀 시 박자와 합산 음량, 최종 도전 진입과 회차 종료 시 감쇠·정지를 살핀다.

## 대장간 환경음

`Ambience/` 8개 모두 **추가 필요**다. 아래는 파일명과 대장간 연출을 대조한 제안이다. 음악의 빈칸은 성장 단계에 따라 누적 반복되므로 환경음용 소스를 분리한다. 반복음은 회차 진입·복귀 때 확정된 배경에 맞추고 퇴장·비활성화 때 정지한다. 단발음은 해당 동작이 실제로 일어날 때만 재생한다.

| 파일 | 길이 | 방식 | 연결할 동작 제안 |
| --- | ---: | --- | --- |
| `AM01_FireLoop.wav` | 24초 | 스테레오 반복 | 기본 대장간 화로. 화덕이 약해질 때 함께 감쇠 |
| `AM02_Ember.wav` | 0.60초 | 모노 단발 | 불씨가 튀는 순간. 개별 입자마다 재생하지 않는다 |
| `AM03_Bellows.wav` | 1.40초 | 모노 단발 | 풀무질로 화덕 불꽃이 커질 때 |
| `AM04_Lava.wav` | 25초 | 스테레오 반복 | 용암이 흐르는 배경. 화로와의 음량 균형 확인 |
| `AM05_Cool.wav` | 0.54초 | 모노 단발 | 가열 후 열기가 식는 전환 |
| `AM06_Chain.wav` | 0.91초 | 모노 단발 | 대장간 사슬 장식이 움직일 때. 유물 R19 발동과 구분 |
| `AM07_Sanctum.wav` | 24초 | 스테레오 반복 | 신성한 대장간 배경으로 전환할 때 기존 환경음과 교차 감쇠 |
| `AM08_Quench.wav` | 0.64초 | 모노 단발 | 담금질 접촉 순간. 일반 타격음과 분리 |

## 조작과 도감

`SFX/` 아래의 모노 음원이다. 연결된 두 곳은 필드가 참조하는 AudioSource의 clip을 사용한다.

| 파일 | 길이 | 상태 | 위치 또는 제안 |
| --- | ---: | --- | --- |
| `UI/SE12_Click.wav` | 0.09초 | 연결 | `GameFlow/Title.prefab`의 `TitleButtonFeedback._metal` 6곳이 소스 하나를 공유한다. 왼쪽 버튼을 누를 때 한 번만 재생 |
| `UI/SE12_02_Wood.wav` | 0.09초 | 추가 필요 | 나무 버튼 누름. 금속 클릭음과 하나만 선택 |
| `UI/SE12_03_Paper.wav` | 0.09초 | 추가 필요 | 종이 탭 누름. 책장 넘김이 재생되는 동작은 제외 |
| `UI/SE12_04_Hover.wav` | 0.06초 | 추가 필요 | 타이틀·상점 버튼에 포인터가 진입할 때 한 번 |
| `UI/SE13_Deny.wav` | 0.13초 | 추가 필요 | 조작 거절. 회생 안내용 경고와 구분 |
| `UI/SE14_02_Gear.wav` | 0.18초 | 추가 필요 | 설정 창 열기 |
| `UI/SE14_03_Pause.wav` | 0.22초 | 추가 필요 | 일시정지 진입 |
| `UI/SE14_04_Confirm.wav` | 0.12초 | 추가 필요 | 확인 창에서 선택 확정. 기본 클릭음과 중복 재생하지 않는다 |
| `Codex/SE15_Book.wav` | 0.24초 | 연결 | `Codex/Codex.prefab`의 `CodexPageEffectsView._turnSound`. 책장 넘김을 등록·완성음과 구분 |

## 금화와 상점

`SFX/` 아래의 모노 음원이다. [판매 화면](../../Assets/01_Script/UI/Sell/SellEffectView.cs)은 금화 이동을 시작할 때 소스를 재생한다. [상점](../../Assets/01_Script/UI/Shop/ShopPopupView.cs)의 `_music`은 음악용이므로 조작 효과음은 별도 소스가 필요하다.

| 파일 | 길이 | 상태 | 위치 또는 제안 |
| --- | ---: | --- | --- |
| `Economy/SE16_Gold.wav` | 0.24초 | 빈칸 | #204에서 `claude-stage2`에 씬 연결 요청. `SellEffectView._sound`가 가리키는 AudioSource의 clip. `summary.Gold > 0`인 판매만 재생한다. 판매 외 골드 획득은 재화 HUD에서 실제 증가분에만 별도로 적용하고 판매와 중복하지 않는다 |
| `Shop/SE14_05_Shop.wav` | 0.25초 | 추가 필요 | `ShopPopupView.ShowPopup`에서 상점이 열린 순간. 상품 목록을 다시 그릴 때는 제외 |
| `Shop/SE18_Buy.wav` | 0.19초 | 추가 필요 | `ShopEffectView.PurchaseAsync`의 확정 구매 연출 시작. 교체 확인과 취소는 제외 |
| `Shop/SE19_Refresh.wav` | 0.34초 | 추가 필요 | `ShopEffectView.RefreshAsync`에서 무료·유료 갱신이 확정되면 한 번 |
| `Shop/SE20_Lock.wav` | 0.16초 | 추가 필요 | `ShopPopupView.ToggleAsync`의 성공 응답에서 해당 슬롯이 잠긴 경우 |
| `Shop/SE20_02_Unlock.wav` | 0.16초 | 추가 필요 | 같은 경로에서 잠금이 풀린 경우. 실패·상태 복원은 제외 |
| `Shop/SE36_Reveal.wav` | 0.38초 | 추가 필요 | 새로 생성된 전설 카드 공개 순간. 유지한 잠금 상품은 제외 |
| `Shop/SE36_03_Triple.wav` | 0.72초 | 추가 필요 | [상점 기준](../features/shop/spec-fixed.md)에 따라 새 전설 3개가 동시에 등장할 때 한 번. 개별 공개음과 구분 |

## 보관함

`SFX/Storage/`의 모노 5개 모두 **추가 필요**다. [StorageSlotBarView](../../Assets/01_Script/UI/Storage/StorageSlotBarView.cs)의 열림·닫힘과 성공한 이동을 구분한다. 보관·교체 시점은 [보관함 명세](../features/storage/spec-original.md)를 따른다.

| 파일 | 길이 | 연결할 동작 제안 |
| --- | ---: | --- |
| `SE14_Panel.wav` | 0.19초 | `Toggle`에서 상세 창을 열고 `Opened`를 알릴 때 |
| `SE14_01C_ChestClose.wav` | 0.20초 | 열린 상세 창을 사용자가 닫을 때. 초기화·회차 종료는 제외 |
| `SE33_Store.wav` | 0.16초 | `PlayAsync`에서 보관 성공 후 장비가 슬롯에 도착할 때 |
| `SE34_Return.wav` | 0.20초 | 교체 성공 후 돌아온 장비가 모루와 부딪힐 때 |
| `SE35_Glint.wav` | 0.24초 | 이동 완료 슬롯의 광택 강조 후보. 슬롯 목록을 다시 그릴 때마다 반복하지 않는다 |
