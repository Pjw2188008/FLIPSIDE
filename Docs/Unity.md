# FLIPSIDE Unity 개발 가이드

[게임 소개](../README.md) · [코드 안내](Code/README.md) · [카드와 증강](CardsAndAugments/README.md)

FLIPSIDE는 Windows와 WebGL에서 실행하는 2D 턴제 전술 게임입니다. 한 씬에서 타이틀, 연습 전장, 4개 스테이지의 16개 전투 페이지를 표시합니다.

## 실행

저장소에는 Unity 프로젝트가 들어 있습니다. `Builds/`는 Git 추적 대상에서 제외됩니다.

- Windows 배포본은 실행 파일과 데이터 폴더, 런타임 라이브러리를 함께 둡니다.
- WebGL은 Unity Hub에서 해당 에디터의 Web Build Support를 설치한 뒤 Build Profiles에서 Web을 선택하고 Build And Run으로 확인합니다. 일반 빌드는 HTTP 서버에서 여세요. 이전에 만든 로컬 실행용 `FLIPSIDE.local.js`는 기본 빌드에 포함되지 않으며 다른 버전의 빌드와 섞으면 안 됩니다.
- 저장소 루트의 [index.html](../index.html)은 게임 기능을 소개하는 정적 페이지입니다. 화면 자료는 `Docs/Images/`에 있습니다. WebGL 플레이어의 진입 파일과 경로를 구분하세요.

Unity에서 실행하거나 편집할 때는 다음 순서를 따릅니다.

1. Unity Hub에서 `FLIPSIDE`를 Unity **6000.0.74f1**로 엽니다.
2. `Assets/Scenes/YeobaekTactics.unity`를 열고 Play를 누릅니다.
3. **게임 시작**을 누른 뒤 주사위 → 카드 → 대상 칸 → **행동 실행** 순으로 진행합니다. 주사위를 카드로 끌어 놓아도 됩니다. 방어처럼 대상이 없는 카드는 대상 선택을 건너뜁니다.
4. Windows 빌드는 **File → Build Profiles → Windows**에서 만듭니다. 시작 씬은 빌드 목록에 등록되어 있습니다. 기존 URP 2D와 uGUI 패키지를 사용합니다.

**환경 설정 → 행동 실행 방식**은 기본적으로 실행 버튼으로 확인합니다. 선택 즉시 실행을 켜면 유효한 대상 선택 시 행동합니다. 추가 주사위를 더 고를 수 있는 경우에는 선택을 일찍 마칠 수 있도록 확인 버튼이 남습니다.

타이틀의 **환경 설정** 또는 전투 중 **메뉴 → 환경 설정**에서 해상도와 창 모드 또는 전체 화면을 선택한 뒤 **화면 적용**을 누릅니다. 전체 음량, 배경음, 효과음은 슬라이더에서 즉시 바뀌며 설정은 Windows 빌드에서 다시 실행해도 유지됩니다.

환경 설정 상단의 **언어 / Language** 버튼을 누르면 **한국어**와 **English**가 즉시 전환됩니다. 선택한 언어는 다음 실행에도 유지됩니다.

첫 시작에는 별도의 연습 전장이 열립니다. 무료 이동·주사위 보정·공격·방어, 턴 종료, 뒷면 열람·양면 관통·페이지 뒤집기, 적의 범위 확인을 실습하면 **1페이지 시작**이 활성화됩니다. 완료 후 타이틀의 **튜토리얼**에서 다시 연습할 수 있습니다.

**기본 이동**은 무료로 최대 2칸, 주사위를 쓰면 기본 3칸 또는 강화 시 5칸 이동합니다. 각 아군은 턴마다 두 방식 중 하나를 골라 기본 이동을 한 번 사용합니다. 미사용 주사위 ±1 보정은 파티당 턴에 한 번 쓸 수 있습니다. 모든 눈금으로 카드 기본 효과를 쓸 수 있으며, ◆가 표시된 카드는 해당 눈금으로 강화됩니다. 시작 덱의 기본 카드는 낮은 눈금, 짝수, 높은 눈금, 홀수 조건을 순환합니다.

주인공을 포함해 아군이 모두 쓰러지면 패배합니다. 조작 중인 유닛이 쓰러지면 생존한 아군으로 전환되며, 전투불능 유닛은 다음 페이지에서 최대 체력의 50%로 복귀합니다. 탈출 목표에서는 주인공이 쓰러진 경우 생존 아군이 대신 탈출할 수 있습니다.

STAGE 01의 7×7 양면 전장에서는 주인공으로 후보 5개 중 3개를 고릅니다. 마지막 페이지의 양면의 관리자를 쓰러뜨리면 **철필 검객** 또는 **잉크 사수** 한 명을 영입합니다. STAGE 02의 7×7 양면 전장에서는 두 아군이 살아 있을 때 후보 7개 중 5개를 골라 공용으로 씁니다. 아군 패널이나 전장·미니맵에서 아군을 선택하면 장착 카드와 메인 전장 면이 갱신됩니다. 카드 보상과 장착 화면에서도 아군을 선택할 수 있습니다. STAGE 02의 양쪽 보스를 모두 처치하면 STAGE 03의 9×9 전장으로 넘어갑니다. 기록의 파괴자를 처치하고 장착을 확정하면 두 아군의 체력, 카드와 증강을 이어받아 STAGE 04에 진입합니다.

