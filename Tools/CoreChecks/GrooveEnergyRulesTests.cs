using System;
using MidnightMusicRoom.Core;

public static class GrooveEnergyRulesTests
{
    static int assertions;
    static void Check(bool value, string label) { assertions++; if (!value) throw new Exception(label); }
    static void Throws(Action action, string label)
    {
        try { action(); } catch (ArgumentException) { assertions++; return; }
        throw new Exception("Expected rejection: " + label);
    }
    public static string RunAll()
    {
        assertions = 0;
        ResourceLifecycle(); SameBeatAllSources(); OutOfOrderBeatDeduplication(); FullRejectAndRefund();
        HurtAndReset(); CombatEndClearPreservesHistory(); StartAndHold(); DeadzoneAndTurnBoundary(); NetDisplacementAndTimeout();
        ShakeAndWall(); OffbeatCannotBecomeHeldReward(); IneligibleClearsOldIntent(); ForcedDodge();
        ExternalClockPause(); ReleaseAllowsNewStart(); ChangedIntentCannotClaimOldMovement(); ValidationAndResetClock();
        return "PASS: 17 groove resource/movement groups; " + assertions + " assertions.";
    }
    static void ResourceLifecycle()
    {
        var r = new GrooveEnergyRules(); Check(r.Capacity == 4 && r.Value == 0 && !r.Full, "Starts empty");
        Check(!r.TrySpendFull(), "Cannot spend partial");
        for (int i = 0; i < 4; i++) Check(r.TryGain(i, GrooveGainKind.Movement), "Gain " + i);
        Check(r.Full && r.Value == 4 && r.MovementGains == 4 && r.Gains == 4 && r.LastGainBeat == 3, "Full accounting");
        Check(r.TrySpendFull() && r.Value == 0 && r.Spends == 1 && !r.Full, "Full spend once");
        Check(!r.TrySpendFull(), "Cannot spend empty");
    }
    static void SameBeatAllSources()
    {
        var r = new GrooveEnergyRules(); Check(r.TryGain(8, GrooveGainKind.Movement), "Movement accepted");
        Check(!r.TryGain(8, GrooveGainKind.Hit) && !r.TryGain(8, GrooveGainKind.Dodge), "Hit/dodge same beat dedup");
        Check(r.Value == 1 && r.HitGains == 0 && r.DodgeGains == 0, "Rejected not counted");
        Check(r.TryGain(9, GrooveGainKind.Hit) && r.TryGain(10, GrooveGainKind.Dodge), "Next beats accepted");
        Check(r.HitGains == 1 && r.DodgeGains == 1 && r.Value == 3, "Separate sources counted");
    }
    static void OutOfOrderBeatDeduplication()
    {
        var r = new GrooveEnergyRules(); r.TryGain(10, GrooveGainKind.Hit);
        Check(r.TryGain(9, GrooveGainKind.Movement), "Delayed validated previous beat can gain");
        Check(!r.TryGain(10, GrooveGainKind.Dodge) && !r.TryGain(9, GrooveGainKind.Hit), "Old duplicate beats rejected");
        Check(r.LastGainBeat == 10 && r.Value == 2, "Latest beat does not rewind");
    }
    static void FullRejectAndRefund()
    {
        var r = new GrooveEnergyRules(); for (int i = 0; i < 4; i++) r.TryGain(i, GrooveGainKind.Hit);
        Check(!r.TryGain(4, GrooveGainKind.Dodge) && r.Gains == 4, "Full refuses gain without accounting");
        r.TrySpendFull(); r.Refund(2); Check(r.Value == 2 && !r.Full, "Partial refund");
        r.Refund(int.MaxValue); Check(r.Value == 4 && r.Full, "Refund cannot overflow cap");
        r.TrySpendFull(); Check(r.TryGain(4, GrooveGainKind.Dodge), "Failed full gain did not consume beat");
        r.Refund(0); Check(r.Value == 1 && r.Gains == 5 && r.Spends == 2, "Refund is not a new gain");
        Throws(() => r.Refund(-1), "Negative refund");
    }
    static void HurtAndReset()
    {
        var r = new GrooveEnergyRules(); r.Hurt(); Check(r.HurtLoss == 0 && r.Value == 0, "Empty hurt clamps");
        r.TryGain(5, GrooveGainKind.Hit); r.Hurt(); Check(r.Value == 0 && r.HurtLoss == 1, "Hurt loses one");
        Check(!r.TryGain(5, GrooveGainKind.Movement), "Hurt cannot reopen same beat");
        r.Reset(); Check(r.LastGainBeat == -1 && r.Gains == 0 && r.Spends == 0 && r.HurtLoss == 0, "Reset clears metrics");
        Check(r.TryGain(5, GrooveGainKind.Hit), "Reset clears beat ledger");
    }
    static void CombatEndClearPreservesHistory()
    {
        var r = new GrooveEnergyRules();
        r.TryGain(4, GrooveGainKind.Movement); r.TryGain(5, GrooveGainKind.Hit); r.Hurt();
        r.Clear();
        Check(r.Value == 0 && !r.Full, "Combat exit clears resource");
        Check(r.Gains == 2 && r.MovementGains == 1 && r.HitGains == 1 && r.HurtLoss == 1 && r.LastGainBeat == 5, "Combat exit preserves telemetry");
        Check(!r.TryGain(4, GrooveGainKind.Dodge) && !r.TryGain(5, GrooveGainKind.Movement), "Combat exit does not reopen historical beats");
        Check(r.TryGain(6, GrooveGainKind.Dodge) && r.Value == 1 && r.Gains == 3, "Fresh combat beat still earns");
        r.Reset(); Check(r.Gains == 0 && r.LastGainBeat == -1 && r.TryGain(4, GrooveGainKind.Hit), "Restart clears history separately");
    }
    static void StartAndHold()
    {
        var t = new GrooveMovementTracker(); Check(t.ObserveIntent(0, 0, true, true, 0, 1, 0, 0), "Beat start pending");
        Check(t.HasPending && t.PendingBeat == 0, "Pending introspection");
        Check(t.ObservePosition(.1, 0, .2, true) == null, "Too little movement");
        Check(t.ObservePosition(.2, 0, .36, true) == 0 && !t.HasPending, "Real movement verifies original beat");
        Check(t.ObservePosition(.21, 0, .5, true) == null, "One validation only");
        Check(!t.ObserveIntent(.6, 1, true, true, 0, 1, 0, 1), "Held W no repeat next beat");
        Check(t.ObservePosition(.7, 0, 2, true) == null && t.ValidatedMovements == 1, "Held W movement cannot farm");
    }
    static void DeadzoneAndTurnBoundary()
    {
        var t = new GrooveMovementTracker(); Check(!t.ObserveIntent(0, 0, true, true, .2, 0, 0, 0), "Deadzone inclusive");
        Check(t.ObserveIntent(.01, 0, true, true, .2001, 0, 0, 0), "Above deadzone starts");
        t.ObservePosition(.02, .4, 0, true);
        double a = 44 * Math.PI / 180;
        Check(!t.ObserveIntent(.1, 0, true, true, Math.Cos(a), Math.Sin(a), .4, 0), "44 degrees no new turn");
        a = 45 * Math.PI / 180;
        Check(t.ObserveIntent(.2, 0, true, true, Math.Cos(a), Math.Sin(a), .4, 0), "Cumulative 45 degrees from last intent triggers");
        Check(t.ObservePosition(.3, .7, .3, true) == 0, "Turn verifies net distance");
    }
    static void NetDisplacementAndTimeout()
    {
        var t = new GrooveMovementTracker(); t.ObserveIntent(1, 2, true, true, 1, 0, 2, 3);
        Check(t.ObservePosition(1.35, 2.35, 3, true) == 2, "Exact deadline and distance accepted");
        t.Reset(); t.ObserveIntent(1, 2, true, true, 1, 0, 2, 3);
        Check(t.ObservePosition(1.3501, 2.8, 3, true) == null && t.ExpiredIntents == 1, "Late displacement rejected");
        Check(!t.HasPending && t.ObservePosition(1.4, 4, 3, true) == null, "Expired cannot revive");
        t.Reset(); t.ObserveIntent(0, 0, true, true, 1, 1, 0, 0);
        Check(t.ObservePosition(.1, .25, .25, true) == 0, "Diagonal uses ground net distance");
    }
    static void ShakeAndWall()
    {
        var t = new GrooveMovementTracker(); t.ObserveIntent(0, 0, true, true, 1, 0, 0, 0);
        Check(t.ObservePosition(.05, .1, 0, true) == null, "Small A movement");
        t.ObserveIntent(.1, 0, true, true, -1, 0, .1, 0);
        Check(t.ObservePosition(.15, 0, 0, true) == null, "Small D return");
        t.ObserveIntent(.2, 0, true, true, 1, 0, 0, 0);
        Check(t.ObservePosition(.56, .1, 0, true) == null && t.ValidatedMovements == 0, "AD net shake earns nothing");
        t.Reset(); t.ObserveIntent(0, 0, true, true, 0, 1, 0, 0);
        for (int i = 1; i <= 5; i++) Check(t.ObservePosition(i * .1, 0, 0, true) == null, "Wall blocked " + i);
        Check(t.ExpiredIntents == 1 && t.ValidatedMovements == 0, "Wall never pays");
    }
    static void OffbeatCannotBecomeHeldReward()
    {
        var t = new GrooveMovementTracker(); Check(!t.ObserveIntent(0, 0, false, true, 0, 1, 0, 0), "Offbeat start refused");
        Check(!t.ObserveIntent(.2, 1, true, true, 0, 1, 0, .4), "Holding until beat is not new intent");
        Check(t.ObservePosition(.3, 0, 1, true) == null, "Offbeat movement no pending reward");
        Check(t.ObserveIntent(.6, 1, true, true, 1, 0, 0, 1), "New onbeat turn accepted");
        Check(t.ObservePosition(.8, .36, 1, true) == 1, "New turn can earn");
    }
    static void IneligibleClearsOldIntent()
    {
        var t = new GrooveMovementTracker(); t.ObserveIntent(0, 0, true, true, 0, 1, 0, 0);
        Check(t.ObservePosition(.1, 0, .4, false) == null && !t.HasPending, "Leaving combat cancels despite distance");
        Check(t.ObservePosition(.2, 0, 2, true) == null, "Reenter does not grant old movement");
        Check(t.ObserveIntent(.3, 1, true, true, 0, 1, 0, 2), "Fresh origin after reenter");
        Check(t.ObservePosition(.31, 0, 2.1, true) == null, "Precombat distance excluded");
        Check(t.ObservePosition(.5, 0, 2.36, true) == 1, "Fresh combat displacement earns");
        t.ObserveIntent(.6, 1, true, true, 1, 0, 0, 2.36);
        Check(!t.ObserveIntent(.61, 1, true, false, 1, 0, 1, 2.36) && !t.HasPending, "Intent ineligible also clears");
    }
    static void ForcedDodge()
    {
        var t = new GrooveMovementTracker(); Check(t.ForceIntent(0, 0, true, true, 0, 0), "Dodge pending");
        Check(t.PendingKind == GrooveGainKind.Dodge, "Dodge retained");
        Check(!t.ObserveIntent(.01, 0, true, true, 1, 0, 0, 0), "Input polling cannot overwrite dodge");
        Check(t.ObservePosition(.2, .4, 0, true) == 0 && t.ValidatedKind == GrooveGainKind.Dodge, "Actual dodge validates");
        Check(!t.ForceIntent(.3, 1, false, true, .4, 0), "Offbeat dodge not rewarded");
        t.ForceIntent(.6, 1, true, true, .4, 0);
        Check(t.ObservePosition(1, .4, 0, true) == null, "Blocked dodge expires");
        Throws(() => t.ForceIntent(1.1, 2, true, true, .4, 0, GrooveGainKind.Hit), "Hit is not forced movement");
    }
    static void ExternalClockPause()
    {
        var t = new GrooveMovementTracker(); t.ObserveIntent(5, 8, true, true, 1, 0, 0, 0);
        for (int i = 0; i < 20; i++) Check(t.ObservePosition(5, 0, 0, true) == null, "Frozen music tick " + i);
        Check(t.HasPending && t.ExpiredIntents == 0, "Pause consumes no deadline");
        Check(t.ObservePosition(5.3, .4, 0, true) == 8, "Resume with actual music delta");
    }
    static void ReleaseAllowsNewStart()
    {
        var t = new GrooveMovementTracker(); t.ObserveIntent(0, 0, true, true, 0, 1, 0, 0); t.ObservePosition(.1, 0, .4, true);
        Check(!t.ObserveIntent(.2, 0, false, true, 0, 0, 0, .4), "Zero input resets edge");
        Check(t.ObserveIntent(.6, 1, true, true, 0, 1, 0, .4), "Released W can deliberately restart");
        Check(t.ObservePosition(.8, 0, .8, true) == 1, "New start requires new distance");
    }
    static void ChangedIntentCannotClaimOldMovement()
    {
        var t = new GrooveMovementTracker(); t.ObserveIntent(0, 0, true, true, 1, 0, 0, 0);
        Check(!t.ObserveIntent(.1, 0, false, true, -1, 0, .1, 0), "Offbeat reversal cancels stale intention");
        Check(t.ObservePosition(.2, -.4, 0, true) == null, "Offbeat reversal cannot claim old beat");
        t.Reset(); t.ObserveIntent(0, 0, true, true, 1, 0, 0, 0);
        Check(!t.ObserveIntent(.36, 1, true, true, 1, 0, .4, 0) && t.ExpiredIntents == 1, "Intent polling expires old pending");
    }
    static void ValidationAndResetClock()
    {
        Throws(() => new GrooveMovementTracker(turnDegrees: 0), "Zero turn threshold");
        Throws(() => new GrooveMovementTracker(maxSeconds: double.NaN), "Invalid duration");
        var t = new GrooveMovementTracker(); t.ObserveIntent(1, 2, true, true, 1, 0, 0, 0);
        Throws(() => t.ObservePosition(.9, 0, 0, true), "Backwards clock");
        t.Reset(); Check(!t.HasPending && t.StartedIntents == 0 && t.ValidatedMovements == 0, "Tracker reset counters");
        Check(t.ObserveIntent(0, 0, true, true, 1, 0, 0, 0), "Reset accepts new clock origin");
        Throws(() => t.ObservePosition(.1, double.NaN, 0, true), "NaN position");
        var r = new GrooveEnergyRules(); Throws(() => r.TryGain(-1, GrooveGainKind.Hit), "Negative beat");
        Throws(() => r.TryGain(0, (GrooveGainKind)99), "Unknown kind");
    }
}
