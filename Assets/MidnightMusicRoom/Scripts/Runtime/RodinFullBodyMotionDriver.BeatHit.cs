using System;
using MidnightMusicRoom.Core;
using UnityEngine;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    public sealed partial class RodinFullBodyMotionDriver
    {
        int beatHitBodyBeat=-1,beatHitArm;
        Transform beatHitLeftHand,beatHitRightHand;
        bool beatHitBodyConfirmed,beatHitBodyContact,beatHitArmChosen,beatHitBodyResponseClosed;
        double beatHitBodyLateUntil=-100;
        public bool BeatHitBodyContactPresented=>beatHitBodyContact;
        public bool BeatHitBodyBonusConfirmed=>beatHitBodyConfirmed;
        double beatHitBodyTarget=-100,beatHitBodyStart=-100,beatHitBodyImpact=-100,beatHitBodyContactClock=-100;
        public int BeatHitBodyStarts {get;private set;}
        public int BeatHitBodyContacts {get;private set;}
        public bool BeatHitBodyActive=>beatHitBodyBeat>=0;
        public float BeatHitBodySourceTime {get;private set;}
        float beatHitConfirmedSourceTime;
        public string BeatHitBodySide=>beatHitArm==0?"Left":"Right";
        public void PrepareBeatHitBody(int beat,double targetSongTime,double lateWindow=.12)
        {
            CancelBeatHitBody();beatHitBodyBeat=beat;beatHitBodyTarget=beatHitBodyImpact=targetSongTime;
            beatHitBodyLateUntil=targetSongTime+Math.Max(0,lateWindow);
            BeatHitBodySourceTime=boxingTimes.x;
        }
        public void ConfirmBeatHitBody(int beat,double now,double contactSongTime)
        {
            if(beatHitBodyBeat!=beat||beatHitBodyConfirmed)return;
            // An early reply can arrive immediately after Martelo lands. Continue from
            // the actually sampled arm pose, never snap to an unsampled ready frame.
            beatHitConfirmedSourceTime=Mathf.Clamp(BeatHitBodySourceTime,boxingTimes.x,boxingTimes.y);
            if(beatHitBodyContact)beatHitBodyContactClock=detailClock;
            beatHitBodyConfirmed=true;beatHitBodyStart=now;beatHitBodyImpact=contactSongTime;
            if(!beatHitArmChosen){beatHitArm=nextArm;beatHitArmChosen=true;}
            activeArm=beatHitArm;nextArm=1-beatHitArm;BeatHitBodyStarts++;
        }
        public void ContactBeatHitBody(int beat,double now)
        {
            if(beatHitBodyBeat!=beat||beatHitBodyContact)return;
            if(!beatHitArmChosen){beatHitArm=nextArm;beatHitArmChosen=true;}
            beatHitBodyContact=true;beatHitBodyContactClock=detailClock;
            BeatHitBodySourceTime=boxingTimes.y;BeatHitBodyContacts++;
            // Materialize the native contact pose before spatial validation and impact FX.
            // This is the same PlayableGraph and the same two arm layers used for every ordinary punch.
            if(graph.IsValid())
            {
                for(int side=0;side<punches.Length;side++)
                {armWeights[side]=side==beatHitArm?1:0;if(side==beatHitArm)armTimes[side]=boxingTimes.y;punches[side].SetTime(armTimes[side]);layers.SetInputWeight(side+1,armWeights[side]);}
                MaterializeReadableContact(beatHitArm);
                ApplyPunchHeadContact(beatHitArm,true);
                graph.Evaluate(0);
                if(headFollowOutput.IsCreated)AppliedHeadFollowDegrees=new Vector3(headFollowOutput[0],headFollowOutput[1],headFollowOutput[2]);
            }
        }
        public void CloseBeatHitBodyResponse(int beat,double now)
        {
            if(beatHitBodyBeat!=beat||beatHitBodyResponseClosed)return;
            beatHitBodyResponseClosed=true;
            if(beatHitBodyContact)beatHitBodyContactClock=detailClock;
        }
        public bool TryGetBeatHitKnuckle(out Vector3 point)
        {
            if(!beatHitLeftHand||!beatHitRightHand)
                foreach(var t in GetComponentsInChildren<Transform>(true))
                {if(t.name=="LeftHand")beatHitLeftHand=t;if(t.name=="RightHand")beatHitRightHand=t;}
            var hand=beatHitArm==0?beatHitLeftHand:beatHitRightHand;
            point=hand?hand.position+(presentationOwner?presentationOwner.PlayerFacing:transform.forward)*.055f:transform.position;
            return hand!=null;
        }
        public void CancelBeatHitBody()
        {
            beatHitBodyBeat=-1;beatHitBodyConfirmed=beatHitBodyContact=beatHitArmChosen=beatHitBodyResponseClosed=false;
            beatHitBodyLateUntil=-100;
            beatHitBodyTarget=beatHitBodyStart=beatHitBodyImpact=beatHitBodyContactClock=-100;
            beatHitConfirmedSourceTime=boxingTimes.x;
        }
        void HandleBeatHitBodyEvent(string message)
        {
            if(message=="Restart"){CancelBeatHitBody();BeatHitBodyStarts=BeatHitBodyContacts=0;}
            else if(message=="Hurt"||message=="Dodge"||message=="Lost"||message=="Won"||message=="LightStarted"||message=="HeavyStarted")CancelBeatHitBody();
        }
        bool TickBeatHitBody(RhythmAttackPlan nativePlan,double songTime,float dt,bool frozen,bool protectedMotion)
        {
            if(protectedMotion){CancelBeatHitBody();return false;}
            if(beatHitBodyBeat<0)return false;
            // Never replace the preceding fist recovery or the complete native Martelo landing.
            if(nativePlan!=null)return false;
            if(!beatHitBodyConfirmed&&!beatHitBodyContact&&songTime<beatHitBodyTarget-.22)return false;
            if(!beatHitArmChosen){beatHitArm=nextArm;beatHitArmChosen=true;}
            if(frozen)return true;
            if(beatHitBodyContact)
            {
                // A tiny late-response grace holds the already-presented contact pose.
                // A late bonus uses this real current pose; it cannot rewind an animation.
                if(!beatHitBodyConfirmed&&!beatHitBodyResponseClosed&&songTime<=beatHitBodyLateUntil)
                {BeatHitBodySourceTime=boxingTimes.y;return true;}
                float progress=Mathf.Clamp01((float)((detailClock-beatHitBodyContactClock)/.24));
                BeatHitBodySourceTime=Mathf.Lerp(boxingTimes.y,boxingTimes.z,progress);
                if(progress>=1){CancelBeatHitBody();return false;}
            }
            else if(beatHitBodyConfirmed)
            {
                float t=Mathf.Clamp01((float)((songTime-beatHitBodyStart)/Math.Max(.001,beatHitBodyImpact-beatHitBodyStart)));
                BeatHitBodySourceTime=Mathf.Lerp(beatHitConfirmedSourceTime,boxingTimes.y,t);
            }
            else
            {
                float t=Mathf.Clamp01((float)((songTime-(beatHitBodyTarget-.22))/.22));
                BeatHitBodySourceTime=Mathf.Lerp(boxingTimes.x,boxingTimes.y,Mathf.SmoothStep(0,1,t));
            }
            return true;
        }
    }
}
