using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Yeobaek.Tests
{
    public sealed class AuthoredAssetsTests
    {
        [Test]
        public void InspectorTacticsSettingsReachNewBattles()
        {
            var catalog = Object.Instantiate(WebParityTests.Catalog());
            try
            {
                var inspector = new SerializedObject(catalog);
                inspector.FindProperty("dicePerTurn").intValue = 4;
                var settings = inspector.FindProperty("tactics");
                settings.FindPropertyRelative("freeMove").boolValue = false;
                settings.FindPropertyRelative("dieAdjustment").boolValue = false;
                settings.FindPropertyRelative("guardByDie").GetArrayElementAtIndex(0).intValue = 8;
                settings.FindPropertyRelative("flipMinimumDie").intValue = 4;
                inspector.ApplyModifiedPropertiesWithoutUndo();

                var battle = new Battle(catalog.CreateRules(), 42, () => 1);
                battle.StartStage();
                Assert.That(battle.Dice.Length, Is.EqualTo(4));
                Assert.That(battle.AdjustmentsLeft, Is.Zero);
                Assert.That(battle.Describe("move", -1, freeMove: true).Reason, Is.Not.Empty);
                Assert.That(battle.Describe("guard", 0).Shield, Is.EqualTo(8));
                Assert.That(battle.ConditionName(battle.Rules.Card("flip")), Is.EqualTo("4 이상"));
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test]
        public void AuthoredCatalogContainsIndependentEditableAssetsAndRuntimeCopies()
        {
            var data = WebParityTests.Catalog().CreateRules();
            Assert.That(data.cards.Length, Is.EqualTo(30));
            Assert.That(data.augments.Length, Is.EqualTo(20));
            Assert.That(data.enemies.Length, Is.EqualTo(9));
            Assert.That(data.stages.Select(s => s.foes.Length), Is.EqualTo(new[] { 4, 5, 6, 1 }));
            foreach (var stage in data.stages)
            {
                Assert.That(stage.map.Any(x => x.at.side == 0), Is.True);
                Assert.That(stage.map.Any(x => x.at.side == 1), Is.True);
            }
            var catalog = WebParityTests.Catalog();
            var boss = catalog.Enemy("keeper");
            Assert.That(catalog.Card("attack").Artwork, Is.Not.Null);
            Assert.That(catalog.Augment("opening").Icon, Is.Not.Null);
            Assert.That(boss.UnitPrefab.GetComponentInChildren<Animator>(), Is.Not.Null);
            Assert.That(boss.UnitPrefab.GetComponentInChildren<Slider>(), Is.Not.Null);
            var card = catalog.Card("heavy");
            var scroll = new SerializedObject(card);
            var damage = scroll.FindProperty("rules.damage");
            int original = damage.intValue;
            try
            {
                damage.intValue = original + 5;
                scroll.ApplyModifiedPropertiesWithoutUndo();
                var copy = catalog.CreateRules();
                Assert.That(copy.Card("heavy").damage, Is.EqualTo(original + 5));
                copy.Card("heavy").damage = 0;
                Assert.That(card.Rules.damage, Is.EqualTo(original + 5));
                data.Enemy("keeper").hp = 0;
                Assert.That(boss.Rules.hp, Is.EqualTo(72));
            }
            finally
            {
                scroll.Update();
                scroll.FindProperty("rules.damage").intValue = original;
                scroll.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.ClearDirty(card);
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
                Assert.That(root.GetComponentsInChildren<NotebookDie>(true).Length, Is.EqualTo(3));
                var items = root.GetComponentsInChildren<NotebookItem>(true);
                Assert.That(items.Length, Is.EqualTo(6));
                foreach (var instance in items.Select(x => x.gameObject))
                    Assert.That(PrefabUtility.IsPartOfPrefabInstance(instance), Is.True);
                var sceneBoard = root.GetComponentsInChildren<BattleBoardView>(true).First();
                Assert.That(sceneBoard.GetComponentInChildren<GridLayoutGroup>(), Is.Not.Null);
                Assert.That(root.GetComponentsInChildren<ScrollRect>(true).Length, Is.GreaterThanOrEqualTo(2));
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
