using System;
using UnityEngine;
using MidnightMusicRoom.Core;
namespace MidnightMusicRoom
{
    /// <summary>Opposing column clappers with a measured walk-through window. One shared DSP score; no input-timing damage test.</summary>
    public sealed class ClockyardLaserGallery : MonoBehaviour
    {
        public const float FloorY=.36f;
        public static readonly Bounds EnterBounds=new Bounds(new Vector3(0,.96f,30),new Vector3(3.6f,1.8f,19.2f));
        public static readonly Bounds HoldBounds=new Bounds(new Vector3(0,.96f,30.1f),new Vector3(3.8f,1.8f,20.2f));
        readonly LaserGalleryTimeline timeline=new LaserGalleryTimeline();
        readonly LaserGalleryTimeline.Frame[] frames=new LaserGalleryTimeline.Frame[LaserGalleryTimeline.StationCount];
        readonly float[] physicalExtension={1,1,1};
        readonly bool[] returnBlocked=new bool[3],resyncHold=new bool[3];
        readonly int[] haltCycle={-1,-1,-1},lastCueBeat={-1,-1,-1},lastReplyCycle={-1,-1,-1},pendingReplyBeat={-1,-1,-1};
        FreeRhythmCombatController game;CharacterController body;GameObject visual;ClockyardLaserGalleryVfx fx;
        ObstacleDspCues cueAudio;Vector3 previousPosition;double previousSong=-1;
        int nearestStation,approachDirection=1;
        public bool InZone {get;private set;}
        public bool Armed=>timeline.StartBeat>=0;
        public int StartBeat=>timeline.StartBeat;
        public int CurrentStep=>frames[nearestStation].step;
        public int CurrentCycle=>frames[nearestStation].cycle;
        public int SafeLane=>1;
        public bool Completed {get;private set;}
        public float SweepZ=>LaserGalleryTimeline.StationZ(nearestStation);
        public float SampledPhase {get;private set;}
        public double SampledSongTime {get;private set;}
        public int ResyncCount {get;private set;}
        public int DamageCount {get;private set;}
        public int ReplyCount {get;private set;}
        public int LastDamagedCycle=>timeline.LastDamagedCycle;
        public float SafeLaneCenter=>0;
        public int ActiveStation=>nearestStation;
        public int ApproachDirection=>approachDirection;
        public float StrokeExtension=>physicalExtension[nearestStation];
        public bool StrokeStopped=>CurrentCycle>=0&&haltCycle[nearestStation]==CurrentCycle;
        public bool StrokeSuppressed=>false;
        public float PhysicalExtension(int station)=>physicalExtension[station];
        public bool ReturnBlocked(int station)=>returnBlocked[station];
        public LaserGalleryTimeline.Frame StationFrame(int station)=>frames[station];
        public Vector3 LastContactPoint {get;private set;}
        public void Initialize(FreeRhythmCombatController owner)
        {
            game=owner;body=game.PlayerRoot.GetComponent<CharacterController>();
            visual=new GameObject("C_Classical_BellHammer_Gallery");visual.transform.SetParent(transform,false);
            visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            fx=visual.AddComponent<ClockyardLaserGalleryVfx>();fx.Build();
            cueAudio=visual.AddComponent<ObstacleDspCues>();cueAudio.Bind(game);
            game.GameplayEvent+=OnEvent;ResetState();
        }
        void OnEvent(string name)
        {
            if(name=="Restart"){ResetState();game.ResetLaserGalleryRecovery();}

        }
        void ResetScore(bool close)
        {
            timeline.Reset();previousSong=-1;nearestStation=0;approachDirection=1;
            for(int i=0;i<3;i++)
            {
                frames[i]=timeline.Sample(-1,0,i);haltCycle[i]=lastCueBeat[i]=lastReplyCycle[i]=pendingReplyBeat[i]=-1;
                resyncHold[i]=returnBlocked[i]=false;if(close)physicalExtension[i]=1;
            }
            cueAudio?.Clear();
        }
        public void ResetState()
        {
            ResetScore(true);SampledPhase=0;InZone=false;Completed=false;LastContactPoint=Vector3.zero;
            DamageCount=ReplyCount=ResyncCount=0;game?.CameraRig?.SetLaserCorridorView(false);fx?.Park();
        }
        public void Tick()
        {
            if(!game||game.Clock==null||!game.PlayerRoot||game.Paused)return;
            // Death must not snap a retracted metal head through the fallen player.
            if(game.Rules.Dead){InZone=false;cueAudio?.Clear();game.CameraRig.SetLaserCorridorView(false);return;}
            if(InZone&&game.PlayerPosition.z>HoldBounds.max.z)Completed=true;
            bool available=!Completed&&game.HasStarted&&game.GuidedLessonStage>=4&&!game.Rules.Won&&
                !game.TutorialCameraActive&&!game.TutorialTransitionActive&&!game.CameraRig.ScriptedCameraPriority&&
                game.Section==FreeRhythmCombatController.ClockyardSection.LampCloister&&!game.Encounter.Triggered;
            Vector3 p=game.PlayerPosition;
            bool nowInside=available&&(InZone?HoldBounds:EnterBounds).Contains(p)&&Mathf.Abs(p.y-FloorY)<.6f;
            game.CameraRig.SetLaserCorridorView(nowInside);
            if(!nowInside)
            {
                if(InZone||Armed)ResetScore(!Completed);InZone=false;
                // A completed passage remains a real open route for backtracking; no dormant closed colliders.
                if(Completed){for(int i=0;i<3;i++)physicalExtension[i]=0;fx.Park(0);}else fx.Park();
                return;
            }
            InZone=true;var clock=game.Clock;double song=clock.AudioElapsed;SampledSongTime=song;
            bool unlocked=game.FirstDoorCheckpointUnlocked&&game.RunDefeatedCount>=game.TutorialEnemyCount&&game.OnboardingAbilitiesUnlocked;
            Vector3 viewForward=Vector3.ProjectOnPlane(game.ActiveCamera.transform.forward,Vector3.up).normalized;
            if(!Armed&&unlocked&&game.CameraRig.LaserViewReady&&Vector3.Dot(viewForward,Vector3.forward)>.65f&&clock.CurrentBeat>=0)
                timeline.BeginAfterCamera(clock.CurrentBeat);
            int beat=clock.CurrentBeat;
            if(Armed&&previousSong>=0&&(song<previousSong-1e-6||song-previousSong>.25))
            {
                timeline.BeginAfterCamera(beat);previousSong=-1;ResyncCount++;
                for(int i=0;i<3;i++){lastCueBeat[i]=haltCycle[i]=lastReplyCycle[i]=pendingReplyBeat[i]=-1;resyncHold[i]=true;}
                cueAudio.Clear(); // Keep actual geometry until a freshly audible opening/closing phrase.
            }
            float phase=beat<0?0:Mathf.Clamp01((float)((song-clock.Track.BeatTime(beat))/Math.Max(.001,clock.Track.Interval(beat))));
            SampledPhase=phase;nearestStation=0;float distance=float.PositiveInfinity;
            if(previousSong>=0&&Mathf.Abs(p.z-previousPosition.z)>.002f)approachDirection=p.z>=previousPosition.z?1:-1;
            // The one gate the player is approaching owns sound and the two-circle cue.
            // Passed gates never compete with it, and there is no three-bell chorus.
            bool foundAhead=false;
            for(int i=0;i<3;i++)
            {
                float forward=(LaserGalleryTimeline.StationZ(i)-p.z)*approachDirection;
                if(forward<-.70f)continue;
                if(!foundAhead||Mathf.Abs(forward)<distance){foundAhead=true;distance=Mathf.Abs(forward);nearestStation=i;}
            }
            if(!foundAhead)nearestStation=approachDirection>0?2:0;
            float radius=body?body.radius*Mathf.Max(Mathf.Abs(body.transform.lossyScale.x),Mathf.Abs(body.transform.lossyScale.z)):.22f;
            float half=body?Mathf.Max(0,body.height*Mathf.Abs(body.transform.lossyScale.y)*.5f-radius):.45f;
            Vector3 offset=body?body.transform.TransformVector(body.center):Vector3.up*.67f;
            float skin=body?body.skinWidth:.025f;
            for(int i=0;i<3;i++)
            {
                var frame=timeline.Sample(beat,phase,i);
                // Read ahead in song time; audio starts at the exact DSP beat rather than after the render frame observes it.
                for(int cueBeat=Math.Max(0,beat);i==nearestStation&&cueBeat<=beat+2;cueBeat++)
                {
                    double at=clock.Track.BeatTime(cueBeat);if(at-song<.012||at-song>.24)continue;
                    var cue=timeline.Sample(cueBeat,0,i);if(!cue.ready||cue.step==1)continue;
                    float pitch=i==0?1:i==1?1.122462f:1.33484f;
                    cueAudio.Queue((long)cueBeat*16+i,at,new Vector3(0,2.25f,frame.SweepZ),cue.step==0?.21f:.12f,pitch*(cue.step==0?1f:cue.step==3?.85f:.75f));
                }
                float before=physicalExtension[i],desired=frame.Extension;
                if(resyncHold[i])
                {
                    if(!frame.ready||frame.BeatPosition<LaserGalleryTimeline.PreOpenAt)desired=before;
                    else {desired=Mathf.Min(before,desired);if(frame.BeatPosition>=LaserGalleryTimeline.PreOpenEnd)resyncHold[i]=false;}
                }
                bool returning=desired<before;
                if(returning&&previousSong>=0)
                {
                    float returnSeconds=Mathf.Max(.06f,(float)clock.Track.Interval(Mathf.Max(0,beat))*LaserGalleryTimeline.RetractEnd);
                    desired=Mathf.Max(desired,before-Mathf.Clamp((float)(song-previousSong),0,.10f)/returnSeconds);
                }
                if(frame.ready&&haltCycle[i]==frame.cycle&&desired>before)desired=before;
                // Sweep the actual two visible heads and shafts, including a body walking into a closed gate.
                // Full-body crossing is evaluated geometrically; no on-beat damage immunity or auto-walk.
                if(Armed&&frame.ready&&previousSong>=0&&song>previousSong&&!returning&&unlocked&&
                    timeline.CanDamage(i,frame.cycle)&&haltCycle[i]!=frame.cycle)
                {
                    Vector3 p0=previousPosition+offset,p1=p+offset;
                    if(SweepGate(i,before,desired,p0,p1,radius+skin+.002f,half,out float t,out int side,out bool headHit))
                    {
                        desired=Mathf.Lerp(before,desired,t);haltCycle[i]=frame.cycle;
                        var box=headHit?LaserGalleryTimeline.HeadBox(i,desired,side):LaserGalleryTimeline.ShaftBox(i,desired,side);
                        Vector3 at=Vector3.Lerp(p0,p1,t);
                        var point=new Vector3(Mathf.Clamp(at.x,box.x-box.hx,box.x+box.hx),Mathf.Clamp(at.y,box.y-box.hy,box.y+box.hy),Mathf.Clamp(at.z,box.z-box.hz,box.z+box.hz));
                        LastContactPoint=point;
                        Vector3 direction=Mathf.Abs(at.z-box.z)>=box.hz-.012f?Vector3.forward*(at.z<box.z?-1:1):Vector3.right*(side==0?1:-1);
                        if(game.ReceiveLaserGalleryHit(point,direction)){timeline.MarkDamage(i,frame.cycle);DamageCount++;fx.Hit(song,i);}
                    }
                }
                // Both clappers stop at a real body during closing OR retracting; discard blocked travel.
                Vector3 centre=game.PlayerPosition+offset;returnBlocked[i]=false;float safeFraction=1;
                for(int side=0;side<2;side++)
                {
                    var from=LaserGalleryTimeline.HeadBox(i,before,side);var to=LaserGalleryTimeline.HeadBox(i,desired,side);
                    bool movingToward=(to.x-from.x)*(centre.x-from.x)>0;
                    if(movingToward&&LaserGalleryTimeline.SweptCapsuleBox(centre.x,centre.y,centre.z,centre.x,centre.y,centre.z,radius+skin,half,from,to,out float fraction))
                        safeFraction=Mathf.Min(safeFraction,Mathf.Max(0,fraction-.001f));
                }
                if(safeFraction<1)
                {float stopped=Mathf.Lerp(before,desired,safeFraction);returnBlocked[i]=desired<before&&Mathf.Abs(stopped-desired)>.0001f;desired=stopped;}
                physicalExtension[i]=Mathf.Clamp01(desired);frame.physicalPose=true;frame.physicalExtension=physicalExtension[i];frames[i]=frame;
                // Only a forward crossing while the physical ram is clear earns a musical answer.
                // Wait for the full capsule to clear the thicker paired head envelope, not merely the centre line.
                float clearZ=LaserGalleryTimeline.ClearZ(i,radius,skin);
                if(previousSong>=0&&frame.ready&&physicalExtension[i]<.01f&&previousPosition.z<clearZ&&game.PlayerPosition.z>=clearZ&&lastReplyCycle[i]!=frame.cycle)
                {
                    lastReplyCycle[i]=frame.cycle;pendingReplyBeat[i]=beat+1;
                    cueAudio.Queue((long)(beat+1)*16+8+i,clock.Track.BeatTime(beat+1),new Vector3(0,.55f,LaserGalleryTimeline.StationZ(i)),.25f,i==0?1:i==1?1.122462f:1.33484f);
                }
                if(pendingReplyBeat[i]>=0&&beat>=pendingReplyBeat[i])
                {
                    double replyAt=clock.Track.BeatTime(pendingReplyBeat[i]);pendingReplyBeat[i]=-1;ReplyCount++;fx.Reply(replyAt,i);
                }
            }
            fx.Render(frames,song,phase,nearestStation,approachDirection);Physics.SyncTransforms();previousPosition=game.PlayerPosition;previousSong=song;
        }
        static bool SweepGate(int station,float before,float after,Vector3 a,Vector3 b,float radius,float half,out float fraction,out int sideHit,out bool headHit)
        {
            fraction=1;sideHit=0;headHit=true;bool found=false;
            for(int side=0;side<2;side++)for(int part=0;part<2;part++)
            {
                var from=part==0?LaserGalleryTimeline.HeadBox(station,before,side):LaserGalleryTimeline.ShaftBox(station,before,side);
                var to=part==0?LaserGalleryTimeline.HeadBox(station,after,side):LaserGalleryTimeline.ShaftBox(station,after,side);
                if(LaserGalleryTimeline.SweptCapsuleBox(a.x,a.y,a.z,b.x,b.y,b.z,radius,half,from,to,out float t)&&(!found||t<fraction))
                {found=true;fraction=t;sideHit=side;headHit=part==0;}
            }
            return found;
        }
        void OnDisable(){if(game)game.CameraRig.SetLaserCorridorView(false);cueAudio?.Clear();fx?.Hide();}
        void OnDestroy(){if(game)game.GameplayEvent-=OnEvent;if(visual)Destroy(visual);}
    }
}
