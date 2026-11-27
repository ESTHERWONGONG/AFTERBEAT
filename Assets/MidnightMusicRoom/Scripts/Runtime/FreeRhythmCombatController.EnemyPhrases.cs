using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        [Header("Tutorial exit — optional future cinematic")]
        [Tooltip("Optional Timeline at the church doorway. Leave empty for a two-beat safe handoff.")]
        public PlayableDirector tutorialExitCinematic;
        public UnityEvent tutorialExitStarted = new UnityEvent();
        public UnityEvent tutorialExitFinished = new UnityEvent();
        public bool TutorialTransitionActive {get;private set;}
        public bool TutorialTransitionComplete {get;private set;}
        public int TutorialTransitionCount {get;private set;}
        double transitionEndsAt;
        bool cinematicWasPlaying;

        int RouteEnemyHealth(FreeEnemy enemy) => enemy.IsBoss ? 288 : enemy.DesignId == 1 ? 64 : 32;

        float StrikeRadius(FreeEnemy enemy)=>enemy.IsBoss?(enemy.HeavyStrike?2.8f:2.4f):(encounter!=null?1.35f:1.85f);

        float EnemyTelegraphProgress(FreeEnemy enemy)
        {
            if(!enemy.Telegraphing || enemy.ResolveBeat<0)return 0;
            double from=SongAt(Math.Max(0,enemy.TelegraphStartBeat)),to=SongAt(enemy.ResolveBeat);
            float p=Mathf.Clamp01((float)((Clock.AudioElapsed-from)/Math.Max(.001,to-from)));
            // An early loaded pose, readable hold, then fast delivery in the final part of the charge.
            if(enemy.HeavyStrike)p=p<.28f?Mathf.Lerp(0,.38f,p/.28f):p<.72f?.38f:Mathf.Lerp(.38f,1,(p-.72f)/.28f);
            return p;
        }

        void BeginTutorialTransition()
        {
            if(TutorialTransitionComplete||TutorialTransitionActive||!ExitReady||Rules.Dead)return;
            TutorialTransitionActive=true;TutorialTransitionCount++;
            ClearEcho();CancelAttackPipeline();requestedMove=Vector2.zero;ClearGrooveIntent();
            transitionEndsAt=Clock.AudioElapsed+musicTrack.Interval(Clock.CurrentBeat)*2;
            cinematicWasPlaying=false;
            if(tutorialExitCinematic!=null)
            {
                tutorialExitCinematic.timeUpdateMode=DirectorUpdateMode.UnscaledGameTime;
                tutorialExitCinematic.extrapolationMode=DirectorWrapMode.None;
                tutorialExitCinematic.time=0;tutorialExitCinematic.Play();cinematicWasPlaying=true;
                double duration=tutorialExitCinematic.duration;
                transitionEndsAt=Clock.AudioElapsed+(double.IsInfinity(duration)||double.IsNaN(duration)?30:Math.Min(120,Math.Max(1,duration+.2)));
            }
            tutorialExitStarted?.Invoke();GameplayEvent?.Invoke("TutorialTransitionStarted");
        }

        void TickTutorialTransition()
        {
            if(!TutorialTransitionActive)return;
            if(Rules.Dead||Rules.Won||!HasStarted){ResetTutorialTransition();return;}
            if(Paused)return;
            bool finished=Clock.AudioElapsed>=transitionEndsAt;
            if(cinematicWasPlaying&&tutorialExitCinematic!=null&&tutorialExitCinematic.state!=PlayState.Playing&&tutorialExitCinematic.time>.01)finished=true;
            if(finished)CompleteTutorialTransition();
        }

        // Future video/dialogue can call this once; the map and enemy wave remain controlled here.
        public void CompleteTutorialTransition()
        {
            if(!TutorialTransitionActive||Rules.Dead)return;
            if(tutorialExitCinematic!=null)tutorialExitCinematic.Stop();
            TutorialTransitionActive=false;TutorialTransitionComplete=true;cinematicWasPlaying=false;
            tutorialExitFinished?.Invoke();GameplayEvent?.Invoke("TutorialTransitionFinished");
        }

        void PauseTutorialTransition(bool paused)
        {
            if(!TutorialTransitionActive||!cinematicWasPlaying||tutorialExitCinematic==null)return;
            if(paused)tutorialExitCinematic.Pause();else tutorialExitCinematic.Resume();
        }

        void ResetTutorialTransition()
        {
            if(TutorialTransitionActive&&tutorialExitCinematic!=null)tutorialExitCinematic.Stop();
            TutorialTransitionActive=TutorialTransitionComplete=cinematicWasPlaying=false;
            TutorialTransitionCount=0;transitionEndsAt=0;
        }
    }
}
