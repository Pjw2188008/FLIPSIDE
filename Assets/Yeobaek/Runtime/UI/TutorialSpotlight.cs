using UnityEngine;
using UnityEngine.UI;

namespace Yeobaek
{
    // 다음 클릭 대상과 안내판을 제외한 화면을 어둡게 덮는다.
    // Draw the shade in canvas coordinates so scaling, letterboxing and grid layout
    // affect the hole and its actual button identically.
    public sealed class TutorialSpotlight : MaskableGraphic
    {
        [SerializeField] private RectTransform note;
        [SerializeField] private Color accent = new Color(1f, .71f, .13f);
        [SerializeField, Min(0)] private float padding = 3;
        [SerializeField, Min(1)] private float thickness = 4;
        private readonly Vector3[] corners = new Vector3[4];
        private Rect hole, paper;
        public RectTransform Target { get; private set; }

        public void Focus(Component control)
        {
            Target = control == null ? null : (RectTransform)control.transform;
            gameObject.SetActive(Target != null);
            if (Target != null) UpdateBounds();
        }

        private void LateUpdate() => UpdateBounds();

        private Rect BoundsOf(RectTransform item)
        {
            item.GetWorldCorners(corners);
            var min = rectTransform.InverseTransformPoint(corners[0]);
            var max = rectTransform.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void UpdateBounds()
        {
            if (Target == null || !Target.gameObject.activeInHierarchy) { Focus(null); return; }
            var next = Expand(BoundsOf(Target), padding);
            var panel = BoundsOf(note);
            if (next == hole && paper == panel) return;
            hole = next;
            paper = panel;
            SetVerticesDirty();
        }

        private static Rect Expand(Rect area, float amount) => Rect.MinMaxRect(
            area.xMin - amount, area.yMin - amount, area.xMax + amount, area.yMax + amount);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Target == null) return;
            void Quad(Rect r, Color32 tint)
            {
                if (r.width <= 0 || r.height <= 0) return;
                int i = mesh.currentVertCount;
                mesh.AddVert(new Vector3(r.xMin, r.yMin), tint, Vector2.zero);
                mesh.AddVert(new Vector3(r.xMin, r.yMax), tint, Vector2.zero);
                mesh.AddVert(new Vector3(r.xMax, r.yMax), tint, Vector2.zero);
                mesh.AddVert(new Vector3(r.xMax, r.yMin), tint, Vector2.zero);
                mesh.AddTriangle(i, i+1, i+2);
                mesh.AddTriangle(i, i+2, i+3);
            }
            // Four non-overlapping strips around each opening, including when
            // the final button lies inside the note.
            void Outside(Rect area, Rect cut, bool cutNote, Color tint)
            {
                void Paint(Rect r)
                {
                    if (cutNote) Outside(r, paper, false, tint);
                    else Quad(r, tint);
                }
                float l = Mathf.Clamp(cut.xMin, area.xMin, area.xMax);
                float r = Mathf.Clamp(cut.xMax, area.xMin, area.xMax);
                float b = Mathf.Clamp(cut.yMin, area.yMin, area.yMax);
                float t = Mathf.Clamp(cut.yMax, area.yMin, area.yMax);
                Paint(Rect.MinMaxRect(area.xMin, area.yMin, l, area.yMax));
                Paint(Rect.MinMaxRect(r, area.yMin, area.xMax, area.yMax));
                Paint(Rect.MinMaxRect(l, area.yMin, r, b));
                Paint(Rect.MinMaxRect(l, t, r, area.yMax));
            }
            Outside(rectTransform.rect, hole, true, color);
            Outside(Expand(hole, thickness), hole, false, accent);
            float x = hole.center.x, y = hole.yMax + thickness + 5;
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), accent, Vector2.zero);
            mesh.AddVert(new Vector3(x - 11, y + 14), accent, Vector2.zero);
            mesh.AddVert(new Vector3(x + 11, y + 14), accent, Vector2.zero);
            mesh.AddTriangle(n, n+1, n+2);
        }
    }
}
