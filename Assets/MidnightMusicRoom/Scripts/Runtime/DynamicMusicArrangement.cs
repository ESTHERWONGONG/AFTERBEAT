using System;
using UnityEngine;
using UnityEngine.Audio;

namespace MidnightMusicRoom
{
    public enum StoryArrangementStage { Silent, Landed, RhythmLearned, Encounter, Courtyard }
    [Flags] public enum MusicReward { None=0, Woodblock=1, Flourish=2, Guitar=4 }
    [Serializable] public sealed class MusicStem
    {
        public string id;
        public AudioClip intro, loop;
        public AudioMixerGroup output;
        [Range(0,1)] public float gain=1;
        public StoryArrangementStage storyStage;
        public MusicReward reward;
    }
    [CreateAssetMenu(menuName="Midnight Music Room/Dynamic Music Arrangement")]
    public sealed class DynamicMusicArrangement : ScriptableObject
    {
        [Tooltip("Disable to use the preserved master + continuation playback on the next restart.")]
        public bool enabledForPlayback=true;
        public MusicStem[] stems=Array.Empty<MusicStem>();
        [Range(0,1)] public float masterGain=.45f;
        [Min(.05f)] public float fadeInBeats=1, fadeOutBeats=2;
        [Min(1)] public int woodblockStreak=3, flourishMinimumJudgments=4, guitarPerfectStreak=6;
        [Range(.5f,1)] public float flourishRatio=.7f;
        [Min(4)] public int rewardWindowBeats=8, idleReleaseBeats=8;
        [Min(2)] public int missesBeforeRelease=2;
        public bool Validate(MusicTrack track,out string reason)
        {
            reason=null;
            if(stems==null||stems.Length!=10){reason="Ten independent stems required";return false;}
            int introSamples=-1,loopSamples=-1;
            var ids=new System.Collections.Generic.HashSet<string>();
            var groups=new System.Collections.Generic.HashSet<AudioMixerGroup>();
            foreach(var stem in stems)
            {
                if(stem==null||stem.intro==null||stem.loop==null||stem.output==null||!ids.Add(stem.id)||!groups.Add(stem.output))
                {reason="Missing/duplicate stem or mixer group";return false;}
                if(introSamples<0){introSamples=stem.intro.samples;loopSamples=stem.loop.samples;}
                if(stem.intro.samples!=introSamples||stem.loop.samples!=loopSamples||stem.intro.frequency!=48000||stem.loop.frequency!=48000||stem.intro.channels!=2||stem.loop.channels!=2)
                {reason="All stems must share exact stereo sample boundaries";return false;}
                if(stem.intro.loadState==AudioDataLoadState.Failed||stem.loop.loadState==AudioDataLoadState.Failed)
                {reason="Stem loading failed";return false;}
            }
            double bars=loopSamples/48000.0/(track.beatsPerBar*60.0/track.bpm);
            double entry=track.BeatTime(track.loopEntryBeat)-track.loopFirstBeatOffsetSeconds;
            if(Math.Abs(bars-Math.Round(bars))>1e-6||entry<=0||entry>=introSamples/48000.0)
            {reason="Loop must contain complete bars and overlap the complete intro tail";return false;}
            return true;
        }
    }
}
