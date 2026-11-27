using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Copies only existing candle art at a few architectural edges. No new primitive silhouettes.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(80)]
    public sealed class ClockyardCandleAccents : MonoBehaviour
    {
        sealed class Flame
        {
            public Transform target;
            public Vector3 scale, heldScale;
            public Quaternion rotation, heldRotation;
            public Renderer renderer;
            public MaterialPropertyBlock block=new MaterialPropertyBlock();
            public Color emission;
            public float phase, lastGain, heldGain;
        }
        sealed class PoolLight {public Light light;public float intensity,heldIntensity;}
        readonly List<Flame> flames=new List<Flame>();
        readonly List<PoolLight> lights=new List<PoolLight>();
        readonly List<GameObject> ownedGroups=new List<GameObject>();
        FreeRhythmCombatController game;
        ClockyardBeatMotion motion;
        public float CurrentAmplitude=>motion!=null?motion.Degrees:4;
        public int CandleCount {get;private set;}
        public int AddedLightCount=>lights.Count;

        public static ClockyardCandleAccents Attach(FreeRhythmCombatController controller, params Transform[] environmentRoots)
        {
            if(!controller)return null;
            var fx=controller.GetComponent<ClockyardCandleAccents>();
            if(fx)return fx;
            fx=controller.gameObject.AddComponent<ClockyardCandleAccents>();
            fx.game=controller;fx.motion=new ClockyardBeatMotion(controller.Clock,controller);controller.GameplayEvent+=fx.OnGameEvent;
            foreach(var root in environmentRoots)if(root)fx.AddTo(root);
            return fx;
        }

        void AddTo(Transform root)
        {
            var props=root.Find("02_ReplaceableProps");
            var architecture=root.Find("01_StaticArchitecture");
            if(!props)return;
            var donors=new List<Transform>();
            foreach(Transform candidate in props)
                if(candidate.name=="Votive_StaticBody" && candidate.GetComponentInChildren<Renderer>())donors.Add(candidate);
            if(donors.Count==0)return; // No authored/established art: do not substitute new cylinders.
            donors.Sort((a,b)=>Height(a).CompareTo(Height(b)));
            Light lightTemplate=null;
            foreach(var source in root.GetComponentsInChildren<Light>(true))
                if(source.name=="VotiveWarmPool"){lightTemplate=source;break;}
            bool free=root.name.Contains("FreeCombat");
            if(free)
            {
                // Existing pier colliders end at x=±2.4, leaving these small clusters outside the opening.
                var arch=architecture?architecture.Find("01_FreeEntryArch"):null;
                AddPair(arch,new Vector3(-2.68f,.025f,-.42f),-1,donors,false,lightTemplate,"EntryPier_West");
                AddPair(arch,new Vector3(2.68f,.025f,-.42f),1,donors,false,lightTemplate,"EntryPier_East");
                AddPair(props.Find("06_WarmExit"),new Vector3(1.48f,.08f,-.34f),1,donors,true,lightTemplate,"FirstDoor_Right");
                AddPair(props.Find("BC1_FreeCabinetReplacement"),new Vector3(.72f,1.32f,.13f),1,donors,false,lightTemplate,"OfferingTable_Upper");
            }
            else
            {
                // Local coordinates follow the connected map root; never duplicate its world offset.
                AddPair(props.Find("BC1_02_PrayerCabinet"),new Vector3(.95f,.82f,.09f),1,donors,true,lightTemplate,"Cloister_Offering");
                AddPair(props.Find("06_SideDoors"),new Vector3(1.47f,.08f,-.31f),1,donors,false,lightTemplate,"SideDoor_Right");
                AddPair(props.Find("V17_V19_CandleShelf_West"),Vector3.zero,1,donors,false,lightTemplate,"V19_LowerWest");
                AddPair(props.Find("V17_V19_CandleShelf_East"),Vector3.zero,1,donors,false,lightTemplate,"V19_LowerEast");
            }
        }

        static float Height(Transform target)
        {
            float result=0;
            foreach(var renderer in target.GetComponentsInChildren<Renderer>())result=Mathf.Max(result,renderer.bounds.size.y);
            return result;
        }

        void AddPair(Transform anchor,Vector3 localBase,int side,List<Transform> donors,bool warmPool,Light lightTemplate,string label)
        {
            if(!anchor || donors.Count==0)return;
            var cluster=new GameObject("CandleAccent_"+label);cluster.transform.SetParent(anchor,false);
            cluster.transform.localPosition=localBase;
            // Clusters sit on fixed architecture/props. Door assembly is fixed; only its hinge children rotate.
            ownedGroups.Add(cluster);
            for(int i=0;i<2;i++)
            {
                var donor=donors[i==0?0:donors.Count-1];
                var candle=Instantiate(donor.gameObject,cluster.transform,false);
                candle.name="ReusedVotive_"+(i+1);
                candle.transform.localPosition=new Vector3(side*i*.17f,0,i*.10f);
                candle.transform.localRotation=Quaternion.Euler(0,i==0?17:-23,0);
                candle.transform.localScale=donor.localScale*(i==0?.88f:1.06f);
                foreach(var collider in candle.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                // Existing geometry and materials are shared. Only the cloned flame receives a property block.
                foreach(var child in candle.GetComponentsInChildren<Transform>(true))
                {
                    if(child.name!="Flame_Separate")continue;
                    var renderer=child.GetComponent<Renderer>();
                    Color emission=renderer && renderer.sharedMaterial && renderer.sharedMaterial.HasProperty("_EmissionColor")
                        ?renderer.sharedMaterial.GetColor("_EmissionColor"):new Color(2.7f,1.5f,.5f);
                    var flame=new Flame{target=child,scale=child.localScale,rotation=child.localRotation,
                        renderer=renderer,emission=emission,phase=(flames.Count%3)*.08f};
                    if(renderer)renderer.GetPropertyBlock(flame.block);
                    flames.Add(flame);
                }
                CandleCount++;
            }
            // Two small no-shadow pools for the entire connected route, not one light per candle.
            if(warmPool && lightTemplate && lights.Count<2)
            {
                var source=Instantiate(lightTemplate,cluster.transform,false);
                source.name="ReusedVotiveWarmPool";source.transform.localPosition=new Vector3(0,.43f,0);
                source.shadows=LightShadows.None;source.range=1.85f;
                source.intensity=Mathf.Min(.72f,lightTemplate.intensity*.34f);
                source.renderMode=LightRenderMode.Auto;
                lights.Add(new PoolLight{light=source,intensity=source.intensity});
            }
        }

        void OnGameEvent(string value){if(value=="Restart"){motion?.Reset();OnDisable();}}
        void LateUpdate()
        {
            if(motion==null||!motion.Sample())return;
            float pulse=Mathf.Exp(-motion.Phase*7);
            float gain=pulse*(motion.Downbeat?1:.72f)*Mathf.Lerp(1,1.55f,(motion.Degrees-4)/8);
            foreach(var flame in flames)
            {
                if(!flame.target)continue;
                if(motion.Resumed){flame.heldRotation=flame.target.localRotation;flame.heldScale=flame.target.localScale;flame.heldGain=flame.lastGain;}
                float wave=Mathf.Cos(motion.Beat*Mathf.PI); // extrema coincide with alternating beats, shared by all votives
                var rotation=flame.rotation*Quaternion.Euler(0,0,wave*motion.Degrees);
                var scale=Vector3.Scale(flame.scale,new Vector3(1-gain*.075f,1+gain*.22f,1-gain*.075f));
                flame.target.localRotation=motion.ResumeBlend<1?Quaternion.Slerp(flame.heldRotation,rotation,motion.ResumeBlend):rotation;
                flame.target.localScale=motion.ResumeBlend<1?Vector3.Lerp(flame.heldScale,scale,motion.ResumeBlend):scale;
                flame.lastGain=motion.ResumeBlend<1?Mathf.Lerp(flame.heldGain,gain,motion.ResumeBlend):gain;
                if(flame.renderer){flame.block.SetColor("_EmissionColor",flame.emission*(1+flame.lastGain*.32f));flame.renderer.SetPropertyBlock(flame.block);}
            }
            foreach(var light in lights)if(light.light)
            {
                if(motion.Resumed)light.heldIntensity=light.light.intensity;
                float intensity=light.intensity*(1+gain*.18f);
                light.light.intensity=motion.ResumeBlend<1?Mathf.Lerp(light.heldIntensity,intensity,motion.ResumeBlend):intensity;
            }
        }
        void OnDisable()
        {
            foreach(var flame in flames)if(flame.target)
            {
                flame.target.localScale=flame.scale;flame.target.localRotation=flame.rotation;flame.lastGain=0;
                if(flame.renderer){flame.block.SetColor("_EmissionColor",flame.emission);flame.renderer.SetPropertyBlock(flame.block);}
            }
            foreach(var light in lights)if(light.light)light.light.intensity=light.intensity;
        }
        void OnDestroy(){if(game)game.GameplayEvent-=OnGameEvent;foreach(var group in ownedGroups)if(group)Destroy(group);ownedGroups.Clear();}
    }
}
