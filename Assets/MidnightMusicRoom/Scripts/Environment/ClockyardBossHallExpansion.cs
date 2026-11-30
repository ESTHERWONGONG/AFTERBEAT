using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // A single lower-hall construction pass. No gameplay clocks, attacks, UI or global lighting settings.
    public sealed class ClockyardBossHallExpansion : MonoBehaviour
    {
        const string Detail="Clockyard/DetailV1/",Tripo="Clockyard/TripoArchitectureV1/",New="Clockyard/BossHallV38/";
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        Transform shell,dressing,upper;Material stone,wall,trim,iron,bronze,coffin,linen,wax,flame;
        public bool Initialized {get;private set;}
        public int CoffinCount{get;private set;}
        public int GalleryBayCount{get;private set;}
        public int ChainStrands{get;private set;}
        public static void Build(GameObject root)
        {
            if(root.GetComponent<ClockyardBossHallExpansion>())return;
            var pass=root.AddComponent<ClockyardBossHallExpansion>();pass.Construct();
        }
        Material Mat(string path){var m=Resources.Load<Material>(path);if(!m)throw new InvalidOperationException("Boss hall material missing: "+path);return m;}
        Transform Group(string name,Transform parent){var g=new GameObject(name).transform;g.SetParent(parent,false);return g;}
        void Construct()
        {
            stone=Mat("Clockyard/BossFloorV54/CYBoss_FloorStone");wall=Stone("Wall",new Color(.56f,.58f,.61f),.48f);trim=Stone("Trim",new Color(.47f,.49f,.52f),.38f);
            iron=Mat(Detail+"Materials/CYDetail_Iron");bronze=Mat(Detail+"Materials/CYDetail_Bronze");coffin=Mat(New+"Materials/CYBoss_Sarcophagus");
            linen=Mat("Clockyard/FabricDetailV35/Materials/CYFabric_Linen_V35");
            wax=Tint("BossIvoryWax",new Color(.66f,.57f,.41f),false);flame=Tint("BossCandleEmission",new Color(1,.54f,.16f),true);
            shell=Group("BossHall_20x28_PhysicalShell",transform);dressing=Group("BossHall_SideDressings",transform);upper=Group("BossHall_FalseGallery_NoTraversal",transform);
            BuildFloorAndWalls();BuildArcades();BuildOfferings();BuildAltar();BuildOverhead();MoveFormerEastWallProps();
            ClockyardBossChainBells.Attach(upper);
            ClockyardBossMadonna.ReplaceAltar(dressing);
            if (!ClockyardBossKitV53.Build(transform, dressing, upper))
                ClockyardBossPillarArches.Replace(dressing, upper);
            ClockyardBossExitArch.Attach(gameObject);
            Initialized=true;
            ClockyardBossHallLighting.Attach(gameObject);
            ClockyardBossKitV53.FinishLighting(transform);
        }
        void MoveFormerEastWallProps()
        {
            var props=transform.Find("02_ReplaceableProps");
            foreach(Transform child in props)
            {
                if(child.name=="V17_V19_LowerEastBell"||child.name=="V17_V19_LowerWallMetronome"||child.name=="V17_V19_CandleShelf_East")
                {var p=child.localPosition;p.x=ClockyardBossHallLayout.Local(75.9f,0,0).x;child.localPosition=p;}
                // The old wall lantern and cloth followed a 12m room wall that is now interior.
                if(child.name=="Lantern_HangingPivot"&&child.localPosition.x>62&&child.localPosition.z>39)
                {var p=child.localPosition;p.x=ClockyardBossHallLayout.Local(75.8f,0,0).x;child.localPosition=p;}
                if(child.name.Contains("Banner")&&child.localPosition.x>50&&child.localPosition.y>0)
                {var p=child.localPosition;p.z=ClockyardBossHallLayout.Local(0,0,62.95f).z;child.localPosition=p;}
            }
        }
        Material Stone(string kind,Color tint,float bump)
        {
            var m=new Material(Mat(Detail+"Materials/CYDetail_"+kind)){name="CYBoss_"+kind+"_Neutral"};
            m.SetColor("_BaseColor",tint);m.SetFloat("_BumpScale",bump);owned.Add(m);return m;
        }
        Material Tint(string name,Color color,bool emission)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.24f);
            if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*3);}
            owned.Add(m);return m;
        }
        GameObject Box(string name,Transform parent,Vector3 center,Vector3 size,Material material,bool collision=false)
        {
            var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));g.transform.SetParent(parent,false);g.transform.localPosition=ClockyardBossHallLayout.Local(center);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();Vector3 h=size*.5f;
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n=vertices.Count;Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
                foreach(var p in new[]{a,b,c,d}){vertices.Add(p);var world=p+center;uv.Add(Mathf.Abs(normal.y)>.5f?new Vector2(world.x,world.z)/3.5f:Mathf.Abs(normal.x)>.5f?new Vector2(world.z,world.y)/3.5f:new Vector2(world.x,world.y)/3.5f);}
                triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            Face(new Vector3(-h.x,h.y,-h.z),new Vector3(-h.x,h.y,h.z),new Vector3(h.x,h.y,h.z),new Vector3(h.x,h.y,-h.z));
            Face(new Vector3(-h.x,-h.y,h.z),new Vector3(-h.x,-h.y,-h.z),new Vector3(h.x,-h.y,-h.z),new Vector3(h.x,-h.y,h.z));
            Face(new Vector3(-h.x,-h.y,-h.z),new Vector3(-h.x,h.y,-h.z),new Vector3(h.x,h.y,-h.z),new Vector3(h.x,-h.y,-h.z));
            Face(new Vector3(h.x,-h.y,h.z),new Vector3(h.x,h.y,h.z),new Vector3(-h.x,h.y,h.z),new Vector3(-h.x,-h.y,h.z));
            Face(new Vector3(-h.x,-h.y,h.z),new Vector3(-h.x,h.y,h.z),new Vector3(-h.x,h.y,-h.z),new Vector3(-h.x,-h.y,-h.z));
            Face(new Vector3(h.x,-h.y,-h.z),new Vector3(h.x,h.y,-h.z),new Vector3(h.x,h.y,h.z),new Vector3(h.x,-h.y,h.z));
            var mesh=new Mesh{name=name+"_MetreUV"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();owned.Add(mesh);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;g.GetComponent<MeshRenderer>().sharedMaterial=material;
            if(collision)g.AddComponent<BoxCollider>().size=size;return g;
        }
        void BuildFloorAndWalls()
        {
            const float y=ClockyardBossHallLayout.FloorY;
            for(int ix=0;ix<7;ix++)for(int iz=0;iz<5;iz++)Box("BossFloor_"+ix+"_"+iz,shell,new Vector3(50.6f+ix*4,y-.16f,45.4f+iz*4),new Vector3(4,.32f,4),stone,true);
            void Wall(string name,float x,float z,float sx,float sz,float h=13,float bottom=y)
            {Box(name,shell,new Vector3(x,bottom+h*.5f,z),new Vector3(sx,h,sz),wall,true);}
            Wall("EastApseWall",76.76f,53.4f,.32f,20.64f);
            Wall("SouthWall",62.6f,43.24f,28,.32f);
            // North exit retains its original two-leaf width and victory semantics, moved with the north wall.
            Wall("NorthWallWest",53.1f,63.56f,9,.32f);Wall("NorthWallEast",68.3f,63.56f,16.6f,.32f);
            Wall("NorthExitLintel",58.8f,63.56f,2.4f,.32f,9.5f,y+3.5f);
            // Original west gate and F stairs stay untouched; opening is precisely the original 3.6m passage.
            Wall("WestWallSouth",48.44f,47.5f,.32f,8.2f);Wall("WestWallNorth",48.44f,59.3f,.32f,8.2f);
            Wall("WestEntryLintel",48.44f,53.4f,.32f,3.6f,7.8f,y+5.2f);
            Box("HighVaultOpaqueCeiling",shell,new Vector3(62.6f,y+13.15f,53.4f),new Vector3(28,.3f,20),wall,true);
            foreach(float z in new[]{43.58f,63.22f})
            {
                if (z > 53.4f)
                {
                    // The exit threshold is a passage, not a continuous decorative wall base.
                    Box("LowerStoneSkirting_ExitLeft",shell,new Vector3(53.11f,y+.22f,z),new Vector3(9.02f,.44f,.3f),trim);
                    Box("LowerStoneSkirting_ExitRight",shell,new Vector3(68.29f,y+.22f,z),new Vector3(16.62f,.44f,.3f),trim);
                }
                else Box("LowerStoneSkirting",shell,new Vector3(62.6f,y+.22f,z),new Vector3(28,.44f,.3f),trim);
                Box("UpperCornice",upper,new Vector3(62.6f,y+10.9f,z),new Vector3(28,.20f,.58f),trim);
            }
        }
        GameObject Model(string path,Transform parent,Vector3 world,float yaw=0,Material material=null)
        {
            var prefab=Resources.Load<GameObject>(path);if(!prefab)throw new InvalidOperationException("Boss hall model missing: "+path);
            var go=Instantiate(prefab,parent,false);go.name=path.Substring(path.LastIndexOf('/')+1);go.transform.localPosition=ClockyardBossHallLayout.Local(world);go.transform.localRotation=Quaternion.Euler(0,yaw,0);
            foreach(var c in go.GetComponentsInChildren<Collider>(true)){c.enabled=false;Destroy(c);}
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))if(material)r.sharedMaterial=material;
            return go;
        }
        GameObject Lods(string prefix,Transform parent,Vector3 world,float yaw,Material material,bool shadow=true)
        {
            var group=Group(prefix.Substring(prefix.LastIndexOf('/')+1)+"_ThreeLevels",parent);group.localPosition=ClockyardBossHallLayout.Local(world);group.localRotation=Quaternion.Euler(0,yaw,0);
            var levels=new LOD[3];for(int i=0;i<3;i++)
            {
                var prefab=Resources.Load<GameObject>(prefix+"_Level"+i);if(!prefab)throw new InvalidOperationException("Boss LOD missing "+prefix+" "+i);
                var child=Instantiate(prefab,group,false);child.transform.localPosition=Vector3.zero;
                foreach(var existing in child.GetComponentsInChildren<LODGroup>(true))Destroy(existing);
                var rs=child.GetComponentsInChildren<Renderer>(true);foreach(var r in rs){if(material)r.sharedMaterial=material;r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;}
                foreach(var c in child.GetComponentsInChildren<Collider>(true)){c.enabled=false;Destroy(c);}
                levels[i]=new LOD(i==0?.18f:i==1?.065f:.008f,rs);
            }
            var lod=group.gameObject.AddComponent<LODGroup>();lod.SetLODs(levels);lod.RecalculateBounds();return group.gameObject;
        }
        void BuildArcades()
        {
            float y=ClockyardBossHallLayout.FloorY;
            foreach(float z in new[]{45.2f,61.6f})
            {
                foreach(float x in new[]{53.4f,58.2f,63f,67.8f,72.6f})
                {
                    Model(Tripo+"Models/ArchCrown_Detail",dressing,new Vector3(x,y,z),0,trim);
                    // One pier at each bay boundary, shared visually between adjacent arches.
                    GalleryBayCount++;
                    var high=Model(Detail+"Models/ArchModule_Detail",upper,new Vector3(x,y+6.25f,z<53?44.25f:62.55f),0,trim);high.transform.localScale=new Vector3(1,.78f,.65f);
                }
                foreach(float x in new[]{51.3f,55.5f,56.1f,60.3f,60.9f,65.1f,65.7f,69.9f,70.5f,74.7f})
                {
                    Lods(Tripo+"Models/Tripo_Pillar",dressing,new Vector3(x,y,z),0,null);
                    Box("PierCollar",dressing,new Vector3(x,y+3.04f,z),new Vector3(.79f,.14f,.86f),trim);
                    Box("PierCollision",dressing,new Vector3(x,y+1.5f,z),new Vector3(.60f,3,.72f),wall,true).GetComponent<Renderer>().enabled=false;
                }
                float galleryZ=z<53?44f:62.8f;
                Box("FalseGalleryLedge",upper,new Vector3(62.6f,y+5.52f,galleryZ),new Vector3(25.2f,.25f,1.2f),trim);
                Box("GalleryStoneRail",upper,new Vector3(62.6f,y+6.38f,z<53?44.58f:62.22f),new Vector3(25.2f,.16f,.22f),trim);
                for(int i=0;i<48;i++)Box("GalleryBaluster",upper,new Vector3(50.25f+i*.52f,y+5.98f,z<53?44.58f:62.22f),new Vector3(.09f,.80f,.13f),trim);
            }
            foreach(float x in new[]{53.4f,63f,72.6f})
                Box("VaultTieBeam",upper,new Vector3(x,y+11.8f,53.4f),new Vector3(.22f,.32f,19.7f),trim);
        }
        void BuildOfferings()
        {
            float y=ClockyardBossHallLayout.FloorY;
            foreach(float z in new[]{44.55f,62.25f})foreach(float x in z<53?new[]{54.6f,59.4f,64.2f,69f}:new[]{53.8f,62.4f,67.2f,72f})
            {
                var c=Lods(New+"Models/Tripo_Sarcophagus",dressing,new Vector3(x,y+.10f,z),90,coffin);
                Box("CoffinStonePlinth",dressing,new Vector3(x,y+.05f,z),new Vector3(2.5f,.10f,1.12f),trim,true);
                var col=c.AddComponent<BoxCollider>();col.center=new Vector3(0,.59f,0);col.size=new Vector3(.94f,1.18f,2.3f);CoffinCount++;
                Candles(new Vector3(x+1.4f,y,z),3);
            }
            foreach(float x in new[]{55.8f,66.2f})Lods(Tripo+"Models/Tripo_Carpet",dressing,new Vector3(x,y+.004f,53.4f),90,Mat("Clockyard/FabricDetailV35/Materials/CYFabric_Carpet_V35"),false);
            foreach(var p in new[]{new Vector3(51.2f,y,44.7f),new Vector3(74.6f,y,48.6f),new Vector3(74.6f,y,58.2f)})
            {
                Box("VotiveStoneShelf",dressing,p+Vector3.up*.38f,new Vector3(1.1f,.76f,.7f),trim,true);
                Model(Detail+"Models/Censer_Detail",dressing,p+new Vector3(-.22f,.76f,0),0,bronze);
                Model(Detail+"Models/VotiveBox_Detail",dressing,p+new Vector3(.25f,.76f,0));Candles(p+new Vector3(.6f,0,0),3);
            }
        }
        void BuildAltar()
        {
            float y=ClockyardBossHallLayout.FloorY;
            Box("AltarLowerDais",dressing,new Vector3(73.6f,y+.14f,53.4f),new Vector3(4.3f,.28f,8.8f),trim,true);
            Box("AltarUpperDais",dressing,new Vector3(74f,y+.37f,53.4f),new Vector3(3.2f,.20f,7.2f),trim,true);
            Box("AltarTable",dressing,new Vector3(73.6f,y+1.02f,53.4f),new Vector3(1.2f,1.1f,4.4f),wall,true);
            // Use the accepted shrouded shrine; its real material keeps the puppet-religion identity.
            var shrine=Model("Clockyard/Models/M04_covered_marker",dressing,new Vector3(75.15f,y+.48f,53.4f),-90,linen);
            Fit(shrine,new Vector3(3.0f,6.5f,1.6f));
            foreach(float z in new[]{50.7f,52.1f,54.7f,56.1f})Candles(new Vector3(73.25f,y+1.59f,z),4);
            Point("AltarWarmPool",new Vector3(73.0f,y+3.1f,53.4f),new Color(1,.65f,.32f),5,10);
        }
        void Fit(GameObject go,Vector3 size)
        {
            Bounds b=new Bounds();bool first=true;foreach(var r in go.GetComponentsInChildren<Renderer>())
            {foreach(var p in Corners(r.localBounds)){var q=go.transform.InverseTransformPoint(r.transform.TransformPoint(p));if(first){b=new Bounds(q,Vector3.zero);first=false;}else b.Encapsulate(q);}}
            Vector3 s=new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z);go.transform.localScale=s;
            // Keep authored origin, then ground the actual lowest vertex/bounds.
            go.transform.localPosition-=go.transform.localRotation*Vector3.Scale(new Vector3(b.center.x,b.min.y,b.center.z),s);
        }
        static IEnumerable<Vector3> Corners(Bounds b){for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)yield return b.center+Vector3.Scale(b.extents,new Vector3(x,y,z));}
        void BuildOverhead()
        {
            float y=ClockyardBossHallLayout.FloorY;
            Chain(new Vector3(52.2f,y+8,45f),new Vector3(73.8f,y+8,45f),1.6f);
            Chain(new Vector3(52.2f,y+8,61.8f),new Vector3(73.8f,y+8,61.8f),1.6f);
            Chain(new Vector3(74.8f,y+8.8f,46f),new Vector3(74.8f,y+8.8f,60.8f),2.2f);
            foreach(float x in new[]{54f,63f,72f})foreach(float z in new[]{47.8f,59f})
                Point("BossSideGalleryBounce",new Vector3(x,y+5.3f,z),new Color(.69f,.72f,.78f),30,12);
            // Chains never cross the original boss descent column x53.4..57,z51.6..55.2.
            foreach(float x in new[]{53.4f,63f,72.6f})foreach(float z in new[]{44.9f,61.9f})
                Model(Detail+"Models/SmallBell_Detail",upper,new Vector3(x,y+4.9f,z),0,bronze);
            foreach(float x in new[]{56f,66f,74f})
            {
                var light=Point("UpperCoolWash",new Vector3(x,y+9.7f,60.8f),new Color(.57f,.70f,.90f),24,17);
                light.type=LightType.Spot;light.spotAngle=68;light.innerSpotAngle=34;
                light.transform.localRotation=Quaternion.LookRotation(new Vector3(0,-8,-8));
            }
        }
        void Chain(Vector3 a,Vector3 b,float sag)
        {
            var prefab=Resources.Load<GameObject>(New+"Models/Chain_Link");var mf=prefab?prefab.GetComponentInChildren<MeshFilter>():null;if(!mf)throw new InvalidOperationException("Shared chain link missing.");
            int count=Mathf.CeilToInt(Vector3.Distance(a,b)/.12f);var combine=new CombineInstance[count];
            for(int i=0;i<count;i++)
            {
                float t=(i+.5f)/count;Vector3 p=Vector3.Lerp(a,b,t)+Vector3.down*(4*sag*t*(1-t));
                Vector3 tangent=(b-a)+Vector3.down*(4*sag*(1-2*t));
                Quaternion q=Quaternion.FromToRotation(Vector3.up,tangent.normalized)*Quaternion.AngleAxis(i%2*90,Vector3.up);
                combine[i]=new CombineInstance{mesh=mf.sharedMesh,transform=Matrix4x4.TRS(ClockyardBossHallLayout.Local(p),q,Vector3.one)*mf.transform.localToWorldMatrix};
            }
            var mesh=new Mesh{name="RepeatedChainStrand"};mesh.indexFormat=IndexFormat.UInt32;mesh.CombineMeshes(combine,true,true);owned.Add(mesh);
            var g=new GameObject("HighChain_NoPhysics",typeof(MeshFilter),typeof(MeshRenderer));g.transform.SetParent(upper,false);g.GetComponent<MeshFilter>().sharedMesh=mesh;g.GetComponent<MeshRenderer>().sharedMaterial=iron;ChainStrands++;
        }
        void Candles(Vector3 p,int count)
        {
            for(int i=0;i<count;i++)
            {
                float h=.24f+(i%3)*.11f;Vector3 at=p+new Vector3((i-(count-1)*.5f)*.16f,0,i%2*.08f);
                Primitive("Wax",PrimitiveType.Cylinder,at+Vector3.up*h*.5f,new Vector3(.08f,h*.5f,.08f),wax);
                Primitive("Flame",PrimitiveType.Sphere,at+Vector3.up*(h+.035f),new Vector3(.027f,.085f,.027f),flame);
            }
            Point("CandlePool_NoShadow",p+Vector3.up*.55f,new Color(1,.59f,.24f),1.4f,3.6f);
        }
        void Primitive(string name,PrimitiveType type,Vector3 p,Vector3 scale,Material m)
        {var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(dressing,false);g.transform.localPosition=ClockyardBossHallLayout.Local(p);g.transform.localScale=scale;var c=g.GetComponent<Collider>();c.enabled=false;Destroy(c);g.GetComponent<Renderer>().sharedMaterial=m;g.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;}
        Light Point(string name,Vector3 world,Color color,float strength,float range)
        {var l=new GameObject(name,typeof(Light)).GetComponent<Light>();l.transform.SetParent(transform.Find("03_Lighting"),false);l.transform.localPosition=ClockyardBossHallLayout.Local(world);l.type=LightType.Point;l.color=color;l.intensity=strength;l.range=range;l.shadows=LightShadows.None;return l;}
        void OnDestroy(){foreach(var asset in owned)if(asset)Destroy(asset);}
    }
}
