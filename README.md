# FLIPSIDE

모눈 공책의 양면에서 주사위와 장착 카드로 싸우는 Windows용 2D 턴제 전술 게임입니다. 원본 웹 프로토타입의 네 페이지를 Unity C#으로 이식했습니다.

## 실행

Windows에서는 `Builds/FLIPSIDE-Readable/FLIPSIDE.exe`를 실행합니다. 실행 파일과 같은 폴더에 있는 런타임 파일도 함께 두세요.

Unity에서 실행하거나 편집할 때는 다음 순서를 따릅니다.

1. Unity Hub에서 `FLIPSIDE`를 Unity **6000.0.74f1**로 엽니다.
2. `Assets/Scenes/YeobaekTactics.unity`를 열고 Play를 누릅니다.
3. **게임 시작**을 누른 뒤 주사위 → 카드 → 대상 칸 → **행동 실행** 순으로 진행합니다. 주사위를 카드로 끌어 놓아도 됩니다. 방어처럼 대상 칸이 필요 없는 카드는 바로 실행할 수 있습니다.
4. Windows 빌드는 **File → Build Profiles → Windows**에서 만듭니다. 시작 씬은 빌드 목록에 등록되어 있습니다. 기존 URP 2D와 uGUI 패키지를 사용합니다.

타이틀의 **환경 설정** 또는 전투 중 **메뉴 → 환경 설정**에서 해상도와 창 모드 또는 전체 화면을 선택한 뒤 **화면 적용**을 누릅니다. 전체 음량, 배경음, 효과음은 슬라이더에서 즉시 바뀌며 설정은 Windows 빌드에서 다시 실행해도 유지됩니다.

환경 설정 상단의 **언어 / Language** 버튼을 누르면 **한국어**와 **English**가 즉시 전환됩니다. 선택한 언어는 다음 실행에도 유지됩니다.

첫 시작에는 별도의 연습 전장이 열립니다. 무료 이동·주사위 보정·공격·방어, 턴 종료, 뒷면 열람·양면 관통·페이지 뒤집기, 적의 범위 확인을 실습하면 **1페이지 시작**이 활성화됩니다. 완료 후 타이틀의 **튜토리얼**에서 다시 연습할 수 있습니다.

**기본 이동**은 무료로 최대 2칸, 주사위를 쓰면 기본 3칸 또는 강화 시 5칸 이동합니다. 두 방식은 턴당 사용 횟수를 공유합니다. 미사용 주사위를 선택해 **주사위 보정**에서 턴당 한 번 ±1 바꿀 수 있습니다. 매 턴 후보 주사위 5개 중 3개를 선택해 확정합니다. 모든 눈금으로 카드 기본 효과를 쓸 수 있으며, ◆가 표시된 카드는 해당 눈금으로 강화됩니다. 시작 덱의 기본 카드만 첫 턴부터 낮은 눈금, 짝수, 높은 눈금, 홀수 조건을 순환합니다. 각 카드는 기존 조건에서 시작하고 다음 턴에 조건이 바뀝니다.

전투 중에는 **Esc** 또는 **메뉴**를 눌러 일시 정지하고, 설정을 열거나 타이틀로 돌아가거나 게임을 종료할 수 있습니다. 나가기를 확정하면 해당 판의 진행이 종료됩니다.

작은 지도는 반대 면을 열람할 때 사용합니다. 실제 이동에는 전환 카드나 찢어진 종이가 필요합니다. 전장의 적 또는 오른쪽 적 목록을 클릭하면 선택한 적의 공격 범위가 나타납니다. 공격·이동·이동 후 범위를 전환하거나 필요할 때 전체 위협을 표시할 수 있습니다.

## Hierarchy

```text
YeobaekTactics
├── Main Camera
├── EventSystem
├── GameSystems / GameManager
└── Canvas
    ├── Background
    └── NotebookLayout
        ├── BattlePanel
        │   ├── TopPanel, StageHeader
        │   ├── BoardPanel / MainBoard / Tiles, Units, BattleEffects
        │   ├── Sidebar / MiniMapPanel, EnemyInfoPanel, AugmentPanel
        │   └── ActionPanel / DiceContainer, CardContainer, CardDescription
        └── TitlePanel, SettingsPanel, CardRewardPanel, AugmentRewardPanel
            InventoryPanel, ResultPanel, TutorialPanel, PausePanel
```

웹의 상단 페이지 및 상태, 가운데 공책 전장, 오른쪽 미니맵·적·증강, 하단 카드와 주사위 배치를 사용합니다. 앞·뒷면 탭, 주사위 드래그, 대상 선택 후 실행, 모달 보상 및 장착 흐름을 옮겼습니다. Unity에서는 16:9 화면에서 하단 조작부가 계속 보이도록 적 목록을 내부 스크롤로 구성했습니다.

## 디자인과 연출 편집

타이틀과 환경 설정은 각각 `Prefabs/UI/FlipsideTitle`과 `Prefabs/UI/FlipsideSettings`에서 수정합니다. 전투 중 안내 문구는 `BoardPanel → FirstBattleTutorial`의 Inspector에서, 배경음과 효과음은 `GameSystems → Audio`의 참조에서 바꿀 수 있습니다.

