using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 지도 효과마다 예고 칸, 발동 시점, 적용 중인 칸을 별도로 추적한다.
    public enum MapEffectKind { Ink, Fold, Tear, Pressure, Storm, Blessing }

    /// <summary>지도 효과를 예고, 적용, 제거 대기, 제거 상태로 나눈다.</summary>
    public enum MapMark { Active, Forecast, Pending, Removed }

    /// <summary>한 번의 지도 효과가 함께 적용되는 칸 묶음이다.</summary>
    [Serializable] public sealed class MapZone { public Cell[] cells = Array.Empty<Cell>(); }

    /// <summary>효과가 적용될 면과 행 또는 열을 지정한다.</summary>
    [Serializable] public sealed class MapLine { public int side, index; public bool column; }

    /// <summary>효과의 공통 설정에 페이지별 배치를 결합한다.</summary>
    [Serializable]
    public sealed class MapEffectRules
    {
        public MapEffectKind kind;
        public string title, summary, details;
        public int interval = 3, damage, shield, maxPerFace, cellsPerFace;
        public bool allies = true, enemies = true;
        public bool foldPassage;
        public int tearAttackReach;
        public MapZone[] zones = Array.Empty<MapZone>();
        public MapLine[] lines = Array.Empty<MapLine>();
        public Cell[] protectedCells = Array.Empty<Cell>();

        public MapEffectRules WithLayout(MapZone[] pageZones, MapLine[] pageLines)
        {
            var copy = (MapEffectRules)MemberwiseClone();
            if (pageZones.Length > 0) copy.zones = pageZones;
            if (pageLines.Length > 0) copy.lines = pageLines;
            return copy;
        }
    }

    public sealed partial class Battle
    {
        public sealed class MapLayer
        {
            public MapEffectRules Rules { get; }
            internal readonly HashSet<Cell> Active = new HashSet<Cell>(), Forecast = new HashSet<Cell>();
            internal int Zone;
            internal int Interval => Math.Max(1, Rules.interval);
            internal MapLayer(MapEffectRules rules) => Rules = rules;
            public IEnumerable<(Cell cell, MapMark kind)> Marks =>
                Active.Select(q => (q, MapMark.Active)).Concat(Forecast.Select(q => (q, MapMark.Forecast)));
        }

        private readonly List<MapLayer> layers = new List<MapLayer>();
        private readonly HashSet<Cell> mapPending = new HashSet<Cell>(), mapRemoved = new HashSet<Cell>();
        public IReadOnlyList<MapLayer> Layers => layers;
        public MapLayer Layer(MapEffectKind kind) => layers.Find(l => l.Rules.kind == kind);
        public MapEffectRules MapEffect => layers.FirstOrDefault()?.Rules;
        public int MapNextRound => layers.Count == 0 ? 0 : NextRound(layers[0]);
        public int MapNextShift => layers.Count == 0 ? 0 : NextShift(layers[0]);
        public int NextRound(MapLayer layer) => layer.Rules.kind switch
        {
            MapEffectKind.Fold or MapEffectKind.Pressure => 0,
            MapEffectKind.Tear when !TearCandidates(layer).Any() => 0,
            MapEffectKind.Ink or MapEffectKind.Blessing => Turn,
            _ => layer.Forecast.Count > 0 ? Turn : Due(layer)
        };
        private int Due(MapLayer layer) => ((Math.Max(1, Turn) - 1) / layer.Interval + 1) * layer.Interval;
        public int NextShift(MapLayer layer) => layer.Rules.kind is MapEffectKind.Ink or MapEffectKind.Blessing ? Due(layer) : 0;

        public IEnumerable<(Cell cell, MapMark kind)> MarksFor(MapLayer layer) =>
            layer.Rules.kind != MapEffectKind.Tear ? layer.Marks : layer.Marks
                .Concat(mapPending.Select(q => (q, MapMark.Pending))).Concat(mapRemoved.Select(q => (q, MapMark.Removed)));
        public IEnumerable<(Cell cell, MapMark kind)> MapMarks => layers.SelectMany(MarksFor);

        private void ResetMapEffect(params MapEffectRules[] effects)
        {
            layers.Clear();
            mapPending.Clear();
            mapRemoved.Clear();
            foreach (var effect in effects)
            {
                if (effect == null || Layer(effect.kind) != null) continue;
                var layer = new MapLayer(effect);
                layers.Add(layer);
                if (effect.kind is MapEffectKind.Ink or MapEffectKind.Blessing)
                    layer.Active.UnionWith(MapZoneCells(layer, 0).Where(q => !Blocked(q)).GroupBy(q => q.side)
                        .SelectMany(face => face.Take(MapLimit(effect.maxPerFace))));
                if (effect.kind is MapEffectKind.Fold or MapEffectKind.Pressure)
                    layer.Active.UnionWith(MapZoneCells(layer, 0).SelectMany(q => new[] { q, q.Reverse }));
            }
        }

        private static int MapLimit(int value) => value > 0 ? value : int.MaxValue;
        private IEnumerable<Cell> MapZoneCells(MapLayer layer, int index) => index >= layer.Rules.zones.Length
            ? Enumerable.Empty<Cell>() : layer.Rules.zones[index].cells.Where(Contains).Distinct();

        private void ForecastMapEffect()
        {
            foreach (var layer in layers) Forecast(layer);
        }

        private void Forecast(MapLayer layer)
        {
            layer.Forecast.Clear();
            if (Turn % layer.Interval != 0) return;
            IEnumerable<Cell> candidates;
            switch (layer.Rules.kind)
            {
                case MapEffectKind.Ink:
                    var spread = new HashSet<Cell>(layer.Active.SelectMany(Adjacent).Where(q => !layer.Active.Contains(q) && !Blocked(q)));
                    candidates = layer.Rules.zones.Skip(1).SelectMany(z => z.cells).Concat(BoardCells(0)).Concat(BoardCells(1))
                        .Distinct().Where(spread.Contains).GroupBy(q => q.side)
                        .SelectMany(face => face.Take(Math.Max(0, MapLimit(layer.Rules.maxPerFace) - layer.Active.Count(q => q.side == face.Key))));
                    break;
                case MapEffectKind.Blessing:
                    if (layer.Rules.zones.Length < 2) return;
                    candidates = MapZoneCells(layer, (layer.Zone + 1) % layer.Rules.zones.Length).Where(q => !Blocked(q))
                        .GroupBy(q => q.side).SelectMany(face => face.Take(MapLimit(layer.Rules.maxPerFace)));
                    break;
                case MapEffectKind.Tear:
                    candidates = TearCandidates(layer);
                    break;
                case MapEffectKind.Storm:
                    candidates = layer.Rules.lines.Where(line => line.side is 0 or 1)
                        .SelectMany(line => BoardCells(line.side).Where(q => (line.column ? q.x : q.y) == line.index));
                    break;
                default: return;
            }
            layer.Forecast.UnionWith(candidates.Where(q => !mapRemoved.Contains(q)));
        }

        private IEnumerable<Cell> TearCandidates(MapLayer layer) => MapZoneCells(layer, 0)
            .Where(q => EscapeGoal != q && !Stage.strongholds.Contains(q))
            .Where(q => !mapPending.Contains(q) && !mapRemoved.Contains(q) && FoeAt(q)?.Boss != true &&
                !layer.Rules.protectedCells.Contains(q) &&
                !Enemies.Any(e => e.Boss && (e.Home == q || e.MirrorBoss && e.Home.Reverse == q)))
            .GroupBy(q => q.side).SelectMany(face => face.Take(Math.Min(MapLimit(layer.Rules.cellsPerFace),
                Math.Max(0, MapLimit(layer.Rules.maxPerFace) - mapPending.Concat(mapRemoved).Count(q => q.side == face.Key)))));

        private bool MapPreventsEntry(Cell q) => mapRemoved.Contains(q) || mapPending.Contains(q);

        // 찢어질 칸을 점유하던 유닛이 떠난 뒤에 제거할 수 있는지 다시 검사한다.
        private void FinishPendingTears()
        {
            foreach (var q in mapPending.Where(q => FoeAt(q) == null && AllyAt(q) == null).ToArray())
            {
                mapPending.Remove(q);
                mapRemoved.Add(q);
                foreach (var other in layers)
                {
                    other.Active.Remove(q);
                    other.Forecast.Remove(q);
                }
                Map.Remove(q);
                Emit("mapEffect", q, detail: nameof(MapEffectKind.Tear));
            }
        }

        // 같은 턴에 발동하는 효과도 페이지에 설정된 레이어 순서대로 처리한다.
        private void ResolveMapRound()
        {
            foreach (var layer in layers) ResolveMapLayer(layer);
        }

        private void ResolveMapLayer(MapLayer layer)
        {
            switch (layer.Rules.kind)
            {
                case MapEffectKind.Ink:
                    ApplyMapZone(layer, layer.Active, damage: true);
                    foreach (var q in layer.Forecast.Where(q => !Blocked(q))) Emit("mapEffect", q, detail: layer.Rules.kind.ToString());
                    layer.Active.UnionWith(layer.Forecast.Where(q => !Blocked(q)));
                    break;
                case MapEffectKind.Blessing:
                    ApplyMapZone(layer, layer.Active, damage: false);
                    if (Turn % layer.Interval == 0 && layer.Rules.zones.Length > 1)
                    {
                        layer.Zone = (layer.Zone + 1) % layer.Rules.zones.Length;
                        layer.Active.Clear();
                        layer.Active.UnionWith(layer.Forecast);
                        foreach (var q in layer.Active) Emit("mapEffect", q, detail: layer.Rules.kind.ToString());
                    }
                    break;
                case MapEffectKind.Tear:
                    mapPending.UnionWith(layer.Forecast);
                    foreach (var q in layer.Forecast.Where(q => FoeAt(q) != null || AllyAt(q) != null)) Emit("mapEffect", q, detail: layer.Rules.kind.ToString());
                    FinishPendingTears();
                    break;
                case MapEffectKind.Storm:
                    ApplyMapZone(layer, layer.Forecast, damage: true);
                    foreach (var q in layer.Forecast) Emit("mapEffect", q, detail: layer.Rules.kind.ToString());
                    foreach (var q in layer.Forecast.Where(q => TerrainAt(q) == "erasable"))
                    {
                        Map.Remove(q);
                        Emit("erase", q);
                    }
                    break;
            }
        }

        private void ApplyMapZone(MapLayer layer, HashSet<Cell> zone, bool damage)
        {
            if (layer.Rules.allies)
                foreach (var ally in LivingAllies.Where(a => zone.Contains(a.At)).ToArray())
                {
                    if (damage) MapDamage(ally, ally.At, layer.Rules, layer.Rules.kind != MapEffectKind.Storm);
                    else if (layer.Rules.shield > 0 && ally.Shield < ally.Max)
                    {
                        Emit("mapEffect", ally.At);
                        GainShield(layer.Rules.shield, ally);
                    }
                }
            if (layer.Rules.enemies)
                foreach (var enemy in Alive.Where(e => zone.Contains(e.At) || e.MirrorBoss && zone.Contains(e.At.Reverse)).ToArray())
                {
                    var at = zone.Contains(enemy.At) ? enemy.At : enemy.At.Reverse;
                    if (damage) MapDamage(enemy, at, layer.Rules, layer.Rules.kind != MapEffectKind.Storm);
                    else if (layer.Rules.shield > 0 && enemy.Shield < enemy.Max)
                    {
                        int gain = Math.Min(enemy.Max - enemy.Shield, layer.Rules.shield);
                        enemy.Shield += gain;
                        enemy.GuardExpires = Turn + 1;
                        Emit("mapEffect", at, detail: layer.Rules.kind.ToString());
                        Emit("shield", at, gain);
                    }
                }
        }

        private void MapDamage(Unit unit, Cell at, MapEffectRules effect = null, bool animate = true)
        {
            effect ??= Layer(MapEffectKind.Pressure).Rules;
            if (unit.Hp <= 0 || effect.damage <= 0) return;
            if (animate) Emit("mapEffect", at, detail: effect.kind.ToString());
            if (unit is Ally ally) HurtPlayer(ally, effect.damage, effect.title);
            else if (unit is Enemy enemy)
            {
                int hp = enemy.Hp;
                HurtEnemy(enemy, effect.damage, at, effect.title, count: false);
                if (effect.kind == MapEffectKind.Storm && enemy.Type.sharedBoss &&
                    enemy.Type.stormExposureBonus > 0 && enemy.Hp > 0 && enemy.Hp < hp)
                    enemy.ExposedTurn = Turn + 1;
            }
        }

        private bool FoldAttack(Cell from, Cell target, int range, bool enemy)
            => Layer(MapEffectKind.Fold) is MapLayer fold && (enemy ? fold.Rules.enemies : fold.Rules.allies) &&
                from.side != target.side && fold.Active.Contains(from) && fold.Active.Contains(target) && !Blocked(from.Reverse) &&
                from.Distance(target) > 0 && from.Distance(target) <= range && !Blocked(target) && ClearRay(from.Reverse, target);

        private bool HasTerrainAttack => Layer(MapEffectKind.Fold) != null ||
            Layer(MapEffectKind.Tear)?.Rules.tearAttackReach > 0;

        private bool TearAttack(Cell from, Cell target, int range, bool enemy)
            => Layer(MapEffectKind.Tear)?.Rules is MapEffectRules tear && tear.tearAttackReach > 0 &&
                (enemy ? tear.enemies : tear.allies) && from.side != target.side &&
                mapRemoved.Any(q => q.side == from.side && q.Distance(from) <= tear.tearAttackReach) &&
                !Blocked(from.Reverse) && !Blocked(target) && from.Distance(target) <= range && ClearRay(from.Reverse, target);

        private (Unit unit, Cell at) PressureVictim(Unit struck, Cell hit, int amount)
        {
            var pressure = Layer(MapEffectKind.Pressure);
            if (pressure == null || amount <= 0 || !pressure.Active.Contains(hit.Reverse) ||
                (struck is Ally ? !pressure.Rules.allies : !pressure.Rules.enemies)) return default;
            Unit other = (pressure.Rules.allies ? AllyAt(hit.Reverse) : null) as Unit ??
                (pressure.Rules.enemies ? FoeAt(hit.Reverse) : null);
            return other != struck ? (other, hit.Reverse) : default;
        }

        private IEnumerable<(Unit unit, Cell at)> UniquePressure(IEnumerable<(Unit unit, Cell at)> hits)
            => hits.Where(hit => hit.unit != null).GroupBy(hit => hit.unit).Select(group => group.First());

        public IEnumerable<(Cell cell, int damage)> MapPressurePreview(Target target) =>
            target?.Hits == null || Layer(MapEffectKind.Pressure)?.Rules is not MapEffectRules pressure || pressure.damage <= 0
                ? Enumerable.Empty<(Cell, int)>()
                : UniquePressure(target.Hits.Select(hit => PressureVictim(hit.Enemy, hit.At, hit.Total)))
                    .Select(hit => (hit.at, pressure.damage));

        private int EnemyMapPreference(Cell q)
            => layers.Sum(layer => !layer.Rules.enemies ? 0 : layer.Rules.kind switch
            {
                MapEffectKind.Ink when layer.Active.Contains(q) => 1,
                MapEffectKind.Storm when layer.Forecast.Contains(q) => 1,
                MapEffectKind.Tear when layer.Forecast.Contains(q) || mapPending.Contains(q) => 1,
                MapEffectKind.Blessing when layer.Active.Contains(q) => -1,
                _ => 0
            });
    }
}
