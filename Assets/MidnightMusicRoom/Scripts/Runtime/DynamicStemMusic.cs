using System;
using UnityEngine;

namespace MidnightMusicRoom
{
    [DisallowMultipleComponent]
    public sealed class DynamicStemMusic : MonoBehaviour
    {
        public bool Active { get; private set; }
        public bool IsPaused { get; private set; }
        public DynamicMusicState State { get; private set; }
        public DynamicMusicArrangement Arrangement { get; private set; }
        public AudioSource[] IntroSources { get; private set; }=Array.Empty<AudioSource>();
        public AudioSource[] LoopSources { get; private set; }=Array.Empty<AudioSource>();
        public StoryArrangementStage AppliedStory { get; private set; }
        public MusicReward AppliedRewards { get; private set; }
        public int LastTransitionBeat { get; private set; }=-1;
        public int CompletedLoops => Active?Math.Max(0,(int)((clock.AudioElapsed-loopAt)/LoopSeconds)):0;
        public double LoopSeconds { get; private set; }
        public double LoopEntrySeconds=>loopAt;
        public double ScheduledOrigin=>origin;
        public event Action<string> Transition;
        BeatClock clock;MusicTrack track;FreeRhythmCombatController game;
        double origin,loopAt,introDuration,pausedDsp,previousSong;
        int observedBar=-1;bool introPending,loopPending;
        float[] gains,targets;

