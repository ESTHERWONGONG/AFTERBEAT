using System;
using UnityEngine;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    [Serializable]
    public sealed class RodinActionPoseProfile
    {
        public AnimationClip clip;
        public string resourcePath;
        public string heightResourcePath;
        [Min(0)] public float sourceStartTime;
        [Min(0)] public float sourceContactTime=.25f;
        public float sourceEndTime=-1;
        [Min(.01f)] public float blendInSeconds=.06f;
        [Min(.01f)] public float blendOutSeconds=.08f;
        [NonSerialized] ActionHeightData height;

        [Serializable]
        sealed class ActionHeightData
        {
            public float fps=0;
            public float[] deltaY=null;
        }

        public void LoadDefault()
        {
            if(clip==null&&!string.IsNullOrEmpty(resourcePath))clip=Resources.Load<AnimationClip>(resourcePath);
            if(!string.IsNullOrEmpty(heightResourcePath))
            {
                var asset=Resources.Load<TextAsset>(heightResourcePath);
                if(asset!=null)
                {
                    try { height=JsonUtility.FromJson<ActionHeightData>(asset.text); }
                    catch(ArgumentException){height=null;}
                }
            }
        }

        public float HeightAt(float sourceTime)
        {
            if(height==null||!Finite(height.fps)||height.fps<=0||height.deltaY==null||height.deltaY.Length==0)return 0;
            float frame=Mathf.Clamp(sourceTime*height.fps,0,height.deltaY.Length-1);
            int lo=Mathf.FloorToInt(frame),hi=Mathf.Min(lo+1,height.deltaY.Length-1);
            float a=height.deltaY[lo],b=height.deltaY[hi];
            return Finite(a)&&Finite(b)?Mathf.Lerp(a,b,frame-lo):0;
        }

        public bool TryGetTimes(out float start,out float contact,out float end)
        {
            start=sourceStartTime;contact=sourceContactTime;
            end=sourceEndTime<0&&clip!=null?clip.length:sourceEndTime;
            return clip!=null&&Finite(start)&&Finite(contact)&&Finite(end)&&
                start>=0&&start<contact&&contact<end&&end<=clip.length+.0001f;
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }

    /// <summary>
    /// Visual-only layer for native-verified, same-rig 22-body-bone rotation clips.
    /// Does not own gameplay contact, fingers, weapon sockets, root motion or time.
    /// Apply AFTER PoseDriver and the fading eight-leg locomotion layer.
    /// </summary>
    public sealed class RodinActionPoseLayer
    {
        static readonly string[] BodyNames={
            "Hips","Spine","Spine1","Spine2","Neck","Head",
            "LeftShoulder","LeftArm","LeftForeArm","LeftHand",
            "RightShoulder","RightArm","RightForeArm","RightHand",
            "LeftUpLeg","LeftLeg","LeftFoot","LeftToeBase",
            "RightUpLeg","RightLeg","RightFoot","RightToeBase"};
        readonly GameObject root;
        readonly Transform[] bones=new Transform[22];
        readonly Quaternion[] before=new Quaternion[22],sampled=new Quaternion[22],
            entryFrom=new Quaternion[22],lastRendered=new Quaternion[22],outgoing=new Quaternion[22];
        readonly RodinActionPoseProfile light,heavy;
        RodinActionPoseProfile selected;
        AnimationClip cachedClip;
        float cachedTime=-1,entryAge,outAge,outDuration=.08f,outInitialBlend;
        float outgoingHeight;
        float cancelOutSeconds=-1;
        bool hadActive,hasRendered,fading,hasCachedSample;
        long heldContactPlanId=-1;

        public string Source {get;private set;}="Pose";
        public float SampleTime {get;private set;}
        public float Blend {get;private set;}
        public int Samples {get;private set;}
        public int BoneCount {get;private set;}
        public float VisualHeightOffset {get;private set;}
        public long PlanId {get;private set;}=-1;
        public bool HasVisualPose=>hadActive||fading;

        public RodinActionPoseLayer(GameObject root,RodinActionPoseProfile light,RodinActionPoseProfile heavy)
        {
            this.root=root;this.light=light;this.heavy=heavy;
            light?.LoadDefault();heavy?.LoadDefault();
            if(root==null)return;
            var transforms=root.GetComponentsInChildren<Transform>(true);
            for(int i=0;i<BodyNames.Length;i++)
            {
                Transform match=null;bool duplicate=false;
                foreach(var t in transforms)
                {
                    string key=t.name;int colon=key.LastIndexOf(':');
                    if(colon>=0)key=key.Substring(colon+1);
                    key=key.Replace("mixamorig","");
                    if(!string.Equals(key,BodyNames[i],StringComparison.OrdinalIgnoreCase))continue;
                    if(match!=null){duplicate=true;break;}match=t;
                }
                if(!duplicate&&match!=null){bones[i]=match;BoneCount++;}
            }
        }

        public bool CanPlay(RhythmAttackPlan plan)
        {
            if(plan==null||BoneCount!=22||root==null)return false;
            var profile=ProfileFor(plan);
            return profile!=null&&profile.TryGetTimes(out _,out _,out _);
        }

        public void Cancel(float blendOutSeconds=.04f)
        {
            // Only presentation state; caller must cancel the gameplay sequencer separately.
            cancelOutSeconds=Mathf.Max(.01f,blendOutSeconds);
        }

        public void Reset()
        {
            selected=null;cachedClip=null;cachedTime=-1;hasCachedSample=false;
            entryAge=outAge=outInitialBlend=0;cancelOutSeconds=-1;
            hadActive=hasRendered=fading=false;heldContactPlanId=PlanId=-1;
            Source="Pose";SampleTime=Blend=VisualHeightOffset=outgoingHeight=0;Samples=0;
        }

        public void Apply(RhythmAttackPlan plan,double songTime,float deltaTime,bool freezeVisual=false)
        {
            if(BoneCount!=22||root==null){Source="Unavailable";Blend=VisualHeightOffset=0;return;}
            float dt=freezeVisual?0:Mathf.Clamp(deltaTime,0,.05f);
            bool playable=CanPlay(plan);
            if(playable)
            {
                if(!hadActive||PlanId!=plan.Id)
                {
                    bool useRendered=hasRendered&&(hadActive||fading);
                    for(int i=0;i<22;i++)entryFrom[i]=useRendered?lastRendered[i]:bones[i].localRotation;
                    selected=ProfileFor(plan);PlanId=plan.Id;entryAge=0;
                    fading=false;hadActive=true;cancelOutSeconds=-1;heldContactPlanId=-1;
                }
                selected.TryGetTimes(out float start,out float contact,out float end);
                float mapped=MapTime(plan,songTime,start,contact,end);
                // On contact freeze the actual impact frame, even when Contact arrived between
                // render frames. Repeated hitstop frames then retain that same source timestamp.
                if(freezeVisual&&plan.ContactOccurred&&heldContactPlanId!=plan.Id)
                {SampleTime=contact;heldContactPlanId=plan.Id;}
                else if(!freezeVisual||!hasCachedSample||cachedClip!=selected.clip)SampleTime=mapped;
                EnsureSample(selected.clip,SampleTime);
                entryAge+=dt;
                Blend=Mathf.Clamp01(entryAge/Mathf.Max(.01f,selected.blendInSeconds));
                // An immediate late Contact still needs a visible impact instead of retaining
                // a zero-weight ready pose for the entire short visual hitstop.
                if(freezeVisual&&plan.ContactOccurred){Blend=1;entryAge=Mathf.Max(entryAge,selected.blendInSeconds);}
                // Height JSON was baked in world metres against the true bind hip and exact
                // visual-model scale. Only the girl visual is offset; physics/camera stay put.
                VisualHeightOffset=selected.HeightAt(SampleTime)*Blend;
                for(int i=0;i<22;i++)
                {
                    bones[i].localRotation=Quaternion.Slerp(entryFrom[i],sampled[i],Blend);
                    lastRendered[i]=bones[i].localRotation;
                }
                hasRendered=true;
                Source=plan.Kind==RhythmAttackKind.Heavy?"RodinHeavy":"RodinLight";
                return;
            }

            if(hadActive)
            {
                for(int i=0;i<22;i++)outgoing[i]=lastRendered[i];
                outgoingHeight=VisualHeightOffset;
                outInitialBlend=Blend;outAge=0;
                outDuration=cancelOutSeconds>0?cancelOutSeconds:selected!=null?selected.blendOutSeconds:.08f;
                cancelOutSeconds=-1;hadActive=false;fading=hasRendered;
            }
            if(fading)
            {
                outAge+=dt;float weight=1-Mathf.Clamp01(outAge/Mathf.Max(.01f,outDuration));
                Blend=outInitialBlend*weight;
                VisualHeightOffset=outgoingHeight*weight;
                for(int i=0;i<22;i++)
                {
                    bones[i].localRotation=Quaternion.Slerp(bones[i].localRotation,outgoing[i],weight);
                    lastRendered[i]=bones[i].localRotation;
                }
                if(weight<=0){fading=false;Source="Pose";PlanId=-1;Blend=VisualHeightOffset=0;}
                return;
            }
            Blend=VisualHeightOffset=0;Source=playable?Source:"Pose";PlanId=-1;
            for(int i=0;i<22;i++)lastRendered[i]=bones[i].localRotation;
            hasRendered=true;
        }

        RodinActionPoseProfile ProfileFor(RhythmAttackPlan plan)=>
            plan.Kind==RhythmAttackKind.Heavy?heavy:light;

        public static float MapTime(RhythmAttackPlan plan,double songTime,float start,float contact,float end)
        {
            if(songTime<=plan.ContactSongTime)
            {
                float u=Mathf.Clamp01((float)((songTime-plan.StartSongTime)/Math.Max(.000001,plan.ContactSongTime-plan.StartSongTime)));
                return Mathf.Lerp(start,contact,u);
            }
            float recovery=Mathf.Clamp01((float)((songTime-plan.ContactSongTime)/Math.Max(.000001,plan.EndSongTime-plan.ContactSongTime)));
            return Mathf.Lerp(contact,end,recovery);
        }

        void EnsureSample(AnimationClip clip,float time)
        {
            if(hasCachedSample&&cachedClip==clip&&Mathf.Abs(cachedTime-time)<.000001f)return;
            for(int i=0;i<22;i++)before[i]=bones[i].localRotation;
            // Trusted extraction contract: exactly 22 paths x four quaternion curves. The
            // extractor rejects root/Armature/finger/socket/position/scale bindings and events.
            // Thus a 22-bone snapshot suffices; fingers keep PoseDriver's local grip rotations.
            clip.SampleAnimation(root,time);
            for(int i=0;i<22;i++){sampled[i]=bones[i].localRotation;bones[i].localRotation=before[i];}
            cachedClip=clip;cachedTime=time;hasCachedSample=true;Samples++;
        }
    }
}
