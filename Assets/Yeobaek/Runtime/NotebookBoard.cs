using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yeobaek
{
    public sealed partial class NotebookGame
    {
        private struct Zone
        {
            public int Step, Charge, Attackers;
            public bool Now, After, Pierce, Cross;
        }

        private static int Index(Cell q) => q.side * 49 + q.y * 7 + q.x;

        private Zone[] Forecast(Enemy focus)
        {
            var zones = new Zone[98];
            if (Battle.Phase is not (Phase.Battle or Phase.Enemy)) return zones;
            foreach (var enemy in Battle.Alive)
            {
                if (!allDanger && enemy != focus && !enemy.Boss) continue;
                var danger = Battle.EnemyRanges(enemy);
                if (showMove && enemy == focus)
                {
                    foreach (var s in danger.Walk) zones[Index(s.At)].Step = s.Distance;
                    foreach (var s in danger.Charge) zones[Index(s.At)].Charge = s.Distance;
                    foreach (var q in danger.Cross) zones[Index(q)].Cross = true;
                }
                if (showNow)
                    foreach (var q in danger.Now)
                    {
                        ref Zone z = ref zones[Index(q)];
                        z.Now = true;
                        z.Pierce |= danger.Piercing && (q.side != enemy.At.side || enemy.Boss);
                        z.Attackers++;
                    }
                if (showAfter)
                    foreach (var q in danger.After.Except(danger.Now))
                    {
                        ref Zone z = ref zones[Index(q)];
                        z.After = true;
                        z.Pierce |= danger.Piercing && (q.side != enemy.At.side || enemy.Boss);
                        z.Attackers++;
                    }
            }
            return zones;
        }

        private static Rect TileRect(Rect board, Cell at)
        {
            float step = board.width / 7;
            return R(board.x + at.x * step, board.y + at.y * step, step, step);
        }

        private Rect BoardFor(Cell q) => q.side == ViewedSide ? MainBoard : MiniBoard;

        private Cell? HoverTile()
        {
            bool main = IsHover(MainBoard);
            var board = main ? MainBoard : MiniBoard;
            if (!main && !IsHover(board)) return null;
            float step = board.width / 7;
            var mouse = Event.current.mousePosition - board.position;
            return new Cell(main ? ViewedSide : 1 - ViewedSide, Mathf.FloorToInt(mouse.x / step), Mathf.FloorToInt(mouse.y / step));
        }

        private Target HoverTarget(ActionPreview preview, Cell? hovered, bool unlocked)
        {
            if (preview == null) return null;
            int option = unlocked && hovered.HasValue ? preview.Match(hovered.Value) : -1;
            if (option < 0) option = selectedOption;
            return option >= 0 && option < preview.Options.Count ? preview.Options[option] : null;
        }

        private void DrawBoard(Rect board, int side, bool mini, ActionPreview preview, Target target, Zone[] danger, Enemy focus, bool unlocked)
        {
            Fill(board, side == 0 ? Hex(0xFCFAED) : Hex(0xF8EEF9));
            float size = board.width / 7;
            if (!mini) Grid(board, size / 5, Fade(side == 0 ? Blue : Purple, .11f));
            var cells = Battle.Cells(side).ToArray();
            foreach (var q in cells)
            {
                var r = TileRect(board, q);
                var tile = rules.Terrain(Battle.TerrainAt(q));
                var z = danger[Index(q)];
                var enemy = Battle.FoeAt(q);
                if (tile != null) DrawTerrain(r, tile, Battle.Blocked(q), mini);
                if (z.Step > 0 || z.Charge > 0) Fill(Inset(r, 1), Fade(PaleGold, .65f));
                if (z.Now) Fill(Inset(r, 1), Fade(Red, .18f));
                if (z.After) Dashes(Inset(r, mini ? 2 : 4), Fade(Red, .7f), mini ? 4 : 9);
                if (z.Pierce || z.Cross) Edge(Inset(r, mini ? 1 : 2), Fade(Purple, .8f), mini ? 1 : 2);
                if (Battle.Player.At.Reverse == q) Edge(Inset(r, mini ? 2 : 5), Fade(Purple, .6f), mini ? 1 : 2);
                if (preview != null)
                {
                    bool match = preview.Match(q) >= 0;
                    Color action = preview.Pierce || preview.Card.cross ? Purple : preview.Card.damage != 0 ? Red : Blue;
                    if (preview.Range.Contains(q)) Fill(Inset(r, 2), Fade(action, .13f));
                    if (match) Edge(Inset(r, 2), action, mini ? 2 : 3);
                    if (preview.Blocked.Contains(q)) Edge(Inset(r, 3), Red, 2);
                    if (selectedOption >= 0 && selectedOption < preview.Options.Count && preview.Options[selectedOption].At == q)
                        Fill(Inset(r, 3), Fade(action, .28f));
                }
                if (focus != null && enemy == focus || frame?.Enemy != null && enemy == frame.Enemy)
                    Edge(Inset(r, 1), Red, mini ? 1 : 3);
                Fill(R(r.xMax - 1, r.y, 1, size), Fade(Ink, .32f));
                Fill(R(r.x, r.yMax - 1, size, 1), Fade(Ink, .32f));
                if (unlocked && !mini)
                {
                    if (IsHover(r)) Fill(Inset(r, 2), Fade(Blue, .1f));
                    Area(r, () => SelectTile(q));
                }
            }
            if (target?.Path != null && Battle.Player.At.side == side)
            {
                Vector2 previous = TileRect(board, Battle.Player.At).center;
                foreach (var q in target.Path)
                {
                    Vector2 next = TileRect(board, q).center;
                    Stroke(previous, next, Fade(Blue, .7f), mini ? 1 : 3);
                    previous = next;
                }
            }
            foreach (var q in cells)
            {
                var r = TileRect(board, q);
                var enemy = Battle.FoeAt(q);
                if (enemy != null) DrawActor(board, q, r, enemy, mini);
                if (Battle.Player.At == q) DrawActor(board, q, r, null, mini);
                DrawMarkers(r, danger[Index(q)], mini);
                var hit = target?.Hits?.FirstOrDefault(h => h.At == q);
                if (hit != null && !mini)
                    Center(R(r.x + 2, r.y + 3, r.width - 4, 20), $"-{hit.Total}", 17, Red, true);
            }
            DrawEffects(board, side, mini);
            Edge(board, Fade(Ink, .55f));
        }

        private static void Dashes(Rect r, Color color, int dash)
        {
            for (float x = r.x; x < r.xMax; x += dash * 2)
            {
                float width = Mathf.Min(dash, r.xMax - x);
                Fill(R(x, r.y, width, 2), color);
                Fill(R(x, r.yMax - 2, width, 2), color);
            }
            for (float y = r.y; y < r.yMax; y += dash * 2)
            {
                float height = Mathf.Min(dash, r.yMax - y);
                Fill(R(r.x, y, 2, height), color);
                Fill(R(r.xMax - 2, y, 2, height), color);
            }
        }

        private void DrawTerrain(Rect r, Terrain tile, bool blocked, bool mini)
        {
            var color = tile.id == "stain" ? Orange : tile.id is "tear" or "fold" or "linked" ? Purple : Muted;
            if (blocked)
            {
                var obstacle = Inset(r, r.width * .17f);
                Fill(obstacle, Fade(color, .19f));
                Edge(obstacle, Fade(color, .75f));
                if (!mini)
                    for (float d = 6; d < obstacle.height; d += 9)
                        Stroke(new Vector2(obstacle.x + 1, obstacle.y + d), new Vector2(obstacle.x + d, obstacle.y + 1), Fade(color, .42f));
            }
            else Fill(Inset(r, 1), Fade(tile.id == "stain" ? PaleGold : PalePurple, .85f));
            Center(r, tile.mark, mini ? 13 : 27, color, true);
        }

        private void DrawMarkers(Rect r, Zone z, bool mini)
        {
            int size = mini ? 9 : 15;
            float left = r.x + 2, bottom = r.yMax - size - 2;
            if (z.Step > 0 || z.Charge > 0 || z.Cross)
            {
                Fill(R(left, r.y + 2, size * (mini ? 1.15f : 2.05f), size), Fade(Paper, .92f));
                Icon(z.Cross ? "cross" : z.Charge > 0 ? "charge" : "move", R(left, r.y + 2, size, size), z.Cross ? Purple : Orange);
                if (!mini && !z.Cross)
                    Text(R(left + size, r.y + 2, size, size), (z.Step > 0 ? z.Step : z.Charge).ToString(), 12, Orange, true);
            }
            if (z.Now || z.After || z.Pierce)
            {
                var icons = new List<string>(3);
                if (z.Now) icons.Add("now");
                if (z.After) icons.Add("after");
                if (z.Pierce) icons.Add("pierce");
                if (mini && icons.Count > 2) icons.RemoveAt(1);
                float x = r.xMax - 2 - size * icons.Count;
                Fill(R(x, bottom, size * icons.Count, size), Fade(Paper, .9f));
                foreach (string icon in icons)
                {
                    Icon(icon, R(x, bottom, size, size), icon == "pierce" ? Purple : Red);
                    x += size;
                }
            }
        }

        private void DrawActor(Rect board, Cell q, Rect tile, Enemy enemy, bool mini)
        {
            Color tint = enemy == null ? Blue : enemy.Boss ? Purple : Red;
            string id = enemy?.Type.id ?? "hero";
            Vector2 center = tile.center;
            if (frame?.Enemy != null && frame.Enemy == enemy && frame.Kind == "move" && frame.From is Cell before)
                center = Vector2.Lerp(TileRect(board, before).center, center, Progress);
            else if (movement?.At == q && movement.From is Cell old && old.side == q.side &&
                (enemy == null && movement.Kind == "move" || enemy != null && movement.Kind == "push"))
            {
                var path = movement.Tiles ?? new[] { q };
                float position = Progress * path.Length;
                int segment = Mathf.Min(path.Length - 1, Mathf.FloorToInt(position));
                Cell a = segment == 0 ? old : path[segment - 1];
                center = Vector2.Lerp(TileRect(board, a).center, TileRect(board, path[segment]).center, position - segment);
            }
            float size = tile.width * (mini ? .9f : .92f);
            if (enemy?.Boss == true && q.side == (Battle.Turn % 2 == 1 ? 0 : 1)) Fill(Inset(tile, 9), Fade(PaleGold, .65f));
            Icon(id, R(center.x - size / 2, center.y - size / 2 - (mini ? 0 : 4), size, size), tint);
            if (mini) return;
            Unit unit = enemy == null ? Battle.Player : enemy;
            var bar = R(center.x - 28, center.y + 26, 56, 5);
            Fill(bar, Fade(tint, .23f));
            Fill(R(bar.x, bar.y, bar.width * unit.Hp / unit.Max, bar.height), tint);
            if (unit.Shield > 0) Text(R(bar.x, bar.y - 14, 58, 15), $"◇ {unit.Shield}", 12, Teal, true);
        }

        private void DrawEffects(Rect board, int side, bool mini)
        {
            if (!InputLocked) return;
            float t = Progress;
            var attack = frame?.Kind == "attack" ? frame.Tiles : strike?.Tiles;
            var style = frame?.Kind == "attack" ? frame.Style : strike?.Detail;
            if (attack != null)
            {
                var from = frame?.From ?? strike?.From;
                var at = frame?.At ?? strike?.At;
                Color color = style == "pierce" ? Purple : Red;
                foreach (var q in attack.Where(q => q.side == side))
                {
                    var tile = TileRect(board, q);
                    Fill(Inset(tile, 2), Fade(color, .33f * (1 - t)));
                    Edge(Inset(tile, 3), Fade(color, .8f * (1 - t)), 2);
                }
                if (from.HasValue && at.HasValue && from.Value.side == side && at.Value.side == side)
                {
                    var source = TileRect(board, from.Value).center;
                    var destination = TileRect(board, at.Value).center;
                    if (style is "projectile" or "line")
                        Stroke(Vector2.Lerp(source, destination, Mathf.Max(0, t - .28f)), Vector2.Lerp(source, destination, t),
                            Fade(color, 1 - t * .45f), mini ? 2 : 5);
                    else if (style == "melee")
                    {
                        Vector2 c = Vector2.Lerp(source, destination, Mathf.Sin(t * Mathf.PI));
                        Icon("now", R(c.x - 20, c.y - 20, 40, 40), Fade(color, 1 - t));
                    }
                }
                else if (style == "pierce" && at.HasValue && at.Value.side == side)
                    Icon("pierce", Inset(TileRect(board, at.Value), 5), Fade(color, 1 - t));
            }
            if (frame?.Kind == "move" && frame.From is Cell a && frame.At is Cell b && b.side == side)
                Stroke(TileRect(board, a).center, TileRect(board, b).center, Fade(Red, .62f * (1 - t)), mini ? 2 : 4);
            if ((frame?.Kind == "flip" || frame?.Kind == "guard") && frame.At?.side == side)
                Edge(Inset(TileRect(board, frame.At.Value), 3), Fade(frame.Kind == "guard" ? Teal : Purple, 1 - t), 3);
            foreach (var group in flashes.Where(e => e.At?.side == side).GroupBy(e => e.At.Value))
            {
                int offset = 0;
                foreach (var effect in group)
                {
                    var rect = TileRect(board, group.Key);
                    if (effect.Kind == "erase")
                    {
                        if (effect.Detail != null) Icon(effect.Detail, Inset(rect, 3), Fade(Red, .7f * (1 - t)));
                        else Fill(Inset(rect, 3), Fade(Purple, .4f * (1 - t)));
                        continue;
                    }
                    if (effect.Kind == "flip") { Edge(Inset(rect, 1), Fade(Purple, 1 - t), 3); continue; }
                    string label = effect.Kind switch
                    {
                        "damage" => $"−{effect.Amount}", "heal" => $"+{effect.Amount}",
                        "shield" => $"◇ +{effect.Amount}", "absorb" => $"◇ −{effect.Amount}", "evade" => "회피", _ => null
                    };
                    if (label == null) continue;
                    // Use stable text colors so the style cache does not grow with animation frames.
                    var old = GUI.color;
                    GUI.color = Fade(Color.white, 1 - t * .74f);
                    Center(R(rect.x, rect.y + rect.height * .3f - t * (mini ? 8 : 22) + offset, rect.width, 24),
                        label, mini ? 12 : 20, effect.Kind == "damage" ? Red : Teal, true);
                    GUI.color = old;
                    offset += mini ? 9 : 18;
                }
            }
        }

        private void DrawBattleFeedback(Cell? hover, Zone[] danger)
        {
            if (!GUI.enabled) return;
            string recent = Battle.Logs.LastOrDefault();
            Text(R(674, 573, 294, 49), Battle.TerrainAt(Battle.Player.At) == "tear" ? "" : recent, 14, Muted, wrap: true);
            if (!hover.HasValue || InputLocked) return;
            var at = hover.Value;
            var terrain = rules.Terrain(Battle.TerrainAt(at));
            var z = danger[Index(at)];
            var lines = new List<string> { at.ToString() };
            if (terrain != null) lines.Add($"{terrain.name} · {terrain.description}");
            var enemy = Battle.FoeAt(at);
            if (enemy != null) lines.Add($"{enemy.Type.name} · 체력 {enemy.Hp}/{enemy.Max} · 보호막 {enemy.Shield}");
            if (z.Step > 0) lines.Add($"이동 {z.Step}칸");
            if (z.Charge > 0) lines.Add($"돌진 {z.Charge}칸");
            if (z.Now) lines.Add("현재 공격 가능");
            if (z.After) lines.Add("이동 후 공격 가능");
            if (z.Pierce) lines.Add("양면 관통 가능");
            if (z.Cross) lines.Add("양면 전환 가능");
            if (lines.Count == 1) return;
            var mouse = Event.current.mousePosition;
            float x = Mathf.Min(mouse.x + 15, Width - 352);
            float y = Mathf.Min(mouse.y + 16, Height - 102);
            var r = R(x, y, 333, 94);
            Panel(r);
            Text(Inset(r, 9), string.Join(" · ", lines), 14, Ink, wrap: true);
        }
    }
}
