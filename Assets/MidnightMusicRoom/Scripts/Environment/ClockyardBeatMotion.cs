using System;
using UnityEngine;

namespace MidnightMusicRoom
{
    // One sampled presentation clock. It reads the same DSP origin/beat map as combat; no Time.time oscillator.
    public sealed class ClockyardBeatMotion
    {
        readonly FreeRhythmCombatController game;
        readonly BeatClock clock;
        CombatImpactPresentation impact;
        bool held;
        double resumeAt=double.NegativeInfinity,lastAudio=double.NegativeInfinity;
        public float Beat {get;private set;}
        public float Phase {get;private set;}
        public bool Downbeat {get;private set;}
        public float Degrees {get;private set;}=4;
        public int Combo {get;private set;}
        public float ResumeBlend {get;private set;}=1;
        public bool Resumed {get;private set;}
        public bool Running {get;private set;}
        public static float AmplitudeForCombo(int combo)=>combo>=15?12:combo>=10?10:combo>=5?7:4;
        public ClockyardBeatMotion(BeatClock source,FreeRhythmCombatController owner=null){clock=source;game=owner;}
        public void Reset(){Beat=Phase=0;Degrees=4;Combo=0;Downbeat=Running=held=Resumed=false;ResumeBlend=1;resumeAt=lastAudio=double.NegativeInfinity;}
        public bool Sample()
        {
            Resumed=false;
            if(clock==null||!clock.IsRunning||clock.CurrentBeat<0){Running=false;return false;}
            double audio=clock.AudioElapsed;
            if(audio<lastAudio-1e-6)Reset();
            lastAudio=audio;
            if(clock.Paused||(game&&(!game.HasStarted||game.Paused||game.TutorialWorldFrozen||game.Rules.Dead||game.Rules.Won)))
            {held=true;return false;}
            if(held){held=false;resumeAt=audio;Resumed=true;}
            ResumeBlend=double.IsNegativeInfinity(resumeAt)?1:Mathf.SmoothStep(0,1,(float)((audio-resumeAt)/.25));
            int beat=clock.CurrentBeat;
            Phase=Mathf.Clamp01((float)((audio-clock.Track.BeatTime(beat))/Math.Max(.001,clock.Track.Interval(beat))));
            Beat=beat+Phase;Downbeat=beat%4==0;Running=true;
            if(!impact&&game)impact=game.GetComponentInChildren<CombatImpactPresentation>(true);
            Combo=impact?impact.ComboCount:0;Degrees=AmplitudeForCombo(Combo);
            return true;
        }
    }
}
