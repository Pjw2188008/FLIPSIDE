# 여백 전술

모눈 공책의 앞면과 뒷면에서 주사위와 장착 카드로 싸우는 Windows용 2D 턴제 전술 게임입니다. 웹 프로토타입의 네 페이지를 Unity C#으로 이식했습니다.

## 실행

Windows에서는 `Builds/YeobaekTactics/YeobaekTactics.exe`를 실행합니다. 실행 파일과 같은 폴더의 런타임 파일을 함께 두세요.

Unity에서 편집하거나 실행할 때는 다음 순서를 따릅니다.

1. Unity Hub에서 이 저장소의 `FLIPSIDE` 폴더를 Unity **6000.0.74f1**로 엽니다.
2. `Assets/Scenes/YeobaekTactics.unity` 씬을 열고 Play를 누릅니다.
3. 게임 시작을 누른 다음 주사위, 카드, 대상 칸을 고르고 **행동 실행**을 누릅니다. 대상이 없는 방어 카드는 카드 선택 후 바로 실행할 수 있습니다.
4. Windows 빌드는 **File → Build Profiles → Windows**에서 만들 수 있습니다. 시작 씬은 이미 빌드 목록에 등록되어 있습니다. 기존 URP 2D 패키지를 사용합니다.

반대 면 미니맵은 클릭하면 크게 열립니다. 실제로 다른 면으로 이동하려면 페이지 전환 카드 또는 찢어진 종이를 사용합니다. 적 위에 마우스를 올리면 이동 거리와 현재·이동 후 공격 가능 범위가 나타납니다.

## 수정 위치

| 파일 또는 폴더 | 용도 |
|---|---|
| `Assets/Yeobaek/Core` | 화면과 독립적인 C# 전투, 적 AI, 범위, 턴, 보상 |
| `Assets/Yeobaek/Runtime` | 전투 화면, 입력, 화면 전환, 배속 및 연출 |
| `Assets/Yeobaek/Resources/YeobaekRules.json` | 카드 30종, 증강 20종, 적, 지형, 스테이지, 보스 패턴 |
| `Assets/Yeobaek/Resources/Sketches` | 웹 원본의 손그림을 변환한 캐릭터 및 범위 아이콘 |
| `Assets/Yeobaek/Tests` | Unity Edit Mode와 Play Mode 테스트 및 웹 비교용 재현 데이터 |

Unity에서 **Tools → 여백 전술 → 게임 데이터**를 열면 카드 조건·수치, 증강 값, 적 능력치, 스테이지 배치와 보상, 보스 패턴의 피해량과 순서를 편집할 수 있습니다. **저장**을 누르면 JSON에 반영되며, 에디터 Play를 다시 시작하면 적용됩니다. 카드의 `damage`, `distance`, `shield` 값 중 `-1`은 선택한 주사위 눈금을 사용합니다. 효과의 연결은 원본 데이터 ID를 사용합니다.

시드를 재현하려면 시작 씬의 **Notebook Game** 오브젝트에서 **Fixed Seed**를 켜고 **Seed**를 입력합니다. 전투 엔진 테스트에서는 `Battle.InjectDice`로 현재 턴의 눈금을 지정하거나, 생성자에 주사위 공급 함수를 전달할 수 있습니다.

## 검증

Unity 6000.0.74f1에서 Edit Mode 57개와 Play Mode 2개가 모두 통과했습니다. Windows 빌드를 만들고 실행 창이 열리는 것을 확인했습니다.

Unity **Window → General → Test Runner**에서 Edit Mode와 Play Mode를 실행합니다. Edit Mode에는 웹 원본에서 가져온 12개 전투 기록과 기본 카드 전체 클리어 기록이 있습니다. Play Mode는 시작 씬, 미니맵 열람과 적 턴 입력 잠금을 확인합니다.

시드 42의 재현 기록은 기본 이동, 기본 공격, 기본 방어, 페이지 뒤집기만 장착하고 보상 증강 두 개를 사용합니다. 총 38턴, 체력 29로 보스를 처치합니다.

웹의 ‘이면 압착’은 플레이어 위치 객체를 위험 칸 하나에 공유해, 플레이어가 이동하면 그 칸까지 바뀌는 경우가 있었습니다. Unity는 요청한 규칙에 따라 턴 시작 좌표를 복사해 전체 보스 위험 칸을 고정합니다. 웹 비교용 데이터에도 같은 좌표 고정만 적용했습니다.
