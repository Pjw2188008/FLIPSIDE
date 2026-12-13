using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    public enum MapEffectKind { Ink, Fold, Tear, Pressure, Storm, Blessing }
    public enum MapMark { Active, Forecast, Pending, Removed }

    [Serializable] public sealed class MapZone { public Cell[] cells = Array.Empty<Cell>(); }
    [Serializable] public sealed class MapLine { public int side, index; public bool column; }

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
        private readonly HashSet<Cell> mapActive = new HashSet<Cell>(), mapForecast = new HashSet<Cell>(),
            mapPending = new HashSet<Cell>(), mapRemoved = new HashSet<Cell>();
        private int mapZoneIndex;
        public MapEffectRules MapEffect { get; private set; }
        public int MapNextRound => MapEffect == null || MapEffect.kind is MapEffectKind.Fold or MapEffectKind.Pressure ||
            MapEffect.kind == MapEffectKind.Tear && !TearCandidates().Any() ? 0 :
            MapEffect.kind is MapEffectKind.Ink or MapEffectKind.Blessing ? Turn :
            mapForecast.Count > 0 ? Turn : ((Math.Max(1, Turn) - 1) / MapInterval + 1) * MapInterval;
        public int MapNextShift => MapEffect?.kind is MapEffectKind.Ink or MapEffectKind.Blessing
            ? ((Math.Max(1, Turn) - 1) / MapInterval + 1) * MapInterval : 0;
        private int MapInterval => Math.Max(1, MapEffect.interval);

        public IEnumerable<(Cell cell, MapMark kind)> MapMarks =>
            mapActive.Select(q => (q, MapMark.Active)).Concat(mapForecast.Select(q => (q, MapMark.Forecast)))
                .Concat(mapPending.Select(q => (q, MapMark.Pending))).Concat(mapRemoved.Select(q => (q, MapMark.Removed)));

        private void ResetMapEffect(MapEffectRules effect = null)
        {
            MapEffect = effect;
            mapZoneIndex = 0;
            mapActive.Clear();
            mapForecast.Clear();
            mapPending.Clear();
            mapRemoved.Clear();
            if (effect?.kind is MapEffectKind.Ink or MapEffectKind.Blessing)
                mapActive.UnionWith(MapZoneCells(0).Where(q => !Blocked(q)).GroupBy(q => q.side)
                    .SelectMany(face => face.Take(MapLimit(effect.maxPerFace))));
            if (effect?.kind is MapEffectKind.Fold or MapEffectKind.Pressure)
                mapActive.UnionWith(MapZoneCells(0).SelectMany(q => new[] { q, q.Reverse }));
        }

        private static int MapLimit(int value) => value > 0 ? value : int.MaxValue;
        private IEnumerable<Cell> MapZoneCells(int index) => index >= MapEffect.zones.Length
            ? Enumerable.Empty<Cell>() : MapEffect.zones[index].cells.Where(Contains).Distinct();

        private void ForecastMapEffect()
        {
            mapForecast.Clear();
            if (MapEffect == null || Turn % MapInterval != 0) return;
            IEnumerable<Cell> candidates;
            switch (MapEffect.kind)
            {
                case MapEffectKind.Ink:
                    var spread = new HashSet<Cell>(mapActive.SelectMany(Adjacent).Where(q => !mapActive.Contains(q) && !Blocked(q)));
                    candidates = MapEffect.zones.Skip(1).SelectMany(z => z.cells).Concat(BoardCells(0)).Concat(BoardCells(1))
                        .Distinct().Where(spread.Contains).GroupBy(q => q.side)
                        .SelectMany(face => face.Take(Math.Max(0, MapLimit(MapEffect.maxPerFace) - mapActive.Count(q => q.side == face.Key))));
                    break;
                case MapEffectKind.Blessing:
                    if (MapEffect.zones.Length < 2) return;
                    candidates = MapZoneCells((mapZoneIndex + 1) % MapEffect.zones.Length).Where(q => !Blocked(q))
                        .GroupBy(q => q.side).SelectMany(face => face.Take(MapLimit(MapEffect.maxPerFace)));
                    break;
                case MapEffectKind.Tear:
                    candidates = TearCandidates();
                    break;
                case MapEffectKind.Storm:
                    candidates = MapEffect.lines.Where(line => line.side is 0 or 1)
                        .SelectMany(line => BoardCells(line.side).Where(q => (line.column ? q.x : q.y) == line.index));
                    break;
                default: return;
            }
            mapForecast.UnionWith(candidates);
        }

        private IEnumerable<Cell> TearCandidates() => MapZoneCells(0)
            .Where(q => EscapeGoal != q)
            .Where(q => !mapPending.Contains(q) && !mapRemoved.Contains(q) && FoeAt(q)?.Boss != true &&
                !MapEffect.protectedCells.Contains(q) &&
                !Enemies.Any(e => e.Boss && (e.Home == q || e.MirrorBoss && e.Home.Reverse == q)))
            .GroupBy(q => q.side).SelectMany(face => face.Take(Math.Min(MapLimit(MapEffect.cellsPerFace),
                Math.Max(0, MapLimit(MapEffect.maxPerFace) - mapPending.Concat(mapRemoved).Count(q => q.side == face.Key)))));

        private bool MapPreventsEntry(Cell q) => mapRemoved.Contains(q) || mapPending.Contains(q);

        private void FinishPendingTears()
        {
            foreach (var q in mapPending.Where(q => FoeAt(q) == null && AllyAt(q) == null).ToArray())
            {
                mapPending.Remove(q);
                mapRemoved.Add(q);
                Map.Remove(q);
                Emit("mapEffect", q);
            }
        }

        private void ResolveMapRound()
        {
            if (MapEffect == null) return;
            switch (MapEffect.kind)
            {
                case MapEffectKind.Ink:
                    ApplyMapZone(mapActive, damage: true);
                    foreach (var q in mapForecast.Where(q => !Blocked(q))) Emit("mapEffect", q);
                    mapActive.UnionWith(mapForecast.Where(q => !Blocked(q)));
                    break;
                case MapEffectKind.Blessing:
                    ApplyMapZone(mapActive, damage: false);
                    if (Turn % MapInterval == 0 && MapEffect.zones.Length > 1)
                    {
                        mapZoneIndex = (mapZoneIndex + 1) % MapEffect.zones.Length;
                        mapActive.Clear();
                        mapActive.UnionWith(mapForecast);
                        foreach (var q in mapActive) Emit("mapEffect", q);
                    }
                    break;
                case MapEffectKind.Tear:
                    mapPending.UnionWith(mapForecast);
                    foreach (var q in mapForecast.Where(q => FoeAt(q) != null || AllyAt(q) != null)) Emit("mapEffect", q);
                    FinishPendingTears();
                    break;
                case MapEffectKind.Storm:
                    ApplyMapZone(mapForecast, damage: true);
                    foreach (var q in mapForecast) Emit("mapEffect", q);
                    foreach (var q in mapForecast.Where(q => TerrainAt(q) == "erasable"))
                    {
                        Map.Remove(q);
                        Emit("erase", q);
                    }
                    break;
            }
        }

        private void ApplyMapZone(HashSet<Cell> zone, bool damage)
        {
            if (MapEffect.allies)
                foreach (var ally in LivingAllies.Where(a => zone.Contains(a.At)).ToArray())
                {
                    if (damage) MapDamage(ally, ally.At, MapEffect.kind != MapEffectKind.Storm);
                    else if (MapEffect.shield > 0 && ally.Shield < ally.Max)
                    {
                        Emit("mapEffect", ally.At);
                        GainShield(MapEffect.shield, ally);
                    }
                }
            if (MapEffect.enemies)
                foreach (var enemy in Alive.Where(e => zone.Contains(e.At) || e.MirrorBoss && zone.Contains(e.At.Reverse)).ToArray())
                {
                    var at = zone.Contains(enemy.At) ? enemy.At : enemy.At.Reverse;
                    if (damage) MapDamage(enemy, at, MapEffect.kind != MapEffectKind.Storm);
                    else if (MapEffect.shield > 0 && enemy.Shield < enemy.Max)
                    {
                        int gain = Math.Min(enemy.Max - enemy.Shield, MapEffect.shield);
                        enemy.Shield += gain;
                        enemy.GuardExpires = Turn + 1;
                        Emit("mapEffect", at);
                        Emit("shield", at, gain);
                    }
                }
        }

        private void MapDamage(Unit unit, Cell at, bool animate = true)
        {
            if (unit.Hp <= 0 || MapEffect.damage <= 0) return;
            if (animate) Emit("mapEffect", at);
            if (unit is Ally ally) HurtPlayer(ally, MapEffect.damage, MapEffect.title);
            else if (unit is Enemy enemy)
            {
                int hp = enemy.Hp;
                HurtEnemy(enemy, MapEffect.damage, at, MapEffect.title, count: false);
                if (MapEffect.kind == MapEffectKind.Storm && enemy.Type.sharedBoss &&
                    enemy.Type.stormExposureBonus > 0 && enemy.Hp > 0 && enemy.Hp < hp)
                    enemy.ExposedTurn = Turn + 1;
            }
        }

        private bool FoldAttack(Cell from, Cell target, int range, bool enemy)
            => MapEffect?.kind == MapEffectKind.Fold && (enemy ? MapEffect.enemies : MapEffect.allies) &&
                from.side != target.side && mapActive.Contains(from) && mapActive.Contains(target) && !Blocked(from.Reverse) &&
                from.Distance(target) > 0 && from.Distance(target) <= range && !Blocked(target) && ClearRay(from.Reverse, target);

        private bool HasTerrainAttack => MapEffect?.kind == MapEffectKind.Fold ||
            MapEffect?.kind == MapEffectKind.Tear && MapEffect.tearAttackReach > 0;

        private bool TearAttack(Cell from, Cell target, int range, bool enemy)
            => MapEffect?.kind == MapEffectKind.Tear && MapEffect.tearAttackReach > 0 &&
                (enemy ? MapEffect.enemies : MapEffect.allies) && from.side != target.side &&
                mapRemoved.Any(q => q.side == from.side && q.Distance(from) <= MapEffect.tearAttackReach) &&
                !Blocked(from.Reverse) && !Blocked(target) && from.Distance(target) <= range && ClearRay(from.Reverse, target);

        private (Unit unit, Cell at) PressureVictim(Unit struck, Cell hit, int amount)
        {
            if (MapEffect?.kind != MapEffectKind.Pressure || amount <= 0 || !mapActive.Contains(hit.Reverse) ||
                (struck is Ally ? !MapEffect.allies : !MapEffect.enemies)) return default;
            Unit other = (MapEffect.allies ? AllyAt(hit.Reverse) : null) as Unit ??
                (MapEffect.enemies ? FoeAt(hit.Reverse) : null);
            return other != struck ? (other, hit.Reverse) : default;
        }

        private IEnumerable<(Unit unit, Cell at)> UniquePressure(IEnumerable<(Unit unit, Cell at)> hits)
            => hits.Where(hit => hit.unit != null).GroupBy(hit => hit.unit).Select(group => group.First());

        public IEnumerable<(Cell cell, int damage)> MapPressurePreview(Target target) =>
            target?.Hits == null || MapEffect?.kind != MapEffectKind.Pressure || MapEffect.damage <= 0
                ? Enumerable.Empty<(Cell, int)>()
                : UniquePressure(target.Hits.Select(hit => PressureVictim(hit.Enemy, hit.At, hit.Total)))
                    .Select(hit => (hit.at, MapEffect.damage));

        private int EnemyMapPreference(Cell q)
            => MapEffect?.enemies != true ? 0 : MapEffect.kind switch
            {
                MapEffectKind.Ink when mapActive.Contains(q) => 1,
                MapEffectKind.Storm when mapForecast.Contains(q) => 1,
                MapEffectKind.Tear when mapForecast.Contains(q) || mapPending.Contains(q) => 1,
                MapEffectKind.Blessing when mapActive.Contains(q) => -1,
                _ => 0
            };
    }
}
