# 프리팹 제작 준비서

`integration/next`의 `3b31f9a`에서 확인한 필드 기준이다. 아래 경로는 `Assets/02_Prefab/` 아래에 만들 후보이며, 구조와 배치는 제안이다. Unity 제작·컴파일·화면 확인은 보류 중이다.

## 시작 전에

- 각 화면은 기존 Canvas 아래에 배치한다. 단축키와 상태 변경을 받는 루트는 켜 두고 팝업 자식만 숨긴다. 팝업 뒤에는 클릭을 막는 배경을 둔다. 장식 Image는 Raycast Target을 끈다.
- 버튼은 코드에서 등록하는 이벤트를 Inspector에 중복 연결하지 않는다. 씬 밖의 장비·모루·음악 참조는 씬 인스턴스에서 연결한다. 새 그림 없이 `Assets/03_Sprite/`의 아래 파일을 쓴다.
- **공용 입력 요청** — 현재 `Assets/Settings/InputSystem_Actions.inputactions`에 보관함과 도감 전용 액션이 없다. claude-stage2가 보관함 Tab·숫자 1~5와 도감 B를 추가한 뒤 연결한다. Esc는 `UI/Cancel`로 통일하고 최상단 창만 반응하는지 확인한다.
- **연결 담당** — 상점·보관함·도감·일시정지는 codex-stage2, 결과·최종 도전은 codex-flow가 Binder를 맡는다. GameInstaller와 씬 연결은 claude-stage2가 맡는다.

## 1. 상점 · `Shop/Shop.prefab`

`Shop (ShopPopupView) → Mini[3] + NewBadge + Popup → 상품 카드[3] / 갱신 / 교체 / 마지막 기회 경고`

| 위치 | 연결할 참조와 그림 |
| --- | --- |
| 축소 상품 | `ShopMiniView`의 `_button`, `_mini`, `_full`, `_price`, `_candidate`, `_fresh`, `_tooltip`, `_pulse`를 연결한다. `_full`은 같은 번호의 팝업 상품이다. `BindMini`에 세 칸과 유물 그림·등급 조회 함수를 넘긴다. |
| 상품 3쌍 | 각 `ShopProductView`에 `_icon`, `_border`, `_grayscale` 재질, `_soldStamp`, `_lockDecoration`, `_legendaryGlow`를 지정한다. 팝업 `_cards`는 `ShopCardView` 3개다. 설명, 구매·잠금 버튼과 라벨, 시너지 아이콘과 발광을 연결한다. |
| 팝업 | `_popup`, `_newBadge`, `_probability`, `_cost`, `_error`, `_refresh`, `_music`, `_cancel`을 연결한다. 닫기 버튼은 `Close()`를 호출한다. `_music`에는 음량을 낮출 기존 음원을 지정한다. |
| 교체·경고 | `_replace`의 `ShopReplaceView._slots`는 유물 슬롯 0~4 순서의 버튼 5개다. `_detail`, `_confirm`을 매단다. 경고는 `_warning`, `_warningMessage`, `_proceed`, `_back`에 연결한다. |
| 연출 | `_effects`의 `ShopEffectView._animator`에 Trigger `Refresh`, `Legendary`, `TripleLegendary`, `Purchased`를 만든다. 축소판 `_pulse`의 Trigger는 `AutoRefresh`다. 구매 콜백은 Binder에서 획득 → 시너지 → 도감 순으로 연결한다. |
| 그림 | `PN04_Altar`, `PN05_Card`, `IC11_Lock`, `IC12_Unlock`, `IC13_Refresh`, `CO02_Ether`, 유물 카탈로그 R01~R20 |

**확인** — 축소판과 팝업의 가격·잠금·품절이 일치해야 한다. 잠근 카드는 갱신해도 유지하고, 교체 잔액이 부족하면 확정을 막는다. Esc 한 번에 경고 또는 교체창 하나만 닫힌다. 구매 중 닫고 다시 열어 이전 연출과 입력 잠금이 남지 않는지 본다.

## 2. 보관함 · `Storage/Storage.prefab`

`Storage (StorageSlotBarView) → 슬롯 바[5] + 보관·상세 버튼 + 안내 + 상세창 / 가득 참 / 교체 확인 / 판매 확인`

