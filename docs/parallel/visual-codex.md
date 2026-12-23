# 화면·프리팹 작업 지시: 코덱스 (codex-visual)

> 2026-12-23 인계 담당은 `codex-visual`다. 이 문서의 과거 단계·브랜치·세션 배정과 Editor 지시는 종료됐다. 현재 작업은 [9개 워크트리 배정표](next-work.md)와 [Unity 운영 절차](unity-check-codex.md)를 따른다. 아래는 기존 기능 범위와 검증 절차 참고용이다. 클로드 워크트리를 사용하지 않는다.

규칙은 [CLAUDE.md](../../CLAUDE.md)를 따른다. 이 문서는 화면 작업에만 필요한 내용을 적는다. 같은 시간에 클로드는 `claude-stage2`에서 서버 기능을, 다른 코덱스는 `codex-stage2`에서 유물 시너지와 상점을 맡는다.

목표는 `main`에 올라온 에셋으로 프리팹과 화면 스크립트를 만드는 것이다. 에셋 이미지는 사용자가 만들어 `main`에 올린다. 직접 새로 그리거나 원본 이미지를 고치지 않는다.

## 작업 순서

순서마다 최신 `main`에서 브랜치를 만들고 PR을 따로 올린다.

| 순서 | 브랜치 | 작업 | 에셋 |
| --- | --- | --- | --- |
| 1 | `feat/visual` | 갈무리11 TMP 폰트 에셋을 만들고 기본 대체 폰트로 등록. 장비 이름표에 적용([EQ-11](../features/equipment/tasks.md)의 폰트 부분) | `Assets/06_Font/` |
| 2 | `feat/visual-forge` | 대장간 프리팹과 `ForgeStageView`: 배경 8단계 전환, 망치, 모루([FLW-51, FLW-58](../features/game-flow/tasks.md)의 화면 부분) | `Assets/03_Sprite/Background/`, `Assets/03_Sprite/Forge/` |
| 3 | `feat/visual-relic` | 유물 슬롯 바, 상세 팝업, 툴팁, 드래그([REL-16](../features/relic/tasks.md)) | 아이콘이 없으면 임시 표시 |
| 4 | `feat/visual-title` | 타이틀 화면 배치와 망치·마우스 반응([FLW-49](../features/game-flow/tasks.md)의 화면 부분) | 로고가 없으면 갈무리11 글자로 대신 |

위 1~4는 끝났다. 이어서 할 작업은 다음과 같다.

| 순서 | 브랜치 | 작업 | 에셋 |
| --- | --- | --- | --- |
| 5 | `feat/visual-relic-effects` | 유물 아이콘과 연출의 남은 부분([REL-16](../features/relic/tasks.md)) | `Assets/03_Sprite/Relic/` |
| 6 | `feat/visual-buff` | 버프 슬롯 8칸, 잔여량, 툴팁, 게이지([BUF-22, BUF-31](../features/buff/tasks.md)) | `Assets/03_Sprite/Buff/`, `Assets/03_Sprite/UI/Common/` |
| 7 | `feat/visual-synergy` | 시너지 상태와 발동 표시([SYN-15](../features/relic-synergy/tasks.md)) | `Assets/03_Sprite/Synergy/`, `Assets/03_Sprite/UI/Common/` |
| 8 | `feat/visual-common` | 재화 아이콘과 공통 패널·버튼 적용. `UI/Core/`는 고치지 않고 요청으로 남긴다 | `Assets/03_Sprite/Currency/`, `Assets/03_Sprite/UI/Common/` |

위 5~8은 끝났다. 이어서 할 작업은 다음과 같다.

| 순서 | 브랜치 | 작업 |
| --- | --- | --- |
| 9 | `feat/visual-recovery` | `RecoveryView`: 부족한 골드, 첫 행동, 확률에 따른 회생, 포기 버튼과 확인창([FLW-36](../features/game-flow/tasks.md)). 골드 부족 강조와 "불꽃이 꺼졌다" 게임 오버 연출(FLW-52) |
| 10 | `feat/visual-buff-effects` | 버프 획득·발동·종료 연출과 +99 특별 파괴 연출([BUF-32, BUF-33, BUF-37](../features/buff/tasks.md)의 화면 부분). `BuffEventDto`를 받아 재생한다. #39가 `main`에 합쳐진 뒤에 시작한다 |
| 11 | `feat/visual-tutorial` | `TutorialView`: 대사, 강조 표시, 건너뛰기(FLW-34, FLW-50의 화면 부분) |
| 12 | `feat/visual-ending` | 초심 탄생과 상세 화면, 엔딩 본편, 크레딧(FLW-39, FLW-55, FLW-56, FLW-60의 화면 부분) |

위 9~12는 화면 코드와 프리팹까지 `main`에 합쳤다. 씬 연결은 `claude-stage2`가 맡는다.

