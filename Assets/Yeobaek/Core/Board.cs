using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    // 면과 좌표를 기준으로 칸의 점유 상태와 이동·공격 경로를 조회한다.
    public sealed partial class Battle
    {
        private static readonly (int x, int y)[] Directions = { (0, -1), (1, 0), (0, 1), (-1, 0) };

        public int Width => Math.Max(1, Stage.width);
        public int Height => Math.Max(1, Stage.height);
        public bool Contains(Cell q) => q.side is 0 or 1 && q.x >= 0 && q.x < Width && q.y >= 0 && q.y < Height;
        public IEnumerable<Cell> BoardCells(int side)
            => Enumerable.Range(0, Width * Height).Select(i => new Cell(side, i % Width, i / Width));

        private IEnumerable<Cell> Adjacent(Cell at) => Directions.Select(d => at.Offset(d.x, d.y)).Where(Contains);
        private IEnumerable<Cell> Around(Cell at)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    var q = at.Offset(x, y);
                    if (q != at && Contains(q)) yield return q;
                }
        }

        private IEnumerable<Cell> Cross(Cell at) => new[] { at }.Where(Contains).Concat(Adjacent(at));
        public Enemy FoeAt(Cell at, Enemy except = null)
            => Alive.FirstOrDefault(e => e != except && (e.At == at || e.MirrorBoss && e.At.Reverse == at));
        public Ally AllyAt(Cell at) => LivingAllies.FirstOrDefault(a => a.At == at);

        public string TerrainAt(Cell at) => Map.TryGetValue(at, out string id) ? id : null;
        public bool Blocked(Cell at) => mapRemoved.Contains(at) || TerrainAt(at) is "wall" or "erasable" or "linked";
        public bool Free(Cell at, Enemy except = null)
            => Contains(at) && !Blocked(at) && !MapPreventsEntry(at) && FoeAt(at, except) == null && AllyAt(at) == null;

        private static Cell[] Append(Cell[] path, Cell at)
        {
            var next = new Cell[path.Length + 1];
            Array.Copy(path, next, path.Length);
            next[path.Length] = at;
            return next;
        }

        private List<Step> Points(Cell origin, int limit, Enemy except = null, HashSet<Cell> reservations = null)
        {
            var paths = new List<Step> { new Step { At = origin, Path = Array.Empty<Cell>() } };
            var found = new HashSet<Cell> { origin };
            for (int i = 0; i < paths.Count; i++)
            {
                var step = paths[i];
                if (step.Distance >= limit) continue;
                foreach (var q in Adjacent(step.At))
                    if (Free(q, except) && reservations?.Contains(q) != true && found.Add(q))
                        paths.Add(new Step { At = q, Path = Append(step.Path, q) });
            }
            paths.RemoveAt(0);
            return paths;
        }

        // 대상까지의 직선 경로에서 공격을 가로막는 칸을 확인한다.
        private bool ClearRay(Cell a, Cell b)
        {
            int x = a.x, y = a.y, ix = 0, iy = 0;
            int nx = Math.Abs(b.x - x), ny = Math.Abs(b.y - y);
            int sx = Math.Sign(b.x - x), sy = Math.Sign(b.y - y);
            while (ix < nx || iy < ny)
            {
                int test = (1 + 2 * ix) * ny - (1 + 2 * iy) * nx;
                if (test == 0)
                {
                    if (Blocked(new Cell(a.side, x + sx, y)) && Blocked(new Cell(a.side, x, y + sy))) return false;
                    x += sx; y += sy; ix++; iy++;
                }
                else if (test < 0) { x += sx; ix++; }
                else { y += sy; iy++; }
                if ((ix < nx || iy < ny) && Blocked(new Cell(a.side, x, y))) return false;
            }
            return true;
        }

        private IEnumerable<Cell> Line(Cell from, (int x, int y) direction, int length)
        {
            for (int i = 1; i <= length; i++)
            {
                var q = from.Offset(direction.x, direction.y, i);
                if (!Contains(q) || Blocked(q)) yield break;
                yield return q;
            }
        }
    }
}
