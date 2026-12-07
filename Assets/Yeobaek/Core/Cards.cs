using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    public sealed partial class Battle
    {
        public int MoveDistance(Card card, int die)
            => (card.id == "move" && die == 1 && Has("stride") ? Value("stride") : Card.Amount(card.distance, die))
                + (Has("lightStep") ? Value("lightStep") : 0);

        public int FreeMoveDistance => Math.Max(0, Rules.tactics.freeMoveDistance) + (Has("lightStep") ? Value("lightStep") : 0);

        public string TearError()
        {
            if (Phase != Phase.Battle || TerrainAt(Player.At) != "tear") return "찢어진 종이 위에서 사용할 수 있습니다.";
            if (FlipRestriction.Length > 0) return FlipRestriction;
            return tearUsed ? "이번 턴에 이미 찢어진 종이를 통과했습니다." : ReverseBlocker;
        }

        public bool Tear()
        {
            if (TearError().Length > 0) return false;
            Events.Clear();
            tearUsed = true;
            Log("찢어진 종이를 통과했습니다.");
            Flip(Player.At.Reverse);
            return true;
        }

        private void Flip(Cell to)
        {
            var old = Player.At;
            Player.At = to;
            Stats.Flips++;
            switched = true;
            lastFlip = Turn;
            flipsThisTurn++;
            Log($"양면 전환 · {old} → {to}.");
            Emit("flip", to, from: old);
            if (!foldRewarded && TerrainAt(old) == "fold")
            {
                foldRewarded = true;
                GainShield(Rules.Terrain("fold").value);
            }
            if (Has("otherGuard")) { Aug("otherGuard", $"보호막 +{Value("otherGuard")}"); GainShield(Value("otherGuard")); }
            if (Has("bleed")) { bleed = true; Aug("bleed", $"다음 공격 피해 +{Value("bleed")}"); }
        }

        private void HurtPlayer(int amount, string source)
        {
            int absorbed = Math.Min(Player.Shield, amount);
            int lost = Math.Min(Player.Hp, amount - absorbed);
            Player.Shield -= absorbed;
            Player.Hp -= lost;
            Stats.Taken += lost;
            Log($"{source} · 보호막 흡수 {absorbed}, 체력 감소 {lost}.");
            if (absorbed > 0) Emit("absorb", Player.At, absorbed);
            if (lost > 0) Emit("damage", Player.At, lost);
        }

        private void HurtEnemy(Enemy enemy, int amount, Cell at, string source, bool count = true)
        {
            int absorbed = Math.Min(enemy.Shield, amount);
            int lost = Math.Min(enemy.Hp, amount - absorbed);
            enemy.Shield -= absorbed;
            enemy.Hp -= lost;
            if (count) Stats.Dealt += lost;
            Log($"{source} · {enemy.Type.name} 보호막 흡수 {absorbed}, 체력 감소 {lost}.");
            if (absorbed > 0) Emit("absorb", at, absorbed);
            if (lost > 0) Emit("damage", at, lost);
            if (enemy.Hp == 0)
            {
                Stats.Kills++;
                Log($"{enemy.Type.name} 처치.");
                Emit("erase", at, detail: enemy.Type.id);
            }
        }

        private Hit PreviewHit(Card card, int die, bool pierce, Enemy enemy, Cell at)
        {
            bool low = enemy.Hp <= enemy.Max / 2;
            int baseDamage = pierce ? Math.Max(1, die / 2) :
                card.id == "finish" && low ? card.finishDamage : Rules.tactics.Damage(card, die);
            int weakness = enemy.Boss && at.side == (Turn % 2 == 1 ? 0 : 1) ? Rules.bossWeakness : 0;
            var hit = new Hit { Enemy = enemy, At = at, Base = baseDamage, Weakness = weakness };
            void Add(string id, bool applies)
            {
                if (applies && Has(id)) hit.Bonuses.Add((id, Value(id)));
            }
            Add("nib", true);
            Add("pressure", die == 6);
            Add("opening", first);
            Add("execute", low);
            Add("momentum", momentum);
            Add("bleed", bleed);
            Add("deep", at.side != Player.At.side);
            hit.Total = baseDamage + weakness + hit.Bonuses.Sum(b => b.value);
            hit.Absorbed = Math.Min(enemy.Shield, hit.Total);
            hit.Lost = Math.Min(enemy.Hp, hit.Total - hit.Absorbed);
            return hit;
        }

        private void DescribeAttack(ActionPreview preview)
        {
            var card = preview.Card;
            var at = Player.At;
            void Add(Cell[] tiles, Cell target)
            {
                preview.Range.AddRange(tiles);
                var hits = new List<Hit>();
                foreach (var q in tiles)
                {
                    var enemy = FoeAt(q);
                    if (enemy == null) continue;
                    var hit = PreviewHit(card, preview.Die, preview.Pierce, enemy, q);
                    int index = hits.FindIndex(h => h.Enemy == enemy);
                    if (index < 0) hits.Add(hit);
                    else if (hit.Total > hits[index].Total) hits[index] = hit;
                }
                if (hits.Count > 0) preview.Options.Add(new Target { At = target, Tiles = tiles, Hits = hits });
            }
            if (preview.Pierce)
            {
                preview.Range.Clear();
                foreach (var q in Cross(at.Reverse)) Add(new[] { q }, q);
            }
            else if (card.id == "spin") Add(Around(at).ToArray(), at);
            else if (card.id == "ink") Add(Adjacent(at).Concat(Adjacent(at.Reverse)).ToArray(), at);
            else if (card.id == "slash")
            {
                foreach (var direction in Directions)
                {
                    var route = Line(at, direction, card.range).ToArray();
                    if (route.Length > 0) Add(route, route[0]);
                }
            }
            else if (card.id == "pierce") Add(new[] { at.Reverse }, at.Reverse);
            else foreach (var q in Cells(at.side))
                if (at.Distance(q) > 0 && at.Distance(q) <= card.range && ClearRay(at, q)) Add(new[] { q }, q);
        }

        private IEnumerable<Step> MoveOptions(Card card, int distance)
        {
            var at = Player.At;
            if (card.id == "leap")
                return Cells(at.side).Where(q => at.Distance(q) <= distance && Free(q))
                    .Select(q => new Step { At = q, Path = new[] { q } });
            if (card.id == "rush")
                return Directions.SelectMany(d => Line(at, d, distance).TakeWhile(q => Free(q))
                    .Select((q, index) => new Step { At = q, Path = Enumerable.Range(1, index + 1)
                        .Select(n => at.Offset(d.x, d.y, n)).ToArray() }));
            return Points(at, distance).Where(s => card.id != "pursue" || Adjacent(s.At).Any(q => FoeAt(q) != null));
        }

        public string ConditionName(Card card) => card.id == "flip"
            ? Rules.tactics.FlipMinimum == 1 ? "모든 숫자" : $"{Rules.tactics.FlipMinimum} 이상"
            : card.ConditionName;

        public ActionPreview Describe(string id, int index, bool pierce = false, bool freeMove = false)
        {
            var card = Rules.Card(id);
            int die = !freeMove && index >= 0 && index < Dice.Length ? Dice[index] : 0;
            var preview = new ActionPreview { Card = card, Die = die, Pierce = id == "attack" && pierce, FreeMove = freeMove };
            ActionPreview Fail(string reason) { preview.Reason = reason; return preview; }
            var at = Player.At;
            if (preview.Pierce) preview.Range.AddRange(Cross(at.Reverse));
            if (Phase != Phase.Battle || card == null || !Loadout.Contains(id)) return Fail("장착된 카드를 선택하세요.");
            if (card.cross && FlipRestriction.Length > 0) return Fail(FlipRestriction);
            if (TurnUsesExhausted(card)) return Fail("이번 턴 사용 한도에 도달했습니다.");
            if (card.usesPerBattle > 0 && CountUses(battleUses, id) >= card.usesPerBattle) return Fail($"이미 이 전투에서 {card.name} 사용 한도에 도달했습니다.");
            if (id == "flip" && ReverseBlocker.Length > 0)
            {
                preview.Blocked.Add(at.Reverse);
                return Fail(ReverseBlocker);
            }
            if (freeMove)
            {
                if (id != "move" || !Rules.tactics.freeMove) return Fail("무료 이동을 사용할 수 없습니다.");
            }
            else
            {
                if (die == 0) return Fail("미사용 주사위를 선택하세요.");
                if (id == "flip" ? die < Rules.tactics.FlipMinimum : !card.Accepts(die))
                    return Fail($"필요 눈금 · {ConditionName(card)}");
            }
            preview.Free = card.cross && Has("lightPage");
            if (card.shield != 0)
            {
                int bonus = card.type == "guard" && Has("film") ? Value("film") : 0;
                preview.Shield = Math.Min(Player.Max - Player.Shield, Rules.tactics.Shield(card, die) + bonus);
            }
            if (card.heal != 0) preview.Heal = Math.Min(Player.Max - Player.Hp, card.heal);
            if (card.damage != 0 || preview.Pierce)
            {
                if (id == "shadow" && !switched) return Fail("이번 턴에 먼저 양면을 전환하세요.");
                DescribeAttack(preview);
            }
            else if (card.cross)
            {
                var to = at.Reverse;
                var enemy = FoeAt(to);
                if (id == "swap")
                {
                    if (enemy != null && !enemy.Boss) preview.Options.Add(new Target { At = to, Swap = enemy });
                    else
                    {
                        preview.Blocked.Add(to);
                        return Fail(enemy != null ? "고정형 보스와 교환할 수 없습니다." : "대응 좌표에 교환할 적이 없습니다.");
                    }
                }
                else
                {
                    var candidates = id == "sideLeap" ? Cross(to) : new[] { to };
                    foreach (var q in candidates)
                        if (Free(q)) preview.Options.Add(new Target { At = q });
                        else preview.Blocked.Add(q);
                    if (preview.Options.Count == 0)
                        return Fail($"전환 위치 차단 · {to}에 {(enemy != null ? "적" : "장애물")}이 있습니다.");
                }
            }
            else if (card.type == "move")
            {
                preview.MaxDistance = freeMove
                    ? FreeMoveDistance
                    : MoveDistance(card, die);
                preview.Options.AddRange(MoveOptions(card, preview.MaxDistance)
                    .Select(s => new Target { At = s.At, Path = s.Path }));
            }
            else if (id is "raise" or "invert")
            {
                for (int i = 0; i < Dice.Length; i++)
                    if (i != index && Dice[i] > 0)
                        preview.Options.Add(new Target { Die = i, Value = id == "raise" ? Math.Min(Dice[i] + 2, 6) : 7 - Dice[i] });
            }
            else if (id == "erase")
            {
                preview.Options.AddRange(Cells(at.side).Where(q => at.Distance(q) <= card.range &&
                    (TerrainAt(q) is "linked" or "erasable") && ClearRay(at, q)).Select(q => new Target { At = q }));
            }
            else preview.Options.Add(new Target());
            return preview.Options.Count == 0 ? Fail("현재 사용할 수 있는 대상이 없습니다.") : preview;
        }

        public bool Use(string id, int index, int choice = 0, bool pierce = false, bool freeMove = false)
        {
            var preview = Describe(id, index, pierce, freeMove);
            if (preview.Reason.Length > 0 || choice < 0 || choice >= preview.Options.Count) return false;
            var target = preview.Options[choice];
            var card = preview.Card;
            int die = preview.Die;
            Events.Clear();
            Used.Add(id);
            turnUses[id] = CountUses(turnUses, id) + 1;
            battleUses[id] = CountUses(battleUses, id) + 1;
            Stats.Cards[id] = Stats.Cards.TryGetValue(id, out int count) ? count + 1 : 1;
            if (preview.Free) Aug("lightPage", "주사위 유지");
            else if (!freeMove) { Dice[index] = 0; Stats.Dice++; }
            if (freeMove) Log($"[플레이어] 주사위 없이 {card.name} 사용.");
            else Log($"[플레이어] 주사위 {die}로 {card.name}{(preview.Pierce ? " · 양면 관통" : "")} 사용{(preview.Free ? " · 주사위 유지" : "")}.");
            if (target.Hits != null)
            {
                string style = preview.Pierce || id is "pierce" or "ink" ? "pierce" :
                    id == "throw" ? "projectile" : id == "slash" ? "line" : id == "spin" ? "area" : "melee";
                Emit("attack", target.At, detail: style, from: Player.At, tiles: target.Tiles);
                foreach (var hit in target.Hits)
                {
                    foreach (var bonus in hit.Bonuses) Aug(bonus.id, $"피해 +{bonus.value}");
                    HurtEnemy(hit.Enemy, hit.Total, hit.At, $"{card.name} · 피해 {hit.Total}");
                    if (id != "push" || hit.Enemy.Hp <= 0 || hit.Enemy.Boss) continue;
                    var to = hit.At.Offset(hit.At.x - Player.At.x, hit.At.y - Player.At.y);
                    if (Free(to))
                    {
                        hit.Enemy.At = to;
                        Log($"{hit.Enemy.Type.name}을 {to}로 밀쳤습니다.");
                        Emit("push", to, from: hit.At, detail: hit.Enemy.Type.id);
                    }
                }
                first = momentum = bleed = false;
            }
            else if (card.cross)
            {
                if (target.Swap != null) target.Swap.At = Player.At;
                Flip(target.At.Value);
            }
            else if (card.type == "move")
            {
                var from = Player.At;
                Player.At = target.At.Value;
                Log($"이동 · {from} → {Player.At}.");
                Emit("move", Player.At, from: from, tiles: target.Path);
                if (id == "move" && die == 1 && Has("stride")) Aug("stride", $"기본 이동 {Value("stride")}칸");
                if (Has("lightStep")) Aug("lightStep", $"최대 이동 거리 +{Value("lightStep")}");
                if (Has("movingGuard")) { Aug("movingGuard", $"보호막 +{Value("movingGuard")}"); GainShield(Value("movingGuard")); }
                if (Has("momentum")) { momentum = true; Aug("momentum", $"다음 공격 피해 +{Value("momentum")}"); }
            }
            else if (id == "heal") Heal(card.heal);
            else if (id == "reroll") { Dice[index] = Roll(); Log($"재굴림 결과 {Dice[index]}."); Emit("roll"); }
            else if (id is "raise" or "invert")
            {
                Log($"다른 주사위 변경 · {Dice[target.Die]} → {target.Value}.");
                Dice[target.Die] = target.Value;
            }
            else if (id == "erase")
            {
                var q = target.At.Value;
                bool linked = TerrainAt(q) == "linked";
                Map.Remove(q);
                Emit("erase", q);
                if (linked && TerrainAt(q.Reverse) == "linked")
                {
                    Map.Remove(q.Reverse);
                    Emit("erase", q.Reverse);
                }
                Log($"{q}의 장애물을 지웠습니다{(linked ? " · 연결 장애물도 제거." : ".")}");
            }
            if (card.shield != 0)
            {
                int bonus = card.type == "guard" && Has("film") ? Value("film") : 0;
                if (bonus > 0) Aug("film", $"보호막 +{bonus}");
                GainShield(Rules.tactics.Shield(card, die) + bonus);
            }
            if (id == "counter") counter = true;
            CheckResult();
            return true;
        }
    }
}
