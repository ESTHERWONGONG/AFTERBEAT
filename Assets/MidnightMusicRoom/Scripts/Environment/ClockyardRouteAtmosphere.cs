using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>Local C/E visual continuity. Never owns movement, colliders, timing or global exposure.</summary>
    [DisallowMultipleComponent]
    public sealed class ClockyardRouteAtmosphere : MonoBehaviour
    {
        readonly List<Object> owned=new List<Object>();
        readonly List<ParticleSystem> dust=new List<ParticleSystem>();
        readonly Dictionary<Renderer,Material[]> originals=new Dictionary<Renderer,Material[]>();
        readonly Dictionary<Renderer,bool> hiddenSideWalls=new Dictionary<Renderer,bool>();
        FreeRhythmCombatController game;
        public bool Initialized {get;private set;}
        public int DustBudget {get;private set;}
        public static void Attach(GameObject root,FreeRhythmCombatController owner)
        {if(!root||root.GetComponent<ClockyardRouteAtmosphere>())return;root.AddComponent<ClockyardRouteAtmosphere>().game=owner;}
        IEnumerator Start()
        {
            var detail=GetComponent<ClockyardDetailPass>();
            while(detail&&!detail.Initialized&&string.IsNullOrEmpty(detail.Failure))yield return null;
            var steps=transform.Find("E_BeatStair_RealCollision");if(!steps)yield break;
            var floorAsset=Resources.Load<Material>("Clockyard/DetailV1/Materials/CYDetail_Floor");
            var wallAsset=Resources.Load<Material>("Clockyard/DetailV1/Materials/CYDetail_Wall");
            if(!floorAsset||!wallAsset)yield break;
            var floor=new Material(floorAsset){name="CY_E_DeepBlueSlate",hideFlags=HideFlags.DontSave};
            // Preserve the original deep-blue floor texture, tint and PBR settings on every E landing.
            owned.Add(floor);
            var wall=new Material(wallAsset){name="CY_E_NeutralStone",hideFlags=HideFlags.DontSave};
            wall.SetColor("_BaseColor",new Color(.56f,.58f,.61f));wall.SetFloat("_BumpScale",.48f);owned.Add(wall);
            foreach(var renderer in steps.GetComponentsInChildren<MeshRenderer>(true))
            {
                originals[renderer]=renderer.sharedMaterials;
                bool slab=renderer.name=="S_Fixed"||renderer.name=="REST_Fixed"||renderer.name.StartsWith("Moving_")||renderer.name=="E_SquareArena_9_6m"||renderer.name=="R2_FixedNeck";
                renderer.sharedMaterial=slab?floor:wall;
            }
            // These legacy solid sides block the open-sky jump route. Keep its collision boundary.
            foreach(string name in new[]{"E_North","E_South"})
            {
                var side=steps.Find(name);var renderer=side?side.GetComponent<Renderer>():null;
                if(renderer){hiddenSideWalls[renderer]=renderer.enabled;renderer.enabled=false;}
            }
            // The adjoining descending bridge already has a brass handrail. Its legacy six-metre
            // wall panels read as two black screens above the jump destination. Hide only those
            // panels; retain the handrails, original colliders and the Boss doorway itself.
            var architecture=transform.Find("01_StaticArchitecture");
            float stairStart=FreeRhythmCombatController.ClockyardOrigin.x+ClockyardRouteGeometry.StairStartCell*1.2f;
            float stairEnd=FreeRhythmCombatController.ClockyardOrigin.x+ClockyardRouteGeometry.StairEndCell*1.2f;
            if(architecture)foreach(var segment in architecture.GetComponentsInChildren<Transform>(true))
            {
                Vector3 p=segment.position;
                if(!segment.name.StartsWith("WallSegment_Outer_")||p.x<stairStart||p.x>=stairEnd||
                    Mathf.Min(Mathf.Abs(p.z-51.6f),Mathf.Abs(p.z-55.2f))>.02f)continue;
                foreach(var renderer in segment.GetComponentsInChildren<Renderer>(true))
                {hiddenSideWalls[renderer]=renderer.enabled;renderer.enabled=false;}
            }
            var moteShader=Resources.Load<Shader>("Clockyard/ClockyardAirMotes");
            var beamShader=Resources.Load<Shader>("Clockyard/ClockyardSoftBeam");
            if(moteShader&&beamShader)
            {
                var motes=new Material(moteShader){name="CY_Route_LocalMotes",hideFlags=HideFlags.DontSave};owned.Add(motes);
                var texture=new Texture2D(32,32,TextureFormat.RGBA32,false){name="CY_Route_BeamFalloff",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
                var pixels=new Color[32*32];for(int y=0;y<32;y++)for(int x=0;x<32;x++){float u=(x+.5f)/32,v=(y+.5f)/32;pixels[y*32+x]=new Color(1,1,1,Mathf.Pow(Mathf.Sin(u*Mathf.PI),4)*Mathf.Sin(v*Mathf.PI));}texture.SetPixels(pixels);texture.Apply();owned.Add(texture);
                for(int i=0;i<3;i++)
                {
                    float z=LaserGalleryTimeline.StationZ(i);
                    LocalDust("C_Pillar_LightDust_"+i,new Vector3(0,1.7f,z),new Vector3(2.4f,2.5f,1.6f),24,new Color(.88f,.76f,.55f,.18f),motes,(uint)(36001+i));
                    Beam("C_Pillar_SideShaft_"+i,new Vector3(0,.42f,z),new Vector3(-1.65f,3.3f,.1f),.75f,new Color(1,.78f,.48f,.030f),beamShader,texture);
                }
                float[] centers={9.6f,18,25.2f};
                for(int i=0;i<centers.Length;i++)
                {
                    LocalDust("E_Moon_Dust_"+i,new Vector3(centers[i],1.8f,47.4f),new Vector3(2.8f,2.6f,2.4f),24,new Color(.68f,.76f,.88f,.20f),motes,(uint)(42001+i));
                    Beam("E_Moon_Shaft_"+i,new Vector3(centers[i],.42f,47.4f),new Vector3(-2,4.5f,-1),1.2f,new Color(.65f,.75f,.93f,.022f),beamShader,texture);
                }
            }
            Initialized=true;
        }
        void LocalDust(string name,Vector3 position,Vector3 size,int count,Color color,Material mat,uint seed)
        {
            var go=new GameObject(name,typeof(ParticleSystem));go.transform.SetParent(transform,false);go.transform.position=position;owned.Add(go);
            var ps=go.GetComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);ps.useAutoRandomSeed=false;ps.randomSeed=seed;
            var m=ps.main;m.loop=true;m.duration=18;m.startLifetime=18;m.prewarm=true;m.playOnAwake=false;m.maxParticles=count;m.startSpeed=.008f;m.startSize=new ParticleSystem.MinMaxCurve(.012f,.023f);m.startColor=color;m.simulationSpace=ParticleSystemSimulationSpace.World;
            var e=ps.emission;e.rateOverTime=count/18f;
            var s=ps.shape;s.shapeType=ParticleSystemShapeType.Box;s.scale=size;
            var v=ps.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;v.x=new ParticleSystem.MinMaxCurve(-.012f,.017f);v.y=new ParticleSystem.MinMaxCurve(.006f,.022f);v.z=new ParticleSystem.MinMaxCurve(-.009f,.014f);
            var c=ps.colorOverLifetime;c.enabled=true;var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.18f),new GradientAlphaKey(1,.78f),new GradientAlphaKey(0,1)});c.color=grad;
            var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            dust.Add(ps);DustBudget+=count;
        }
        void Beam(string name,Vector3 floor,Vector3 direction,float width,Color color,Shader shader,Texture texture)
        {
            var mat=new Material(shader){name=name+"_Material",hideFlags=HideFlags.DontSave};mat.SetTexture("_BaseMap",texture);mat.SetColor("_BaseColor",color);owned.Add(mat);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(transform,false);go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);owned.Add(go);
            var mesh=new Mesh{name=name+"_SoftCross",hideFlags=HideFlags.DontSave};owned.Add(mesh);var vertices=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
            foreach(var axis in new[]{Vector3.right,Vector3.forward}){int n=vertices.Count;vertices.Add(floor-axis*width*.5f);vertices.Add(floor+direction-axis*.12f);vertices.Add(floor+direction+axis*.12f);vertices.Add(floor+axis*width*.5f);uv.AddRange(new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)});indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        }
        void LateUpdate()
        {
            if(!Initialized||!game)return;bool run=game.HasStarted&&!game.Paused&&!game.Rules.Dead&&!game.Rules.Won;
            foreach(var ps in dust)if(ps){if(run&&!ps.isPlaying)ps.Play();else if(!run&&ps.isPlaying)ps.Pause();}
        }
        void OnDestroy(){foreach(var pair in hiddenSideWalls)if(pair.Key)pair.Key.enabled=pair.Value;foreach(var pair in originals)if(pair.Key)pair.Key.sharedMaterials=pair.Value;foreach(var obj in owned)if(obj)Destroy(obj);}
    }
}
