using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMusicRoom
{
    /// <summary>Measured visual replacements. Never creates, removes, or changes gameplay collision.</summary>
    [DisallowMultipleComponent]
    public sealed class ClockyardDetailPass : MonoBehaviour
    {
        const string Assets = "Clockyard/DetailV1/";
        readonly List<Action<bool>> bindings = new List<Action<bool>>();
        readonly List<GameObject> added = new List<GameObject>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<ParticleSystem> smoke = new List<ParticleSystem>();
        FreeRhythmCombatController controller;
        public bool Initialized { get; private set; }
        public bool DetailEnabled { get; private set; }
        public bool UsesExtraReflectionProbe => false;
        public string Failure { get; private set; }
        public int ReplacedArchCount { get; private set; }
        public int ReplacedBellCount { get; private set; }
        public int SurfaceCount { get; private set; }
        public int PropCount { get; private set; }
        public static void Attach(GameObject root)
        { if(root && !root.GetComponent<ClockyardDetailPass>()) root.AddComponent<ClockyardDetailPass>(); }

        IEnumerator Start()
        {
            // Existing StageLook and Atmosphere finish their deferred work first.
            for(int i=0;i<4;i++) yield return null;
            var startupFades=SuspendWallFades();
            try
            {
                FinishSurfaces();ReplaceArches();ReplaceBells();AddOfferings();ReplaceMatte();
                if(name.Contains("FreeCombat")) { FinishLighting(); ClockyardReferenceLightPass.Attach(gameObject); }
                Initialized=true;SetDetail(true);ClockyardTripoArchitecturePass.Attach(gameObject);ClockyardFoyerAltar.Attach(gameObject);
            }
            catch(Exception error)
            { Failure=error.Message;SetDetail(false);Debug.LogError("Cloister detail: "+error.Message,this);yield break; }
            finally{RestoreWallFades(startupFades);}
        }

        Material Material(string role)
        {
            var value=Resources.Load<Material>(Assets+"Materials/CYDetail_"+role);
            if(!value) throw new InvalidOperationException("Missing material "+role);
            return value;
        }
        void FinishSurfaces()
        {
            var architecture=transform.Find("01_StaticArchitecture");if(!architecture)return;
            var floor=Material("Floor");var wall=Material("Wall");var trim=Material("Trim");
            foreach(var renderer in architecture.GetComponentsInChildren<MeshRenderer>(true))
            {
                var before=renderer.sharedMaterials;var after=(Material[])before.Clone();bool changed=false;
                for(int i=0;i<after.Length;i++)
                {
                    var old=before[i];if(!old)continue;
                    if(renderer.name=="StoneFloor") {after[i]=floor;changed=true;}
                    else if(old.name.StartsWith("CY_BlueAshlar",StringComparison.Ordinal)){after[i]=wall;changed=true;}
                    else if(old.name.StartsWith("CY_WornEdges",StringComparison.Ordinal)){after[i]=trim;changed=true;}
                }
                if(!changed)continue;
                var r=renderer;bindings.Add(on=>{if(r)r.sharedMaterials=on?after:before;});SurfaceCount++;
                var filter=renderer.GetComponent<MeshFilter>();
                if(filter&&filter.sharedMesh&&filter.sharedMesh.isReadable&&renderer.name!="StoneFloor")
                {
                    var original=filter.sharedMesh;var remapped=Instantiate(original);remapped.name=original.name+"_DetailWorldUV";
                    var vertices=remapped.vertices;var normals=remapped.normals;var uv=new Vector2[vertices.Length];
                    for(int k=0;k<uv.Length;k++)
                    {
                        var p=filter.transform.TransformPoint(vertices[k]);var n=filter.transform.TransformDirection(normals[k]);
                        uv[k]=Mathf.Abs(n.y)>.7f?new Vector2(p.x,p.z)/3.5f:
                            Mathf.Abs(n.x)>.7f?new Vector2(p.z,p.y)/3.5f:new Vector2(p.x,p.y)/3.5f;
                    }
                    remapped.uv=uv;remapped.RecalculateTangents();owned.Add(remapped);
                    var f=filter;bindings.Add(on=>{if(f)f.sharedMesh=on?remapped:original;});
                }
                if(renderer.name=="StoneFloor")
                {
                    var pulse=GetComponent<FloorPulse>();
                    if(pulse)bindings.Add(on=>
                    {
                        if(!pulse||!r)return;int parity=pulse.Parity;float strength=pulse.Strength,cell=pulse.CellSize;
                        pulse.ConfigureStone(new Renderer[]{r},on?floor.GetColor("_BaseColor"):ClockyardEnvironment.Stone,cell);
                        pulse.SetBeat(parity==1?0:1,strength);
                    });
                }
            }
        }

        GameObject Model(string file,Transform parent,Vector3 position,bool ground=true)
        {
            var prefab=Resources.Load<GameObject>(Assets+"Models/"+file);
            if(!prefab)throw new InvalidOperationException("Missing measured model "+file);
            var go=Instantiate(prefab,parent,false);go.name="Detail_"+file;go.transform.localPosition=position;
            foreach(var collider in go.GetComponentsInChildren<Collider>(true))
                if(collider.enabled)throw new InvalidOperationException("Decorative model unexpectedly has collision: "+file);
            var rs=go.GetComponentsInChildren<Renderer>(true);
            if(rs.Length==0)throw new InvalidOperationException("Empty model "+file);
            if(ground)
            {
                float min=float.PositiveInfinity;
                foreach(var r in rs)foreach(var corner in Corners(r.localBounds))
                    min=Mathf.Min(min,go.transform.InverseTransformPoint(r.transform.TransformPoint(corner)).y);
                go.transform.localPosition-=Vector3.up*min;
            }
            var fabric=Resources.Load<Material>("Clockyard/FabricDetailV35/Materials/CYFabric_Linen_V35");
            foreach(var r in rs)
            {
                r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;
                if(!fabric)continue;
                var mats=r.sharedMaterials;bool changed=false;
                for(int i=0;i<mats.Length;i++)
                    if(mats[i]&&mats[i].name=="CYDetail_Linen"){mats[i]=fabric;changed=true;}
                if(changed)r.sharedMaterials=mats;
            }
            added.Add(go);return go;
        }
        static IEnumerable<Vector3> Corners(Bounds b)
        {for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)yield return b.center+Vector3.Scale(b.extents,new Vector3(x,y,z));}
        void Hide(Renderer renderer)
        {bool visible=renderer.enabled;bindings.Add(on=>{if(renderer)renderer.enabled=!on&&visible;});}

        void ReplaceArches()
        {
            var architecture=transform.Find("01_StaticArchitecture");if(!architecture)return;
            var mounts=new List<Transform>();
            foreach(var child in architecture.GetComponentsInChildren<Transform>(true))
                if(child.name=="M01_arch_Tripo")mounts.Add(child);
            foreach(var mount in mounts)
            {
                foreach(var r in mount.GetComponentsInChildren<Renderer>(true))Hide(r);
                Model("ArchModule_Detail",mount.parent,Vector3.zero);ReplacedArchCount++;
            }
        }
        void ReplaceBells()
        {
            var props=transform.Find("02_ReplaceableProps");if(!props)return;
            var bells=new List<Transform>();
            foreach(var child in props.GetComponentsInChildren<Transform>(true))
                if(child.name=="AgedBronzeBell")bells.Add(child);
            foreach(var bell in bells)
            {
                foreach(var r in bell.GetComponentsInChildren<Renderer>(true))Hide(r);
                var clapper=bell.parent.Find("Clapper");
                if(clapper)foreach(var r in clapper.GetComponentsInChildren<Renderer>(true))Hide(r);
                Model("SmallBell_Detail",bell.parent,bell.localPosition,false);ReplacedBellCount++;
            }
        }
        void HideOldLetter(Transform table)
        {var letter=table?table.Find("SealedLetter"):null;if(letter)foreach(var r in letter.GetComponentsInChildren<Renderer>(true))Hide(r);}
        void AddOfferings()
        {
            var props=transform.Find("02_ReplaceableProps");if(!props)return;
            if(name.Contains("FreeCombat"))
            {
                var table=props.Find("BC1_FreeBenchReplacement");
                if(table)
                {
                    HideOldLetter(table);
                    var censer=Model("Censer_Detail",table,new Vector3(.40f,.714f,-.22f));PropCount++;
                    AddSmoke(censer.transform,new Vector3(0,.44f,0));
                }
                table=props.Find("BC1_FreeCabinetReplacement");
                if(table){HideOldLetter(table);Model("VotiveBox_Detail",table,new Vector3(.85f,1.315f,-.19f));PropCount++;}
            }
            else
            {
                var table=props.Find("BC1_02_PrayerCabinet");
                if(table)
                {
                    HideOldLetter(table);
                    var censer=Model("Censer_Detail",table,new Vector3(.68f,.815f,-.18f));PropCount++;
                    AddSmoke(censer.transform,new Vector3(0,.44f,0));
                    Model("VotiveBox_Detail",table,new Vector3(1.70f,.815f,-.19f));PropCount++;
                }
            }
        }
        void AddSmoke(Transform parent,Vector3 position)
        {
            var go=new GameObject("Censer_SeparateSoftSmoke");go.transform.SetParent(parent,false);go.transform.localPosition=position;
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.playOnAwake=false;main.maxParticles=20;main.startLifetime=4.2f;main.startSpeed=.07f;
            main.startSize=new ParticleSystem.MinMaxCurve(.05f,.085f);main.startColor=new Color(.70f,.74f,.78f,.30f);
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.useUnscaledTime=false;
            var emission=ps.emission;emission.rateOverTime=2.3f;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=7;shape.radius=.017f;shape.rotation=new Vector3(-90,0,0);
            var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=new ParticleSystem.MinMaxCurve(-.015f,.020f);velocity.z=new ParticleSystem.MinMaxCurve(-.012f,.012f);velocity.y=new ParticleSystem.MinMaxCurve(0f,0f);
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.45f),new Keyframe(1,3.2f)));
            var colour=ps.colorOverLifetime;colour.enabled=true;
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.55f,.18f),new GradientAlphaKey(.25f,.6f),new GradientAlphaKey(0,1)});colour.color=gradient;
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=Material("Smoke");
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;smoke.Add(ps);
        }

        void ReplaceMatte()
        {
            var image=Resources.Load<Texture2D>(Assets+"Backgrounds/CityMatte_DetailV1");if(!image)return;
            var backdrops=transform.Find("04_DistantScenery_NoCollision");if(!backdrops)return;
            foreach(var r in backdrops.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.name!="FarCity_ContinuousArc")continue;
                var old=r.sharedMaterial;var fresh=new Material(old){name="CY_CityMatte_DetailV1"};fresh.SetTexture("_BaseMap",image);owned.Add(fresh);
                var target=r;bindings.Add(on=>{if(target)target.sharedMaterial=on?fresh:old;});
            }
        }
        void FinishLighting()
        {
            var sky=RenderSettings.ambientSkyColor;var equator=RenderSettings.ambientEquatorColor;var ground=RenderSettings.ambientGroundColor;
            bindings.Add(on=>{RenderSettings.ambientSkyColor=on?sky*1.12f:sky;RenderSettings.ambientEquatorColor=on?equator*1.18f:equator;RenderSettings.ambientGroundColor=on?ground*1.10f:ground;});
            foreach(var light in GetComponentsInChildren<Light>(true))
            {
                float original=light.intensity;float target=original;
                if(light.name=="Clockyard_MoonKey")
                {
                    target=original*1.10f;var old=light.color;var source=light;
                    bindings.Add(on=>{if(source)source.color=on?new Color(.74f,.80f,.88f):old;});
                }
                else if(light.name=="SoftBlueCharacterFill")
                {
                    target=30f;var oldColour=light.color;var oldPosition=light.transform.localPosition;float oldRange=light.range;var source=light;
                    bindings.Add(on=>{if(source){source.color=on?new Color(.82f,.83f,.84f):oldColour;source.range=on?16f:oldRange;source.transform.localPosition=on?new Vector3(0,4.2f,-4.5f):oldPosition;}});
                }
                else continue;
                var l=light;bindings.Add(on=>{if(l)l.intensity=on?target:original;});
            }
            // Reuse the existing beam geometry for a cool diagonal shaft from the open arcade.
            var group=transform.Find("03_Lighting");
            if(group)foreach(var r in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.name!="03_AtmosphericLightShaft")continue;
                var original=r.sharedMaterial;var moon=new Material(original){name="CY_DetailCoolMoonShaft"};
                moon.SetColor("_BaseColor",new Color(.70f,.80f,.92f,.028f));owned.Add(moon);
                var oldScale=r.transform.localScale;var source=r;
                bindings.Add(on=>{if(source){source.sharedMaterial=on?moon:original;source.transform.localScale=on?new Vector3(-oldScale.x,oldScale.y,oldScale.z):oldScale;}});
            }
            // Fixed warm grazing light is motivated by existing lamps, not an additional beat clock.
            GrazingKey("Detail_VotiveGrazingKey",new Vector3(-5.4f,4.0f,0),new Vector3(-2.3f,0,-2.0f),70f,8.5f);
            GrazingKey("Detail_ApproachLanternBounce",new Vector3(-6.5f,4.6f,-10.8f),new Vector3(-.7f,0,-9.2f),65f,10f);
        }
        void GrazingKey(string label,Vector3 position,Vector3 target,float intensity,float range)
        {
            var group=transform.Find("03_Lighting");if(!group)return;
            var go=new GameObject(label,typeof(Light));go.transform.SetParent(group,false);go.transform.localPosition=position;
            go.transform.localRotation=Quaternion.LookRotation(target-position);
            var key=go.GetComponent<Light>();key.type=LightType.Spot;key.color=ClockyardEnvironment.Gold;key.intensity=intensity;key.range=range;
            key.spotAngle=64;key.innerSpotAngle=35;key.shadows=LightShadows.Soft;key.shadowStrength=.72f;
            key.shadowBias=.04f;key.shadowNormalBias=.18f;key.shadowCustomResolution=256;added.Add(go);
        }

        static List<CameraWallOcclusion> SuspendWallFades()
        {
            var active=new List<CameraWallOcclusion>();
            foreach(var fade in FindObjectsByType<CameraWallOcclusion>())
                if(fade.enabled){active.Add(fade);fade.enabled=false;}
            return active;
        }
        static void RestoreWallFades(List<CameraWallOcclusion> active)
        {foreach(var fade in active)if(fade)fade.enabled=true;}
        public void SetDetail(bool enabled)
        {
            var reference=GetComponent<ClockyardReferenceLightPass>();
            if(!enabled&&reference&&reference.Initialized)reference.SetReference(false);
            var tripo=GetComponent<ClockyardTripoArchitecturePass>();
            if(!enabled&&tripo&&tripo.Initialized)tripo.SetArchitecture(false);
            // Existing fade caches own material arrays; invalidate those arrays before changing art.
            // The camera's transform, target, collision, settings and enabled state are preserved.
            var fades=SuspendWallFades();
            try
            {
                foreach(var binding in bindings)binding(enabled);
                foreach(var go in added)if(go)go.SetActive(enabled);
                DetailEnabled=enabled;
                if(enabled&&reference&&reference.Initialized)reference.SetReference(true);
                if(enabled&&tripo&&tripo.Initialized)tripo.SetArchitecture(true);
            }
            finally{RestoreWallFades(fades);}
        }
        void LateUpdate()
        {
            if(!controller)controller=FindAnyObjectByType<FreeRhythmCombatController>();
            bool animate=DetailEnabled&&controller&&controller.HasStarted&&!controller.Paused&&controller.Rules!=null&&!controller.Rules.Dead&&!controller.Rules.Won;
            foreach(var ps in smoke)
            {if(!ps)continue;if(animate&&!ps.isPlaying)ps.Play();else if(!animate&&ps.isPlaying)ps.Pause();}
        }
        void OnEnable(){if(Initialized)SetDetail(true);}
        void OnDisable(){StopAllCoroutines();SetDetail(false);}
        void OnDestroy()
        {
            SetDetail(false);
            foreach(var go in added)if(go)Destroy(go);
            foreach(var value in owned)if(value)Destroy(value);
        }
    }
}
