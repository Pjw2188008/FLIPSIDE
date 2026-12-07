using System;
using System.Collections.Generic;
using System.Linq;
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
        [SerializeField] private BoardCellView cellPrefab;
        [SerializeField] private UnitView playerPrefab;
        [SerializeField] private bool miniature;
        [SerializeField] private Image faceBacking;
        [SerializeField] private Sprite frontPaper, backPaper;
        [SerializeField] private MarkerPrefab[] markerPrefabs;
        [SerializeField] private EffectPrefab[] effectPrefabs;

        private BoardCellView[] cells;
        private NotebookGame game;
        private int face;
        private readonly Dictionary<int, UnitView> actors = new Dictionary<int, UnitView>();
        private readonly List<(BattleEffectView view, Vector3? from, Vector3 to)> activeEffects =
            new List<(BattleEffectView, Vector3?, Vector3)>();

        public void Connect(NotebookGame controller)
        {
            game = controller;
            cells = tiles.GetComponentsInChildren<BoardCellView>(true);
            if (cells.Length == 0)
                cells = Enumerable.Range(0, 49).Select(_ => Instantiate(cellPrefab, tiles, false)).ToArray();
            for (int i = 0; i < cells.Length; i++)
            {
                int x = i % 7, y = i / 7;
                cells[i].Bind(
                    () => { if (miniature) game.InspectSide(face); else game.ClickCell(new Cell(face, x, y)); },
                    () => game.HoverCell(new Cell(face, x, y)),
                    () => game.ExitCell(new Cell(face, x, y)));
            }
        }

        private BoardCellView View(Cell q) => cells[q.y * 7 + q.x];
        private Vector3 Center(Cell q) => View(q).Rect.TransformPoint(View(q).Rect.rect.center);

        public void Render(NotebookGame controller, int side, ActionPreview preview, Target target, Enemy focus)
        {
            face = side;
            faceBacking.sprite = face == 0 ? frontPaper : backPaper;
            var battle = controller.Battle;
            foreach (var q in Battle.Cells(side))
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
                cell.Preview(hit != null && !miniature ? $"-{hit.Total}" : "");
            }
            if (battle.Phase == Phase.Battle)
            {
                var mode = controller.Threat;
                foreach (var enemy in battle.Alive)
                {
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
            foreach (var actor in actors.Values) actor.gameObject.SetActive(false);
            if (battle.Phase != Phase.Title && battle.Player.At.side == side)
                Present(-1, playerPrefab, battle.Player, battle.Player.At, false, false);
            foreach (var enemy in battle.Alive.Where(e => e.Boss || e.At.side == side))
                Present(enemy.Id, controller.Catalog.Enemy(enemy.Type.id)?.UnitPrefab, enemy,
                    new Cell(side, enemy.At.x, enemy.At.y), enemy.Boss && side == (battle.Turn % 2 == 1 ? 0 : 1),
                    focus == enemy || controller.Frame?.Enemy == enemy);
        }

        private void Mark(Cell q, Marker marker, int count = 0)
        {
            if (q.side != face) return;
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
            if (at.side != face) return;
            var prefab = effectPrefabs.FirstOrDefault(p => p.kind == kind)?.prefab;
            if (prefab == null) return;
            var item = Instantiate(prefab, effects, false);
            if (label == null) ((RectTransform)item.transform).sizeDelta = layout.cellSize;
            Vector3 to = Center(at);
            Vector3? origin = from.HasValue && from.Value.side == face ? Center(from.Value) : (Vector3?)null;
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
