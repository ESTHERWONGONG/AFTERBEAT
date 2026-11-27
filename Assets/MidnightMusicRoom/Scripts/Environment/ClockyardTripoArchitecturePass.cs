using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Tripo stone piers and woven runners; visual assets only.</summary>
    [DisallowMultipleComponent]
    public sealed class ClockyardTripoArchitecturePass : MonoBehaviour
    {
        const string Assets="Clockyard/TripoArchitectureV1/Models/";
        readonly List<GameObject> additions=new List<GameObject>();
        readonly List<Renderer> originals=new List<Renderer>();
        readonly List<bool> originalEnabled=new List<bool>();
        readonly List<Tuple<Renderer,Renderer>> crownMaterials=new List<Tuple<Renderer,Renderer>>();
        public bool Initialized {get;private set;}
        public bool ArchitectureEnabled {get;private set;}
        public int PillarCount {get;private set;}
        public int RunnerCount {get;private set;}
        public string Failure {get;private set;}
        public static void Attach(GameObject root)
        {if(root&&!root.GetComponent<ClockyardTripoArchitecturePass>())root.AddComponent<ClockyardTripoArchitecturePass>();}

        IEnumerator Start()
        {
            var detail=GetComponent<ClockyardDetailPass>();
            while(detail&&!detail.Initialized&&string.IsNullOrEmpty(detail.Failure))yield return null;
            if(!detail||!detail.Initialized)yield break;
            var lighting=GetComponent<ClockyardReferenceLightPass>();
            while(lighting&&!lighting.Initialized&&string.IsNullOrEmpty(lighting.Failure))yield return null;
            var fades=SuspendFades();
            try
            {
                ReplacePiers();
                if(name.Contains("FreeCombat"))AddRunners();
                Initialized=true;SetArchitecture(detail.DetailEnabled);
            }
            catch(Exception error)
            {Failure=error.Message;SetArchitecture(false);Debug.LogError("Tripo cloister architecture: "+error.Message,this);}
            finally{RestoreFades(fades);}
        }

        void ReplacePiers()
        {
            var architecture=transform.Find("01_StaticArchitecture");
            if(!architecture)throw new InvalidOperationException("Architecture root missing.");
            var oldArches=new List<Transform>();
            foreach(var child in architecture.GetComponentsInChildren<Transform>(true))
                if(child.name=="Detail_ArchModule_Detail")oldArches.Add(child);
            if(oldArches.Count==0)throw new InvalidOperationException("Measured arch mounts missing.");
            foreach(var old in oldArches)
            {
                var previous=old.GetComponentsInChildren<Renderer>(true);
                if(previous.Length==0)throw new InvalidOperationException("Measured arch has no renderer.");
                foreach(var r in previous){originals.Add(r);originalEnabled.Add(r.enabled);}
                var set=new GameObject("Tripo_ArchPierSet");set.transform.SetParent(old.parent,false);additions.Add(set);
                var crown=Model("ArchCrown_Detail",set.transform);
                foreach(var r in crown.GetComponentsInChildren<Renderer>(true))
                    crownMaterials.Add(Tuple.Create(previous[0],r));
                foreach(float x in new[]{-2.1f,2.1f})
                {
                    var pier=LodModel("Pillar",set.transform);
                    pier.transform.localPosition=new Vector3(x,0,0);PillarCount++;
                }
            }
            SyncCrownMaterials();
        }

        void AddRunners()
        {
            var architecture=transform.Find("01_StaticArchitecture");
            // Leave the threshold clear and retain every existing floor collider/inlay.
            Runner(architecture,-7.2f,14.4f);
            Runner(architecture,6.6f,8.4f);
        }
        void Runner(Transform parent,float z,float length)
        {
            var go=LodModel("Carpet",parent);go.name="Tripo_WovenRunner";
            go.transform.localPosition=new Vector3(0,.003f,z);
            go.transform.localScale=new Vector3(1,1,length/10.4f);
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))r.shadowCastingMode=ShadowCastingMode.Off;
            additions.Add(go);RunnerCount++;
        }

        GameObject Model(string file,Transform parent)
        {
            var prefab=Resources.Load<GameObject>(Assets+file);
            if(!prefab)throw new InvalidOperationException("Missing Tripo asset "+file);
            var go=Instantiate(prefab,parent,false);go.name=file;
            if(go.GetComponentsInChildren<Collider>(true).Length!=0)
            {Destroy(go);throw new InvalidOperationException("Decoration must not add collision: "+file);}
            var renderers=go.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0){Destroy(go);throw new InvalidOperationException("Empty Tripo asset "+file);}
            var fabric=file.StartsWith("Tripo_Carpet_",StringComparison.Ordinal)?
                Resources.Load<Material>("Clockyard/FabricDetailV35/Materials/CYFabric_Carpet_V35"):null;
            foreach(var r in renderers)
            {
                r.receiveShadows=true;r.shadowCastingMode=ShadowCastingMode.On;
                if(!fabric)continue;
                var mats=r.sharedMaterials;bool changed=false;
                for(int i=0;i<mats.Length;i++)
                    if(mats[i]&&mats[i].name=="CYTripo_Carpet"){mats[i]=fabric;changed=true;}
                if(changed)r.sharedMaterials=mats;
            }
            return go;
        }
        GameObject LodModel(string role,Transform parent)
        {
            var go=new GameObject("Tripo_"+role);go.transform.SetParent(parent,false);
            var levels=new LOD[3];
            var thresholds=role=="Pillar"?new[]{.20f,.07f,.01f}:new[]{.35f,.10f,.01f};
            for(int i=0;i<levels.Length;i++)
            {
                var mesh=Model("Tripo_"+role+"_Level"+i,go.transform);
                levels[i]=new LOD(thresholds[i],mesh.GetComponentsInChildren<Renderer>(true));
            }
            var group=go.AddComponent<LODGroup>();group.fadeMode=LODFadeMode.None;
            group.SetLODs(levels);group.RecalculateBounds();
            return go;
        }

        void SyncCrownMaterials()
        {
            foreach(var pair in crownMaterials)
                if(pair.Item1&&pair.Item2&&pair.Item2.sharedMaterial!=pair.Item1.sharedMaterial)
                    pair.Item2.sharedMaterial=pair.Item1.sharedMaterial;
        }
        public void SetArchitecture(bool enabled)
        {
            var fades=SuspendFades();
            try
            {
                bool on=enabled&&Initialized;
                for(int i=0;i<originals.Count;i++)if(originals[i])originals[i].enabled=!on&&originalEnabled[i];
                foreach(var go in additions)if(go)go.SetActive(on);
                SyncCrownMaterials();ArchitectureEnabled=on;
            }
            finally{RestoreFades(fades);}
        }
        void LateUpdate(){if(Initialized&&ArchitectureEnabled)SyncCrownMaterials();}
        static List<CameraWallOcclusion> SuspendFades()
        {
            var active=new List<CameraWallOcclusion>();
            foreach(var fade in FindObjectsByType<CameraWallOcclusion>())
                if(fade.enabled){active.Add(fade);fade.enabled=false;}
            return active;
        }
        static void RestoreFades(List<CameraWallOcclusion> fades)
        {foreach(var fade in fades)if(fade)fade.enabled=true;}
        void OnEnable()
        {if(Initialized){var detail=GetComponent<ClockyardDetailPass>();SetArchitecture(detail&&detail.DetailEnabled);}}
        void OnDisable(){SetArchitecture(false);}
        void OnDestroy(){SetArchitecture(false);foreach(var go in additions)if(go)Destroy(go);}
    }
}
