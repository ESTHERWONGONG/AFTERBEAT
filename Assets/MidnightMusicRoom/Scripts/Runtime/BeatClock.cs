using System;
using UnityEngine;
namespace MidnightMusicRoom
{
    public sealed class BeatClock
    {
        public event Action<int> Beat;
        public event Action<int> MidBeat;
        public MusicTrack Track { get; private set; }
        public int CurrentBeat { get; private set; }=-1;
        public float Phase { get; private set; }
        public bool IsRunning { get; private set; }
        public bool Paused { get; private set; }
        public double AudioElapsed => IsRunning ? (Paused ? pausedDsp : AudioSettings.dspTime)-originDsp : 0;
        double originDsp,pausedDsp;
        int nextBeat,nextMid;
        public void Start(MusicTrack track, double origin)
        {
            Track=track; originDsp=origin; nextBeat=nextMid=0;
            CurrentBeat=-1; Phase=0; Paused=false; IsRunning=true;
        }
        public void Tick()
        {
            if(!IsRunning || Paused) return;
            double t=AudioElapsed;
            // Process beat boundaries and sweep resolutions in chronological order, even after a slow frame.
            while(true)
            {
                double b=Track.BeatTime(nextBeat);
                double m=Track.BeatTime(nextMid)+Track.Interval(nextMid)*.5;
                if(Math.Min(b,m)>t) break;
                if(b<=m){ CurrentBeat=nextBeat++; Beat?.Invoke(CurrentBeat); }
                else { int mid=nextMid++; MidBeat?.Invoke(mid); }
            }
            Phase=CurrentBeat<0 ? 0 : Mathf.Clamp01((float)((t-Track.BeatTime(CurrentBeat))/Track.Interval(CurrentBeat)));
        }
        public int NearestBeat(out double errorSeconds)
        {
            int b=Math.Max(0,CurrentBeat);
            double t=AudioElapsed;
            double e=t-Track.BeatTime(b);
            double n=t-Track.BeatTime(b+1);
            if(Math.Abs(n)<Math.Abs(e)){ b++;e=n; }
            errorSeconds=e; return b;
        }
        public void SetPaused(bool value)
        {
            if(Paused==value) return;
            if(value) pausedDsp=AudioSettings.dspTime;
            else originDsp+=AudioSettings.dspTime-pausedDsp;
            Paused=value;
        }
    }
}
