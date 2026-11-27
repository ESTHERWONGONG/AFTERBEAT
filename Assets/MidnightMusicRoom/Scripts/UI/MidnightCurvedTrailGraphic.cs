using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom.UI
{
    /// <summary>
    /// Curved, gradually glowing note trail; UI mesh, no sprite sheet or shader required.
    /// Points are expressed in the parent full-screen RectTransform's local coordinates.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MidnightCurvedTrailGraphic : MaskableGraphic
    {
        private Vector2 p0, p1, p2, p3;
        private float progress;
        public float lineWidth = 2.5f;
        public float bloomWidth = 11f;

        public void SetCurve(Vector2 from, Vector2 control1, Vector2 control2, Vector2 to, float t)
        {
            p0 = from; p1 = control1; p2 = control2; p3 = to;
            progress = Mathf.Clamp01(t);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int segments = Mathf.Max(2, Mathf.CeilToInt(progress * 42f));
            // Glowing thin-gold curve with a broad low-alpha halo beneath it.
            DrawStrip(vh, segments, bloomWidth, .12f);
            DrawStrip(vh, segments, lineWidth, .78f);
        }

        private void DrawStrip(VertexHelper vh, int segments, float width, float opacity)
        {
            int offset = vh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float t = progress * i / segments;
                Vector2 pos = Bezier(t);
                Vector2 tangent = BezierTangent(t).normalized;
                Vector2 normal = new Vector2(-tangent.y, tangent.x) * width * .5f;
                // Fades toward the sky, glowing brightly as the note nears judgment.
                float a = Mathf.Lerp(.05f, .95f, i / (float)segments) * opacity;
                Color32 c = new Color(1f, .70f, .31f, a);
                UIVertex v = UIVertex.simpleVert;
                v.color = c;
                v.position = pos + normal;
                vh.AddVert(v);
                v.position = pos - normal;
                vh.AddVert(v);
                if (i > 0)
                {
                    int prev = offset + (i - 1) * 2;
                    int cur = offset + i * 2;
                    vh.AddTriangle(prev, cur, cur + 1);
                    vh.AddTriangle(prev, cur + 1, prev + 1);
                }
            }
        }

        private Vector2 Bezier(float t)
        {
            float u = 1f - t;
            return u*u*u*p0 + 3f*u*u*t*p1 + 3f*u*t*t*p2 + t*t*t*p3;
        }

        private Vector2 BezierTangent(float t)
        {
            float u = 1f-t;
            return 3f*u*u*(p1-p0) + 6f*u*t*(p2-p1) + 3f*t*t*(p3-p2);
        }
    }
}
