using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Only fades the followed girl's visuals when a rear camera must become a close-up.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RearFollowCameraRig))]
    [DefaultExecutionOrder(1100)]
    public sealed class CameraNearSubjectFade : MonoBehaviour
    {
        [Min(.1f)] public float fadeStartDistance = .9f;
        [Min(.01f)] public float fullyFadedDistance = .35f;
        [Range(0, 1)] public float minimumAlpha = .08f;
        [Range(.02f, .3f)] public float fadeSmoothTime = .08f;
        public float CurrentAlpha { get; private set; } = 1f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");
        readonly List<RendererState> states = new List<RendererState>();
        MaterialPropertyBlock globalBlock;
        RearFollowCameraRig rig;
        Transform subject;
        float alphaVelocity;

        sealed class RendererState
        {
            public Renderer Renderer;
            public Material[] Originals, Faded;
            public MaterialPropertyBlock[] OriginalBlocks, WorkingBlocks;
            public bool[] HadBlock;
            public int[] ColorProperties;
            public Color[] Colors;
            public ShadowCastingMode Shadows;
        }

        void OnEnable()
        {
            rig = GetComponent<RearFollowCameraRig>();
            globalBlock = new MaterialPropertyBlock();
            CurrentAlpha = 1f;
            alphaVelocity = 0;
        }

        void LateUpdate()
        {
            if(globalBlock==null)globalBlock=new MaterialPropertyBlock();
            if (rig == null || rig.OutputCamera == null || rig.ignoredRoot == null)
            {
                Release();
                subject = null;
                CurrentAlpha = 1f;
                alphaVelocity = 0;
                return;
            }
            if (subject != rig.ignoredRoot)
            {
                Release();
                subject = rig.ignoredRoot;
                CurrentAlpha = 1f;
                alphaVelocity = 0;
            }
            if (rig.Paused) return;

            float end = Mathf.Min(fullyFadedDistance, fadeStartDistance - .01f);
            float target = Mathf.Lerp(minimumAlpha, 1f,
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(end, fadeStartDistance, rig.CurrentDistance)));
            CurrentAlpha = Mathf.SmoothDamp(CurrentAlpha, target, ref alphaVelocity,
                Mathf.Max(.02f, fadeSmoothTime), Mathf.Infinity, Mathf.Min(Time.unscaledDeltaTime, .1f));
            if (target >= .999f && CurrentAlpha >= .999f)
            {
                CurrentAlpha = 1f;
                alphaVelocity = 0;
                Release();
                return;
            }
            if (states.Count == 0)
                foreach (var renderer in subject.GetComponentsInChildren<Renderer>(true))
                    states.Add(Bind(renderer));

            for (int r = states.Count - 1; r >= 0; r--)
            {
                var state = states[r];
                if (state.Renderer == null)
                {
                    RestoreAndDispose(state);
                    states.RemoveAt(r);
                    continue;
                }
                if (!UsesFadedMaterials(state))
                {
                    // A costume/weapon/material may be replaced while faded. Keep external
                    // replacements, remove our surviving clones, and bind that new material set.
                    var renderer = state.Renderer;
                    RestoreAndDispose(state);
                    state = states[r] = Bind(renderer);
                }
                state.Renderer.GetPropertyBlock(globalBlock);
                for (int i = 0; i < state.Faded.Length; i++)
                {
                    int property = state.ColorProperties[i];
                    if (property == -1) continue;
                    // Actor.Tick owns the global block. Indexed blocks take precedence, so copy
                    // its current hurt color while retaining our alpha and original indexed data.
                    Color color = globalBlock.HasColor(property) ? globalBlock.GetColor(property) : state.Colors[i];
                    color.a *= CurrentAlpha;
                    state.WorkingBlocks[i].SetColor(property, color);
                    state.Renderer.SetPropertyBlock(state.WorkingBlocks[i], i);
                }
            }
        }

        static RendererState Bind(Renderer renderer)
        {
            Material[] originals = renderer.sharedMaterials;
            var state = new RendererState
            {
                Renderer = renderer, Originals = originals, Faded = new Material[originals.Length],
                OriginalBlocks = new MaterialPropertyBlock[originals.Length],
                WorkingBlocks = new MaterialPropertyBlock[originals.Length], HadBlock = new bool[originals.Length],
                Colors = new Color[originals.Length], ColorProperties = new int[originals.Length],
                Shadows = renderer.shadowCastingMode
            };
            for (int i = 0; i < originals.Length; i++)
            {
                var before = state.OriginalBlocks[i] = new MaterialPropertyBlock();
                var working = state.WorkingBlocks[i] = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(before, i);
                renderer.GetPropertyBlock(working, i);
                state.HadBlock[i] = !before.isEmpty;
                var original = originals[i];
                int property = original != null && original.HasProperty(BaseColor) ? BaseColor :
                    original != null && original.HasProperty(LegacyColor) ? LegacyColor : -1;
                state.ColorProperties[i] = property;
                if (original == null) continue;
                state.Colors[i] = property == -1 ? Color.white :
                    before.HasColor(property) ? before.GetColor(property) : original.GetColor(property);
                var material = new Material(original) { name = original.name + "_NearCameraFade", hideFlags = HideFlags.DontSave };
                state.Faded[i] = material;
                SetFloatIfPresent(material, "_Surface", 1);
                SetFloatIfPresent(material, "_Blend", 0);
                SetFloatIfPresent(material, "_Mode", 3);
                SetFloatIfPresent(material, "_AlphaClip", 0);
                SetFloatIfPresent(material, "_ZWrite", 0);
                SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloatIfPresent(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                SetFloatIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.One);
                SetFloatIfPresent(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.DisableKeyword("_ALPHAMODULATE_ON");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            renderer.sharedMaterials = state.Faded;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return state;
        }

        static void SetFloatIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        static bool UsesFadedMaterials(RendererState state)
        {
            var current = state.Renderer.sharedMaterials;
            if (current.Length != state.Faded.Length) return false;
            for (int i = 0; i < current.Length; i++) if (current[i] != state.Faded[i]) return false;
            return true;
        }

        static void RestoreAndDispose(RendererState state)
        {
            if (state.Renderer != null)
            {
                var current = state.Renderer.sharedMaterials;
                // Restore only slots we still own. Never put an old costume back over a new one.
                for (int i = 0; i < current.Length; i++)
                    for (int j = 0; j < state.Faded.Length; j++)
                        if (state.Faded[j] != null && current[i] == state.Faded[j])
                        { current[i] = state.Originals[j]; break; }
                state.Renderer.sharedMaterials = current;
                for (int i = 0; i < current.Length && i < state.WorkingBlocks.Length; i++)
                    if (state.ColorProperties[i] != -1)
                        state.Renderer.SetPropertyBlock(state.HadBlock[i] ? state.OriginalBlocks[i] : null, i);
                if(state.Renderer.shadowCastingMode==ShadowCastingMode.Off)
                    state.Renderer.shadowCastingMode = state.Shadows;
            }
            foreach (var material in state.Faded)
                if (material != null)
                {
                    if (Application.isPlaying) Destroy(material);
                    else DestroyImmediate(material);
                }
        }

        void Release()
        {
            foreach (var state in states) RestoreAndDispose(state);
            states.Clear();
        }

        void OnDisable()
        {
            Release();
            subject = null;
            CurrentAlpha = 1f;
            alphaVelocity = 0;
        }

        void OnDestroy() { Release(); }
    }
}
