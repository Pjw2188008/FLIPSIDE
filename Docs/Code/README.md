# FLIPSIDE 코드 안내

[게임 소개](../../README.md) · [씬과 에셋 편집](../Unity.md) · [카드와 증강](../CardsAndAugments/README.md)

## 한 번의 공격이 처리되는 순서

1. **설정 읽기** — `GameCatalog.CreateRules()`가 원본 에셋을 복사하고 `NotebookGame`이 이번 판의 `Battle`을 만든다.
2. **선택** — `NotebookView.Connect()`에서 연결한 입력이 `SelectDie → SelectCard → ClickCell`로 들어온다. `Battle.Describe()`가 대상 후보와 피해 예상치를 돌려준다. 마우스를 올리는 것만으로는 주사위를 쓰지 않는다.
3. **확정** — 즉시 실행은 `FinishSelection()`에서, 버튼 확인은 클릭 이벤트에서 `ApplySelection()`으로 들어간다. 추가 주사위를 더 고를 수 있는 카드는 중간에도 확인할 수 있다.
4. **판정** — `Battle.Use()`가 현재 조건을 다시 검사하고 효과를 적용한다. 화면은 `BattleEvent`를 읽어 동작과 수치를 그린다.
5. **다음 입력** — `PlayerMotion()`이 끝나면 `Unlock()`이 입력을 복원한다. 턴을 끝내면 `EnemyMotion()`이 `Battle.EnemyTurn()`의 각 단계를 순서대로 재생한다.

## 수정할 곳 찾기

| 바꾸려는 내용 | 먼저 확인할 곳 | 확인 방법 |
| --- | --- | --- |
| 카드의 수치 또는 발동 방식 | `Data/Cards`의 에셋, `Core/Cards.cs` | CardEnhancementTests |
| 카드의 숫자 배치와 설명 | ActionCard 프리팹, CardFaceView, CombatText | 전투·장착·보상에서 같은 카드 비교 |
| 적의 공격 예고와 실제 피해 | EnemyAI의 범위 계산, Turn의 실행 순서 | BattleRulesTests, CampaignTests |
| 스테이지별 배치와 예외 | StageAsset, EncounterLayout, MapEffects | AuthoredAssetsTests, StageFourTests |
| 튜토리얼에서 강조할 버튼 | FirstBattleGuide의 허용 조건, NotebookView.RenderTutorial | TitleFlowTests에서 두 실행 방식 확인 |
| 설정이 재시작 후 유지되지 않는 문제 | GameSettings, GameLanguage와 PlayerPrefs 키 | 환경 설정을 바꾼 뒤 씬 다시 열기 |

경로는 [Assets/Yeobaek](../../Assets/Yeobaek) 기준이다. `Battle`은 여러 파일에 나눠 쓴 하나의 클래스다. `NotebookGame`과 `NotebookView`도 같은 방식으로 나눴다. 씬에 붙이는 컴포넌트와 직렬화 필드는 기존 이름의 파일에 남아 있다. `.Actions`나 `.Tray` 파일을 따로 붙일 필요가 없다.

## 전투 규칙 · `Core`

