using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Small musical fittings share this level's existing bronze/iron/linen. No collision or extra lights.
    public sealed class ClockyardMusicalAccents : MonoBehaviour
    {
        readonly List<Mesh> owned=new List<Mesh>();
        Transform props;
        ClockyardBeatRig rig;
        Material brass,iron,paper,ink;
        public int BellCount {get;private set;}
        public int PendulumCount {get;private set;}
        public int PageCount {get;private set;}
        public static void Attach(GameObject root)
        {
            if(!root||root.GetComponent<ClockyardMusicalAccents>())return;
            var fx=root.AddComponent<ClockyardMusicalAccents>();fx.Build();
        }
        Material Find(string token)
        {
            foreach(var renderer in GetComponentsInChildren<Renderer>(true))foreach(var mat in renderer.sharedMaterials)
                if(mat&&mat.name.Contains(token))return mat;
            return null;
        }
        void Build()
        {
            props=transform.Find("02_ReplaceableProps");rig=GetComponent<ClockyardBeatRig>();if(!props||!rig)return;
            brass=Find("CY_AgedBronze");iron=Find("CY_BlackIron");paper=Find("AgedScorePaper")??Find("CY_DustyLinen");ink=Find("ScoreInk")??iron;
            if(!brass||!iron||!paper||!ink)return;
            if(name.Contains("FreeCombat"))
            {
                Bell(new Vector3(-2.1f,3.35f,1.25f),90,"EntryArchBell");
                Page(props.Find("BC1_FreeCabinetReplacement"),new Vector3(.66f,1.376f,.19f),"OfferingPage");
            }
            else
            {
                // Expanded-route coordinates: mounts sit by walls, and every moving bottom is above 2.5m.
                Bell(new Vector3(2.18f,3.50f,14.4f),0,"NorthPassageBell");
                Bell(new Vector3(18f,3.50f,33.77f),90,"EastPassageBell");
                Pendulum(new Vector3(1.99f,3.08f,20.4f),-90,"NorthWallMetronome");
                Pendulum(new Vector3(19.2f,3.08f,33.97f),0,"EastWallMetronome");
                Page(props.Find("BC1_02_PrayerCabinet"),new Vector3(.60f,.877f,.17f),"CloisterPage");
                // Lower chapel additions are wall mounted at unchanged original art scale.
                Vector3 P(float x,float h,float z)=>ClockyardRouteGeometry.ExpandLocal(new Vector3(x*1.2f,h,z*1.2f));
                Bell(P(11.30f,3.80f,6.5f),90,"V19_LowerWestBell");
                Bell(P(19.95f,3.80f,12.1f),-90,"V19_LowerEastBell");
                Pendulum(P(19.97f,3.16f,8.25f),90,"V19_LowerWallMetronome");
                var stand=Group("V19_WallScoreStand",props,P(11.55f,0,13.1f));stand.localRotation=Quaternion.Euler(0,90,0);
                Primitive("IronFoot",PrimitiveType.Cube,stand,new Vector3(0,.035f,0),new Vector3(.45f,.07f,.35f),iron);
                Primitive("IronScorePole",PrimitiveType.Cylinder,stand,new Vector3(0,.57f,0),new Vector3(.025f,.52f,.025f),iron);
                var top=Group("ScoreTray",stand,new Vector3(0,1.12f,0));top.localRotation=Quaternion.Euler(-20,0,0);
                Primitive("BronzeTray",PrimitiveType.Cube,top,Vector3.zero,new Vector3(.42f,.018f,.30f),brass);
                Page(top,new Vector3(0,.014f,0),"V19_ChapelScoreLeaf");
                foreach(var item in new[]{new Vector3(11.45f,0,6.5f),new Vector3(19.8f,0,10.8f)})
                {
                    var shelf=Group(item.x<15?"V19_CandleShelf_West":"V19_CandleShelf_East",props,P(item.x,.28f,item.z));
                    shelf.localRotation=Quaternion.Euler(0,item.x<15?90:-90,0);
                    Primitive("FixedIronShelf",PrimitiveType.Cube,shelf,new Vector3(.075f,-.035f,.035f),new Vector3(.55f,.06f,.32f),iron);
                }
                ClockyardLowerHallAtmosphere.Attach(gameObject);
            }
        }
        Transform Group(string label,Transform parent,Vector3 position)
        {var t=new GameObject("V17_"+label).transform;t.SetParent(parent,false);t.localPosition=position;return t;}
        GameObject Primitive(string label,PrimitiveType type,Transform parent,Vector3 position,Vector3 scale,Material mat)
        {
            var go=GameObject.CreatePrimitive(type);go.name=label;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        void Bell(Vector3 position,float yaw,string label)
        {
            var mount=Group(label,props,position);mount.localRotation=Quaternion.Euler(0,yaw,0);
            Primitive("WallBracket",PrimitiveType.Cube,mount,new Vector3(-.12f,.03f,0),new Vector3(.31f,.035f,.05f),iron);
            var pivot=Group("SuspendedBellPivot",mount,new Vector3(0,-.025f,0));
            Primitive("ShortChain",PrimitiveType.Cylinder,pivot,new Vector3(0,-.105f,0),new Vector3(.012f,.105f,.012f),iron);
            var bell=new GameObject("AgedBronzeBell",typeof(MeshFilter),typeof(MeshRenderer));bell.transform.SetParent(pivot,false);bell.transform.localPosition=Vector3.down*.20f;
            bell.GetComponent<MeshFilter>().sharedMesh=BellMesh();bell.GetComponent<MeshRenderer>().sharedMaterial=brass;
            Primitive("Clapper",PrimitiveType.Sphere,pivot,new Vector3(0,-.485f,0),Vector3.one*.057f,brass);
            rig.Sway(pivot,Vector3.forward,4,2);BellCount++;
        }
        Mesh BellMesh()
        {
            // Modest lathed fitting, shared established bronze finish; hollow lip stays legible in grazing light.
            const int n=24;float[] y={0,-.045f,-.14f,-.25f,-.28f,-.28f,-.25f,-.14f,-.045f};
            float[] r={.047f,.069f,.091f,.145f,.157f,.139f,.127f,.073f,.051f};
            var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            for(int ring=0;ring<y.Length;ring++)for(int k=0;k<=n;k++){float a=k*Mathf.PI*2/n;v.Add(new Vector3(Mathf.Cos(a)*r[ring],y[ring],Mathf.Sin(a)*r[ring]));uv.Add(new Vector2(k/(float)n,ring/(float)(y.Length-1)));}
            for(int ring=0;ring<y.Length-1;ring++)for(int k=0;k<n;k++){int a=ring*(n+1)+k,b=a+1,c=a+n+2,d=a+n+1;tri.AddRange(new[]{a,b,c,a,c,d});}
            var mesh=new Mesh{name="Clockyard_V17_SmallHollowBell"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();owned.Add(mesh);return mesh;
        }
        void Pendulum(Vector3 position,float yaw,string label)
        {
            var mount=Group(label,props,position);mount.localRotation=Quaternion.Euler(0,yaw,0);
            Primitive("IronBackPlate",PrimitiveType.Cube,mount,Vector3.zero,new Vector3(.26f,.70f,.035f),iron);
            var pivot=Group("BeatWeightPivot",mount,new Vector3(0,.27f,-.035f));
            Primitive("PendulumRod",PrimitiveType.Cube,pivot,new Vector3(0,-.24f,0),new Vector3(.014f,.48f,.018f),brass);
            Primitive("PendulumWeight",PrimitiveType.Sphere,pivot,new Vector3(0,-.46f,0),new Vector3(.11f,.13f,.038f),brass);
            rig.Sway(pivot,Vector3.forward,4,2,.5f);PendulumCount++;
        }
        void Page(Transform table,Vector3 localPosition,string label)
        {
            if(!table)return;
            var anchor=Group(label,table,localPosition);anchor.localRotation=Quaternion.Euler(0,-12,0);
            var pivot=Group("PinnedScoreLeaf",anchor,new Vector3(-.15f,0,0));
            Primitive("ScorePaper",PrimitiveType.Cube,pivot,new Vector3(.15f,.003f,0),new Vector3(.30f,.006f,.22f),paper);
            for(int k=0;k<5;k++)Primitive("Staff",PrimitiveType.Cube,pivot,new Vector3(.15f,.0062f,-.05f+k*.018f),new Vector3(.23f,.0012f,.0018f),ink);
            for(int k=0;k<3;k++)
            {
                Primitive("NoteHead",PrimitiveType.Sphere,pivot,new Vector3(.07f+k*.073f,.0075f,-.03f+(k%2)*.018f),new Vector3(.014f,.0025f,.009f),ink);
                Primitive("NoteStem",PrimitiveType.Cube,pivot,new Vector3(.076f+k*.073f,.0075f,-.014f+(k%2)*.018f),new Vector3(.0015f,.002f,.03f),ink);
            }
            Primitive("FixedBrassPageClip",PrimitiveType.Cube,anchor,new Vector3(-.143f,.011f,-.05f),new Vector3(.025f,.012f,.068f),brass);
            rig.Sway(pivot,Vector3.forward,1.2f,4,.125f);PageCount++;
        }
        void OnDestroy(){foreach(var mesh in owned)if(mesh)Destroy(mesh);}
    }
}
