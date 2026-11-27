using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMusicRoom
{
    /// <summary>Courtyard light/material study. Owns no collision or gameplay clock.</summary>
    [DisallowMultipleComponent]
    public sealed class ClockyardReferenceLightPass : MonoBehaviour
    {
        readonly List<Action<bool>> changes = new List<Action<bool>>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<GameObject> extras = new List<GameObject>();
        readonly List<ParticleSystem> dust = new List<ParticleSystem>();
        readonly Dictionary<Material, Material> stones = new Dictionary<Material, Material>();
        FreeRhythmCombatController game;
        public bool Initialized { get; private set; }
        public bool ReferenceEnabled { get; private set; }
        public string Failure { get; private set; }
        public int DustBudget { get; private set; }
        public static void Attach(GameObject root)
        { if(root && !root.GetComponent<ClockyardReferenceLightPass>()) root.AddComponent<ClockyardReferenceLightPass>(); }

        IEnumerator Start()
        {
            var detail = GetComponent<ClockyardDetailPass>();
            while(detail && !detail.Initialized && string.IsNullOrEmpty(detail.Failure)) yield return null;
            if(!detail || !detail.Initialized) yield break;
            var initialFades=SuspendFades();
            try
            {
                GradeStone(); LightRoom(); ShapeMoonShaft(); AddDust();
                Initialized = true; SetReference(detail.DetailEnabled);
            }
            catch(Exception error)
            { Failure=error.Message; SetReference(false); Debug.LogError("Courtyard reference light: "+error.Message,this); }
            finally{foreach(var fade in initialFades)if(fade)fade.enabled=true;}
        }

        void GradeStone()
        {
            var architecture=transform.Find("01_StaticArchitecture");
            if(!architecture) throw new InvalidOperationException("Courtyard architecture missing.");
            foreach(var renderer in architecture.GetComponentsInChildren<MeshRenderer>(true))
            {
                var before=renderer.sharedMaterials; var after=(Material[])before.Clone(); bool changed=false;
                for(int i=0;i<before.Length;i++)
                {
                    var material=before[i]; if(!material) continue;
                    Color tint; float bump;
                    if(material.name=="CYDetail_Floor") {tint=new Color(.60f,.62f,.65f);bump=.48f;}
                    else if(material.name=="CYDetail_Wall") {tint=new Color(.56f,.58f,.61f);bump=.48f;}
                    else if(material.name=="CYDetail_Trim") {tint=new Color(.47f,.49f,.52f);bump=.38f;}
                    else continue;
                    if(!stones.TryGetValue(material,out var copy))
                    {
                        copy=new Material(material){name=material.name+"_ReferenceLight",hideFlags=HideFlags.DontSave};
                        copy.SetColor("_BaseColor",tint); copy.SetFloat("_BumpScale",bump);
                        stones.Add(material,copy);owned.Add(copy);
                    }
                    after[i]=copy;changed=true;
                }
                if(!changed) continue;
                var target=renderer;changes.Add(on=>{if(target)target.sharedMaterials=on?after:before;});
                if(renderer.name=="StoneFloor")
                {
                    var pulse=GetComponent<FloorPulse>();
                    if(pulse)
                    {
                        var original=before[0];var graded=after[0];
                        changes.Add(on=>
                        {
                            if(!pulse || !target) return;
                            int parity=pulse.Parity;float strength=pulse.Strength,cell=pulse.CellSize;
                            pulse.ConfigureStone(new Renderer[]{target},(on?graded:original).GetColor("_BaseColor"),cell);
                            pulse.SetBeat(parity==1?0:1,strength);
                        });
                    }
                }
            }
        }

        void LightRoom()
        {
            var sky=RenderSettings.ambientSkyColor;var middle=RenderSettings.ambientEquatorColor;var ground=RenderSettings.ambientGroundColor;
            changes.Add(on=>
            {
                RenderSettings.ambientSkyColor=on?new Color(.28f,.31f,.36f):sky;
                RenderSettings.ambientEquatorColor=on?new Color(.14f,.145f,.155f):middle;
                RenderSettings.ambientGroundColor=on?new Color(.075f,.070f,.065f):ground;
            });
            foreach(var source in GetComponentsInChildren<Light>(true))
            {
                var light=source;float intensity=light.intensity,range=light.range;
                var type=light.type;
                var color=light.color;var position=light.transform.localPosition;var rotation=light.transform.localRotation;
                float angle=light.spotAngle,inner=light.innerSpotAngle,bias=light.shadowBias,normal=light.shadowNormalBias,strength=light.shadowStrength;
                if(light.name=="Clockyard_MoonKey")
                {
                    changes.Add(on=>
                    {
                        if(!light)return;
                        light.color=on?new Color(.78f,.84f,.93f):color;light.intensity=on?1.25f:intensity;
                        light.transform.localRotation=on?Quaternion.LookRotation(new Vector3(-10f,-12f,-9f)):rotation;
                        light.shadowBias=on?.03f:bias;light.shadowNormalBias=on?.18f:normal;light.shadowStrength=on?.88f:strength;
                    });
                }
                else if(light.name=="SoftBlueCharacterFill")
                {
                    changes.Add(on=>
                    {
                        if(!light)return;light.type=on?LightType.Spot:type;
                        light.intensity=on?50f:intensity;light.range=on?12f:range;
                        light.color=on?new Color(.76f,.77f,.78f):color;
                        light.transform.localPosition=on?new Vector3(0,4.8f,-1.5f):position;
                        light.transform.localRotation=on?Quaternion.LookRotation(new Vector3(0,-2.8f,3.5f)):rotation;
                        light.spotAngle=on?110f:angle;light.innerSpotAngle=on?65f:inner;
                    });
                }
                else if(light.name=="Detail_VotiveGrazingKey")
                {
                    changes.Add(on=>
                    {
                        if(!light)return;light.intensity=on?55f:intensity;light.range=on?8f:range;
                        light.color=on?new Color(1f,.73f,.43f):color;
                        light.transform.localPosition=on?new Vector3(-3.7f,3.8f,1.6f):position;
                        light.transform.localRotation=on?Quaternion.LookRotation(new Vector3(-1.3f,-3.5f,-3f)):rotation;
                        light.spotAngle=on?76f:angle;light.innerSpotAngle=on?40f:inner;
                    });
                }
                else if(light.name=="Detail_ApproachLanternBounce")
                {
                    changes.Add(on=>
                    {
                        if(!light)return;light.intensity=on?90f:intensity;
                        light.color=on?new Color(1f,.76f,.50f):color;
                        light.transform.localPosition=on?new Vector3(-7.75f,5.25f,-10.8f):position;
                        light.transform.localRotation=on?Quaternion.LookRotation(new Vector3(4.75f,-5.1f,2.8f)):rotation;
                        light.spotAngle=on?76f:angle;light.innerSpotAngle=on?36f:inner;
                    });
                }
                if(light.name=="Clockyard_MoonKey"||light.name=="Detail_VotiveGrazingKey"||light.name=="Detail_ApproachLanternBounce")
                {
                    var data=light.GetUniversalAdditionalLightData();bool pipeline=data.usePipelineSettings;
                    int tier=data.additionalLightsShadowResolutionTier;bool decorative=light.name.StartsWith("Detail_",StringComparison.Ordinal);
                    changes.Add(on=>
                    {
                        if(!data)return;data.usePipelineSettings=on?false:pipeline;
                        if(decorative)data.additionalLightsShadowResolutionTier=on?UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow:tier;
                    });
                }
            }
        }

        void ShapeMoonShaft()
        {
            var lighting=transform.Find("03_Lighting");if(!lighting)return;
            foreach(var renderer in lighting.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(renderer.name!="03_AtmosphericLightShaft")continue;
                var filter=renderer.GetComponent<MeshFilter>();if(!filter)continue;
                var oldMesh=filter.sharedMesh;var oldMaterial=renderer.sharedMaterial;var oldScale=renderer.transform.localScale;
                var material=new Material(oldMaterial){name="CY_ReferenceMoonShaft",hideFlags=HideFlags.DontSave};
                material.SetColor("_BaseColor",new Color(.72f,.81f,.93f,.075f));owned.Add(material);
                var mesh=new Mesh{name="CY_ReferenceMoonCross",hideFlags=HideFlags.DontSave};owned.Add(mesh);
                var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
                Vector3 foot=new Vector3(-1f,.05f,-.5f),tip=foot+new Vector3(10f,12f,9f);
                foreach(var axis in new[]{Vector3.right,Vector3.forward})
                {
                    int n=vertices.Count;vertices.Add(foot-axis*1.65f);vertices.Add(tip-axis*.16f);
                    vertices.Add(tip+axis*.16f);vertices.Add(foot+axis*1.65f);
                    uv.AddRange(new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)});
                    triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                }
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                var target=renderer;var geometry=filter;
                changes.Add(on=>
                {if(target){target.sharedMaterial=on?material:oldMaterial;target.transform.localScale=on?Vector3.one:oldScale;}if(geometry)geometry.sharedMesh=on?mesh:oldMesh;});
            }
        }

        void AddDust()
        {
            var shader=Resources.Load<Shader>("Clockyard/ClockyardAirMotes");
            if(!shader)throw new InvalidOperationException("Existing air mote shader missing.");
            var material=new Material(shader){name="CY_ReferenceDust",hideFlags=HideFlags.DontSave};owned.Add(material);
            DustBox("Reference_AirDust",new Vector3(0,2.4f,-3.5f),new Vector3(10.5f,3.4f,15),72,.013f,.16f,material,28473);
            DustBox("Reference_MoonDust",new Vector3(-.7f,2.3f,-1.4f),new Vector3(2.8f,3.2f,4.2f),32,.018f,.25f,material,51902);
        }
        void DustBox(string label,Vector3 center,Vector3 size,int count,float scale,float alpha,Material material,uint seed)
        {
            var go=new GameObject(label,typeof(ParticleSystem));go.transform.SetParent(transform,false);go.transform.localPosition=center;
            extras.Add(go);var ps=go.GetComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed=false;ps.randomSeed=seed;
            var main=ps.main;main.loop=true;main.prewarm=true;main.playOnAwake=false;main.maxParticles=count;
            main.duration=24;main.startLifetime=24;main.startSpeed=.015f;main.startSize=new ParticleSystem.MinMaxCurve(scale*.6f,scale*1.25f);
            main.startColor=new Color(.70f,.76f,.84f,alpha);main.simulationSpace=ParticleSystemSimulationSpace.World;main.useUnscaledTime=false;
            var emission=ps.emission;emission.rateOverTime=count/24f;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=size;
            var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=new ParticleSystem.MinMaxCurve(-.012f,.018f);velocity.y=new ParticleSystem.MinMaxCurve(.006f,.025f);velocity.z=new ParticleSystem.MinMaxCurve(-.009f,.012f);
            var colour=ps.colorOverLifetime;colour.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.75f,.15f),new GradientAlphaKey(.75f,.8f),new GradientAlphaKey(0,1)});colour.color=gradient;
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            dust.Add(ps);DustBudget+=count;
        }

        static List<CameraWallOcclusion> SuspendFades()
        {
            var fades=new List<CameraWallOcclusion>();
            foreach(var fade in FindObjectsByType<CameraWallOcclusion>())if(fade.enabled){fade.enabled=false;fades.Add(fade);}
            return fades;
        }
        public void SetReference(bool enabled)
        {
            var fades=SuspendFades();
            try
            {
                foreach(var change in changes)change(enabled);
                foreach(var extra in extras)if(extra)extra.SetActive(enabled);
                ReferenceEnabled=enabled;
            }
            finally{foreach(var fade in fades)if(fade)fade.enabled=true;}
        }
        void LateUpdate()
        {
            if(!Initialized)return;if(!game)game=FindAnyObjectByType<FreeRhythmCombatController>();
            bool animate=ReferenceEnabled&&game&&game.HasStarted&&!game.Paused&&game.Rules!=null&&!game.Rules.Dead&&!game.Rules.Won;
            foreach(var ps in dust)if(ps){if(animate&&!ps.isPlaying)ps.Play();else if(!animate&&ps.isPlaying)ps.Pause();}
        }
        void OnEnable(){if(Initialized)SetReference(true);}
        void OnDisable(){StopAllCoroutines();SetReference(false);}
        void OnDestroy()
        {SetReference(false);foreach(var extra in extras)if(extra)Destroy(extra);foreach(var value in owned)if(value)Destroy(value);}
    }
}
