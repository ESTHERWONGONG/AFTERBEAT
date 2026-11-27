using System;
using System.Collections.Generic;
using UnityEngine;
using MidnightMusicRoom.Core;
namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        readonly PursuitComboRecognizer pursuitCombo=new PursuitComboRecognizer();
        readonly Dictionary<FreeEnemy,int> pursuitIdentity=new Dictionary<FreeEnemy,int>();
        int nextPursuitIdentity;
        int PursuitIdentity(FreeEnemy enemy){if(enemy==null)return 0;if(!pursuitIdentity.TryGetValue(enemy,out int id))pursuitIdentity.Add(enemy,id=++nextPursuitIdentity);return id;}
        FreeEnemy pursuitTarget;
        long pursuitPlanId=-1;
        float pursuitApproachConsumed;
        public int PursuitAttemptCount{get;private set;}
        public int PursuitHitCount{get;private set;}
        public float LastPursuitFootGap{get;private set;}=-1;
        public float LastPursuitApproachMetres{get;private set;}
        public long LastPursuitPlanId{get;private set;}=-1;
        public int LastPursuitTargetId{get;private set;}
        public bool PursuitReady=>pursuitCombo.Ready;
        public bool PursuitActive=>ActiveAttack!=null&&ActiveAttack.Variant==RhythmAttackVariant.PursuitKick;
        public Vector3 LastPursuitHeel{get;private set;}
        public Vector3 LastPursuitToe{get;private set;}
        void ResetPursuitCombo()
        {
            pursuitCombo.Reset();pursuitIdentity.Clear();nextPursuitIdentity=0;pursuitTarget=null;pursuitPlanId=-1;pursuitApproachConsumed=0;
            PursuitAttemptCount=PursuitHitCount=LastPursuitTargetId=0;LastPursuitPlanId=-1;
            LastPursuitFootGap=-1;LastPursuitApproachMetres=0;fullBodyMotion?.ClearPursuitKick(true);
        }
        void CancelPursuitCombo()
        {
            pursuitCombo.Cancel();pursuitTarget=null;pursuitPlanId=-1;pursuitApproachConsumed=0;fullBodyMotion?.ClearPursuitKick();
        }
        void TryBeginPursuit(RhythmAttackPlan plan)
        {
            if(referenceGroundCombat)return;
            pursuitTarget=null;pursuitPlanId=-1;pursuitApproachConsumed=0;
            int startBeat=Clock.NearestBeat(out double error);if(error<0)startBeat--;
            bool claim=pursuitCombo.Begin(plan.Id,plan.Kind,startBeat,out int wanted);
            if(!claim)return;
            if(lessonAttackIds.Contains(plan.Id)||fullBodyMotion==null||!fullBodyMotion.HasPursuitKick){pursuitCombo.Cancel();return;}
            FreeEnemy target=null;
            foreach(var enemy in enemies)if(enemy.Root!=null&&pursuitIdentity.TryGetValue(enemy,out int identity)&&identity==wanted&&enemy.IsAlive&&enemy.Body!=null&&enemy.Body.enabled&&(encounter==null||encounter.IsCombatActive(enemy))&&HasCombatLineTo(enemy)){target=enemy;break;}
            if(target==null)return;
            Vector3 delta=target.Root.position-PlayerRoot.position;delta.y=0;
            // 1.208596 m is the V3 boot tip INCLUDING native root at source11/30, not
            // a magic range. This estimate only budgets real CC ground travel; the hit
            // below still requires the current native boot capsule to touch this body.
            float radius=target.Body.radius*Mathf.Max(Mathf.Abs(target.Root.lossyScale.x),Mathf.Abs(target.Root.lossyScale.z));
            float approach=Mathf.Clamp(delta.magnitude-(1.208596f+radius-.04f),0,PursuitKickTiming.MaximumApproachMetres);
            if(!Attacks.TryConfigurePursuit(plan.Id,Clock.AudioElapsed,approach))return;
            pursuitTarget=target;pursuitPlanId=plan.Id;LastPursuitPlanId=plan.Id;LastPursuitTargetId=wanted;
            LastPursuitApproachMetres=approach;LastPursuitFootGap=-1;PursuitAttemptCount++;
            GameplayEvent?.Invoke("PursuitKickStarted");
        }
        float ConsumePursuitApproach(RhythmAttackPlan plan,double songTime)
        {
            if(plan==null||plan.Id!=pursuitPlanId||plan.Variant!=RhythmAttackVariant.PursuitKick)return 0;
            float next=PursuitKickTiming.ApproachPosition(plan,songTime);
            float delta=Mathf.Max(0,next-pursuitApproachConsumed);pursuitApproachConsumed=next;return delta;
        }
        void FinishPursuit(RhythmAttackPlan plan)
        {
            if(plan.Id!=pursuitPlanId)return;
            pursuitTarget=null;pursuitPlanId=-1;pursuitApproachConsumed=0;
        }
        void RecordPursuitContact(RhythmAttackPlan plan,FreeEnemy target)
        {
            pursuitCombo.Contact(plan.Id,plan.Kind,plan.SequenceStep,plan.Finisher,plan.ContactBeat,
                target!=null&&target.Root!=null?PursuitIdentity(target):0,target!=null&&target.IsAlive,
                plan.Variant==RhythmAttackVariant.PursuitKick);
        }
        FreeEnemy ResolvePursuitContact(RhythmAttackPlan plan)
        {
            if(plan.Id!=pursuitPlanId||fullBodyMotion==null||pursuitTarget==null)return null;
            // Apply exactly the contact source's requested root delta before testing the
            // real foot. The next movement tick consumes zero for this already-used pose.
            float source=(float)PursuitKickTiming.ContactSource;
            Vector3 offset=fullBodyMotion.HeavyKickPlanarPosition(source),delta=offset-flyingKickPreviousOffset;
            flyingKickPreviousOffset=offset;flyingKickPreviousSourceTime=source;
            float ground=ConsumePursuitApproach(plan,plan.ContactSongTime);
            Vector3 right=Vector3.Cross(Vector3.up,flyingKickTravelFacing).normalized;
            body.Move(right*delta.x+flyingKickTravelFacing*(delta.z+ground));
            if(!fullBodyMotion.SamplePursuitContactFoot(plan,out var heel,out var toe,out float bootRadius))return null;
            LastPursuitHeel=heel;LastPursuitToe=toe;
            var target=pursuitTarget;
            if(!target.IsAlive||target.Body==null||!target.Body.enabled||(encounter!=null&&!encounter.IsCombatActive(target))||!HasCombatLineTo(target))return null;
            Vector3 center=target.Body.transform.TransformPoint(target.Body.center);
            Vector3 scale=target.Body.transform.lossyScale;
            float r=target.Body.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float half=Mathf.Max(0,target.Body.height*Mathf.Abs(scale.y)*.5f-r);
            Vector3 up=target.Body.transform.up;
            float distance=SegmentGap(heel,toe,center-up*half,center+up*half);
            LastPursuitFootGap=distance-(bootRadius+r);
            if(LastPursuitFootGap>0)return null;
            // Same obstruction rule as ordinary strikes; additionally protect the actual
            // foot-to-body contact ray, so an arm-length wall corner cannot be ignored.
            Vector3 ray=center-heel;float length=ray.magnitude;
            int count=length>.001f?Physics.RaycastNonAlloc(heel,ray/length,combatLineHits,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore):0;
            if(count==combatLineHits.Length)return null;
            for(int i=0;i<count;i++){var t=combatLineHits[i].collider.transform;if(t==PlayerRoot||t.IsChildOf(PlayerRoot)||t==target.Root||t.IsChildOf(target.Root))continue;return null;}
            PursuitHitCount++;GameplayEvent?.Invoke("PursuitKickContact");return target;
        }
        static float SegmentGap(Vector3 p1,Vector3 q1,Vector3 p2,Vector3 q2)
        {
            Vector3 d1=q1-p1,d2=q2-p2,r=p1-p2;float a=Vector3.Dot(d1,d1),e=Vector3.Dot(d2,d2),f=Vector3.Dot(d2,r),s,t;
            if(a<=1e-8f&&e<=1e-8f)return r.magnitude;
            if(a<=1e-8f){s=0;t=Mathf.Clamp01(f/e);}
            else{float c=Vector3.Dot(d1,r);if(e<=1e-8f){t=0;s=Mathf.Clamp01(-c/a);}else{float b=Vector3.Dot(d1,d2),den=a*e-b*b;s=den!=0?Mathf.Clamp01((b*f-c*e)/den):0;t=(b*s+f)/e;if(t<0){t=0;s=Mathf.Clamp01(-c/a);}else if(t>1){t=1;s=Mathf.Clamp01((b-c)/a);}}}
            return Vector3.Distance(p1+d1*s,p2+d2*t);
        }
    }
}
