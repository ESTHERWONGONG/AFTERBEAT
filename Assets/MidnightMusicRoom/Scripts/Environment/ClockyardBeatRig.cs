using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Visible musical props sample the gameplay DSP clock. Architecture never moves.</summary>
    public sealed class ClockyardBeatRig : MonoBehaviour
    {
        public sealed class Part
        {
            public Transform target;
            public Quaternion rotation,heldRotation;
            public Vector3 position,scale,heldScale,axis;
            public float degrees,period,offset,stretch;
            public Light light;
            public float intensity,heldIntensity;
        }
        readonly List<Part> parts=new List<Part>();
        FreeRhythmCombatController game;
        ClockyardBeatMotion motion;
        public BeatClock Clock {get;private set;}
        public int AnimatedPartCount=>parts.Count;
        public float BeatPosition {get;private set;}
        public float CurrentAmplitude=>motion!=null?motion.Degrees:4;
        public void Bind(BeatClock clock,Camera view=null,FreeRhythmCombatController owner=null)
        {
            if(game)game.GameplayEvent-=OnGameEvent;
            Clock=clock;game=owner;motion=new ClockyardBeatMotion(clock,owner);
            if(game)game.GameplayEvent+=OnGameEvent;
            if(view)view.farClipPlane=Mathf.Max(view.farClipPlane,220);
            Restore();
        }
        public void Sway(Transform target,Vector3 axis,float degrees,float beats=4,float offset=0)
        {
            parts.Add(new Part{target=target,position=target.localPosition,rotation=target.localRotation,scale=target.localScale,
                axis=axis.normalized,degrees=degrees,period=Mathf.Max(1,beats),offset=offset});
        }
        public void Flame(Transform target,Light light=null)
        {
            parts.Add(new Part{target=target,position=target.localPosition,rotation=target.localRotation,scale=target.localScale,
                axis=Vector3.forward,degrees=4,stretch=.22f,period=2,offset=0,light=light,intensity=light?light.intensity:0});
        }
        void LateUpdate()
        {
            if(motion==null||!motion.Sample())return;
            BeatPosition=motion.Beat;
            float multiplier=motion.Degrees/4;
            float pulse=Mathf.Exp(-motion.Phase*7);
            foreach(var part in parts)
            {
                if(!part.target)continue;
                if(motion.Resumed){part.heldRotation=part.target.localRotation;part.heldScale=part.target.localScale;part.heldIntensity=part.light?part.light.intensity:0;}
                float wave=Mathf.Cos((BeatPosition/part.period+part.offset)*Mathf.PI*2);
                var rotation=part.rotation*Quaternion.AngleAxis(part.degrees*multiplier*wave,part.axis);
                part.target.localRotation=motion.ResumeBlend<1?Quaternion.Slerp(part.heldRotation,rotation,motion.ResumeBlend):rotation;
                // This is an absolute rotation/scale from a saved rest pose; positions never accumulate.
                if(part.stretch<=0)continue;
                float gain=pulse*(motion.Downbeat?1:.72f)*Mathf.Lerp(1,1.55f,(motion.Degrees-4)/8);
                var scale=Vector3.Scale(part.scale,new Vector3(1-gain*.075f,1+gain*part.stretch,1-gain*.075f));
                part.target.localScale=motion.ResumeBlend<1?Vector3.Lerp(part.heldScale,scale,motion.ResumeBlend):scale;
                if(part.light){float intensity=part.intensity*(1+gain*.18f);part.light.intensity=motion.ResumeBlend<1?Mathf.Lerp(part.heldIntensity,intensity,motion.ResumeBlend):intensity;}
            }
        }
        void OnGameEvent(string value){if(value=="Restart"){motion?.Reset();Restore();}}
        void Restore()
        {
            BeatPosition=0;
            foreach(var p in parts)if(p.target){p.target.localPosition=p.position;p.target.localRotation=p.rotation;p.target.localScale=p.scale;if(p.light)p.light.intensity=p.intensity;}
        }
        void OnDisable(){Restore();}
        void OnDestroy(){if(game)game.GameplayEvent-=OnGameEvent;}
    }
}
