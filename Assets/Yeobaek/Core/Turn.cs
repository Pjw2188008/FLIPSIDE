using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 적의 한 턴을 실행 순서대로 진행하고 단계마다 연출에 필요한 결과를 반환한다.
    public sealed partial class Battle
    {
        public Cell? EnemyPushPreview(Enemy enemy, Cell target) =>
            Blocked(target) ? null : PushDestination(enemy, enemy.At, target);

        private Cell? PushDestination(Enemy enemy, Cell from, Cell target)
        {
            if (enemy.Type.push <= 0 || from.side != target.side || from.Distance(target) != 1) return null;
            var to = target;
            for (int i = 0; i < enemy.Type.push; i++)
            {
                var next = to.Offset(target.x - from.x, target.y - from.y);
                if (!Free(next, enemy)) break;
                to = next;
            }
            return to == target ? (Cell?)null : to;
        }

        private Cell[] ExecutableTiles(Enemy e, Plan plan)
        {
            if (e.At != plan.At) return Array.Empty<Cell>();
            var attack = plan.Attack;
            if (attack.Resonance && ResonanceCancelled) return Array.Empty<Cell>();
            if (e.Boss) return BossAttackTiles(e, attack);
            string mode = attack.Style == "charge" ? "charge" : e.Type.Ai == "knight" ? "sweep" :
                e.Type.Ai == "tracker" && attack.Style == "pierce" ? "pulse" : "normal";
            var legal = new HashSet<Cell>(AttackOptions(e, e.At, mode, attack.Target).SelectMany(a => a.Tiles));
            return attack.Tiles.Where(legal.Contains).ToArray();
        }

        // 호출자가 다음 프레임을 요청할 때까지 진행을 멈춰 화면과 판정이 같은 순서를 따르게 한다.
        public IEnumerable<TurnFrame> EnemyTurn()
        {
            if (!CanPlay) yield break;
            // 적 연출 도중 종료하더라도 전체 적 턴을 재현할 수 있도록 먼저 기록한다.
            bool bossAttacked = false, bossHit = false;
            Commit(new CampaignCommand { kind = CampaignCommandKind.EndTurn });
            var queue = Alive.OrderByDescending(e => e.Commander).ToArray();
            twinsSplitEnemyTurn = queue.Count(enemy => enemy.Twin) > 1;
            var allies = new List<Plan>();
            trackerFallback = new HashSet<int>(queue.Where(e => e.Type.Ai == "tracker" && EnemyMoves(e, new HashSet<Cell>()).Mode == "pulse").Select(e => e.Id));
            Phase = Phase.Enemy;
            Events.Clear();
            Array.Clear(Dice, 0, Dice.Length);
            Log($"[TURN {Turn:00}] 턴 종료.");
            // End-of-player-turn positions stay reserved throughout enemy execution.
            reserved = queue.ToDictionary(e => e.Id, e => e.At);
            for (int index = 0; index < queue.Length; index++)
            {
                var enemy = queue[index];
                if (enemy.Hp <= 0 || enemy.Done) continue;
                activeEnemy = enemy.Id;
                if (enemy.Commander)
                {
                    foreach (var frame in ExecuteCommand(enemy, queue.Length)) yield return frame;
                    enemy.Done = true;
                    if (CheckResult()) yield break;
                    reserved = Alive.ToDictionary(e => e.Id, e => e.At);
                    continue;
                }
                var held = Reservations(enemy);
                var plan = enemy.Boss ? enemy.Intent : Decide(enemy, held, allies);
                if (Command?.id == "order" && orders.Remove(enemy) && plan.Attack != null)
                    plan.Attack.Damage += Command.attackBonus;
                allies.Add(plan);
                TurnFrame Frame(string kind, string action, Cell? at = null, Cell? from = null, Cell[] tiles = null, string style = null)
                    => new TurnFrame { Kind = kind, Action = action, Enemy = enemy, At = at, From = from, Tiles = tiles,
                        Style = style, Index = index + 1, Total = queue.Length };

                if (plan.Guard > 0)
                {
                    var recipient = plan.GuardTarget ?? enemy;
                    recipient.Shield = Math.Max(recipient.Shield, plan.Guard);
                    recipient.GuardExpires = Turn + 1;
                    Log($"{enemy.Type.name} · {recipient.Type.name} 보호막 {recipient.Shield}.");
                    yield return Frame("guard", recipient == enemy ? "방어 태세" : "아군 보호", recipient.At);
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
                        FinishPendingTears();
                        if (plan.Movement == "후퇴") enemy.LastRetreat = Turn;
                        bool flip = q.side != from.side;
                        yield return Frame(flip ? "flip" : "move", flip ? "이면 전환" : plan.Movement, q, from);
                        if (Layer(MapEffectKind.Tear) != null) Events.Clear();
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
                        var hit = LivingAllies.Where(a => tiles.Contains(a.At)).ToArray();
                        if (enemy.Boss)
                        {
                            bossAttacked = true;
                            bossHit |= hit.Length > 0;
                        }
                        Cell target = attack.Target.HasValue && tiles.Contains(attack.Target.Value) ? attack.Target.Value : tiles[tiles.Length - 1];
                        Cell from = enemy.MirrorBoss ? new Cell(target.side, enemy.At.x, enemy.At.y) : enemy.At;
                        yield return Frame("attack", attack.Name, target, from, tiles, attack.Style == "charge" ? "melee" : attack.Style);
                        Events.Clear();
                        if (attack.Stain)
                        {
                            foreach (var at in tiles.Where(q => !Blocked(q))) Map[at] = "stain";
                        }
                        if (hit.Length > 0)
                        {
                            var pressure = UniquePressure(hit.Select(ally => PressureVictim(ally, ally.At, attack.Damage))).ToArray();
                            foreach (var ally in hit)
                            {
                                HurtPlayer(ally, attack.Damage, $"{enemy.Type.name}의 {attack.Name}");
                                if (ally.Hp > 0 && enemy.Hp > 0 && ally.Counter > 0 &&
                                    (enemy.At.side == ally.At.side || enemy.MirrorBoss) && enemy.At.Distance(ally.At) == 1)
                                {
                                    var counterAt = new Cell(ally.At.side, enemy.At.x, enemy.At.y);
                                    var echo = PressureVictim(enemy, counterAt, ally.Counter);
                                    HurtEnemy(enemy, ally.Counter, counterAt, "반격");
                                    if (echo.unit != null) MapDamage(echo.unit, echo.at);
                                    ally.Counter = 0;
                                }
                                if (ally.Hp > 0 && PushDestination(enemy, enemy.At, ally.At) is Cell displaced)
                                {
                                    var origin = ally.At;
                                    ally.At = displaced;
                                    Emit("push", displaced, from: origin);
                                    VisitPageLink(ally);
                                }
                            }
                            foreach (var echo in pressure) MapDamage(echo.unit, echo.at);
                            FinishPendingTears();
                            yield return Frame("impact", "피해 정산", hit[0].At);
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
            foreach (var ally in LivingAllies.Where(a => TerrainAt(a.At) == "stain").ToArray())
            {
                HurtPlayer(ally, stainDamage, "잉크 번짐 지형");
                if (!LivingAllies.Any())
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
                    e.MirrorBoss && TerrainAt(e.At.Reverse) == "stain" ? e.At.Reverse : (Cell?)null;
                if (stain.HasValue) HurtEnemy(e, stainDamage, stain.Value, "잉크 번짐 지형", false);
            }
            bool blessing = Layer(MapEffectKind.Blessing) != null;
            if (blessing)
            {
                ExpireEnemyGuards();
                ClearAllyShields();
            }
            ResolveMapRound();
            if (!blessing) ExpireEnemyGuards();
            FinishPendingTears();
            if (Events.Count > 0)
            {
                yield return new TurnFrame { Kind = "settle", Action = "지형 피해 정산" };
                Events.Clear();
                if (CheckResult()) yield break;
            }
            if (!blessing) ClearAllyShields();
            if (Stage.goal == EncounterGoal.Survive && CheckResult(completedRound: true)) yield break;
            ResolveSummons();
            if (Events.Count > 0)
            {
                yield return new TurnFrame { Kind = "summon", Action = "양면 소환" };
                Events.Clear();
            }
            // 쌍둥이처럼 여러 보스가 공격해도 전원이 모든 패턴을 피해야 한다.
            EvadeFlip = TacticalPlay && bossAttacked && !bossHit;
            Phase = Phase.Battle;
            BeginTurn();
        }

        private void ExpireEnemyGuards()
        {
            foreach (var enemy in Enemies.Where(e => e.GuardExpires != 0 && e.GuardExpires <= Turn))
            {
                enemy.Shield = 0;
                enemy.GuardExpires = 0;
            }
        }

        private void ClearAllyShields()
        {
            foreach (var ally in party)
            {
                if (ally.Shield > 0) Log($"턴 정산으로 남은 보호막 {ally.Shield} 제거.");
                ally.Shield = 0;
            }
        }

        // 연출이 필요 없는 호출자도 EnemyTurn을 끝까지 순회해 동일한 턴 정산을 거친다.
        public bool EndTurn()
        {
            if (!CanPlay) return false;
            foreach (var frame in EnemyTurn()) { }
            return true;
        }
    }
}
