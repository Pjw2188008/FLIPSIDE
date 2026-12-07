using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    public sealed partial class Battle
    {
        private Cell[] ExecutableTiles(Enemy e, Plan plan)
        {
            if (e.At != plan.At) return Array.Empty<Cell>();
            var attack = plan.Attack;
            if (e.Boss) return attack.Tiles;
            string mode = attack.Style == "charge" ? "charge" : e.Type.id == "knight" ? "sweep" :
                e.Type.id == "tracker" && attack.Style == "pierce" ? "pulse" : "normal";
            var legal = new HashSet<Cell>(AttackOptions(e, e.At, mode, attack.Target).SelectMany(a => a.Tiles));
            return attack.Tiles.Where(legal.Contains).ToArray();
        }

        public IEnumerable<TurnFrame> EnemyTurn()
        {
            if (Phase != Phase.Battle) yield break;
            var queue = Alive.ToArray();
            var allies = new List<Plan>();
            trackerFallback = new HashSet<int>(queue.Where(e => e.Type.id == "tracker" && EnemyMoves(e, new HashSet<Cell>()).Mode == "pulse").Select(e => e.Id));
            Phase = Phase.Enemy;
            Events.Clear();
            Array.Clear(Dice, 0, Dice.Length);
            Log($"[TURN {Turn:00}] 턴 종료.");
            // End-of-player-turn positions stay reserved throughout enemy execution.
            reserved = queue.ToDictionary(e => e.Id, e => e.At);
            for (int index = 0; index < queue.Length; index++)
            {
                var enemy = queue[index];
                if (enemy.Hp <= 0) continue;
                activeEnemy = enemy.Id;
                var held = Reservations(enemy);
                var plan = enemy.Boss ? enemy.Intent : Decide(enemy, held, allies);
                allies.Add(plan);
                TurnFrame Frame(string kind, string action, Cell? at = null, Cell? from = null, Cell[] tiles = null, string style = null)
                    => new TurnFrame { Kind = kind, Action = action, Enemy = enemy, At = at, From = from, Tiles = tiles,
                        Style = style, Index = index + 1, Total = queue.Length };

                if (plan.Guard > 0)
                {
                    enemy.Shield = Math.Max(enemy.Shield, plan.Guard);
                    enemy.GuardExpires = Turn + 1;
                    Log($"{enemy.Type.name} · 방어 태세, 보호막 {enemy.Shield}.");
                    yield return Frame("guard", "방어 태세", enemy.At);
                }
                if (plan.Path.Length == 0 && plan.Attack == null && plan.Guard == 0)
                {
                    Log($"{enemy.Type.name} · 대기.");
                    yield return Frame("wait", "대기", enemy.At);
                }
                if (enemy.At == plan.Origin)
                {
                    foreach (var q in plan.Path)
                    {
                        if (!EnemyCell(enemy, q, held))
                        {
                            Log($"{enemy.Type.name}의 이동 경로가 막혀 {enemy.At}에서 정지.");
                            yield return Frame("blocked", "경로 차단", enemy.At);
                            break;
                        }
                        var from = enemy.At;
                        enemy.At = q;
                        if (plan.Movement == "후퇴") enemy.LastRetreat = Turn;
                        bool flip = q.side != from.side;
                        yield return Frame(flip ? "flip" : "move", flip ? "이면 전환" : plan.Movement, q, from);
                    }
                    if (enemy.At != plan.Origin) Log($"{enemy.Type.name} 이동 · {plan.Origin} → {enemy.At}.");
                }
                else if (plan.Path.Length > 0)
                {
                    Log($"{enemy.Type.name}의 출발 위치가 바뀌어 이동이 취소됐습니다.");
                    yield return Frame("blocked", "이동 취소", enemy.At);
                }
                var attack = plan.Attack;
                if (attack != null)
                {
                    var tiles = ExecutableTiles(enemy, plan);
                    if (tiles.Length == 0)
                    {
                        Log($"{enemy.Type.name} · 사거리 또는 경로 변경으로 {attack.Name} 취소.");
                        yield return Frame("blocked", "공격 취소", enemy.At);
                    }
                    else
                    {
                        bool hit = tiles.Contains(Player.At);
                        Cell target = attack.Target.HasValue && tiles.Contains(attack.Target.Value) ? attack.Target.Value : tiles[tiles.Length - 1];
                        Cell from = enemy.Boss ? new Cell(target.side, enemy.At.x, enemy.At.y) : enemy.At;
                        yield return Frame("attack", attack.Name, target, from, tiles, attack.Style == "charge" ? "melee" : attack.Style);
                        Events.Clear();
                        if (hit)
                        {
                            HurtPlayer(attack.Damage, $"{enemy.Type.name}의 {attack.Name}");
                            if (Player.Hp > 0 && counter && (enemy.At.side == Player.At.side || enemy.Boss) && enemy.At.Distance(Player.At) == 1)
                            {
                                counter = false;
                                HurtEnemy(enemy, Rules.Card("counter").counterDamage, new Cell(Player.At.side, enemy.At.x, enemy.At.y), "반격");
                            }
                            yield return Frame("impact", "피해 정산", Player.At);
                            Events.Clear();
                            if (CheckResult()) yield break;
                        }
                        else
                        {
                            Log($"{enemy.Type.name}의 {attack.Name} 범위를 벗어났습니다.");
                            Emit("evade", Player.At);
                            yield return Frame("impact", "공격 회피", Player.At);
                        }
                        Events.Clear();
                    }
                }
                enemy.Done = true;
            }

            activeEnemy = -1;
            Events.Clear();
            int stainDamage = Rules.Terrain("stain").value;
            if (TerrainAt(Player.At) == "stain")
            {
                HurtPlayer(stainDamage, "잉크 번짐 지형");
                if (Player.Hp <= 0)
                {
                    yield return new TurnFrame { Kind = "settle", Action = "지형 피해 정산" };
                    Events.Clear();
                    CheckResult();
                    yield break;
                }
            }
            foreach (var e in Alive.ToArray())
            {
                Cell? stain = TerrainAt(e.At) == "stain" ? e.At :
                    e.Boss && TerrainAt(e.At.Reverse) == "stain" ? e.At.Reverse : (Cell?)null;
                if (stain.HasValue) HurtEnemy(e, stainDamage, stain.Value, "잉크 번짐 지형", false);
                if (e.GuardExpires != 0 && e.GuardExpires <= Turn) { e.Shield = 0; e.GuardExpires = 0; }
            }
            if (Events.Count > 0)
            {
                yield return new TurnFrame { Kind = "settle", Action = "지형 피해 정산" };
                Events.Clear();
                if (CheckResult()) yield break;
            }
            if (Player.Shield > 0) Log($"턴 정산으로 남은 보호막 {Player.Shield} 제거.");
            Player.Shield = 0;
            Phase = Phase.Battle;
            BeginTurn();
        }

        public bool EndTurn()
        {
            if (Phase != Phase.Battle) return false;
            foreach (var frame in EnemyTurn()) { }
            return true;
        }
    }
}
