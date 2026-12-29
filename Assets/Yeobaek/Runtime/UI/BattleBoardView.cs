using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 전장 한 면의 타일과 유닛, 범위 표시를 좌표에 맞춰 배치한다.
    public sealed class BattleBoardView : MonoBehaviour
    {
        [Serializable] private class MarkerPrefab { public Marker marker; public RangeView prefab; }
        [Serializable] private class EffectPrefab { public string kind; public BattleEffectView prefab; }
        [Header("그리드와 렌더 순서")]
        [SerializeField] private RectTransform tiles, units, effects;
        [SerializeField] private GridLayoutGroup layout;
        [SerializeField] private TMP_Text[] columnLabels, rowLabels;
        [SerializeField] private BoardCellView cellPrefab;
        [SerializeField] private UnitView playerPrefab;
        [SerializeField] private bool miniature;
        [SerializeField] private Image faceBacking;
        [SerializeField] private Sprite frontPaper, backPaper;
        [SerializeField] private MarkerPrefab[] markerPrefabs;
        [SerializeField] private EffectPrefab[] effectPrefabs;
        [SerializeField] private MapTileView mapTilePrefab;

        private readonly List<BoardCellView> cells = new List<BoardCellView>();
        private int width, height;
        private Vector2 boardSize;
        private List<TMP_Text> columns, rows;
        private NotebookGame game;
        private int face;
        private readonly Dictionary<int, UnitView> actors = new Dictionary<int, UnitView>();
        private readonly Dictionary<int, Cell> actorCells = new Dictionary<int, Cell>();
        private readonly List<(BattleEffectView view, Vector3? from, Vector3 to, float delay, float duration)> activeEffects = new();
        private readonly List<(PaperFlecks view, float delay, float duration)> activeFlecks = new();
        private readonly List<(UnitView view, Vector3 home, Vector3 direction, bool ranged)> lunges = new();
        private readonly List<(UnitView view, Vector3 home, Vector3 direction, float delay)> reactions = new();
        private readonly List<(int id, UnitView view, float delay, float duration, bool reveal)> wipes = new();
        private bool shaking;
        private Vector2 rest;

        public void Connect(NotebookGame controller)
        {
            game = controller;
            cells.AddRange(tiles.GetComponentsInChildren<BoardCellView>(true));
            columns = new List<TMP_Text>(columnLabels ?? Array.Empty<TMP_Text>());
            rows = new List<TMP_Text>(rowLabels ?? Array.Empty<TMP_Text>());
            int initialColumns = Mathf.Max(1, layout.constraintCount);
            int initialRows = Mathf.Max(1, Mathf.CeilToInt((float)cells.Count / initialColumns));
            boardSize = Vector2.Scale(layout.cellSize, new Vector2(initialColumns, initialRows)) +
                Vector2.Scale(layout.spacing, new Vector2(initialColumns - 1, initialRows - 1));
        }

        private void Resize(int columns, int rows)
        {
            if (width == columns && height == rows) return;
            width = columns;
            height = rows;
            layout.constraintCount = width;
            layout.cellSize = new Vector2((boardSize.x - layout.spacing.x * (width - 1)) / width,
                (boardSize.y - layout.spacing.y * (height - 1)) / height);
            ResizeLabels(this.columns, width, true);
            ResizeLabels(this.rows, height, false);
            int count = width * height;
            while (cells.Count < count) cells.Add(Instantiate(cellPrefab, tiles, false));
            for (int i = 0; i < cells.Count; i++)
            {
                cells[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                int x = i % width, y = i / width;
                cells[i].name = $"Cell {x + 1},{y + 1}";
                cells[i].Bind(
                    () => { if (miniature) game.ClickMiniCell(new Cell(face, x, y)); else game.ClickCell(new Cell(face, x, y)); },
                    () => game.HoverCell(new Cell(face, x, y)),
                    () => game.ExitCell(new Cell(face, x, y)));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(tiles);
        }

        private void ResizeLabels(List<TMP_Text> labels, int count, bool horizontal)
        {
            if (labels.Count == 0) return;
            var template = labels[0].rectTransform;
            var origin = template.anchoredPosition;
            while (labels.Count < count) labels.Add(Instantiate(labels[0], template.parent, false));
            for (int i = 0; i < labels.Count; i++)
            {
                var label = labels[i];
                label.gameObject.SetActive(i < count);
                if (i >= count) continue;
                label.name = $"{(horizontal ? "Column" : "Row")} {i + 1}";
                label.text = (i + 1).ToString();
                var rect = label.rectTransform;
                rect.anchoredPosition = origin + (horizontal
                    ? new Vector2(i * (layout.cellSize.x + layout.spacing.x), 0)
                    : new Vector2(0, -i * (layout.cellSize.y + layout.spacing.y)));
                rect.sizeDelta = horizontal ? new Vector2(layout.cellSize.x, template.sizeDelta.y) :
                    new Vector2(template.sizeDelta.x, layout.cellSize.y);
            }
        }

        private BoardCellView View(Cell q) => cells[q.y * width + q.x];
        public RectTransform CellRect(Cell q) => (RectTransform)View(q).transform;
        private Vector3 Center(Cell q) => View(q).Rect.TransformPoint(View(q).Rect.rect.center);

        // 한 면의 타일과 유닛을 갱신한다. 메인 보드와 미니맵은 같은 전투 상태를 서로 다른 면에서 읽는다.
        public void Render(NotebookGame controller, int side, ActionPreview preview, Target target, Enemy focus)
        {
            face = side;
            faceBacking.sprite = face == 0 ? frontPaper : backPaper;
            var battle = controller.Battle;
            Resize(battle.Width, battle.Height);
            var pressure = battle.MapPressurePreview(target).ToDictionary(hit => hit.cell, hit => hit.damage);
            var echoTiles = target?.EchoTiles?.ToHashSet() ?? preview?.Options.Where(option => option.EchoTiles != null)
                .SelectMany(option => option.EchoTiles).ToHashSet();
            foreach (var q in battle.BoardCells(side))
            {
                var cell = View(q);
                cell.SetTerrain(controller.Catalog.Terrain(battle.TerrainAt(q)), miniature);
                cell.RefreshMarkers();
                if (q == battle.Player.At.Reverse) Mark(q, Marker.Mirror);
                if (battle.EscapeGoal == q) Mark(q, Marker.Chosen);
                if (controller.Hovered is Cell hover && hover.Reverse == q) Mark(q, Marker.Mirror);
                if (preview != null)
                {
                    int match = preview.Match(q);
                    if (match >= 0 && controller.AllowsTarget(preview, preview.Options[match])) Mark(q, Marker.Target);
                    if (controller.SelectedTarget?.At == q) Mark(q, Marker.Chosen);
                    if (preview.Blocked.Contains(q)) Mark(q, Marker.Invalid);
                    if (target?.Path?.Contains(q) == true) Mark(q, Marker.Path);
                }
                var hit = target?.Hits?.FirstOrDefault(x => x.At == q);
                string prediction = hit != null && !miniature ? $"-{hit.Total}" : "";
                if (!miniature && target == null && preview?.Options.Any(o => o.ExactFinish && o.At == q) == true)
                    prediction = "<color=#136450>◆</color>";
                if (echoTiles?.Contains(q) == true) Mark(q, Marker.After);
                var echoHit = target?.EchoHits?.FirstOrDefault(x => x.At == q);
                if (echoHit != null) prediction += $" ↔-{echoHit.Total}";
                if (pressure.TryGetValue(q, out int echo)) prediction += $" ↔-{echo}";
                if (!miniature && preview == null && focus?.Type.push > 0 &&
                    controller.Threat == NotebookGame.ThreatMode.Attack && battle.Phase == Phase.Battle &&
                    battle.EnemyPushPreview(focus, q) is Cell pushed)
                    prediction = pushed.x > q.x ? "→" : pushed.x < q.x ? "←" : pushed.y > q.y ? "↓" : "↑";
                cell.Preview(prediction.TrimStart());
            }
            for (int i = 0; i < battle.Layers.Count && mapTilePrefab != null; i++)
            {
                var asset = controller.Catalog.MapEffect(battle.StageIndex, i == 1);
                if (asset == null) continue;
                foreach (var mark in battle.MarksFor(battle.Layers[i]).Where(m => m.cell.side == side))
                    View(mark.cell).MarkMap(mapTilePrefab, asset, mark.kind, i == 1);
            }
            if (battle.Phase == Phase.Battle)
            {
                var mode = controller.Threat;
                foreach (var enemy in battle.Alive)
                {
                    if (enemy.Boss && !controller.ShowBossRanges) continue;
                    if (!enemy.Boss && (mode == NotebookGame.ThreatMode.Off ||
                        mode != NotebookGame.ThreatMode.All && enemy != focus || preview != null)) continue;
                    var range = battle.EnemyRanges(enemy);
                    if (enemy.Commander && mapTilePrefab != null)
                    {
                        foreach (var q in range.Now.Where(q => q.side == side))
                            View(q).MarkSide(mapTilePrefab, SideMark.CommandRange);
                        if (battle.NextStronghold is Cell next && next.side == side && battle.Contains(next))
                            View(next).MarkSide(mapTilePrefab, SideMark.Stronghold);
                        if (battle.Command?.id == "foldOrder")
                            foreach (var q in battle.Orders.Values.Where(q => q.side != side))
                                View(q.Reverse).MarkSide(mapTilePrefab, SideMark.Transfer);
                        continue;
                    }
                    if (enemy.Boss || mode is NotebookGame.ThreatMode.Attack or NotebookGame.ThreatMode.All)
                        foreach (var q in range.Now) Mark(q, Marker.Now);
                    if (!enemy.Boss && mode is NotebookGame.ThreatMode.AfterMove or NotebookGame.ThreatMode.All)
                        foreach (var q in range.After.Except(range.Now))
                            Mark(q, mode == NotebookGame.ThreatMode.All ? Marker.Now : Marker.After);
                    if (!enemy.Boss && mode == NotebookGame.ThreatMode.Movement)
                    {
                        foreach (var step in range.Walk) Mark(step.At, Marker.Move, step.Distance);
                        foreach (var step in range.Charge) Mark(step.At, Marker.Charge, step.Distance);
                        foreach (var q in range.Cross) Mark(q, Marker.Cross);
                    }
                    if (range.Piercing && (enemy.Boss || mode != NotebookGame.ThreatMode.Movement))
                    {
                        var tiles = !enemy.Boss && mode == NotebookGame.ThreatMode.AfterMove
                            ? range.After.Except(range.Now) : range.Now;
                        foreach (var q in tiles.Where(q => q.side != enemy.At.side || enemy.Boss)) Mark(q, Marker.Pierce);
                    }
                }
            }
            if (battle.Phase == Phase.Battle && mapTilePrefab != null)
            {
                if (battle.BookmarkCell(side) is Cell bookmark)
                    View(bookmark).MarkSide(mapTilePrefab, side == 0 ? SideMark.FrontBookmark : SideMark.BackBookmark);
                if (battle.Stage.pageLink != null && battle.LinkCell(side) is Cell link && battle.Contains(link))
                    View(link).MarkSide(mapTilePrefab, battle.LinkVisited(side) ? SideMark.Linked : SideMark.Link);
                foreach (var summon in battle.PlannedSummons.Where(summon => summon.at.side == side))
                    View(summon.at).MarkSide(mapTilePrefab, SideMark.Summon);
            }
            foreach (var actor in actors.Values) actor.gameObject.SetActive(false);
            if (battle.Phase != Phase.Title)
                foreach (var ally in battle.LivingAllies.Where(a => a.At.side == side))
                    Present(ally.Id, ally.Type == null ? playerPrefab : controller.Catalog.Ally(ally.Type.id)?.UnitPrefab,
                        ally, ally.At, false, battle.Party.Count > 1 && ally == battle.Player);
            foreach (var enemy in battle.Alive.Where(e => e.MirrorBoss || e.At.side == side))
                Present(enemy.Id, controller.Catalog.Enemy(enemy.Type.id)?.UnitPrefab, enemy,
                    new Cell(side, enemy.At.x, enemy.At.y), enemy.Type.sharedBoss ? battle.CollapseBonus(enemy) > 0 :
                        enemy.MirrorBoss && side == (battle.Turn % 2 == 1 ? 0 : 1),
                    focus == enemy || controller.Frame?.Enemy == enemy);
        }

        private void Mark(Cell q, Marker marker, int count = 0)
        {
            if (q.side != face || !game.Battle.Contains(q)) return;
            View(q).Mark(marker, markerPrefabs.FirstOrDefault(x => x.marker == marker)?.prefab, miniature, count);
        }

        public void ResetActors()
        {
            foreach (var actor in actors.Values) { actor.gameObject.SetActive(false); Destroy(actor.gameObject); }
            actors.Clear();
            actorCells.Clear();
        }

        private void Present(int id, UnitView prefab, Unit unit, Cell at, bool weak, bool acting)
        {
            if (prefab == null) return;
            if (!actors.TryGetValue(id, out var view))
            {
                view = Instantiate(prefab, units, false);
                actors.Add(id, view);
            }
            view.gameObject.SetActive(true);
            actorCells[id] = at;
            var rect = (RectTransform)view.transform;
            rect.sizeDelta = layout.cellSize;
            rect.position = Center(at);
            view.Present(unit, miniature, weak, acting);
            if (mapTilePrefab != null && unit is Enemy enemy)
                view.ShowOrder(mapTilePrefab, game.Battle.Phase == Phase.Battle && game.Battle.Orders.ContainsKey(enemy)
                    ? game.Battle.Command?.id : null);
        }

        public void Pulse(int id, int speed)
        {
            if (actors.TryGetValue(id, out var actor)) actor.Pulse(speed);
        }

        public void QueueLunge(int id, Cell? from, Cell? target, bool ranged)
        {
            if (miniature || from?.side != face || !target.HasValue || !actors.TryGetValue(id, out var view) ||
                !view.gameObject.activeSelf || !game.Battle.Contains(from.Value) || !game.Battle.Contains(target.Value)) return;
            var at = target.Value.side == face ? target.Value : target.Value.Reverse;
            var center = Center(from.Value);
            var direction = (Center(at) - center).normalized;
            lunges.Add((view, view.transform.position, direction, ranged));
        }

        public void QueueReaction(Cell at, Cell? from, float delay)
        {
            if (miniature || at.side != face) return;
            var rebound = from is Cell origin && game.Battle.Contains(origin)
                ? (Center(at) - Center(origin.side == face ? origin : origin.Reverse)).normalized : Vector3.right;
            foreach (var pair in actorCells.Where(pair => pair.Value == at))
            {
                var view = actors[pair.Key];
                if (view.gameObject.activeSelf) reactions.Add((view, view.transform.position, rebound, delay));
            }
        }

        public void QueueWipes(BattlePresentation profile, float delay, bool intro)
        {
            if (profile == null || !profile.enhanced || !profile.erase) return;
            foreach (var entry in actorCells.Where(entry => entry.Value.side == face))
            {
                var enemy = game.Battle.Enemies.FirstOrDefault(unit => unit.Id == entry.Key);
                var ally = game.Battle.Party.FirstOrDefault(unit => unit.Id == entry.Key);
                bool dead = ((Unit)enemy ?? ally)?.Hp <= 0;
                var actor = actors[entry.Key];
                bool reveal = intro && enemy?.Boss == true && actor.gameObject.activeSelf;
                if ((!dead || actor.gameObject.activeSelf) && !reveal) continue;
                actor.gameObject.SetActive(true);
                if (dead) actor.HideDeadLabels();
                actor.DrawInk(reveal ? 0 : 1, 0, 0);
                wipes.Add((entry.Key, actor, reveal ? 0 : delay,
                    profile.eraseSeconds * (enemy?.Boss == true ? profile.bossEraseScale : 1), reveal));
                DrawPaper(profile, entry.Value, reveal ? PaperFlecks.Style.Pencil : PaperFlecks.Style.Tear,
                    profile.paper, enemy?.Boss == true, reveal ? 0 : delay, profile.eraseSeconds);
            }
        }

        public void DrawPaper(BattlePresentation profile, Cell at, PaperFlecks.Style style, Color ink,
            bool strong, float delay, float duration)
        {
            if (at.side != face || !game.Battle.Contains(at) || profile == null || !profile.enhanced ||
                !profile.particles || profile.flecksPrefab == null) return;
            var flecks = Instantiate(profile.flecksPrefab, effects, false);
            flecks.rectTransform.sizeDelta = layout.cellSize;
            flecks.transform.position = Center(at);
            flecks.Present(style, ink, strong);
            activeFlecks.Add((flecks, delay, duration));
        }

        public void AnimateMove(int id, Cell from, Cell[] path, float t)
        {
            if (from.side != face || path == null || path.Length == 0 || !actors.TryGetValue(id, out var actor) || !actor.gameObject.activeSelf) return;
            float step = t * path.Length;
            int i = Mathf.Min(Mathf.FloorToInt(step), path.Length - 1);
            Cell before = i > 0 ? path[i - 1] : from;
            actor.transform.position = Vector3.Lerp(Center(before), Center(path[i]), step - i);
        }

        public void DrawEffect(string kind, Cell at, string label, int speed, Cell? from = null,
            float delay = 0, float duration = 0, float textScale = 1, float alpha = 1, string mapKind = null)
        {
            if (at.side != face || !game.Battle.Contains(at)) return;
            var prefab = kind == "mapEffect" ? game.Catalog.MapEffect(game.Battle.StageIndex,
                game.Battle.Stage.secondEffect?.kind.ToString() == mapKind && mapKind != null)?.Activation :
                effectPrefabs.FirstOrDefault(p => p.kind == kind)?.prefab;
            if (prefab == null) return;
            var item = Instantiate(prefab, effects, false);
            if (label == null) ((RectTransform)item.transform).sizeDelta = layout.cellSize;
            Vector3 to = Center(at);
            Vector3? origin = from is Cell originCell && originCell.side == face && game.Battle.Contains(originCell)
                ? Center(originCell) : (Vector3?)null;
            item.Present(origin ?? to, label, speed, textScale, alpha);
            item.Animate(-1, null, 0);
            activeEffects.Add((item, origin, to, delay, duration));
        }

        public void AnimateEffects(float elapsed, float duration, BattlePresentation profile, bool strong, float contact)
        {
            float height = View(new Cell(face, 0, 0)).Rect.TransformVector(Vector3.up * layout.cellSize.y).magnitude;
            foreach (var e in activeEffects)
            {
                float t = (elapsed - e.delay) / Mathf.Max(.01f, e.duration > 0 ? e.duration : duration - e.delay);
                var path = e.from.HasValue ? Vector3.Lerp(e.from.Value, e.to, t) : (Vector3?)null;
                e.view.Animate(t, path, height, e.from.HasValue && profile != null && profile.enhanced);
            }
            foreach (var e in activeFlecks) e.view.Show((elapsed - e.delay) / Mathf.Max(.01f, e.duration));
            if (profile == null || !profile.enhanced) return;

            float prep = Mathf.Max(.025f, contact);
            foreach (var p in lunges)
            {
                float t = elapsed < prep ? elapsed / prep : 1 - Mathf.SmoothStep(0, 1,
                    Mathf.InverseLerp(prep, Mathf.Max(prep + .04f, duration * .86f), elapsed));
                float thrust = elapsed < prep ? t * t - Mathf.Sin(t * Mathf.PI) * .28f : t;
                p.view.transform.position = p.home + p.direction * (thrust * height * profile.meleeReach * (p.ranged ? .36f : 1));
                p.view.DrawInk(1, 0, -p.direction.x * thrust * (p.ranged ? 9 : 15));
            }
            foreach (var p in reactions)
            {
                float t = Mathf.Clamp01((elapsed - p.delay) / Mathf.Max(.01f, profile.flashSeconds));
                if (elapsed < p.delay) continue;
                float kick = Mathf.Sin(t * Mathf.PI);
                p.view.transform.position = p.home + p.direction * (kick * height * profile.hitRecoil) +
                    Vector3.right * (Mathf.Sin(t * 23) * kick * height * .018f);
                p.view.DrawInk(1, (1 - t) * .85f, kick * 7);
            }
            foreach (var p in wipes)
            {
                float t = Mathf.Clamp01((elapsed - p.delay) / Mathf.Max(.01f, p.duration));
                p.view.DrawInk(p.reveal ? t : 1 - t, 0, 0);
                p.view.gameObject.SetActive(p.reveal || t < 1);
            }
            if (strong && !miniature && profile.strongImpacts)
            {
                if (!shaking) rest = ((RectTransform)transform).anchoredPosition;
                shaking = true;
                float age = elapsed - contact;
                float fade = age < 0 ? 0 : 1 - Mathf.Clamp01(age / .17f);
                ((RectTransform)transform).anchoredPosition = rest + new Vector2(Mathf.Sin(age * 83),
                    Mathf.Sin(age * 62) * .58f) * (fade * profile.shakePixels);
            }
        }

        public void ClearEffects()
        {
            foreach (var e in activeEffects) { e.view.gameObject.SetActive(false); Destroy(e.view.gameObject); }
            activeEffects.Clear();
            foreach (var e in activeFlecks) { e.view.gameObject.SetActive(false); Destroy(e.view.gameObject); }
            activeFlecks.Clear();
            foreach (var p in lunges) { p.view.transform.position = p.home; p.view.DrawInk(1, 0, 0); }
            foreach (var p in reactions) { p.view.transform.position = p.home; p.view.DrawInk(1, 0, 0); }
            foreach (var p in wipes)
            {
                if (p.reveal) p.view.DrawInk(1, 0, 0);
                else
                {
                    p.view.gameObject.SetActive(false);
                    actorCells.Remove(p.id);
                }
            }
            lunges.Clear();
            reactions.Clear();
            wipes.Clear();
            if (shaking) ((RectTransform)transform).anchoredPosition = rest;
            shaking = false;
        }
    }
}
