using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Yeobaek.Tests
{
    internal static class AuthoredBattle
    {
        public static GameCatalog Catalog()
            => AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/Yeobaek/Data/Catalog.asset");

        public static Rules Rules() => Catalog().CreateRules();
    }

    public sealed class CampaignTests
    {
        [Serializable] private class Run { public uint seed; public int hp; public Command[] actions; }
        [Serializable] private class Command { public string id, value; public int die, option; public bool pierce, free; }

        [Test]
        public void AuthoredCampaignClearsEveryPageAndTheBossWithRotatingConditions()
        {
            var fixture = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Yeobaek/Tests/EditMode/TacticalStarterReplay.json");
            var run = JsonUtility.FromJson<Run>(fixture.text);
            var battle = new Battle(AuthoredBattle.Rules(), run.seed);
            battle.StartStage();
            var visited = new List<int> { battle.StageIndex };
            foreach (var command in run.actions)
            {
                bool succeeded = command.id switch
                {
                    "draft" => battle.ConfirmDice(command.value.Split(',').Select(int.Parse)),
                    "next" => battle.NextStage(),
                    "turn" => battle.EndTurn(),
                    "reward" => battle.ChooseReward(command.value),
                    "adjust" => battle.AdjustDie(command.die, command.option),
                    "chooseRoll" => battle.ChooseReroll(command.option),
                    _ => battle.Use(command.id, command.die, command.option, command.pierce, command.free)
                };
                Assert.That(succeeded, Is.True, $"PAGE {battle.StageIndex + 1}, turn {battle.Turn}: {command.id}");
                if (command.id == "next") visited.Add(battle.StageIndex);
            }
            Assert.That(visited, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(battle.Phase, Is.EqualTo(Phase.Won));
            Assert.That(battle.Player.Hp, Is.EqualTo(run.hp));
        }
    }
}