## STAGE 04 · 무너지는 공책

앞면과 뒷면은 각각 11×11입니다. 두 아군은 기본적으로 주사위 7개 중 5개를 골라 함께 씁니다. 화면 상단에서 위에 적힌 맵 효과가 먼저 처리됩니다. 두 효과가 겹치는 칸은 좌우 아이콘과 테두리로 표시됩니다.

| 페이지 | 적 | 맵 효과 순서 | 보상 |
|---|---:|---|---|
| 오염된 여백 | 9 | 잉크 침식 → 여백의 축복 | 카드 |
| 왜곡된 공간 | 10 | 종이 접힘 → 번지는 필압 | 증강 |
| 붕괴하는 기록 | 11 | 지우개 폭풍 → 찢어지는 페이지 | 카드와 증강 |
| 공책의 지배자 | 보스와 부하 6명 | 종이 접힘 → 찢어지는 페이지 | 최종 결과 |

보라색 범위는 보스의 공격 예고입니다. 검은 공격 명령, 페이지는 강제 접힘, 조준점은 살아있는 필압, 하트는 기록 흡수 대상을 나타냅니다. 표시된 부하를 처치하면 그 부하의 명령이 취소됩니다. 필압의 중심은 밀쳐도 바뀌지 않습니다. 예정 거점을 점유하면 보스 이동을 막을 수 있습니다. 부하가 남아 있어도 보스를 쓰러뜨리면 승리합니다.

**Unity에서 편집하기**

- `Assets/Yeobaek/Data/Stages/Stage 04`의 각 Page 에셋에서 전장, 양면 배치와 두 맵 효과를 설정합니다. 주기 0은 효과 에셋의 기본값을 사용합니다. 두 번째 효과 먼저 처리를 켜면 순서가 뒤바뀝니다.
- Page 04의 거점은 첫 항목이 시작 거점이며 다음 항목부터 순환합니다. 적 배치의 보스 시작 좌표도 첫 거점에 맞춥니다. 페이즈별 최대 HP와 이동 주기, 패턴 ID 순서는 Page 04에서 편집합니다. 패턴 ID와 피해·대상 수·흡수량은 같은 폴더의 Stage 04 에셋에서 설정합니다.
- `Data/Enemies`와 `Prefabs/Units`에서 신규 적을, `Prefabs/Board/MapEffectTile`에서 명령 아이콘과 색을 편집합니다. 씬의 MapEffect, TwinHealth, PressureCollapseStatus, SideObjectives에서 안내 위치와 크기를 조절합니다.

전투 중에는 **Esc** 또는 **메뉴**를 눌러 일시 정지하고, 설정을 열거나 타이틀로 돌아가거나 게임을 종료할 수 있습니다. 일반 원정에서는 확정한 행동을 자동 저장하고 타이틀의 **이어하기**에서 복원합니다. 승패가 확정된 원정은 저장을 종료합니다. 튜토리얼 및 개발자 테스트는 일반 원정 저장과 분리합니다.

저장은 `NotebookGame.Save.cs`에서 진행하며 `CampaignCommand.cs`에 기록한 행동과 원래 시드를 재현합니다. 적 턴이 시작될 때 확정한 턴 종료 명령도 저장하므로 연출 도중 나가면 이어하기 시 턴 전체가 처리됩니다. 저장 형식 또는 전투 동작이 호환되지 않게 바뀌는 경우 저장 버전을 갱신해야 하며, 콘텐츠 서명이 다른 기록은 불러오지 않습니다. Windows 저장소와 WebGL의 브라우저 저장소는 별도로 관리됩니다.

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
        │   ├── BoardPanel / AlliedUnits, TwinHealth, MainBoard, FirstBattleTutorial
        │   ├── Sidebar / MiniMapPanel, EnemyInfoPanel, AugmentPanel
        │   ├── BattleCommands / FrontTab, BackTab, ApplyAction, EndTurnButton
        │   ├── TutorialSpotlight
        │   └── ActionPanel / DiceContainer, CardContainer, TrayEffectTiles
        └── TitlePanel, SettingsPanel, CardRewardPanel, AugmentRewardPanel
            RecruitPanel, InventoryPanel, ResultPanel, PausePanel