| 파일 | 담당 기능 |
| --- | --- |
| [Battle.cs](../../Assets/Yeobaek/Core/Battle.cs) | StartStage → BeginTurn으로 전장을 열고 ConfirmDice로 주사위를 확정한다. CheckResult가 패배·보상·영입 분기를 결정한다. |
| [Board.cs](../../Assets/Yeobaek/Core/Board.cs) | Free는 진입 가능 여부를, ClearRay는 두 칸 사이 장애물을 검사한다. Cross는 중심과 상하좌우를 열거한다. |
| [Cards.cs](../../Assets/Yeobaek/Core/Cards.cs) | Describe로 범위와 피해를 미리 계산한다. Use가 대상을 다시 확인한 뒤 이동·피해·보호막·주사위 변화를 처리한다. |
| [Commander.cs](../../Assets/Yeobaek/Core/Commander.cs) | ForecastCommand에서 대상과 위치를 정한다. 부하가 쓰러지면 CancelCommandTarget이 해당 명령을 취소한다. |
| [EncounterLayout.cs](../../Assets/Yeobaek/Core/EncounterLayout.cs) | VaryEncounter가 시작점과 목표를 보호하고 ReachableLayout으로 길이 끊기는 배치를 걸러낸다. 보스전은 원본 배치를 사용한다. |
| [EnemyAI.cs](../../Assets/Yeobaek/Core/EnemyAI.cs) | EnemyRanges는 위험 칸을, PreviewEnemyAction은 예고 정보를 제공한다. DecideAgainstParty가 아군별 행동 후보를 비교한다. |
| [MapEffects.cs](../../Assets/Yeobaek/Core/MapEffects.cs) | ForecastMapEffect가 다음 효과를 예고하고 ResolveMapRound가 레이어 순서대로 적용한다. 접힘·찢김이 이동과 공격에 미치는 영향도 여기서 계산한다. |
| [Rules.cs](../../Assets/Yeobaek/Core/Rules.cs) | Cell은 면과 좌표를, Rules는 콘텐츠와 전술 설정을 담는다. ActionPreview·Target·Hit는 행동 후보를, BattleEvent·TurnFrame은 처리 결과를 전달한다. |
| [SideObjectives.cs](../../Assets/Yeobaek/Core/SideObjectives.cs) | EncounterComplete가 섬멸·생존·탈출을 구분한다. ForecastSummons와 ResolveSummons가 소환 예고와 실제 배치를 나눠 처리한다. |
| [Turn.cs](../../Assets/Yeobaek/Core/Turn.cs) | EnemyTurn은 이동·공격·정산을 순서대로 반환한다. EndTurn은 연출 없이 같은 과정을 끝까지 실행한다. |

## 플레이 흐름과 설정 · `Runtime`

| 파일 | 담당 기능 |
| --- | --- |
| [CombatText.cs](../../Assets/Yeobaek/Runtime/CombatText.cs) | Condition과 BoostTrigger는 눈금 조건을, CardActionText와 AugmentDescription은 효과 설명을 만든다. |
| [FirstBattleGuide.cs](../../Assets/Yeobaek/Runtime/FirstBattleGuide.cs) | RequiredDie·AllowsCard·AllowsAction으로 조작을 제한한다. 실제 실행, 턴 종료, 뒷면 열람과 적 확인에 맞춰 단계를 바꾼다. |
| [GameAudio.cs](../../Assets/Yeobaek/Runtime/GameAudio.cs) | SetVolume으로 음량을 바꾸고 PlayBattle·PlayImpact가 전투 이벤트에 맞는 소리를 고른다. |
| [GameLanguage.cs](../../Assets/Yeobaek/Runtime/GameLanguage.cs) | Text·Format은 일반 문구를, RuleMessage는 좌표 같은 값이 섞인 전투 메시지를 변환한다. |
| [GameSettings.cs](../../Assets/Yeobaek/Runtime/GameSettings.cs) | AvailableSizes는 해상도 후보를 구한다. ApplyDisplay는 화면 변경을 적용하고 SetInstantActions는 확인 버튼 사용 여부를 저장한다. |
| [NotebookGame.Actions.cs](../../Assets/Yeobaek/Runtime/NotebookGame.Actions.cs) | SelectDie·SelectCard·ClickCell이 선택을 바꾼다. FinishSelection이 즉시 실행 여부를 판단하고 ApplySelection이 Battle.Use를 호출한다. |
| [NotebookGame.cs](../../Assets/Yeobaek/Runtime/NotebookGame.cs) | BeginRun으로 연습과 캠페인을 구분한다. 아군 선택, 적 정보 조회, 보상, 일시정지와 다음 페이지 진입을 연결한다. |
| [NotebookGame.Motion.cs](../../Assets/Yeobaek/Runtime/NotebookGame.Motion.cs) | PlayerMotion과 EnemyMotion이 결과를 순서대로 보여 준다. TurnPaper가 면 전환을 재생하고 Unlock이 조작을 복원한다. |

