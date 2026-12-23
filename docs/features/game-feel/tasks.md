# 게임필 및 VFX 확장 작업표

> [12월 23일 대조 결과](../../parallel/progress.md) · 완료 0 / 32개. 아래의 이전 점검 기록은 당시 기준이며 현재 미결 사항은 각 항목의 **남은 확인**에 적었다.

[원문과 제작 목록](./spec-original.md) · [적용 명세](./spec-fixed.md) · [ADR-014](./adr.md) · [세션별 담당과 보류 범위](../../parallel/next-work.md)

## 완료 기록을 남길 곳

| 구분 | 완료 기준 | 기록 위치 |
| --- | --- | --- |
| 기능별 작업 | 해당 기능의 상태·입력·저장·화면 계약 충족 | ENH·EQ·FLW 등 기존 작업표 |
| 게임필 확장 | 기존 기능을 사용해 새 효과를 연결하고 실제 동작 확인 | 아래 GF-01~17에서 항목별 한 번 |
| 인수 시험 | 여러 효과가 겹치거나 화면이 바뀔 때 기대 결과 충족 | 아래 QA01~15에 실행 버전·플랫폼·입력·관찰값과 영상 또는 로그 |

기능별 작업표의 GF 링크는 참조용이다. 같은 입력으로 여러 기준을 확인했다면 시험 기록 하나를 해당 번호에서 함께 참조한다. 기존 기능의 완료 항목은 다시 열지 않는다. 코드·참조 확인만 끝났다면 진행 근거를 남기고 재생 확인 전까지 GF를 체크하지 않는다.

현재 새 그림은 승인 후 연결한다. Unity 재생은 보류 해제 뒤 진행한다. [명세 §7](./spec-fixed.md)의 미정 사항은 각각 GF-04(타격 시점), GF-13(금액 경계), GF-15(FX29), GF-16(엔딩)에서만 추적한다.

## 공통 준비

<a id="gf-01"></a>

