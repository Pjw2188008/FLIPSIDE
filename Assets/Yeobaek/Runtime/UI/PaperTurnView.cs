using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Yeobaek
{
    // 전환 전 화면을 캡처해 휘어지는 종이처럼 표시한다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PaperTurnView : MaskableGraphic
    {
        [Min(8)] [SerializeField] private int strips = 30;
        [SerializeField] private bool invertCaptureY;
        private RenderTexture snapshot;
        private Rect sample;
        private BattlePresentation tuning;
        private float progress;
        private bool reverse;

        public static bool CanCapture => !Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        public override Texture mainTexture => snapshot != null ? snapshot : Texture2D.whiteTexture;

        public bool Capture(RectTransform page, int fromSide, BattlePresentation profile)
        {
            if (!CanCapture || Screen.width < 1 || Screen.height < 1) return false;
            var corners = new Vector3[4];
            page.GetWorldCorners(corners);
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            sample = Rect.MinMaxRect(Mathf.Clamp01(min.x / Screen.width), Mathf.Clamp01(min.y / Screen.height),
                Mathf.Clamp01(max.x / Screen.width), Mathf.Clamp01(max.y / Screen.height));
            if (sample.width <= 0 || sample.height <= 0) return false;
            if (snapshot == null || snapshot.width != Screen.width || snapshot.height != Screen.height)
            {
                ReleaseSnapshot();
                snapshot = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "FLIPSIDE · Turn snapshot",
                    filterMode = FilterMode.Bilinear
                };
                snapshot.Create();
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(snapshot);
            tuning = profile;
            reverse = (fromSide == 1) ^ profile.reverseTurnDirection;
            progress = 0;
            gameObject.SetActive(true);
            SetAllDirty();
            return true;
        }

        public void ShowProgress(float value)
        {
            progress = Mathf.Clamp01(value);
            SetVerticesDirty();
        }

        public void Finish() => gameObject.SetActive(false);

        protected override void OnDestroy()
        {
            ReleaseSnapshot();
            base.OnDestroy();
        }

        private void ReleaseSnapshot()
        {
            if (snapshot == null) return;
            snapshot.Release();
            Destroy(snapshot);
            snapshot = null;
        }

        // 화면 캡처를 여러 구간으로 나눠 전환 진행도에 따라 종이의 굴곡과 명암을 그린다.
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (tuning == null || snapshot == null || progress >= 1) return;
            var rect = rectTransform.rect;
            int count = Mathf.Max(8, strips);
            float turn = Mathf.SmoothStep(0, 1, progress);
            float front = Mathf.Lerp(1, -.12f, turn);
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.88f, 1, progress));
            for (int pass = 0; pass < 2; pass++)
            {
                bool castShadow = pass == 0;
                for (int i = 0; i <= count; i++)
                {
                    float along = (float)i / count;
                    float lift = Mathf.Max(0, along - front);
                    float angle = Mathf.Min(lift * 3.7f, 2.7f);
                    float bent = along - lift + Mathf.Sin(angle) * lift * tuning.curl;
                    // The free edge rolls back toward the binding, then settles.
                    float flutter = Mathf.Sin(along * 19 + progress * 14) * tuning.edgeFlutter * lift * fade;
                    float shade = Mathf.Clamp01(1 - tuning.shadow * Mathf.Sin(angle) - .25f * lift);
                    float x = reverse ? 1 - bent : bent;
                    float u = Mathf.Lerp(sample.xMin, sample.xMax, reverse ? 1 - along : along);
                    for (int edge = 0; edge <= 1; edge++)
                    {
                        float y = edge + (edge == 0 ? -1 : 1) * lift * tuning.curl * .17f + flutter;
                        var position = new Vector2(Mathf.LerpUnclamped(rect.xMin, rect.xMax, x),
                            Mathf.LerpUnclamped(rect.yMin, rect.yMax, y));
                        if (castShadow) position += new Vector2((reverse ? -1 : 1) * rect.width * lift * .055f,
                            -rect.height * lift * .035f);
                        float v = Mathf.Lerp(sample.yMin, sample.yMax, edge);
                        if (invertCaptureY) v = 1 - v;
                        var color = castShadow ? new Color(.19f, .14f, .12f, lift * tuning.shadow * fade) :
                            new Color(shade, shade, Mathf.Min(1, shade + .025f * lift), fade);
                        mesh.AddVert(position, color, new Vector2(u, v));
                    }
                    if (i == 0) continue;
                    int index = mesh.currentVertCount - 4;
                    mesh.AddTriangle(index, index + 1, index + 3);
                    mesh.AddTriangle(index, index + 3, index + 2);
                }
            }
        }
    }
}