## Inspector 데이터 · `Runtime/Data`

| 파일 | 담당 기능 |
| --- | --- |
| [AllyAsset.cs](../../Assets/Yeobaek/Runtime/Data/AllyAsset.cs) | ToRules로 역할, 체력, 시작 카드 ID를 전투에 전달한다. |
| [AugmentAsset.cs](../../Assets/Yeobaek/Runtime/Data/AugmentAsset.cs) | 증강 효과와 수치는 Rules에서 읽고 UI는 같은 에셋에서 그림을 찾는다. |
| [BossAsset.cs](../../Assets/Yeobaek/Runtime/Data/BossAsset.cs) | Configure가 패턴 목록, 페이즈 전환 기준과 약점 값을 전투 규칙에 연결한다. |
| [CampaignStageAsset.cs](../../Assets/Yeobaek/Runtime/Data/CampaignStageAsset.cs) | ToRules가 페이지와 아군 에셋을 변환하고 스테이지별 주사위·보스 설정을 전달한다. |
| [CardAsset.cs](../../Assets/Yeobaek/Runtime/Data/CardAsset.cs) | 카드 ID, 수치, 강화 조건은 Rules에서 읽고 카드 화면은 Artwork를 사용한다. |
| [EnemyAsset.cs](../../Assets/Yeobaek/Runtime/Data/EnemyAsset.cs) | 전투는 EnemyType을 읽고 화면은 적 종류에 맞는 유닛을 생성한다. |
| [GameCatalog.cs](../../Assets/Yeobaek/Runtime/Data/GameCatalog.cs) | CreateRules가 전체 설정을 복사한다. MapEffect는 페이지 번호와 효과 순서로 표시용 에셋을 찾는다. |
| [MapEffectAsset.cs](../../Assets/Yeobaek/Runtime/Data/MapEffectAsset.cs) | Rules는 전투에 전달하고 Icon·Forecast·Activation은 타일과 연출에 사용한다. |
| [StageAsset.cs](../../Assets/Yeobaek/Runtime/Data/StageAsset.cs) | ToRules가 각 면의 적과 지형 좌표를 전투 좌표로 바꾸고 두 지도 효과의 순서를 반영한다. |
| [TerrainAsset.cs](../../Assets/Yeobaek/Runtime/Data/TerrainAsset.cs) | 지형 ID를 기준으로 전투 규칙과 전장 표시를 연결한다. |

## 화면과 연출 · `Runtime/UI`

