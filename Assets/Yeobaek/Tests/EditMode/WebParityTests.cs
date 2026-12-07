using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Yeobaek.Tests
{
    public class WebParityTests
    {
        private const string Path = "Assets/Yeobaek/Tests/EditMode/";

        [Serializable] private class Actions
        {
            public uint seed;
            public int stage;
            public string[] loadout;
            public Command[] actions;
            public Snapshot[] snapshots;
            public string final;
            public string[] augments;
        }

        [Serializable] private class TacticalRun { public uint seed; public int hp; public Command[] actions; }
        [Serializable] private class Suite { public Actions[] cases; }
        [Serializable] private class Command { public string id, value, frames; public int die, option; public bool pierce, free; }
        [Serializable] private class Snapshot { public int after; public string state; }

        internal static GameCatalog Catalog()
            => AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/Yeobaek/Data/Catalog.asset");

        internal static Rules Rules() => Catalog().CreateRules();

        internal static Rules LegacyRules()
        {
            var data = Rules();
            data.tactics.freeMove = data.tactics.dieAdjustment = false;
            data.tactics.useAttackTable = data.tactics.useGuardTable = false;
            data.tactics.flipMinimumDie = 3;
            return data;
        }

        private static T Read<T>(string name)
            => JsonUtility.FromJson<T>(AssetDatabase.LoadAssetAtPath<TextAsset>(Path + name + ".json").text);

        private static string State(Battle s)
        {
            var p = s.Player;
            var t = s.Stats;
            string enemies = string.Join(",", s.Enemies.Select(e => $"{e.Type.id}@{e.At.Key}@{e.Hp}@{e.Shield}"));
            string stats = string.Join(",", t.Turns, t.Kills, t.Dice, t.Flips, t.Dealt, t.Taken, t.Shield);
            return $"{s.Phase.ToString().ToLowerInvariant()}|{s.Turn}|{p.At.Key}|{p.Hp}|{p.Shield}|{string.Join(",", s.Dice)}|{enemies}|{stats}";
        }

        private static string Trace(IEnumerable<TurnFrame> frames)
            => string.Join("|", frames.Select(f =>
                $"{f.Kind}@{(f.Enemy?.Id ?? -1)}@{f.From?.Key}@{f.At?.Key}@{string.Join(",", (f.Tiles ?? Array.Empty<Cell>()).Select(q => q.Key))}"));

        [Test]
        public void WebAndUnityAgreeOnSeededActionsAndEnemyFramesAcrossAllPages()
        {
            foreach (var run in Read<Suite>("WebParity").cases)
            {
                var battle = new Battle(LegacyRules(), run.seed);
                battle.StartStage(run.stage);
                battle.Loadout.Clear();
                battle.Loadout.AddRange(run.loadout);
                battle.Collection.Clear();
                battle.Collection.AddRange(run.loadout);
                var snapshots = run.snapshots.ToDictionary(s => s.after);
                for (int i = 0; i < run.actions.Length; i++)
                {
                    var cmd = run.actions[i];
                    string context = $"stage {run.stage + 1} seed {run.seed}, command {i}: {cmd.id}";
                    if (cmd.id == "turn") Assert.That(Trace(battle.EnemyTurn()), Is.EqualTo(cmd.frames), context);
                    else Assert.That(battle.Use(cmd.id, cmd.die, cmd.option, cmd.pierce), Is.True, context);
                    if (snapshots.TryGetValue(i + 1, out var snapshot))
                        Assert.That(State(battle), Is.EqualTo(snapshot.state), context);
                }
            }
        }

        [Test]
        public void TacticalRulesClearAllFourAuthoredPagesWithSeed42()
        {
            var run = Read<TacticalRun>("TacticalStarterReplay");
            var battle = new Battle(Rules(), run.seed);
            battle.StartStage();
            var visited = new List<int> { battle.StageIndex };
            foreach (var cmd in run.actions)
            {
                bool success = cmd.id switch
                {
                    "turn" => battle.EndTurn(),
                    "next" => battle.NextStage(),
                    "adjust" => battle.AdjustDie(cmd.die, cmd.option),
                    "reward" => battle.ChooseReward(cmd.value),
                    _ => battle.Use(cmd.id, cmd.die, cmd.option, cmd.pierce, cmd.free)
                };
                Assert.That(success, Is.True, $"PAGE {battle.StageIndex + 1} turn {battle.Turn}: {cmd.id}");
                if (cmd.id == "next") visited.Add(battle.StageIndex);
            }
            Assert.That(visited, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(battle.Phase, Is.EqualTo(Phase.Won));
            Assert.That(battle.Player.Hp, Is.EqualTo(run.hp));
            Assert.That(battle.Stats.Flips, Is.GreaterThan(0));
            Assert.That(battle.Stats.Cards["move"], Is.GreaterThan(0));
        }

        [Test]
        public void StarterLoadoutClearsAllFourStagesWithWebSeed42()
        {
            var run = Read<Actions>("StarterReplay");
            var data = LegacyRules();
            var battle = new Battle(data, run.seed);
            battle.StartStage();
            var visited = new List<int> { 0 };
            foreach (var cmd in run.actions)
            {
                if (cmd.id == "next")
                {
                    Assert.That(battle.Loadout, Is.EqualTo(data.starter));
                    Assert.That(battle.NextStage(), Is.True);
                    visited.Add(battle.StageIndex);
                }
                else
                {
                    bool success = cmd.id switch
                    {
                        "turn" => battle.EndTurn(),
                        "tear" => battle.Tear(),
                        "reward" => battle.ChooseReward(cmd.value),
                        "unequip" => battle.ToggleCard(cmd.value),
                        _ => battle.Use(cmd.id, cmd.die, cmd.option, cmd.pierce)
                    };
                    Assert.That(success, Is.True, $"{battle.StageIndex + 1}:{battle.Turn} {cmd.id}");
                }
            }
            Assert.That(visited, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(battle.Phase, Is.EqualTo(Phase.Won));
            Assert.That(battle.Loadout, Is.EqualTo(data.starter));
            Assert.That(battle.Augments, Is.EqualTo(run.augments));
            Assert.That(State(battle), Is.EqualTo(run.final));
        }
    }
}
