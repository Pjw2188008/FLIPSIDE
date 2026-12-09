using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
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
        private readonly List<(BattleEffectView view, Vector3? from, Vector3 to)> activeEffects =
            new List<(BattleEffectView, Vector3?, Vector3)>();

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
        private Vector3 Center(Cell q) => View(q).Rect.TransformPoint(View(q).Rect.rect.center);

        public void Render(NotebookGame controller, int side, ActionPreview preview, Target target, Enemy focus)
        {
            face = side;
            faceBacking.sprite = face == 0 ? frontPaper : backPaper;
            var battle = controller.Battle;
            Resize(battle.Width, battle.Height);
            var mapAsset = battle.MapEffect == null ? null : controller.Catalog.MapEffect(battle.StageIndex);
            var pressure = battle.MapPressurePreview(target).ToDictionary(hit => hit.cell, hit => hit.damage);
            foreach (var q in battle.BoardCells(side))
            {
                var cell = View(q);
                cell.SetTerrain(controller.Catalog.Terrain(battle.TerrainAt(q)), miniature);
                cell.RefreshMarkers();
                if (q == battle.Player.At.Reverse) Mark(q, Marker.Mirror);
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
                if (pressure.TryGetValue(q, out int echo)) prediction += $" ↔-{echo}";
                if (!miniature && preview == null && focus?.Type.push > 0 &&
                    controller.Threat == NotebookGame.ThreatMode.Attack && battle.Phase == Phase.Battle &&
                    battle.EnemyPushPreview(focus, q) is Cell pushed)
                    prediction = pushed.x > q.x ? "→" : pushed.x < q.x ? "←" : pushed.y > q.y ? "↓" : "↑";
                cell.Preview(prediction.TrimStart());
            }
            if (mapAsset != null && mapTilePrefab != null)
                foreach (var mark in battle.MapMarks.Where(mark => mark.cell.side == side))
                    View(mark.cell).MarkMap(mapTilePrefab, mapAsset, mark.kind);
            if (battle.Phase == Phase.Battle)
            {
                var mode = controller.Threat;
                foreach (var enemy in battle.Alive)
                {
                    if (enemy.Boss && !controller.ShowBossRanges) continue;
                    if (!enemy.Boss && (mode == NotebookGame.ThreatMode.Off ||
                        mode != NotebookGame.ThreatMode.All && enemy != focus || preview != null)) continue;
                    var range = battle.EnemyRanges(enemy);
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
            var rect = (RectTransform)view.transform;
            rect.sizeDelta = layout.cellSize;
            rect.position = Center(at);
            view.Present(unit, miniature, weak, acting);
        }

        public void Pulse(int id, int speed)
        {
            if (actors.TryGetValue(id, out var actor)) actor.Pulse(speed);
        }

        public void AnimateMove(int id, Cell from, Cell[] path, float t)
        {
            if (from.side != face || path == null || path.Length == 0 || !actors.TryGetValue(id, out var actor) || !actor.gameObject.activeSelf) return;
            float step = t * path.Length;
            int i = Mathf.Min(Mathf.FloorToInt(step), path.Length - 1);
            Cell before = i > 0 ? path[i - 1] : from;
            actor.transform.position = Vector3.Lerp(Center(before), Center(path[i]), step - i);
        }

        public void DrawEffect(string kind, Cell at, string label, int speed, Cell? from = null)
        {
            if (at.side != face || !game.Battle.Contains(at)) return;
            var prefab = kind == "mapEffect" ? game.Catalog.MapEffect(game.Battle.StageIndex)?.Activation :
                effectPrefabs.FirstOrDefault(p => p.kind == kind)?.prefab;
            if (prefab == null) return;
            var item = Instantiate(prefab, effects, false);
            if (label == null) ((RectTransform)item.transform).sizeDelta = layout.cellSize;
            Vector3 to = Center(at);
            Vector3? origin = from is Cell originCell && originCell.side == face && game.Battle.Contains(originCell)
                ? Center(originCell) : (Vector3?)null;
            item.Present(origin ?? to, label, speed);
            activeEffects.Add((item, origin, to));
        }

        public void AnimateEffects(float t)
        {
            float height = View(new Cell(face, 0, 0)).Rect.TransformVector(Vector3.up * layout.cellSize.y).magnitude;
            foreach (var e in activeEffects)
                e.view.Animate(t, e.from.HasValue ? Vector3.Lerp(e.from.Value, e.to, t) : (Vector3?)null, height);
        }

        public void ClearEffects()
        {
            foreach (var e in activeEffects) { e.view.gameObject.SetActive(false); Destroy(e.view.gameObject); }
            activeEffects.Clear();
        }
    }
}