| 위치 | 연결할 참조와 그림 |
| --- | --- |
| 슬롯 | 바와 `StorageDetailPopup`에 **서로 다른** `StorageSlotView` 5개씩을 `_slots`에 넣는다. 각 칸은 `_button`, `_icon`, `_frame`, `_label`, `_highlight`로 구성한다. 스프라이트 조회는 `EquipmentVisualCatalog.GetSprite`를 쓴다. |
| 입력 | `_storeButton`, `_detailButton`, `_notice`, `_toggle`(OpenStorage), `_cancel`, `_shortcuts`(StorageSlot1~5)를 연결한다. 표시 번호 1~5와 내부 인덱스 0~4를 맞춘다. |
| 드래그 | 활성 장비·바 슬롯·모루에 `StorageDragController`를 붙인다. `_bar`는 같은 루트, `_point`는 각각 `ActiveEquipment`, `StorageSlot`, `Anvil`이다. 슬롯의 `_slot`은 0~4다. 이동할 자식에 `_image`용 CanvasGroup을 두고 모루에는 드롭을 받을 Graphic을 둔다. |
| 상세·가득 참 | `_detail`에 설명, 전체 선택·판매·교체·닫기를 연결한다. `_full`의 `_swap`, `_sellAndStore`, `_cancel`은 바 슬롯을 선택할 수 있도록 바를 가리지 않게 둔다. |
| 확인창 | `_swapPopup`에 `_active`, `_target`, `_description`, `_accept`, `_cancel`을 넣는다. `_salePopup`은 장비·보상·손실·질문과 판매·취소 버튼을 갖춘 `SellConfirmPopup`이다. 초기화는 한 번만 한다. |
| 그림 | `PN01_Rack`, `UI13_Equip`, `UI18_Selected`, `IC03_Chest`, `IC19_Swap`, `IC21_All`, `UI02_Dialog` |

**확인** — 보관 가능할 때 빈칸이 여러 개면 선택, 한 개면 바로 보관, 없으면 교체·판매 후 보관 선택창이 떠야 한다. 빈칸 이동, 모루 교체, 판매 버튼 위 잘못된 드롭, 확인 취소 후 위치·투명도·클릭 복원을 확인한다. 일괄 판매 후 남은 칸의 번호가 바뀌면 안 된다.

## 3. 도감 · `Codex/Codex.prefab`

`Codex (CodexView) → 열기·미확인 수 + Book → 표지 / 책갈피 / 카드 / 상세·연결 / 성장`

`Presentation (CodexPresentationView)`은 Book과 형제로 두어 도감이 닫혀도 등록을 보여 준다.

| 위치 | 연결할 참조와 그림 |
| --- | --- |
| 탐색 | `_book`, `_cover`, `_unread`, `_title`, `_detail`, `_growth`를 지정한다. `_toggle`은 B, `_cancel`은 Esc, `_navigate`는 UI/Navigate의 가로축, `_wheel`은 UI/ScrollWheel의 세로축이다. 열기·닫기·이전·다음은 `Toggle()`, `Close()`, `Turn(-1)`, `Turn(1)`에 연결한다. |
| 목록 | `_tabs` 라벨 4개와 `_seals` 4개는 장비 → 유물 → 시너지 → 버프 순서다. 책갈피 버튼은 `Bookmark(0~3)`을 호출한다. `_cards`는 TMP 자식이 있는 버튼 12개다. `_links`는 유물과 시너지 양방향 연결용 `CodexLinkView`로 버튼·라벨·툴팁을 둔다. 최대 관련 항목 수만큼 준비한다. |
| 성장·넘김 | `_growthPanel`의 `_labels`와 `_gauges`는 각각 6개다. 골드·에테르·희귀·전설·무료 갱신·버프 순이다. `_effects`에 `_sheet`, 문양 RectTransform 4개, `_dust`, `_turnSound`를 연결한다. 완성 표지는 `_goldCover`다. |
| 등록 연출 | `_panel` CanvasGroup, `_shade`, `_title`, `_reward`, 같은 길이의 `_badges`와 `_icons`, 별도 `_seals` 4개와 `_goldCover`를 둔다. `_book` Animator의 **상태명**은 `Registration`, `Category`, `Complete`다. `_sparks`, `_audio`, `_registration`, `_category`, `_complete`를 연결하고 Binder가 `ResolveIcon`을 공급한다. |
| 그림 | `PN06_OpenBook`, `PN07_Cover`, `PN08_Mark`, `UI16_Seal`, `UI19_GaugeBase`, `UI20_GaugeFill`, `IC09_Prev`, `IC10_Next` |

**확인** — 최초 표지와 재열기, 마지막 페이지의 빈 카드 숨김, 미발견 정보 가림, 관련 항목 이동, 버프 레벨 이력을 본다. 일반 등록은 입력을 통과시키고 분류·전체 완성은 연출 동안만 차단한다. 넘기는 중 닫아도 다음 열기에서 책장이 원래 크기로 보여야 한다.

## 4. 결과 · `GameFlow/RunResult.prefab`

`RunResult (RunResultView) → Panel → 제목 / 탭 / Overview / Details / 재도전·타이틀`

- 기존 `GameOver.prefab`의 종료 연출 뒤에 표시한다. `_panel` 안에 `_title`과 `_overviewTab`, `_detailsTab`을 두고 `_overview`와 `_details`는 형제로 둔다. 세부 통계 TMP는 스크롤 영역 안에 둔다.
- 요약에는 `_headline`, `_growth`, `_ending`, `_farewell`, `_mythDecoration`을 둔다. 재도전 `_retry`는 Submit을 무시하는 **RetryButton**을 쓰고 `_toTitle`은 일반 Button을 쓴다. Binder가 `Initialize`에 결과 조회와 유물·시너지 이름 조회를 전달하고 `RetryRequested`, `TitleRequested`를 받는다.
- 그림은 `GO01_Result`, `GO02_Ember`, `UI12_Tab`, `IC25_Retry`, `IC26_Home`과 클리어용 `END03_Record`를 쓴다.

