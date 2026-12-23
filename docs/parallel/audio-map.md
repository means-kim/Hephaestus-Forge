# 음원 연결표

2026-12-23 기준 `main`(`3f4f03a`)의 WAV 23개를 `integration/next`(`ba92f82`)와 대조했다. 모두 48 kHz다. 두 브랜치의 씬·프리팹·카탈로그에서 이 음원들의 GUID 참조는 아직 없다. 아래는 **연결할 위치**다. 길이는 WAV 헤더 기준이며 청취와 Unity 재생 확인은 보류 중이다.

## 강화 효과음 13개

파일은 `Assets/05_Audio/SFX/Enhancement/`, 대상은 [EnhanceEffectCatalog.asset](../../Assets/07_Data/Enhance/EnhanceEffectCatalog.asset)이다. 결과 행은 배열 순서가 바뀌어도 **Type**으로 찾는다. 아래 인덱스는 현재 에셋 기준이다.

| 파일 | 길이 | 연결할 필드 | 연결 방법 |
| --- | --- | --- | --- |
| `SE01_Hammer_01.wav` | 0.16초 | `_strikeSound` | 통합 코드에서 기본 타격음 |
| `SE01_Hammer_02.wav` ~ `SE01_Hammer_05.wav` | 각 0.16초 | `_strikeVariants[0]` ~ `[3]` | 통합 코드에서 번호순. `_hammer`로 Hammer01~05 중 하나 선택 |
| `SE32_Swing.wav` | 0.08초 | `_swingSound` | 통합 코드에서 휘두르기 시작음 |
| `SE02_Success.wav` | 0.19초 | `_results[1].Sound` | Success · main에서 지정 가능 |
| `SE03_Fail_01.wav` | 0.15초 | `_results[2].Sound` | Failure · 수동 지정 후보 |
| `SE03_Fail_02.wav` ~ `SE03_Fail_04.wav` | 각 0.15초 | 같은 Failure 행의 `Sound` 한 칸 | 01 대신 하나씩 비교한다. 동시 보관용 배열은 없다 |
| `SE04_Great.wav` | 0.48초 | `_results[0].Sound` | GreatSuccess · main에서 지정 가능 |
| `SE07_Break.wav` | 0.70초 | `_results[5].Sound` | Destruction · main에서 지정 가능 |

- **통합 코드에서** 카탈로그의 `Assign Enhancement Sounds`를 실행하면 타격 5개, 휘두르기, 성공·대성공·파괴까지 9개가 들어간다. 실패음은 수동으로 하나만 지정한다. 미끄러짐·대실패·보호·콤보 칸에 실패음 변형을 넣지 않는다.
- `GameScene`의 `EnhanceResultEffectView._catalog`와 `_audioSource`는 이미 참조가 있다. 효과음은 `PlayOneShot`으로 재생하므로 AudioSource의 clip에 중복 지정하지 않는다. 타격 시점은 사용자 결정 전까지 유지한다.

## 배경음과 클릭음 2개

파일 경로는 `Assets/05_Audio/` 기준이다. 두 곳 모두 통합 코드가 필요하다. Inspector에서는 각 필드에 AudioSource를 연결하고 **그 소스의 AudioClip**에 WAV를 넣는다. Play On Awake는 끈다.

| 파일 | 길이 | 연결할 곳 | 확인 동작 |
| --- | --- | --- | --- |
| `BGM/Layers/MU02_01_Lyre.wav` | 60초 | 대장간 `ForgeMusicView._layers[0]`의 clip | 1단계부터 반복. 나머지 7칸은 비워 두고 같은 음원을 복제하지 않는다 |
| `SFX/UI/SE12_Click.wav` | 0.09초 | `GameFlow/Title.prefab`의 `TitleButtonFeedback._metal`이 참조할 소스의 clip으로 제안 | 왼쪽 버튼을 누를 때 한 번. 호버나 OnClick에 중복 등록하지 않는다 |

타이틀과 초심에 같은 망치음을 쓰려면 `TitleView._strike`와 `FinalEvolutionCinematicView._strikeSound`의 AudioSource에도 선택한 SE01을 지정할 수 있다. 이 연결은 선택 사항이다.

## 도감과 기본 조작음 8개

경로는 `Assets/05_Audio/SFX/` 기준이다. 도감은 통합 코드에 재생 필드가 있다. 나머지 7개는 전용 연결 필드를 확인하지 못해 재생 시점을 제안으로 적었다.

| 파일 | 길이 | 연결 위치 또는 제안 |
| --- | --- | --- |
| `Codex/SE15_Book.wav` | 0.24초 | `CodexPageEffectsView._turnSound`가 참조하는 AudioSource의 clip. 책장을 넘길 때 재생하고 등록·완성음과 구분한다 |
| `UI/SE12_02_Wood.wav` | 0.09초 | 나무 버튼 누름. 금속 클릭음과 하나만 선택 |
| `UI/SE12_03_Paper.wav` | 0.09초 | 종이 탭 누름. 책장 넘김이 재생되는 동작은 제외 |
| `UI/SE12_04_Hover.wav` | 0.06초 | 타이틀·상점 버튼에 포인터가 진입할 때 한 번 |
| `UI/SE13_Deny.wav` | 0.13초 | 조작이 거절될 때 한 번. 회생 안내용 경고와 구분 |
| `UI/SE14_02_Gear.wav` | 0.18초 | 설정 창이 열릴 때 |
| `UI/SE14_03_Pause.wav` | 0.22초 | 일시정지에 진입할 때 |
| `UI/SE14_04_Confirm.wav` | 0.12초 | 확인 창에서 선택을 확정할 때. 기본 클릭음과 중복 재생하지 않는다 |
