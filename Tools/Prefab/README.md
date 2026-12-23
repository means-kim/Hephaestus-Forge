# 여섯 화면의 프리팹 생성

**현재 보류 중이다.** [Unity 확인 절차](../../docs/parallel/unity-check-codex.md)에 따라 사용자가 허용한 뒤에만 실행한다. [제작 준비서](../../docs/parallel/prefab-plan.md)와 달라진 부분은 통합 브랜치의 Binder와 가득 찬 보관함 전용 슬롯을 반영했다.

## 실행 전

1. 승인된 작업 폴더에 여섯 화면과 Binder가 모두 있는지 확인한다. 작성 기준은 `integration/next`의 `97a730b`다. 컴파일 오류가 없어야 한다.
2. 연결된 Editor의 실제 프로젝트 경로가 지정한 폴더와 같고 저장하지 않은 작업이 없는지 확인한다. 다른 프로젝트나 플레이 모드에서는 실행하지 않는다. 기존 씬을 저장하지 않는다.
3. 아래 명령에서 두 경로를 승인된 프로젝트의 절대 경로로 바꾼다. Editor가 이미 열려 있을 때만 쓴다.

```powershell
unity command --project-path "<프로젝트>" script eval --file "<프로젝트>/Tools/Prefab/BuildScreens.csx" --json --no-banner
```

임시 씬에서 만들고 닫은 뒤 이전 활성 씬으로 돌아간다. 이미 있는 프리팹은 건너뛰고 기존 컨트롤러는 재사용한다. 오류 전 저장한 파일은 남으므로 변경 목록을 확인한다. 성공 메시지에 나온 경로와 추가 연결 목록을 따로 확인한다.

## 생성물과 씬 연결

경로는 `Assets/02_Prefab/` 기준이다. 기존 Canvas 밑에 루트를 전체 늘림으로 붙인다. 씬 참조는 프리팹에 저장하지 않는다. 아래 연결을 마치기 전에는 플레이하지 않는다.

| 생성할 프리팹 | 별도로 연결할 항목 |
| --- | --- |
| `Shop/Shop.prefab` | `ShopBinder`를 GameInstaller에 연결한다. `ShopPopupView._music`은 상점에서 음량을 줄일 기존 AudioSource다. 축소·상세 상품 총 6개의 `ShopProductView._grayscale`에는 품절용 회색조 재질이 필요하다. |
| `Storage/Storage.prefab` | `StorageBinder`와 자식 `SellConfirmPopup`을 GameInstaller에 연결한다. 다른 판매 화면도 같은 확인창을 참조해 한 번만 초기화한다. 활성 장비와 모루에 `StorageDragController`를 연결하고 `_bar`에 생성한 슬롯 바를 지정한다. `_point`는 각각 ActiveEquipment와 Anvil이고 이동하는 이미지에만 `_image` CanvasGroup이 필요하다. |
| `Codex/Codex.prefab` | `CodexBinder`를 연결한다. 페이지 넘김 AudioSource의 clip과 `CodexPresentationView`의 `_registration`, `_category`, `_complete`는 음원 준비 후 지정한다. |
| `GameFlow/RunResult.prefab` | `RunResultBinder._opening`에 회차 시작 화면을 지정한다. 기존 게임 오버 화면은 유지한다. |
| `GameFlow/PauseRun.prefab` | `PauseRunBinder._shop`, `_storage`, `_codex`에 위의 Binder를 연결한다. |
| `GameFlow/FinalChallenge.prefab` | `FinalChallengeBinder._music`에 ForgeMusicBinder를 연결한다. 생성한 `FinalEnhancePanel` 하나만 GameInstaller와 홀드 입력에 사용한다. 기존 패널과 이중 연결하지 않는다. 공용 연결 담당이 `FinalImpactView.Initialize`를 호출해야 한다. 음악·심박·저음 충격 AudioSource의 clip도 확인한다. |

- 입력은 기존 InputActionReference만 찾는다. `UI/Cancel`, `UI/Navigate`, `UI/ScrollWheel` 외에 `OpenStorage`(Tab), `StorageSlot1`~`StorageSlot5`(숫자), `OpenCodex`(B)가 필요하다. 누락 시 공용 입력 담당에게 요청하고 `StorageSlotBarView._toggle`, `_shortcuts`, `CodexView._toggle` 등 해당 칸에 수동 지정한다. 다시 실행해도 기존 프리팹은 바뀌지 않는다.
- `Shop/Mini.controller`, `Shop/Offers.controller`, `Codex/Book.controller`에는 기본 반동 클립이 들어간다. 실제 카드 발광·입자 정렬·시간 조정은 화면에서 확인한다. Overlay Canvas에서는 일반 ParticleSystem이 UI 뒤로 가려질 수 있다.
- 최종 확인은 재임포트 → Inspector의 빈 참조와 중복 이벤트 → 전체 EditMode → 1920×1080과 1440×1080에서 [화면별 동작](../../docs/parallel/prefab-plan.md) 순이다. GameScene, 입력 설정, 음원, 스프라이트는 생성 대상에서 제외한다.

## 게임필 승인 그림 30종

**Editor 사용 허락 뒤에만 실행한다.** [승인 목록](../../Assets/01_Script/UI/GameFeelArt/GameFeelArtSource.cs)은 FX15~20, SS05~20, UI25~32로 한정한다. FX21~30과 MK01~06은 연결하지 않는다. 파일 등록 여부와 관계없이 목록 밖의 ID를 조회하면 null이다. 해당 효과만 생략한다.

