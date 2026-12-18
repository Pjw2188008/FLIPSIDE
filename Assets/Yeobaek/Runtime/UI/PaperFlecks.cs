using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 종이와 잉크 파편을 UI 메시로 그린다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PaperFlecks : MaskableGraphic
    {
        public enum Style { Graphite, Healing, Shield, Up, Down, Tear, Fold, ReverseInk, Pencil }

        [Range(3, 18)] [SerializeField] private int pieces = 9;
        [Range(.1f, 1)] [SerializeField] private float spread = .48f;
        [Range(.01f, .12f)] [SerializeField] private float grainSize = .037f;
        private Style style;
        private float t;
        private bool strong;

        public void Present(Style kind, Color ink, bool large)
        {
            style = kind;
            color = ink;
            strong = large;
            Show(0);
        }

        public void Show(float progress)
        {
            t = Mathf.Clamp01(progress);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float alpha = Mathf.Sin(t * Mathf.PI) * color.a;
            if (alpha <= 0) return;
            var ink = new Color(color.r, color.g, color.b, alpha);
            float size = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height);
            if (style == Style.Shield || style == Style.Healing)
            {
                int edges = style == Style.Shield ? 5 : 14;
                for (int i = 0; i < edges; i++)
                {
                    float a = Mathf.PI * (.5f + 2f * i / edges);
                    float b = Mathf.PI * (.5f + 2f * (i + 1) / edges);
                    float radius = size * Mathf.Lerp(.37f, .48f, t);
                    Line(mesh, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                        new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, size * grainSize, ink);
                }
                return;
            }
            if (style is Style.Up or Style.Down)
            {
                float direction = style == Style.Up ? 1 : -1;
                float y = size * direction * Mathf.Lerp(.14f, .44f, t);
                var tip = new Vector2(0, y);
                var tail = new Vector2(0, y - direction * size * .36f);
                Line(mesh, tip, tail, size * grainSize, ink);
                Line(mesh, tip, tip + new Vector2(-.11f, -.14f * direction) * size, size * grainSize, ink);
                Line(mesh, tip, tip + new Vector2(.11f, -.14f * direction) * size, size * grainSize, ink);
                if (style == Style.Down)
                    Line(mesh, tail + Vector2.left * size * .14f, tail + Vector2.right * size * .14f, size * grainSize, ink);
                return;
            }
            if (style is Style.Fold or Style.Pencil)
            {
                for (int i = 0; i < 6; i++)
                {
                    float x = size * (-.42f + i * .15f);
                    float y = style == Style.Fold ? Mathf.Sin(t * Mathf.PI) * size * .17f * (1 - Mathf.Abs(x / size)) :
                        x * .72f;
                    if (style == Style.Fold)
                    {
                        var shadow = new Color(ink.r * .48f, ink.g * .48f, ink.b * .48f, ink.a * .26f);
                        Line(mesh, new Vector2(x, y - size * .07f), new Vector2(x + size * .13f, y - size * .035f),
                            size * .12f, shadow);
                    }
                    Line(mesh, new Vector2(x, y), new Vector2(x + size * .1f, y + size * .07f), size * grainSize, ink);
                }
                return;
            }
            int count = pieces + (strong ? 4 : 0);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float travel = size * (spread + (i % 3) * .04f) * Mathf.Sqrt(t) * (strong ? 1.2f : 1);
                var point = direction * travel;
                if (style == Style.Tear) point.y -= size * t * t * .58f;
                float radius = size * grainSize * (1 + (i % 3) * .34f) * (1 - t * .45f);
                if (style == Style.ReverseInk) radius *= 1 + t * 2;
                Line(mesh, point - direction * radius, point + direction * radius, radius, ink);
            }
        }

        private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color color)
        {
            var offset = Vector2.Perpendicular((b - a).normalized) * width * .5f;
            int start = mesh.currentVertCount;
            mesh.AddVert(a - offset, color, Vector2.zero);
            mesh.AddVert(a + offset, color, Vector2.zero);
            mesh.AddVert(b + offset, color, Vector2.zero);
            mesh.AddVert(b - offset, color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
