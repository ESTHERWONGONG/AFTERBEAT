using System;
namespace MidnightMusicRoom.Core
{
    public static class PursuitKickTiming
    {
        public const double ContactSource=11.0/30.0, NativeDuration=1.5, HitHoldBudget=.07;
        public const double RecoverySeconds=NativeDuration-ContactSource+HitHoldBudget;
        public const float MaximumApproachMetres=.6f, ApproachSpeed=2.8f;
        public static double SourceTime(RhythmAttackPlan plan,double songTime,double releasedAt=-1)
        {
            if(songTime<plan.PursuitTakeoffSongTime)return 0;
            if(songTime<plan.ContactSongTime)return Math.Min(ContactSource,songTime-plan.PursuitTakeoffSongTime);
            double start=Math.Max(plan.ContactSongTime,releasedAt);
            // Quantized hitstop can release later than its nominal70ms budget (e.g.
            // 100ms at30fps). Match the actual held pose continuously to the fixed
            // scheduled end, as V29 does, instead of forcing skipped source at Finished.
            double progress=Math.Max(0,Math.Min(1,(songTime-start)/Math.Max(.000001,plan.EndSongTime-start)));
            return ContactSource+(NativeDuration-ContactSource)*progress;
        }
        public static float ApproachPosition(RhythmAttackPlan plan,double songTime)
        {
            return Math.Min(plan.PursuitApproachMetres,(float)(Math.Max(0,Math.Min(songTime,plan.PursuitTakeoffSongTime)-plan.PursuitApproachStartSongTime)*ApproachSpeed));
        }
    }
}