| 파일 | 담당 기능 |
| --- | --- |
| [BattleBoardView.cs](../../Assets/Yeobaek/Runtime/UI/BattleBoardView.cs) | Render는 메인 전장과 미니맵에 공통으로 쓰인다. CellRect는 안내 대상 위치를 제공하고 AnimateMove는 경로를 따라 그림을 옮긴다. |
| [BattleEffectView.cs](../../Assets/Yeobaek/Runtime/UI/BattleEffectView.cs) | Present가 시작 위치와 글자 크기를 지정하고 Animate가 경과 시간에 맞춰 수치를 띄우고 흐리게 만든다. |
| [BattlePresentation.cs](../../Assets/Yeobaek/Runtime/UI/BattlePresentation.cs) | 전환 시간, 곡률, 타격 타이밍, 잉크 색상과 흔들림 등 연출 값을 제공한다. |
| [BoardCellView.cs](../../Assets/Yeobaek/Runtime/UI/BoardCellView.cs) | Bind로 좌표를 연결한다. Mark·MarkMap·Preview가 범위, 지도 효과, 대상 예고를 그린다. |
| [CardFaceView.cs](../../Assets/Yeobaek/Runtime/UI/CardFaceView.cs) | Present는 카드의 기본 효과와 강화 정보를 배치하고 Brief는 마우스를 올렸을 때의 짧은 설명을 만든다. |
| [DiceDraftToken.cs](../../Assets/Yeobaek/Runtime/UI/DiceDraftToken.cs) | Bind는 눈금과 선택 가능 상태를 표시한다. Settle은 확정할 때 남기지 않은 주사위를 흐리게 만든다. |
| [DiceDraftView.cs](../../Assets/Yeobaek/Runtime/UI/DiceDraftView.cs) | Render가 후보를 다시 바인딩하고 PracticeTarget이 튜토리얼에서 다음에 누를 주사위나 버튼을 반환한다. |
| [EffectTiles.cs](../../Assets/Yeobaek/Runtime/UI/EffectTiles.cs) | Bind가 전달된 문구 수에 맞춰 남는 칸을 숨긴다. |
| [FirstBattleGuideView.cs](../../Assets/Yeobaek/Runtime/UI/FirstBattleGuideView.cs) | Show가 현재 연습 단계와 즉시 실행 설정을 반영하고 강조할 대상을 TutorialSpotlight에 넘긴다. |
| [MapEffectHeader.cs](../../Assets/Yeobaek/Runtime/UI/MapEffectHeader.cs) | Present가 현재 상태를 읽고 Compact와 Detail이 요약과 상세 설명을 구성한다. |
| [MapTileView.cs](../../Assets/Yeobaek/Runtime/UI/MapTileView.cs) | Present가 예고·활성 상태와 효과 순서에 따라 아이콘과 색을 바꾼다. |
| [NotebookDialog.cs](../../Assets/Yeobaek/Runtime/UI/NotebookDialog.cs) | 제목, 설명, 통계, 선택지 컨테이너와 기본·보조 버튼 참조를 NotebookView에 제공한다. |
| [NotebookDie.cs](../../Assets/Yeobaek/Runtime/UI/NotebookDie.cs) | Bind가 점 배열과 클릭 가능 여부를 바꾼다. Roll은 굴림 연출을 재생한다. |
| [NotebookItem.cs](../../Assets/Yeobaek/Runtime/UI/NotebookItem.cs) | Bind와 ShowState로 항목을 재사용하고 클릭, 포인터 진입, 포커스, 주사위 드롭을 전달한다. |
| [NotebookSettingsView.cs](../../Assets/Yeobaek/Runtime/UI/NotebookSettingsView.cs) | Show가 현재 설정을 읽고 화면 모드, 해상도, 언어, 음량, 행동 실행 방식의 입력을 연결한다. |
| [NotebookView.cs](../../Assets/Yeobaek/Runtime/UI/NotebookView.cs) | Connect가 이벤트를 연결한다. Render는 메인 전장과 미니맵을 그린 뒤 RenderTutorial로 클릭할 대상을 강조한다. |
| [NotebookView.Effects.cs](../../Assets/Yeobaek/Runtime/UI/NotebookView.Effects.cs) | StartAnimation에서 효과를 준비하고 AttackEffects가 공격 궤적을 그린다. Animate가 진행도를 적용하고 ClearEffects가 정리한다. |
| [NotebookView.Tray.cs](../../Assets/Yeobaek/Runtime/UI/NotebookView.Tray.cs) | RenderTray가 주사위, 장착 카드, 실행 버튼을 순서대로 갱신한다. BindCard는 보상과 장착 화면에서도 사용한다. |
| [PaperFlecks.cs](../../Assets/Yeobaek/Runtime/UI/PaperFlecks.cs) | Present와 Show가 효과의 종류와 진행도를 설정한다. OnPopulateMesh가 선과 파편의 꼭짓점을 만든다. |
| [PaperTurnView.cs](../../Assets/Yeobaek/Runtime/UI/PaperTurnView.cs) | Capture가 화면을 보관하고 ShowProgress와 OnPopulateMesh가 굴곡·그림자를 갱신한다. Finish로 전환을 끝낸다. |
| [PauseMenuView.cs](../../Assets/Yeobaek/Runtime/UI/PauseMenuView.cs) | Connect가 계속하기, 설정, 타이틀 복귀와 종료를 연결한다. Render가 나가기 확인 단계를 표시한다. |
| [RangeView.cs](../../Assets/Yeobaek/Runtime/UI/RangeView.cs) | Present는 개수가 양수일 때만 주 전장에 숫자를 표시한다. Marker는 표시 종류를 구분한다. |
| [TerrainView.cs](../../Assets/Yeobaek/Runtime/UI/TerrainView.cs) | Present가 지형 기호를 넣고 미니맵에서는 글자를 숨긴다. |
| [TutorialSpotlight.cs](../../Assets/Yeobaek/Runtime/UI/TutorialSpotlight.cs) | Focus로 대상을 바꾸고 LateUpdate에서 화면 좌표를 다시 계산한다. OnPopulateMesh는 두 영역을 비워 두고 강조 테두리를 그린다. |
| [UnitView.cs](../../Assets/Yeobaek/Runtime/UI/UnitView.cs) | Present가 유닛 정보를 표시한다. DrawInk는 등장과 처치 연출을, ShowOrder는 보스 명령 표시를 담당한다. |

