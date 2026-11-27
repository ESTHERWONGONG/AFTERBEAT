using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    // Only the title lobby uses unscaled time. Gameplay beats still use the audio DSP clock.
    [DisallowMultipleComponent]
    public sealed class AfterbeatTitleLetterMotion : MonoBehaviour
    {
        TextMeshProUGUI lettering;
        Material ink;
        AfterbeatTitleLightStrokes glints;
        float age;
        public float MotionAge => age;
        public float LightSweep => Mathf.Repeat((age + .7f) / 5.8f, 1f) * 1.7f - .35f;
        public float GlowStrength { get; private set; }

        void Awake()
        {
            lettering = GetComponent<TextMeshProUGUI>();
            if (!lettering) return;
            ink = lettering.fontMaterial;
            var node = new GameObject("TitleLetterGlints", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)node.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            // Local glyph positions use the text pivot; keep the small light mesh in that same space.
            rect.pivot = lettering.rectTransform.pivot;
            glints = node.AddComponent<AfterbeatTitleLightStrokes>();
            glints.raycastTarget = false;
        }

        void OnEnable()
        {
            age = 0;
            if (!lettering) lettering = GetComponent<TextMeshProUGUI>();
            if (lettering) lettering.OnPreRenderText += ShapeLetters;
            if (glints) glints.enabled = true;
        }

        void OnDisable()
        {
            if (lettering) lettering.OnPreRenderText -= ShapeLetters;
            if (glints) glints.enabled = false;
            transform.localScale = Vector3.one;
        }

        void LateUpdate()
        {
            if (!lettering) return;
            age += Time.unscaledDeltaTime;
            transform.localScale = Vector3.one;
            // A moving light band and a short warm tail; the Roman engraving itself stays still.
            float inside = Mathf.SmoothStep(0, 1, Mathf.Clamp01((LightSweep + .12f) / .2f)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((LightSweep - .95f) / .22f)));
            GlowStrength = .07f + .14f * inside;
            if (ink && ink.HasProperty("_UnderlayColor"))
                ink.SetColor("_UnderlayColor", new Color(1f, .70f, .28f, GlowStrength));
            lettering.ForceMeshUpdate();
        }

        void ShapeLetters(TMP_TextInfo text)
        {
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            for (int i = 0; i < text.characterCount; i++)
            {
                var c = text.characterInfo[i]; if (!c.isVisible) continue;
                min = Mathf.Min(min, c.bottomLeft.x); max = Mathf.Max(max, c.topRight.x);
            }
            float width = Mathf.Max(1, max - min);
            if (glints) glints.Begin();
            for (int i = 0; i < text.characterCount; i++)
            {
                var c = text.characterInfo[i]; if (!c.isVisible) continue;
                var mesh = text.meshInfo[c.materialReferenceIndex]; int vertex = c.vertexIndex;
                for (int k = 0; k < 4; k++)
                {
                    float u = (mesh.vertices[vertex + k].x - min) / width;
                    float delta = u - LightSweep;
                    float band = Mathf.Exp(-Mathf.Pow(delta / .13f, 2));
                    float edge = Mathf.Exp(-Mathf.Pow((delta - .035f) / .045f, 2));
                    float tail = delta < 0 ? Mathf.Exp(delta / .19f) * .38f : 0;
                    bool top = k == 1 || k == 2;
                    Color ivory = top ? new Color(.94f, .79f, .50f, 1) : new Color(.72f, .51f, .24f, 1);
                    Color gold = top ? new Color(1f, .87f, .47f, 1) : new Color(.95f, .62f, .20f, 1);
                    Color face = Color.Lerp(ivory, gold, Mathf.Clamp01(band * .90f + tail));
                    mesh.colors32[vertex + k] = Color.Lerp(face, new Color(1, .94f, .72f, 1), edge * .72f);
                }
                float centre = ((c.bottomLeft.x + c.topRight.x) * .5f - min) / width;
                float sparkle = Mathf.Exp(-Mathf.Pow((centre - LightSweep) / .075f, 2));
                if (glints && sparkle > .025f)
                {
                    bool upper = i % 2 == 0;
                    Vector2 at = upper ? (Vector2)c.topRight : (Vector2)c.bottomLeft;
                    float radius = Mathf.Clamp((c.topRight.y - c.bottomLeft.y) * .06f, 2.2f, 5);
                    glints.Add(at, radius, sparkle);
                }
            }
            if (glints) glints.Finish();
        }
    }

    // Tiny untextured gold stars attached to glyph corners, never a duplicate raster logo.
    internal sealed class AfterbeatTitleLightStrokes : MaskableGraphic
    {
        readonly Vector2[] points = new Vector2[32];
        readonly float[] sizes = new float[32], weights = new float[32];
        int count;
        internal void Begin() { count = 0; }
        internal void Add(Vector2 point, float size, float strength)
        {
            if (count == points.Length) return;
            points[count] = point; sizes[count] = size; weights[count++] = strength;
        }
        bool pendingGeometry;
        internal void Finish() { pendingGeometry = true; }
        void LateUpdate()
        {
            if (!pendingGeometry || CanvasUpdateRegistry.IsRebuildingGraphics() || CanvasUpdateRegistry.IsRebuildingLayout()) return;
            pendingGeometry = false;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            for (int i = 0; i < count; i++)
            {
                float r = sizes[i], alpha = weights[i];
                Fan(vertices, points[i], r * 1.9f, r * 1.9f, new Color(1f, .63f, .19f, alpha * .13f));
                Fan(vertices, points[i], r * 1.2f, r * .15f, new Color(1f, .83f, .43f, alpha * .80f));
                Fan(vertices, points[i], r * .15f, r, new Color(1f, .91f, .66f, alpha * .88f));
                Fan(vertices, points[i], r * .24f, r * .24f, new Color(1f, .98f, .88f, alpha));
            }
        }
        static void Fan(VertexHelper vertices, Vector2 at, float x, float y, Color core)
        {
            int start = vertices.currentVertCount;
            vertices.AddVert(at, core, Vector2.zero);
            Color edge = core; edge.a = 0;
            vertices.AddVert(at + new Vector2(0, y), edge, Vector2.zero);
            vertices.AddVert(at + new Vector2(x, 0), edge, Vector2.zero);
            vertices.AddVert(at + new Vector2(0, -y), edge, Vector2.zero);
            vertices.AddVert(at + new Vector2(-x, 0), edge, Vector2.zero);
            for (int i = 0; i < 4; i++) vertices.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 4);
        }
    }
}
