using System;
namespace MidnightMusicRoom
{
    /// <summary>Shared positive musical phase for every native Cross Jumps Rotation actor.</summary>
    public static class CrossGuardMotionClock
    {
        public const int DefaultBeatsPerCycle = 4;
        public static double FromClock(BeatClock clock, double fallbackSeconds)
        {
            if (clock != null && clock.IsRunning)
                return clock.CurrentBeat < 0 ? 0 : clock.CurrentBeat + (double)clock.Phase;
            return ResolveBeats(double.NaN, fallbackSeconds);
        }
        public static double ResolveBeats(double suppliedBeatPosition, double fallbackSeconds, float fallbackBpm = 100)
        {
            if (!double.IsNaN(suppliedBeatPosition) && !double.IsInfinity(suppliedBeatPosition)) return suppliedBeatPosition;
            return Math.Max(0, fallbackSeconds) * Math.Max(1, fallbackBpm) / 60.0;
        }
        public static float SourceTime(double beatPosition, float clipSeconds, float beatsPerCycle = DefaultBeatsPerCycle)
        {
            if (clipSeconds <= 0 || float.IsNaN(clipSeconds) || float.IsInfinity(clipSeconds)) return 0;
            double beats = Math.Max(1, beatsPerCycle);
            double position = ResolveBeats(beatPosition, 0);
            double phase = position / beats;
            phase -= Math.Floor(phase);
            return (float)(phase * clipSeconds);
        }
    }
}
