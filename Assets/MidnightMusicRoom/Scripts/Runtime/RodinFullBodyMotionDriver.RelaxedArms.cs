using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    public sealed partial class RodinFullBodyMotionDriver
    {
        [Header("Native running arm clearance")]
        public bool relaxedRunningArms=true;
        // Kept for existing serialized data. Native running no longer amplifies fore/aft
        // swing or counter-rotates wrists; those two layers made the gauntlet cross the skirt.
        [HideInInspector] public float runningArmSwingGain=.26f;
        [HideInInspector] public float runningArmSwingLimit=8f;
        [HideInInspector] public float runningArmClearance=2.5f;
        [HideInInspector] public float runningWristFollow=2.4f;
        [Range(0,14)] public float nativeRunningArmClearance=8f;
        [Range(0,8)] public float nativeRunningArmForwardClearance=5f;
        public float RelaxedRunningArmWeight=>relaxedArmJob.weight;
        public Vector2 NativeRunningArmAngles=>relaxedArmResults.IsCreated?new Vector2(relaxedArmResults[0],relaxedArmResults[1]):Vector2.zero;
        public Vector2 AppliedRunningArmSwing=>relaxedArmResults.IsCreated?new Vector2(relaxedArmResults[2],relaxedArmResults[3]):Vector2.zero;
        AnimationScriptPlayable relaxedArms;
        NativeArray<float> relaxedArmResults;
        RelaxedArmJob relaxedArmJob;

        struct RelaxedArmJob:IAnimationJob
        {
            public TransformStreamHandle leftArm,rightArm,leftHand,rightHand,hips,neck;
            public float weight,clearance,forwardClearance;
            public NativeArray<float> result;
            public void ProcessRootMotion(AnimationStream stream){}
            public void ProcessAnimation(AnimationStream stream)
            {
                if(!leftArm.IsValid(stream)||!rightArm.IsValid(stream)||!leftHand.IsValid(stream)||!rightHand.IsValid(stream)||!hips.IsValid(stream)||!neck.IsValid(stream))return;
                // Work in this exact native torso pose, including its lean and turns.
                // No heading prediction and no fixed world axes can turn this into an inward swing.
                Vector3 up=(neck.GetPosition(stream)-hips.GetPosition(stream)).normalized;
                Vector3 right=(rightArm.GetPosition(stream)-leftArm.GetPosition(stream)).normalized;
                Vector3 forward=Vector3.Cross(right,up).normalized;
                float a=Angle(leftHand.GetPosition(stream)-leftArm.GetPosition(stream),forward,up);
                float b=Angle(rightHand.GetPosition(stream)-rightArm.GetPosition(stream),forward,up);
                float amount=Mathf.Clamp(clearance,0,14)*weight;
                if(result.IsCreated){result[0]=a;result[1]=b;result[2]=-amount;result[3]=amount;}
                if(amount<=0)return;
                Quaternion towardFront=Quaternion.AngleAxis(-Mathf.Clamp(forwardClearance,0,14)*weight,right);
                leftArm.SetRotation(stream,towardFront*Quaternion.AngleAxis(-amount,forward)*leftArm.GetRotation(stream));
                rightArm.SetRotation(stream,towardFront*Quaternion.AngleAxis(amount,forward)*rightArm.GetRotation(stream));
                // Forearms, wrists, fingers and every non-arm local pose remain native.
            }
            float Angle(Vector3 v,Vector3 forward,Vector3 up)=>Mathf.Atan2(Vector3.Dot(v,forward),Mathf.Max(.001f,-Vector3.Dot(v,up)))*Mathf.Rad2Deg;
        }
        void ConnectRelaxedRunningArms()
        {
            var bones=GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(x=>x.bones).Where(x=>x!=null).Distinct().ToArray();
            Transform Find(string n)=>bones.FirstOrDefault(x=>x.name==n);
            var la=Find("LeftArm");var ra=Find("RightArm");var lh=Find("LeftHand");var rh=Find("RightHand");var hip=Find("Hips");var neck=Find("Neck");
            if(la==null||ra==null||lh==null||rh==null||hip==null||neck==null){graph.Connect(mixer,0,layers,0);return;}
            relaxedArmResults=new NativeArray<float>(4,Allocator.Persistent,NativeArrayOptions.ClearMemory);
            relaxedArmJob=new RelaxedArmJob{leftArm=animator.BindStreamTransform(la),rightArm=animator.BindStreamTransform(ra),
                leftHand=animator.BindStreamTransform(lh),rightHand=animator.BindStreamTransform(rh),
                hips=animator.BindStreamTransform(hip),neck=animator.BindStreamTransform(neck),result=relaxedArmResults};
            relaxedArms=AnimationScriptPlayable.Create(graph,relaxedArmJob,1);
            // This base-pose correction precedes the punch masks, so the active fist stays native.
            // Include the walking-to-jog blend; a Jog-only correction left a one-frame skirt crossing.
            graph.Connect(mixer,0,relaxedArms,0);relaxedArms.SetInputWeight(0,1);graph.Connect(relaxedArms,0,layers,0);
        }
        void UpdateRelaxedRunningArms(bool frozen,bool protectedAction)
        {
            if(!relaxedArms.IsValid())return;
            if(protectedAction){relaxedArmJob.weight=0;relaxedArms.SetJobData(relaxedArmJob);return;}
            if(frozen)return;
            relaxedArmJob.weight=relaxedRunningArms&&naturalJoggingArms?Mathf.Clamp01(weights[1]+weights[2]):0;
            relaxedArmJob.clearance=nativeRunningArmClearance;
            // Native walk and native jog are separately clear, but their halfway blend
            // draws the trailing hand through the skirt. A short forward-only correction
            // peaks at that blend and is zero at either native endpoint.
            float locomotion=Mathf.Max(.001f,weights[1]+weights[2]);
            float walkJogMix=4*weights[1]*weights[2]/(locomotion*locomotion);
            relaxedArmJob.forwardClearance=nativeRunningArmForwardClearance+6*walkJogMix;
            relaxedArms.SetJobData(relaxedArmJob);
        }
        void ResetRelaxedRunningArms()
        {
            relaxedArmJob.weight=0;
            if(relaxedArms.IsValid())relaxedArms.SetJobData(relaxedArmJob);
            if(relaxedArmResults.IsCreated)for(int i=0;i<relaxedArmResults.Length;i++)relaxedArmResults[i]=0;
        }
        void DisposeRelaxedRunningArms(){if(relaxedArmResults.IsCreated)relaxedArmResults.Dispose();}
    }
}
