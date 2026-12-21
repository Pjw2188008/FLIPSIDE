using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 적의 이동과 공격 후보를 평가하고 플레이어에게 보여 줄 위협 범위를 구한다.
    public sealed partial class Battle
    {
        private class Charge
        {
            public Cell At, Front;
            public Cell[] Path;
        }

        private class Mobility
        {
            public string Mode = "normal";
            public List<Step> Walk = new List<Step>();
            public List<Charge> Charge = new List<Charge>();
            public Cell[] Cross = Array.Empty<Cell>();
        }

        public static bool AttackAfterMove(Enemy e) => e.Type.Ai != "eye" && !e.Boss;
        private static bool Piercing(Enemy e) => e.Type.CanPierce;
        private bool EnemyCell(Enemy e, Cell at, HashSet<Cell> held) => Free(at, e) && !held.Contains(at);

        private static Plan MakePlan(Cell origin, Cell[] path = null, Attack attack = null, int guard = 0, string movement = "접근")
            => new Plan { Origin = origin, Path = path ?? Array.Empty<Cell>(), Attack = attack, Guard = guard, Movement = movement };

        private static Attack MakeAttack(string name, int damage, IEnumerable<Cell> range, string style, Cell? target = null)
        {
            var tiles = range.ToArray();
            return new Attack { Name = name, Damage = damage, Tiles = tiles, Style = style,
                Target = target ?? (tiles.Length > 0 ? tiles[0] : (Cell?)null) };
        }

        private static double CrossOrder(Cell center, Cell q)
            => (Math.Atan2(q.x - center.x, center.y - q.y) + 2 * Math.PI) % (2 * Math.PI);

        private Attack BossAttack(Enemy e)
        {
            int phase = e.Hp * 100 <= e.Max * Rules.bossPhaseTwoPercent ? 2 : 1;
            if (phase != e.BossPhase)
            {
                e.BossPhase = phase;
                e.PatternIndex = 0;
                Log("[보스] 2페이즈 돌입.");
                Emit("phase", e.At);
            }
            var patterns = phase == 1 ? Rules.bossPhaseOne : Rules.bossPhaseTwo;
            string id = patterns[e.PatternIndex++ % patterns.Length];
            var pattern = Rules.bossPatterns.First(p => p.id == id);
            var at = (Hero.Hp > 0 ? Hero : Player).At;
            var both = BoardCells(0).Concat(BoardCells(1));
            // 양면 도형은 턴 시작 좌표를 양쪽에 투영해 고정한다. 이동·전환 후에는 다시 조준하지 않는다.
            var range = !string.IsNullOrEmpty(pattern.frontShape) && !string.IsNullOrEmpty(pattern.backShape)
                ? DualBossTiles(pattern, new Cell(0, at.x, at.y), new Cell(1, at.x, at.y))
                : (string.IsNullOrEmpty(pattern.shape) ? id : pattern.shape) switch
            {
                "row" => BoardCells(at.side).Where(q => q.y == at.y),
                "column" => BoardCells(at.side).Where(q => q.x == at.x),
                "crossLines" => both.Where(q => q.side == 0 ? q.y == at.y : q.x == at.x),
                "press" => both.Where(q => q.Distance(at) <= pattern.radius).OrderBy(q => q.side == at.side ? 0 : 1).ThenBy(q => q.Distance(at)).ThenBy(q => CrossOrder(at, q)),
                "collapse" when pattern.backShape == "diagonals" => both.Where(q => q.side == 0
                    ? q.x == pattern.center || q.y == pattern.center
                    : Math.Abs(q.x - pattern.center) == Math.Abs(q.y - pattern.center)),
                _ => both.Where(q => q.x == pattern.center || q.y == pattern.center)
            };
            var tiles = range.ToArray();
            var attack = MakeAttack(pattern.name, pattern.damage, tiles, tiles.Select(q => q.side).Distinct().Count() > 1 ? "pierce" : "boss", at);
            attack.Pattern = pattern;
            return attack;
        }

        public string BossWarning(Enemy e) => e?.Boss == true ? e.Intent?.Attack?.Name : null;
        public BossPattern ActiveBossPattern(Enemy e) => e?.Boss == true ? e.Intent?.Attack?.Pattern : null;
        public bool BossOpensFoldPassages => Phase == Phase.Battle && Alive.Any(e => ActiveBossPattern(e)?.opensFoldPassages == true);
        public bool BossCanBeInterrupted => !ResonanceCancelled &&
            Alive.Any(e => e.Boss && e.Intent?.Attack?.Resonance == true);
        public IEnumerable<(BossActionLock action, int side)> BossLocks => Phase == Phase.Battle
            ? Alive.Where(e => e.Boss).Select(e => e.Intent?.Attack)
                .Where(attack => attack?.Pattern != null && attack.Pattern.actionLock != BossActionLock.None && attack.LockedSide >= 0)
                .Select(attack => (attack.Pattern.actionLock, attack.LockedSide)).Distinct()
            : Enumerable.Empty<(BossActionLock, int)>();

        private bool BossBlocks(BossActionLock action, int side) => BossLocks.Contains((action, side));

        public int CollapseBonus(Enemy e) => e.Type.sharedBoss && e.ExposedTurn == Turn && Phase == Phase.Battle
            ? e.Type.stormExposureBonus : 0;

        public BossPattern SharedBossPattern(Enemy enemy)
        {
            return enemy.Type.sharedBoss ? enemy.Intent?.Attack?.Pattern : null;
        }

        public readonly struct EnemyActionPreview
        {
            public readonly int Steps, Damage, Guard, AttackFaces, LockedSide;
            public readonly BossActionLock Lock;
            public readonly bool Attacks, ChangesSide, Cancelled, ProtectsAlly;

            internal EnemyActionPreview(Plan plan, Cell[] tiles, bool cancelled)
            {
                Steps = plan.Path.Length;
                Attacks = plan.Attack != null;
                Damage = plan.Attack?.Damage ?? 0;
                Guard = plan.Guard;
                ProtectsAlly = plan.GuardTarget != null;
                AttackFaces = tiles.Aggregate(0, (mask, cell) => mask | (1 << cell.side));
                LockedSide = plan.Attack?.LockedSide ?? -1;
                Lock = plan.Attack?.Pattern?.actionLock ?? BossActionLock.None;
                ChangesSide = plan.At.side != plan.Origin.side;
                Cancelled = cancelled;
            }
        }

        public EnemyActionPreview? PreviewEnemyAction(Enemy enemy)
        {
            if (Phase != Phase.Battle || enemy == null || enemy.Hp <= 0) return null;
            var plan = enemy.Boss ? enemy.Intent : Decide(enemy, Reservations(enemy), new List<Plan>());
            if (plan == null) return null;
            var tiles = plan.Attack == null ? Array.Empty<Cell>() :
                enemy.Boss ? BossAttackTiles(enemy, plan.Attack) : plan.Attack.Tiles;
            return new EnemyActionPreview(plan, tiles, plan.Attack?.Resonance == true && ResonanceCancelled);
        }

        private Attack SharedBossAttack(Enemy boss)
        {
            var patterns = Chapter?.patterns;
            if (patterns == null || patterns.Length == 0) return null;
            var pattern = patterns[boss.PatternIndex++ % patterns.Length];
            var tiles = DualBossTiles(pattern, boss.At, boss.At.Reverse);
            return SetBossPattern(MakeAttack(pattern.name, pattern.damage, tiles, "pierce"), pattern, Player.At.side);
        }

        private int twinPattern, bossHitMask;
        private bool twinsSplitEnemyTurn;
        public bool ResonanceCancelled { get; private set; }

        private static Attack SetBossPattern(Attack attack, BossPattern pattern, int lockedSide)
        {
            attack.Pattern = pattern;
            attack.LockedSide = lockedSide;
            attack.Stain = pattern.shape == "stain";
            attack.Resonance = pattern.shape == "resonance" || pattern.interruptOnBothFaces;
            return attack;
        }

        // 쌍둥이 보스의 공격 예고를 함께 준비해 두 면의 패턴을 조율한다.
        private void PrepareTwinAttacks()
        {
            ResonanceCancelled = false;
            bossHitMask = 0;
            var twins = Alive.Where(e => e.Twin).ToArray();
            var patterns = Chapter?.patterns;
            if (twins.Length == 0 || patterns == null || patterns.Length == 0) return;
            var pattern = Enumerable.Range(0, patterns.Length)
                .Select(_ => patterns[twinPattern++ % patterns.Length])
                .FirstOrDefault(p => p.shape != "resonance" || twins.Length > 1);
            if (pattern == null) return;
            var front = twins.FirstOrDefault(twin => twin.At.side == 0)?.At ?? twins[0].At.Reverse;
            var back = twins.FirstOrDefault(twin => twin.At.side == 1)?.At ?? twins[0].At.Reverse;
            var tiles = DualBossTiles(pattern, front, back);
            foreach (var twin in twins)
            {
                twin.Intent = MakePlan(twin.At);
                int side = twin.At.side;
                int lockedSide = twins.Length == 1 || side == Player.At.side ? Player.At.side : -1;
                twin.Intent.Attack = SetBossPattern(MakeAttack(pattern.name, pattern.damage, tiles, "pierce"), pattern, lockedSide);
            }
        }

        public static string BossFaceShape(BossPattern pattern, int side)
        {
            var front = string.IsNullOrEmpty(pattern.frontShape) ? "rowBand" : pattern.frontShape;
            return side == 0 ? front : string.IsNullOrEmpty(pattern.backShape) || front == pattern.backShape
                ? front == "columnBand" ? "rowBand" : "columnBand"
                : pattern.backShape;
        }

        private Cell[] DualBossTiles(BossPattern pattern, Cell front, Cell back)
        {
            return BossFaceTiles(pattern, front).Concat(BossFaceTiles(pattern, back)).ToArray();
        }

        private IEnumerable<Cell> BossFaceTiles(BossPattern pattern, Cell origin)
        {
            int side = origin.side;
            var allies = LivingAllies.ToArray();
            var aim = pattern.shape switch
            {
                "cut" or "splitCut" => new Cell(side, Math.Max(0, Math.Min(Width - 1, pattern.backCenter)),
                    Math.Max(0, Math.Min(Height - 1, pattern.center))),
                "pressureBurst" => origin,
                "mirrorVeil" => allies.Where(ally => ally.At.side != side).OrderBy(ally => ally.At.Distance(origin))
                    .Select(ally => ally.At.Reverse).DefaultIfEmpty(origin).First(),
                _ => allies.Where(ally => ally.At.side == side).OrderBy(ally => ally.At.Distance(origin))
                    .Select(ally => ally.At).DefaultIfEmpty(origin).First()
            };
            var shape = BossFaceShape(pattern, side);
            int radius = Math.Max(2, pattern.radius);
            bool Attacks(Cell q)
            {
                int dx = Math.Abs(q.x - aim.x);
                int dy = Math.Abs(q.y - aim.y);
                return shape switch
                {
                    "rowBand" => dy <= 1,
                    "columnBand" => dx <= 1,
                    "cross" => Math.Min(dx, dy) == 0 && Math.Max(dx, dy) <= radius,
                    "wideCross" => Math.Min(dx, dy) <= 1 && Math.Max(dx, dy) <= radius,
                    "diamond" => dx + dy <= radius,
                    "diamondRing" => dx + dy == radius || dx + dy == radius - 1,
                    "square" => Math.Max(dx, dy) <= radius,
                    "squareRing" => Math.Max(dx, dy) == radius,
                    "diagonals" => Math.Abs(dx - dy) <= 1 && Math.Max(dx, dy) <= radius,
                    "checker" => q.Distance(aim) % 2 == 0 && Math.Max(dx, dy) <= radius,
                    "splitRows" => dy == 1 || dy == 2,
                    "splitColumns" => dx == 2 || dx == 3,
                    _ => false
                };
            }
            var threatened = new HashSet<Cell>(BoardCells(side).Where(Attacks));
            // A telegraph must allow a normal move when there is a passable route.
            foreach (var ally in allies.Where(ally => ally.At.side == side && threatened.Contains(ally.At)))
            {
                int move = Math.Max(2, Rules.Card("move")?.distance ?? 3);
                var exits = Points(ally.At, move).Where(step =>
                    Layer(MapEffectKind.Storm) is not MapLayer storm || !storm.Rules.allies || !storm.Forecast.Contains(step.At)).ToArray();
                if (exits.Length == 0 || exits.Any(step => !threatened.Contains(step.At))) continue;
                var opening = exits.OrderBy(step => Math.Abs(move - step.Distance)).ThenBy(step => step.At.y)
                    .ThenBy(step => step.At.x).First();
                threatened.Remove(opening.At);
            }
            return BoardCells(side).Where(threatened.Contains);
        }

        private Cell[] BossAttackTiles(Enemy boss, Attack attack)
        {
            bool split = Phase == Phase.Enemy ? twinsSplitEnemyTurn : Alive.Count(enemy => enemy.Twin) > 1;
            return boss.Twin && split ? attack.Tiles.Where(q => q.side == boss.At.side).ToArray() : attack.Tiles;
        }

        private void NoteBossHit(Enemy boss, Cell at)
        {
            if (boss.Twin) bossHitMask |= 1 << boss.At.side;
            else if (boss.Type.sharedBoss) bossHitMask |= 1 << at.side;
            if ((bossHitMask != 3 && (!boss.Twin || boss.Hp > 0)) || ResonanceCancelled ||
                !Enemies.Any(e => e.Boss && e.Intent?.Attack?.Resonance == true)) return;
            ResonanceCancelled = true;
            Log("공명 공격이 취소되었습니다.");
            Emit("resonanceCancelled", at);
        }

        private List<Charge> Charges(Enemy e, HashSet<Cell> held)
        {
            var choices = new List<Charge>();
            foreach (var d in Directions)
            {
                var path = Array.Empty<Cell>();
                for (int i = 0; i <= e.Type.charge; i++)
                {
                    var at = e.At.Offset(d.x, d.y, i);
                    if (i > 0 && !EnemyCell(e, at, held)) break;
                    if (i > 0) path = Append(path, at);
                    var front = at.Offset(d.x, d.y);
                    if (Contains(front) && !Blocked(front)) choices.Add(new Charge { At = at, Front = front, Path = path });
                }
            }
            return choices;
        }

        private IEnumerable<Attack> AttackOptions(Enemy e, Cell from, string mode = "normal", Cell? front = null, Cell? target = null)
        {
            var type = e.Type;
            if (mode == "charge")
            {
                if (front is Cell q && q.side == from.side && from.Distance(q) == 1 && !Blocked(q))
                    yield return MakeAttack("돌진 베기", type.damage, new[] { q }, "charge");
                yield break;
            }
            if (mode == "sweep") yield return MakeAttack("회전 베기", type.sweep, Around(from).Where(q => !Blocked(q)), "area");
            else if (mode == "pulse") yield return MakeAttack("관통 충격", type.pulse, Cross(from.Reverse), "pierce", from.Reverse);
            else if (type.pattern == "eye")
                yield return MakeAttack("관통 응시", type.damage, (target.HasValue ? new[] { target.Value } : BoardCells(0).Concat(BoardCells(1)))
                    .Where(q => from.Distance(q) <= type.range && (type.CanPierce || q.side == from.side)), "pierce");
            else if (type.pattern == "linkedArea")
                yield return MakeAttack("양면 인접 공격", type.damage,
                    Adjacent(from).Concat(type.CanPierce ? Adjacent(from.Reverse) : Array.Empty<Cell>()), "pierce", from);
            else if (type.pattern == "linkedLine")
            {
                foreach (var direction in Directions)
                {
                    var route = Line(from, direction, type.range)
                        .Concat(type.CanPierce ? Line(from.Reverse, direction, type.range) : Array.Empty<Cell>()).ToArray();
                    if (route.Length > 0) yield return MakeAttack("양면 직선 공격", type.damage, route, "pierce");
                }
            }
            else if (type.pattern == "line")
            {
                foreach (var direction in Directions)
                {
                    var route = Line(from, direction, type.range).ToArray();
                    if (route.Length > 0) yield return MakeAttack("직선 찌르기", type.damage, route, "line", route[route.Length - 1]);
                }
            }
            else if (type.pattern == "ranged")
                yield return MakeAttack("잉크 화살", type.damage, (target.HasValue ? new[] { target.Value } : BoardCells(from.side))
                    .Where(q => q.side == from.side && from.Distance(q) > 0 && from.Distance(q) <= type.range && !Blocked(q) && ClearRay(from, q)), "projectile");
            else if (type.pattern == "area")
                yield return MakeAttack("강타", type.damage, Around(from).Where(q => !Blocked(q)), "area", from);
            else yield return MakeAttack(type.Ai == "tracker" ? "그림자 베기" : "인접 공격", type.damage, Adjacent(from).Where(q => !Blocked(q)), "melee");
            if (!HasTerrainAttack || mode != "normal" || type.pattern is not ("melee" or "ranged")) yield break;
            int range = type.pattern == "melee" ? 1 : type.range;
            foreach (var q in (target.HasValue ? new[] { target.Value } : BoardCells(from.Reverse.side)).Where(q =>
                FoldAttack(from, q, range, enemy: true) || TearAttack(from, q, range, enemy: true)))
                yield return MakeAttack("종이 접힘", type.damage, new[] { q }, "melee", q);
        }

        private Attack Aim(Enemy e, Cell from, Cell at)
        {
            var attack = AttackOptions(e, from, target: at).FirstOrDefault(a => a.Tiles.Contains(at));
            if (attack != null && (attack.Style is "melee" or "projectile" || e.Type.pattern == "eye"))
            {
                attack.Tiles = new[] { at };
                attack.Target = at;
            }
            return attack;
        }

        private int separatedRounds, previousEnemyHp, previousTaken;
        private Enemy pursuer;
        public Enemy Pursuer => pursuer != null && pursuer.Hp > 0 &&
            !LivingAllies.Any(a => a.At.side == pursuer.At.side) ? pursuer : null;

        private void PreparePursuit()
        {
            // Only count completed rounds without HP loss. Keep the same pursuer for
            // previews and execution, even if another enemy moves closer mid-turn.
            var remaining = Alive.ToArray();
            int hp = remaining.Sum(e => e.Hp);
            bool separated = Rules.tactics.pursuitDelay > 0 && Chapter != null &&
                Stage.goal == EncounterGoal.DefeatAll && remaining.Length * 2 <= Stage.foes.Length &&
                !Enemies.Any(e => e.Boss) && remaining.Length > 0 &&
                remaining.All(e => e.At.side != Player.At.side) &&
                LivingAllies.All(a => a.At.side == Player.At.side);
            separatedRounds = separated && Turn > 1 && hp == previousEnemyHp && previousTaken == Stats.Taken
                ? separatedRounds + 1 : 0;
            previousEnemyHp = hp;
            previousTaken = Stats.Taken;
            pursuer = null;
            if (!separated || separatedRounds < Rules.tactics.pursuitDelay) return;
            pursuer = remaining.Where(e => !e.Type.CanCross && e.Type.movement > 0)
                .OrderByDescending(e => Free(e.At.Reverse))
                .ThenBy(e => LivingAllies.Min(a => a.At.Distance(e.At)))
                .ThenBy(e => e.Id).FirstOrDefault();
        }

        private Mobility EnemyMoves(Enemy e, HashSet<Cell> held)
        {
            var result = new Mobility();
            bool pursuing = e == Pursuer;
            if (!pursuing && e.Type.Ai == "knight")
            {
                result.Mode = ((Turn - 1) % 3) switch { 0 => "charge", 1 => "guard", _ => "sweep" };
                if (result.Mode == "charge") result.Charge = Charges(e, held);
                return result;
            }
            if (e.Type.Ai == "tracker" && e.Type.CanPierce && Turn % 3 == 0) { result.Mode = "pulse"; return result; }
            var steps = Points(e.At, e.Type.movement, e, held);
            if (!pursuing && (!e.Type.CanCross || LivingAllies.Any(a => a.At.side == e.At.side)))
            {
                result.Walk = steps;
                return result;
            }
            result.Mode = "cross";
            bool CanCross(Cell q) => EnemyCell(e, q.Reverse, held);
            if (CanCross(e.At)) { result.Cross = new[] { e.At.Reverse }; return result; }
            var goals = BoardCells(e.At.side).Where(q => EnemyCell(e, q, held) && CanCross(q));
            var cost = Distances(e, goals, held);
            result.Walk = steps.Where(s => cost(s.At) < cost(e.At))
                .OrderBy(s => cost(s.At)).ThenBy(s => LivingAllies.Min(a => s.At.Distance(a.At))).ToList();
            if (result.Walk.Count == 0 && e.Type.Ai == "tracker" && e.Type.CanPierce && (Phase != Phase.Enemy || trackerFallback.Contains(e.Id)))
                result.Mode = "pulse";
            return result;
        }

        private HashSet<Cell> Reservations(Enemy e)
        {
            return reserved == null ? new HashSet<Cell>() :
                new HashSet<Cell>(reserved.Where(kv => kv.Key != e.Id).Select(kv => kv.Value));
        }

        // 현재 공격할 수 있는 칸과 이동 후 닿는 칸을 구분해 적 정보 화면에 전달한다.
        public Danger EnemyRanges(Enemy e)
        {
            var result = new Danger();
            if (e.Hp == 0 || Phase == Phase.Enemy && (e.Id == activeEnemy || e.Done)) return result;
            if (e.Boss)
            {
                var attack = e.Intent?.Attack;
                if (attack?.Resonance == true && ResonanceCancelled) return result;
                result.Now = result.After = attack == null ? Array.Empty<Cell>() : BossAttackTiles(e, attack);
                result.Piercing = attack?.Style == "pierce";
                return result;
            }
            var moves = EnemyMoves(e, Reservations(e));
            result.Walk = moves.Walk.ToArray();
            result.Charge = moves.Charge.Where(c => c.Path.Length > 0).Select(c => new Step { At = c.At, Path = c.Path }).ToArray();
            result.Cross = moves.Cross;
            IEnumerable<Cell> Reach(Cell from, string mode = "normal") => AttackOptions(e, from, mode).SelectMany(a => a.Tiles);
            result.Now = (moves.Mode switch
            {
                "guard" or "cross" => Array.Empty<Cell>(),
                "charge" => moves.Charge.Where(c => c.Path.Length == 0).Select(c => c.Front),
                _ => Reach(e.At, moves.Mode)
            }).Distinct().ToArray();
            var after = moves.Mode switch
            {
                "charge" => moves.Charge.Select(c => c.Front),
                "normal" when AttackAfterMove(e) => moves.Walk.SelectMany(s => Reach(s.At)),
                _ => Array.Empty<Cell>()
            };
            result.After = result.Now.Concat(after).Distinct().ToArray();
            result.Piercing = Piercing(e);
            return result;
        }

        private Func<Cell, int> Distances(Enemy e, IEnumerable<Cell> goals, HashSet<Cell> held)
        {
            var distances = new Dictionary<Cell, int>();
            var queue = new Queue<Cell>();
            foreach (var at in goals)
                if (distances.TryAdd(at, 0)) queue.Enqueue(at);
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                foreach (var next in Adjacent(at))
                    if (EnemyCell(e, next, held) && distances.TryAdd(next, distances[at] + 1)) queue.Enqueue(next);
            }
            return at => distances.TryGetValue(at, out int cost) ? cost : int.MaxValue;
        }

        private Plan Patrol(Enemy e, List<Step> steps)
        {
            var at = e.At;
            if (e.Type.pattern is "ranged" or "area") return MakePlan(at);
            int offset = (Turn + e.Id) % Directions.Length;
            var route = Enumerable.Range(0, Directions.Length).Select(i => Directions[(i + offset) % Directions.Length])
                .Select(d => at.Offset(d.x, d.y))
                .Where(q => steps.Any(s => s.Distance == 1 && s.At == q) && q.Distance(e.Home) <= 2)
                .OrderBy(EnemyMapPreference)
                .ThenBy(q => e.Type.pattern == "line" ? Math.Min(Math.Abs(q.x - e.Home.x), Math.Abs(q.y - e.Home.y)) : 0)
                .Take(1).ToArray();
            return MakePlan(at, route, movement: "순찰");
        }

        private Plan Decide(Enemy e, HashSet<Cell> held, List<Plan> allies)
        {
            if (MapEffect != null || Chapter != null || Party.Count > 1) return DecideAgainstParty(e, held);
            var at = e.At;
            var hero = Player.At;
            var moves = EnemyMoves(e, held);
            switch (moves.Mode)
            {
                case "guard": return MakePlan(at, guard: e.Type.shield);
                case "sweep":
                case "pulse": return MakePlan(at, attack: AttackOptions(e, at, moves.Mode).First());
                case "charge":
                    var direction = Directions[(Turn + e.Id) % 4];
                    var aim = at.side == hero.side ? hero : at.Offset(direction.x, direction.y, e.Type.charge);
                    var charge = moves.Charge.OrderBy(c => c.Front.Distance(aim)).ThenBy(c => c.Path.Length).FirstOrDefault();
                    return charge == null ? MakePlan(at) : MakePlan(at, charge.Path,
                        AttackOptions(e, charge.At, "charge", charge.Front).FirstOrDefault(), movement: "돌진");
                case "cross":
                    return moves.Cross.Length > 0 ? MakePlan(at, moves.Cross, movement: "이면 추적") :
                        MakePlan(at, moves.Walk.FirstOrDefault()?.Path, movement: "전환 지점 확보");
            }
            if (e.Type.Ai == "eye") return MakePlan(at, attack: Aim(e, at, hero));
            if (at.side != hero.side) return Patrol(e, moves.Walk);

            var current = Aim(e, at, hero);
            bool archer = e.Type.pattern == "ranged";
            if (current != null && (!archer || at.Distance(hero) >= 2 || e.LastRetreat == Turn - 1))
                return MakePlan(at, attack: current);
            int Sector(Cell q) => Math.Abs(q.x - hero.x) > Math.Abs(q.y - hero.y) ?
                (q.x > hero.x ? 0 : 1) : (q.y > hero.y ? 2 : 3);
            int Crowd(Cell q) => allies.Count(i => i.At.side == hero.side && i.Attack != null && Sector(i.At) == Sector(q));
            int Risk(Cell q) => TerrainAt(q) == "stain" ? 1 : 0;
            var firing = moves.Walk.Select(s => (step: s, attack: Aim(e, s.At, hero)))
                .Where(s => s.attack != null && (!archer || s.step.At.Distance(hero) >= 2))
                .OrderBy(s => Risk(s.step.At)).ThenBy(s => Crowd(s.step.At)).ThenBy(s => s.step.Distance)
                .ThenBy(s => archer ? Math.Abs(s.step.At.Distance(hero) - 3) : 0).FirstOrDefault();
            if (firing.attack != null) return MakePlan(at, firing.step.Path, firing.attack, movement: current != null ? "후퇴" : "접근");
            if (current != null) return MakePlan(at, attack: current);
            var goals = BoardCells(at.side).Where(q => EnemyCell(e, q, held) && Aim(e, q, hero) != null && (!archer || q.Distance(hero) >= 2));
            var cost = Distances(e, goals, held);
            var approach = moves.Walk.Where(s => cost(s.At) < cost(at)).OrderBy(s => cost(s.At))
                .ThenBy(s => Risk(s.At)).ThenBy(s => Crowd(s.At)).ThenBy(s => s.Distance).FirstOrDefault();
            return approach == null ? MakePlan(at) : MakePlan(at, approach.Path, movement: "공격 위치 확보");
        }

        // 각 생존 아군을 대상으로 행동 후보를 비교해 이번에 수행할 계획을 선택한다.
        private Plan DecideAgainstParty(Enemy enemy, HashSet<Cell> held)
        {
            var at = enemy.At;
            var moves = EnemyMoves(enemy, held);
            var targets = LivingAllies.ToArray();
            int Hits(Attack attack) => targets.Count(a => attack.Tiles.Contains(a.At));
            int Damage(Attack attack)
            {
                var hit = targets.Where(a => attack.Tiles.Contains(a.At)).ToArray();
                int direct = hit.Sum(a => Math.Min(a.Hp, Math.Max(0, attack.Damage - a.Shield)));
                if (Layer(MapEffectKind.Pressure) is not MapLayer pressure) return direct;
                return direct + UniquePressure(hit.Select(a => PressureVictim(a, a.At, attack.Damage)))
                    .Sum(echo => Math.Min(echo.unit.Hp, Math.Max(0, pressure.Rules.damage - echo.unit.Shield)) * (echo.unit is Ally ? 1 : -1));
            }
            IEnumerable<Attack> Options(Cell q) =>
                enemy.Type.pattern is "eye" or "ranged" || enemy.Type.pattern == "melee"
                    ? targets.Select(a => Aim(enemy, q, a.At)).Where(a => a != null)
                    : AttackOptions(enemy, q);
            int PressureTargets(Attack attack) => enemy.Type.preferPressureEcho ? UniquePressure(targets
                .Where(a => attack.Tiles.Contains(a.At)).Select(a => PressureVictim(a, a.At, attack.Damage)))
                .Count(echo => echo.unit is Ally) : 0;
            bool Hazard(Cell q) => Layer(MapEffectKind.Ink)?.Active.Contains(q) == true ||
                Layer(MapEffectKind.Storm)?.Forecast.Contains(q) == true || Layer(MapEffectKind.Tear)?.Forecast.Contains(q) == true;
            bool CanHunt() => enemy.Type.push > 0 && (Layer(MapEffectKind.Ink) != null || enemy.Type.Ai == "raider");
            bool Linked(Cell from, Attack a) => enemy.Type.Ai == "foldHunter" && a.Target?.side != from.side;
            int Watch(Cell from) => enemy.Type.Ai == "watcher" ? targets.Sum(a => Adjacent(a.At)
                .Count(q => !Blocked(q) && !Hazard(q) && from.Distance(q) <= enemy.Type.range)) : 0;
            bool PushIntoDanger(Cell from, Attack attack) => CanHunt() &&
                targets.Any(a => attack.Tiles.Contains(a.At) && PushDestination(enemy, from, a.At) is Cell destination &&
                    Hazard(destination));
            Attack Best(Cell q) => Options(q).Where(a => Hits(a) > 0)
                .OrderByDescending(a => Linked(q, a)).ThenByDescending(Hits).ThenByDescending(PressureTargets).ThenByDescending(a => PushIntoDanger(q, a))
                .ThenByDescending(Damage).ThenBy(a => q.Distance(a.Target ?? q)).FirstOrDefault();

            if (moves.Mode == "guard") return MakePlan(at, guard: enemy.Type.shield);
            if (moves.Mode is "sweep" or "pulse") return MakePlan(at, attack: AttackOptions(enemy, at, moves.Mode).First());
            if (moves.Mode == "cross")
            {
                if (enemy != Pursuer && HasTerrainAttack && Best(at) is Attack linked)
                    return MakePlan(at, attack: linked);
                return moves.Cross.Length > 0 ? MakePlan(at, moves.Cross, movement: "이면 추적") :
                    MakePlan(at, moves.Walk.OrderBy(s => EnemyMapPreference(s.At)).FirstOrDefault()?.Path, movement: "전환 지점 확보");
            }
            if (moves.Mode == "charge")
            {
                var charge = moves.Charge.OrderBy(c => targets.Min(a => c.Front.Distance(a.At) + (a.At.side == c.Front.side ? 0 : Width)))
                    .ThenBy(c => EnemyMapPreference(c.At))
                    .ThenBy(c => c.Path.Length).FirstOrDefault();
                return charge == null ? MakePlan(at) : MakePlan(at, charge.Path,
                    AttackOptions(enemy, charge.At, "charge", charge.Front).FirstOrDefault(), movement: "돌진");
            }
            var current = Best(at);
            if (current == null && enemy.Type.supportShield > 0)
            {
                var ally = Alive.Where(other => other != enemy && other.At.side == at.side &&
                    other.Shield < enemy.Type.supportShield && at.Distance(other.At) <= enemy.Type.supportRange)
                    .OrderBy(other => other.Hp).ThenBy(other => other.Id).FirstOrDefault();
                if (ally != null)
                {
                    var support = MakePlan(at, guard: enemy.Type.supportShield);
                    support.GuardTarget = ally;
                    return support;
                }
            }
            bool seekEcho = current != null && enemy.Type.preferPressureEcho && Layer(MapEffectKind.Pressure) != null &&
                PressureTargets(current) == 0;
            bool seekPush = current != null && CanHunt() && !PushIntoDanger(at, current);
            bool seekFold = current != null && enemy.Type.Ai == "foldHunter" && !Linked(at, current);
            bool seekWatch = current != null && enemy.Type.Ai == "watcher";
            if (!AttackAfterMove(enemy) || current != null && !seekPush && !seekEcho && !seekFold && !seekWatch) return MakePlan(at, attack: current);
            var firing = moves.Walk.Select(s => (step: s, attack: Best(s.At))).Where(x => x.attack != null)
                .Where(x => current == null || seekFold && Linked(x.step.At, x.attack) ||
                    seekWatch && Watch(x.step.At) > Watch(at) || seekPush && PushIntoDanger(x.step.At, x.attack) || seekEcho && PressureTargets(x.attack) > 0)
                .OrderByDescending(x => Linked(x.step.At, x.attack)).ThenByDescending(x => Watch(x.step.At)).ThenByDescending(x => Hits(x.attack)).ThenByDescending(x => PressureTargets(x.attack))
                .ThenByDescending(x => PushIntoDanger(x.step.At, x.attack)).ThenByDescending(x => Damage(x.attack))
                .ThenBy(x => EnemyMapPreference(x.step.At))
                .ThenBy(x => TerrainAt(x.step.At) == "stain").ThenBy(x => x.step.Distance).FirstOrDefault();
            if (firing.attack != null) return MakePlan(at, firing.step.Path, firing.attack);
            if (current != null) return MakePlan(at, attack: current);
            var goals = BoardCells(at.side).Where(q => EnemyCell(enemy, q, held) && Best(q) != null);
            var cost = Distances(enemy, goals, held);
            var approach = moves.Walk.Where(s => cost(s.At) < cost(at)).OrderBy(s => cost(s.At))
                .ThenBy(s => EnemyMapPreference(s.At))
                .ThenBy(s => TerrainAt(s.At) == "stain").ThenBy(s => s.Distance).FirstOrDefault();
            return approach == null ? Patrol(enemy, moves.Walk) : MakePlan(at, approach.Path, movement: "공격 위치 확보");
        }
    }
}
