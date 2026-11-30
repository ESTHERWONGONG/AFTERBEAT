using System;
using System.Collections.Generic;
using UnityEngine;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>Only E owns these real gap/platform colliders. C, F, checkpoints and combat actors remain with their existing owners.</summary>
    public sealed class ClockyardBeatStairRoute : MonoBehaviour
    {
        public const float Upper=.36f, Pulse=.18f, ArcHeight=.85f;
        public static readonly Vector3 ArenaEntry=new Vector3(27.6f,Upper,47.4f);
        public static readonly Bounds ArenaBounds=new Bounds(new Vector3(31.2f,Upper,50.4f),new Vector3(9.1f,4,9.1f));
        public static readonly Bounds ArenaTrigger=new Bounds(new Vector3(28.5f,Upper,47.4f),new Vector3(2.4f,3,3.2f));
        public static Vector3 GuardPoint(bool lead)=>lead?new Vector3(30.6f,Upper,51.6f):new Vector3(33,Upper,48.6f);
        static readonly float[] X={8.4f,10.8f,13.2f,15.6f,18,20.4f,22.8f,25.2f,27.6f};
        static readonly float[] H={0,0,.15f,.30f,.30f,.30f,.15f,0,0};
        readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly Transform[] platforms=new Transform[8];
        readonly Rect[] supports=new Rect[9];
        FreeRhythmCombatController game;ObstacleDspCues cueAudio;bool cueWasActive;
        [SerializeField,Range(1,8)] int jumpBeatStride=4;
        [SerializeField,Range(0,7)] int jumpBeatPhase=0;
        public int JumpBeatStride=>Math.Max(1,jumpBeatStride);
        public int JumpBeatPhase=>((jumpBeatPhase%JumpBeatStride)+JumpBeatStride)%JumpBeatStride;
        public BeatStairTiming.Cue TimingCue=>BeatStairTiming.ReadCue(game.Clock.AudioElapsed,Position(game.Clock.AudioElapsed),game.musicTrack.BeatTime,game.musicTrack.timingWindowSeconds,JumpBeatStride,JumpBeatPhase);
        public bool CueVisible=>game&&game.Clock!=null&&game.HasStarted&&!game.Paused&&!game.Rules.Dead&&!game.Rules.Won&&(InLane(game.PlayerPosition)||EntryApron(game.PlayerPosition))&&(JumpActive?game.Clock.AudioElapsed<=cueHitAt+game.musicTrack.timingWindowSeconds:FindSupport(game.PlayerPosition)>=0);
        public int CuePlatformIndex
        {
            get{int standing=FindSupport(game.PlayerPosition);return JumpActive?target:standing==8?7:Mathf.Clamp(standing+revealDirection,0,8);}
        }
        // Slab centres, not a floating screen marker. Arena index8 retains its real entry landing pad.
        public Vector3 CuePlatformCenter(int index,double song)
        {
            index=Mathf.Clamp(index,0,8);
            Vector2 center=index==8?new Vector2(X[8],47.4f):supports[index].center;
            return new Vector3(center.x,Surface(index,song)+.035f,center.y);
        }
        public Vector3 CueWorldPosition=>CuePlatformCenter(CuePlatformIndex,game.Clock.AudioElapsed);
        double launch,landing,cueHitAt,graceUntil=-1e10;
        Vector3 from,to;
        float lastU;
        int support=-1,target,lastRest;
        bool pending,jumping,buffered;
        double bufferedAt;
        Vector3 bufferedIntent;
        int revealedAnchor=-1,revealedNext=-1,revealDirection=1;
        double nextRevealBeat=double.PositiveInfinity;
        public bool JumpActive=>pending||jumping;
        public Vector3 JumpDirection {get{var d=to-from;d.y=0;return d.sqrMagnitude>.0001f?d.normalized:Vector3.right;}}
        public int CurrentSupport=>support;
        public int AcceptedJumps {get;private set;}
        public int RejectedInputs {get;private set;}
        public int BufferedInputs {get;private set;}
        public int Landings {get;private set;}
        public int LocalRecoveries {get;private set;}
        public bool LastSweepBlocked {get;private set;}
        public bool ArenaGrace=>game&&game.Clock!=null&&game.Section==FreeRhythmCombatController.ClockyardSection.LampCloister&&game.Clock.AudioElapsed<graceUntil;
        public float JumpProgress=>!jumping?0:Mathf.Clamp01((float)((game.Clock.AudioElapsed-launch)/(landing-launch)));
        public static bool ReplacedCell(Cell c)=>c.X>=9&&c.X<=33&&c.Z>=23&&c.Z<=32;
        static bool Moving(int i)=>i>0&&i<8&&i!=4;
        public static bool InLane(Vector3 p)=>p.x>=6.30f&&p.x<26.4f&&p.z>=44.20f&&p.z<=50.60f;
        static bool EntryApron(Vector3 p)=>p.x>=26.4f&&p.x<27.9f&&p.z>=45.6f&&p.z<=49.2f;
        public bool WantsJump(Vector3 p,Vector3 intent)=>JumpActive||InLane(p)||(EntryApron(p)&&intent.x<-.25f);
        public bool OwnsGround(Vector3 p)=>InLane(p)||JumpActive;
        public static float CameraFloor(Vector3 p)=>Upper; // Deliberately excludes bounce and airborne root height.

        public void Initialize(FreeRhythmCombatController owner)
        {
            game=owner;cueAudio=gameObject.AddComponent<ObstacleDspCues>();cueAudio.Bind(game);
            var floor=transform.Find("01_StaticArchitecture/StoneFloor").GetComponent<Renderer>();
            Material stone=floor.sharedMaterial,wall=stone;
            foreach(var renderer in GetComponentsInChildren<Renderer>())
                if(renderer.sharedMaterial&&renderer.sharedMaterial.name.StartsWith("CY_BlueAshlar",StringComparison.Ordinal))
                {wall=renderer.sharedMaterial;break;}
            var root=new GameObject("E_BeatStair_RealCollision").transform;root.SetParent(transform,false);
            for(int i=0;i<8;i++)
            {
                float length=i==4?2.4f:1.8f,width=i==4?4.8f:3.6f;
                supports[i]=new Rect(X[i]-length*.5f,47.4f-width*.5f,length,width);
                if(i==0)supports[i]=new Rect(6.0f,45.6f,3.0f,3.6f); // Overlaps the old D floor only at the safe entry seam.
                platforms[i]=Slab(root,i==0?"S_Fixed":i==4?"REST_Fixed":"Moving_"+i,supports[i],Surface(i,0),stone);
            }
            supports[8]=new Rect(26.4f,45.6f,9.6f,9.6f);
            Slab(root,"E_SquareArena_9_6m",supports[8],Upper,stone);
            Slab(root,"R2_FixedNeck",new Rect(36,51.6f,.6f,3.6f),Upper,stone);
            // None of these walls crosses the SW entry or NE exit; F's existing rail continues after x=36.6.
            Wall(root,"E_North",new Vector3(16.2f,Upper+1.1f,50.4f),new Vector3(20.4f,2.2f,.18f),wall);
            Wall(root,"E_South",new Vector3(16.2f,Upper+1.1f,44.4f),new Vector3(20.4f,2.2f,.18f),wall);
            Wall(root,"Arena_North",new Vector3(31.2f,Upper+.55f,55.2f),new Vector3(9.6f,1.1f,.18f),wall);
            Wall(root,"Arena_South",new Vector3(31.2f,Upper+.55f,45.6f),new Vector3(9.6f,1.1f,.18f),wall);
            Wall(root,"Arena_WestNorth",new Vector3(26.4f,Upper+.55f,52.2f),new Vector3(.18f,1.1f,6),wall);
            Wall(root,"Arena_EastSouth",new Vector3(36,Upper+.55f,48.6f),new Vector3(.18f,1.1f,6),wall);
            foreach(float z in new[]{51.6f,55.2f})Wall(root,"R2_NeckRail",new Vector3(36.3f,Upper+.55f,z),new Vector3(.6f,1.1f,.18f),wall);
            ResetRoute();UpdateSurfaces(0);
            ClockyardRouteAtmosphere.Attach(gameObject,game);
        }
        Transform Slab(Transform parent,string name,Rect bounds,float top,Material material)
        {
            Rect visible=bounds;
            // D's original floor ends at x=6.6. The safe support overlaps it by .6m,
            // but drawing both coplanar tops makes that bridge seam flicker on camera movement.
            if(name=="S_Fixed")visible.xMin=6.6f;
            var slab=Wall(parent,name,new Vector3(visible.center.x,top-.18f,visible.center.y),new Vector3(visible.width,.36f,visible.height),material);
            if(name=="S_Fixed")
            {
                var collider=slab.GetComponent<BoxCollider>();
                collider.center=new Vector3((bounds.center.x-visible.center.x)/visible.width,0,0);
                collider.size=new Vector3(bounds.width/visible.width,1,1);
            }
            return slab;
        }
        Transform Wall(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,true);
            go.transform.position=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;
            var filter=go.GetComponent<MeshFilter>();var mesh=Instantiate(filter.sharedMesh);mesh.name="E_WorldScaleUV_"+name;
            var vertices=mesh.vertices;var normals=mesh.normals;var uv=new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                var v=Vector3.Scale(vertices[i],size);var n=normals[i];
                uv[i]=Mathf.Abs(n.y)>.5f?new Vector2(v.x,v.z)/2.4f:Mathf.Abs(n.x)>.5f?new Vector2(v.z,v.y)/2.4f:new Vector2(v.x,v.y)/2.4f;
            }
            mesh.uv=uv;mesh.RecalculateTangents();filter.sharedMesh=mesh;ownedMeshes.Add(mesh);return go.transform;
        }
        void OnDestroy(){if(cueAudio)Destroy(cueAudio);foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);ownedMeshes.Clear();}
        double Position(double time)=>BeatStairTiming.BeatPosition(time,game.musicTrack.bpm,game.musicTrack.firstBeatOffsetSeconds,game.musicTrack.beatTimesSeconds);
        public float Surface(int index,double time)=>(float)BeatStairTiming.Surface(Upper+H[index],(Position(time)-JumpBeatPhase)/JumpBeatStride,Moving(index)?Pulse:0);
        public void UpdateSurfaces(double time)
        {
            for(int i=1;i<8;i++)if(Moving(i)&&platforms[i])
            {var p=platforms[i].position;p.y=Surface(i,time)-.18f;platforms[i].position=p;}
            UpdateRevealedSteps(time);QueueStairBeats(time);
            Physics.SyncTransforms();
        }
        void QueueStairBeats(double song)
        {
            bool active=game&&game.HasStarted&&!game.Rules.Dead&&!game.Rules.Won&&(InLane(game.PlayerPosition)||EntryApron(game.PlayerPosition));
            if(!active){if(cueWasActive)cueAudio.Clear();cueWasActive=false;return;}
            cueWasActive=true;if(game.Paused)return;
            int beat=Math.Max(0,(int)Math.Floor(Position(song)));
            for(int b=beat;b<=beat+2;b++)
            {
                double at=game.musicTrack.BeatTime(b);if(at-song<.012||at-song>.24)continue;
                bool accent=(b-JumpBeatPhase)%JumpBeatStride==0;
                cueAudio.Queue(b,at,CueWorldPosition,accent?.20f:.075f,accent?1f:.75f);
            }
        }
        void SetRevealedPlatforms(int current,int next)
        {
            bool changed=false;
            for(int i=1;i<8;i++)
            {
                if(!platforms[i])continue;
                bool shown=i==current||i==next;
                if(!Moving(i))
                {
                    // The midpoint REST slab must not be a permanently visible preview.
                    // Keep its original safe collider: only its rendering follows current/next reveal.
                    var restRenderer=platforms[i].GetComponent<Renderer>();
                    if(restRenderer)restRenderer.enabled=shown;
                    continue;
                }
                if(platforms[i].gameObject.activeSelf==shown)continue;
                // The same object owns both the visible slab and its real BoxCollider.
                platforms[i].gameObject.SetActive(shown);changed=true;
            }
            if(changed)Physics.SyncTransforms();
        }
        void UpdateRevealedSteps(double time,bool landedOnThisBeat=false)
        {
            if(!game||!game.HasStarted||!game.PlayerRoot)
            {SetRevealedPlatforms(-1,-1);return;}
            if(JumpActive)
            {
                // Keep the take-off slab under the body; the destination exists by launch.
                int visibleTarget=time+1e-6>=launch||revealedNext==target?target:-1;
                SetRevealedPlatforms(support,visibleTarget);return;
            }
            if(!InLane(game.PlayerPosition)&&!EntryApron(game.PlayerPosition))
            {
                revealedAnchor=revealedNext=-1;nextRevealBeat=double.PositiveInfinity;
                SetRevealedPlatforms(-1,-1);return;
            }
            int standing=FindSupport(game.PlayerPosition);
            if(standing<0)
            {
                revealedAnchor=revealedNext=-1;nextRevealBeat=double.PositiveInfinity;
                SetRevealedPlatforms(-1,-1);return;
            }
            double beat=Position(time);
            if(standing!=revealedAnchor)
            {
                revealedAnchor=standing;revealedNext=-1;
                // Each new step appears on its next configured downbeat; landing itself is not a new launch beat.
                nextRevealBeat=BeatStairTiming.NextAccent(beat,JumpBeatStride,JumpBeatPhase);
            }
            if(beat+1e-6>=nextRevealBeat)
            {
                int next=standing+revealDirection;
                revealedNext=next>=0&&next<supports.Length?next:-1;
            }
            SetRevealedPlatforms(standing,revealedNext);
        }
        void AimStepReveal(Vector3 intent,double time)
        {
            int direction=intent.x<-.25f?-1:intent.x>.25f?1:revealDirection;
            if(direction==revealDirection)return;
            revealDirection=direction;revealedNext=-1;nextRevealBeat=BeatStairTiming.NextAccent(Position(time),JumpBeatStride,JumpBeatPhase);
            UpdateRevealedSteps(time);
        }
        public void ResetRoute()
        {
            support=-1;lastRest=0;pending=jumping=buffered=false;graceUntil=-1e10;cueWasActive=false;cueAudio?.Clear();
            AcceptedJumps=RejectedInputs=BufferedInputs=Landings=LocalRecoveries=0;LastSweepBlocked=false;
            revealedAnchor=revealedNext=-1;revealDirection=1;nextRevealBeat=double.PositiveInfinity;
            SetRevealedPlatforms(-1,-1);
        }
        int FindSupport(Vector3 p)
        {
            for(int i=0;i<supports.Length;i++)if(supports[i].Contains(new Vector2(p.x,p.z)))return i;
            return -1;
        }
        public bool RequestJump(CharacterController body,Vector3 intent,double time)
        {
            if(JumpActive)
            {
                // A valid early/landing-frame press belongs to the beat at the current landing.
                // Keep one intent until the landing is resolved; never silently discard it.
                if(Math.Abs(time-landing)<=game.musicTrack.timingWindowSeconds+1e-6&&BeatStairTiming.ScheduleAccent(time,Position(time),game.musicTrack.BeatTime,game.musicTrack.timingWindowSeconds,JumpBeatStride,JumpBeatPhase,out _,out _))
                {buffered=true;bufferedAt=time;bufferedIntent=intent;BufferedInputs++;return true;}
                RejectedInputs++;return false;
            }
            support=FindSupport(body.transform.position);
            if(support<0){RejectedInputs++;return false;}
            int next=support+(intent.x<-.25f?-1:1);
            if(next<0||next>=supports.Length){RejectedInputs++;return false;}
            if(!BeatStairTiming.ScheduleAccent(time,Position(time),game.musicTrack.BeatTime,game.musicTrack.timingWindowSeconds,JumpBeatStride,JumpBeatPhase,out launch,out landing))
            {RejectedInputs++;return false;}
            cueHitAt=BeatStairTiming.ReadCue(time,Position(time),game.musicTrack.BeatTime,game.musicTrack.timingWindowSeconds,JumpBeatStride,JumpBeatPhase).at;
            from=body.transform.position;to=new Vector3(X[next],Surface(next,landing)+body.skinWidth,47.4f);
            target=next;pending=true;lastU=0;LastSweepBlocked=false;AcceptedJumps++;
            revealDirection=target>support?1:-1;revealedAnchor=support;
            // Buffered input retains its original timing; visibility uses the current DSP time.
            if(game.Clock.AudioElapsed+1e-6>=launch)revealedNext=target;
            UpdateRevealedSteps(game.Clock.AudioElapsed);return true;
        }
        public bool Move(CharacterController body,Vector3 intent,float dt,double time,float speed)
        {
            if(JumpActive)
            {
                if(pending)
                {
                    if(time<launch){Carry(body,time);return true;}
                    Carry(body,time);pending=false;jumping=true;from=body.transform.position;
                }
                float u=Mathf.Clamp01((float)((time-launch)/(landing-launch)));
                float endY=u>=1?Surface(target,time)+body.skinWidth:to.y;
                int count=Math.Max(1,Mathf.CeilToInt((u-lastU)/.025f));
                for(int i=1;i<=count;i++)
                {
                    float v=Mathf.Lerp(lastU,u,(float)i/count);
                    var p=Vector3.Lerp(from,to,v);p.y=(float)BeatStairTiming.Arc(from.y,endY,v,ArcHeight);
                    var hit=body.Move(p-body.transform.position);
                    if((hit&(CollisionFlags.Above|CollisionFlags.Sides))!=0)LastSweepBlocked=true;
                }
                lastU=u;
                if(u>=1)
                {
                    jumping=false;
                    if(LastSweepBlocked||Vector2.Distance(new Vector2(body.transform.position.x,body.transform.position.z),new Vector2(to.x,to.z))>.18f)
                    {Recover(body);return true;}
                    support=target;Landings++;
                    if(support==4)lastRest=4;
                    if(support==8)graceUntil=time+4*game.musicTrack.Interval(game.Clock.CurrentBeat);
                    UpdateRevealedSteps(time,true);
                    if(buffered)
                    {
                        double pressed=bufferedAt;Vector3 direction=bufferedIntent;buffered=false;
                        // Pause freezes song time. A stale frame cannot turn an old press into a teleport.
                        if(time-pressed<=2*game.musicTrack.timingWindowSeconds+1e-6&&RequestJump(body,direction,pressed))
                            return Move(body,Vector3.zero,dt,time,speed);
                    }
                }
                return true;
            }
            var at=body.transform.position;
            if(!InLane(at))return false;
            AimStepReveal(intent,time);
            support=FindSupport(at);
            if(support<0||at.y<Upper-1||at.y>Surface(Math.Max(0,support),time)+1.8f){Recover(body);return true;}
            if(support==0||support==4)lastRest=support;
            var bounds=supports[support];float inset=body.radius+body.skinWidth+.025f;
            var desired=at+intent*speed*Mathf.Min(dt,.05f);
            desired.x=Mathf.Clamp(desired.x,bounds.xMin+inset,bounds.xMax-inset);
            desired.z=Mathf.Clamp(desired.z,bounds.yMin+inset,bounds.yMax-inset);
            desired.y=Surface(support,time)+body.skinWidth;
            body.Move(desired-at);return true;
        }
        void Carry(CharacterController body,double time)
        {if(support>=0)body.Move(Vector3.up*(Surface(support,time)+body.skinWidth-body.transform.position.y));}
        public void Recover(CharacterController body)
        {
            pending=jumping=buffered=false;support=lastRest;LocalRecoveries++;
            bool enabled=body.enabled;body.enabled=false;
            body.transform.position=new Vector3(X[support],Surface(support,game.Clock.AudioElapsed)+body.skinWidth,47.4f);
            body.enabled=enabled;Physics.SyncTransforms();
            revealedAnchor=revealedNext=-1;nextRevealBeat=double.PositiveInfinity;
            UpdateRevealedSteps(game.Clock.AudioElapsed);
        }
    }
}
