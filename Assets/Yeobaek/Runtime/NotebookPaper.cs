using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yeobaek
{
    public sealed partial class NotebookGame
    {
        private static readonly Color Ink = Hex(0x253556), Muted = Hex(0x536078), Blue = Hex(0x335CA4),
            Paper = Hex(0xFFFDF3), Background = Hex(0xEDE9DE), LineColor = Hex(0xCFCCBE),
            Purple = Hex(0x754B99), Red = Hex(0x9C4356), Orange = Hex(0x976320),
            Green = Hex(0x326A57), Teal = Hex(0x286775), PaleBlue = Hex(0xE4ECF8),
            PalePurple = Hex(0xF1E6F6), PaleRed = Hex(0xF7E2E0), PaleGold = Hex(0xF8E8BF);
        private readonly Dictionary<string, Texture2D> sketches = new Dictionary<string, Texture2D>();
        private readonly Dictionary<(int, Color, bool, TextAnchor, bool), GUIStyle> styles =
            new Dictionary<(int, Color, bool, TextAnchor, bool), GUIStyle>();
        private Font font;
        private GUIStyle clickable;

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        private static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
        private static Rect R(float x, float y, float w, float h) => new Rect(x, y, w, h);
        private static Rect Inset(Rect r, float margin) => R(r.x + margin, r.y + margin, r.width - 2 * margin, r.height - 2 * margin);

        private void InitialisePaper()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial Unicode MS", "Arial" }, 20);
            foreach (string id in new[] { "hero", "move", "charge", "now", "after", "pierce", "cross" })
                sketches[id] = Resources.Load<Texture2D>("Sketches/" + id);
            foreach (var enemy in rules.enemies) sketches[enemy.id] = Resources.Load<Texture2D>("Sketches/" + enemy.id);
        }

        private void ReleasePaper()
        {
            if (font != null) Destroy(font);
        }

        private GUIStyle TextStyle(int size, Color color, bool bold, TextAnchor anchor, bool wrap)
        {
            var key = (size, color, bold, anchor, wrap);
            if (styles.TryGetValue(key, out var style)) return style;
            style = new GUIStyle(GUI.skin.label)
            {
                font = font, fontSize = size, alignment = anchor, wordWrap = wrap,
                padding = new RectOffset(), fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
            };
            style.normal.textColor = color;
            styles[key] = style;
            return style;
        }

        private void Text(Rect r, string text, int size = 18, Color? color = null, bool bold = false,
            TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
            => GUI.Label(r, text ?? "", TextStyle(size, color ?? Ink, bold, align, wrap));

        private void Center(Rect r, string text, int size = 18, Color? color = null, bool bold = false)
            => Text(r, text, size, color, bold, TextAnchor.MiddleCenter);

        private static void Fill(Rect r, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Edge(Rect r, Color color, float width = 1)
        {
            Fill(R(r.x, r.y, r.width, width), color);
            Fill(R(r.x, r.yMax - width, r.width, width), color);
            Fill(R(r.x, r.y, width, r.height), color);
            Fill(R(r.xMax - width, r.y, width, r.height), color);
        }

        private static void Stroke(Vector2 a, Vector2 b, Color color, float width = 2)
        {
            if (Event.current.type != EventType.Repaint) return;
            var diff = b - a;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg, a);
            Fill(R(a.x, a.y - width / 2, diff.magnitude, width), color);
            GUI.matrix = matrix;
        }

        private void Icon(string name, Rect r, Color color)
        {
            if (Event.current.type != EventType.Repaint || !sketches.TryGetValue(name, out var art) || art == null) return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, art, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        private static void Panel(Rect r, Color? tint = null)
        {
            Fill(R(r.x + 2, r.y + 4, r.width, r.height), Hex(0xDFD9CC));
            Fill(r, tint ?? Paper);
            Edge(r, LineColor);
        }

        private bool IsHover(Rect r) => r.Contains(Event.current.mousePosition);

        private void Area(Rect r, Action act, bool enabled = true)
        {
            clickable ??= new GUIStyle(GUIStyle.none);
            using (new GuiEnabled(enabled))
                if (GUI.Button(r, GUIContent.none, clickable)) pending = act;
        }

        private void Button(Rect r, string label, Action act, bool enabled = true, bool primary = false, Color? accent = null)
        {
            Color tone = accent ?? Blue;
            Fill(r, enabled ? primary ? tone : IsHover(r) ? PaleBlue : Paper : Background);
            Edge(r, enabled && (primary || IsHover(r)) ? tone : LineColor);
            Center(r, label, 17, !enabled ? Muted : primary ? Paper : Ink, primary);
            Area(r, act, enabled);
        }

        private static void Grid(Rect r, float step, Color color)
        {
            for (float x = r.x; x <= r.xMax; x += step) Fill(R(x, r.y, 1, r.height), color);
            for (float y = r.y; y <= r.yMax; y += step) Fill(R(r.x, y, r.width, 1), color);
        }

        private readonly struct GuiEnabled : System.IDisposable
        {
            private readonly bool previous;
            public GuiEnabled(bool value) { previous = GUI.enabled; GUI.enabled = previous && value; }
            public void Dispose() => GUI.enabled = previous;
        }
    }
}
