using System;
using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        LowVitalityEdgeGraphic vitalityEdge;
        readonly AudioSource[] heartbeatSources = new AudioSource[2];
        readonly double[] heartbeatOnsets = { -100, -100 };
        readonly int[] heartbeatScheduledBeats = { -1, -1 };
        RhythmAudio vitalityAudioMix;
        double vitalityLast = -100, heartbeatLastOnset = -100;
        int heartbeatNextBeat = -1, heartbeatSlot, previousHeartbeatStride;
        float heartbeatPeriod = 1.2f;
        public float LowVitalitySeverity { get; private set; }
        public float LowVitalityHeartbeatPhase { get; private set; }
        public bool LowVitalityHeartbeatPlaying => (heartbeatSources[0] && heartbeatSources[0].isPlaying) ||
            (heartbeatSources[1] && heartbeatSources[1].isPlaying);
        public int VitalityHeartbeatCount { get; private set; }
        public AudioSource VitalityHeartbeatSource => heartbeatSources[0];
        // Retain read-only inspection aliases used by existing QA; playback now uses only the CC0 heartbeat.
        public float LowVitalityBreathPhase => LowVitalityHeartbeatPhase;
        public bool LowVitalityBreathing => LowVitalityHeartbeatPlaying;
        public AudioSource VitalityBreathSource => VitalityHeartbeatSource;
        public int VitalityBreathCount => VitalityHeartbeatCount;
        public float VitalityBreathPeriod => heartbeatPeriod;

        void BuildVitality()
        {
            var edge=new GameObject("LowVitalityEdge",typeof(RectTransform),typeof(CanvasRenderer));
            edge.transform.SetParent(root,false);Stretch((RectTransform)edge.transform);
            vitalityEdge=edge.AddComponent<LowVitalityEdgeGraphic>();vitalityEdge.raycastTarget=false;
            edge.transform.SetAsFirstSibling();
            var clip=Resources.Load<AudioClip>("MidnightHUD/Audio/LowVitalityHeartbeatLoud");
            for(int i=0;i<heartbeatSources.Length;i++)
            {
                var node=new GameObject("LowVitalityHeartbeat"+i);node.transform.SetParent(root,false);
                var source=node.AddComponent<AudioSource>();heartbeatSources[i]=source;
                source.playOnAwake=false;source.loop=false;source.spatialBlend=0;
                source.clip=clip;source.pitch=1;source.priority=96;source.dopplerLevel=0;
            }
        }
        void RenderVitality(FreeCombatHudSnapshot value,double now)
        {
            bool running=value.Mode=="Running"&&value.Health>0;
            float fraction=value.Health/(float)Mathf.Max(1,value.MaxHealth);
            if(!running||fraction>.5f||now<vitalityLast-.001)
            {
                ResetVitality();vitalityLast=now;return;
            }
            float elapsed=vitalityLast<0?0:Mathf.Clamp((float)(now-vitalityLast),0,.1f);
            vitalityLast=now;
            float severity=Mathf.Clamp01((.4f-fraction)/.30f);LowVitalitySeverity=severity;
            if(!vitalityAudioMix&&chargeSource)vitalityAudioMix=chargeSource.GetComponent<RhythmAudio>();
            float mix=vitalityAudioMix?vitalityAudioMix.SfxGain:.45f;
            // Amplify only the heartbeat; preserve the SFX slider and mute.
            float volume=Mathf.Clamp01((mix/.45f)*Mathf.Lerp(.9f,1f,severity));
            foreach(var source in heartbeatSources)
                if(source)source.volume=mix<=0?0:Mathf.MoveTowards(source.volume,volume,elapsed*2+.001f);

            // Heartbeats reinforce the music rather than adding a competing free-running metronome:
            // half health = every two beats; below forty percent = every beat, fixed timbre.
            int stride=fraction>=.4f?2:1;
            int previous=PreviousBeat(value,now);
            heartbeatPeriod=(float)(BeatTime(value,Math.Max(0,previous)+stride)-BeatTime(value,Math.Max(0,previous)));
            if(heartbeatNextBeat<0||stride!=previousHeartbeatStride)
            {
                // Keep already-playing tails and valid future reservations, but do not skip
                // the intervening beat when health crosses from a two-beat to one-beat pulse.
                int lastReserved=-1;
                for(int i=0;i<heartbeatOnsets.Length;i++)
                {
                    if(heartbeatOnsets[i]>now&&heartbeatScheduledBeats[i]%stride!=0)
                    {
                        if(heartbeatSources[i])heartbeatSources[i].Stop();
                        heartbeatOnsets[i]=-100;heartbeatScheduledBeats[i]=-1;
                    }
                    lastReserved=Math.Max(lastReserved,heartbeatScheduledBeats[i]);
                }
                heartbeatNextBeat=Math.Max(lastReserved+1,Math.Max(0,PreviousBeat(value,now+.12)+1));
                while(heartbeatNextBeat%stride!=0)heartbeatNextBeat++;
                previousHeartbeatStride=stride;
            }
            while(BeatTime(value,heartbeatNextBeat)<now+.015)heartbeatNextBeat+=stride;
            if(heartbeatNextBeat%stride!=0)heartbeatNextBeat++;
            double onset=BeatTime(value,heartbeatNextBeat);
            if(onset<=now+.18)
            {
                var source=heartbeatSources[heartbeatSlot];
                if(source&&source.clip)
                {
                    // Derive the DSP origin from the same live clock used by music and judgments.
                    double clockNow=chargeSource&&chargeSource.Clock!=null?chargeSource.Clock.AudioElapsed:now;
                    double scheduled=AudioSettings.dspTime+onset-clockNow;
                    if(scheduled>AudioSettings.dspTime+.005)
                    {
                        source.volume=volume;source.pitch=1;source.PlayScheduled(scheduled);
                        heartbeatOnsets[heartbeatSlot]=onset;heartbeatScheduledBeats[heartbeatSlot]=heartbeatNextBeat;heartbeatSlot=1-heartbeatSlot;
                        VitalityHeartbeatCount++;
                    }
                }
                heartbeatNextBeat+=stride;
            }
            foreach(double onsetTime in heartbeatOnsets)
                if(onsetTime<=now&&onsetTime>heartbeatLastOnset)heartbeatLastOnset=onsetTime;
            float age=Mathf.Max(0,(float)(now-heartbeatLastOnset));
            LowVitalityHeartbeatPhase=Mathf.Clamp01(age/Mathf.Max(.1f,heartbeatPeriod));
            float first=Mathf.Exp(-Mathf.Pow((age-.018f)/.055f,2));
            float second=Mathf.Exp(-Mathf.Pow((age-.195f)/.065f,2))*.75f;
            float hurtAge=(float)(now-damageAt);
            float hurt=hurtAge>=0&&hurtAge<.55f?Mathf.Exp(-hurtAge*7):0;
            vitalityEdge.SetState(severity,Mathf.Max(first,second),hurt);
        }
        void ResetVitality()
        {
            for(int i=0;i<heartbeatSources.Length;i++)
            {
                if(heartbeatSources[i])heartbeatSources[i].Stop(); // Also cancels scheduled clips on pause/menu/death.
                heartbeatOnsets[i]=-100;heartbeatScheduledBeats[i]=-1;
            }
            if(vitalityEdge)vitalityEdge.SetState(0,0,0);
            vitalityLast=heartbeatLastOnset=-100;heartbeatNextBeat=-1;heartbeatSlot=0;previousHeartbeatStride=0;
            LowVitalitySeverity=LowVitalityHeartbeatPhase=0;
        }
        void OnDisable(){ResetVitality();}
    }

    /// <summary>Only the outer margins carry dark blood/bronze ink; the central 64% stays untouched.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LowVitalityEdgeGraphic : MaskableGraphic
    {
        float severity,breath,hurt;
        internal void SetState(float amount,float pulse,float hit)
        {severity=amount;breath=pulse;hurt=hit;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();if(severity<=0)return;
            Rect r=rectTransform.rect;
            float opacity=severity*(.16f+.11f*breath+.13f*hurt);
            var blood=new Color(.24f,.018f,.024f,opacity);
            var shadow=new Color(.025f,.009f,.009f,opacity*.85f);
            // Each side is a non-overlapping fan from the viewport perimeter to a clear inner ring.
            const int count=128;
            Vector2 Point(float a,float inset)
            {
                float c=Mathf.Cos(a),s=Mathf.Sin(a),k=1/Mathf.Max(Mathf.Abs(c),Mathf.Abs(s));
                return r.center+new Vector2(c*r.width*.5f,s*r.height*.5f)*k*(1-inset);
            }
            for(int i=0;i<count;i++)
            {
                float a=i*2*Mathf.PI/count,b=(i+1)*2*Mathf.PI/count;
                float Wave(float angle)=>.17f+.035f*Mathf.Sin(angle*11+.7f)+.025f*Mathf.Sin(angle*23);
                Vector2 p=Point(a,0),q=Point(b,0),u=Point(b,Wave(b)),t=Point(a,Wave(a));
                int n=v.currentVertCount;
                v.AddVert(p,blood,Vector2.zero);v.AddVert(q,blood,Vector2.zero);
                var clear=blood;clear.a=0;v.AddVert(u,clear,Vector2.zero);v.AddVert(t,clear,Vector2.zero);
                v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
                // A handful of uneven drops stay close to the edge, never over targets or crosshair.
                if(i%9!=2)continue;
                Vector2 center=Point(a,.025f+.014f*(i%4));
                float size=r.height*(.0025f+.0012f*(i%3));
                for(int j=0;j<10;j++)
                {
                    float c=j*2*Mathf.PI/10,d=(j+1)*2*Mathf.PI/10;
                    int m=v.currentVertCount;
                    v.AddVert(center,new Color(.22f,.018f,.018f,opacity*.7f),Vector2.zero);
                    v.AddVert(center+new Vector2(Mathf.Cos(c)*size,Mathf.Sin(c)*size*1.7f),shadow,Vector2.zero);
                    v.AddVert(center+new Vector2(Mathf.Cos(d)*size,Mathf.Sin(d)*size*1.7f),shadow,Vector2.zero);
                    v.AddTriangle(m,m+1,m+2);
                }
            }
        }
    }
}
