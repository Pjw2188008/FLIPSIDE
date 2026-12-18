using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Yeobaek.Tests
{
    // 실제 Unity 에셋이 의도한 전투 규칙으로 변환되는지 검증한다.
    public sealed class AuthoredAssetsTests
    {
        [Test]
        public void ThirdNotebookRegistersFourEncountersAndKeepsEarlierBoards()
        {
            const string folder = "Assets/Yeobaek/Data/Stages/Stage 03";
            var chapter = AssetDatabase.LoadAssetAtPath<CampaignStageAsset>(folder + "/Stage 03.asset");
            Assert.That(chapter, Is.Not.Null);
            var rules = chapter.ToRules();
            Assert.That(rules.maxAllies, Is.EqualTo(2));
            Assert.That(rules.pages.Select(p => p.mapEffect.kind), Is.EqualTo(new[] {
                MapEffectKind.Blessing, MapEffectKind.Ink, MapEffectKind.Pressure, MapEffectKind.Storm
            }));
            Assert.That(rules.pages.All(p => p.width == 9 && p.height == 9), Is.True);
            Assert.That(rules.pages.Select(p => p.foes.Length), Is.EqualTo(new[] { 8, 9, 10, 1 }));
            Assert.That(rules.patterns.Select(p => p.damage), Is.EqualTo(new[] { 6, 5, 4, 5, 7 }));
            Assert.That((rules.diceRollCount, rules.diceKeepCount), Is.EqualTo((7, 5)));
            Assert.That(rules.recruits, Is.Empty);
            const string effects = "Assets/Yeobaek/Data/MapEffects";
            var assets = AssetDatabase.FindAssets("t:MapEffectAsset", new[] { effects })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapEffectAsset>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(assets.Select(a => a.Rules.kind).Distinct().Count(), Is.EqualTo(6));
            Assert.That(assets.All(a => a.Icon != null && a.Activation != null), Is.True);
            var campaign = AuthoredBattle.Catalog().CreateRules();
            Assert.That(campaign.chapters[1].name, Is.EqualTo(rules.name));
            Assert.That(campaign.stages.Concat(campaign.chapters[0].pages)
                .All(p => p.width == 7 && p.height == 7 && p.goal == EncounterGoal.DefeatAll), Is.True);
            Assert.That(campaign.stages.All(page => page.mapEffect == null), Is.True);
            Assert.That(campaign.chapters[0].pages.Select(page => page.mapEffect?.kind),
                Is.EqualTo(new MapEffectKind?[] { null, MapEffectKind.Fold, MapEffectKind.Tear, null }));
        }

        [Test]
        public void InspectorTacticsSettingsReachNewBattles()
        {
            var catalog = Object.Instantiate(AuthoredBattle.Catalog());
            try
            {
                var inspector = new SerializedObject(catalog);
                inspector.FindProperty("dicePerTurn").intValue = 4;
                var settings = inspector.FindProperty("tactics");
                settings.FindPropertyRelative("freeMove").boolValue = false;
                settings.FindPropertyRelative("dieAdjustment").boolValue = false;
                inspector.ApplyModifiedPropertiesWithoutUndo();

                var battle = new Battle(catalog.CreateRules(), 42, () => 1);
                battle.StartStage();
                Assert.That(battle.RolledDice.Count, Is.EqualTo(5));
                Assert.That(battle.ConfirmDice(new[] { 0, 1, 2, 3 }), Is.True);
                Assert.That(battle.Dice.Length, Is.EqualTo(4));
                Assert.That(battle.AdjustmentsLeft, Is.Zero);
                Assert.That(battle.Describe("move", -1, freeMove: true).Reason, Is.Not.Empty);
                Assert.That(battle.Describe("guard", 0).Shield, Is.EqualTo(3));
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test]
        public void AuthoredCatalogContainsIndependentEditableAssetsAndRuntimeCopies()
        {
            var data = AuthoredBattle.Catalog().CreateRules();
            Assert.That(data.cards.Length, Is.EqualTo(30));
            Assert.That(data.augments.Length, Is.EqualTo(20));
            Assert.That(data.enemies.Length, Is.EqualTo(23));
            Assert.That(data.stages.Select(s => s.foes.Length), Is.EqualTo(new[] { 4, 5, 6, 1 }));
            foreach (var stage in data.stages)
            {
                Assert.That(stage.map.Any(x => x.at.side == 0), Is.True);
                Assert.That(stage.map.Any(x => x.at.side == 1), Is.True);
            }
            var catalog = AuthoredBattle.Catalog();
            var boss = catalog.Enemy("keeper");
            Assert.That(catalog.Card("attack").Artwork, Is.Not.Null);
            Assert.That(catalog.Augment("opening").Icon, Is.Not.Null);
            Assert.That(boss.UnitPrefab.GetComponentInChildren<Animator>(), Is.Not.Null);
            Assert.That(boss.UnitPrefab.GetComponentInChildren<Slider>(), Is.Not.Null);
            var card = catalog.Card("heavy");
            var scroll = new SerializedObject(card);
            var damage = scroll.FindProperty("rules.damage");
            int original = damage.intValue;
            var boost = scroll.FindProperty("rules.boostValue");
            int originalBoost = boost.intValue;
            try
            {
                damage.intValue = original + 5;
                boost.intValue = originalBoost + 2;
                scroll.ApplyModifiedPropertiesWithoutUndo();
                var copy = catalog.CreateRules();
                Assert.That(copy.Card("heavy").damage, Is.EqualTo(original + 5));
                copy.Card("heavy").damageBoost = DamageBoost.Fixed;
                var battle = new Battle(copy);
                Assert.That(battle.CardEffects(copy.Card("heavy"), 1).Damage, Is.EqualTo(original + 5));
                Assert.That(battle.CardEffects(copy.Card("heavy"), 6).Damage, Is.EqualTo(original + 5 + originalBoost + 2));
                copy.Card("heavy").damageBoost = DamageBoost.DieFace;
                Assert.That(battle.CardEffects(copy.Card("heavy"), 6).Damage, Is.EqualTo(original + 11));
                copy.Card("heavy").damage = 0;
                Assert.That(card.Rules.damage, Is.EqualTo(original + 5));
                data.Enemy("keeper").hp = 0;
                Assert.That(boss.Rules.hp, Is.EqualTo(72));
            }
            finally
            {
                scroll.Update();
                scroll.FindProperty("rules.damage").intValue = original;
                scroll.FindProperty("rules.boostValue").intValue = originalBoost;
                scroll.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.ClearDirty(card);
            }
        }

        [Test]
        public void SecondNotebookFitsSevenBySevenAndEachEnemyHasItsOwnArtwork()
        {
            var catalog = AuthoredBattle.Catalog();
            var rules = catalog.CreateRules();
            var pages = rules.chapters[0].pages;
            Assert.That(pages.Select(p => p.foes.Length), Is.EqualTo(new[] { 4, 5, 6, 2 }));
            foreach (var page in pages)
            {
                Assert.That((page.width, page.height), Is.EqualTo((7, 7)));
                var starts = new[] { page.start }.Concat(page.allyStarts).ToArray();
                var foes = page.foes.Select(f => f.at).ToArray();
                var placed = starts.Concat(foes).Concat(page.map.Select(tile => tile.at));
                Assert.That(placed.All(c => c.side >= 0 && c.side < 2 && c.x >= 0 && c.x < 7 && c.y >= 0 && c.y < 7), Is.True, page.name);
                Assert.That(starts.Concat(foes).Distinct().Count(), Is.EqualTo(starts.Length + foes.Length), page.name);
                Assert.That(page.map.Where(t => t.id is "wall" or "erasable" or "linked")
                    .Any(t => starts.Contains(t.at) || foes.Contains(t.at)), Is.False, page.name);
            }

            var sprites = rules.enemies.Select(enemy =>
            {
                var unit = catalog.Enemy(enemy.id).UnitPrefab;
                var artwork = (Image)new SerializedObject(unit).FindProperty("artwork").objectReferenceValue;
                Assert.That(artwork.sprite, Is.Not.Null, enemy.id);
                return artwork.sprite;
            }).ToArray();
            Assert.That(sprites.Distinct().Count(), Is.EqualTo(sprites.Length));
        }

        [Test]
        public void CardFacesReferenceEffectsAndReadableConditions()
        {
            var battle = new Battle(AuthoredBattle.Catalog().CreateRules());
            foreach (var augment in battle.Rules.augments)
                Assert.That(CombatText.AugmentTiles(augment, battle.Rules).Length, Is.InRange(1, 4), augment.id);

            foreach (string path in new[] { "Cards/ActionCard", "Cards/CardReward", "Cards/InventoryCard" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Yeobaek/Prefabs/{path}.prefab");
                var face = prefab.GetComponent<CardFaceView>();
                Assert.That(face, Is.Not.Null, path);
                var authored = new SerializedObject(face);
                var condition = (TMP_Text)authored.FindProperty("condition").objectReferenceValue;
                Assert.That(condition.fontSize, Is.GreaterThanOrEqualTo(19), path);
                Assert.That(authored.FindProperty("bonus").objectReferenceValue, Is.Not.Null, path);
                Assert.That(authored.FindProperty("surface").objectReferenceValue, Is.Not.Null, path);
                Assert.That(prefab.GetComponentsInChildren<Button>(true).Any(button => button.name == "CardInfo"), Is.False, path);
                var values = authored.FindProperty("stats");
                Assert.That(values.arraySize, Is.EqualTo(2), path);
                for (int i = 0; i < values.arraySize; i++)
                    Assert.That(values.GetArrayElementAtIndex(i).FindPropertyRelative("value").objectReferenceValue, Is.Not.Null, path);
            }
            var augmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Yeobaek/Prefabs/UI/AugmentReward.prefab");
            var augmentTiles = augmentPrefab.GetComponentInChildren<EffectTiles>(true);
            Assert.That(new SerializedObject(augmentTiles).FindProperty("values").arraySize, Is.EqualTo(4));
        }

        [Test]
        public void RecruitsShareHeroHealthBarColors()
        {
            Image Bar(string unit, string part) => AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Yeobaek/Prefabs/Units/{unit}.prefab").GetComponentsInChildren<Image>(true).Single(i => i.name == part);
            foreach (string part in new[] { "Fill", "Track" })
                foreach (string ally in new[] { "stylus", "shooter" })
                    Assert.That(Bar(ally, part).color, Is.EqualTo(Bar("Player", part).color), ally + " " + part);
        }

        [Test]
        public void CardEnhancementLabelsFitInBothLanguages()
        {
            var battle = new Battle(AuthoredBattle.Rules());
            battle.StartStage();
            string saved = PlayerPrefs.GetString(GameLanguage.PreferenceKey);
            var overflow = new System.Collections.Generic.List<string>();
            try
            {
                foreach (string language in new[] { "ko", "en" })
                {
                    PlayerPrefs.SetString(GameLanguage.PreferenceKey, language);
                    GameLanguage.Load();
                    foreach (string name in new[] { "ActionCard", "CardReward", "InventoryCard" })
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Yeobaek/Prefabs/Cards/{name}.prefab");
                        var instance = Object.Instantiate(prefab);
                        try
                        {
                            var face = instance.GetComponent<CardFaceView>();
                            var labels = instance.GetComponentsInChildren<TMP_Text>().Where(t =>
                                t.name == "EnhancementCondition" || t.name == "EnhancementEffect").ToArray();
                            Assert.That(labels.Length, Is.EqualTo(2));
                            foreach (var card in battle.Rules.cards)
                            {
                                face.Present(battle, card, null, null, "", false);
                                foreach (var label in labels)
                                {
                                    float width = label.GetPreferredValues(label.text).x;
                                    if (width > label.rectTransform.rect.width)
                                        overflow.Add($"{language} {name} {card.id} {label.text} {width} > {label.rectTransform.rect.width}");
                                }
                            }
                        }
                        finally { Object.DestroyImmediate(instance); }
                    }
                }
                Assert.That(overflow, Is.Empty, string.Join("\n", overflow));
            }
            finally
            {
                if (saved.Length == 0) PlayerPrefs.DeleteKey(GameLanguage.PreferenceKey);
                else PlayerPrefs.SetString(GameLanguage.PreferenceKey, saved);
                GameLanguage.Load();
            }
        }

        [Test]
        public void SelectionDescriptionsFitInKoreanAndEnglish()
        {
            var rules = AuthoredBattle.Catalog().CreateRules();
            string preference = PlayerPrefs.GetString(GameLanguage.PreferenceKey);
            try
            {
                foreach (string language in new[] { "ko", "en" })
                {
                    PlayerPrefs.SetString(GameLanguage.PreferenceKey, language);
                    GameLanguage.Load();
                    foreach (string path in new[] { "Cards/CardReward", "Cards/InventoryCard", "UI/AugmentReward" })
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Yeobaek/Prefabs/{path}.prefab");
                        var item = new SerializedObject(prefab.GetComponent<NotebookItem>());
                        var label = (TMP_Text)item.FindProperty("detail").objectReferenceValue;
                        bool isAugment = path == "UI/AugmentReward";
                        Assert.That(label.gameObject.activeSelf, Is.EqualTo(isAugment), path);
                        var text = path == "UI/AugmentReward"
                            ? rules.augments.Select(CombatText.AugmentDescription)
                            : rules.cards.Select(card => GameLanguage.Text(card.description));
                        foreach (string description in text)
                        {
                            Assert.That(description, Is.Not.Empty, path);
                            if (language == "en")
                                Assert.That(description.Any(c => c >= '\uAC00' && c <= '\uD7A3'), Is.False, description);
                            if (!isAugment) continue;
                            var rect = label.rectTransform.rect;
                            float height = label.GetPreferredValues(description, rect.width, float.PositiveInfinity).y;
                            Assert.That(height, Is.LessThanOrEqualTo(rect.height), description);
                        }
                    }
                }
            }
            finally
            {
                if (preference.Length == 0) PlayerPrefs.DeleteKey(GameLanguage.PreferenceKey);
                else PlayerPrefs.SetString(GameLanguage.PreferenceKey, preference);
                GameLanguage.Load();
            }
        }

        [Test]
        public void SceneContainsCanvasBoardsAndLinkedPrefabsInEditMode()
        {
            const string path = "Assets/Scenes/YeobaekTactics.unity";
            var already = SceneManager.GetSceneByPath(path);
            bool opened = !already.IsValid() || !already.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : already;
            try
            {
                var root = scene.GetRootGameObjects().Single(r => r.name == "Canvas");
                Assert.That(root.GetComponent<CanvasScaler>(), Is.Not.Null);
                Assert.That(root.GetComponentsInChildren<BoardCellView>(true).Length, Is.EqualTo(98));
                Assert.That(root.GetComponentsInChildren<NotebookDie>(true).Count(die => die.GetComponentInParent<DiceDraftToken>(true) == null), Is.EqualTo(3));
                var items = root.GetComponentsInChildren<NotebookItem>(true);
                Assert.That(items.Length, Is.EqualTo(6));
                foreach (var instance in items.Select(x => x.gameObject))
                    Assert.That(PrefabUtility.IsPartOfPrefabInstance(instance), Is.True);
                var draftPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Yeobaek/Prefabs/UI/DiceDraftPanel.prefab");
                Assert.That(draftPrefab.GetComponent<DiceDraftView>(), Is.Not.Null);
                Assert.That(draftPrefab.GetComponentsInChildren<DiceDraftToken>(true).Length, Is.EqualTo(6));
                Assert.That(draftPrefab.GetComponentsInChildren<NotebookDie>(true).Length, Is.EqualTo(6));
                var draft = root.GetComponentInChildren<DiceDraftView>(true);
                Assert.That(PrefabUtility.IsPartOfPrefabInstance(draft), Is.True);
                var sceneBoard = root.GetComponentsInChildren<BattleBoardView>(true).First();
                Assert.That(sceneBoard.GetComponentInChildren<GridLayoutGroup>(), Is.Not.Null);
                var view = root.GetComponent<NotebookView>();
                if (view == null) view = root.GetComponentInChildren<NotebookView>(true);
                Assert.That(view.Presentation, Is.Not.Null);
                Assert.That(view.Presentation.flecksPrefab, Is.Not.Null);
                Assert.That(view.Presentation.turnSeconds, Is.InRange(.35f, .5f));
                var paper = root.GetComponentInChildren<PaperTurnView>(true);
                Assert.That(paper.transform.parent.name, Is.EqualTo("MainBoard"));
                Assert.That(paper.transform.GetSiblingIndex(), Is.EqualTo(paper.transform.parent.childCount - 1));
                Assert.That(paper.raycastTarget, Is.False);
                Assert.That(root.GetComponentsInChildren<ScrollRect>(true).Length, Is.GreaterThanOrEqualTo(2));
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
