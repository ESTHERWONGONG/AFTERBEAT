using UnityEngine;

namespace MidnightMusicRoom
{
    [CreateAssetMenu(menuName="Midnight Music Room/Music Track")]
    public class MusicTrack : ScriptableObject
    {
        public AudioClip clip;
        [Tooltip("Optional V43 stems. Legacy master and continuation remain the fallback.")]
        public DynamicMusicArrangement dynamicArrangement;
        [Tooltip("Optional accompaniment after the full song. The first audible beat meets loopEntryBeat.")]
        public AudioClip loopClip;
        [Min(4)] public int loopEntryBeat = 108;
        [Min(0)] public float loopFirstBeatOffsetSeconds;
        [Tooltip("Loop this background clip. Use complete bars at the configured constant BPM.")]
        public bool loop;
        [Min(20)] public float bpm = 100;
        [Range(1,12)] public int beatsPerBar = 4;
        [Tooltip("Seconds from audio start to the FIRST audible downbeat.")]
        [Min(0)] public float firstBeatOffsetSeconds;
        [Range(.01f,.25f)] public float timingWindowSeconds = .12f;
        [Range(0,1)] public float musicGain = .5f;
        [Tooltip("Optional per-beat timestamps relative to audio start. Overrides constant BPM; strictly ascending.")]
        public float[] beatTimesSeconds = new float[0];
        public double BeatTime(int beat)
        {
            if (beatTimesSeconds != null && beatTimesSeconds.Length > 1)
            {
                if (beat < 0) return beatTimesSeconds[0] + beat * Interval(0);
                if (beat < beatTimesSeconds.Length) return beatTimesSeconds[beat];
                int last = beatTimesSeconds.Length - 1;
                return beatTimesSeconds[last] + (beat-last)*Interval(last-1);
            }
            return firstBeatOffsetSeconds + beat * (60.0 / Mathf.Max(20,bpm));
        }
        public double Interval(int beat)
        {
            if (beatTimesSeconds != null && beatTimesSeconds.Length > 1)
            {
                int i = Mathf.Clamp(beat,0,beatTimesSeconds.Length-2);
                return Mathf.Max(.1f,beatTimesSeconds[i+1]-beatTimesSeconds[i]);
            }
            return 60.0 / Mathf.Max(20,bpm);
        }
        public bool Validate(out string error)
        {
            error=null;
            if(beatsPerBar!=4){error="This prototype currently uses 4/4. Keep beatsPerBar at 4.";return false;}
            if(float.IsNaN(bpm)||float.IsInfinity(bpm)||bpm<20||bpm>300||firstBeatOffsetSeconds<0||float.IsNaN(firstBeatOffsetSeconds)||float.IsInfinity(firstBeatOffsetSeconds))
            {error="Use a finite BPM between 20 and 300 and a non-negative first beat offset.";return false;}
            if(clip==null && (firstBeatOffsetSeconds!=0 || (beatTimesSeconds!=null&&beatTimesSeconds.Length>0)))
            {error="Custom offsets and beat maps require an audio clip; placeholder music uses the configured constant BPM.";return false;}
            double shortest=60.0/bpm;
            if (beatTimesSeconds != null)
                for(int i=0;i<beatTimesSeconds.Length;i++)
                {
                    if(float.IsNaN(beatTimesSeconds[i])||float.IsInfinity(beatTimesSeconds[i])||beatTimesSeconds[i]<0 || (i>0 && beatTimesSeconds[i]-beatTimesSeconds[i-1]<.1f))
                    { error="Beat times must be finite, non-negative and at least 0.1 seconds apart."; return false; }
                    if(i>0)shortest=System.Math.Min(shortest,beatTimesSeconds[i]-beatTimesSeconds[i-1]);
                }
            if(float.IsNaN(timingWindowSeconds)||float.IsInfinity(timingWindowSeconds)||timingWindowSeconds<=0||timingWindowSeconds>=shortest*.5)
            {error="Timing window must be positive and less than half the shortest beat interval.";return false;}
            if (loopClip != null)
            {
                if (clip == null || loop || loopClip == clip || loopEntryBeat < 4 || loopEntryBeat % beatsPerBar != 0 ||
                    float.IsNaN(loopFirstBeatOffsetSeconds) || float.IsInfinity(loopFirstBeatOffsetSeconds) ||
                    loopFirstBeatOffsetSeconds < 0 || loopFirstBeatOffsetSeconds >= loopClip.length ||
                    BeatTime(loopEntryBeat) - loopFirstBeatOffsetSeconds <= 0)
                { error="Full-song continuation needs separate audio, a bar boundary, and a valid first-beat offset."; return false; }
                if (beatTimesSeconds != null && beatTimesSeconds.Length > 0)
                { error="Full-song continuation currently requires a constant tempo."; return false; }
                double barSeconds = beatsPerBar * 60.0 / bpm;
                double loopBars = loopClip.length / barSeconds;
                if (System.Math.Abs(loopBars - System.Math.Round(loopBars)) * barSeconds > .002)
                { error="The continuation clip must contain complete bars to preserve the DSP beat grid."; return false; }
            }
            return true;
        }
    }
}