`Assets/Yeobaek/Data/Catalog.asset`의 **Dice Per Turn**과 **Tactics**에서 주사위 후보·확정 개수, 증강의 증가량, 무료 이동, 보정, 뒤집기 제한을 편집합니다. 조작 버튼과 안내 텍스트는 전투 씬의 `ActionPanel`에서 편집합니다. [주사위 선택 및 피해 강화](Docs/DiceDraft.md) · [직전 카드·증강 개편표](Docs/CombatOverhaul.md)

| 편집 대상 | Unity에서 수정하는 위치 |
|---|---|
| 패널·텍스트·버튼 크기와 위치 | 씬에서 오브젝트를 선택하고 **Rect Transform**의 Anchors, Pivot, Pos, Width, Height를 수정합니다. **Canvas Scaler**는 기준 1600×900을 사용합니다. |
| 전장과 미니맵 | `MainBoard`와 `MiniMap`의 Rect Transform 및 각각의 `Tiles`에 붙은 **Grid Layout Group → Cell Size / Spacing**을 수정합니다. 좌표 눈금은 `BoardPanel`의 텍스트 오브젝트입니다. |
| 카드·주사위 간격과 크기 | `CardContainer`·`DiceContainer`의 **Horizontal Layout Group → Spacing**과 `ActionCard`·`EmptySlot`·`Die` Prefab의 **Layout Element → Preferred Width / Height**를 수정합니다. |
| 배경·글자·카드·증강 외형 | 씬 또는 Prefab의 **Image**와 **TextMeshPro**에서 색, 이미지, 폰트와 크기를 수정합니다. 카드·증강별 이미지는 각 데이터 에셋에 있습니다. |
| 플레이어 및 적 외형 | `Prefabs/Units`의 **Artwork → Image → Source Image**를 교체합니다. 적 데이터에서 캐릭터 Prefab 전체를 바꿀 수도 있습니다. 체력 표시와 보호막도 유닛 Prefab 안에 있습니다. |
| 위험 범위·피해·공격 효과 | `Prefabs/Board`의 범위 Prefab에서 Overlay와 RangeIcon을, `Prefabs/Effects`에서 아이콘·글자·투명도를 수정합니다. 각 보드의 **Battle Board View**에서 효과 Prefab을 교체합니다. |
| 애니메이션과 재생 시간 | `Animations/InkMotion.controller`와 `InkPulse.anim`을 수정하거나 Prefab의 Animator Controller를 교체합니다. **GameSystems → GameManager → 기본 연출 시간**에서 이동, 공격, 피해, 페이지 전환, 굴림과 대기 시간을 조정합니다. |

Prefab은 `Assets/Yeobaek/Prefabs`에 있습니다. **Cards**에는 행동 카드·빈 슬롯·카드 보상·인벤토리 카드, **Dice**에는 주사위, **Units**에는 플레이어와 적, **Board**에는 격자·지형·위험 표시, **UI**에는 적 정보·증강·증강 보상, **Effects**에는 피해·보호막·이동/공격 관련 시각 효과가 있습니다.

## 밸런스와 양면 배치 편집

- `Assets/Yeobaek/Data/Cards`에서 카드 30종의 고정 기본 효과, 강화 조건과 강화 효과, 사거리, 사용 제한을 편집합니다.
- `Data/Augments`에서 증강 20종의 이름, 설명, 아이콘과 효과 수치를 수정합니다. 원본 효과 ID가 발동 규칙을 연결합니다.
- `Data/Enemies`와 `Data/Bosses`에서 적 9종의 능력치와 Prefab을 수정합니다. `KeeperPatterns`에서 보스 피해량, 범위, 약점 보너스, 페이즈 체력 비율과 패턴 순서를 조정합니다.
- `Data/Stages`의 페이지 에셋을 선택하면 Inspector에 앞면·뒷면 격자가 표시됩니다. 칸을 선택해 적과 지형을 배치하거나 플레이어 시작점으로 지정할 수 있습니다. Inspector의 배치 미리보기와 실제 게임은 같은 에셋을 사용합니다. 스테이지 상단에서 보상 순서를 조정합니다.
- `Data/Catalog`에 스테이지 순서, 기본 카드, 첫 보상의 카드 그룹과 기본 플레이어 수치가 있습니다. 전투는 Play 시작 시 에셋에서 복사한 데이터를 사용합니다.

## 검증

Unity 6000.0.74f1에서 **Edit Mode 59개, Play Mode 6개**가 통과했습니다. 1600×900 Windows 검증 빌드에서 타이틀, 전투, 관통 미리보기, 카드 보상, 장착, 결과 화면을 확인했습니다.

**Window → General → Test Runner**에서 Edit Mode와 Play Mode를 실행합니다. 카드 30종의 180개 눈금 조합, 고정 시드의 네 페이지 및 보스 클리어, UI 씬과 Prefab 연결, 에셋 편집 반영 및 전투 입력을 검증합니다.

보스 ‘이면 압착’의 위험 칸은 이전 Unity 이식과 동일하게 턴 시작 시 고정됩니다.

한글 UI는 Noto Sans KR의 굵기 400 인스턴스를 사용합니다. [SIL Open Font License 1.1](https://github.com/google/fonts/blob/main/ofl/notosanskr/OFL.txt)
