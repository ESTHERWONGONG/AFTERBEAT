using System;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>One graph owns the native52 body, music-synchronized native movement and retargeted full-body punches.</summary>
    [DisallowMultipleComponent]
    public sealed partial class RodinFullBodyMotionDriver : MonoBehaviour
    {
        public AnimationClip idleClip, walkingClip, joggingClip, boxingClip, guardIdleClip, hurtAdditiveClip;
        public AnimationClip leftPunchClip, rightPunchClip;
        public AnimationClip heavyKickClip;
        public AnimationClip receivingUppercutClip;
        // Native Jog029 owns the entire running pose; keep its contralateral arm/leg timing.
        public bool naturalJoggingArms=true;
        [Min(1)] public float joggingArmCycles=3;
        [Range(-.5f,.5f)] public float joggingArmPhaseOffset=.035f;
        public float JoggingArmsPhase {get;private set;}
        public float JoggingArmOverrideWeight=>0;
        public string JoggingArmSource=>joggingClip!=null?joggingClip.name:"None";
        AnimationLayerMixerPlayable joggingArmLayer;
        AnimationClipPlayable joggingLowArms;
        AvatarMask locomotionArmsMask;
        float joggingArmLayerWeight=1;
        void ConnectJoggingLowArms()
        {
            joggingArmLayer=AnimationLayerMixerPlayable.Create(graph,2);
            graph.Connect(motions[2],0,joggingArmLayer,0);joggingArmLayer.SetInputWeight(0,1);
            joggingLowArms=AnimationClipPlayable.Create(graph,walkingClip);joggingLowArms.SetSpeed(0);
            joggingLowArms.SetApplyFootIK(false);joggingLowArms.SetApplyPlayableIK(false);
            graph.Connect(joggingLowArms,0,joggingArmLayer,1);
            locomotionArmsMask=MakeMask("OfficialWalkingArmsForJog",t=>IsInArm(t,"LeftShoulder")||IsInArm(t,"RightShoulder"));
            joggingArmLayer.SetLayerMaskFromAvatarMask(1,locomotionArmsMask);
            graph.Connect(joggingArmLayer,0,mixer,2);
        }
        void UpdateJoggingLowArms()
        {
            if(!joggingArmLayer.IsValid())return;
            // The legacy Walking input stays connected for serialization compatibility,
            // but it no longer overrides the native Jog shoulders/arms/hands.
            JoggingArmsPhase=Mathf.Repeat(BeatJoggingSourceTime/Mathf.Max(.001f,joggingClip.length),1);
            joggingArmLayerWeight=naturalJoggingArms?1-Mathf.Max(BoxingWeight,ParryGuardWeight):0;
            joggingArmLayer.SetInputWeight(1,0);
        }

        // Optional native V3 modules. Empty references preserve the existing seven-clip behavior.
        public AnimationClip dodgeDetailClip, parryGuardClip, deathDetailClip, victoryDetailClip;
        public AnimationCurve dodgeDetailFloorCurve=new AnimationCurve(),deathDetailFloorCurve=new AnimationCurve();
        [Min(.02f)] public float dodgeDetailBlendOutSeconds=.10f;
        public int[] detailFloorProbeVertices=new int[0];
        public int DetailFloorProbeCount=>floorProbes!=null?floorProbes.Length:0;
        public float DetailFloorLift {get;private set;}
        SkinnedMeshRenderer probeSkin;Mesh probeMesh;FloorProbe[] floorProbes;Matrix4x4[] probeMatrices,probeBindposes;Transform[] probeBones;
        sealed class FloorProbe{public Vector3 vertex;public int[] bones;public float[] weights;}
        void UpdateDetailFloorLift()
        {
            float curves=weights[7]*(dodgeDetailFloorCurve!=null?dodgeDetailFloorCurve.Evaluate(DodgeDetailSourceTime):0)+weights[8]*(deathDetailFloorCurve!=null?deathDetailFloorCurve.Evaluate(DeathDetailSourceTime):0);
            if(weights[7]<.0001f&&weights[8]<.0001f){DetailFloorLift=0;return;}
            if(probeSkin==null)probeSkin=GetComponentInChildren<SkinnedMeshRenderer>();
            if(probeSkin==null||probeSkin.sharedMesh==null){DetailFloorLift=curves;return;}
            if(probeMesh!=probeSkin.sharedMesh||floorProbes==null)
            {
                probeMesh=probeSkin.sharedMesh;probeBindposes=probeMesh.bindposes;probeBones=probeSkin.bones;var vertices=probeMesh.vertices;var ids=detailFloorProbeVertices.Where(i=>i>=0&&i<vertices.Length).Distinct().OrderBy(i=>i).ToArray();
                floorProbes=new FloorProbe[ids.Length];probeMatrices=new Matrix4x4[probeSkin.bones.Length];
                using(var counts=probeMesh.GetBonesPerVertex())using(var all=probeMesh.GetAllBoneWeights())
                {int offset=0,next=0;for(int v=0;v<vertices.Length;v++){if(next<ids.Length&&ids[next]==v){var p=new FloorProbe{vertex=vertices[v],bones=new int[counts[v]],weights=new float[counts[v]]};for(int j=0;j<counts[v];j++){var x=all[offset+j];p.bones[j]=x.boneIndex;p.weights[j]=x.weight;}floorProbes[next++]=p;}offset+=counts[v];}}
            }
            var toActor=transform.worldToLocalMatrix;var bind=probeBindposes;
            for(int b=0;b<probeMatrices.Length;b++)probeMatrices[b]=toActor*probeBones[b].localToWorldMatrix*bind[b];
            float min=float.PositiveInfinity;
            foreach(var p in floorProbes){Vector3 v=Vector3.zero;for(int j=0;j<p.bones.Length;j++)v+=probeMatrices[p.bones[j]].MultiplyPoint3x4(p.vertex)*p.weights[j];min=Mathf.Min(min,v.y);}
            // Actor-space cancels the previous frame's visual lift; this never accumulates a correction.
            float sampled=min<0?-min+.002f:0;DetailFloorLift=Mathf.Max(curves,sampled);
        }
        [Min(.1f)] public float dodgeDetailSpeed=1, parryGuardSpeed=1, deathDetailSpeed=1, victoryDetailSpeed=1;
        public bool HasNativeDodgeDetail=>dodgeDetailClip!=null;
        public bool HasNativeDeathDetail=>deathDetailClip!=null;
        public float DodgeDetailSourceTime {get;private set;}
        public float ParryGuardSourceTime {get;private set;}
        public float DeathDetailSourceTime {get;private set;}
        public float VictoryDetailSourceTime {get;private set;}
        public float ParryGuardWeight {get;private set;}
        FreeRhythmCombatController presentationOwner;
        double detailClock, dodgeDetailAt=-100, parryGuardAt=-100, deathDetailAt=-100, victoryDetailAt=-100;
        bool deathDetailRequested, victoryDetailRequested;
        public void BindPresentationEvents(FreeRhythmCombatController owner)
        {
            if(presentationOwner==owner)return;
            if(presentationOwner!=null)presentationOwner.GameplayEvent-=PresentationEvent;
            presentationOwner=owner;
            if(presentationOwner!=null)presentationOwner.GameplayEvent+=PresentationEvent;
        }
        void PresentationEvent(string name)
        {
            if(!isActiveAndEnabled)return;
            HandleBeatHitBodyEvent(name);
            ReadableActionEvent(name);
            switch(name)
            {
                case "Dodge": dodgeDetailAt=detailClock;parryGuardAt=-100;break;
                case "Parry": parryGuardAt=detailClock;break; // Actual successful defense, not an E-key attempt.
                case "Lost": deathDetailRequested=true;dodgeDetailAt=parryGuardAt=-100;break;
                case "Won": victoryDetailRequested=true;dodgeDetailAt=parryGuardAt=-100;break;
                case "Hurt": case "LightStarted": case "HeavyStarted": dodgeDetailAt=parryGuardAt=-100;break;
                case "Restart": ClearDetailPresentation();break;
            }
        }
        void ClearDetailPresentation()
        {
            detailClock=0;dodgeDetailAt=parryGuardAt=deathDetailAt=victoryDetailAt=-100;
            deathDetailRequested=victoryDetailRequested=false;
            DodgeDetailSourceTime=ParryGuardSourceTime=DeathDetailSourceTime=VictoryDetailSourceTime=ParryGuardWeight=DetailFloorLift=0;
        }
        static bool DetailActive(AnimationClip clip,double age,float speed)=>clip!=null&&age>=0&&age<clip.length/Mathf.Max(.1f,speed);
        static float DetailTime(AnimationClip clip,double age,float speed)=>clip==null?0:Mathf.Clamp((float)age*Mathf.Max(.1f,speed),0,clip.length);
        [Min(.25f)] public float receivingUppercutSpeed=1;
        public float ReceivingDuration=>receivingUppercutClip!=null?receivingUppercutClip.length/Mathf.Max(.25f,receivingUppercutSpeed):.48f;
        public float ReceivingWeight=>weights[6];
        public float ReceivingSourceTime {get;private set;}
        bool receivingCancelled; int receivingSequence=-1;
        public bool IsReceivingAt(float age)=>receivingUppercutClip!=null&&!receivingCancelled&&age>=0&&age<ReceivingDuration;
        public void BeginReceiving(int sequence){receivingSequence=sequence;receivingCancelled=false;ReceivingSourceTime=0;}
        public void CancelReceiving(){receivingCancelled=true;}
        public Vector3 heavyKickTimes=new Vector3(0,14f/30f,1.30f);
        public AnimationCurve heavyKickRootX=new AnimationCurve(),heavyKickRootZ=new AnimationCurve();
        public bool HasFlyingKickRootMotion=>PursuitKickActive?HasPursuitKick:heavyKickRootX!=null&&heavyKickRootZ!=null&&heavyKickRootX.length>1&&heavyKickRootZ.length>1;
        public Vector3 ActiveHeavyTimes=>PursuitKickActive?new Vector3(0,(float)PursuitKickTiming.ContactSource,(float)PursuitKickTiming.NativeDuration):heavyKickTimes;
        [Min(.01f)] public float heavyKickChamberTime=4f/30f, heavyKickPrepareSeconds=.14f, heavyKickStrikeSeconds=.21f, poweredKickStrikeSeconds=.17f;
        const int HeavyKickSlot=5;
        [Min(.02f)] public float transitionSeconds=.14f, punchBlendInSeconds=.08f, punchBlendOutSeconds=.12f;
        [Min(.1f)] public float walkingDistancePerCycle=1.04f, joggingDistancePerCycle=2.86f;
        public float walkRunThreshold=1.7f;
        [Min(1)] public int guardBeatsPerCycle=CrossGuardMotionClock.DefaultBeatsPerCycle;
        public double GuardBeatPosition {get;private set;}
        public Vector3 boxingTimes=new Vector3(0,.4333333f,.9333333f);
        public string State {get;private set;}="GuardIdle";
        public float LocomotionPhase {get;private set;}
        public float BeatWalkingSourceTime {get;private set;}
        public float BeatJoggingSourceTime {get;private set;}
        // Measured from the existing native clips at 120 Hz; each anchor is a real foot plant.
        static readonly float[] WalkPlants={.1166667f,.6166667f};
        static readonly float[] JogPlants={.3666667f,.7f,1.2f,1.5333333f,2.0666667f,2.375f};
        static readonly float[] GuardPlants={0,.5333333f,1.0333333f,1.5666667f};
        [Header("Retargeted light-run foot contacts")]
        public bool useRetargetedLightRun;
        public Vector2 lightRunFootContacts=new Vector2(.025f,.325f);
        readonly float[] lightRunPlants=new float[2];
        public static float NativeBeatSourceTime(double beats,float length,float[] plants,double stepBeats)
        {
            if(length<=0||plants==null||plants.Length==0)return 0;
            double index=beats/stepBeats;long whole=(long)Math.Floor(index);
            int anchor=(int)((whole%plants.Length+plants.Length)%plants.Length);
            float a=plants[anchor],b=anchor+1<plants.Length?plants[anchor+1]:plants[0]+length;
            return Mathf.Repeat(Mathf.Lerp(a,b,(float)(index-Math.Floor(index))),length);
        }
        void TickBeatGait(bool moving,float run,float dt,bool frozen,double beat)
        {
            if(frozen)return;
            // Native source time never rewinds to find a shorter phase arc. The existing
            // animation mixer blends between grounded guard and the current DSP pose.
            if(useRetargetedLightRun)
            {
                // One .6-second cycle has two steps: the beat and its half-beat at 100 BPM.
                // Both speed slots share this light-run pose, avoiding an unrelated walking-arm blend.
                lightRunPlants[0]=lightRunFootContacts.x;lightRunPlants[1]=lightRunFootContacts.y;
                BeatWalkingSourceTime=NativeBeatSourceTime(beat,walkingClip.length,lightRunPlants,.5);
                BeatJoggingSourceTime=NativeBeatSourceTime(beat,joggingClip.length,lightRunPlants,.5);
            }
            else
            {
                BeatWalkingSourceTime=NativeBeatSourceTime(beat,walkingClip.length,WalkPlants,1);
                BeatJoggingSourceTime=NativeBeatSourceTime(beat,joggingClip.length,JogPlants,1.0/3);
            }
            if(moving)LocomotionPhase=run>.5f?BeatJoggingSourceTime/joggingClip.length:BeatWalkingSourceTime/walkingClip.length;
        }
        public float WalkWeight=>weights[1];
        public float RunWeight=>weights[2];
        public float BoxingWeight=>Mathf.Max(armWeights[0],armWeights[1]);
        public float LeftPunchWeight=>armWeights[0];
        public float RightPunchWeight=>armWeights[1];
        public string PunchSide=>activeArm==0?"Left":"Right";
        public int PunchStarts {get;private set;}
        public float GuardIdleWeight=>weights[4];
        public float GuardIdleSourceTime=>guardTime;
        public float BoxingSourceTime {get;private set;}
        public float HeavyKickWeight=>weights[HeavyKickSlot];
        public float HeavyKickSourceTime {get;private set;}
        public int HeavyKickSamples {get;private set;}
        public bool HeavyKickPowered=>heavyPowered;
        public int Samples {get;private set;}
        public int BoxingSamples {get;private set;}
        public int BoneCount {get;private set;}
        public long AttackPlanId {get;private set;}=-1;
        public bool IsReady=>graph.IsValid();
        public Animator Animator=>animator;
        readonly float[] weights={0,0,0,0,1,0,0,0,0,0},armWeights={0,0},armTimes={0,0};
        readonly AnimationClipPlayable[] motions=new AnimationClipPlayable[10],punches=new AnimationClipPlayable[2];
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationLayerMixerPlayable layers;
        AnimationClipPlayable hurt,parryGuard;
        Animator animator;
        AvatarMask leftMask,rightMask,hurtMask,parryGuardMask;
        float idleTime,guardTime,lastBoxTime,heldHurtTime,heldHurtWeight;
        double guardFallbackSeconds;
        long contactHeldId=-1,lastPunchPlan=-1;
        int activeArm,nextArm;
        long heavyPlanId=-1,heavyHeldContactId=-1;
        bool heavyPowered;
        float lastKickTime;

        // Add a small, bounded look delta after the same graph's complete body pose.
        public bool headFollowEnabled=true;
        [Range(0,25)] public float headTurnLimit=20;
        [Range(0,3)] public float lightPunchHeadDegrees=2.2f;
        [Range(0,1.5f)] public float actionHeadCoordination=1;
        [Range(0,1.5f)] public float runningHeadCoordination=1;
        public string HeadActionSide {get;private set;}="None";
        public string HeadCoordinationState {get;private set;}="Idle";
        public Vector3 HeadActionOffset {get;private set;}
        public Vector3 HeadGaitOffset {get;private set;}
        public bool HeadFollowReady=>headFollow.IsValid();
        public float HeadTurnError {get;private set;}
        public Vector3 AppliedHeadFollowDegrees {get;private set;}
        public float HeadFollowAuthority {get;private set;}=1;
        AnimationScriptPlayable headFollow;
        HeadFollowJob headFollowJob;
        NativeArray<float> headFollowOutput;
        public float HeadLookBlend {get;private set;}
        public float DesiredHeadLookYaw=>smoothLookYaw;
        Vector3 headingIntent;
        Quaternion headingRootRotation=Quaternion.identity;
        bool hasHeadingIntent,visualHeadingReady;
        float visualHeadingYaw;
        public float VisualHeadingOffset {get;private set;}
        public float UpdateVisualHeading(Quaternion gameplayRoot,float dt,float contactDelay,bool frozen,bool fastNative)
        {
            float target=gameplayRoot.eulerAngles.y;
            if(!visualHeadingReady){visualHeadingYaw=target;visualHeadingReady=true;}
            float error=Mathf.DeltaAngle(visualHeadingYaw,target);
            if(!frozen)
            {
                float rate=fastNative?35:22;
                if(contactDelay>=0)
                {
                    if(contactDelay<=Mathf.Max(.008f,dt))
                        visualHeadingYaw=target-Mathf.Clamp(error,-10,10);
                    else rate=Mathf.Max(rate,Mathf.Log(Mathf.Max(1,Mathf.Abs(error)/8))/Mathf.Max(.008f,contactDelay));
                }
                visualHeadingYaw=Mathf.LerpAngle(visualHeadingYaw,target,1-Mathf.Exp(-Mathf.Max(0,dt)*rate));
            }
            return VisualHeadingOffset=Mathf.DeltaAngle(target,visualHeadingYaw);
        }
        float smoothLookYaw,headAuthorityBlend=1,lastTurnSide=1;
        Vector3 smoothPunchLook,smoothGaitLook;
        public void SetHeadingIntent(Vector3 desiredForward,Quaternion actualRootRotation)
        {
            desiredForward.y=0;
            hasHeadingIntent=desiredForward.sqrMagnitude>.0001f;
            if(hasHeadingIntent)headingIntent=desiredForward.normalized;
            headingRootRotation=actualRootRotation;
        }
        struct HeadFollowJob:IAnimationJob
        {
            public TransformStreamHandle neck,head;
            public Vector3 up,right,forward,degrees;
            public float turnBlend,turnTargetYaw;
            public NativeArray<float> result;
            public void ProcessRootMotion(AnimationStream stream){}
            public void ProcessAnimation(AnimationStream stream)
            {
                if(!neck.IsValid(stream)||!head.IsValid(stream))return;
                // Read both upstream world poses before changing the parent. The head target
                // is the total delta, so the neck's share is never added a second time.
                Quaternion baseNeck=neck.GetRotation(stream),baseHead=head.GetRotation(stream);
                var gaze=Vector3.ProjectOnPlane(baseHead*Vector3.forward,up);
                float nativeYaw=gaze.sqrMagnitude>.00001f?Vector3.SignedAngle(forward,gaze,up):0;
                var correction=degrees;
                correction.y+=Mathf.DeltaAngle(nativeYaw,turnTargetYaw)*turnBlend;
                var neckDegrees=correction*.35f;neckDegrees.y=Mathf.Clamp(neckDegrees.y,-7,7);
                Quaternion neckDelta=Delta(neckDegrees),headDelta=Delta(correction);
                if(result.IsCreated){result[0]=correction.x;result[1]=correction.y;result[2]=correction.z;result[3]=nativeYaw;}
                neck.SetRotation(stream,neckDelta*baseNeck);
                head.SetRotation(stream,headDelta*baseHead);
            }
            Quaternion Delta(Vector3 a)=>Quaternion.AngleAxis(a.y,up)*Quaternion.AngleAxis(a.x,right)*Quaternion.AngleAxis(a.z,forward);
        }
        void ConnectHeadFollow(AnimationPlayableOutput output)
        {
            var bones=GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(x=>x.bones).Where(x=>x!=null).Distinct().ToArray();
            var neck=bones.FirstOrDefault(x=>x.name=="Neck");var head=bones.FirstOrDefault(x=>x.name=="Head");
            if(neck==null||head==null){output.SetSourcePlayable(layers);return;}
            headFollowOutput=new NativeArray<float>(4,Allocator.Persistent,NativeArrayOptions.ClearMemory);
            headFollowJob=new HeadFollowJob{result=headFollowOutput,neck=animator.BindStreamTransform(neck),head=animator.BindStreamTransform(head),up=Vector3.up,right=Vector3.right,forward=Vector3.forward};
            headFollow=AnimationScriptPlayable.Create(graph,headFollowJob,1);
            graph.Connect(layers,0,headFollow,0);headFollow.SetInputWeight(0,1);output.SetSourcePlayable(headFollow);
        }
        void ResetHeadFollow()
        {
            hasHeadingIntent=visualHeadingReady=false;VisualHeadingOffset=0;smoothLookYaw=HeadLookBlend=0;smoothPunchLook=smoothGaitLook=HeadActionOffset=HeadGaitOffset=Vector3.zero;HeadActionSide="None";HeadCoordinationState="Idle";
            HeadTurnError=0;headAuthorityBlend=HeadFollowAuthority=1;lastTurnSide=1;AppliedHeadFollowDegrees=Vector3.zero;
            if(headFollow.IsValid()){headFollowJob.degrees=Vector3.zero;headFollowJob.turnBlend=0;headFollow.SetJobData(headFollowJob);if(headFollowOutput.IsCreated)for(int i=0;i<4;i++)headFollowOutput[i]=0;}
        }
        void UpdateHeadFollow(float dt,bool frozen,bool punch,bool replyPunch,bool moving,bool nativeOwnsHead,bool newPunchContact)
        {
            if(!headFollow.IsValid())return;
            // A paused controller does not evaluate the graph. Hitstop also retains this
            // layer's last parameters, rather than advancing the secondary movement.
            if(frozen)
            {
                // The first contact pose is sampled once; subsequent hitstop frames hold it.
                if(newPunchContact&&!nativeOwnsHead){ApplyPunchHeadContact(activeArm,false);return;}
                headFollowJob.turnBlend=0;headFollowJob.degrees=nativeOwnsHead?Vector3.zero:AppliedHeadFollowDegrees;if(nativeOwnsHead)HeadFollowAuthority=0;headFollow.SetJobData(headFollowJob);
                return;
            }
            var q=hasHeadingIntent?headingRootRotation:transform.rotation;
            var forward=q*Vector3.forward;var up=q*Vector3.up;
            HeadTurnError=hasHeadingIntent?Vector3.SignedAngle(forward,headingIntent,up):0;
            // At an exactly opposite intent, SignedAngle can alternate sign from float
            // noise. Retain the previous turn side only across that narrow ambiguity.
            if(Mathf.Abs(HeadTurnError)>178)HeadTurnError=Mathf.Abs(HeadTurnError)*lastTurnSide;
            else if(Mathf.Abs(HeadTurnError)>.1f)lastTurnSide=Mathf.Sign(HeadTurnError);
            float desiredYaw=Mathf.Clamp(HeadTurnError,-headTurnLimit,headTurnLimit);
            float blend=dt>0?1-Mathf.Exp(-dt/.055f):0;
            if(HeadLookBlend<.001f&&Mathf.Abs(HeadTurnError)>1)smoothLookYaw=desiredYaw;
            else smoothLookYaw=Mathf.Lerp(smoothLookYaw,desiredYaw,blend);
            float wantLook=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.4f,7,Mathf.Abs(HeadTurnError)));
            float lookBlend=dt>0?1-Mathf.Exp(-dt/(wantLook>HeadLookBlend?.025f:.10f)):0;
            HeadLookBlend=Mathf.Lerp(HeadLookBlend,wantLook,lookBlend);
            float nativeWeight=0;for(int i=5;i<weights.Length;i++)nativeWeight=Mathf.Max(nativeWeight,weights[i]);
            nativeWeight=Mathf.Max(nativeWeight,heldHurtWeight);
            headAuthorityBlend=Mathf.Lerp(headAuthorityBlend,headFollowEnabled&&!nativeOwnsHead?1:0,blend);
            HeadFollowAuthority=headFollowEnabled?Mathf.Min(headAuthorityBlend,1-Mathf.Clamp01(nativeWeight)):0;
            float authority=HeadFollowAuthority;
            // The arm clips exclude Neck/Head. Follow their sampled phase, not a free-running
            // nod timer: a small anticipation, contact tuck, follow-through and return.
            Vector3 desiredPunch=Vector3.zero;
            HeadActionSide="None";
            HeadCoordinationState=nativeOwnsHead?"Native":moving?"Running":"Idle";
            if(punch)
            {
                int actualArm=replyPunch?beatHitArm:activeArm;
                HeadActionSide=actualArm==0?"Left":"Right";
                HeadCoordinationState=replyPunch?"BeatHit":"Light";
                desiredPunch=PunchHeadProfile(BoxingSourceTime,actualArm,replyPunch)*Mathf.Clamp01(armWeights[actualArm]);
            }
            else if(ParryGuardWeight>.001f&&!nativeOwnsHead)
            {
                desiredPunch=new Vector3(1.25f,0,0)*ParryGuardWeight*actionHeadCoordination;
                HeadCoordinationState="Guard";
            }
            float punchBlend=dt>0?1-Mathf.Exp(-dt/.035f):0;
            smoothPunchLook=Vector3.Lerp(smoothPunchLook,desiredPunch,punchBlend);
            // A slight step-coupled secondary rotation. The original run retains the body,
            // neck translation and all foot contacts; stopping eases this small addition away.
            Vector3 desiredGait=Vector3.zero;
            if(moving&&!nativeOwnsHead)
            {
                double stepBeats=useRetargetedLightRun?.5:RunWeight>WalkWeight?1.0/3:1;
                double steps=GuardBeatPosition/stepBeats;
                float stepPhase=(float)(steps-Math.Floor(steps));
                float sidePhase=(float)(steps-Math.Floor(steps/2)*2);
                float weight=Mathf.Clamp01(WalkWeight+RunWeight)*(1-Mathf.Max(BoxingWeight,ParryGuardWeight))*runningHeadCoordination;
                desiredGait=new Vector3(1.15f*Mathf.Sin((stepPhase-.10f)*Mathf.PI*2),0,
                    .55f*Mathf.Sin(sidePhase*Mathf.PI))*weight;
            }
            smoothGaitLook=Vector3.Lerp(smoothGaitLook,desiredGait,dt>0?1-Mathf.Exp(-dt/.055f):0);
            HeadActionOffset=smoothPunchLook*authority;HeadGaitOffset=smoothGaitLook*authority;
            headFollowJob.turnTargetYaw=smoothLookYaw;headFollowJob.turnBlend=HeadLookBlend*authority;
            headFollowJob.up=up;headFollowJob.right=q*Vector3.right;headFollowJob.forward=forward;
            headFollowJob.degrees=HeadActionOffset+HeadGaitOffset;headFollow.SetJobData(headFollowJob);
        }

        Vector3 PunchHeadProfile(float sourceTime,int arm,bool reply)
        {
            float side=arm==0?-1:1;
            Vector3 anticipate=new Vector3(-.8f,-side*.5f,side*.12f);
            Vector3 contact=new Vector3(lightPunchHeadDegrees*1.65f,side*2.5f,side*.9f);
            Vector3 settle=new Vector3(-.25f,-side*.3f,-side*.1f);
            Vector3 pose;
            if(sourceTime<=boxingTimes.y)
            {
                float phase=Mathf.InverseLerp(boxingTimes.x,boxingTimes.y,sourceTime);
                pose=phase<.4f?Vector3.Lerp(Vector3.zero,anticipate,Mathf.SmoothStep(0,1,phase/.4f)):
                    Vector3.Lerp(anticipate,contact,Mathf.SmoothStep(0,1,(phase-.4f)/.6f));
            }
            else
            {
                float phase=Mathf.InverseLerp(boxingTimes.y,boxingTimes.z,sourceTime);
                pose=phase<.75f?Vector3.Lerp(contact,settle,Mathf.SmoothStep(0,1,phase/.75f)):
                    Vector3.Lerp(settle,Vector3.zero,Mathf.SmoothStep(0,1,(phase-.75f)/.25f));
            }
            return pose*actionHeadCoordination*(reply?1.12f:1);
        }
        void ApplyPunchHeadContact(int arm,bool reply)
        {
            if(!headFollow.IsValid()||!headFollowEnabled)return;
            // Preserve the already sampled look direction and native pose authority.
            // This is called inside the contact transaction, without advancing any clock.
            float turn=AppliedHeadFollowDegrees.y-HeadActionOffset.y-HeadGaitOffset.y;
            float nativeWeight=heldHurtWeight;for(int i=5;i<weights.Length;i++)nativeWeight=Mathf.Max(nativeWeight,weights[i]);
            HeadFollowAuthority=Mathf.Min(HeadFollowAuthority,1-Mathf.Clamp01(nativeWeight));
            smoothPunchLook=PunchHeadProfile(boxingTimes.y,arm,reply);
            HeadActionOffset=smoothPunchLook*HeadFollowAuthority;
            HeadActionSide=arm==0?"Left":"Right";HeadCoordinationState=reply?"BeatHit":"Light";
            headFollowJob.turnBlend=0;
            headFollowJob.degrees=HeadActionOffset+HeadGaitOffset+new Vector3(0,turn,0);
            headFollow.SetJobData(headFollowJob);
        }

        void Awake(){Initialize();}
        void OnEnable(){if(Application.isPlaying)Initialize();}
        void OnDisable(){DisposeGraph();}
        void OnDestroy(){BindPresentationEvents(null);DisposeGraph();}
        void DisposeGraph(){ResetRunSkirtCorrection();if(graph.IsValid())graph.Destroy();DisposeRelaxedRunningArms();DisposeReadableActions();if(headFollowOutput.IsCreated)headFollowOutput.Dispose();ReleaseMask(ref leftMask);ReleaseMask(ref rightMask);ReleaseMask(ref hurtMask);ReleaseMask(ref parryGuardMask);ReleaseMask(ref locomotionArmsMask);}
        static void ReleaseMask(ref AvatarMask mask){if(mask==null)return;if(Application.isPlaying)UnityEngine.Object.Destroy(mask);else UnityEngine.Object.DestroyImmediate(mask);mask=null;}
        public void Initialize()
        {
            if(graph.IsValid())return;
            idleClip=idleClip!=null?idleClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/Idle");
            walkingClip=walkingClip!=null?walkingClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/Walking");
            joggingClip=joggingClip!=null?joggingClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/Jogging");
            boxingClip=boxingClip!=null?boxingClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/Boxing");
            guardIdleClip=guardIdleClip!=null?guardIdleClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/GuardIdle");
            hurtAdditiveClip=hurtAdditiveClip!=null?hurtAdditiveClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/HurtAdditive");
            leftPunchClip=leftPunchClip!=null?leftPunchClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/BoxingLeftArm");
            rightPunchClip=rightPunchClip!=null?rightPunchClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/BoxingRightArmMirrored");
            receivingUppercutClip=receivingUppercutClip!=null?receivingUppercutClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/ReceivingUppercut");
            heavyKickClip=heavyKickClip!=null?heavyKickClip:Resources.Load<AnimationClip>("Animation/RodinFullBody/Martelo");
            if(heavyKickClip==null)throw new InvalidOperationException("The Rodin Martelo clip is required.");
            if(new[]{idleClip,walkingClip,joggingClip,boxingClip,guardIdleClip,hurtAdditiveClip,leftPunchClip,rightPunchClip}.Any(c=>c==null))
                throw new InvalidOperationException("Real Hyper3D body clips and the two bind-correct arm clips are required.");
            foreach(var other in GetComponentsInChildren<Animator>(true))other.enabled=false;
            animator=GetComponent<Animator>();if(animator==null)animator=gameObject.AddComponent<Animator>();
            animator.enabled=true;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.runtimeAnimatorController=null;
            foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.updateWhenOffscreen=true;
                if(skin.sharedMesh==null)continue;
                // Native V3 has seven influences on a small vertex subset. Preserve them in every Player quality tier.
                using(var influences=skin.sharedMesh.GetBonesPerVertex())
                    for(int v=0;v<influences.Length;v++)if(influences[v]>4)
                    {skin.quality=SkinQuality.Auto;QualitySettings.skinWeights=SkinWeights.Unlimited;break;}
            }
            BoneCount=GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s=>s.bones).Where(t=>t!=null).Distinct().Count();
            graph=PlayableGraph.Create("Xiami04_Hyper3D_ArmOnlyPunches");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,10);
            var clips=new[]{idleClip,walkingClip,joggingClip,boxingClip,guardIdleClip,heavyKickClip,receivingUppercutClip!=null?receivingUppercutClip:idleClip,dodgeDetailClip!=null?dodgeDetailClip:idleClip,deathDetailClip!=null?deathDetailClip:idleClip,victoryDetailClip!=null?victoryDetailClip:idleClip};
            for(int i=0;i<motions.Length;i++){motions[i]=AnimationClipPlayable.Create(graph,clips[i]);motions[i].SetSpeed(0);motions[i].SetApplyFootIK(false);motions[i].SetApplyPlayableIK(false);if(i==2)ConnectJoggingLowArms();else graph.Connect(motions[i],0,mixer,i);mixer.SetInputWeight(i,weights[i]);}
            ConnectPursuitKick();
            // Slot 3 remains present for existing data compatibility, but its full-body Boxing weight is always zero.
            layers=AnimationLayerMixerPlayable.Create(graph,7);ConnectRelaxedRunningArms();layers.SetInputWeight(0,1);
            leftMask=MakeMask("LeftPunchMask",t=>IsInArm(t,"LeftShoulder"));rightMask=MakeMask("RightPunchMask",t=>IsInArm(t,"RightShoulder"));
            var armClips=new[]{leftPunchClip,rightPunchClip};
            for(int side=0;side<2;side++){punches[side]=AnimationClipPlayable.Create(graph,armClips[side]);punches[side].SetSpeed(0);punches[side].SetApplyFootIK(false);punches[side].SetApplyPlayableIK(false);graph.Connect(punches[side],0,layers,side+1);layers.SetInputWeight(side+1,0);}
            layers.SetLayerMaskFromAvatarMask(1,leftMask);layers.SetLayerMaskFromAvatarMask(2,rightMask);
            hurtMask=MakeMask("HurtSpineOnlyMask",t=>t.name=="Spine2"||t.name=="Neck"||t.name=="Head");
            hurt=AnimationClipPlayable.Create(graph,hurtAdditiveClip);hurt.SetSpeed(0);hurt.SetApplyFootIK(false);graph.Connect(hurt,0,layers,3);layers.SetLayerAdditive(3,true);layers.SetLayerMaskFromAvatarMask(3,hurtMask);layers.SetInputWeight(3,0);
            parryGuardMask=MakeMask("NativeParryBothArms",t=>IsInArm(t,"LeftShoulder")||IsInArm(t,"RightShoulder"));
            parryGuard=AnimationClipPlayable.Create(graph,parryGuardClip!=null?parryGuardClip:guardIdleClip);parryGuard.SetSpeed(0);parryGuard.SetApplyFootIK(false);parryGuard.SetApplyPlayableIK(false);
            graph.Connect(parryGuard,0,layers,4);layers.SetLayerMaskFromAvatarMask(4,parryGuardMask);layers.SetInputWeight(4,0);
            ConnectReadableActions();
            var output=AnimationPlayableOutput.Create(graph,"CharacterMotion",animator);ConnectHeadFollow(output);graph.Play();ResetMotion();
        }
        bool IsInArm(Transform t,string shoulderName){for(var p=t;p!=null&&p!=transform;p=p.parent)if(p.name==shoulderName)return true;return false;}
        AvatarMask MakeMask(string name,Func<Transform,bool> active)
        {
            var mask=new AvatarMask{name=name,hideFlags=HideFlags.DontSave};var transforms=GetComponentsInChildren<Transform>(true);mask.transformCount=transforms.Length;
            for(int i=0;i<(int)AvatarMaskBodyPart.LastBodyPart;i++)mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i,false);
            for(int i=0;i<transforms.Length;i++){var t=transforms[i];string path="";for(var p=t;p!=null&&p!=transform;p=p.parent)path=path.Length==0?p.name:p.name+"/"+path;mask.SetTransformPath(i,path);mask.SetTransformActive(i,active(t));}return mask;
        }
        public void ResetMotion()
        {
            ResetRunSkirtCorrection();if(!graph.IsValid())return;CancelBeatHitBody();ClearDetailPresentation();ResetReadableActions();ResetHeadFollow();ResetRelaxedRunningArms();idleTime=guardTime=LocomotionPhase=lastBoxTime=BoxingSourceTime=heldHurtTime=heldHurtWeight=0;guardFallbackSeconds=GuardBeatPosition=0;contactHeldId=AttackPlanId=lastPunchPlan=-1;activeArm=nextArm=PunchStarts=Samples=BoxingSamples=0;State="GuardIdle";
            receivingSequence=-1;receivingCancelled=false;ReceivingSourceTime=0;BeatWalkingSourceTime=BeatJoggingSourceTime=0;
            heavyPlanId=heavyHeldContactId=-1;heavyPowered=false;HeavyKickSourceTime=lastKickTime=0;HeavyKickSamples=0;ResetHeavyKickPlaybackClock();ClearPursuitKick(true);
            for(int i=0;i<motions.Length;i++){weights[i]=i==4?1:0;mixer.SetInputWeight(i,weights[i]);motions[i].SetTime(0);}for(int i=0;i<2;i++){armWeights[i]=armTimes[i]=0;layers.SetInputWeight(i+1,0);punches[i].SetTime(0);}layers.SetInputWeight(3,0);layers.SetInputWeight(4,0);parryGuard.SetTime(0);UpdateJoggingLowArms();graph.Evaluate(0);
        }
        public void EvaluateMotion(float speed,float movedDistance,bool allowLocomotion,RhythmAttackPlan plan,double songTime,float dt,float hurtAge,bool freezeVisual,bool guardIdle=false,double guardBeatPosition=double.NaN,bool poweredAttack=false,int receivingId=0)
        {
            if(!isActiveAndEnabled)return;Initialize();detailClock+=freezeVisual?0:Math.Min(Math.Max(0,dt),.1f);guardFallbackSeconds+=Math.Max(0,dt);dt=freezeVisual?0:Mathf.Clamp(dt,0,.05f);if(freezeVisual)movedDistance=0;idleTime+=dt;
            if(receivingId!=receivingSequence)BeginReceiving(receivingId);
            bool receiving=IsReceivingAt(hurtAge);
            bool wantsDeath=deathDetailRequested||(presentationOwner!=null&&presentationOwner.Rules!=null&&presentationOwner.Rules.Dead);
            bool wantsVictory=victoryDetailRequested||(presentationOwner!=null&&presentationOwner.Rules!=null&&presentationOwner.Rules.Won);
            bool launched=presentationOwner!=null&&presentationOwner.PlayerLaunchActive;
            // Complete Receiving043 and any real CC launch before starting the native death take.
            bool nativeDeath=deathDetailClip!=null&&wantsDeath&&!receiving&&!launched;
            bool victoryRequested=victoryDetailClip!=null&&wantsVictory&&!wantsDeath&&!receiving&&!launched;
            if(nativeDeath&&deathDetailAt<0)deathDetailAt=detailClock;
            if(victoryRequested&&victoryDetailAt<0)victoryDetailAt=detailClock;
            bool nativeVictory=victoryRequested&&DetailActive(victoryDetailClip,detailClock-victoryDetailAt,victoryDetailSpeed);
            bool nativeDodge=!wantsDeath&&!wantsVictory&&!receiving&&!launched&&DetailActive(dodgeDetailClip,detailClock-dodgeDetailAt,dodgeDetailSpeed);
            bool attack=plan!=null&&!receiving&&!nativeDeath&&!nativeVictory&&!nativeDodge,moving=allowLocomotion&&speed>.05f&&!receiving&&!nativeDeath&&!nativeVictory&&!nativeDodge;
            bool pursuitGround=attack&&plan.Variant==RhythmAttackVariant.PursuitKick&&songTime<plan.PursuitTakeoffSongTime;
            bool pursuitJog=pursuitGround&&plan.PursuitApproachMetres>0&&songTime>=plan.PursuitApproachStartSongTime&&movedDistance>.00001f;
            if(pursuitGround){moving=pursuitJog;speed=pursuitJog?PursuitKickTiming.ApproachSpeed:0;}
            bool kick=attack&&plan.Kind==RhythmAttackKind.Heavy&&!pursuitGround;
            bool punch=attack&&plan.Kind==RhythmAttackKind.Light;
            bool newPunchContact=false;
            bool replyPunch=TickBeatHitBody(plan,songTime,dt,freezeVisual,receiving||launched||nativeDeath||nativeVictory||nativeDodge);
            float run=moving?Mathf.SmoothStep(0,1,Mathf.InverseLerp(walkRunThreshold-.3f,walkRunThreshold+.3f,speed)):0;
            float move=moving?Mathf.InverseLerp(.05f,.35f,speed):0;
            bool guarding=guardIdle&&!moving;float[] target={guarding?0:1-move,move*(1-run),move*run,0,guarding?1:0,0,0,0,0,0};
            if(kick){for(int i=0;i<target.Length;i++)target[i]=0;target[HeavyKickSlot]=1;}
            if(receiving){for(int i=0;i<target.Length;i++)target[i]=0;target[6]=1;}
            if(nativeDodge||nativeDeath||nativeVictory){for(int i=0;i<target.Length;i++)target[i]=0;target[nativeDeath?8:nativeVictory?9:7]=1;}
            if(nativeDodge)
            {
                float remaining=dodgeDetailClip.length/Mathf.Max(.1f,dodgeDetailSpeed)-(float)(detailClock-dodgeDetailAt);
                if(remaining<dodgeDetailBlendOutSeconds){float w=Mathf.SmoothStep(0,1,Mathf.Clamp01(remaining/dodgeDetailBlendOutSeconds));target[7]=w;target[4]=1-w;}
            }
            // A defensive input must show its existing roll pose on the first rendered frame.
            float blendSeconds=nativeDodge?.025f:transitionSeconds;
            float alpha=dt>0?1-Mathf.Exp(-dt/Mathf.Max(.02f,blendSeconds)*3):0;
            for(int i=0;i<motions.Length;i++){weights[i]=Mathf.Lerp(weights[i],target[i],alpha);mixer.SetInputWeight(i,weights[i]);}
            // Blend the end of the kick into guard before a buffered attack starts.
            if(kick&&songTime>=plan.ContactSongTime&&plan.EndSongTime-songTime<.12)
            {
                float flightWeight=Mathf.SmoothStep(0,1,Mathf.Clamp01((float)((plan.EndSongTime-songTime)/.12)));
                for(int i=0;i<weights.Length;i++){weights[i]=i==HeavyKickSlot?flightWeight:i==4?1-flightWeight:0;mixer.SetInputWeight(i,weights[i]);}
            }
            if(!freezeVisual)GuardBeatPosition=CrossGuardMotionClock.ResolveBeats(guardBeatPosition,guardFallbackSeconds);
            TickBeatGait(moving,run,dt,freezeVisual,GuardBeatPosition);
            motions[0].SetTime(Mathf.Repeat(idleTime,idleClip.length));motions[1].SetTime(BeatWalkingSourceTime);motions[2].SetTime(BeatJoggingSourceTime);
            if(!freezeVisual)guardTime=NativeBeatSourceTime(GuardBeatPosition*4/Math.Max(1,guardBeatsPerCycle),guardIdleClip.length,GuardPlants,1);motions[4].SetTime(guardTime);
            State=moving?(run>.5f?"Jogging":"Walking"):guarding?"GuardIdle":"Idle";
            if(punch)
            {
                if(lastPunchPlan!=plan.Id){activeArm=nextArm;nextArm=1-nextArm;lastPunchPlan=plan.Id;contactHeldId=-1;PunchStarts++;}
                BoxingSourceTime = PunchSourceTime(plan, songTime);
                if(freezeVisual&&plan.ContactOccurred){if(contactHeldId!=plan.Id){lastBoxTime=boxingTimes.y;contactHeldId=plan.Id;newPunchContact=true;}BoxingSourceTime=lastBoxTime;}else lastBoxTime=BoxingSourceTime;
                armTimes[activeArm]=BoxingSourceTime;AttackPlanId=plan.Id;BoxingSamples++;State=activeArm==0?"BoxingLeft":"BoxingRight";
            }
            else AttackPlanId=-1;
            if(kick)
            {
                if(heavyPlanId!=plan.Id){heavyPlanId=plan.Id;heavyPowered=poweredAttack;heavyHeldContactId=-1;lastKickTime=ActiveHeavyTimes.x;}
                if(freezeVisual)
                {
                    if(plan.ContactOccurred&&heavyHeldContactId!=plan.Id)
                    {
                        lastKickTime=ActiveHeavyTimes.y;heavyHeldContactId=plan.Id;
                        for(int i=0;i<weights.Length;i++){weights[i]=i==HeavyKickSlot?1:0;mixer.SetInputWeight(i,weights[i]);}
                    }
                    HeavyKickSourceTime=ResolveHeavyKickVisualTime(plan,songTime,heavyPowered,true,lastKickTime);
                }
                else {HeavyKickSourceTime=ResolveHeavyKickVisualTime(plan,songTime,heavyPowered,false,lastKickTime);lastKickTime=HeavyKickSourceTime;}
                AttackPlanId=plan.Id;HeavyKickSamples++;State=heavyPowered?"PoweredHeavyKick":"HeavyKick";
            }
            if(replyPunch){armTimes[beatHitArm]=BeatHitBodySourceTime;BoxingSourceTime=BeatHitBodySourceTime;BoxingSamples++;State=beatHitBodyContact?"BeatHitFollowThrough":"BeatHitPrepare";}
            motions[HeavyKickSlot].SetTime(HeavyKickSourceTime);if(pursuitKickPlayable.IsValid())pursuitKickPlayable.SetTime(HeavyKickSourceTime);
            if(receiving)ReceivingSourceTime=Mathf.Min(receivingUppercutClip.length,Mathf.Max(0,hurtAge)*receivingUppercutSpeed);
            else if(!receivingCancelled&&receivingUppercutClip!=null&&hurtAge>=ReceivingDuration)ReceivingSourceTime=receivingUppercutClip.length;
            motions[6].SetTime(ReceivingSourceTime);
            DodgeDetailSourceTime=dodgeDetailAt<0?0:DetailTime(dodgeDetailClip,detailClock-dodgeDetailAt,dodgeDetailSpeed);
            DeathDetailSourceTime=deathDetailAt<0?0:DetailTime(deathDetailClip,detailClock-deathDetailAt,deathDetailSpeed);
            VictoryDetailSourceTime=victoryDetailAt<0?0:DetailTime(victoryDetailClip,detailClock-victoryDetailAt,victoryDetailSpeed);
            motions[7].SetTime(DodgeDetailSourceTime);motions[8].SetTime(DeathDetailSourceTime);motions[9].SetTime(VictoryDetailSourceTime);
            // Death holds its terminal pose. Victory completes once, then blends back to the current-phase Cross.
            bool guardAccent=!attack&&!replyPunch&&!receiving&&!launched&&!nativeDodge&&!wantsDeath&&!wantsVictory&&DetailActive(parryGuardClip,detailClock-parryGuardAt,parryGuardSpeed);
            float parryDesired=guardAccent?1:0;
            if(dt>0)ParryGuardWeight=Mathf.Lerp(ParryGuardWeight,parryDesired,1-Mathf.Exp(-dt*3/.10f));
            ParryGuardSourceTime=parryGuardAt<0?0:DetailTime(parryGuardClip,detailClock-parryGuardAt,parryGuardSpeed);
            if(attack||receiving||launched||nativeDodge||wantsDeath||wantsVictory)ParryGuardWeight=0;
            parryGuard.SetTime(ParryGuardSourceTime);layers.SetInputWeight(4,ParryGuardWeight);
            for (int side=0; side<punches.Length; side++)
            {
                float desired = punch && side == activeArm || replyPunch && side == beatHitArm ? 1 : 0;
                float duration = desired > armWeights[side] ? punchBlendInSeconds : kick ? .055f : punchBlendOutSeconds;
                float blend = 1 - Mathf.Exp(-dt * 3 / Mathf.Max(.02f, duration));
                armWeights[side] = Mathf.Lerp(armWeights[side], desired, blend);
                if (freezeVisual && attack && plan.ContactOccurred)
                    armWeights[side] = punch && side == activeArm ? 1 : 0;
                if (freezeVisual && replyPunch) armWeights[side] = side == beatHitArm ? 1 : 0;
                if (receiving) armWeights[side] = 0;
                punches[side].SetTime(armTimes[side]);
                layers.SetInputWeight(side+1, armWeights[side]);
            }
            if(!freezeVisual){heldHurtTime=Mathf.Clamp(hurtAge,0,hurtAdditiveClip.length);heldHurtWeight=receivingUppercutClip==null&&hurtAge>=0&&hurtAge<.48f?1:0;}hurt.SetTime(heldHurtTime);layers.SetInputWeight(3,heldHurtWeight);if(hurtAge>=0&&hurtAge<.48f)State="Hurt";if(receiving)State="ReceivingUppercut";
            if(nativeDeath)State="Death";else if(nativeVictory)State="Victory";else if(nativeDodge)State="NativeDodge";else if(guardAccent)State="ParryGuard";
            UpdateJoggingLowArms();
            UpdateRelaxedRunningArms(freezeVisual,kick||receiving||launched||nativeDodge||nativeDeath||nativeVictory||guardAccent||heldHurtWeight>.001f);
            UpdateReadableActions(punch,replyPunch,moving,kick||receiving||launched||nativeDodge||nativeDeath||nativeVictory||heldHurtWeight>.001f,dt,freezeVisual);
            UpdateHeadFollow(dt,freezeVisual,punch||replyPunch,replyPunch,moving,kick||receiving||launched||nativeDodge||nativeDeath||nativeVictory,newPunchContact);
            graph.Evaluate(0);if(headFollowOutput.IsCreated)AppliedHeadFollowDegrees=new Vector3(headFollowOutput[0],headFollowOutput[1],headFollowOutput[2]);UpdateDetailFloorLift();UpdateRunSkirtCorrection();Samples++;
        }

        float PunchSourceTime(RhythmAttackPlan plan, double songTime)
        {
            if (songTime >= plan.ContactSongTime)
                return RodinActionPoseLayer.MapTime(plan, songTime, boxingTimes.x, boxingTimes.y, boxingTimes.z);

            // O is a direct punch, not a held charge. Enter the existing clip's forward
            // extension immediately instead of stretching its draw-back across the beat.
            // The sequencer still owns the single musical contact and its judgment.
            float progress = Mathf.Clamp01((float)((songTime - plan.StartSongTime) /
                Math.Max(.000001, plan.ContactSongTime - plan.StartSongTime)));
            if (UsesReadablePunches) return ReadablePunchExtension(progress);
            return Mathf.Lerp(boxingTimes.x, boxingTimes.y, progress);
        }

        public Vector3 HeavyKickPlanarPosition(float sourceTime)=>PursuitKickActive?PursuitPlanarPosition(sourceTime):HasFlyingKickRootMotion?new Vector3(heavyKickRootX.Evaluate(sourceTime),0,heavyKickRootZ.Evaluate(sourceTime)):Vector3.zero;

        public void CompleteHeavyKickPose(long planId)
        {
            if(heavyPlanId!=planId)return;
            HeavyKickSourceTime=lastKickTime=ActiveHeavyTimes.z;
            if(graph.IsValid()){motions[HeavyKickSlot].SetTime(HeavyKickSourceTime);if(pursuitKickPlayable.IsValid())pursuitKickPlayable.SetTime(HeavyKickSourceTime);for(int i=0;i<weights.Length;i++){weights[i]=i==4?1:0;mixer.SetInputWeight(i,weights[i]);}}
        }

        long heavyRecoveryClockPlan=-1;
        double heavyRecoveryReleaseSong=-1,heavyRecoveryLastSong=-1;
        bool heavyRecoveryHeld;
        void ResetHeavyKickPlaybackClock()
        {
            heavyRecoveryClockPlan=-1;heavyRecoveryReleaseSong=heavyRecoveryLastSong=-1;heavyRecoveryHeld=false;
        }
        public float ResolveHeavyKickVisualTime(RhythmAttackPlan plan,double songTime,bool powered,bool freezeVisual,float heldTime)
        {
            // Both CC travel and the body call this at the same DSP time. Recording a
            // first release is idempotent: either call order returns the exact same source.
            if(heavyRecoveryClockPlan!=plan.Id||songTime<heavyRecoveryLastSong-.000001)
            {ResetHeavyKickPlaybackClock();heavyRecoveryClockPlan=plan.Id;}
            heavyRecoveryLastSong=songTime;
            if(freezeVisual)
            {
                if(!plan.ContactOccurred)return heldTime;
                if(heavyRecoveryReleaseSong<0){heavyRecoveryHeld=true;return ActiveHeavyTimes.y;}
                return heldTime;
            }
            if(heavyRecoveryHeld&&heavyRecoveryReleaseSong<0)
            {heavyRecoveryReleaseSong=songTime;heavyRecoveryHeld=false;}
            return ResolveHeavyKickSourceTime(plan,songTime,powered);
        }

        public float ResolveHeavyKickSourceTime(RhythmAttackPlan plan,double songTime,bool powered)
        {
            if(plan.Variant==RhythmAttackVariant.PursuitKick)
                return (float)PursuitKickTiming.SourceTime(plan,songTime,heavyRecoveryClockPlan==plan.Id?heavyRecoveryReleaseSong:-1);
            if(songTime>=plan.EndSongTime)return ActiveHeavyTimes.z;
            if(songTime>=plan.ContactSongTime)
            {
                // Hitstop is a real held pose, not time silently skipped by the source.
                // The unchanged contact/end DSP times still own the native full landing.
                double recoveryStart=heavyRecoveryClockPlan==plan.Id&&heavyRecoveryReleaseSong>=0?
                    Math.Max(plan.ContactSongTime,heavyRecoveryReleaseSong):plan.ContactSongTime;
                float recovery=Mathf.Clamp01((float)((songTime-recoveryStart)/Math.Max(.000001,plan.EndSongTime-recoveryStart)));
                return Mathf.Lerp(ActiveHeavyTimes.y,ActiveHeavyTimes.z,recovery);
            }
            double windup=Math.Max(.000001,plan.ContactSongTime-plan.StartSongTime);
            double strike=Math.Min(windup,powered?.34:.38);
            double remaining=plan.ContactSongTime-songTime;
            float groundedReady=Mathf.Min(ActiveHeavyTimes.y,ActiveHeavyTimes.x+2f/30f);
            if(windup<=strike+.000001)
                return Mathf.Lerp(ActiveHeavyTimes.x,ActiveHeavyTimes.y,Mathf.Clamp01((float)(1-remaining/windup)));
            double preparation=windup-strike;
            double prepareSlope=(groundedReady-ActiveHeavyTimes.x)/preparation;
            double strikeSlope=(ActiveHeavyTimes.y-groundedReady)/strike;
            double joinSlope=prepareSlope+strikeSlope>0?2*prepareSlope*strikeSlope/(prepareSlope+strikeSlope):0;
            // A monotone Hermite bridge preserves both real source sections and gives
            // their shared boundary one velocity, instead of a 3–9x speed discontinuity.
            if(remaining>strike)
                return HeavySourceHermite(ActiveHeavyTimes.x,groundedReady,preparation,
                    songTime-plan.StartSongTime,prepareSlope,joinSlope);
            return HeavySourceHermite(groundedReady,ActiveHeavyTimes.y,strike,
                strike-remaining,joinSlope,strikeSlope);
        }
        static float HeavySourceHermite(float start,float end,double duration,double elapsed,double slopeStart,double slopeEnd)
        {
            double u=Math.Max(0,Math.Min(1,elapsed/Math.Max(.000001,duration))),u2=u*u,u3=u2*u;
            double value=(2*u3-3*u2+1)*start+(u3-2*u2+u)*duration*slopeStart+
                (-2*u3+3*u2)*end+(u3-u2)*duration*slopeEnd;
            return Mathf.Clamp((float)value,start,end);
        }
    }
}
