using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 일반 전투의 장애물과 적 위치를 페이지별 시드로 변형한다.
    public sealed partial class Battle
    {
        // 일반 전투에만 변형을 적용한다. 같은 시드로 배치를 재현해도 주사위와 보상 추첨은 달라지지 않는다.
        private Placement[] VaryEncounter(Placement[] foes, Cell[] starts)
        {
            if (foes.Length == 0 || foes.Any(foe => IsBossType(Rules.Enemy(foe.kind)))) return foes;

            // Layout draws are independent of dice and rewards, and each page has its own stream.
            var random = new Random(unchecked((int)(encounterSeed + (uint)StageIndex * 2654435761u)));
            var spawnArea = new HashSet<Cell>(starts.SelectMany(at => Cross(at).Concat(Cross(at.Reverse))));
            var occupied = new HashSet<Cell>(foes.Select(foe => foe.at));
            var protectedTerrain = new HashSet<Cell>((Stage.mapEffect?.zones ?? Array.Empty<MapZone>())
                .SelectMany(zone => zone.cells));
            if (Stage.secondEffect != null)
                protectedTerrain.UnionWith(Stage.secondEffect.zones.SelectMany(zone => zone.cells));
            if (EscapeGoal is Cell exit)
            {
                spawnArea.Add(exit);
                protectedTerrain.Add(exit);
            }
            if (Stage.pageLink != null)
                foreach (int side in new[] { 0, 1 })
                {
                    var at = LinkCell(side);
                    spawnArea.Add(at);
                    protectedTerrain.Add(at);
                }

            foreach (var tile in Stage.map.Where(tile => Stage.secondEffect == null && Contains(tile.at) && !protectedTerrain.Contains(tile.at) &&
                tile.id is ("wall" or "erasable")))
            {
                var at = tile.at;
                foreach (var to in BoardCells(at.side).Where(q => q.Distance(at) <= 2 && !Map.ContainsKey(q) &&
                    !spawnArea.Contains(q) && !occupied.Contains(q) && !protectedTerrain.Contains(q)).OrderBy(_ => random.Next()))
                {
                    Map.Remove(at);
                    Map[to] = tile.id;
                    var open = BoardCells(at.side).Where(q => !Blocked(q)).ToArray();
                    if (open.Length == 0 || ReachableLayout(open[0]).Count == open.Length) break;
                    Map.Remove(to);
                    Map[at] = tile.id;
                }
            }

            var original = new HashSet<Cell>(occupied);
            int SpawnDistance(Cell q) => starts.Min(at => q.Distance(at));
            return foes.Select(foe =>
            {
                var at = foe.at;
                if (foe.layoutRadius <= 0 || (Stage.mapEffect?.kind == MapEffectKind.Pressure || Stage.secondEffect?.kind == MapEffectKind.Pressure) && original.Contains(at.Reverse)) return foe;
                occupied.Remove(at);
                var candidates = ReachableLayout(at).Where(q => q.Distance(at) <= foe.layoutRadius && !occupied.Contains(q) &&
                    !spawnArea.Contains(q) && SpawnDistance(q) >= Math.Min(4, SpawnDistance(at)) &&
                    StartingZone(q, Stage.mapEffect) == StartingZone(at, Stage.mapEffect) &&
                    StartingZone(q, Stage.secondEffect) == StartingZone(at, Stage.secondEffect))
                    .OrderBy(q => q.y).ThenBy(q => q.x).ToArray();
                var to = candidates.Length == 0 ? at : candidates[random.Next(candidates.Length)];
                occupied.Add(to);
                return new Placement { kind = foe.kind, at = to, layoutRadius = foe.layoutRadius };
            }).ToArray();
        }

        private bool StartingZone(Cell q, MapEffectRules effect)
        {
            if (effect == null || effect.zones.Length == 0) return false;
            var cells = effect.zones[0].cells;
            return cells.Contains(q) || effect.kind is MapEffectKind.Fold or MapEffectKind.Pressure && cells.Contains(q.Reverse);
        }

        private HashSet<Cell> ReachableLayout(Cell origin)
        {
            var visited = new HashSet<Cell> { origin };
            var queue = new Queue<Cell>();
            queue.Enqueue(origin);
            while (queue.Count > 0)
                foreach (var next in Adjacent(queue.Dequeue()))
                    if (!Blocked(next) && visited.Add(next)) queue.Enqueue(next);
            return visited;
        }

        private static bool IsBossType(EnemyType type) => type.sharedBoss || type.Ai is "keeper" or "twin" or "commander";
    }
}
