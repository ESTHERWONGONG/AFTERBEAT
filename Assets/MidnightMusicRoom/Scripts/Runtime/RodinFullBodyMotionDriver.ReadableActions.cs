using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    public sealed partial class RodinFullBodyMotionDriver
    {
        // Existing animation curves only: CC0 Quaternius punches and the native Rodin
        // Boxing take's closed guard. No generated bone poses or new gameplay timing.
        AnimationMixerPlayable readableMix, readableLegMix;
        readonly AnimationClipPlayable[] readableClips=new AnimationClipPlayable[3],readableLegClips=new AnimationClipPlayable[3];
        readonly float[] readableWeights=new float[3];
        AvatarMask readableUpperMask, readableLowerMask;
        double readableGuardAt=-100;
        float readableMovingBlend;
        public bool UsesReadablePunches { get; private set; }
        public float ReadableMotionWeight { get; private set; }
        public float ReadableLegWeight { get; private set; }
        public string ReadableMotionSource { get; private set; }="None";

        float ReadablePunchExtension(float progress)
        {
            // Measured from the reused clips, after the hand starts travelling forwards.
            // Jab has a long authored near-extension tail: distribute its forward travel
            // over the beat rather than arriving early and holding a straight arm.
            if(activeArm==0)
            {
                if(progress<.5f)return Mathf.Lerp(.145f,.167f,progress*2);
                if(progress<.75f)return Mathf.Lerp(.167f,.230f,(progress-.5f)*4);
                return Mathf.Lerp(.230f,boxingTimes.y,(progress-.75f)*4);
            }
            return Mathf.Lerp(.295f,boxingTimes.y,progress);
        }

        void ConnectReadableActions()
        {
            var jab=Resources.Load<AnimationClip>("Animation/CombatReadabilityV47/FullBodyJab");
            var cross=Resources.Load<AnimationClip>("Animation/CombatReadabilityV47/FullBodyCross");
            UsesReadablePunches=jab&&cross;
            if(!UsesReadablePunches)return;
            readableMix=AnimationMixerPlayable.Create(graph,3);readableLegMix=AnimationMixerPlayable.Create(graph,3);
            var clips=new[]{jab,cross,boxingClip};
            for(int i=0;i<3;i++)
            {
                readableClips[i]=AnimationClipPlayable.Create(graph,clips[i]);
                readableClips[i].SetSpeed(0);readableClips[i].SetApplyFootIK(false);readableClips[i].SetApplyPlayableIK(false);
                graph.Connect(readableClips[i],0,readableMix,i);readableMix.SetInputWeight(i,i==0?1:0);
                readableLegClips[i]=AnimationClipPlayable.Create(graph,clips[i]);
                readableLegClips[i].SetSpeed(0);readableLegClips[i].SetApplyFootIK(false);readableLegClips[i].SetApplyPlayableIK(false);
                graph.Connect(readableLegClips[i],0,readableLegMix,i);readableLegMix.SetInputWeight(i,i==0?1:0);
            }
            // Keep gait ownership while moving. At rest the original hips and legs
            // participate in the punch, with the same upper-body clip in both cases.
            readableUpperMask=MakeMask("ReadableActionSpine",t=>IsInArm(t,"Spine"));
            readableLowerMask=MakeMask("ReadableActionLegs",t=>t.name=="Hips"||IsInArm(t,"LeftUpLeg")||IsInArm(t,"RightUpLeg"));
            graph.Connect(readableLegMix,0,layers,5);layers.SetLayerMaskFromAvatarMask(5,readableLowerMask);layers.SetInputWeight(5,0);
            graph.Connect(readableMix,0,layers,6);layers.SetLayerMaskFromAvatarMask(6,readableUpperMask);layers.SetInputWeight(6,0);
        }
        void ReadableActionEvent(string kind)
        {
            if(kind=="GuardAttempt"||kind=="Parry")readableGuardAt=detailClock;
            else if(kind=="Hurt"||kind=="Dodge"||kind=="Lost"||kind=="Won"||kind=="LightStarted"||kind=="HeavyStarted")readableGuardAt=-100;
            else if(kind=="Restart")ResetReadableActions();
        }
        void ResetReadableActions()
        {
            readableGuardAt=-100;readableMovingBlend=ReadableMotionWeight=ReadableLegWeight=0;ReadableMotionSource="None";
            for(int i=0;i<3;i++)readableWeights[i]=0;
            if(layers.IsValid()){layers.SetInputWeight(5,0);layers.SetInputWeight(6,0);}
        }
        void DisposeReadableActions()
        {ReleaseMask(ref readableUpperMask);ReleaseMask(ref readableLowerMask);UsesReadablePunches=false;}
        void UpdateReadableActions(bool punch,bool reply,bool moving,bool blocked,float dt,bool frozen)
        {
            if(!readableMix.IsValid())return;
            bool guard=!blocked&&!punch&&!reply&&detailClock-readableGuardAt>=0&&detailClock-readableGuardAt<.32;
            int selected=punch?activeArm:reply?beatHitArm:guard?2:-1;
            if(blocked){ResetReadableActions();return;}
            if(!frozen)readableMovingBlend=Mathf.MoveTowards(readableMovingBlend,moving?1:0,dt/.12f);
            float alpha=1-Mathf.Exp(-dt*36);
            float sum=0;
            for(int i=0;i<3;i++)
            {readableWeights[i]=Mathf.Lerp(readableWeights[i],i==selected?1:0,alpha);sum+=readableWeights[i];}
            if(selected>=0)ReadableMotionSource=selected==0?"Quaternius Jab":selected==1?"Quaternius Cross":"Rodin Boxing Guard";
            if(sum>.0001f)for(int i=0;i<3;i++){readableMix.SetInputWeight(i,readableWeights[i]/sum);readableLegMix.SetInputWeight(i,readableWeights[i]/sum);}
            readableClips[0].SetTime(armTimes[0]);readableClips[1].SetTime(armTimes[1]);
            readableClips[2].SetTime(.02+System.Math.Min(.16,System.Math.Max(0,detailClock-readableGuardAt)));
            for(int i=0;i<3;i++)readableLegClips[i].SetTime(readableClips[i].GetTime());
            ReadableMotionWeight=Mathf.MoveTowards(ReadableMotionWeight,selected>=0?1:0,dt/(selected>=0?.065f:.12f));
            ReadableLegWeight=ReadableMotionWeight*(1-readableMovingBlend);
            layers.SetInputWeight(5,ReadableLegWeight);layers.SetInputWeight(6,ReadableMotionWeight);
            if(frozen&&(punch||reply))MaterializeReadableContact(punch?activeArm:beatHitArm);
            if(ReadableMotionWeight<=.0001f)ReadableMotionSource="None";
        }
        void MaterializeReadableContact(int side)
        {
            if(!readableMix.IsValid())return;
            for(int i=0;i<3;i++){readableWeights[i]=i==side?1:0;readableMix.SetInputWeight(i,readableWeights[i]);readableLegMix.SetInputWeight(i,readableWeights[i]);}
            readableClips[side].SetTime(boxingTimes.y);readableLegClips[side].SetTime(boxingTimes.y);
            ReadableMotionWeight=1;ReadableLegWeight=1-readableMovingBlend;
            ReadableMotionSource=side==0?"Quaternius Jab":"Quaternius Cross";
            layers.SetInputWeight(5,ReadableLegWeight);layers.SetInputWeight(6,1);
        }
    }
}
