using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Boss-only lighting finish. Geometry, collision, gameplay clocks and global grading stay owned by their existing systems.
    [DisallowMultipleComponent]
    public sealed class ClockyardBossHallLighting : MonoBehaviour
    {
        readonly List<Object> owned = new List<Object>();
        readonly List<System.Action<bool>> bindings = new List<System.Action<bool>>();
        readonly List<ParticleSystem> dust = new List<ParticleSystem>();
        Transform extras;
        FreeRhythmCombatController game;
        public bool Initialized { get; private set; }
        public bool LightingEnabled { get; private set; }
        public int AddedLights { get; private set; }
        public int DustBudget { get; private set; }

        public static void Attach(GameObject root)
        {
            if (!root || root.GetComponent<ClockyardBossHallLighting>()) return;
            var pass = root.AddComponent<ClockyardBossHallLighting>();
            pass.Build();
        }

        void Build()
        {
            var node = new GameObject("BossHall_LightFinish");
            extras = node.transform;
            extras.SetParent(transform, false);
            const float floor = ClockyardBossHallLayout.FloorY;
            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                if (light.name == "BossSideGalleryBounce")
                    Tune(light, 58, new Color(.74f, .79f, .88f), 13, light.transform.position, light.transform.rotation, light.spotAngle, light.innerSpotAngle);
                else if (light.name == "UpperCoolWash")
                {
                    var position = light.transform.position;
                    var rotation = light.transform.rotation;
                    // The first shaft enters through the existing Boss drop opening. The opening and drop collider are unchanged.
                    if (position.x < 60)
                    {
                        position = new Vector3(55.2f, floor + 7.4f, 53.4f);
                        rotation = Quaternion.LookRotation(new Vector3(59.6f, floor + .15f, 54) - position);
                    }
                    Tune(light, 58, new Color(.66f, .77f, .92f), 19, position, rotation, 85, 42);
                }
                else if (light.name == "AltarWarmPool")
                    Tune(light, 9, new Color(1, .83f, .62f), 9, new Vector3(71.8f, floor + 3.8f, 53.4f), light.transform.rotation, light.spotAngle, light.innerSpotAngle);
            }

            int index = 0;
            foreach (float z in new[] { 44.55f, 62.25f })
                foreach (float x in z < 53 ? new[] { 54.6f, 59.4f, 64.2f, 69f } : new[] { 53.8f, 62.4f, 67.2f, 72f })
                {
                    float side = z < 53 ? 1 : -1;
                    Spot("CoffinReflectedGraze_" + index++, new Vector3(x + 1.35f, floor + 2.6f, z + side * 2.4f),
                        new Vector3(x - .2f, floor + .75f, z), new Color(1, .77f, .52f), 14, 6.5f, 78);
                }
            Spot("AltarFrontSoftFill", new Vector3(69.8f, floor + 4.2f, 53.4f),
                new Vector3(74, floor + 1.2f, 53.4f), new Color(1, .88f, .70f), 65, 10, 75);
            foreach (float x in new[] { 54f, 63f, 72f })
                foreach (float z in new[] { 44.9f, 61.9f })
                    Spot("UpperGalleryCoolRim", new Vector3(x, floor + 9.7f, z < 53 ? 49 : 57.8f),
                        new Vector3(x, floor + 6.7f, z), new Color(.65f, .77f, .92f), 42, 8, 90);

            LocalMaterials();
            AddAir();
            Initialized = true;
            SetLightingEnabled(true);
        }

        void Tune(Light light, float intensity, Color color, float range, Vector3 position, Quaternion rotation, float angle, float inner)
        {
            float oldIntensity = light.intensity, oldRange = light.range, oldAngle = light.spotAngle, oldInner = light.innerSpotAngle;
            Color oldColor = light.color;
            Vector3 oldPosition = light.transform.position;
            Quaternion oldRotation = light.transform.rotation;
            bindings.Add(on =>
            {
                if (!light) return;
                light.intensity = on ? intensity : oldIntensity;
                light.color = on ? color : oldColor;
                light.range = on ? range : oldRange;
                light.transform.SetPositionAndRotation(on ? position : oldPosition, on ? rotation : oldRotation);
                if (light.type == LightType.Spot)
                {
                    light.spotAngle = on ? angle : oldAngle;
                    light.innerSpotAngle = on ? inner : oldInner;
                }
            });
        }

        void Spot(string name, Vector3 position, Vector3 target, Color color, float intensity, float range, float angle)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(extras, false);
            light.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .42f;
            light.shadows = LightShadows.None; // Preserve the existing shadow-atlas budget.
            AddedLights++;
        }

        void LocalMaterials()
        {
            var dressing = transform.Find("BossHall_SideDressings");
            var upper = transform.Find("BossHall_FalseGallery_NoTraversal");
            var source = Resources.Load<Material>("Clockyard/BossHallV38/Materials/CYBoss_Sarcophagus");
            if (dressing && source)
            {
                var material = new Material(source) { name = "CYBoss_Sarcophagus_LightFinish", hideFlags = HideFlags.DontSave };
                material.SetColor("_BaseColor", new Color(.86f, .84f, .79f));
                material.SetFloat("_Smoothness", .48f);
                owned.Add(material);
                foreach (var renderer in dressing.GetComponentsInChildren<Renderer>(true))
                    if (renderer.sharedMaterial == source) BindMaterial(renderer, material);
            }
            var chainSource = Resources.Load<Material>("Clockyard/DetailV1/Materials/CYDetail_Iron");
            if (upper && chainSource)
            {
                var material = new Material(chainSource) { name = "CYBoss_Chain_WornIron", hideFlags = HideFlags.DontSave };
                material.SetColor("_BaseColor", new Color(.115f, .135f, .155f));
                material.SetFloat("_Smoothness", .27f);
                owned.Add(material);
                foreach (var renderer in upper.GetComponentsInChildren<Renderer>(true))
                    if (renderer.name == "HighChain_NoPhysics") BindMaterial(renderer, material);
            }
        }

        void BindMaterial(Renderer renderer, Material material)
        {
            var original = renderer.sharedMaterials;
            var replacement = (Material[])original.Clone();
            for (int i = 0; i < replacement.Length; i++) replacement[i] = material;
            bindings.Add(on => { if (renderer) renderer.sharedMaterials = on ? replacement : original; });
        }

        void AddAir()
        {
            var beamShader = Resources.Load<Shader>("Clockyard/ClockyardSoftBeam");
            if (beamShader)
            {
                var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false)
                { name = "BossShaftFalloff", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var pixels = new Color[32 * 32];
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                {
                    float u = (x + .5f) / 32, v = (y + .5f) / 32;
                    pixels[y * 32 + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Sin(u * Mathf.PI), 4) * Mathf.Sin(v * Mathf.PI));
                }
                texture.SetPixels(pixels); texture.Apply(); owned.Add(texture);
                var material = new Material(beamShader) { name = "BossOpeningShaft", hideFlags = HideFlags.DontSave };
                material.SetTexture("_BaseMap", texture); material.SetColor("_BaseColor", new Color(.66f, .77f, .94f, .035f)); owned.Add(material);
                var mesh = new Mesh { name = "BossOpeningSoftCross", hideFlags = HideFlags.DontSave };
                var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
                Vector3 bottom = new Vector3(59.6f, ClockyardBossHallLayout.FloorY + .15f, 54);
                Vector3 top = new Vector3(55.2f, ClockyardBossHallLayout.FloorY + 7.4f, 53.4f);
                foreach (var axis in new[] { Vector3.right, Vector3.forward })
                {
                    int n = vertices.Count;
                    vertices.Add(bottom - axis); vertices.Add(top - axis * .28f);
                    vertices.Add(top + axis * .28f); vertices.Add(bottom + axis);
                    uv.AddRange(new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
                    triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
                mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
                var shaft = new GameObject("BossOpening_LightShaft", typeof(MeshFilter), typeof(MeshRenderer));
                shaft.transform.SetParent(extras, false); shaft.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                shaft.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = shaft.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            }
            var moteShader = Resources.Load<Shader>("Clockyard/ClockyardAirMotes");
            if (!moteShader) return;
            var motes = new Material(moteShader) { name = "BossSparseDust", hideFlags = HideFlags.DontSave }; owned.Add(motes);
            var node = new GameObject("BossOpening_Dust", typeof(ParticleSystem)); node.transform.SetParent(extras, false);
            node.transform.position = new Vector3(57.4f, .3f, 53.7f);
            var ps = node.GetComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false; ps.randomSeed = 41041;
            var main = ps.main; main.loop = true; main.duration = 18; main.startLifetime = 18; main.prewarm = true;
            main.playOnAwake = false; main.maxParticles = 36; main.startSpeed = .008f;
            main.startSize = new ParticleSystem.MinMaxCurve(.012f, .024f); main.startColor = new Color(.68f, .77f, .90f, .18f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.useUnscaledTime = false;
            var emission = ps.emission; emission.rateOverTime = 2;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(5, 5.4f, 3.2f);
            var velocity = ps.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.012f, .017f); velocity.y = new ParticleSystem.MinMaxCurve(.006f, .022f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.009f, .014f);
            var color = ps.colorOverLifetime; color.enabled = true; var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(1, .78f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var pr = node.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = motes;
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            dust.Add(ps); DustBudget = 36;
            ps.Simulate(18, true, true); ps.Pause();
        }

        public void SetLightingEnabled(bool value)
        {
            LightingEnabled = value;
            foreach (var binding in bindings) binding(value);
            if (extras) extras.gameObject.SetActive(value);
        }

        void LateUpdate()
        {
            if (!Initialized || !LightingEnabled) return;
            if (!game) game = FindAnyObjectByType<FreeRhythmCombatController>();
            if (!game) return;
            bool run = game.HasStarted && !game.Paused && !game.Rules.Dead && !game.Rules.Won;
            foreach (var ps in dust)
                if (ps) { if (run && !ps.isPlaying) ps.Play(); else if (!run && ps.isPlaying) ps.Pause(); }
        }

        void OnDestroy()
        {
            foreach (var binding in bindings) binding(false);
            if (extras) Destroy(extras.gameObject);
            foreach (var asset in owned) if (asset) Destroy(asset);
        }
    }
}

