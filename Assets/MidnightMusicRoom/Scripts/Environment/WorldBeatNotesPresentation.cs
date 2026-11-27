using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Five pooled, depth-tested music notes in the room. Audio time owns every motion sample.</summary>
    [DefaultExecutionOrder(900)]
    public sealed class WorldBeatNotesPresentation : MonoBehaviour
    {
        public FreeRhythmCombatController game;
        public Vector3 roomCenter = new Vector3(0, 0, 5.2f);
        public float span = 2.6f;
        public float height = 2.8f;
        public float depth = 2.4f;
        public Transform leftEmitter, rightEmitter;

        public bool IsReady { get; private set; }
        public int SampleCount { get; private set; }
        public Vector3[] NoteWorldPositions => worldPositions == null ? Array.Empty<Vector3>() : (Vector3[])worldPositions.Clone();
        public Transform Root => transform;

        const int PoolSize = 5;
        const int TrailPoints = 15;
        const int FlightBeats = 4;
        const float LaneEntry = .60f;
        // Longest opaque part of the glyph at 900p, independent of camera distance and HUD animation.
        const float InkPixelsAt900 = 49f;
        const float ArrivalHold = .035f;
        const float ArrivalFadeEnd = .115f;
        const string ResourcePrefix = "MidnightHUD/";
        sealed class NoteSlot
        {
            public Transform Transform;
            public MeshRenderer Renderer, Glow;
            public Transform Glyph;
            public LineRenderer Trail, AccentTrail;
            public MaterialPropertyBlock Properties;
        }

        NoteSlot[] notes;
        Vector3[] worldPositions;
        Texture2D[] textures;
        // Longest luminous ink extent / canvas dimension of each supplied sprite (excluding its transparent border).
        // Size the drawn note to the target, so the glow padding does not shrink the musical symbol.
        static readonly float[] InkExtent = { .36f, .38f, .39f, .84f };
        Mesh quad;
        Material noteMaterial, trailMaterial, glowMaterial;
        Texture2D glowTexture, strandTexture;
        MidnightHudPresentation hud;
        RectTransform targetRect;
        Canvas targetCanvas;
        int textureId, tintId;
        bool sampled;
        double lastSongTime;
        float intensity = .2f;

        void Awake()
        {
            CreatePool();
        }

        public void Initialize(FreeRhythmCombatController source)
        {
            game = source;
            CreatePool();
            sampled = false;
            SampleCount = 0;
            intensity = .2f;
            SetVisible(false);
        }

        void CreatePool()
        {
            if (IsReady) return;
            // This is an independent world root, even if the component was attached under a HUD.
            if (transform.parent != null) transform.SetParent(null, true);
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            leftEmitter = ResolveEmitter(leftEmitter, "WorldNoteEmitter_Left", -1);
            rightEmitter = ResolveEmitter(rightEmitter, "WorldNoteEmitter_Right", 1);
            var shader = Resources.Load<Shader>(ResourcePrefix + "WorldBeatNotes");
            if (shader == null) return;
            textures = new[]
            {
                Resources.Load<Texture2D>(ResourcePrefix + "note_eighth"),
                Resources.Load<Texture2D>(ResourcePrefix + "note_quarter"),
                Resources.Load<Texture2D>(ResourcePrefix + "note_pair"),
                Resources.Load<Texture2D>(ResourcePrefix + "note_treble")
            };
            foreach (var texture in textures) if (texture == null) return;
            textureId = Shader.PropertyToID("_MainTex");
            tintId = Shader.PropertyToID("_Tint");
            noteMaterial = new Material(shader) { name = "WorldBeatNotes_ApprovedPNGs" };
            trailMaterial = new Material(shader) { name = "WorldBeatNotes_ShortGoldTrails" };
            strandTexture = CreateStrandTexture();
            trailMaterial.SetTexture(textureId, strandTexture);
            // HDR intensity belongs on the material. LineRenderer vertex colours are packed to 8 bits.
            trailMaterial.SetColor(tintId, new Color(1.85f, 1.43f, 1.03f));
            glowTexture = CreateGlow();
            glowMaterial = new Material(shader) { name = "WorldBeatNotes_SoftGold", renderQueue = noteMaterial.renderQueue - 2 };
            glowMaterial.SetTexture(textureId, glowTexture);
            trailMaterial.renderQueue = noteMaterial.renderQueue - 1;
            quad = CreateQuad();
            notes = new NoteSlot[PoolSize];
            worldPositions = new Vector3[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var noteObject = new GameObject("RoomMusicNote_" + i);
                noteObject.transform.SetParent(transform, false);
                var renderer = CreateBillboard(noteObject.transform, "Glyph", noteMaterial);
                var glow = CreateBillboard(noteObject.transform, "Glow", glowMaterial);
                var trailObject = new GameObject("RoomMusicTrail_" + i);
                trailObject.transform.SetParent(transform, false);
                var line = trailObject.AddComponent<LineRenderer>();
                line.sharedMaterial = trailMaterial;
                line.useWorldSpace = true;
                line.positionCount = TrailPoints;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.startWidth = .003f;
                line.endWidth = .018f;
                line.numCapVertices = 2;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.lightProbeUsage = LightProbeUsage.Off;
                line.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var hair = new GameObject("DownbeatFineTrail_" + i).AddComponent<LineRenderer>();
                hair.transform.SetParent(transform,false);
                hair.sharedMaterial=trailMaterial;hair.useWorldSpace=true;hair.positionCount=TrailPoints;
                hair.alignment=LineAlignment.View;hair.numCapVertices=2;
                hair.shadowCastingMode=ShadowCastingMode.Off;hair.receiveShadows=false;
                hair.lightProbeUsage=LightProbeUsage.Off;hair.reflectionProbeUsage=ReflectionProbeUsage.Off;
                notes[i] = new NoteSlot
                {
                    Transform = noteObject.transform,
                    Renderer = renderer,
                    Glyph = renderer.transform,
                    Glow = glow,
                    Trail = line, AccentTrail = hair,
                    Properties = new MaterialPropertyBlock()
                };
            }
            IsReady = true;
            SetVisible(false);
        }

        Transform ResolveEmitter(Transform assigned, string anchorName, int side)
        {
            if (assigned != null) return assigned;
            var authored = transform.Find(anchorName);
            if (authored != null) return authored;
            var anchor = new GameObject(anchorName).transform;
            anchor.SetParent(transform, false);
            anchor.position = roomCenter + new Vector3(side * span, height, depth * .55f);
            return anchor;
        }

        MeshRenderer CreateBillboard(Transform parent, string name, Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        // A solid, readable centre with transparent shoulders across each view-facing strand.
        static Texture2D CreateStrandTexture()
        {
            const int rows = 32;
            var texture = new Texture2D(2, rows, TextureFormat.RGBA32, false)
            {
                name = "WorldBeatNotes_FeatheredStrand",
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[2 * rows];
            for (int row = 0; row < rows; row++)
            {
                float radius = Mathf.Abs(row / (rows - 1f) * 2f - 1f);
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, 1f, radius));
                pixels[row * 2] = pixels[row * 2 + 1] = new Color32(255, 255, 255, (byte)(255 * alpha));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateGlow()
        {
            const int side = 48;
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false)
            {
                name = "WorldBeatNotes_RadialGlow", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[side * side];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % side + .5f) / side * 2 - 1;
                float y = (i / side + .5f) / side * 2 - 1;
                float falloff = Mathf.Max(0, 1 - Mathf.Sqrt(x*x + y*y));
                pixels[i] = new Color32(255, 255, 255, (byte)(255 * falloff * falloff * falloff));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "WorldBeatNote_XYQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0),
                new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        void LateUpdate()
        {
            if (!IsReady || game == null || game.Clock == null || game.musicTrack == null) return;
            if (game.Paused)
            {
                SetVisible(false);
                return;
            }
            if (!game.HasStarted || game.Rules == null || game.Rules.Dead || game.Rules.Won || game.BossEntryTransitionActive ||
                (game.GuidedLessonsActive && game.GuidedLessonStage < 3))
            {
                SetVisible(false);
                sampled = false;
                return;
            }
            double songTime = game.Clock.AudioElapsed;
            if (double.IsNaN(songTime) || double.IsInfinity(songTime)) return;
            var camera = game.ActiveCamera;
            if (camera == null || !TryGetTarget(camera, out var targetViewport, out var inkPixels))
            {
                SetVisible(false);
                sampled = false;
                return;
            }

            if (!sampled || songTime < lastSongTime) intensity = .24f;
            else if (songTime > lastSongTime)
                intensity = Mathf.MoveTowards(intensity, CombatIsActive(songTime) ? 1f : .27f, (float)(songTime-lastSongTime)*1.8f);

            // Layout, projection and camera shake can change independently of the DSP clock.
            // Use the same DSP instant on the first frame after leaving the menu.
            Sample(songTime, game.musicTrack, camera, targetViewport, inkPixels);
            if (!sampled || songTime != lastSongTime) SampleCount++;
            lastSongTime = songTime;
            sampled = true;
        }

        bool TryGetTarget(Camera camera, out Vector2 viewport, out float inkPixels)
        {
            viewport = Vector2.zero;
            inkPixels = 0;
            if (targetRect == null)
            {
                if (hud == null) hud = FindAnyObjectByType<MidnightHudPresentation>(FindObjectsInactive.Include);
                if (hud == null || hud.BeatTargetRect == null) return false;
                targetRect = hud.BeatTargetRect;
                targetCanvas = targetRect.GetComponentInParent<Canvas>()?.rootCanvas;
            }
            if (targetCanvas == null || camera.pixelHeight <= 0) return false;
            Camera canvasCamera = targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera;
            Vector2 localCenter = targetRect.rect.center;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(canvasCamera, targetRect.TransformPoint(localCenter));
            viewport = camera.ScreenToViewportPoint(center);
            inkPixels = InkPixelsAt900 * camera.pixelHeight / 900f;
            return targetRect.rect.height > 0;
        }

        bool CombatIsActive(double songTime)
        {
            if (songTime < game.musicTrack.BeatTime(4)) return false;
            var enemies = game.Enemies;
            if (enemies == null) return false;
            foreach (var enemy in enemies)
            {
                if (enemy == null || !enemy.IsAlive || enemy.Root == null || !enemy.Root.gameObject.activeInHierarchy) continue;
                if (game.Encounter != null && !game.Encounter.IsCombatActive(enemy)) continue;
                Vector3 offset = enemy.Root.position - game.PlayerPosition;
                offset.y = 0;
                if (offset.sqrMagnitude <= 16f && game.HasCombatLineTo(enemy)) return true;
            }
            return false;
        }

        void Sample(double songTime, MusicTrack track, Camera camera, Vector2 target, float inkPixels)
        {
            int beat = BeatAtOrBefore(track, songTime);
            double interval = Math.Max(.001, track.BeatTime(beat + 1) - track.BeatTime(beat));
            double beatPosition = beat + (songTime - track.BeatTime(beat)) / interval;
            int firstSlot = (beat % PoolSize + PoolSize) % PoolSize;
            // One slot holds the most recent arrival; the other four travel to the next four beats.
            // This leaves a real visible centre sample even when DSP crosses a beat between renders.
            float near = Mathf.Max(.84f, camera.nearClipPlane + .42f);
            float laneDepth = near + 2.8f;
            float unitsPerPixel = camera.orthographic
                ? 2f * camera.orthographicSize / camera.pixelHeight
                : 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) / camera.pixelHeight;
            for (int i = 0; i < PoolSize; i++)
            {
                int dueBeat = beat + (i - firstSlot + PoolSize) % PoolSize;
                var note = notes[i];
                float age = (float)(songTime - track.BeatTime(dueBeat));
                float u = Mathf.Clamp01((float)(1 + (beatPosition - dueBeat) / FlightBeats));
                float fade = Mathf.SmoothStep(0, 1, u / .07f) * (1 - Mathf.InverseLerp(ArrivalHold, ArrivalFadeEnd, age));
                float alpha = dueBeat < 0 ? 0 : fade * Mathf.Lerp(intensity, Mathf.Max(intensity,.56f), u*u);
                bool downbeat=dueBeat>=0 && dueBeat%Mathf.Max(1,track.beatsPerBar)==0;
                float arrival=downbeat && age>=0 ? Mathf.Exp(-age*37) : 0;
                int side = (dueBeat & 1) == 0 ? -1 : 1;
                Vector3 position = Path(u, side, camera, target, near, laneDepth);
                worldPositions[i] = position;
                note.Transform.SetPositionAndRotation(position, camera.transform.rotation);
                float scale = Mathf.Lerp(.985f, 1.012f, u) * (downbeat ? 1.04f : 1);
                note.Transform.localScale = Vector3.one * scale;
                float eyeDepth = camera.WorldToViewportPoint(position).z;
                float width = unitsPerPixel * (camera.orthographic ? 1 : Mathf.Max(eyeDepth, camera.nearClipPlane+.001f)) * inkPixels;
                int glyphIndex = (dueBeat % textures.Length + textures.Length) % textures.Length;
                var texture = textures[glyphIndex];
                float glyphSize = width / InkExtent[glyphIndex];
                float aspect = texture.width / (float)texture.height;
                note.Glyph.localScale = new Vector3(glyphSize * Mathf.Min(1, aspect), glyphSize * Mathf.Min(1, 1/aspect), 1);
                note.Glow.transform.localScale = new Vector3(width * (downbeat ? 1.08f-.27f*arrival : 1.20f), width * (downbeat ? 1.08f-.27f*arrival : 1.20f), 1);

                note.Properties.SetTexture(textureId, texture);
                note.Properties.SetColor(tintId, downbeat ? new Color(1.84f+.35f*arrival, 1.51f+.24f*arrival, 1.03f, alpha) : new Color(1.41f, 1.26f, 1.03f, alpha));
                note.Renderer.SetPropertyBlock(note.Properties);
                note.Properties.SetTexture(textureId, glowTexture);
                note.Properties.SetColor(tintId, new Color(1.8f, 1.05f, .27f, alpha * (downbeat ? .47f+.12f*arrival : .26f)));
                note.Glow.SetPropertyBlock(note.Properties);
                bool visible = alpha > .002f && eyeDepth > camera.nearClipPlane;
                note.Renderer.enabled = note.Glow.enabled = note.Trail.enabled = visible;
                note.AccentTrail.enabled=visible && downbeat;
                if (!visible) continue;

                // Look back along the DSP-sampled flight so turning the camera reveals the real curve.
                float tail = (downbeat ? .125f : .084f) * (1 - Mathf.Clamp01(age / ArrivalFadeEnd));
                float strandAlpha = fade * Mathf.Lerp(.82f, 1f, intensity);
                float strandUnits = width * scale;
                note.Trail.startColor = new Color(.95f, .42f, .12f, 0);
                note.Trail.endColor = new Color(1f, .85f, .51f, strandAlpha);
                note.Trail.startWidth = strandUnits * .021f;
                note.Trail.endWidth = strandUnits * (downbeat ? .108f : .092f);
                note.AccentTrail.startColor = new Color(.91f, .51f, .20f, 0);
                note.AccentTrail.endColor = new Color(1f, .93f, .74f, strandAlpha * .88f);
                note.AccentTrail.startWidth = strandUnits * .014f;
                note.AccentTrail.endWidth = strandUnits * .073f;
                for (int p = 0; p < TrailPoints; p++)
                {
                    float t = Mathf.Max(0, u - tail * (1 - p/(float)(TrailPoints - 1)));
                    Vector3 center=Path(t,side,camera,target,near,laneDepth);
                    Vector3 offset=Vector3.zero;
                    if(downbeat)
                    {
                        float along=p/(float)(TrailPoints-1);
                        Vector3 tangent=Path(Mathf.Min(1,t+.003f),side,camera,target,near,laneDepth)-center;
                        offset=Vector3.Cross(camera.transform.forward,tangent).normalized*(strandUnits * .116f * Mathf.Sin(along * Mathf.PI));
                        note.AccentTrail.SetPosition(p,center-offset);
                    }
                    note.Trail.SetPosition(p,center+offset);
                }
            }
        }

        Vector3 Path(float u, int side, Camera camera, Vector2 target, float near, float laneDepth)
        {
            // The scene owns the original left/right emission points. The handoff at the visible
            // lane keeps approaching notes readable even when the player orbits away from the room.
            Vector3 gate = new Vector3(Mathf.Clamp01(target.x + side*.34f), Mathf.Clamp01(target.y + .34f), laneDepth);
            Vector3 bend = new Vector3(Mathf.Clamp01(target.x + side*.36f), Mathf.Clamp01(target.y + .13f), laneDepth - .8f);
            Vector3 end = new Vector3(target.x, target.y, near);
            if (u >= LaneEntry)
            {
                float t = (u - LaneEntry)/(1-LaneEntry);
                t *= .56f + .44f*t;
                float left = 1-t;
                return camera.ViewportToWorldPoint(left*left*gate + 2*left*t*bend + t*t*end);
            }
            Vector3 origin = (side < 0 ? leftEmitter : rightEmitter).position;
            Vector3 first = origin + new Vector3(side*.40f, .16f, -depth*.30f);
            Vector3 gateWorld = camera.ViewportToWorldPoint(gate);
            // Match the incoming tangent to the projected lane's outgoing tangent at the handoff.
            const float tangentStep = .01f;
            Vector3 forward = camera.ViewportToWorldPoint(Vector3.Lerp(gate, bend, tangentStep)) - gateWorld;
            Vector3 second = gateWorld - forward * (2f*.56f*LaneEntry / (3f*(1f-LaneEntry)*tangentStep));
            float a = u/LaneEntry, b = 1-a;
            return b*b*b*origin + 3*b*b*a*first + 3*b*a*a*second + a*a*a*gateWorld;
        }

        static int BeatAtOrBefore(MusicTrack track, double time)
        {
            if (time < track.BeatTime(0))
            {
                double interval = Math.Max(.001, track.BeatTime(1) - track.BeatTime(0));
                return (int)Math.Floor((time - track.BeatTime(0)) / interval);
            }
            int low = 0, high = 1;
            while (high < int.MaxValue / 2 && track.BeatTime(high) <= time) high *= 2;
            while (low + 1 < high)
            {
                int middle = low + (high - low) / 2;
                if (track.BeatTime(middle) <= time) low = middle;
                else high = middle;
            }
            return low;
        }

        void SetVisible(bool visible)
        {
            if (notes == null) return;
            foreach (var note in notes)
            {
                note.Renderer.enabled = note.Glow.enabled = visible;
                note.Trail.enabled = visible;
                note.AccentTrail.enabled=false;
            }
        }

        void OnDisable()
        {
            SetVisible(false);
            sampled = false;
        }

        void OnDestroy()
        {
            IsReady = false;
            if (noteMaterial != null) Destroy(noteMaterial);
            if (trailMaterial != null) Destroy(trailMaterial);
            if (glowMaterial != null) Destroy(glowMaterial);
            if (glowTexture != null) Destroy(glowTexture);
            if (strandTexture != null) Destroy(strandTexture);
            if (quad != null) Destroy(quad);
        }
    }
}
