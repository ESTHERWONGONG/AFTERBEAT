using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using MidnightMusicRoom.Core;
namespace MidnightMusicRoom
{
    /// <summary>Real brass/iron clockwork. Head/shaft renderer bounds, solid colliders and contact geometry share one definition.</summary>
    public sealed class ClockyardLaserGalleryVfx : MonoBehaviour
    {
        sealed class Station
        {
            public Transform[] heads=new Transform[2],shafts=new Transform[2];
            public GalleryRhythmRingArt ringArt;
            public BoxCollider[] headColliders=new BoxCollider[2],shaftColliders=new BoxCollider[2];
            public LineRenderer[] faces=new LineRenderer[2],coils=new LineRenderer[2];
            public LineRenderer warning,safe,impact,ringTarget,ringApproach;public LineRenderer[] pips=new LineRenderer[4],sparks=new LineRenderer[8];
        }
        readonly Station[] stations=new Station[LaserGalleryTimeline.StationCount];
        readonly List<Renderer> all=new List<Renderer>(),metal=new List<Renderer>();
        readonly List<Collider> solids=new List<Collider>();readonly List<LineRenderer> lights=new List<LineRenderer>();
        readonly List<Material> owned=new List<Material>();readonly List<Mesh> reliefMeshes=new List<Mesh>();MaterialPropertyBlock block;Material ink,brass,iron,reliefBrass;Mesh bevel,headCore;Texture2D soft;
        double hitAt=-100;int hitStation=-1;bool built;readonly double[] replyAt={-100,-100,-100};
        static readonly Color Gold=new Color(3.5f,1.95f,.66f,1),Blue=new Color(.40f,1.15f,2.3f,1);
        public int RendererCount=>all.Count;
        public int SolidCount=>solids.Count;
        public BoxCollider HeadCollider(int station)=>HeadCollider(station,0);
        public BoxCollider ShaftCollider(int station)=>ShaftCollider(station,0);
        public BoxCollider HeadCollider(int station,int side)=>stations[station].headColliders[side];
        public BoxCollider ShaftCollider(int station,int side)=>stations[station].shaftColliders[side];
        public Vector3 CueCenter(int station)=>new Vector3(0,2.42f,LaserGalleryTimeline.StationZ(station));
        public void Build()
        {
            if(built)return;built=true;block=new MaterialPropertyBlock();
            var template=Resources.Load<Material>("PrototypeShaders/Lit");
            var shader=Resources.Load<Shader>("Clockyard/ClockyardSoftBeam")??Shader.Find("Midnight/ClockyardSoftBeam");
            if(!template||!shader)throw new System.InvalidOperationException("Persistent Lit and ClockyardSoftBeam resources are required for the mechanical gallery.");
            brass=new Material(template){name="CY_ClockHammer_AgedBrass"};brass.SetColor("_BaseColor",new Color(.46f,.30f,.115f));brass.SetFloat("_Metallic",.70f);brass.SetFloat("_Smoothness",.34f);owned.Add(brass);
            iron=new Material(template){name="CY_ClockHammer_BlackIron"};iron.SetColor("_BaseColor",new Color(.055f,.073f,.095f));iron.SetFloat("_Metallic",.62f);iron.SetFloat("_Smoothness",.26f);owned.Add(iron);
            // Only narrow relief lines emit; the large iron panel stays dark and receives scene lighting.
            var reliefTemplate=Resources.Load<Material>("Clockyard/ClockHammerEngravedBrass");
            if(!reliefTemplate)throw new System.InvalidOperationException("Persistent ClockHammerEngravedBrass template is required.");
            reliefBrass=new Material(reliefTemplate){name="CY_ClockHammer_EngravedBrass"};owned.Add(reliefBrass);
            ink=new Material(shader){name="CY_ClockHammer_GoldBlueLight"};owned.Add(ink);
            soft=new Texture2D(32,32,TextureFormat.RGBA32,false,true){name="ClockHammer_SoftStroke",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[1024];for(int y=0;y<32;y++)for(int x=0;x<32;x++){float d=(y+.5f)/32f*2-1;float end=Mathf.Min((x+.5f)/4f,(31.5f-x)/4f);pixels[y*32+x]=new Color(1,1,1,Mathf.Exp(-d*d*9)*Mathf.Clamp01(end));}soft.SetPixels(pixels);soft.Apply(false,true);ink.SetTexture("_BaseMap",soft);
            bevel=BeveledBox(new Vector3(.055f,.028f,.035f));
            // Recess the two Z faces inside the unchanged head envelope. Relief restores the
            // outer Z extent to exactly +/- .5; no surface lies outside the existing BoxCollider.
            headCore=Instantiate(bevel);headCore.name="CY_ClockHammer_RecessedCore";
            var coreVertices=headCore.vertices;for(int v=0;v<coreVertices.Length;v++)coreVertices[v].z*=.962f;
            headCore.vertices=coreVertices;headCore.RecalculateNormals();headCore.RecalculateBounds();
            for(int i=0;i<stations.Length;i++)
            {
                float z=LaserGalleryTimeline.StationZ(i);var s=stations[i]=new Station();
                var root=new GameObject("Ensemble_"+(i+1)+"_Paired_Stone_Columns");root.transform.SetParent(transform,false);root.layer=2;
                var rb=root.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;rb.interpolation=RigidbodyInterpolation.None;
                for(int side=0;side<2;side++)
                {
                    float sign=side==0?1:-1;
                    BuildPillar(root.transform,-sign*1.64f,z);
                    Solid("Brass_Capital_"+side,root.transform,new Vector3(-sign*1.64f,2.80f,z),new Vector3(.68f,.10f,.82f),brass,false);
                    Solid("Brass_Base_"+side,root.transform,new Vector3(-sign*1.64f,.43f,z),new Vector3(.68f,.10f,.82f),brass,false);
                    s.heads[side]=Solid("Moving_Brass_Clapper_"+side,root.transform,Vector3.zero,Vector3.one,brass,true);
                    s.headColliders[side]=s.heads[side].GetComponent<BoxCollider>();
                    s.heads[side].GetComponent<MeshFilter>().sharedMesh=headCore;BuildSideRelief(s.heads[side]);
                    for(int rail=0;rail<3;rail++)
                    {var trim=Solid("Iron_Recess_"+rail,s.heads[side],Vector3.zero,Vector3.one,iron,false);trim.localPosition=new Vector3(sign*.492f,0,-.29f+rail*.29f);trim.localScale=new Vector3(.012f,.76f,.038f);}
                    s.shafts[side]=Solid("Moving_Square_Iron_Ram_"+side,root.transform,Vector3.zero,Vector3.one,iron,true);
                    s.shaftColliders[side]=s.shafts[side].GetComponent<BoxCollider>();
                    s.faces[side]=Stroke("Clapper_Engraving_"+i+"_"+side,.018f,7);
                    s.coils[side]=Stroke("Wound_Brass_Spring_"+i+"_"+side,.020f,41);
                }
                s.warning=Stroke("Real_Head_Envelope_"+i,.030f,5);s.safe=Stroke("Observe_Then_Walk_"+i,.036f,3);s.impact=Stroke("Contact_Star_"+i,.035f,9);
                s.ringTarget=Stroke("Downbeat_Target_"+i,.027f,65);s.ringApproach=Stroke("Downbeat_Approach_"+i,.032f,65);
                s.ringArt=GalleryRhythmRingArt.Create(transform,i);
                for(int j=0;j<8;j++)s.sparks[j]=Stroke("Downbeat_Gold_Spark_"+i+"_"+j,.036f,2);
                for(int j=0;j<4;j++)s.pips[j]=Stroke("Bar_Stud_"+i+"_"+j,.045f,2);
            }
            Park();
        }
        void BuildPillar(Transform parent,float x,float z)
        {
            // Reuse the accepted Tripo stone mesh/PBR; this is not an untextured cube prop.
            var prefab=Resources.Load<GameObject>("Clockyard/TripoArchitectureV1/Models/Tripo_Pillar_Level1");
            if(!prefab)throw new System.InvalidOperationException("Accepted Tripo pillar resource is required for the paired gate.");
            var go=Instantiate(prefab,parent,false);go.name="Stone_Organ_Column";go.transform.position=new Vector3(x,LaserGalleryTimeline.FloorY,z);
            go.transform.localScale=new Vector3(1,.8f,1);
            foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            foreach(var r in go.GetComponentsInChildren<Renderer>(true)){all.Add(r);metal.Add(r);r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;}
            // One explicit static envelope; source decorative meshes contain no colliders.
            var c=go.AddComponent<BoxCollider>();c.center=new Vector3(0,1.5f,0);c.size=new Vector3(.60f,3,.72f);solids.Add(c);
        }
        Transform Solid(string name,Transform parent,Vector3 position,Vector3 scale,Material material,bool collider)
        {
            var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));g.layer=2;g.transform.SetParent(parent,false);g.transform.position=position;g.transform.localScale=scale;
            g.GetComponent<MeshFilter>().sharedMesh=bevel;var r=g.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;all.Add(r);metal.Add(r);
            if(collider){var c=g.AddComponent<BoxCollider>();c.size=Vector3.one;solids.Add(c);}return g.transform;
        }
        // +/-Z are the faces the rear-follow camera sees on approach and when looking back.
        // Merge the relief into two renderers per head, rather than dozens of tiny draw calls.
        void BuildSideRelief(Transform head)
        {
            var panels=new List<CombineInstance>();var engraving=new List<CombineInstance>();
            var arch=new[]{new Vector2(-.285f,-.335f),new Vector2(-.285f,.135f),new Vector2(-.245f,.245f),new Vector2(-.15f,.335f),new Vector2(0,.405f),new Vector2(.15f,.335f),new Vector2(.245f,.245f),new Vector2(.285f,.135f),new Vector2(.285f,-.335f),new Vector2(-.285f,-.335f)};
            var bell=new[]{new Vector2(0,.19f),new Vector2(-.065f,.15f),new Vector2(-.09f,.03f),new Vector2(-.115f,-.10f),new Vector2(-.16f,-.14f),new Vector2(.16f,-.14f),new Vector2(.115f,-.10f),new Vector2(.09f,.03f),new Vector2(.065f,.15f),new Vector2(0,.19f)};
            for(int side=-1;side<=1;side+=2)
            {
                float z=side*.494f;
                ReliefBox(panels,new Vector3(0,0,side*.484f),new Vector3(.80f,.85f,.008f));
                for(int sign=-1;sign<=1;sign+=2)
                {
                    ReliefBox(engraving,new Vector3(sign*.418f,0,z),new Vector3(.024f,.852f,.012f));
                    ReliefBox(engraving,new Vector3(0,sign*.438f,z),new Vector3(.86f,.024f,.012f));
                    for(int y=-1;y<=1;y+=2)ReliefBox(engraving,new Vector3(sign*.365f,y*.376f,z),new Vector3(.046f,.028f,.012f),45);
                }
                for(int i=1;i<arch.Length;i++)ReliefBeam(engraving,arch[i-1],arch[i],z,.019f);
                for(int i=1;i<bell.Length;i++)ReliefBeam(engraving,bell[i-1],bell[i],z,.023f);
                ReliefBeam(engraving,new Vector2(0,.29f),new Vector2(0,.205f),z,.016f);
                ReliefBeam(engraving,new Vector2(0,-.14f),new Vector2(0,-.205f),z,.014f);
                ReliefBox(engraving,new Vector3(0,-.213f,z),new Vector3(.055f,.036f,.012f),45);
                ReliefBeam(engraving,new Vector2(-.21f,-.285f),new Vector2(.21f,-.285f),z,.012f);
            }
            MergeRelief(head,"Inset_Iron_FrontAndBack",panels,iron);
            MergeRelief(head,"Gothic_Bell_Engraving_FrontAndBack",engraving,reliefBrass);
        }
        void ReliefBox(List<CombineInstance> pieces,Vector3 position,Vector3 size,float degrees=0)
        {pieces.Add(new CombineInstance{mesh=bevel,transform=Matrix4x4.TRS(position,Quaternion.Euler(0,0,degrees),size)});}
        void ReliefBeam(List<CombineInstance> pieces,Vector2 a,Vector2 b,float z,float width)
        {
            Vector2 delta=b-a,mid=(a+b)*.5f;
            ReliefBox(pieces,new Vector3(mid.x,mid.y,z),new Vector3(width,delta.magnitude,.012f),Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg-90);
        }
        void MergeRelief(Transform parent,string name,List<CombineInstance> pieces,Material material)
        {
            var mesh=new Mesh{name="CY_"+name};mesh.CombineMeshes(pieces.ToArray(),true,true,false);mesh.RecalculateBounds();reliefMeshes.Add(mesh);
            var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));g.layer=2;g.transform.SetParent(parent,false);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=g.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;all.Add(renderer);metal.Add(renderer);
        }
        LineRenderer Stroke(string name,float width,int count)
        {
            var g=new GameObject(name,typeof(LineRenderer));g.transform.SetParent(transform,false);g.layer=2;var l=g.GetComponent<LineRenderer>();l.sharedMaterial=ink;
            l.useWorldSpace=true;l.positionCount=count;l.startWidth=l.endWidth=width;l.startColor=l.endColor=Color.white;l.numCapVertices=3;l.shadowCastingMode=ShadowCastingMode.Off;l.receiveShadows=false;all.Add(l);lights.Add(l);return l;
        }
        void Tint(Renderer renderer,Color color){block.Clear();block.SetColor("_BaseColor",color);renderer.SetPropertyBlock(block);}
        static Color Alpha(Color c,float a){c.a=a;return c;}
        static void Pose(Transform t,LaserGalleryTimeline.Box box){t.position=new Vector3(box.x,box.y,box.z);t.localScale=new Vector3(box.hx*2,box.hy*2,box.hz*2);}
        public void Hit(double now,int station){hitAt=now;hitStation=station;}
        public void Reply(double now,int station){replyAt[station]=now;}
        public void Park(float extension=1)
        {
            if(!built)return;foreach(var r in metal)if(r)r.enabled=true;foreach(var c in solids)if(c)c.enabled=true;foreach(var l in lights)if(l)l.enabled=false;
            for(int i=0;i<stations.Length;i++)for(int side=0;side<2;side++){Pose(stations[i].heads[side],LaserGalleryTimeline.HeadBox(i,extension,side));Pose(stations[i].shafts[side],LaserGalleryTimeline.ShaftBox(i,extension,side));}
            hitAt=-100;hitStation=-1;for(int i=0;i<replyAt.Length;i++)replyAt[i]=-100;
            foreach(var station in stations)if(station!=null&&station.ringArt)station.ringArt.Hide();
        }
        public void Hide(){foreach(var station in stations)if(station!=null&&station.ringArt)station.ringArt.Hide();foreach(var r in all)if(r)r.enabled=false;foreach(var c in solids)if(c)c.enabled=false;hitAt=-100;hitStation=-1;}
        public void Render(LaserGalleryTimeline.Frame[] score,double song,float phase,int cueStation=0,int approachDirection=1)
        {
            foreach(var r in metal)r.enabled=true;foreach(var c in solids)c.enabled=true;
            float pulse=Mathf.Exp(-phase*8);
            for(int i=0;i<stations.Length;i++)
            {
                var s=stations[i];var state=score[i];bool active=state.ready;float extension=state.Extension,q=state.BeatPosition;
                float answer=Mathf.Clamp01(1-(float)(song-replyAt[i])/.36f);bool open=active&&extension<.02f,focused=active&&i==cueStation;
                float z=LaserGalleryTimeline.StationZ(i);
                for(int side=0;side<2;side++)
                {
                    float sign=side==0?1:-1;var head=LaserGalleryTimeline.HeadBox(i,extension,side);var shaft=LaserGalleryTimeline.ShaftBox(i,extension,side);
                    Pose(s.heads[side],head);Pose(s.shafts[side],shaft);
                    float front=head.x+sign*(head.hx-.008f),strength=!active?.08f:open?.28f+pulse*.28f:state.Sweeping?.90f:.26f+pulse*.15f;
                    var face=s.faces[side];face.enabled=true;face.SetPositions(new[]{new Vector3(front,head.y-.48f,z-.27f),new Vector3(front,head.y+.34f,z-.27f),new Vector3(front,head.y+.51f,z),new Vector3(front,head.y+.34f,z+.27f),new Vector3(front,head.y-.48f,z+.27f),new Vector3(front,head.y-.48f,z-.27f),new Vector3(front,head.y+.34f,z-.27f)});Tint(face,Alpha(Gold,strength));
                    var coil=s.coils[side];coil.enabled=active;for(int j=0;j<41;j++){float t=j/40f,a=t*Mathf.PI*12;float x=Mathf.Lerp(-sign*1.78f,head.x-sign*.30f,t);coil.SetPosition(j,new Vector3(x,head.y+Mathf.Cos(a)*.14f,z+Mathf.Sin(a)*.14f));}Tint(coil,Alpha(Gold,strength*.45f));
                }
                // The floor marker states the actual envelope. The observation arrow is a measured 1.10m away.
                s.warning.enabled=active;float hz=LaserGalleryTimeline.HeadHalfZ;
                s.warning.SetPositions(new[]{new Vector3(-1.2f,.386f,z-hz),new Vector3(1.2f,.386f,z-hz),new Vector3(1.2f,.386f,z+hz),new Vector3(-1.2f,.386f,z+hz),new Vector3(-1.2f,.386f,z-hz)});Tint(s.warning,Alpha(open?Gold:Blue,open?.28f+pulse*.24f:.10f+pulse*.10f));
                float cueZ=z-approachDirection*LaserGalleryTimeline.ObserveDistance,size=.34f+answer*.16f;
                s.safe.enabled=focused;s.safe.SetPositions(new[]{new Vector3(-size,.389f,cueZ-approachDirection*.13f),new Vector3(0,.389f,cueZ+approachDirection*.13f),new Vector3(size,.389f,cueZ-approachDirection*.13f)});Tint(s.safe,Alpha(open?Gold:Blue,.42f+pulse*.24f));
                for(int j=0;j<4;j++){var pip=s.pips[j];pip.enabled=active;float x=-.36f+j*.24f;pip.SetPosition(0,new Vector3(x,2.99f,z-.04f));pip.SetPosition(1,new Vector3(x,2.99f,z+.04f));Tint(pip,Alpha(Gold,j==state.step?.75f+pulse*.20f:j<state.step?.25f:.08f));}
                Vector3 centre=CueCenter(i);centre.z-=approachDirection*.05f;
                // One cue phrase: approach -> exact overlap at q=0 -> gold starburst -> disappear.
                bool approach=focused&&q>=2.75f;float burst=focused&&open&&q>=0&&q<.42f?1-q/.42f:0;
                s.ringTarget.enabled=approach;s.ringApproach.enabled=approach;
                float radius=.34f,outer=Mathf.Lerp(.94f,radius,Mathf.Clamp01((q-2.75f)/1.25f));
                // On the first frame after the boundary keep both radii exactly overlapped before the burst fades.
                if(burst>.82f){s.ringTarget.enabled=s.ringApproach.enabled=true;outer=radius;}
                for(int j=0;j<65;j++)
                {float a=j/64f*Mathf.PI*2;Vector3 direction=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);s.ringTarget.SetPosition(j,centre+direction*radius);s.ringApproach.SetPosition(j,centre+direction*outer);}
                Tint(s.ringTarget,Alpha(burst>0?Gold:Blue,burst>0?burst:.55f));Tint(s.ringApproach,Alpha(Gold,burst>0?burst:.78f));
                for(int j=0;j<8;j++)
                {
                    var spark=s.sparks[j];spark.enabled=burst>0;float a=j*Mathf.PI*.25f;Vector3 dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    float travel=1-burst,inner=.10f+travel*.55f,outerSpark=inner+.17f*burst;
                    spark.SetPosition(0,centre+dir*inner);spark.SetPosition(1,centre+dir*outerSpark);Tint(spark,Alpha(Gold,burst*burst));
                }
                if(s.ringArt&&s.ringArt.Ready)
                {
                    // Reuse the score's exact centre, radii, overlap and burst window; only replace the ink.
                    s.ringArt.Show(centre,radius,outer,s.ringTarget.enabled,burst);
                    s.ringTarget.enabled=s.ringApproach.enabled=false;
                    foreach(var spark in s.sparks)spark.enabled=false;
                }
                float flash=i==hitStation?Mathf.Clamp01(1-(float)(song-hitAt)/.20f):0;s.impact.enabled=flash>0||answer>0;
                for(int j=0;j<9;j++){float a=j*Mathf.PI*.25f,r=j%2==0?.45f:.09f;s.impact.SetPosition(j,answer>flash?new Vector3(Mathf.Sin(a)*r,.405f,z+.82f+Mathf.Cos(a)*r):new Vector3(Mathf.Sin(a)*r,LaserGalleryTimeline.HeadY+Mathf.Cos(a)*r,z-approachDirection*(hz+.02f)));}Tint(s.impact,Alpha(Gold,Mathf.Max(flash,answer)));
            }
        }
        static Mesh BeveledBox(Vector3 bevel)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();var uv=new List<Vector2>();
            System.Action<Vector3[]> face=points=>{Vector3 centre=Vector3.zero;foreach(var v in points)centre+=v;var normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]);if(Vector3.Dot(normal,centre)<0)System.Array.Reverse(points);int start=vertices.Count;normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;foreach(var v in points){vertices.Add(v);uv.Add(Mathf.Abs(normal.y)>.7f?new Vector2(v.x+.5f,v.z+.5f):Mathf.Abs(normal.x)>.7f?new Vector2(v.z+.5f,v.y+.5f):new Vector2(v.x+.5f,v.y+.5f));}for(int i=1;i<points.Length-1;i++){triangles.Add(start);triangles.Add(start+i);triangles.Add(start+i+1);}};
            for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2){int a=(axis+1)%3,b=(axis+2)%3;var p=new Vector3[4];int[] sa={-1,1,1,-1},sb={-1,-1,1,1};for(int i=0;i<4;i++){p[i][axis]=sign*.5f;p[i][a]=sa[i]*(.5f-bevel[a]);p[i][b]=sb[i]*(.5f-bevel[b]);}face(p);}
            for(int a=0;a<3;a++)for(int b=a+1;b<3;b++)for(int sa=-1;sa<=1;sa+=2)for(int sb=-1;sb<=1;sb+=2){int c=3-a-b;var p=new Vector3[4];for(int i=0;i<4;i++){bool onA=i<2;p[i][a]=sa*(onA?.5f:.5f-bevel[a]);p[i][b]=sb*(onA?.5f-bevel[b]:.5f);p[i][c]=(i==0||i==3?-1:1)*(.5f-bevel[c]);}face(p);}
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){Vector3 sign=new Vector3(x,y,z);var p=new Vector3[3];for(int a=0;a<3;a++)for(int d=0;d<3;d++)p[a][d]=sign[d]*(d==a?.5f:.5f-bevel[d]);face(p);}
            var m=new Mesh{name="CY_ClockHammer_ChamferedMetal"};m.SetVertices(vertices);m.SetUVs(0,uv);m.SetTriangles(triangles,0);m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();return m;
        }
        void OnDisable(){Hide();}
        void OnDestroy(){foreach(var m in owned)if(m)Destroy(m);foreach(var mesh in reliefMeshes)if(mesh)Destroy(mesh);if(headCore)Destroy(headCore);if(soft)Destroy(soft);if(bevel)Destroy(bevel);}
    }
}