## Unity 에디터 도구 · `Editor`

| 파일 | 담당 기능 |
| --- | --- |
| [ContentInspectors.cs](../../Assets/Yeobaek/Editor/ContentInspectors.cs) | ContentFields의 공통 입력란을 CardInspector·AugmentInspector·EnemyInspector가 재사용한다. |
| [DeveloperToolsWindow.cs](../../Assets/Yeobaek/Editor/DeveloperToolsWindow.cs) | 스테이지·페이지·영입 후보·시드를 선택해 시작하고 주사위 고정, 회복, 승리 처리를 요청한다. |
| [StageInspector.cs](../../Assets/Yeobaek/Editor/StageInspector.cs) | DrawFace가 각 면의 배치를 그리고 DrawSelection이 선택한 칸의 편집 항목을 표시한다. |

## Edit Mode 테스트 · `Tests/EditMode`

| 파일 | 담당 기능 |
| --- | --- |
| [AuthoredAssetsTests.cs](../../Assets/Yeobaek/Tests/EditMode/AuthoredAssetsTests.cs) | 카탈로그 연결, 원본과 복사본의 독립성, 스테이지별 배치와 전술 설정을 검사한다. |
| [BattleRulesTests.cs](../../Assets/Yeobaek/Tests/EditMode/BattleRulesTests.cs) | 피해 계산, 양면 효과, 이동, 방어, 아군 전환과 턴 정산 결과를 비교한다. |
| [CardEnhancementTests.cs](../../Assets/Yeobaek/Tests/EditMode/CardEnhancementTests.cs) | 재굴림 선택 대기, 추가 대상, 무료 전환과 주사위 보정 예외도 검사한다. |
| [DiceDraftTests.cs](../../Assets/Yeobaek/Tests/EditMode/DiceDraftTests.cs) | 같은 눈금의 다른 슬롯, 중복 선택, 미사용 주사위 폐기와 기본 카드 강화 조건 순환을 확인한다. |
| [StageFourTests.cs](../../Assets/Yeobaek/Tests/EditMode/StageFourTests.cs) | 레이어별 발동 순서, 거점, 명령 취소와 최종 승리 조건을 확인한다. |
| [WebParityTests.cs](../../Assets/Yeobaek/Tests/EditMode/WebParityTests.cs) | 파일 안의 CampaignTests가 스테이지 전환, 양면 패턴과 행동 봉인을 검사한다. 브라우저 실행 검사는 포함하지 않는다. |

## Play Mode 테스트 · `Tests/PlayMode`

| 파일 | 담당 기능 |
| --- | --- |
| [NotebookPlayTests.cs](../../Assets/Yeobaek/Tests/PlayMode/NotebookPlayTests.cs) | 면 열람, 입력 잠금, 재생 속도에 따른 결과, 실제 버튼 조작을 확인한다. |
| [TitleFlowTests.cs](../../Assets/Yeobaek/Tests/PlayMode/TitleFlowTests.cs) | 설정 저장, 언어 전환, 두 행동 실행 방식, 안내 위치와 클릭 가능 여부, 일시정지를 검사한다. |
