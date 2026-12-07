using System;
using System.Collections.Generic;
using System.Linq;

namespace Yeobaek
{
    public sealed partial class Battle
    {
        private static readonly (int x, int y)[] Directions = { (0, -1), (1, 0), (0, 1), (-1, 0) };

        public static IEnumerable<Cell> Cells(int side)
            => Enumerable.Range(0, 49).Select(i => new Cell(side, i % 7, i / 7));

        private static IEnumerable<Cell> Adjacent(Cell at) => Directions.Select(d => at.Offset(d.x, d.y)).Where(q => q.Inside);
        private static IEnumerable<Cell> Around(Cell at)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    var q = at.Offset(x, y);
                    if (q != at && q.Inside) yield return q;
                }
        }

        private static IEnumerable<Cell> Cross(Cell at) => new[] { at }.Concat(Adjacent(at));
        public Enemy FoeAt(Cell at, Enemy except = null)
            => Alive.FirstOrDefault(e => e != except && (e.At == at || e.Boss && e.At.Reverse == at));

        public string TerrainAt(Cell at) => Map.TryGetValue(at, out string id) ? id : null;
        public bool Blocked(Cell at) => TerrainAt(at) is "wall" or "erasable" or "linked";
        public bool Free(Cell at, Enemy except = null)
            => at.Inside && !Blocked(at) && FoeAt(at, except) == null && at != Player.At;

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
                if (!q.Inside || Blocked(q)) yield break;
                yield return q;
            }
        }
    }
}