**확인** — 선택 가능 상태에서만 패널을 표시한다. 게임 오버에만 작별 문구, 클리어에만 신화 장식이 나온다. 포기·재접속에서도 요약과 상세를 전환해 본다. Space로 재도전되지 않고 한 번 선택하면 두 버튼이 잠겨야 한다. 같은 회차의 `OnRequestFailed(runId)`에서만 다시 열린다.

## 5. 일시정지 · `GameFlow/PauseRun.prefab`

`PauseRoot (PauseRunView) → PauseButton + Panel → 상태 문구 / 기본 버튼 / 저장 실패 버튼 / 손실 확인 버튼`

- 항상 보이는 `_pause`와 `_cancel`(UI/Cancel)을 루트에 연결한다. `_panel`에 `_message`와 아래 버튼을 두고 `Initialize(PauseRunUseCase)`를 한 번 호출한다. 버튼 가시성은 코드가 개별로 바꾸므로 상위 그룹을 꺼 두지 않는다.
- 그림은 `IC07_Pause`, `PN10_Pause`, `IC26_Home`, `IC25_Retry`, `UI10_Risk`, `UI09_Cancel`을 쓴다.

| 상태 | 보이는 버튼과 확인 동작 |
| --- | --- |
| Playing / Paused | 플레이 중에는 패널을 숨긴다. 정지 후 조작 가능하면 `_resume`으로 계속하거나 `_title`로 저장 후 이동한다. |
| Waiting / Saving | 진행 중인 결과 확인 또는 저장 문구를 표시한다. 버튼 연타로 두 번째 저장이 시작되지 않아야 한다. |
| Failed | `_retry`로 저장을 재시도하고 `_withoutSave`로 손실 경고를 연다. |
| ConfirmLoss | `_back`으로 경고를 취소한다. `_acceptLoss`를 선택했을 때만 저장 없이 이동한다. |

**확인** — 다른 창이 열린 상태의 Esc, 저장 실패 후 뒤로 가기, 정지·복귀 반복 후 강화 입력과 음악 복구를 확인한다.

## 6. 최종 도전 · `GameFlow/FinalChallenge.prefab`

`FinalChallenge (FinalChallengeView) → Frame → 주변부 / 홀드 버튼·게이지 / Effects → 문구·빛기둥·문양·입자 / 진입 차단막`

| 위치 | 연결할 참조와 그림 |
| --- | --- |
| 홀드 | `_hold`는 기존 최종 강화용 `HoldButtonView` 한 개에 연결한다. `_holdFill`과 `HoldButtonView._fill`은 **같은 Filled Image**다. `_gauge`에 CanvasGroup을 붙인다. `UI06_Enhance`, `UI19_GaugeBase`, `UI20_GaugeFill`을 쓴다. |
| 진입 | `_frame`은 흔들림·확대 전용 RectTransform이다. `_surroundings`에는 주변 UI만 넣고 버튼과 게이지는 분리한다. `_effects`와 별개로 최상단 `_entryBlocker`에 전체 화면 Graphic을 두고 진입 중만 클릭을 막는다. |
| 연출 | `_caption` 아래 `_heading`, `_line`을 둔다. `_column`, `_energy`는 CanvasGroup, `_rune`은 RectTransform, `_flames`, `_release`는 ParticleSystem이다. `FX08_Beam`, `FX10_Aura`, `OB01_Glyph`, `FX01_Spark`를 쓴다. `_music`, `_heartbeat`는 독립 AudioSource로 둔다. |

**확인** — +99 도전 진입 시 `Enter(alreadySeen)`으로 최초 3초·재진입 1초를 확인한다. `EntryFinished` 뒤 홀드를 받고 1.5초 완료 시 한 번만 요청한다. 중간 해제·포인터 이탈·포커스 손실 뒤에는 처음부터 다시 눌러야 한다. 취소와 `Leave()` 뒤 배율·문양·주변 밝기·음량·입력 차단을 확인한다.

## 제작 후 공통 점검

1. 프리팹을 저장하고 다시 열어 Missing Script, 빈 참조, 배열 순서, 중복 버튼 이벤트를 확인한다. 음원 준비 여부는 [에셋 목록](needed-assets.md)을 본다.
2. Unity 컴파일과 EditMode 테스트 후 임시 씬에서 1920×1080과 1440×1080을 비교한다. 긴 한글 이름·큰 금액·여러 줄 효과가 버튼과 겹치지 않아야 한다.
3. 각 창을 연속으로 열고 닫고, 연출 도중 비활성화한 뒤 다시 연다. 이전 툴팁·선택·이전 회차 정보가 남거나 클릭 한 번에 요청이 두 번 발생하지 않는지 확인한다.