### 연결 위치

[카탈로그](../../Assets/01_Script/UI/GameFeelArt/GameFeelArtCatalog.cs)는 `Assets/07_Data/GameFeelArtCatalog.asset` 하나다. GF-05·10·15의 14·11·5종을 함께 보관한다. 아래 화면에는 `[SerializeField] private GameFeelArtCatalog _gameFeelArt;`가 필요하다. UI25만 기존 버튼 필드를 쓴다. 프리팹 경로는 `Assets/02_Prefab/` 기준이다.

| GF | 소유 위치 | 참조할 그림과 용도 |
| --- | --- | --- |
| 06 | 씬 `HammerView` | FX15·FX16·FX17과 SS05를 날 접촉점에 배치 |
| 06·07·08 | 씬 `EnhanceResultEffectView` | FX18 미끄러짐, FX19·SS06 대성공, SS07 대실패 균열, SS09 보호 흡수, UI26·UI27 콤보 장식과 SS11·SS12 백금 화염·전기 |
| 02·03·06·09 | 씬 `GameFeelView` | FX20 대성공·최종 집중선을 공통 전면 효과에서 한 번만 표시 |
| 08 | `Buff/BuffEffects.prefab`의 `BuffDestructionView` | 실제 파괴의 SS07 균열·SS08 폭발과 S05의 SS14 회오리·SS15 날개를 같은 시간표에 합성 |
| 09 | `GameFlow/FinalChallenge.prefab`의 `FinalChallengeView`와 `FinalImpactView` | UI25는 생성기의 Hold 배경 Image와 `_challengeButton`에 연결한다. 진행 게이지는 그대로 둔다. SS13은 최종 번개 |
| 11 | 씬 `EvolutionEffectView` | SS10 승급 폭발 |
| 11 | `GameFlow/ForgeStage.prefab`의 `ForgeStageView` | SS18 화덕 기포, SS19 공간 균열, UI32 최고 기록 명판 |
| 12 | `Relic/RelicBar.prefab`의 `RelicEffectView` 5개 | R17 발동 때 SS13의 아래 중앙을 도착점에 고정한다. 충전만으로 재생하지 않는다 |
| 13 | 씬 `SellEffectView` | SS16 실수령 금화 이동 중 회전. 재화 HUD에서 중복 표시하지 않는다 |
| 14 | `Shop/Shop.prefab`의 `ShopCardView` 3개 | UI28 갱신되는 카드 뒷면. 잠금 유지 칸 제외 |
| 14 | `Codex/Codex.prefab`의 `CodexView`와 `CodexPresentationView` | 전자는 SS17 책 펼침, 후자는 CDX-29의 SS20 봉인 파괴·UI29 도장·UI30 표지·UI31 문장 |

`_gameFeelArt?.Find("SS17")`처럼 시작할 때 항목을 얻어 둔다. `SpriteRenderer`용 원본 클립은 `Entry.Clip`에 보존한다. UI Image에는 `entry?.FrameAt(경과초)`의 Sprite를 쓴다. 값이 null이면 Image를 숨긴다. SS17은 좌상단부터 4열 2행이다. SS11·16·18만 반복한다. 나머지 시트는 마지막 컷을 한 프레임 유지한 다음 숨긴다. 한 효과에서 클립과 Image를 동시에 재생하지 않는다.

### 실행 순서

1. 담당 세션의 필드가 반영된 통합 코드로 컴파일이 끝난 뒤 `GameFeelArtTests`의 원본·순서·누락 검사를 실행한다. 프리팹 6개가 이미 있으면 재생성하지 않는다. `BuildScreens.csx`와 일괄 할당 도구는 같은 `PrefabFields.Wire`를 사용한다.
2. 플레이 및 프리팹 편집을 종료한 상태에서 `Tools/Hephaestus Forge/Game Feel Art/1 Check Sources and Fields`를 실행한다. 원본과 분할 그림·클립, 프리팹의 대상 개수와 필드를 확인한다. 다른 카탈로그나 사용자 지정 버튼이 연결돼 있으면 자동으로 덮어쓰지 않는다.
3. 같은 메뉴의 `2 Assign Approved Art`로 카탈로그를 생성·갱신하고 6개 프리팹에 일괄 적용한다. 저장 전 검사를 다시 한다. 저장 중 실패하면 이미 저장된 파일은 남는다. 변경 목록을 확인하고 원인을 해결한 뒤 다시 실행한다. 같은 참조는 다시 저장하지 않는다.
4. `3 Check Assigned Art`와 EditMode의 `GameFeelArtTests.AssignedCatalogAndAllPrefabSlotsMatchApprovedSources`를 직접 선택해 실행한다. 카탈로그와 프리팹 외에 원본 그림·메타데이터·클립의 변경이 없는지 확인한다.
5. `claude-stage2`가 씬 전용 5개 화면에 카탈로그를 연결하고 `GameInstaller._gameFeelView`를 확인한다. 열린 GameScene에서 `4 Check Loaded GameScene`으로 검사한다. 도구는 씬을 열거나 저장하지 않는다.
6. 두 해상도에서 [QA14](../../docs/features/game-feel/tasks.md#인수-시험)의 마지막 컷과 루프 경계, SS13 피벗, SS17 행 전환을 기록한다. GF-08의 보호·재탄생 분기와 QA15의 취소·회수는 기존 시험에 합친다.