- 9의 값과 함수는 PR #54의 "codex-visual" 요청과 게임 진행 ADR의 "구현 계약 (회생 판정)"을 따른다.
- 결과 화면(FLW-40, FLW-57)은 `claude-stage2`가 `run_result`의 DTO와 UseCase를 만든 뒤에 한다.
- 앞 순서가 다른 작업을 기다리면 다음 순서로 넘어간다.
- 음향과 새 그림이 필요하면 만들지 않고 "필요한 에셋"에 적는다. HUD 캔버스가 Overlay라 `ParticleSystem`이 보이지 않으므로 입자는 `Image`로 만든다.

- 배경 파일 BG01~BG08은 대장간 1~8단계(+0·5·15·30·50·75·99·100)에 차례로 대응한다.
- 단계 판정과 확률 같은 게임 규칙을 화면에서 계산하지 않는다. View는 정해진 값을 받아 보여 주기만 한다. 회차 상태나 강화 결과처럼 아직 없는 기능과의 연결은 남은 범위로 적는다.
- 할 수 없는 부분이 있는 항목은 체크하지 않고, 끝낸 범위와 남은 범위를 그 아래에 적는다.
- 임시 표시로 둔 에셋은 필요한 이름·크기와 함께 PR 설명의 "필요한 에셋"에 적는다.

## 수정할 수 있는 곳

- `Assets/02_Prefab/`, `Assets/04_Animation/`, `Assets/07_Data/`의 `Equipment/`, `GameFlow/`, `Relic/`, `Buff/`, `RelicSynergy/`, `Currency/` 폴더
- `Assets/01_Script/UI/Equipment/`, `Assets/01_Script/UI/GameFlow/`, `Assets/01_Script/UI/Relic/`, `Assets/01_Script/UI/Buff/`, `Assets/01_Script/UI/RelicSynergy/`, `Assets/01_Script/UI/Currency/`
- `Assets/06_Font/`의 새 TMP 폰트 에셋과 `Assets/TextMesh Pro/Resources/TMP Settings.asset`의 대체 폰트 목록
- `docs/features/`의 `equipment/`, `game-flow/`, `relic/`, `buff/`, `relic-synergy/`, `currency/` 문서 중 위 작업 항목
- `Assets/01_Script/Tests/EditMode/`의 새 테스트 파일

`GameScene.unity`, `GameInstaller`, `.asmdef`, `Assets/Settings/`, `ProjectSettings/`, `Packages/`, `supabase/`, UI가 아닌 기능 코드는 수정하지 않는다. 필요한 변경은 PR 설명의 "클로드에게 요청"에 적는다. Unity가 자동으로 바꾼 파일도 커밋하지 않는다.

## 만드는 방법

- 화면은 uGUI와 TextMeshPro로 만든다. 도트 그림이므로 스프라이트의 기존 가져오기 설정(Point 필터)을 유지한다.
- 폰트는 한글이 WebGL에서도 나와야 한다. 정적·동적 방식 중 고른 것과 이유, 파일 크기를 PR에 적는다. `LICENSE.txt`는 그대로 둔다.
- 기준 화면은 배경 그림 크기인 1920×1080이고, 다른 비율에서도 버튼과 글자가 잘리지 않게 한다.
- DOTween을 쓸 수 있다. 다만 `Modules/`의 확장 함수(`Image.DOFade` 등)는 게임 asmdef에서 보이지 않으므로 `DOTween.To`나 `Transform` 확장 함수를 쓴다. 오브젝트가 꺼지거나 파괴되면 재생 중인 연출을 정리한다.
- 연출이 겹쳐도 원래 자세와 크기로 돌아와야 한다.
- 입력은 새 Input System만 쓴다. 유물 이동은 이미 있는 `MoveRelicUseCase`를 부르고, 입력을 받기 전에 `RequestStatusManager.IsInputLocked`를 확인한다.
- 프리팹에는 필요한 참조를 모두 연결하고, 외부에서 받을 객체는 `Initialize` 같은 공개 함수로 받는다. 그 함수의 입력을 PR에 적는다.

## 확인

- 이 세션이 코덱스 PR의 Unity 확인과 프리팹 제작을 맡는다. 절차와 보류 여부는 [unity-check-codex.md](unity-check-codex.md)를 따른다.
- Unity Editor를 새로 띄우지 않는다. 배치 모드도 쓰지 않는다.
- 코드, EditMode 테스트 작성, lint까지 끝내고 초안 PR을 올린다. PR의 "Unity 확인 필요"에 다음을 적는다.
  - 만들거나 연결할 프리팹과 참조, 필요한 에셋
  - 실행할 테스트, 캡처할 화면과 해상도(1920×1080과 다른 비율 하나)
- 프리팹 파일은 Unity 없이 손으로 만들지 않는다. Editor를 쓸 차례에 만든다.
- PR 하나를 올리면 기다리지 않고 다음 순서로 넘어간다. 컴파일, 테스트, 화면을 확인하기 전에는 `main`에 합치지 않는다. WebGL 빌드는 하지 않는다.
