using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Local art comparison switch. It never edits characters, collisions, post-process profiles or shared assets.
    [DisallowMultipleComponent]
    public sealed class ClockyardAirAtmosphere : MonoBehaviour
    {
        struct Lamp { public Light light; public float before, after; }
        struct Surface { public Renderer renderer; public Material[] before, after; }
        struct Mote
        {
            public Light source; public Vector3 origin, forward, right, up;
            public Color tint; public float depth, radius, angle, drift, speed, size, seed;
        }
        static ClockyardAirAtmosphere ambientOwner;
        readonly List<Lamp> lamps=new List<Lamp>();
        readonly List<Surface> surfaces=new List<Surface>();
        readonly List<Material> materials=new List<Material>();
        readonly List<RenderTexture> maps=new List<RenderTexture>();
        readonly List<Mote> motes=new List<Mote>();
        readonly Dictionary<Material,Material> slateCopies=new Dictionary<Material,Material>();
        readonly Dictionary<Texture,RenderTexture> wornMaps=new Dictionary<Texture,RenderTexture>();
        FreeRhythmCombatController owner;
        Material wearPass;
        Mesh dustMesh;
        MeshRenderer dustRenderer;
        GameObject dustObject;
        Vector3[] vertices;
        Color[] colors;
        bool initialized, ownsAmbient;
        Color skyBefore, equatorBefore, groundBefore;
        public bool AtmosphereEnabled {get;private set;}
        public int MoteCount=>motes.Count;
        public int SurfaceCount=>surfaces.Count;
        public int TunedLightCount=>lamps.Count;
        public double LastDustSongTime {get;private set;}
        public string InitializationFailure {get;private set;}

        public static void Attach(GameObject root)
        {if(root&&!root.GetComponent<ClockyardAirAtmosphere>())root.AddComponent<ClockyardAirAtmosphere>();}

        IEnumerator Start()
        {
            // The connected hall adds its warm key in Start, and its reflection captures the settled room.
            yield return null;yield return null;
            ownsAmbient=name.Contains("FreeCombat");
            if(ownsAmbient)
            {skyBefore=RenderSettings.ambientSkyColor;equatorBefore=RenderSettings.ambientEquatorColor;groundBefore=RenderSettings.ambientGroundColor;}
            foreach(var light in GetComponentsInChildren<Light>(true))
            {
                float value=light.intensity;
                switch(light.name)
                {
                    case "Clockyard_MoonKey":value*=.88f;break;
                    case "SoftBlueCharacterFill":value*=.84f;break;
                    case "Clockyard_OpenArcade_EdgeLight":value*=.90f;break;
                    case "V18_ApproachMoonBounce":value*=.85f;break;
                    case "05_ChoirMoon":value*=.78f;break;
                    case "V19_LowerHallSoftMoon":value*=.82f;break;
                    default:continue;
                }
                lamps.Add(new Lamp{light=light,before=light.intensity,after=value});
            }
            BuildFloorWear();BuildDust();initialized=true;SetAtmosphere(isActiveAndEnabled);
        }

        void BuildFloorWear()
        {
            var shader=Resources.Load<Shader>("Clockyard/ClockyardStoneWear");
            if(!shader){InitializationFailure="ClockyardStoneWear shader missing";return;}
            wearPass=new Material(shader){name="V24_StoneWear_Blit",hideFlags=HideFlags.DontSave};materials.Add(wearPass);
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                // Exactly the existing continuous slate floor; props and imported Tripo materials stay untouched.
                if(renderer.name!="StoneFloor")continue;
                var before=renderer.sharedMaterials;var after=(Material[])before.Clone();bool changed=false;
                for(int i=0;i<after.Length;i++)
                {
                    var original=before[i];if(!original||!original.name.Contains("Slate")||!original.HasProperty("_MetallicGlossMap"))continue;
                    var source=original.GetTexture("_MetallicGlossMap");if(!source)continue;
                    if(!slateCopies.TryGetValue(original,out var copy))
                    {
                        if(!wornMaps.TryGetValue(source,out var mask))
                        {
                            mask=new RenderTexture(512,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
                            {name="V24_OwnedSlateWear",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,useMipMap=true,autoGenerateMips=true,hideFlags=HideFlags.DontSave};
                            if(!mask.Create()){Destroy(mask);InitializationFailure="Slate wear allocation failed";continue;}
                            var previous=RenderTexture.active;
                            try{Graphics.Blit(source,mask,wearPass);}finally{RenderTexture.active=previous;}
                            wornMaps.Add(source,mask);maps.Add(mask);
                        }
                        copy=new Material(original){name=original.name+"_V24Wear",hideFlags=HideFlags.DontSave};
                        copy.SetTexture("_MetallicGlossMap",mask);slateCopies.Add(original,copy);materials.Add(copy);
                    }
                    after[i]=copy;changed=true;
                }
                if(changed)surfaces.Add(new Surface{renderer=renderer,before=before,after=after});
            }
        }

        void BuildDust()
        {
            var shader=Resources.Load<Shader>("Clockyard/ClockyardAirMotes");
            if(!shader){InitializationFailure="ClockyardAirMotes shader missing";return;}
            var random=new System.Random(ownsAmbient?24111:24112);
            float R()=> (float)random.NextDouble();
            foreach(var light in GetComponentsInChildren<Light>(true))
            {
                bool warm=light.name=="03_GoldenLouverKey"||light.name=="03_LocalGoldenLouver"||light.name=="V19_WarmStoneGrazingLight";
                bool cool=light.name=="Clockyard_OpenArcade_EdgeLight";
                if(!warm&&!cool)continue;
                int count=warm?28:12;
                for(int i=0;i<count&&motes.Count<84;i++)
                {
                    float depth=warm?Mathf.Lerp(2.1f,5.9f,R()):Mathf.Lerp(1.4f,4.2f,R());
                    float cone=Mathf.Tan(light.spotAngle*.5f*Mathf.Deg2Rad)*depth;
                    float radial=Mathf.Sqrt(R())*Mathf.Min(cone*.68f,1.35f);
                    var mote=new Mote{source=light,origin=light.transform.position,forward=light.transform.forward,right=light.transform.right,up=light.transform.up,
                        tint=Color.Lerp(light.color,Color.white,.32f)*1.65f,depth=depth,radius=radial,angle=R()*Mathf.PI*2,
                        drift=.045f+R()*.075f,speed=.038f+R()*.04f,size=.010f+R()*.015f,seed=R()*97};
                    Vector3 point=MotePoint(mote,0),ray=point-mote.origin;
                    // Initial conservative static visibility test keeps motes inside the actual opening, not beyond a wall.
                    if(Physics.Raycast(mote.origin+ray.normalized*.15f,ray.normalized,out _,Mathf.Max(0,ray.magnitude-.2f),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    motes.Add(mote);
                }
            }
            if(motes.Count==0)return;
            vertices=new Vector3[motes.Count*4];colors=new Color[vertices.Length];var uv=new Vector2[vertices.Length];var indices=new int[motes.Count*6];
            for(int i=0;i<motes.Count;i++)
            {
                int n=i*4,t=i*6;uv[n]=Vector2.zero;uv[n+1]=Vector2.right;uv[n+2]=Vector2.one;uv[n+3]=Vector2.up;
                indices[t]=n;indices[t+1]=n+1;indices[t+2]=n+2;indices[t+3]=n;indices[t+4]=n+2;indices[t+5]=n+3;
            }
            dustMesh=new Mesh{name="V24_OwnedSparseMotes",hideFlags=HideFlags.DontSave};dustMesh.MarkDynamic();dustMesh.vertices=vertices;dustMesh.uv=uv;dustMesh.colors=colors;dustMesh.triangles=indices;
            dustObject=new GameObject("V24_WorldLightMotes",typeof(MeshFilter),typeof(MeshRenderer));dustObject.transform.SetParent(transform,false);
            dustObject.GetComponent<MeshFilter>().sharedMesh=dustMesh;
            var material=new Material(shader){name="V24_OwnedLightMotes",hideFlags=HideFlags.DontSave};materials.Add(material);
            dustRenderer=dustObject.GetComponent<MeshRenderer>();dustRenderer.sharedMaterial=material;dustRenderer.shadowCastingMode=ShadowCastingMode.Off;dustRenderer.receiveShadows=false;
            dustRenderer.lightProbeUsage=LightProbeUsage.Off;dustRenderer.reflectionProbeUsage=ReflectionProbeUsage.Off;dustRenderer.enabled=false;
        }
        static Vector3 MotePoint(Mote mote,float time)
        {
            float angle=mote.angle+Mathf.Sin(time*.13f+mote.seed)*.23f;
            float drift=Mathf.Sin(time*mote.speed+mote.seed)*mote.drift;
            return mote.origin+mote.forward*(mote.depth+drift)+mote.right*(Mathf.Cos(angle)*mote.radius+drift*.35f)+mote.up*(Mathf.Sin(angle)*mote.radius+Mathf.Sin(time*.19f+mote.seed)*.07f);
        }
        void LateUpdate()
        {
            if(!initialized||!dustRenderer)return;
            if(!owner)owner=FindAnyObjectByType<FreeRhythmCombatController>();
            var camera=owner?owner.ActiveCamera:null;
            bool visible=AtmosphereEnabled&&owner&&owner.Clock!=null&&owner.HasStarted&&owner.Rules!=null&&!owner.Rules.Dead&&!owner.Rules.Won&&camera;
            dustRenderer.enabled=visible;if(!visible)return;
            float time=(float)Math.Max(0,owner.Clock.AudioElapsed);LastDustSongTime=time;
            Vector3 right=camera.transform.right,up=camera.transform.up;
            for(int i=0;i<motes.Count;i++)
            {
                var mote=motes[i];Vector3 point=MotePoint(mote,time);float distance=Vector3.Distance(point,camera.transform.position);
                float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01((distance-.8f)/.9f))*Mathf.Clamp01((22-distance)/6f);
                float pulse=.70f+.30f*Mathf.Sin(time*.35f+mote.seed);
                var color=mote.tint;color.a=(mote.source&&mote.source.isActiveAndEnabled?.18f:0)*fade*pulse;
                // Small world billboards, no camera-sized snow and no independent animation clock.
                int n=i*4;Vector3 r=right*mote.size,u=up*mote.size;
                vertices[n]=transform.InverseTransformPoint(point-r-u);vertices[n+1]=transform.InverseTransformPoint(point+r-u);
                vertices[n+2]=transform.InverseTransformPoint(point+r+u);vertices[n+3]=transform.InverseTransformPoint(point-r+u);
                for(int k=0;k<4;k++)colors[n+k]=color;
            }
            dustMesh.vertices=vertices;dustMesh.colors=colors;dustMesh.RecalculateBounds();
        }

        public void SetAtmosphere(bool enabled)
        {
            if(!initialized)return;
            foreach(var lamp in lamps)if(lamp.light)lamp.light.intensity=enabled?lamp.after:lamp.before;
            foreach(var surface in surfaces)if(surface.renderer)surface.renderer.sharedMaterials=enabled?surface.after:surface.before;
            if(ownsAmbient&&(enabled||ambientOwner==this))
            {
                RenderSettings.ambientSkyColor=enabled?skyBefore*.90f:skyBefore;
                RenderSettings.ambientEquatorColor=enabled?equatorBefore*.77f:equatorBefore;
                RenderSettings.ambientGroundColor=enabled?groundBefore*.82f:groundBefore;
                ambientOwner=enabled?this:null;
            }
            AtmosphereEnabled=enabled;if(!enabled&&dustRenderer)dustRenderer.enabled=false;
        }
        void OnEnable(){if(initialized)SetAtmosphere(true);}
        void OnDisable(){SetAtmosphere(false);}
        void OnDestroy()
        {
            SetAtmosphere(false);
            if(dustObject)Destroy(dustObject);if(dustMesh)Destroy(dustMesh);
            foreach(var material in materials)if(material)Destroy(material);
            foreach(var map in maps)if(map){map.Release();Destroy(map);}
        }
    }
}
