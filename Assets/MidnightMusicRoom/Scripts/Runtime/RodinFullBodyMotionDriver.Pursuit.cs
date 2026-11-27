using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using MidnightMusicRoom.Core;
namespace MidnightMusicRoom
{
    public sealed partial class RodinFullBodyMotionDriver
    {
        AnimationMixerPlayable heavyVariants;
        AnimationClipPlayable pursuitKickPlayable;
        AnimationClip pursuitKickClip;
        PursuitPlanarData pursuitPlanar;
        RhythmAttackPlan pursuitMotionPlan;
        Transform pursuitLeftFoot,pursuitLeftToe;
        [Serializable] sealed class PursuitKey{public float time=0,value=0;}
        [Serializable] sealed class PursuitPlanarData{public string sourceTake="";public PursuitKey[] x=null,z=null;}
        public bool HasPursuitKick=>pursuitKickClip!=null&&pursuitKickPlayable.IsValid()&&pursuitPlanar!=null&&pursuitPlanar.x!=null&&pursuitPlanar.x.Length>1;
        public bool PursuitKickActive=>pursuitMotionPlan!=null&&pursuitMotionPlan.Variant==RhythmAttackVariant.PursuitKick;
        public long PursuitMotionPlanId=>PursuitKickActive?pursuitMotionPlan.Id:-1;
        public string ActiveHeavyClipName=>PursuitKickActive?pursuitKickClip.name:heavyKickClip.name;
        void ConnectPursuitKick()
        {
            pursuitKickClip=Resources.Load<AnimationClip>("Animation/RodinFullBodyV3/FlyingKick");
            var data=Resources.Load<TextAsset>("Animation/RodinFullBodyV3/FlyingKick_Planar");
            if(pursuitKickClip==null||data==null)return;
            pursuitPlanar=JsonUtility.FromJson<PursuitPlanarData>(data.text);
            if(pursuitPlanar==null||pursuitPlanar.sourceTake!="human_000018"||pursuitPlanar.x==null||pursuitPlanar.z==null||pursuitPlanar.x.Length<2||pursuitPlanar.z.Length<2){pursuitPlanar=null;return;}
            // A child mixer keeps the original ten slots, all masks and the single skeleton writer.
            graph.Disconnect(mixer,HeavyKickSlot);heavyVariants=AnimationMixerPlayable.Create(graph,2);
            graph.Connect(motions[HeavyKickSlot],0,heavyVariants,0);heavyVariants.SetInputWeight(0,1);
            pursuitKickPlayable=AnimationClipPlayable.Create(graph,pursuitKickClip);pursuitKickPlayable.SetSpeed(0);
            pursuitKickPlayable.SetApplyFootIK(false);pursuitKickPlayable.SetApplyPlayableIK(false);
            graph.Connect(pursuitKickPlayable,0,heavyVariants,1);heavyVariants.SetInputWeight(1,0);
            graph.Connect(heavyVariants,0,mixer,HeavyKickSlot);
            var bones=GetComponentsInChildren<Transform>(true);
            pursuitLeftFoot=bones.FirstOrDefault(t=>t.name=="LeftFoot");
            pursuitLeftToe=bones.FirstOrDefault(t=>t.name=="LeftToeBase");
        }
        public void SelectHeavyVariant(RhythmAttackPlan plan)
        {
            if(plan==null||plan.Kind!=RhythmAttackKind.Heavy)return;
            pursuitMotionPlan=plan.Variant==RhythmAttackVariant.PursuitKick&&HasPursuitKick?plan:null;
            if(heavyVariants.IsValid()){heavyVariants.SetInputWeight(0,PursuitKickActive?0:1);heavyVariants.SetInputWeight(1,PursuitKickActive?1:0);}
            ResetHeavyKickPlaybackClock();
        }
        public void ClearPursuitKick(bool resetPose=false)
        {
            pursuitMotionPlan=null;
            // Cancellation clears authority immediately but lets the main mixer fade
            // its currently sampled native leaf into guard. Switching that leaf to
            // Martelo here would produce a pose pop during the still-visible fade.
            if(!resetPose)return;
            if(heavyVariants.IsValid()){heavyVariants.SetInputWeight(0,1);heavyVariants.SetInputWeight(1,0);}
            if(pursuitKickPlayable.IsValid())pursuitKickPlayable.SetTime(0);
        }
        static float ReadPursuitCurve(PursuitKey[] keys,float time)
        {
            if(keys==null||keys.Length==0)return 0;
            if(time<=keys[0].time)return keys[0].value;
            if(time>=keys[keys.Length-1].time)return keys[keys.Length-1].value;
            int lo=0,hi=keys.Length-1;
            while(hi-lo>1){int mid=(lo+hi)/2;if(keys[mid].time<=time)lo=mid;else hi=mid;}
            return Mathf.Lerp(keys[lo].value,keys[hi].value,(time-keys[lo].time)/(keys[hi].time-keys[lo].time));
        }
        Vector3 PursuitPlanarPosition(float sourceTime)=>pursuitPlanar==null?Vector3.zero:new Vector3(ReadPursuitCurve(pursuitPlanar.x,sourceTime),0,ReadPursuitCurve(pursuitPlanar.z,sourceTime));
        public bool SamplePursuitContactFoot(RhythmAttackPlan plan,out Vector3 heel,out Vector3 toe,out float radius)
        {
            heel=toe=Vector3.zero;radius=.063f;
            if(!PursuitKickActive||pursuitMotionPlan.Id!=plan.Id||pursuitLeftFoot==null||pursuitLeftToe==null||!graph.IsValid())return false;
            // Set the actual native contact pose in the existing graph before reading its bones.
            // This does not advance clocks, alternate arms, settle damage or create another graph.
            HeavyKickSourceTime=(float)PursuitKickTiming.ContactSource;
            pursuitKickPlayable.SetTime(HeavyKickSourceTime);
            for(int i=0;i<weights.Length;i++){weights[i]=i==HeavyKickSlot?1:0;mixer.SetInputWeight(i,weights[i]);}
            layers.SetInputWeight(1,0);layers.SetInputWeight(2,0);layers.SetInputWeight(3,0);layers.SetInputWeight(4,0);
            graph.Evaluate(0);
            heel=pursuitLeftFoot.position;toe=pursuitLeftToe.position;
            // Offline current-V3 contact pose: boot front1.208596m, fitted capsule
            // front1.208731m (0.135mm difference). Endpoints sit INSIDE the boot;
            // the radius is already included and must not be added as toe extension.
            Vector3 axis=toe-heel;
            if(axis.sqrMagnitude<.000001f)return false;
            axis.Normalize();heel+=axis*.015f-Vector3.up*.014f;toe-=axis*.050f+Vector3.up*.014f;
            return true;
        }
    }
}
