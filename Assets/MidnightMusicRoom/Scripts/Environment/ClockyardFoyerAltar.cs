using System.Collections;using System.Collections.Generic;using UnityEngine;using UnityEngine.Rendering;
namespace MidnightMusicRoom {
[DisallowMultipleComponent] public sealed class ClockyardFoyerAltar:MonoBehaviour {
 public bool Initialized{get;private set;} public string Failure{get;private set;}
 readonly List<Collider> removedCollision=new List<Collider>();readonly List<bool> collisionBefore=new List<bool>();
 GameObject assembly;readonly List<Renderer> hidden=new List<Renderer>();readonly List<bool> enabledBefore=new List<bool>();readonly List<Light> muted=new List<Light>();readonly List<bool> lightsBefore=new List<bool>();
 public static void Attach(GameObject root){if(root&&root.name.Contains("FreeCombat")&&!root.GetComponent<ClockyardFoyerAltar>())root.AddComponent<ClockyardFoyerAltar>();}
 IEnumerator Start(){for(int i=0;i<15;i++)yield return null;try{Build();Initialized=true;}catch(System.Exception e){Failure=e.Message;Debug.LogError("Foyer offering: "+e.Message,this);}}
 void Build(){var props=transform.Find("02_ReplaceableProps");var old=props?props.Find("BC1_FreePianoReplacement"):null;if(!old)throw new System.Exception("Original shrine missing");
 var statue=Resources.Load<GameObject>("Clockyard/FoyerAltarV59/Madonna/Prefabs/Madonna");var table=Resources.Load<GameObject>("Clockyard/FoyerAltarV59/Table/Prefabs/Table");if(!statue||!table)throw new System.Exception("Offering prefabs missing");
 assembly=new GameObject("Foyer_Madonna_Offering_V59");assembly.transform.SetParent(props,false);assembly.transform.position=old.position;assembly.transform.rotation=old.rotation;
 foreach(var r in old.GetComponentsInChildren<Renderer>(true)){hidden.Add(r);enabledBefore.Add(r.enabled);r.enabled=false;}
 // Remove only the obsolete bench vignette's visuals and its three loose candles.
 var bench=props.Find("BC1_FreeBenchReplacement");if(bench)foreach(var r in bench.GetComponentsInChildren<Renderer>(true))Hide(r);if(bench)foreach(var c in bench.GetComponentsInChildren<Collider>(true)){removedCollision.Add(c);collisionBefore.Add(c.enabled);c.enabled=false;}
 foreach(Transform child in props)if(child.name=="Votive_StaticBody"&&child.position.y>.65f&&child.position.y<.85f&&Vector3.Distance(new Vector3(child.position.x,0,child.position.z),new Vector3(-7.2f,0,-1.306f))<.45f)foreach(var r in child.GetComponentsInChildren<Renderer>(true))Hide(r);
 foreach(var l in GetComponentsInChildren<Light>(true))if(l.name=="VotiveWarmPool"&&Vector3.Distance(l.transform.position,new Vector3(-7.2f,1.22f,-1.306f))<.2f){muted.Add(l);lightsBefore.Add(l.enabled);l.enabled=false;}
 Place(table,"WineCloth_CandleTable",Vector3.zero,Vector3.one);Place(statue,"Madonna_OnTable",new Vector3(0,1.015f,.06f),Vector3.one);
 LightAt("Madonna_WarmGold_Key",new Vector3(.1f,4.65f,-1.7f),new Vector3(0,2.15f,.08f),LightType.Spot,42,5.3f,43,true);
 LightAt("Offering_FrontSoftFill",new Vector3(0,2.6f,-2.3f),new Vector3(0,1.4f,0),LightType.Spot,10,4.1f,54,false);
 foreach(float x in new[]{-1.15f,1.15f})LightAt("Offering_CandleBounce",new Vector3(x,1.3f,-.1f),Vector3.zero,LightType.Point,2.2f,1.8f,0,false);
 LightAt("Offering_StoneFloorBounce",new Vector3(0,.55f,-.7f),Vector3.zero,LightType.Point,1.0f,2.3f,0,false);
 LightAt("Foyer_ArcadeMoonGraze",assembly.transform.InverseTransformPoint(new Vector3(5.8f,5.6f,5.2f)),assembly.transform.InverseTransformPoint(new Vector3(-3.2f,.1f,1.3f)),LightType.Spot,160,13.5f,62,false,new Color(.60f,.73f,.93f));
 LightAt("Foyer_ApproachCoolFill",assembly.transform.InverseTransformPoint(new Vector3(6.7f,5.2f,-7.5f)),assembly.transform.InverseTransformPoint(new Vector3(-1.1f,.15f,-5.4f)),LightType.Spot,65,12,70,false,new Color(.63f,.74f,.90f));

 }
 GameObject Place(GameObject prefab,string label,Vector3 p,Vector3 s){var g=Instantiate(prefab,assembly.transform,false);g.name=label;g.transform.localPosition=p;g.transform.localScale=s;return g;}
 void Hide(Renderer r){hidden.Add(r);enabledBefore.Add(r.enabled);r.enabled=false;}
 void LightAt(string name,Vector3 p,Vector3 target,LightType type,float intensity,float range,float angle,bool shadow,Color? tint=null){var g=new GameObject(name);g.transform.SetParent(assembly.transform,false);g.transform.localPosition=p;if(type==LightType.Spot)g.transform.localRotation=Quaternion.LookRotation(target-p);var l=g.AddComponent<Light>();l.type=type;l.color=tint??new Color(1,.79f,.53f);l.intensity=intensity;l.range=range;l.spotAngle=angle;l.innerSpotAngle=angle*.6f;l.shadows=shadow?LightShadows.Soft:LightShadows.None;l.shadowStrength=.65f;l.shadowBias=.04f;l.shadowNormalBias=.12f;l.shadowCustomResolution=512;}
 void OnDestroy(){for(int i=0;i<hidden.Count;i++)if(hidden[i])hidden[i].enabled=enabledBefore[i];for(int i=0;i<removedCollision.Count;i++)if(removedCollision[i])removedCollision[i].enabled=collisionBefore[i];for(int i=0;i<muted.Count;i++)if(muted[i])muted[i].enabled=lightsBefore[i];if(assembly)Destroy(assembly);}
}}
