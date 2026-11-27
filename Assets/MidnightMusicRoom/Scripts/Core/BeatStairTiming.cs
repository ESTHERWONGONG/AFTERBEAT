using System;
namespace MidnightMusicRoom.Core
{
    /// <summary>Pure timing and trajectory math; song seconds are supplied by the existing DSP transport.</summary>
    public static class BeatStairTiming
    {
        public static double BeatPosition(double song,double bpm,double offset,float[] times)
        {
            if(times==null||times.Length<2)return (song-offset)/(60/Math.Max(20,bpm));
            if(song<times[0])return (song-times[0])/Math.Max(.1,times[1]-times[0]);
            int last=times.Length-1;
            if(song>=times[last])return last+(song-times[last])/Math.Max(.1,times[last]-times[last-1]);
            int lo=0,hi=last;
            while(hi-lo>1){int m=(lo+hi)/2;if(times[m]<=song)lo=m;else hi=m;}
            return lo+(song-times[lo])/Math.Max(.1,times[hi]-times[lo]);
        }
        public static bool Schedule(double song,double beatPosition,Func<int,double> beatTime,double window,out double launch,out double land)
            =>ScheduleAccent(song,beatPosition,beatTime,window,1,0,out launch,out land);
        public static int NextAccent(double beatPosition,int stride,int phase)
        {
            stride=Math.Max(1,stride);phase=((phase%stride)+stride)%stride;
            return Math.Max(phase,(int)Math.Ceiling((beatPosition-phase-1e-6)/stride)*stride+phase);
        }
        public struct Cue
        {
            public int beat;public double at,previous,window;public bool accepts;
            // Signed travel: exact overlap occurs only at the musical target; acceptance colour uses the wider real input window.
            public double RingDistance(double song)=>Math.Max(-.18,Math.Min(1,(at-song)/Math.Max(.001,at-previous)));
        }
        public static Cue ReadCue(double song,double beatPosition,Func<int,double> beatTime,double window,int stride,int phase)
        {
            stride=Math.Max(1,stride);phase=((phase%stride)+stride)%stride;
            int next=NextAccent(beatPosition,stride,phase),last=next-stride;
            int chosen=last>=0&&Math.Abs(song-beatTime(last))<=window+1e-6?last:next;
            double at=beatTime(chosen),previous=chosen>=stride?beatTime(chosen-stride):at-stride*(beatTime(chosen+1)-at);
            return new Cue{beat=chosen,at=at,previous=previous,window=window,accepts=Math.Abs(song-at)<=window+1e-6};
        }
        public static bool ScheduleAccent(double song,double beatPosition,Func<int,double> beatTime,double window,int stride,int phase,out double launch,out double land)
        {
            launch=land=0;
            if(double.IsNaN(song)||double.IsInfinity(song)||double.IsNaN(beatPosition)||double.IsInfinity(beatPosition)||beatTime==null||window<=0)return false;
            var cue=ReadCue(song,beatPosition,beatTime,window,stride,phase);
            double interval=beatTime(cue.beat+1)-cue.at;
            if(interval<=0||double.IsNaN(interval)||double.IsInfinity(interval)||!cue.accepts)return false;
            launch=Math.Max(song,cue.at);land=beatTime(cue.beat+1);return land>launch;
        }
        public static double Surface(double baseY,double beatPosition,double amplitude)=>baseY+amplitude*.5*(1+Math.Cos(beatPosition*2*Math.PI));
        public static double Arc(double from,double to,double u,double height)
        {u=Math.Max(0,Math.Min(1,u));return from+(to-from)*u+4*height*u*(1-u);}
    }
}
