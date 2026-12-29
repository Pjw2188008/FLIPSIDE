using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Yeobaek.Tests
{
    // 독립적인 전투 상황에서 카드·적·아군의 규칙을 검증한다.
    public class BattleRulesTests
    {
        private static Cell At(int side, int x, int y) => new Cell(side, x, y);

        private Battle Fixture(string card = null, int die = 6)
        {
            var s = new Battle(AuthoredBattle.Rules(), 42);
            s.StartStage();
            s.Map.Clear();
            s.Enemies.RemoveRange(2, s.Enemies.Count - 2);
            s.Player.At = At(0, 2, 3);
            s.Enemies[0].At = At(0, 3, 3);
            s.Enemies[1].At = At(1, 5, 5);
            foreach (var e in s.Enemies) e.Hp = e.Max = 24;
            s.InjectDice(die, 1, 6);
            if (card != null && !s.Loadout.Contains(card)) s.Loadout.Add(card);
            return s;
        }

        private static void KeepFirst(Battle battle)
            => Assert.That(battle.ConfirmDice(Enumerable.Range(0, battle.DiceToKeep)), Is.True);

        [Test]
        public void LowFacePrecisionHitsThroughShieldWithoutRemovingIt()
        {
            var battle = Fixture("poke", 2);
            var enemy = battle.Enemies[0];
            enemy.Shield = 4;
            var hit = battle.Describe("poke", 0).Options.Single().Hits.Single();
            Assert.That((hit.ShieldBypass, hit.Lost, hit.Absorbed), Is.EqualTo((2, 0, 2)));
            enemy.Shield = 3;
            Assert.That(battle.Use("poke", 0), Is.True);
            Assert.That((enemy.Hp, enemy.Shield), Is.EqualTo((23, 2)));
        }

        [Test]
        public void SlashEchoUsesMatchingTilesOncePerAttack()
        {
            var battle = Fixture("slash", 6);
            var direct = battle.Enemies[0];
            var echo = battle.Enemies[1];
            echo.At = direct.At.Reverse;
            var action = battle.Describe("slash", 0);
            int choice = action.Match(direct.At);
            Assert.That(action.Options[choice].EchoHits.Single().At, Is.EqualTo(echo.At));
            Assert.That(battle.Use("slash", 0, choice), Is.True);
            Assert.That((direct.Hp, echo.Hp), Is.EqualTo((19, 22)));
            Assert.That(battle.Events.Count(e => e.Kind == "echo"), Is.EqualTo(1));
        }

        [Test]
        public void CrossAugmentEchoAndMovingAllyAssistUseActualOppositeTiles()
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, () => 2);
            Assert.That(battle.StartDeveloperPage(1, 0, "shooter"), Is.True);
            battle.Map.Clear();
            battle.Enemies.Clear();
            battle.Hero.At = At(0, 2, 3);
            var front = battle.Spawn("slime", At(0, 4, 3), 0);
            var back = battle.Spawn("slime", front.At.Reverse, 1);
            battle.Enemies.AddRange(new[] { front, back });
            battle.Party[1].At = At(1, 3, 3);
            battle.SetAugment("momentum", true);
            battle.SetAugment("deep", true);
            battle.InjectDice(2, 2, 2, 2, 2);
            int move = battle.Describe("move", -1, freeMove: true).Match(At(0, 3, 3));
            Assert.That(battle.Use("move", -1, move, freeMove: true), Is.True);
            var attack = battle.Describe("attack", 0);
            Assert.That(attack.Options.Single().Hits.Single().Bonuses, Does.Contain(("momentum", 3)));
            var cross = battle.Describe("attack", 0, pierce: true);
            var target = cross.Options.Single();
            Assert.That(target.EchoHits.Single().Enemy, Is.SameAs(front));
            Assert.That(battle.Use("attack", 0, pierce: true), Is.True);
            Assert.That(front.Hp, Is.EqualTo(front.Max - 1));
        }

        [Test]
        public void AuthoredFoldAllowsFreeCrossingAndWardenCanProtectOtherEnemies()
        {
            var battle = new Battle(AuthoredBattle.Rules(), 42, () => 2);
            battle.StartStage(5);
            KeepFirst(battle);
            battle.Hero.At = At(0, 2, 6);
            Assert.That(battle.AtFoldPassage, Is.True);
            var dice = battle.Dice.ToArray();
            Assert.That(battle.Tear(), Is.True);
            Assert.That(battle.Hero.At, Is.EqualTo(At(1, 2, 6)));
            Assert.That(battle.Dice, Is.EqualTo(dice));

            battle.StartStage(8);
            KeepFirst(battle);
            battle.Map.Clear();
            battle.Enemies.Clear();
            battle.Hero.At = At(0, 7, 7);
            var warden = battle.Spawn("marginWarden", At(0, 2, 2), 0);
            var recipient = battle.Spawn("slime", At(0, 3, 2), 1);
            battle.Enemies.AddRange(new[] { warden, recipient });
            Assert.That(battle.PreviewEnemyAction(warden)?.ProtectsAlly, Is.True);
            using var sequence = battle.EnemyTurn().GetEnumerator();
            Assert.That(sequence.MoveNext(), Is.True);
            Assert.That(sequence.Current.At, Is.EqualTo(recipient.At));
            Assert.That(recipient.Shield, Is.EqualTo(2));
        }

        [Test]
        public void SurvivalAndEscapeUseTheirOwnWinConditions()
        {
            var survival = Fixture();
            survival.Stage.goal = EncounterGoal.Survive;
            survival.Stage.survivalRounds = 2;
            survival.Enemies.Clear();
            Assert.That(survival.EndTurn(), Is.True);
            Assert.That(survival.Phase, Is.EqualTo(Phase.Battle));
            KeepFirst(survival);
            Assert.That(survival.EndTurn(), Is.True);
            Assert.That(survival.Phase, Is.Not.EqualTo(Phase.Battle));

            var escape = Fixture();
            escape.Stage.goal = EncounterGoal.Escape;
            escape.Stage.escape = escape.Hero.At.Reverse;
            escape.Map[escape.Hero.At] = "tear";
            Assert.That(escape.Tear(), Is.True);
            Assert.That(escape.Hero.At, Is.EqualTo(escape.Stage.escape));
            Assert.That(escape.Alive, Is.Not.Empty);
            Assert.That(escape.Phase, Is.Not.EqualTo(Phase.Battle));
        }

        [Test]
        public void RemovedTileLetsNearbyAttacksReachTheOtherPage()
        {
            var torn = At(0, 3, 4);
            var battle = Environment(new MapEffectRules
            {
                kind = MapEffectKind.Tear, interval = 1, tearAttackReach = 1,
                zones = new[] { new MapZone { cells = new[] { torn } } }
            }, At(1, 5, 4));
            var enemy = battle.Enemies.Single();
            battle.InjectDice(2, 2, 2);
            Assert.That(battle.Describe("attack", 0).Match(enemy.At), Is.EqualTo(-1));
            Assert.That(battle.EndTurn(), Is.True);
            battle.Hero.At = At(0, 4, 4);
            enemy.At = At(1, 5, 4);
            KeepFirst(battle);
            Assert.That(battle.Blocked(torn), Is.True);
            Assert.That(battle.Describe("attack", 0).Match(enemy.At), Is.GreaterThanOrEqualTo(0));
        }

        private static Battle Environment(MapEffectRules effect, params Cell[] foes)
        {
            var rules = AuthoredBattle.Rules();
            var stage = rules.stages[0];
            stage.width = stage.height = 9;
            stage.start = At(0, 4, 4);
            stage.map = Array.Empty<Tile>();
            stage.foes = foes.Select(at => new Placement { kind = "slime", at = at }).ToArray();
            stage.mapEffect = effect;
            var battle = new Battle(rules, 42);
            battle.StartStage();
            battle.InjectDice(1, 1, 1);
            return battle;
        }

        [Test]
        public void InkDamagesExistingTilesBeforeSpreadingAndBlessingCarriesIntoNextTurn()
        {
            var start = At(0, 4, 4);
            var next = start.Offset(1, 0);
            var enemy = At(1, 8, 8);
            var initial = new MapZone { cells = new[] { start } };
            var following = new MapZone { cells = new[] { next } };
            var ink = Environment(new MapEffectRules {
                kind = MapEffectKind.Ink, interval = 1, damage = 2, maxPerFace = 2, zones = new[] { initial, following }
            }, enemy);
            ink.Player.Shield = 1;
            Assert.That(ink.MapMarks, Does.Contain((next, MapMark.Forecast)));
            Assert.That(ink.EndTurn(), Is.True);
            Assert.That(ink.Player.Hp, Is.EqualTo(ink.Player.Max - 1));
            Assert.That(ink.MapMarks, Does.Contain((next, MapMark.Active)));

            var blessing = Environment(new MapEffectRules {
                kind = MapEffectKind.Blessing, interval = 1, shield = 3, zones = new[] { initial, following }
            }, enemy);
            blessing.Player.Shield = 7;
            Assert.That(blessing.EndTurn(), Is.True);
            Assert.That(blessing.Player.Shield, Is.EqualTo(3));
            Assert.That(blessing.MapMarks, Does.Contain((next, MapMark.Active)));
            Assert.That(blessing.MapMarks.Contains((start, MapMark.Active)), Is.False);
        }

        [Test]
        public void TornTileWaitsForOccupantThenBlocksMovementAndRemovesTerrain()
        {
            var start = At(0, 4, 4);
            var battle = Environment(new MapEffectRules {
                kind = MapEffectKind.Tear, interval = 1, cellsPerFace = 2, maxPerFace = 6,
                zones = new[] { new MapZone { cells = new[] { start } } }
            }, At(1, 8, 8));
            battle.Map[start] = "fold";
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.MapMarks, Does.Contain((start, MapMark.Pending)));
            Assert.That(battle.Player.At, Is.EqualTo(start));
            battle.InjectDice(1, 1, 1);
            Use(battle, "move");
            Assert.That(battle.MapMarks, Does.Contain((start, MapMark.Removed)));
            Assert.That(battle.Blocked(start), Is.True);
            Assert.That(battle.TerrainAt(start), Is.Null);
        }

        [Test]
        public void FoldAllowsSingleTargetAcrossFacesWithoutFlippingAndPressureDoesNotChain()
        {
            var start = At(0, 4, 4);
            var linked = At(1, 5, 4);
            var fold = Environment(new MapEffectRules {
                kind = MapEffectKind.Fold, zones = new[] { new MapZone { cells = new[] { start, linked } } }
            }, linked, At(1, 8, 8));
            var target = Use(fold, "attack", x => x.At == linked);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(fold.Player.At, Is.EqualTo(start));
            Assert.That(fold.Dice[0], Is.Zero);

            var struck = At(0, 5, 4);
            var pressure = Environment(new MapEffectRules {
                kind = MapEffectKind.Pressure, damage = 2, zones = new[] { new MapZone { cells = new[] { struck } } }
            }, struck, struck.Reverse);
            var direct = pressure.FoeAt(struck);
            var echo = pressure.FoeAt(struck.Reverse);
            direct.Hp = direct.Max = echo.Hp = echo.Max = 20;
            echo.Shield = 1;
            var preview = pressure.Describe("attack", 0);
            Assert.That(pressure.MapPressurePreview(preview.Options.Single()), Does.Contain((struck.Reverse, 2)));
            var hit = Use(pressure, "attack").Hits.Single();
            Assert.That(direct.Hp, Is.EqualTo(20 - hit.Total));
            Assert.That(echo.Hp, Is.EqualTo(19));
            Assert.That(echo.Shield, Is.Zero);
        }

        [Test]
        public void StormFixesAxesBeforeActionsAndRemovesOnlyErasableObstacles()
        {
            var battle = Environment(new MapEffectRules {
                kind = MapEffectKind.Storm, interval = 1, damage = 3,
                lines = new[] { new MapLine { side = 0, index = 4 }, new MapLine { side = 1, index = 8, column = true } }
            }, At(1, 8, 8));
            var erasable = At(0, 1, 4);
            var wall = At(0, 2, 4);
            var fold = At(1, 8, 0);
            battle.Map[erasable] = "erasable";
            battle.Map[wall] = "wall";
            battle.Map[fold] = "fold";
            var enemy = battle.Enemies.Single();
            enemy.Type.pattern = "ranged";
            enemy.Shield = 2;
            enemy.GuardExpires = battle.Turn;
            Assert.That(battle.MapMarks.Count(), Is.EqualTo(18));
            Assert.That(battle.MapMarks, Does.Contain((At(1, 8, 0), MapMark.Forecast)));
            Assert.That(battle.EndTurn(), Is.True);
            Assert.That(battle.Player.Hp, Is.EqualTo(battle.Player.Max - 3));
            Assert.That(enemy.Hp, Is.EqualTo(enemy.Max - 1));
            Assert.That(battle.TerrainAt(erasable), Is.Null);
            Assert.That(battle.TerrainAt(wall), Is.EqualTo("wall"));
            Assert.That(battle.TerrainAt(fold), Is.EqualTo("fold"));
        }

        private static Target Use(Battle s, string id, Func<Target, bool> match = null, int die = 0, bool pierce = false)
        {
            var preview = s.Describe(id, die, pierce);
            Assert.That(preview.Reason, Is.Empty, id);
            int i = match == null ? 0 : preview.Options.FindIndex(o => match(o));
            Assert.That(i, Is.GreaterThanOrEqualTo(0), id);
            var option = preview.Options[i];
            Assert.That(s.Use(id, die, i, pierce), Is.True, id);
            Assert.That(s.Use(id, die, i, pierce), Is.False, id + " could repeat");
            return option;
        }

        [TestCase("move", 4, 5)]
        [TestCase("step", 2, 4)]
        [TestCase("rush", 4, 6)]
        [TestCase("leap", 3, 3)]
        [TestCase("dodge", 3, 2)]
        [TestCase("pursue", 4, 6)]
        public void MoveCardsUseSharedTargetAndPath(string id, int die, int distance)
        {
            var s = Fixture(id, die);
            var before = s.Player.At;
            s.Map[At(0, 2, 2)] = "wall";
            var action = s.Describe(id, 0);
            Assert.That(action.MaxDistance, Is.EqualTo(distance));
            Assert.That(action.Options.All(o => o.Path.All(q => !s.Blocked(q)) && o.Path.Length <= distance), Is.True);
            var option = Use(s, id);
            Assert.That(s.Player.At, Is.EqualTo(option.At));
            Assert.That(before.Distance(s.Player.At), Is.LessThanOrEqualTo(distance));
            Assert.That(s.Dice[0], Is.Zero);
            Assert.That(s.Player.Shield, Is.EqualTo(id switch { "dodge" => 4, "rush" or "pursue" => 1, _ => 0 }));
            if (id == "pursue") Assert.That(s.Player.At.Distance(s.Enemies[0].At), Is.EqualTo(1));
        }

        [TestCase("attack", 6, 3)]
        [TestCase("heavy", 5, 7)]
        [TestCase("poke", 2, 2)]
        [TestCase("throw", 4, 4)]
        [TestCase("slash", 2, 3)]
        [TestCase("spin", 4, 4)]
        [TestCase("push", 3, 3)]
        [TestCase("finish", 3, 7)]
        [TestCase("pierce", 4, 2)]
        [TestCase("pierce", 6, 5)]
        [TestCase("ink", 5, 5)]
        [TestCase("shadow", 3, 7)]
        public void AttackCardsApplyPreviewDamage(string id, int die, int damage)
        {
            var s = Fixture(id, die);
            var enemy = s.Enemies[0];
            if (id == "pierce") enemy.At = At(1, 2, 3);
            if (id == "finish") enemy.Hp = 12;
            if (id == "shadow")
            {
                Assert.That(s.Describe(id, 0).Damage, Is.EqualTo(4));
                Use(s, "flip", die: 2);
                enemy.At = enemy.At.Reverse;
            }
            int before = enemy.Hp;
            var target = Use(s, id);
            Assert.That(target.Hits[0].Lost, Is.EqualTo(damage));
            if (id is "shadow" or "pierce") Assert.That(s.Player.Shield, Is.EqualTo(2));
            Assert.That(before - enemy.Hp, Is.EqualTo(damage));
            Assert.That(s.Dice[0], Is.Zero);
            if (id == "push") Assert.That(enemy.At.x, Is.EqualTo(4));
        }

        [TestCase("guard", 6, 6)]
        [TestCase("quickGuard", 2, 4)]
        [TestCase("wall", 5, 6)]
        [TestCase("counter", 2, 2)]
        [TestCase("heal", 3, 0)]
        public void GuardCardsRespectShieldCounterAndBattleLimit(string id, int die, int shield)
        {
            var s = Fixture(id, die);
            s.Player.Hp = 26;
            Use(s, id);
            Assert.That(s.Player.Shield, Is.EqualTo(shield));
            if (id == "heal")
            {
                Assert.That(s.Player.Hp, Is.EqualTo(30));
                s.EndTurn();
                s.InjectDice(3, 1, 6);
                Assert.That(s.Describe(id, 0).Reason, Does.Contain("응급처치"));
            }
            if (id == "counter")
            {
                s.EndTurn();
                Assert.That(s.Enemies[0].Hp, Is.EqualTo(18));
            }
        }

        [TestCase("flip", 4, 0)]
        [TestCase("escape", 2, 2)]
        [TestCase("sideLeap", 2, 3)]
        [TestCase("swap", 6, 0)]
        public void PageCardsTransferCoordinatesAndShareRestriction(string id, int die, int shield)
        {
            var s = Fixture(id, die);
            var origin = s.Player.At;
            var to = origin.Reverse;
            s.Player.Shield = 2;
            if (id == "swap") s.Enemies[1].At = to;
            Use(s, id, o => o.At == to);
            Assert.That(s.Player.At, Is.EqualTo(to));
            Assert.That(s.Player.Shield, Is.EqualTo(2 + shield));
            if (id == "swap") Assert.That(s.Enemies[1].At, Is.EqualTo(origin));
            Assert.That(s.FlipRestriction, Is.Not.Empty);
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.Not.Empty);
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.Empty);
        }

        [TestCase("reroll", 4, 0)]
        [TestCase("raise", 2, 3)]
        [TestCase("invert", 4, 6)]
        [TestCase("erase", 4, 0)]
        public void SpecialCardsManipulateDiceOrLinkedTerrain(string id, int die, int changed)
        {
            var s = Fixture(id, die);
            s.Map[At(0, 2, 2)] = s.Map[At(1, 2, 2)] = "linked";
            Use(s, id, o => o.Die < 0 || o.Die == 1);
            if (id == "reroll") Assert.That(s.Dice[0], Is.InRange(1, 6));
            else Assert.That(s.Dice[0], Is.Zero);
            if (changed != 0) Assert.That(s.Dice[1], Is.EqualTo(changed));
            if (id == "erase") Assert.That(s.Map, Is.Empty);
        }

        [TestCase("nib", 6, 1)]
        [TestCase("pressure", 6, 2)]
        [TestCase("opening", 5, 2)]
        [TestCase("execute", 5, 2)]
        [TestCase("momentum", 5, 2)]
        [TestCase("bleed", 5, 3)]
        [TestCase("deep", 5, 2)]
        public void DamageAugmentsChangePreviewAndResolution(string id, int die, int bonus)
        {
            string card = id == "deep" ? "pierce" : "attack";
            var s = Fixture(card, die);
            s.SetAugment(id, true);
            var enemy = s.Enemies[0];
            if (id == "execute") enemy.Hp /= 2;
            if (id == "momentum")
            {
                s.Player.At = At(0, 2, 4);
                Use(s, "move", o => o.At == At(0, 2, 3), 1);
            }
            if (id == "bleed")
            {
                Use(s, "flip", die: 2);
                enemy.At = enemy.At.Reverse;
            }
            if (id == "deep") enemy.At = s.Player.At.Reverse;
            int before = enemy.Hp;
            int shieldBefore = s.Player.Shield;
            var target = Use(s, card);
            int expected = id switch { "pressure" or "execute" => 2, "deep" or "bleed" => 4, _ => 0 };
            Assert.That(target.AttackShield, Is.EqualTo(expected));
            Assert.That(s.Player.Shield - shieldBefore, Is.EqualTo(expected + s.Rules.Card(card).shield));
            var hit = target.Hits.Single();
            Assert.That(hit.Bonuses.Single().value, Is.EqualTo(bonus));
            Assert.That(before - enemy.Hp, Is.EqualTo(hit.Lost));
        }

        [Test]
        public void InkPaysOnlyTheStrongestAttackShieldAcrossBothFaces()
        {
            var s = Fixture("ink", 6);
            s.Enemies[1].At = At(1, 2, 4);
            s.SetAugment("pressure", true);
            s.SetAugment("deep", true);
            var target = s.Describe("ink", 0).Options.Single();
            Assert.That(target.Hits.Count, Is.EqualTo(2));
            Assert.That(target.AttackShield, Is.EqualTo(4));
            Assert.That(s.Player.Shield, Is.Zero);
            Use(s, "ink");
            Assert.That(s.Player.Shield, Is.EqualTo(6));
        }

        [TestCase("lightStep", 4, 0)]
        [TestCase("stride", 5, 0)]
        [TestCase("movingGuard", 3, 1)]
        public void MoveAugments(string id, int distance, int shield)
        {
            var s = Fixture(die: 1);
            s.SetAugment(id, true);
            Assert.That(s.Describe("move", 0).MaxDistance, Is.EqualTo(distance));
            Use(s, "move");
            Assert.That(s.Player.Shield, Is.EqualTo(shield));
        }

        [TestCase("lightPage", 3, 0)]
        [TestCase("otherGuard", 0, 4)]
        public void PageAugments(string id, int remaining, int shield)
        {
            var s = Fixture(die: 3);
            s.SetAugment(id, true);
            if (id == "lightPage") Assert.That(s.Use("flip", -1, freeFlip: true), Is.True);
            else Use(s, "flip");
            Assert.That(s.Dice[0], Is.EqualTo(remaining));
            Assert.That(s.Player.Shield, Is.EqualTo(shield));
            Assert.That(s.Use("flip", 2), Is.False);
        }

        [TestCase("safe", 3, 1)]
        [TestCase("chance", 4, 0)]
        [TestCase("extra", 3, 0)]
        public void StartAugments(string id, int dice, int shield)
        {
            var s = new Battle(AuthoredBattle.Rules(), 42);
            s.SetAugment(id, true);
            s.StartStage();
            Assert.That(s.RolledDice.Count, Is.EqualTo(dice + 2));
            Assert.That(s.DiceToKeep, Is.EqualTo(dice));
            Assert.That(s.Player.Shield, Is.EqualTo(shield));
            KeepFirst(s);
            s.EndTurn();
            Assert.That(s.RolledDice.Count, Is.EqualTo(5));
            KeepFirst(s);
            s.EndTurn();
            Assert.That(s.RolledDice.Count, Is.EqualTo(id == "extra" ? 6 : 5));
            Assert.That(s.DiceToKeep, Is.EqualTo(id == "extra" ? 4 : 3));
        }

        [TestCase("luck", 1, 2)]
        [TestCase("gold", 5, 6)]
        public void DiceAugmentsChangeOnlyTheSelectedMatchingDie(string id, int from, int to)
        {
            var values = new Queue<int>(new[] { from, from, 4, 2, 3 });
            var s = new Battle(AuthoredBattle.Rules(), 42, values.Dequeue);
            s.SetAugment(id, true);
            s.StartStage();
            KeepFirst(s);
            Assert.That(s.Dice, Is.EqualTo(new[] { from, from, 4 }));
            var effect = id == "luck" ? AugmentEffect.LuckShift : AugmentEffect.GoldShift;
            Assert.That(s.ShiftDie(effect, 1), Is.True);
            Assert.That(s.Dice, Is.EqualTo(new[] { from, to, 4 }));
            Assert.That(s.ShiftDie(effect, 0), Is.False);
            Assert.That(s.AdjustmentsLeft, Is.EqualTo(1));
        }

        [Test]
        public void HealthAndShieldAugments()
        {
            var s = Fixture(die: 5);
            s.SetAugment("thick", true);
            Assert.That((s.Player.Max, s.Player.Hp), Is.EqualTo((36, 36)));
            s.SetAugment("thick", false);
            Assert.That((s.Player.Max, s.Player.Hp), Is.EqualTo((30, 30)));
            s.SetAugment("film", true);
            Use(s, "guard");
            Assert.That(s.Player.Shield, Is.EqualTo(4));
            s.SetAugment("recovery", true);
            s.Player.Hp = 12;
            s.Enemies[0].Hp = 1;
            s.Enemies[1].Hp = 0;
            Use(s, "attack", die: 2);
            Assert.That(s.Player.Hp, Is.EqualTo(14));
            Assert.That(s.Phase, Is.EqualTo(Phase.Reward));
        }

        [TestCase(0, 1, 3)]
        [TestCase(1, 5, 2)]
        [TestCase(0, 6, 2)]
        public void BasicPiercingUsesBothFacesAndSharesUsage(int side, int die, int damage)
        {
            var s = Fixture(die: die);
            var at = At(side, 3, 3);
            s.Player.At = at;
            s.Enemies[0].At = At(1 - side, 4, 3);
            s.Enemies[1].At = At(side, 4, 3);
            s.Map[at.Reverse] = "wall";
            var option = Use(s, "attack", pierce: true);
            Assert.That(option.Hits.Single().Total, Is.EqualTo(damage));
            Assert.That(s.Player.At, Is.EqualTo(at));
            Assert.That(s.Use("attack", 2), Is.False);
        }

        [Test]
        public void InvalidActionsDoNotConsumeDiceAndFreeTearSharesCooldown()
        {
            var s = Fixture("heavy", 2);
            Assert.That(s.Describe("heavy", 0).Damage, Is.EqualTo(4));
            Assert.That(s.Describe("flip", 0).Reason, Is.Empty);
            s.Map[s.Player.At.Reverse] = "wall";
            Assert.That(s.Use("flip", 2), Is.False);
            Assert.That(s.Dice, Is.EqualTo(new[] { 2, 1, 6 }));
            s.Map[s.Player.At] = "tear";
            s.Map[s.Player.At.Reverse] = "fold";
            Assert.That(s.Tear(), Is.True);
            Assert.That(s.Tear(), Is.False);
            Assert.That(s.Use("flip", 2), Is.False);
            Assert.That(s.Dice, Is.EqualTo(new[] { 2, 1, 6 }));
        }

        [TestCase(1, 4, 3, 3)]
        [TestCase(2, 4, 6, 3)]
        [TestCase(3, 3, 3, 2)]
        [TestCase(4, 3, 6, 2)]
        [TestCase(5, 3, 3, 2)]
        [TestCase(6, 3, 6, 2)]
        public void BasicEffectsAndFlipAcceptEveryFace(int face, int expected, int shield, int pierced)
        {
            var s = Fixture(die: face);
            s.InjectDice(face, face, face);
            s.Enemies[1].At = s.Player.At.Reverse.Offset(0, 1);
            Assert.That(s.Describe("attack", 0, pierce: true).Options.Single().Hits.Single().Total, Is.EqualTo(pierced));
            Assert.That(Use(s, "attack").Hits.Single().Total, Is.EqualTo(expected));
            Assert.That(s.Describe("guard", 1).Shield, Is.EqualTo(shield));
            Use(s, "guard", die: 1);
            Assert.That(s.Player.Shield, Is.EqualTo(shield));
            Use(s, "flip", die: 2);
            Assert.That(s.FlipRestriction, Is.EqualTo("이번 턴 양면 전환 완료"));
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.EqualTo("이전 턴에 전환하여 현재 사용 불가"));
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.Empty);
        }

        [TestCase(1, 1, 1)]
        [TestCase(2, 2, 2)]
        [TestCase(3, 3, 3)]
        [TestCase(1, 3, 5)]
        [TestCase(2, 4, 6)]
        [TestCase(6, 6, 6)]
        public void FreeMovePreservesDiceAndAllowsAttackAndGuard(int a, int b, int c)
        {
            var s = Fixture();
            s.InjectDice(a, b, c);
            s.Map[s.Player.At.Offset(0, -1)] = "wall";
            var move = s.Describe("move", -1, freeMove: true);
            Assert.That(move.MaxDistance, Is.EqualTo(2));
            Assert.That(move.Options.All(target => target.Path.Length <= 2 &&
                target.Path.All(tile => !s.Blocked(tile) && s.FoeAt(tile) == null)), Is.True);
            Assert.That(move.Match(s.Player.At.Offset(0, -2)), Is.EqualTo(-1));
            var destination = s.Player.At.Offset(1, 1);
            int choice = move.Match(destination);
            Assert.That(choice, Is.GreaterThanOrEqualTo(0));
            Assert.That(move.Options[choice].Path.Length, Is.EqualTo(2));
            Assert.That(s.Use("move", -1, choice, freeMove: true), Is.True);
            Assert.That(s.Player.At, Is.EqualTo(destination));
            Assert.That(s.Dice, Is.EqualTo(new[] { a, b, c }));
            Assert.That(s.Stats.Dice, Is.Zero);
            Assert.That(s.Use("move", 0), Is.False);
            Assert.That(s.Use("move", -1, freeMove: true), Is.False);
            Use(s, "attack", die: 0);
            Use(s, "guard", die: 1);
            Assert.That(s.Stats.Dice, Is.EqualTo(2));
            Assert.That(s.Dice[2], Is.EqualTo(c));
        }

        [Test]
        public void MoveAugmentsDistinguishFreeMovementFromRollingOne()
        {
            var s = Fixture(die: 1);
            foreach (string id in new[] { "stride", "lightStep", "movingGuard", "momentum" }) s.SetAugment(id, true);
            var free = s.Describe("move", 0, freeMove: true);
            Assert.That(free.MaxDistance, Is.EqualTo(3));
            Assert.That(s.Describe("move", 0).MaxDistance, Is.EqualTo(6));
            Assert.That(s.Use("move", 0, free.Match(s.Player.At.Offset(1, 1)), freeMove: true), Is.True);
            Assert.That(s.Dice[0], Is.EqualTo(1));
            Assert.That(s.Player.Shield, Is.EqualTo(1));
            Assert.That(s.Events.Any(e => e.Detail == "stride"), Is.False);
            var hit = s.Describe("attack", 0).Options.Single().Hits.Single();
            Assert.That(hit.Bonuses, Does.Contain(("momentum", 2)));

            var paid = Fixture(die: 1);
            Assert.That(paid.Use("move", 0), Is.True);
            Assert.That(paid.Use("move", -1, freeMove: true), Is.False);
        }

        [Test]
        public void AdjustingDiceIsLimitedAndUpdatesConditionalCards()
        {
            var s = Fixture("heavy");
            s.InjectDice(1, 4, 6);
            Assert.That(s.AdjustDie(0, -1), Is.False);
            Assert.That(s.AdjustDie(2, 1), Is.False);
            Assert.That(s.AdjustmentsLeft, Is.EqualTo(1));
            Assert.That(s.Describe("heavy", 1).Damage, Is.EqualTo(4));
            Assert.That(s.AdjustDie(1, 1), Is.True);
            Assert.That(s.Describe("heavy", 1).Damage, Is.EqualTo(7));
            Assert.That(s.Dice, Is.EqualTo(new[] { 1, 5, 6 }));
            Assert.That(s.AdjustDie(1, -1), Is.False);
            Assert.That(s.AdjustmentsLeft, Is.Zero);
            Assert.That(s.Stats.Dice, Is.Zero);
            using (var turn = s.EnemyTurn().GetEnumerator())
            {
                Assert.That(turn.MoveNext(), Is.True);
                Assert.That(s.AdjustDie(1, -1), Is.False);
                while (turn.MoveNext()) { }
            }
            Assert.That(s.AdjustmentsLeft, Is.EqualTo(1));
            s.InjectDice(0, 3, 5);
            Assert.That(s.AdjustDie(0, 1), Is.False);
            s.SetAugment("pressure", true);
            Assert.That(s.AdjustDie(2, 1), Is.True);
            s.Enemies[0].At = s.Player.At.Offset(1, 0);
            var hit = s.Describe("attack", 2).Options.First().Hits.First();
            Assert.That(hit.Base, Is.EqualTo(3));
            Assert.That(hit.Bonuses, Does.Contain(("pressure", 2)));
            s.StartStage();
            Assert.That(s.AdjustmentsLeft, Is.EqualTo(1));
            Assert.That(s.UsedUp("move"), Is.False);
        }

        [Test]
        public void AdjustmentDownBoostsLowRollsAndRemainsSeparateFromCardEffects()
        {
            var battle = Fixture("step", 3);
            battle.Loadout.Add("raise");
            battle.InjectDice(3, 4, 2);
            Assert.That(battle.Describe("step", 0).MaxDistance, Is.EqualTo(3));
            Assert.That(battle.AdjustDie(0, -1), Is.True);
            Assert.That(battle.Describe("step", 0).MaxDistance, Is.EqualTo(4));
            var preview = battle.Describe("raise", 2);
            Assert.That(preview.Reason, Is.Empty);
            int target = preview.Options.FindIndex(option => option.Die == 0);
            Assert.That(battle.Use("raise", 2, target), Is.True);
            Assert.That(battle.Dice, Is.EqualTo(new[] { 4, 4, 0 }));
            Assert.That(battle.AdjustmentsLeft, Is.Zero);
        }

        [Test]
        public void TacticalSettingsAlterActualRules()
        {
            var rules = AuthoredBattle.Rules();
            rules.dicePerTurn = 4;
            rules.tactics.freeMoveDistance = 1;
            rules.tactics.adjustmentsPerTurn = 2;
            rules.tactics.adjustmentStep = 2;
            rules.Card("attack").damage = 8;
            rules.Card("guard").shield = 7;
            rules.tactics.flipsPerTurn = 2;
            rules.tactics.flipCooldown = 2;
            var s = new Battle(rules, 42, () => 1);
            s.StartStage();
            KeepFirst(s);
            Assert.That(s.Dice.Length, Is.EqualTo(4));
            Assert.That(s.FreeMoveDistance, Is.EqualTo(1));
            Assert.That(s.AdjustmentsLeft, Is.EqualTo(2));
            Assert.That(s.AdjustDie(0, 1), Is.True);
            Assert.That(s.Dice[0], Is.EqualTo(3));
            Assert.That(s.Describe("guard", 1).Shield, Is.EqualTo(7));
            Assert.That(s.CardEffects(rules.Card("attack"), 1).Damage, Is.EqualTo(9));
            s.Map.Remove(s.Player.At.Reverse);
            s.Map[s.Player.At.Reverse] = "tear";
            Use(s, "flip");
            Assert.That(s.FlipRestriction, Is.Empty);
            Assert.That(s.Tear(), Is.True);
            Assert.That(s.FlipRestriction, Is.Not.Empty);
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.Not.Empty);
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.Not.Empty);
            s.EndTurn();
            KeepFirst(s);
            Assert.That(s.FlipRestriction, Is.Empty);

        }

        [Test]
        public void ForecastReactsToAnOpenedPathBeforeTheEnemyActs()
        {
            var s = Fixture("erase", 3);
            s.Player.At = At(0, 2, 3);
            var enemy = s.Enemies[0];
            enemy.At = At(0, 4, 3);
            var blockers = new[] { At(0, 4, 2), At(0, 4, 4), At(0, 5, 3) };
            foreach (var q in blockers) s.Map[q] = "wall";
            s.Map[At(0, 3, 3)] = "erasable";
            Assert.That(s.EnemyRanges(enemy).Walk, Is.Empty);
            Assert.That(s.EnemyRanges(enemy).After.Contains(s.Player.At), Is.False);
            Assert.That(s.PreviewEnemyAction(enemy)?.Attacks, Is.False);
            Use(s, "erase");
            Assert.That(s.EnemyRanges(enemy).Now.Contains(s.Player.At), Is.False);
            Assert.That(s.EnemyRanges(enemy).After.Contains(s.Player.At), Is.True);
            var preview = s.PreviewEnemyAction(enemy).Value;
            Assert.That((preview.Steps, preview.Attacks, preview.Damage, preview.AttackFaces),
                Is.EqualTo((1, true, enemy.Type.damage, 1)));
            Assert.That(enemy.At, Is.EqualTo(At(0, 4, 3)));
            Assert.That(s.BossWarning(enemy), Is.Null);
            using var sequence = s.EnemyTurn().GetEnumerator();
            Assert.That(sequence.MoveNext(), Is.True);
            Assert.That(sequence.Current.Kind, Is.EqualTo("move"));
            Assert.That(s.PreviewEnemyAction(enemy), Is.Null);
            Assert.That(s.Phase, Is.EqualTo(Phase.Enemy));
            Assert.That(s.Use("guard", 2), Is.False);
            Assert.That(s.EndTurn(), Is.False);
            Assert.That(s.Player.Hp, Is.EqualTo(30));
            var trace = new List<string> { sequence.Current.Kind };
            while (sequence.MoveNext()) trace.Add(sequence.Current.Kind);
            Assert.That(trace, Does.Contain("attack"));
            Assert.That(s.Player.Hp, Is.EqualTo(28));
        }

        [Test]
        public void BossUsesSharedHealthAndFixedCrossedLines()
        {
            var s = new Battle(AuthoredBattle.Rules(), 42);
            s.StartStage(3);
            var boss = s.Enemies.Single();
            Assert.That(s.FoeAt(boss.At.Reverse), Is.SameAs(boss));
            s.InjectDice(5, 4, 6);
            s.Player.At = At(1, 3, 2);
            var hit = Use(s, "attack", pierce: true).Hits.Single();
            Assert.That(hit.Base, Is.EqualTo(2));
            Assert.That(hit.Weakness, Is.EqualTo(3));
            Assert.That(boss.Hp, Is.EqualTo(67));
            s.Player.At = At(0, 2, 4);
            s.EndTurn();
            s.Player.Hp = 30;
            var danger = s.EnemyRanges(boss).Now;
            Assert.That(s.BossWarning(boss), Is.EqualTo("엇갈린 줄"));
            Assert.That(danger.Length, Is.EqualTo(14));
            Assert.That(danger.All(q => q.side == 0 ? q.y == 4 : q.x == 2), Is.True);
            s.InjectDice(3, 1, 6);
            Use(s, "flip");
            Assert.That(s.EnemyRanges(boss).Now, Is.EqualTo(danger));
            var frames = s.EnemyTurn().ToArray();
            Assert.That(frames.Single(f => f.Kind == "attack").Tiles, Is.EqualTo(danger));
            Assert.That(s.Player.Hp, Is.EqualTo(25));
            boss.Hp = 36;
            KeepFirst(s);
            s.EndTurn();
            Assert.That(boss.BossPhase, Is.EqualTo(2));
            Assert.That(s.BossWarning(boss), Is.EqualTo("공책 붕괴"));
        }

        [Test]
        public void RewardsSeparateRolesAndRememberCardsAndAugmentsIndependently()
        {
            var rules = AuthoredBattle.Rules();
            rules.stages[1].rewards = Enumerable.Repeat(new[] { "card", "augment" }, 4).SelectMany(pair => pair).ToArray();
            for (uint seed = 1; seed <= 32; seed++)
            {
                var s = new Battle(rules, seed);
                s.StartStage(1);
                s.Map.Clear();
                s.Enemies.Clear();
                s.Player.At = At(0, 3, 3);
                var enemy = s.Spawn("slime", At(0, 4, 3), 0);
                enemy.Hp = 1;
                s.Enemies.Add(enemy);
                s.InjectDice(2, 3, 4);
                Assert.That(s.Use("attack", 0), Is.True);
                var previous = new Dictionary<string, string[]>();
                var seen = new Dictionary<string, HashSet<string>>
                {
                    ["card"] = new HashSet<string>(), ["augment"] = new HashSet<string>()
                };
                foreach (string kind in rules.stages[1].rewards)
                {
                    Assert.That(s.RewardType, Is.EqualTo(kind));
                    Assert.That(s.Choices.Count, Is.EqualTo(3));
                    var roles = s.Choices.Select(id => kind == "card" ? rules.Card(id).type : rules.Augment(id).Category);
                    Assert.That(roles.Distinct().Count(), Is.EqualTo(3));
                    if (previous.TryGetValue(kind, out var last))
                        Assert.That(s.Choices.Intersect(last), Is.Empty);
                    Assert.That(s.Choices.Count(id => !seen[kind].Contains(id)), Is.GreaterThanOrEqualTo(2), kind);
                    seen[kind].UnionWith(s.Choices);
                    previous[kind] = s.Choices.ToArray();
                    Assert.That(s.ChooseReward(s.Choices[0]), Is.True);
                }
                Assert.That(s.Phase, Is.EqualTo(Phase.Loadout));
            }
        }

        [Test]
        public void RewardsStillOfferRemainingCardsWhenOnlyOneRoleIsAvailable()
        {
            var s = Fixture();
            s.StartStage(1);
            s.Stage.rewards = new[] { "card", "card" };
            s.Collection.AddRange(s.Rules.cards.Select(c => c.id).Except(s.Collection)
                .Except(new[] { "heavy", "spin" }).ToArray());
            s.Map.Clear();
            s.Enemies.Clear();
            s.Player.At = At(0, 3, 3);
            var enemy = s.Spawn("slime", At(0, 4, 3), 0);
            enemy.Hp = 1;
            s.Enemies.Add(enemy);
            s.InjectDice(2, 3, 4);
            Assert.That(s.Use("attack", 0), Is.True);
            Assert.That(s.Choices, Is.EquivalentTo(new[] { "heavy", "spin" }));
            Assert.That(s.ChooseReward("spin"), Is.True);
            Assert.That(s.Choices, Is.EqualTo(new[] { "heavy" }));
            Assert.That(s.ChooseReward("heavy"), Is.True);
            Assert.That(s.Phase, Is.EqualTo(Phase.Loadout));
        }

        [Test]
        public void RewardsEquipCardsAndBattleCarriesHealthAndResetDoesNotReuseState()
        {
            var data = AuthoredBattle.Rules();
            var s = Fixture();
            s.Player.Hp = 17;
            s.Enemies[0].Hp = 1;
            s.Enemies[1].Hp = 0;
            Use(s, "attack");
            Assert.That(s.Phase, Is.EqualTo(Phase.Reward));
            Assert.That(data.openingRewards.All(g => s.Choices.Count(g.cards.Contains) == 1), Is.True);
            string id = s.Choices[0];
            Assert.That(s.ChooseReward(id), Is.True);
            Assert.That(s.ChooseReward(id), Is.False);
            Assert.That(s.Loadout, Does.Contain(id));
            var movement = s.Loadout.Where(card => s.Rules.Card(card).action == CardAction.Move).ToArray();
            foreach (var card in movement) Assert.That(s.ToggleCard(card), Is.True);
            Assert.That(s.NextStage(), Is.False);
            foreach (var card in movement) Assert.That(s.ToggleCard(card), Is.True);
            Assert.That(s.NextStage(), Is.True);
            Assert.That(s.Player.Hp, Is.EqualTo(17));
            Assert.That(s.StageIndex, Is.EqualTo(1));
            s.Player.Hp = 1;
            s.Player.At = At(0, 0, 3);
            KeepFirst(s);
            s.EndTurn();
            Assert.That(s.Phase, Is.EqualTo(Phase.Lost));
            var fresh = new Battle(data, 42);
            Assert.That(fresh.Phase, Is.EqualTo(Phase.Title));
            Assert.That(fresh.Player.Hp, Is.EqualTo(30));
            Assert.That(fresh.Stats.Kills, Is.Zero);
            Assert.That(fresh.Collection, Is.EqualTo(data.starter));
        }
    }
}
