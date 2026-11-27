using System;
using System.Collections.Generic;
using UnityEngine;
namespace MidnightMusicRoom
{
    /// <summary>Short obstacle voices scheduled against the existing music transport, never an independent metronome.</summary>
    public sealed class ObstacleDspCues : MonoBehaviour
    {
        sealed class Voice {public AudioSource source;public long key;public double at,end;public bool busy,scheduled;}
        readonly Voice[] voices=new Voice[12];readonly HashSet<long> seen=new HashSet<long>();readonly Queue<long> history=new Queue<long>();
        FreeRhythmCombatController game;AudioClip bell;bool paused;
        public int ScheduledCount {get;private set;}
        public int DroppedLateCount {get;private set;}
        public double LastScheduledSong {get;private set;}
        public double LastScheduledDsp {get;private set;}
        public void Bind(FreeRhythmCombatController owner)
        {
            game=owner;bell=RhythmContactTones.Bell(false);
            for(int i=0;i<voices.Length;i++)
            {
                var g=new GameObject("Scheduled_Obstacle_Voice_"+i);g.transform.SetParent(transform,false);
                var s=g.AddComponent<AudioSource>();s.playOnAwake=false;s.clip=bell;s.spatialBlend=.45f;
                s.rolloffMode=AudioRolloffMode.Linear;s.minDistance=3;s.maxDistance=15;voices[i]=new Voice{source=s};
            }
            owner.GameplayEvent+=OnEvent;
        }
        void OnEvent(string name)
        {
            if(name=="Paused")Suspend();
            else if(name=="Restart")Clear();
        }
        void Suspend(){paused=true;foreach(var v in voices)if(v!=null&&v.busy){v.source.Stop();v.scheduled=false;}}
        public void Clear()
        {
            foreach(var v in voices)if(v!=null){v.source.Stop();v.busy=v.scheduled=false;}
            seen.Clear();history.Clear();paused=false;
        }
        public bool Queue(long key,double at,Vector3 position,float gain,float pitch)
        {
            if(!game||game.Paused||game.Rules.Dead||seen.Contains(key))return false;
            seen.Add(key);history.Enqueue(key);while(history.Count>96)seen.Remove(history.Dequeue());
            double now=game.Clock.AudioElapsed;
            // A missed scheduling lead is silent; never play a late cue that teaches a false beat.
            if(at-now<.012){DroppedLateCount++;return false;}
            foreach(var v in voices)if(!v.busy||v.end<now)
            {
                v.source.Stop();v.source.transform.position=position;v.source.volume=gain;v.source.pitch=pitch;
                v.key=key;v.at=at;v.end=at+bell.length/Mathf.Max(.1f,pitch)+.02;v.busy=true;v.scheduled=false;
                Schedule(v,now);return true;
            }
            return false;
        }
        void Schedule(Voice v,double song)
        {
            double dsp=AudioSettings.dspTime+(v.at-song);v.source.PlayScheduled(dsp);v.scheduled=true;
            LastScheduledSong=v.at;LastScheduledDsp=dsp;ScheduledCount++;
        }
        void LateUpdate()
        {
            if(!game||game.Clock==null)return;
            if(game.Paused){if(!paused)Suspend();return;}
            if(game.Rules.Dead||game.Rules.Won){Clear();return;}
            double now=game.Clock.AudioElapsed;
            foreach(var v in voices)if(v!=null&&v.busy)
            {
                if(v.end<now){v.source.Stop();v.busy=false;continue;}
                if(!v.scheduled){if(v.at-now>=.012)Schedule(v,now);else v.busy=false;}
            }
            paused=false;
        }
        void OnDisable(){Clear();}
        void OnDestroy(){if(game)game.GameplayEvent-=OnEvent;foreach(var v in voices)if(v!=null&&v.source)Destroy(v.source.gameObject);if(bell)Destroy(bell);}
    }
}
