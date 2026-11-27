using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMusicRoom
{
    /// <summary>The concert courtyard's lighting and slate finish. SetLook allows a fixed-frame art comparison.</summary>
    public sealed class ClockyardStageLook : MonoBehaviour
    {
        readonly List<Action<bool>> changes = new List<Action<bool>>();
        Material slateInstance;
        public bool Graded { get; private set; }

        void Awake()
        {
            var sky = RenderSettings.ambientSkyColor;
            var equator = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            changes.Add(on =>
            {
                RenderSettings.ambientSkyColor = on ? sky * .83f : sky;
                RenderSettings.ambientEquatorColor = on ? equator * .62f : equator;
                RenderSettings.ambientGroundColor = on ? ground * .74f : ground;
            });

            foreach (var source in GetComponentsInChildren<Light>())
            {
                switch (source.name)
                {
                    case "Clockyard_MoonKey":
                        TuneLight(source, .68f, source.range);
                        break;
                    case "03_GoldenLouverKey":
                        TuneLight(source, 47f, 15f);
                        float outer = source.spotAngle;
                        float inner = source.innerSpotAngle;
                        changes.Add(on =>
                        {
                            source.spotAngle = on ? 46f : outer;
                            source.innerSpotAngle = on ? 25f : inner;
                        });
                        break;
                    case "SoftBlueCharacterFill":
                        TuneLight(source, 4f, 11f);
                        Vector3 oldFillPosition = source.transform.localPosition;
                        changes.Add(on => source.transform.localPosition = on ? new Vector3(1.5f, 3.2f, 2f) : oldFillPosition);
                        break;
                    case "ExitWarmPool":
                        TuneLight(source, 11f, 6.8f);
                        break;
                    case "VotiveWarmPool":
                        TuneLight(source, 3.5f, 3.8f);
                        break;
                }
            }

            var volume = transform.Find("03_Lighting/Clockyard_GlobalLook").GetComponent<Volume>();
            if (volume.sharedProfile.TryGet<ColorAdjustments>(out var color))
            {
                float exposure = color.postExposure.value;
                float contrast = color.contrast.value;
                changes.Add(on =>
                {
                    color.postExposure.value = on ? -.02f : exposure;
                    color.contrast.value = on ? 16f : contrast;
                });
            }

            var slate = Resources.Load<Material>("Clockyard/Stone/ConcertSlate");
            if (slate != null)
            {
                var floor = transform.Find("01_StaticArchitecture/StoneFloor");
                var renderer = floor.GetComponent<Renderer>();
                var original = renderer.sharedMaterial;
                floor.GetComponent<MeshFilter>().sharedMesh.RecalculateTangents();
                slateInstance = new Material(slate) { name = "CY_ConcertSlate", mainTexture = original.mainTexture };
                changes.Add(on => renderer.sharedMaterial = on ? slateInstance : original);
            }
            else Debug.LogError("The courtyard slate material is missing.", this);

            AddSideFill();
            HideGroundInlays();
            SetLook(true);
        }

        void AddSideFill()
        {
            // Graze faces from the open balustrade, with the cone centred above the paving.
            var source = new GameObject("Clockyard_OpenArcade_EdgeLight", typeof(Light)).GetComponent<Light>();
            source.transform.SetParent(transform.Find("03_Lighting"), false);
            source.transform.localPosition = new Vector3(4.4f, 2.15f, 3.35f);
            source.transform.localRotation = Quaternion.LookRotation(new Vector3(-4.6f, -.18f, 1.5f));
            source.type = LightType.Spot;
            source.spotAngle = 47f;
            source.innerSpotAngle = 23f;
            source.range = 8.5f;
            source.intensity = 6.0f;
            source.color = new Color(.76f, .83f, .92f);
            changes.Add(on => source.enabled = on);
        }

        void HideGroundInlays()
        {
            foreach (var engraving in GetComponentsInChildren<LineRenderer>())
            {
                if (engraving.name != "BrokenCircle_ThreeCuts" ||
                    Mathf.Abs(engraving.transform.position.y - .018f) > .025f) continue;
                // Hide only the courtyard's two old floor emblems. Their transforms continue to exist.
                foreach (var ink in engraving.GetComponentsInChildren<Renderer>())
                {
                    bool visible = ink.enabled;
                    changes.Add(on => ink.enabled = !on && visible);
                }
            }
        }

        void TuneLight(Light source, float intensity, float range)
        {
            float originalIntensity = source.intensity;
            float originalRange = source.range;
            changes.Add(on =>
            {
                source.intensity = on ? intensity : originalIntensity;
                if (source.type != LightType.Directional)
                    source.range = on ? range : originalRange;
            });
        }

        public void SetLook(bool graded)
        {
            foreach (var change in changes) change(graded);
            Graded = graded;
        }

        void OnDestroy()
        {
            if (slateInstance != null) Destroy(slateInstance);
        }
    }
}
