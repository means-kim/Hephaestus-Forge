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
