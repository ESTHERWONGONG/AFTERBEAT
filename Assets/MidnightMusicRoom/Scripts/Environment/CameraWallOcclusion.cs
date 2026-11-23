using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>
    /// Keeps a fixed camera position/orientation. Only small wall segments that intersect a subject's
    /// camera sight line fade; the collider and other opaque occlusion walls remain intact.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class CameraWallOcclusion : MonoBehaviour
    {
        public Camera camera;
        public Transform target;
        public Transform[] additionalTargets = new Transform[0];
        [Range(.05f, .8f)] public float fadedAlpha = .08f;
        [Min(0)] public float neighboringWallSpan=3.6f;
        [Min(.1f)] public float fadeSpeed = 10f;
        public LayerMask wallLayers = ~0;
        public bool includeFurniture;

        readonly Dictionary<Transform, SegmentState> states = new Dictionary<Transform, SegmentState>();
        readonly HashSet<Transform> occluding = new HashSet<Transform>();
        readonly List<Transform> dead = new List<Transform>();
        static readonly float[] Heights = { .2f, .8f, 1.2f };

        sealed class RendererState
        {
            public Renderer Renderer;
            public Material[] Opaque;
            public Material[] Transparent;
            public Color[] Colors;
            public ShadowCastingMode Shadows;
        }

        sealed class SegmentState
        {
            public RendererState[] Renderers;
            public float Alpha = 1f;
            public bool IsTransparent;
        }

        void LateUpdate()
        {
            Camera view = camera != null ? camera : Camera.main;
            occluding.Clear();
            if (view != null && target != null)
            {
                FindOccluders(view.transform.position, target);
                if (additionalTargets != null)
                    foreach (Transform subject in additionalTargets)
                        if (subject != null && subject.gameObject.activeInHierarchy) FindOccluders(view.transform.position, subject);
            }

            foreach (Transform segment in occluding)
                if (!states.ContainsKey(segment)) states.Add(segment, CreateState(segment));

            dead.Clear();
            foreach (KeyValuePair<Transform, SegmentState> pair in states)
            {
                if (pair.Key == null) { DisposeState(pair.Value, false); dead.Add(pair.Key); continue; }
                bool fade = occluding.Contains(pair.Key);
                SegmentState state = pair.Value;
                state.Alpha = Mathf.MoveTowards(state.Alpha, fade ? fadedAlpha : 1f, Time.unscaledDeltaTime * fadeSpeed);
                bool transparent = fade || state.Alpha < .999f;
                foreach (RendererState renderer in state.Renderers)
                {
                    if (renderer.Renderer == null) continue;
                    if (transparent != state.IsTransparent)
                    {
                        renderer.Renderer.sharedMaterials = transparent ? renderer.Transparent : renderer.Opaque;
                        renderer.Renderer.shadowCastingMode = transparent ? ShadowCastingMode.Off : renderer.Shadows;
                    }
                    if (transparent)
                        for (int i = 0; i < renderer.Transparent.Length; i++)
                        {
                            Material material = renderer.Transparent[i];
                            if (material == null) continue;
                            Color color = renderer.Colors[i];
                            color.a = state.Alpha;
                            material.SetColor("_BaseColor", color);
                        }
                }
                state.IsTransparent = transparent;
            }
            foreach (Transform segment in dead) states.Remove(segment);
        }

        void FindOccluders(Vector3 origin, Transform subject)
        {
            foreach (float height in Heights)
            {
                Vector3 delta = subject.position + Vector3.up * height - origin;
                float distance = delta.magnitude;
                if (distance < .01f) continue;
                RaycastHit[] hits = Physics.RaycastAll(origin, delta / distance, distance - .025f,
                    wallLayers, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit hit in hits)
                {
                    Transform ancestor = hit.collider.transform;
                    while (ancestor != null && !ancestor.name.StartsWith("WallSegment_", System.StringComparison.Ordinal)&&
                        !(includeFurniture&&ancestor.name.StartsWith("BC1_",System.StringComparison.Ordinal)))
                        ancestor = ancestor.parent;
                    if (ancestor != null)
                    {
                        occluding.Add(ancestor);
                        if(ancestor.parent!=null)foreach(Transform neighbor in ancestor.parent)
                            if(neighbor.name.StartsWith("WallSegment_",System.StringComparison.Ordinal)&&Vector3.Distance(neighbor.position,ancestor.position)<=neighboringWallSpan)
                                occluding.Add(neighbor);
                    }
                }
            }
        }

        static SegmentState CreateState(Transform segment)
        {
            Renderer[] renderers = segment.GetComponentsInChildren<Renderer>(true);
            var result = new SegmentState { Renderers = new RendererState[renderers.Length] };
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer renderer = renderers[r];
                Material[] opaque = renderer.sharedMaterials;
                var entry = new RendererState {
                    Renderer = renderer, Opaque = opaque, Transparent = new Material[opaque.Length],
                    Colors = new Color[opaque.Length], Shadows = renderer.shadowCastingMode
                };
                for (int i = 0; i < opaque.Length; i++)
                {
                    if (opaque[i] == null) continue;
                    var material = new Material(opaque[i]) { name = opaque[i].name + "_CameraFade" };
                    entry.Colors[i] = material.GetColor("_BaseColor");
                    material.SetFloat("_Surface", 1f);
                    material.SetFloat("_Blend", 0f);
                    material.SetFloat("_ZWrite", 0f);
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetOverrideTag("RenderType", "Transparent");
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    material.DisableKeyword("_ALPHAMODULATE_ON");
                    material.renderQueue = (int)RenderQueue.Transparent;
                    entry.Transparent[i] = material;
                }
                result.Renderers[r] = entry;
            }
            return result;
        }

        void OnDisable()
        {
            foreach (SegmentState state in states.Values) DisposeState(state, true);
            states.Clear();
            occluding.Clear();
        }

        static void DisposeState(SegmentState state, bool restore)
        {
            foreach (RendererState renderer in state.Renderers)
            {
                if (restore && renderer.Renderer != null)
                {
                    renderer.Renderer.sharedMaterials = renderer.Opaque;
                    renderer.Renderer.shadowCastingMode = renderer.Shadows;
                }
                foreach (Material material in renderer.Transparent)
                    if (material != null)
                    {
                        if (Application.isPlaying) Object.Destroy(material); else Object.DestroyImmediate(material);
                    }
            }
        }
    }
}