- [ ] GF-01 기존 리소스의 실제 재생을 확인한다. [기존 에셋 확인 기록](../../parallel/needed-assets.md#기존-에셋-확인-기록)의 173종 참조 조사에서 바뀐 부분만 갱신한다. 카탈로그 전용·클립·동적 로드·배포용을 구분하고 누락과 중복 재생을 기록한다.
  - [#267 후보 대조와 파일 청취](../../parallel/audio-map.md#267-후보-확인-범위)에서 WAV 직접 참조 75/139종과 GF-05·10·15 승인 그림 참조 30/30종을 확인했다. 두 해상도 Play와 실제 믹스는 미확인이다.
  - `ae60742`의 씬 참조는 기존 173종 중 131종으로 22종 늘었다. 신규 30종은 별도 집계했다. **Unity 확인 필요**. 참조가 늘어난 화면과 카탈로그 전용 항목의 실제 재생·누락·중복을 대조한다.

<a id="gf-02"></a>

- [ ] GF-02 회차와 확정 요청별로 전면 효과를 한 번 선택한다(AN39). 실제 발동 슬롯과 알림은 모두 남긴다. QA01·07에서 요청 재전송과 동시 발동을 확인한다.
  - **남은 확인** #167의 공통 계획이 실제 겹친 판정과 재전송에서 한 번만 실행되는지 확인한다.
  - [후속 격리 검사](../game-flow/final-check.md#후속-검사--5deca4f)에서 현행 WatchGameFeelUseCase는 plan.RequestId를 전달하며 EnhanceFeelInputTests와 RunVersionTests로 회차 복귀 후 중복 요청과 새 요청을 구분했다. 실제 슬롯 동시 발동은 미확인이다.
  - [#154](https://github.com/means-kim/Hephaestus-Forge/pull/154)에서 `GameRequestManager.SendAsync` → `RunVersion.TryAdvance` → `EnhanceManager.PresentAsync` → `StrikeRequested`를 대조했다. 같은 저장 버전은 타격 전에 탈락한다. 같은 회차를 이어 할 때도 처리한 요청을 기억한다. `RunVersionTests`·`EnhanceFeelInputTests`·`GameFeelTests`를 참조한다.
  - Unity 확인 필요. `ae60742`의 `WatchGameFeelUseCase`는 여전히 알림마다 ID를 만든다. [원래 요청 ID 전달 요청](https://github.com/means-kim/Hephaestus-Forge/pull/154#issuecomment-7983085412) 반영 뒤 QA01·07에서 타격과 실제 슬롯을 함께 확인한다.

<a id="gf-03"></a>

- [ ] GF-03 공통 재생기 한 곳에서 정지·진동·줌(AN28~30), 입자 수명(AN40), 취소와 복원을 처리한다. 각 화면은 효과를 요청하고 개별 확대·섬광을 중복 실행하지 않는다. 기존 GameInstaller·씬 연결을 확인하고 누락만 담당자에게 요청한다. 종료 검증은 QA15를 사용한다.
  - [x] #269 포함 후보 d57f3e8b 정적 대조. GameInstaller의 GameFeelView(2086096486)는 연결됐다. StrikeRequested → WatchGameFeelUseCase → GameFeelUseCase.PlayAsync → Requested → GameFeelView.Play·Advance 경로에서 아래 세 참조는 0이며 GameSceneWiringTests도 선택 항목으로 둔다. 통합에 대조를 요청했다.
    - _particles가 없으면 일반 0.14초·최종 0.9초의 공통 전경 방출을 건너뛴다. 별도 ForgeStage 프리팹의 ForgeSparkView는 공통 풀에 포함하지 않는다.
    - _hit가 없으면 일반 0.14~0.185초·최종 0.8~0.9초 Animator 정지를 건너뛴다. 일반 망치의 45ms 정지는 ForgeStageView가 회전값으로 따로 처리한다.
    - _flash가 없으면 대성공·성장 등에서 공통 0.1초 섬광이 없다. 장비 승급 섬광은 별도다. 최종 공통 타격은 연결해도 섬광이 없다.
  - [x] 일반 대성공 0.15초에 화면을 숨길 때 배율·재생 속도·섬광 원복 누락을 수정했다. .NET 10 대역에서 세 참조 없음·각각 하나·모두 연결 5건 실패 후 수정해 5건 통과. 신규 GameFeelTests의 포커스·일시 중단 2건도 대역 통과. 복귀 시 동일 요청과 입자 재방출을 막고 회차 종료 시 회수했다. 실제 Play·EditMode·QA13 측정은 미확인이다.
  - 담당 화면 전달(#182). ForgeTeardownTests에서 강화·장비·판매 참조의 파괴 순서와 버프 풀·반동·타이머·잠금 해제를 다룬다. Unity 확인 필요. QA15에서 외부 참조와 화면을 각각 먼저 종료하고 재진입 시 잔여 효과·중복 입력을 함께 확인한다.
  - **남은 확인** 확대·진동 중 취소와 장면 전환 뒤 원상복귀를 실측한다.
  - [#184](https://github.com/means-kim/Hephaestus-Forge/pull/184)의 `GameFeelTests`에서 비활성화 뒤 파괴할 때 다음 회차를 취소하지 않도록 구독 해제를 보완했다. `ae60742`의 GameInstaller에는 조건부 초기화가 있지만 GameScene의 `_gameFeelView`는 비어 있어 #154에 연결을 요청했다. Unity 확인 필요.

<a id="gf-04"></a>

- [ ] GF-04 QA01 녹화에서 0·100·300ms 응답별 접촉·결과·SE01 프레임을 비교한다. [ENH-24](../enhance/tasks.md)의 입력 제한은 유지한다. 사용자 결정 전에는 현행 0.08초를 변경하지 않는다.
  - 12/23 c9d32a1 · .NET 입력 모사에서 대기 중 눌러 같은 프레임에 풀린 입력 1건 → 0건. 0·100·300ms 대기 계산 통과. 음향과 영상 실측은 미확인.
  - 현행 SE01은 응답 후 80ms, ForgeStageView 접촉은 동작 시작 후 140ms다. Unity 확인 필요. QA01 한 번의 녹화에서 지연별 실제 프레임을 비교한다.
  - **남은 확인** 현행 0.08초를 유지하고 지연별 접촉·결과·음향 프레임을 비교한다.

## P0. 타격과 판독

<a id="gf-05"></a>

- [ ] GF-05 FX15~20, SS05~09, UI25~27, MK01~02 총 16종의 승인본을 연결한다. SH01·02·08·10의 윤곽·광택·조명·실루엣을 확인한다. 시트와 마스크 검사는 QA14에 합친다.
  - [P0 연결 위치](../../parallel/needed-assets.md#p0-gf-05)에 등록된 16종 중 승인된 FX15~20·SS05~09·UI25~27을 카탈로그에 연결했다. FinalChallenge의 UI25는 실제 Hold 배경에 할당해 표시를 확인했다. 나머지 화면 필드와 셰이더 확인은 남았다. MK01·02는 미승인이다. 재생 기록은 QA14에 있다.

<a id="gf-06"></a>

- [ ] GF-06 [ENH-24·26](../enhance/tasks.md)의 확정 판정과 [FLW-58](../game-flow/tasks.md)의 망치 동작을 연결한다. 일반 준비 → 접촉 → 복원, SE32 → SE01 → 결과음 한 가지(SE02~09)를 맞춘다. 시점 비교는 GF-04, 파괴 분기는 GF-08, 결과 판독은 QA01~03·07을 따른다.
  - 12/23 후속 · SE32·01·02~09 매핑을 카탈로그 GUID와 대조했다. .NET 음원 모사에서 같은 ID의 다른 객체를 연속 수신하면 SE32·01·결과음이 반복됐다. 수정 후 성공·완전 보호·대체·파괴 4건에서 요청 A → A → B의 결과음은 각각 2회다. 실제 클립 재생은 미확인.
  - 12/23 c9d32a1 · NUnitLite ForgeFeelTests 판정 분기 통과. 300ms 후 보호·대체·파괴의 1회 전달은 EnhanceTests에 추가했으며 Unity 실행은 미확인.
  - 접촉 FX15~17·SS05와 미끄러짐 FX18, 대성공 FX19·SS06, 대실패 SS07 재생 코드 작성. Unity 확인 필요. 기존 0.14초 접촉에서 연타와 중단을 확인한다. 타격음은 그대로 둔다.
  - #164에서 보호·대체와 T01·B05 보장 성공을 포함한 8종, 직전 망치 원본 제외, SE32 → SE01 → 결과음 한 개와 최종 SE29를 분리했다. ForgeFeelTests.ImpactUsesAppliedGuaranteeAndProtection과 EnhanceTests의 음원·취소 시험을 사용한다. Unity 확인 필요. QA01~03·07에서 9개 기존 클립과 추가 결과음, 전용 소스 피치, 비활성화·재초기화·연타, 5단위와 10단위가 겹칠 때의 판독을 확인한다.
  - **남은 확인** 일반 타격 8종의 결과·입력 잠금과 종료 시 참조 해제를 확인한다.
  - 타격 6종·성공 1종·파괴 2종의 보조음 필드를 추가했다. 겹침 조건과 음량은 결정 전까지 자동 재생하지 않는다. Unity 확인 필요. 할당 후에도 기본 타격 변형과 결과음이 그대로인지 확인한다.

<a id="gf-07"></a>

- [ ] GF-07 [ENH-01·26](../enhance/tasks.md)의 회차별 구간에 AN33, UI26·27과 SE10을 연결한다. 도착 구간만 강조하고 [S06](../relic-synergy/tasks.md)의 잔여 콤보와 0 파쇄를 구분한다. QA06에서 검증한다.
  - 12/23 후속 · 실제 재생 분기와 대체 클립으로 29→50 진입음 1회, 50→51과 50→10 추가음 0회, 50→0 종료음 1회를 확인했다. GameScene의 결과 전용 _comboText와 _comboAura 연결은 통합에 요청했다.
  - 12/23 NUnitLite ComboVersionTests 2건 통과. 구버전·신버전 경계, 건너뛴 구간, 50 → 10 유지와 1 → 0 종료를 확인했다. 소리와 UI는 미확인.
  - UI26·27은 기존 콤보 표시를 따라가고 SS11·12는 성공 강조 구간에만 재생한다. Unity 확인 필요. 결과 화면의 _comboInfo 지정 뒤 교체·잔여 콤보와 50 도달을 확인한다.
  - **남은 확인** #162·#173으로 서버 조회를 확인했다. 7행의 화면·효과음과 S06 복귀를 재생한다.
  - [#162](https://github.com/means-kim/Hephaestus-Forge/pull/162)의 기획 데이터와 [기존 검증 SQL](./verify-combo-tiers.sql)을 사용한다. 같은 버전을 다시 적용하지 않는다. 구버전 5행·신규 7행 조회는 기존 `ComboVersionTests`를 재사용하고 빠진 경계만 보완한다.
  - #157에서 회차별 표시와 진입음, 50 도착 0.7초, S06 잔여 표시와 파쇄를 분리했다. Unity 확인 필요. QA06에서 승인 후 연결한 프레임·월계관·망치와 SE10, 교체·취소를 확인한다.
  - 일반 강화의 콤보 파쇄 판정에서 SE11을 한 번 재생한다. SE10 보조음은 할당만 준비했다. Unity 확인 필요. QA06에서 진입과 종료, S06 잔여·취소·재입력의 소리를 구분한다.

<a id="gf-08"></a>

- [ ] GF-08 [REL-16](../relic/tasks.md)의 보호·대체와 실제 파괴를 분리하고 AN31·32를 연결한다. [SYN-15·17](../relic-synergy/tasks.md)의 S05와 [BUF-32·33](../buff/tasks.md)의 축복을 한 시간표에 합성한다. 새 검은 한 번만 공개한다. 0~4개 지급과 최대 지급·계승 동시 조건은 QA04·05·10에서 확인한다.
  - 12/23 후속 · 71ba6e9에서 세션 전환 시 파괴·예약 스킵 취소를 보강했다. 일반·최종 각각 Update와 LateUpdate 직전 교체 모사 통과. 재로그인 영구화는 공용 저장 DTO와 서버 계약 마련까지 보류한다.
  - 12/23 366d977 · NUnitLite에서 일반·최종 × S05 유무 × 지급 0~4개의 공개 시작 각 1회, 일반 최대 1.43초·최종 3초 계획 확인. 종료 프레임 이중 스킵 모사에서 입력·B02 각 1회 반환. EQ-11·12 관련 EquipmentDomainTests 35건 통과. 실제 검 표시와 시간은 미확인.
  - 보호 SS09와 실제 파괴 SS07·08을 분리하고 S05 SS14·15를 기존 계승 시간표에 연결했다. Unity 확인 필요. 일반·최종의 분리와 건너뛰기, 새 검 단일 공개를 확인한다.
  - #164에서 일반 잔해 0.8초와 축복을 겹치고 지급 0~1개는 입력 복귀 후 잔해만 유지한다. 반복 스킵은 획득만 정리한다. S05는 실제 파괴와 계승 응답이 모두 있을 때만 잔불·수렴·회오리·날개를 겹치고 기존 검 한 장을 실루엣으로 쓴다. BuffEffectVisualTests의 DestructionRevealsOneBladeAcrossAllAwardCounts·InheritanceStagesShareTheExistingBladeReveal과 ForgeFeelTests.AcquisitionSkipCannotBypassDestruction을 사용한다. Unity 확인 필요. QA04·05·10에서 보호 슬롯·계승·축복·새 검의 실제 횟수와 시간을 함께 확인한다.
  - **남은 확인** 보호·대체·실제 파괴의 연출 분기와 축복 시간 상한을 재생한다.

<a id="gf-09"></a>

- [ ] GF-09 [FLW-53·54](../game-flow/tasks.md)의 홀드·취소와 UI25·AN41을 연결하고 결과 공개 전 색과 소리를 통일한다. 첫 1초 뒤 파괴는 GF-08, 성공은 GF-16으로 넘긴다. 세 결과의 시간 비교는 QA10에서 한 번 녹화한다.
  - [x] #267 후속. 최종 타격 0.8초에 포커스와 일시 중단을 겹치면 배율 2가 2.11로 남던 성공·방어·파괴 3건을 수정해 통과했다. 두 신호 해제 순서를 바꾼 GameFeelTests 2건도 .NET 대역에서 통과했다. 숨길 때 배율·재생 속도를 원복하고 복귀 첫 프레임은 타격 시간에서 제외한다. 실기 녹화는 미확인이다.
  - `FinalChallengeSequenceTests`에서 첫 1초 경계와 복귀 프레임을 비교한다. `FinalImpactView`는 같은 시도 ID를 다시 받지 않는다. 파괴는 `WaitForStrikeAsync` 뒤 기존 버프 경로, 성공은 `WaitForResultAsync` 뒤 초심 공개로 이어진다. Unity 확인 필요.
  - [GF-02·03·09·11·16·17 격리 시험과 재현 절차](../game-flow/final-check.md)를 기록했다. 실제 홀드 취소·세 결과 공통 타격과 전용 음향 비교는 미확인이다.

## P1. 성장과 거래

<a id="gf-10"></a>

- [ ] GF-10 FX21~27, SS10~17, UI28~30, MK03~05 총 21종을 승인 후 연결한다. SH05·06·09·11의 방향과 경계, SS13 피벗과 SS17 행 순서를 QA14에서 확인한다.
  - [P1 연결 위치](../../parallel/needed-assets.md#p1-gf-10)에 등록된 14종 중 승인된 SS10~17·UI28~30을 카탈로그에 연결했다. RelicBar의 R17 슬롯 5곳에 카탈로그를 지정하고 한 슬롯에서 SS13의 발동과 종료를 확인했다. 상점·도감 등 실제 연동은 남았다. FX21~27·MK03~05는 미승인이다. 재생 기록은 QA14에 있다.

<a id="gf-11"></a>

- [ ] GF-11 [EQ-11·12](../equipment/tasks.md)의 장비 대기·등급별 오라·승급과 [FLW-51·58](../game-flow/tasks.md)의 대장간 배경을 동기화한다(AN34·35). 장비에는 현재 단계, 배경에는 회차 최고 단계를 적용한다. QA09를 사용한다.
  - [x] FLW-58 연계 .NET 대역 2건 통과. 상점 감쇠와 도전 무음 중 7 → 8단계 통지를 주고 공통 타격 전에 배경 7과 무음을 유지했다. 완료 시 배경 8, 새 회차 뒤 늦은 완료는 배경 1을 유지했고 두 경우 새 회차에서 첫 트랙만 원래 음량으로 돌아왔다.
  - 승급 SS10을 기존 섬광 시간에 연결했다. Unity 확인 필요. 장비 교체·종료 시 원본 복원을 확인한다.
  - 장비 측 전달(#164). UUID와 최초 도착 이력으로 0.3초 전환과 잔광을 구별하고 0.5초 입력 제한을 유지한다. EquipmentView.SetModal로 대기 효과를 감쇠한다. Unity 확인 필요. QA09에서 ForgeFeelTests.OnlyFirstArrivalHasGrowthTail의 승급 사례를 배경과 함께 확인한다.
  - [#163](https://github.com/means-kim/Hephaestus-Forge/pull/163)의 `ForgeMotionTests`와 `RunManagerTests`를 참조한다. 최고 배경의 단계별 전환·하락 무시·복원과 최종 타격 뒤 BG08 공개를 검사한다. QA09에서 장비 오라와 배경 동기화는 Unity 확인 필요.
  - **남은 확인** 장비·배경의 다중 돌파와 최초 등록 강조를 실제 화면에서 확인한다.

<a id="gf-12"></a>

- [ ] GF-12 [REL-16](../relic/tasks.md)의 실제 발동 슬롯과 AN36 궤적, [SYN-15](../relic-synergy/tasks.md)의 최초·반복·이중 완성, [BUF-31~33·35~37](../buff/tasks.md)의 아이콘 이동·소멸을 연결한다. 파괴와 재탄생 장면은 GF-08에서만 합성한다.
  - `ab67046`에서 이중 완성 배지와 새 효과 대상을 분리하고 HUD 양쪽 이름 폭을 조정했다. 독립 Mono에서 SynergyVisualTests 6건과 임시 중복 ID 검사 2건 통과. 실제 발동과 음향은 [후보 확인 범위](../../parallel/audio-map.md#267-후보-확인-범위)를 따른다.
  - [#159](https://github.com/means-kim/Hephaestus-Forge/pull/159) `5d67974`에서 S05 구매 완성을 유지하고 강화 발동 슬롯에서는 제외했다. `RelicVisualTests`·`RelicOverlayTests`의 슬롯과 소진, `SynergyVisualTests`의 완성 단계·이중 완성·S05 분리 검사를 재사용한다. 파괴·계승은 GF-08의 QA04·05·10만 참조한다.
  - **Unity 확인 필요**. 슬롯 순서·중복 음향은 QA07, 화면 취소와 복원은 QA15에서 함께 기록한다. `SynergyActivationFrameTests`의 구매 중단과 `BuffEffectVisualTests`·`BuffPresentationTests`의 슬롯 이동·시청 이력 검사를 참조한다.
  - 장착·재접속·마지막 소모와 R17~20 전용 효과를 비교한다. 일반·특별 첫 시청과 반복 스킵 후 입력 잠금·슬롯·풀 반환을 확인한다.
  - 버프 측 전달(#164). 획득 아이콘을 실제 슬롯으로 곡선 이동하고 applicable과 마지막 1회를 표시한다. Unity 확인 필요. +99의 B01·03, 첫 시청과 반복 스킵 후 잠금·슬롯·풀 반환은 BuffEffectVisualTests와 함께 확인한다.

<a id="gf-13"></a>

- [ ] GF-13 [SEL-14](../sell/tasks.md)의 판매 결과와 [STO-11~13](../storage/tasks.md)의 선택 슬롯을 [CUR-10](../currency/tasks.md)의 최신 잔액에 맞춰 표시한다(AN37·38). 선택 강조와 교체 화살표를 구분한다. 보상 규모별 금액 경계는 결정 전까지 보류한다. 거래 검증은 QA08에서 수행한다.
  - 12/23 후속 · 269519d에서 선택 4→2→0과 재화별 영수증 출발점, 무상 교체와 전액 초과를 구분했다. 보관 슬롯 강조·에테르·실루엣 참조를 통합에 요청했다.
  - 12/23 9280d55 · NUnitLite 영수증 대조 및 선택·가격·확인 규칙 통과. 별도 판매 모사에서 중복 요청 차단과 외부 잠금 보존 확인. 무상 일괄 판매 슬롯 강조와 0.2초 실측은 미확인.
  - 기존 금화 풀에 SS16을 연결했다. Unity 확인 필요. 일반·일괄·자동 판매와 중단 시 금화 원상 복귀를 확인한다.
  - #164에서 선택 순서와 판매 UUID를 대조하고 실수령만 금화 분산·흡수와 에테르 상승으로 표시한다. 경계 결정 전에는 최소 상한 3개·1개를 사용한다. ForgeFeelTests.SaleUsesReceiptsAndConfirmedSelectionOrder와 SellTests.판매_금화_도착점이_없으면_이동을_생략한다를 사용한다. Unity 확인 필요. QA08에서 #159 CurrencyHudRefreshTests와 함께 도착점 누락, 에테르만 지급, 전액 초과와 0.2초 거래를 함께 확인한다.
  - **남은 확인** 정산·보관·환급 수치와 실제 입자 도착점을 대조한다.

<a id="gf-14"></a>

- [ ] GF-14 [SHP-16·17](../shop/tasks.md)의 잠금 유지·카드 전환·획득에서 [CDX-27~29·33](../codex/tasks.md)의 책 펼침과 통합 완성까지 연결한다. 구매 후 도감 재생 주체는 CDX-29 한 곳이다.
  - [x] `CodexTests.RestoredFinalDetailDoesNotWaitForOldShopOrLoseItsLockToLateCallback`에서 이전 상점의 미완료 콜백을 남긴 채 다음 회차를 복원했다. +100 상세 전 미재생, 상세 후 장비·버프·전체 동시 완성 5초 설정 1회, 이전 콜백 도착 시 새 잠금 유지와 종료 시 해제를 확인했다. 실제 화면 전환은 미확인이다.
  - [x] GF-14 거래 로직(2026-12-23). 기존 구매 응답 대역을 재사용한 `EnhanceStorageTests.FullBookReplayKeepsLockedOfferAndReturnsToShopOnce`에서 잠긴 2번 상품 유지, 구매 1회 → 유물 → 시너지 → 전체 도감 5초 설정 1회 → 상점 입력 복귀를 확인했다. 도감 대기 중 동일 이벤트 재전달 및 재구매도 포함한다. ShopTests·CodexTests와 상점 연동 2건을 합쳐 별도 .NET NUnitLite 105건 통과. 시험 복사본의 Application.dataPath는 로컬 Assets 경로로 대체했다. 실제 5초 경과·화면·음향·+100 동시 완성은 미확인이다.
  - 갱신은 `ShopTests.RefreshUsesPreviousFreeCountAndTurnsOnlyNewCards`와 `OnlyFreshLegendariesCount`를 참조한다. 잠긴 상품은 뒤집기와 신규 전설 집계에서 제외한다.
  - [#196](https://github.com/means-kim/Hephaestus-Forge/pull/196)의 `EnhanceStorageTests.ShopScreenCompletionChain`에서 구매 반영 → 유물 → 시너지 → 통합 도감 → 상점 복귀와 중간 종료를 화면 대역으로 검사했다. `CodexTests.CompletionReturnsOnceAfterDetailOrDestruction`은 같은 완료 신호를 QA10·11에서 확인할 때 함께 참조한다.
  - **Unity 확인 필요**. QA14는 `CodexTests.BookStopsOnLastFrameInBothDirections`의 책 펼침·덮기 경계를, QA15는 [#190](https://github.com/means-kim/Hephaestus-Forge/pull/190)의 `ContentTeardownTests`와 #196의 `QueuedShopCompletionDropsOnLogoutBeforeNextSnapshot`을 참조한다. 실제 재생에서 잠금 유지와 새 상품 전환, 완성 후 입력·음량·표시 복원을 확인한다.
  - 무료·유료 갱신, 신규 전설 3개와 전설 구매를 구분한다. 시너지·전체 도감 동시 완성 5초 한 번과 상점 복귀, 역순 닫기·재접속·반복 개폐 뒤 입자 회수를 확인한다. 시트 마지막 컷은 QA14에서 확인한다.

## P2. 종료와 최적화

<a id="gf-15"></a>

- [ ] GF-15 FX28~30, SS18~20, UI31~32, MK06 총 9종을 승인 후 연결한다. FX29는 제작본 전체 폭과 한 칸 폭이 정해질 때까지 분할을 보류한다. SH03·04·07의 탈색·소멸·공간 왜곡을 QA14에서 확인한다.
  - [P2 연결 위치](../../parallel/needed-assets.md#p2-gf-15)에 등록된 6종 중 승인된 SS18~20·UI31~32를 카탈로그에 연결했다. 실제 배경·도감 화면에서의 전환과 셰이더 확인은 남았다. FX28~30·MK06은 미승인이다. 재생 기록은 QA14에 있다.

<a id="gf-16"></a>

- [ ] GF-16 [EQ-12](../equipment/tasks.md)의 초심 공개 한 번에 [FLW-39·52·55·56·60](../game-flow/tasks.md)의 상세 확인·엔딩·게임 오버, AN42·43과 종료 음향을 연결한다. 상세 확인 뒤 필요한 도감 완성만 [CDX-29](../codex/tasks.md)에 위임한다. 독백 클릭 진행과 순서 변경은 보류한다. QA11·12·15를 사용한다.
  - 강화·장비 측 전달(#164). StrikePlayed에서 실제 일반 타격 원본과 피치를 보낸다. Unity 확인 필요. 회차 ID와 함께 EndingBirthView.RememberFirstStrike에 연결해 QA11에서 첫 타격 회상과 초심 공개 후 상세 확인을 검증한다. EnhanceStorageTests.FinalSendsPlayTimeAndLeavesRunOnlyAfterClear와 EndingVisualTests.RequiresReleaseAndOnlyOneCompletion을 참조한다.
  - [#164](https://github.com/means-kim/Hephaestus-Forge/pull/164)의 최종 성공은 `RunManager.Left`로 한 번 전달한다. `EndingView`는 초심 7초 공개 뒤 상세를 한 번 연다. 새 입력 뒤 [#196](https://github.com/means-kim/Hephaestus-Forge/pull/196)의 `AfterDetailAsync(runId)` 완료를 기다린다. `EndingVisualTests`·`EndingPanelTests`·`FlowBinderTests`와 `CodexTests.CompletionReturnsOnceAfterDetailOrDestruction`을 참조한다.
  - 게임 오버·포기·재도전은 [#180](https://github.com/means-kim/Hephaestus-Forge/pull/180)의 `FullRunTests`와 `RecoveryVisualTests`·`RunOpeningTests`를 참조한다. 공용 설치 코드 연결 후 실제 화면과 소리는 Unity 확인 필요.
  - 공용 연결(#201). StrikePlayed를 회차 ID와 함께 RememberFirstStrike에 넘긴다. 최종 성공의 도감 연출은 상세 확인까지 보류하며 `WatchCodexTests`에서 확인한다. `EndingView`가 `AfterDetailAsync`를 부르는 연결은 codex-flow에 요청했다. Unity 확인 필요.
  - **남은 확인** 초심·엔딩·게임 오버·재점화 전환과 자동 재개를 확인한다.

<a id="gf-17"></a>

- [ ] GF-17 QA13의 측정값으로 공통 입자 상한과 풀 크기를 검토한다. 조정했다면 같은 입력으로 변경 전후를 비교한다. 화면 종료 시 회수 결과는 QA15 기록을 참조한다.
  - [x] 0.9초 방출 직후 탭 이탈 → 같은 회차 복귀 또는 회차 교체 2건에서 방출 1회와 종료 시 회수를 .NET 대역으로 확인했다. df4fdca GameScene의 GameFeelView 공통 입자와 Animator 참조는 비어 있다. visual에 연결 상태와 실기 확인을 전달했다. 실제 최고치·할당은 미측정이다.
  - 5deca4f에서 공통 취소·화면 비활성화 후 입자 정지와 슬롯 재사용을 대역으로 확인했다. QA13 실측 전까지 상한은 유지한다.
  - [#184](https://github.com/means-kim/Hephaestus-Forge/pull/184)의 독립 .NET 측정은 대장간 음악 슬롯 선택만 대상으로 했다. 실제 프레임과 입자 풀 최고치는 미측정이므로 상한과 풀 크기는 유지한다. Unity 확인 필요.
  - **남은 확인** 동일한 입력으로 세 플랫폼의 풀 회수·할당·상한을 측정한다.
  - 강화·장비·버프·판매 측 진행. 장비는 오라·입자·왜곡을 종류별 한 개씩 재사용한다. 강화 시간·음원은 원본과 분리해 값으로 전달하고 버프 조회와 판매 슬롯 대조의 임시 할당을 줄였다. Unity 확인 필요. QA13에서 14↔16 반복과 판매·연속 강화를 비교하고 QA15에서 비활성화와 잔여 입자 회수를 확인한다. 공통 상한은 변경하지 않았다.

## 인수 시험

[원문 §14](./spec-original.md)의 시험 번호를 유지한다. GF 작업의 동작 확인과 같은 세션에서 아래 결과를 남긴다.

- [ ] QA01 연타·지연 — 0·100·300ms 응답과 0.2초 연타·재전송을 조합한다. 예약 0건, 확정 요청당 접촉과 결과 각 1회이며 GF-04의 프레임 차이를 기록한다.
  - **남은 확인** 지연별 녹화에서 재전송 타격과 대기 입력 횟수를 센다.
- [ ] QA02 오류 — 타격 전에 통신을 끊으면 파괴·실패음 없이 복원한다.
  - **남은 확인** 통신 중단 후 무음 복원과 입력 해제를 확인한다.
- [ ] QA03 결과 식별 — 무음으로 8종을 방향과 형태로 구별하고, 실제 파괴에서만 검이 분리된다.
  - **남은 확인** 소리를 끈 녹화에서 8종 식별과 실제 결과 일치를 대조한다.
- [ ] QA04 보호 — R19와 S05 동시 조건에서 실제 감소만 표시한다. 파괴·재탄생·축복 지급은 0회다.
  - **남은 확인** R19 대체 장면에서 S05와 파괴음이 없는지 확인한다.
- [ ] QA05 계승 — 기본 +0에서 S05로 +51 → +25, +99 → +49를 확인한다. 파괴와 공개는 각 1회다. 일반 파괴는 0~4개 지급에 새 검 공개까지 1.5초 이내다. 최종 시간은 QA10에서 잰다.
  - **남은 확인** 일반 +51→+25와 최종 +99→+49의 계승 및 공개 횟수와 시간을 확인한다.
- [ ] QA06 콤보 — 0·1·4·5·9·10·19·20·29·30·49·50·51과 구간 건너뛰기에서 도착 구간만 강조한다. S06 잔여 콤보를 보존하고 교체와 연타 중 취소를 구분한다.
  - **남은 확인** 여러 구간을 넘긴 뒤 S06 잔여값과 진입음 횟수를 대조한다.
- [ ] QA07 중첩 — 대성공·50콤보·승급·기록이 겹치면 확대와 섬광 각 1회, 슬롯·알림 누락 0건이다.
  - **남은 확인** 동시 판정 장면의 확대·섬광 횟수를 프레임별로 센다.
- [ ] QA08 거래 — 최대 5개 일괄·자동·연속 판매, 상한 초과·에테르 0·무료 교체·재전송에서 선택 슬롯과 실수령·최종 잔액이 일치한다. 0 보상 입자와 중복 표시는 없다. 4/5 → 5/5 경고, 만석 판매 후 보관, 교체 취소 시 위치 복원과 거래 중 B02 정지·잠금 해제를 확인한다.
  - **남은 확인** 무료·일괄·에테르 0의 실제 지급 효과와 최종 합계를 확인한다.
- [ ] QA09 성장 — +13 → +26 다중 돌파·자동 판매 뒤 복원, 하락·교체를 비교한다. 도착 배경만 단계별 시간에 맞춰 전환하고 이후 최고 배경은 유지한다. 오라는 활성 장비를 따른다.
  - **남은 확인** 하락 전후 녹화에서 배경과 오라가 각각 올바른 단계를 따르는지 확인한다.
- [ ] QA10 최종 — 홀드 취소 시 소모 0이다. 성공·방어·파괴 녹화의 첫 1초 영상과 소리가 같다. 방어 총 2.5초, 실제 파괴는 후속 축복 2초 포함 총 3초다.
  - **남은 확인** 홀드 취소와 결과별 녹화에서 첫 1초와 총 길이를 비교한다.
- [ ] QA11 엔딩 — 초심 7초 → 상세 확인 → 해당 도감 완성 → 본편 20초(기록·독백 3문장·두 곳 강조) → 자동 크레딧 → 결과 순서다. 클릭으로 넘기지 않는다. 본편·크레딧 중단 시 해당 구간만 다시 시작한다.
  - **남은 확인** 자동 진행에서 독백 순서와 본편·크레딧 중단 복귀를 확인한다. 클릭 진행은 보류한다.
- [ ] QA12 게임 오버 — 회생 불가일 때만 3초 차단한다. 포기는 결과로 직행하고 재시작 승인 뒤 복원한다.
  - **남은 확인** 회생 가능·불가를 각각 실행해 3초 차단 조건을 대조한다.
- [ ] QA13 성능 — PC·모바일·웹에서 같은 입력을 60초 재생한다. 효과량을 비교하고 프레임 시간·GC·풀 최고치를 기록한다.
  - **남은 확인** 세 플랫폼의 60초 프레임·할당·풀 사용량을 기록한다.
- [ ] QA14 리소스 — 승인된 묶음별로 시트 마지막 컷과 마스크 경계, 피벗·행 순서·셰이더를 확대해 잘림·번짐·루프 튐이 없는지 확인한다. 이미 확인한 묶음은 변경분만 재검사한다.
  - [#204 재생 기록](https://github.com/means-kim/Hephaestus-Forge/pull/204) 2026-12-23 Windows Unity 6000.3.22f1, 코드 `a113327`과 Editor 할당 결과 `fed8411`. 1920×1080·1440×1080 임시 Canvas에서 승인된 30종을 표시했다. SS05~20의 104칸, SS11·16·18의 반복과 단발 13종의 해제를 확인했다. 첫 캡처 때 SS05의 한 칸을 관측하지 못해 중간 캡처 없이 다시 재생했다. PlayableGraph로 각 칸의 중앙 시각을 대조한 결과 104/104 일치했다. SS13 하단 중앙과 SS17 좌상단부터 4열 2행을 확인했다.
  - [등록된 그림 36종](../../parallel/needed-assets.md#등록한-그림의-연결-위치) 중 마스크 6종은 미승인이다. 연결하지 못한 화면의 정렬·가림, 마스크와 셰이더 경계는 실제 화면에서 확인해야 한다.
- [ ] QA15 화면 종료 — 줌 도중 타이틀로 복귀해 카메라·색·음량·재생 속도와 풀·잠금 복원을 확인한다. 늦은 콜백이 새 화면을 바꾸지 않는다.
  - **남은 확인** 확대 도중 복귀해 카메라·색·음량·재생 속도를 대조한다.
