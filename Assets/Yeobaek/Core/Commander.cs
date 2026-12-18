using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 공책의 지배자가 예고한 명령과 거점 이동을 관리한다.
    public sealed partial class Battle
    {
        // The cells are a snapshot. Only the survival of the designated unit is checked again.
        private readonly Dictionary<Enemy, Cell> orders = new Dictionary<Enemy, Cell>();
        public IReadOnlyDictionary<Enemy, Cell> Orders => orders;
        public BossPattern Command { get; private set; }
        public Cell? NextStronghold { get; private set; }
        public string CommandNotice { get; private set; }
        private int strongholdIndex;

        private void ResetCommand()
        {
            Command = null;
            NextStronghold = null;
            CommandNotice = null;
            orders.Clear();
            strongholdIndex = 0;
        }

        // 예고한 명령의 기준점을 저장해 이후 유닛이 밀려도 예고 위치가 따라가지 않게 한다.
        private void ForecastCommand()
        {
            var boss = Alive.FirstOrDefault(e => e.Commander);
            if (boss == null) return;
            CommandNotice = null;
            orders.Clear();
            NextStronghold = null;
            var phases = Stage.commandPhases;
            while (boss.BossPhase < phases.Length && boss.Hp <= phases[boss.BossPhase].maxHp)
            {
                boss.BossPhase++;
                boss.PatternIndex = 0;
                Emit("phase", boss.At);
            }
            var phase = phases.ElementAtOrDefault(boss.BossPhase - 1);
            if (phase == null) throw new InvalidOperationException("Missing commander phase");
            if (phase.moveInterval > 0 && Turn % phase.moveInterval == 0 && Stage.strongholds.Length > 0)
                NextStronghold = Stage.strongholds[++strongholdIndex % Stage.strongholds.Length];

            var troops = Alive.Where(e => !e.Boss).OrderBy(e => LivingAllies.Min(a => a.At.Distance(e.At))).ThenBy(e => e.Id).ToArray();
            var tearing = Layer(MapEffectKind.Tear)?.Forecast;
            Command = null;
            for (int i = 0; i < phase.sequence.Length; i++)
            {
                var id = phase.sequence[boss.PatternIndex++ % phase.sequence.Length];
                var pattern = Chapter.patterns.FirstOrDefault(p => p.id == id);
                if (pattern == null) continue;
                if (id is "living" or "order" or "foldOrder" or "drain" &&
                    (pattern.targetCount <= 0 || troops.Length == 0)) continue;
                if (id == "collapse" && !(tearing?.Count > 0))
                {
                    // Skip support actions when a collapse has no announced centre.
                    for (int j = 0; j < phase.sequence.Length; j++)
                    {
                        var next = phase.sequence[boss.PatternIndex++ % phase.sequence.Length];
                        if (next is "cut" or "final") { Command = Chapter.patterns.FirstOrDefault(p => p.id == next); break; }
                    }
                    break;
                }
                Command = pattern;
                break;
            }
            Command ??= Chapter.patterns.First(p => p.id == "cut");
            IEnumerable<Enemy> candidates = troops;
            if (Command.id == "drain") candidates = troops.OrderBy(e => e.Hp);
            if (Command.id == "foldOrder") candidates = troops.OrderByDescending(e => Free(e.At.Reverse));
            foreach (var unit in candidates.Take(Command.id == "drain" ? 1 : Command.targetCount)) orders.Add(unit, unit.At);

            IEnumerable<Cell> tiles = Array.Empty<Cell>();
            if (Command.id == "living") tiles = LivingPressure();
            if (Command.id == "collapse") tiles = tearing.SelectMany(Cross);
            if (Command.id is "cut" or "final")
            {
                Cell AimSide(int side) => (LivingAllies.FirstOrDefault(a => a.At.side == side) ?? Player).At;
                var front = AimSide(0);
                var back = AimSide(1);
                bool column = Turn % 2 == 0;
                tiles = BoardCells(0).Where(q => column ? q.x == front.x : q.y == front.y)
                    .Concat(BoardCells(1).Where(q => column ? q.y == back.y : q.x == back.x));
            }
            var attack = MakeAttack(Command.name, Command.damage, tiles.Where(q => !mapRemoved.Contains(q)).Distinct(), "pierce");
            attack.Pattern = Command;
            boss.Intent = MakePlan(boss.At, attack: attack);
        }

        private IEnumerable<Cell> LivingPressure() => orders.Values
            .SelectMany(q => Adjacent(q).Concat(Adjacent(q.Reverse))).Where(q => !mapRemoved.Contains(q)).Distinct();

        private void CancelCommandTarget(Enemy victim)
        {
            if (!orders.Remove(victim) || Phase != Phase.Battle) return;
            CommandNotice = Command.id switch
            {
                "living" => "필압 연결 해제", "drain" => "기록 흡수 차단",
                "foldOrder" => "강제 접힘 취소", _ => "공격 명령 취소"
            };
            if (Command.id == "living")
            {
                var boss = Alive.FirstOrDefault(e => e.Commander);
                if (boss != null) boss.Intent.Attack.Tiles = LivingPressure().ToArray();
            }
        }

        // 명령이 발동할 때까지 남아 있는 대상을 기준으로 효과를 처리한다.
        private IEnumerable<TurnFrame> ExecuteCommand(Enemy boss, int total)
        {
            TurnFrame Frame(string kind, Cell at, Cell? from = null, Cell[] tiles = null) =>
                new TurnFrame { Kind = kind, Enemy = boss, Action = Command.name, Index = 1, Total = total,
                    At = at, From = from, Tiles = tiles, Style = "pierce" };
            if (NextStronghold is Cell destination && Contains(destination) && Free(destination))
            {
                var origin = boss.At;
                boss.At = destination;
                FinishPendingTears();
                yield return Frame(origin.side == destination.side ? "move" : "flip", destination, origin);
                Events.Clear();
            }
            NextStronghold = null;
            if (Command.targetCount > 0 && orders.Count == 0)
            {
                var cancelled = Frame("blocked", boss.At);
                cancelled.Action = CommandNotice ?? "공격 취소";
                yield return cancelled;
                yield break;
            }
            if (Command.id == "foldOrder")
            {
                foreach (var pair in orders.ToArray())
                {
                    var unit = pair.Key;
                    var to = pair.Value.Reverse;
                    if (!Free(to)) continue;
                    var from = unit.At;
                    unit.At = to;
                    unit.Done = true;
                    FinishPendingTears();
                    var move = Frame("flip", to, from);
                    move.Enemy = unit;
                    yield return move;
                    Events.Clear();
                }
            }
            else if (Command.id == "drain")
            {
                var unit = orders.Keys.First();
                int amount = Math.Min(unit.Hp, Math.Max(0, Command.drain));
                HurtEnemy(unit, amount, unit.At, Command.name, false, unit.Shield);
                int gain = Math.Min(amount, boss.Max - boss.Hp);
                boss.Hp += gain;
                if (gain > 0) Emit("heal", boss.At, gain);
            }
            else if (Command.id == "order")
            {
                foreach (var troop in orders.Keys) Emit("buff", troop.At, Command.attackBonus);
            }
            else
            {
                var tiles = boss.Intent.Attack.Tiles;
                if (tiles.Length == 0) yield break;
                yield return Frame("attack", tiles[0], boss.At, tiles);
                Events.Clear();
                foreach (var ally in LivingAllies.Where(a => tiles.Contains(a.At)).ToArray())
                    HurtPlayer(ally, Command.damage, Command.name);
                foreach (var enemy in Alive.Where(e => tiles.Contains(e.At) && (e != boss || Command.id == "living")).ToArray())
                    HurtEnemy(enemy, Command.damage, enemy.At, Command.name, false);
            }
            FinishPendingTears();
            yield return Frame("impact", boss.At);
            Events.Clear();
            if (Command.id != "order") orders.Clear();
        }
    }
}