```

웹의 상단 페이지 및 상태, 가운데 공책 전장, 오른쪽 미니맵·적·증강, 하단 카드와 주사위 배치를 사용합니다. 앞·뒷면 탭, 주사위 드래그, 대상 선택 후 실행, 모달 보상 및 장착 흐름을 옮겼습니다. Unity에서는 16:9 화면에서 하단 조작부가 계속 보이도록 적 목록을 내부 스크롤로 구성했습니다.

## 디자인과 연출 편집

타이틀과 환경 설정은 각각 `Prefabs/UI/FlipsideTitle`과 `Prefabs/UI/FlipsideSettings`에서 수정합니다. 튜토리얼 강조 색과 어둡기는 `BattlePanel → TutorialSpotlight`에서 조절합니다. 전투 중 안내 문구는 `BoardPanel → FirstBattleTutorial`의 Inspector에서, 배경음과 효과음은 `GameSystems → Audio`의 참조에서 바꿀 수 있습니다.

`Assets/Yeobaek/Data/Catalog.asset`의 **Dice Per Turn**과 **Tactics**에서 주사위 후보·확정 개수, 증강의 증가량, 무료 이동, 보정, 뒤집기 제한을 편집합니다. 전투 씬의 `BattlePanel → BattleCommands`에서 앞뒷면 탭, 이동·공격·전환 방식, 선택 취소, 행동 실행, 턴 종료 버튼을 편집합니다. 방식별 버튼은 같은 자리를 번갈아 사용합니다. 주사위·카드·턴 안내는 `ActionPanel`에서 편집합니다. [주사위 선택 및 피해 강화](DiceDraft.md) · [직전 카드·증강 개편표](CombatOverhaul.md)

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

[카드 30종과 증강 20종 목록](CardsAndAugments/README.md)에서 기본 효과, 주사위 강화 조건, 증강 발동 조건을 확인할 수 있습니다.

- `Assets/Yeobaek/Data/Cards`에서 카드 30종의 고정 기본 효과, 강화 조건과 강화 효과, 사거리, 사용 제한을 편집합니다.
- `Data/Augments`에서 증강 20종의 이름, 설명, 아이콘과 효과 수치를 수정합니다. 원본 효과 ID가 발동 규칙을 연결합니다.
- `Data/Enemies`와 `Data/Bosses`에서 적의 능력치, 공격 유형, 양면 이동·공격과 Prefab을 수정합니다. STAGE 02 몬스터의 개별 스프라이트는 `Art/Monsters`에 있습니다. STAGE 01 보스의 패턴은 `KeeperPatterns`에서 조정합니다.
- `Data/Stages/Stage 02.asset`에서 최대 아군 수, 영입 후보, 페이지 순서와 이중 필압 패턴의 피해·반경·중앙선을 조정합니다. 각 페이지 에셋에서 가로·세로 크기, 배치, 아군 시작 좌표와 보상 순서를 편집합니다.
- 페이지 Inspector의 **전투 목표**에서 섬멸, 생존 라운드 또는 주인공 탈출 칸을 설정합니다. 접힘 구역과 찢김 예정 구역은 페이지의 맵 효과 구역에서, 통과와 양면 공격 활성화는 `Data/MapEffects`에 있는 접힘·찢김 에셋에서 조정합니다.
- `Data/Allies`의 아군 에셋에서 체력, 역할, 시작 카드, 초상화와 유닛 Prefab을 수정합니다. 카드 수치와 발동 규칙은 기존 카드 에셋이 결정합니다.
- `Data/Catalog`에서 기본 굴림·선택 수, 생존 아군당 증가량, 전투불능 아군의 복귀 체력 비율을 조정합니다. 캠페인을 확장할 때는 **Chapters**에 공책 에셋을 추가합니다.

## 검증

**Window → FLIPSIDE → 개발자 도구**에서 Play Mode의 테스트 런을 조작할 수 있습니다. 스테이지·페이지·영입 아군·고정 시드를 골라 바로 시작하고, 공용 주사위 눈금 변경, 생존 아군 회복, 전투 승리 처리를 할 수 있습니다. 승리 처리 후에는 해당 페이지의 보상, 영입 또는 최종 결과가 열립니다. 개발자 도구는 Unity 에디터에 포함됩니다.

**Window → General → Test Runner**에서 Edit Mode와 Play Mode를 실행합니다. 기존 카드와 주사위 조합에 더해 두 영입 후보, 공용 자원 소모, 아군별 전환과 장착, 전투불능 및 복귀, 보스 공명 취소를 검증합니다. Play Mode에서는 실제 영입 버튼으로 두 번째 공책에 진입한 뒤 메인 전장과 미니맵의 7×7 격자 및 아군별 카드 전환을 확인합니다.

보스의 위험 칸은 턴 시작에 고정됩니다. 이중 필압은 두 보스가 살아 있을 때 공명 공격을 사용합니다. 같은 플레이어 턴에 양쪽 보스의 체력을 깎으면 그 턴의 공명 공격이 취소됩니다.

한글 UI는 Noto Sans KR의 굵기 400 인스턴스를 사용합니다. [SIL Open Font License 1.1](https://github.com/google/fonts/blob/main/ofl/notosanskr/OFL.txt)
