using System;
using System.Collections.Generic;

namespace MidnightMusicRoom
{
    // Music-only policy. It observes judged combat; it never changes the combat rules or clock.
    public sealed class DynamicMusicState
    {
        struct Judgment { public double beat; public bool good; }
        readonly Queue<Judgment> recent=new Queue<Judgment>();
        readonly DynamicMusicArrangement config;
        public StoryArrangementStage Story { get; private set; }
        public MusicReward Rewards { get; private set; }
        public int GoodStreak { get; private set; }
        public int PerfectStreak { get; private set; }
        public int LastReleaseBar { get; private set; }=int.MinValue;
        public double LastJudgmentBeat { get; private set; }=-1000;
        int misses, lastBar=int.MinValue;
        double lastMiss=-1000;
        public DynamicMusicState(DynamicMusicArrangement settings){config=settings;}
        public void Reset(){Story=StoryArrangementStage.Silent;Rewards=MusicReward.None;GoodStreak=PerfectStreak=misses=0;recent.Clear();LastJudgmentBeat=lastMiss=-1000;LastReleaseBar=lastBar=int.MinValue;}
        public void Unlock(StoryArrangementStage stage){if(stage>Story)Story=stage;}
        public void Observe(double beat,bool good,bool perfect)
        {
            if(Story<StoryArrangementStage.Encounter)return;
            // Multiple failure notifications from one contact are one musical mistake.
            if(!good&&beat-lastMiss<.25)return;
            if(!good)lastMiss=beat;
            LastJudgmentBeat=beat;recent.Enqueue(new Judgment{beat=beat,good=good});Prune(beat);
            GoodStreak=good?GoodStreak+1:0;PerfectStreak=good&&perfect?PerfectStreak+1:0;
            if(!good)misses++;else if(GoodStreak>=config.woodblockStreak)misses=0;
            if(GoodStreak>=config.woodblockStreak)Rewards|=MusicReward.Woodblock;
            int successes=0;foreach(var j in recent)if(j.good)successes++;
            if(good&&recent.Count>=config.flourishMinimumJudgments&&(double)successes/recent.Count>=config.flourishRatio)Rewards|=MusicReward.Flourish;
            if(PerfectStreak>=config.guitarPerfectStreak)Rewards|=MusicReward.Guitar;
        }
        void Prune(double beat){while(recent.Count>0&&recent.Peek().beat<beat-config.rewardWindowBeats)recent.Dequeue();}
        public void OnBar(int bar,double beat)
        {
            if(bar==lastBar)return;lastBar=bar;Prune(beat);
            bool idle=beat-LastJudgmentBeat>=config.idleReleaseBeats;
            if(!idle&&misses<config.missesBeforeRelease)return;
            MusicReward remove=(Rewards&MusicReward.Guitar)!=0?MusicReward.Guitar:(Rewards&MusicReward.Flourish)!=0?MusicReward.Flourish:MusicReward.Woodblock;
            if((Rewards&remove)!=0){Rewards&=~remove;LastReleaseBar=bar;}
            if(idle){GoodStreak=PerfectStreak=0;}
            // Two mistakes start a gradual exit, one layer per bar, until good play returns.
        }
    }
}