        public void Bind(BeatClock sharedClock,FreeRhythmCombatController controller)
        {
            clock=sharedClock;
            if(game!=null)game.GameplayEvent-=OnGameplay;
            game=controller;if(game!=null)game.GameplayEvent+=OnGameplay;
        }
        public bool TryStart(MusicTrack music,double dspOrigin)
        {
            StopTransport();Arrangement=music.dynamicArrangement;
            if(Arrangement==null||!Arrangement.enabledForPlayback||clock==null)return false;
            if(!Arrangement.Validate(music,out string reason))
            {Debug.LogWarning("Dynamic music unavailable; using preserved full mix: "+reason);return false;}
            track=music;origin=dspOrigin;
            loopAt=track.BeatTime(track.loopEntryBeat)-track.loopFirstBeatOffsetSeconds;
            introDuration=Arrangement.stems[0].intro.samples/48000.0;
            LoopSeconds=Arrangement.stems[0].loop.samples/48000.0;
            State=new DynamicMusicState(Arrangement);State.Reset();
            AppliedStory=StoryArrangementStage.Silent;AppliedRewards=MusicReward.None;
            LastTransitionBeat=-1;observedBar=-1;previousSong=clock.AudioElapsed;IsPaused=false;
            int count=Arrangement.stems.Length;
            if(IntroSources.Length!=count){DestroySources();IntroSources=new AudioSource[count];LoopSources=new AudioSource[count];}
            gains=new float[count];targets=new float[count];
            for(int i=0;i<count;i++)
            {
                var stem=Arrangement.stems[i];
                if(!IntroSources[i])IntroSources[i]=Create(stem.id+"_Intro");
                if(!LoopSources[i])LoopSources[i]=Create(stem.id+"_Loop");
                SetSource(IntroSources[i],stem.intro,stem,false);
                SetSource(LoopSources[i],stem.loop,stem,true);
                // Silent stems run from the same origin. Unlocking only changes gain.
                IntroSources[i].PlayScheduled(origin);
                LoopSources[i].PlayScheduled(origin+loopAt);
            }
            Active=true;return true;
        }
        AudioSource Create(string id){var go=new GameObject("Stem_"+id);go.transform.SetParent(transform,false);return go.AddComponent<AudioSource>();}
        void SetSource(AudioSource source,AudioClip clip,MusicStem stem,bool looping)
        {source.Stop();source.playOnAwake=false;source.clip=clip;source.loop=looping;source.spatialBlend=0;source.pitch=1;source.dopplerLevel=0;source.priority=32;source.outputAudioMixerGroup=stem.output;source.volume=0;source.timeSamples=0;}
        void OnGameplay(string action)
        {
            if(!Active)return;
            switch(action)
            {
                case "Restart":
                    if(game!=null&&game.FirstDoorCheckpointUnlocked)State.Unlock(StoryArrangementStage.Courtyard);
                    else if(game!=null&&!game.GuidedLessonsActive)State.Unlock(StoryArrangementStage.Courtyard);
                    else State.Unlock(StoryArrangementStage.Landed); // First scene entry, before any lesson is completed.
                    break;
                case "LessonMovement":State.Unlock(StoryArrangementStage.Landed);break;
                case "LessonCombat":State.Unlock(StoryArrangementStage.RhythmLearned);break;
                case "TeachingDropCamera":case "EncounterTriggered":State.Unlock(StoryArrangementStage.Encounter);break;
                // Only this event is emitted after the real door is crossed. Movie completion is not entry.
                case "CloisterEntered":case "CheckpointRestored":State.Unlock(StoryArrangementStage.Courtyard);break;
                case "Miss":case "Hurt":case "BeatHitMiss":case "ParryMiss":case "EchoMiss":ObserveJudgment(false,false);break;
            }
        }
        public void ObserveJudgment(bool onBeat,bool perfect)
        {
            if(!Active||IsPaused)return;
            double beat=(clock.AudioElapsed-track.firstBeatOffsetSeconds)/track.Interval(0);
            State.Observe(beat,onBeat,perfect);
        }
        void LateUpdate()
        {
            if(!Active||IsPaused||clock==null||clock.Paused)return;
            double song=clock.AudioElapsed;
            int beat=Math.Max(-1,(int)Math.Floor((song-track.firstBeatOffsetSeconds)/track.Interval(0)));
            int bar=beat<0?-1:beat/track.beatsPerBar;
            if(bar>observedBar)
            {
                observedBar=bar;State.OnBar(bar,bar*track.beatsPerBar);
                AppliedStory=State.Story;AppliedRewards=State.Rewards;LastTransitionBeat=bar*track.beatsPerBar;
                for(int i=0;i<targets.Length;i++)
                {
                    var s=Arrangement.stems[i];
                    targets[i]=s.reward!=MusicReward.None?((AppliedRewards&s.reward)!=0?1:0):(AppliedStory>=s.storyStage?1:0);
                }
                Transition?.Invoke("Bar:"+LastTransitionBeat+":"+AppliedStory+":"+AppliedRewards);
            }
            float dt=(float)Math.Max(0,song-previousSong);previousSong=song;
            float tail=song<loopAt?1:Mathf.Clamp01((float)((introDuration-song)/(introDuration-loopAt)));
            for(int i=0;i<gains.Length;i++)
            {
                float beats=targets[i]>gains[i]?Arrangement.fadeInBeats:Arrangement.fadeOutBeats;
                gains[i]=Mathf.MoveTowards(gains[i],targets[i],dt/(float)(Math.Max(.05,beats)*track.Interval(0)));
                float volume=gains[i]*Arrangement.masterGain*Arrangement.stems[i].gain;
                IntroSources[i].volume=volume*tail;LoopSources[i].volume=volume;
            }
        }
        public float Gain(int index)=>gains!=null&&index>=0&&index<gains.Length?gains[index]:0;
        public void PauseTransport(bool value)
        {
            if(!Active||IsPaused==value)return;
            double now=AudioSettings.dspTime;
            if(value)
            {
                pausedDsp=now;introPending=now<origin;loopPending=now<origin+loopAt;
                for(int i=0;i<IntroSources.Length;i++)
                {if(introPending)IntroSources[i].Stop();else IntroSources[i].Pause();if(loopPending)LoopSources[i].Stop();else LoopSources[i].Pause();}
            }
            else
            {
                origin+=now-pausedDsp;
                for(int i=0;i<IntroSources.Length;i++)
                {if(introPending)IntroSources[i].PlayScheduled(origin);else IntroSources[i].UnPause();if(loopPending)LoopSources[i].PlayScheduled(origin+loopAt);else LoopSources[i].UnPause();}
            }
            IsPaused=value;
        }
        public void StopTransport(){foreach(var s in IntroSources)if(s)s.Stop();foreach(var s in LoopSources)if(s)s.Stop();Active=false;IsPaused=false;}
        void DestroySources(){foreach(var s in IntroSources)if(s)Destroy(s.gameObject);foreach(var s in LoopSources)if(s)Destroy(s.gameObject);}
        void OnDestroy(){if(game!=null)game.GameplayEvent-=OnGameplay;StopTransport();}
    }
}
