using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Art motion reads the gameplay DSP clock; pause and restart never create a second tempo.</summary>
    public sealed class ClockyardBeatRig : MonoBehaviour
    {
        public sealed class Part
        {
            public Transform target;
            public Quaternion rotation;
            public Vector3 scale;
            public Vector3 axis;
            public float degrees, period, offset, stretch;
            public Light light;
            public float intensity;
        }

        readonly List<Part> parts = new List<Part>();
        public BeatClock Clock { get; private set; }
        public int AnimatedPartCount => parts.Count;
        public float BeatPosition { get; private set; }

        public void Bind(BeatClock clock, Camera view = null)
        {
            Clock = clock;
            if (view != null) view.farClipPlane = Mathf.Max(view.farClipPlane, 220);
            Apply();
        }

        public void Sway(Transform target, Vector3 axis, float degrees, float beats = 4, float offset = 0)
        {
            parts.Add(new Part { target = target, rotation = target.localRotation, scale = target.localScale,
                axis = axis.normalized, degrees = degrees, period = Mathf.Max(1, beats), offset = offset });
        }

        public void Flame(Transform target, Light light = null)
        {
            parts.Add(new Part { target = target, rotation = target.localRotation, scale = target.localScale,
                stretch = .12f, period = 1, light = light, intensity = light != null ? light.intensity : 0 });
        }

        void LateUpdate() { Apply(); }

        void Apply()
        {
            BeatPosition = Clock != null && Clock.IsRunning && Clock.CurrentBeat >= 0 ? Clock.CurrentBeat + Clock.Phase : 0;
            bool running = Clock != null && Clock.IsRunning && Clock.CurrentBeat >= 0;
            foreach (var part in parts)
            {
                if (part.target == null) continue;
                float wave = running ? Mathf.Sin((BeatPosition / part.period + part.offset) * Mathf.PI * 2) : 0;
                part.target.localRotation = part.rotation * Quaternion.AngleAxis(part.degrees * wave, part.axis);
                if (part.stretch > 0)
                {
                    float pulse = running ? Mathf.Exp(-Clock.Phase * 8) : 0;
                    part.target.localScale = Vector3.Scale(part.scale, new Vector3(1 - pulse * .035f, 1 + pulse * part.stretch, 1 - pulse * .035f));
                    if (part.light != null) part.light.intensity = part.intensity * (1 + pulse * .08f);
                }
            }
        }

        void OnDisable()
        {
            foreach (var part in parts) if (part.target != null)
            { part.target.localRotation = part.rotation; part.target.localScale = part.scale; if (part.light != null) part.light.intensity = part.intensity; }
        }
    }
}
