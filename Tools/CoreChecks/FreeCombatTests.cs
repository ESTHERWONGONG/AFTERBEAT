using System;
using MidnightMusicRoom.Core;

internal static class FreeCombatTests
{
    private static int assertions;
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new Exception("Free combat: " + message); }

    private static void TimingAndOrdinaryAttacks()
    {
        var game = new FreeCombatRules();
        Check(game.Health == 10 && game.MaxHealth == 10 && !game.Dead && !game.Won, "Fresh player state differs from 10 HP.");
        Check(game.OnBeatWindow == .12 && game.PerfectWindow == .06, "Default timing windows changed.");
        foreach (double error in new[] { -.12, -.06, 0, .06, .12 })
        {
            game.Reset();
            AttackOutcome hit = game.Attack(0, error, true);
            Check(hit.Accepted && hit.Hit && hit.OnBeat && hit.Damage == 2, "A timing boundary rejected a valid on-beat hit.");
            Check(hit.Perfect == (Math.Abs(error) <= .06), "Perfect judgement is incorrect at a boundary.");
            Check(hit.ComboStep == 1 && !hit.Finisher && game.TotalHits == 1 && game.OnBeatHits == 1, "First timed hit did not start a chain.");
        }
        foreach (double error in new[] { -.120001, .120001, -.3, .3 })
        {
            game.Reset();
            AttackOutcome hit = game.Attack(0, error, true);
            Check(hit.Accepted && hit.Hit && !hit.OnBeat && !hit.Perfect && hit.Damage == 1, "Off-beat basic attack was blocked or got bonus damage.");
            Check(hit.ComboStep == 0 && !hit.Finisher && game.TotalHits == 1 && game.OnBeatHits == 0, "Off-beat hit incorrectly built a chain.");
        }
        game.Reset();
        Check(!game.Attack(0, .060001, true).Perfect, "A good hit just outside the perfect window was perfect.");
    }

    private static void RepeatingThreeHitPhrases()
    {
        var game = new FreeCombatRules();
        for (int beat = 0; beat < 6; beat++)
        {
            AttackOutcome hit = game.Attack(beat, beat % 2 == 0 ? -.04 : .09, true);
            int step = beat % 3 + 1;
            Check(hit.Accepted && hit.ComboStep == step && game.ComboStep == step, "Three-hit phrase did not advance or wrap.");
            Check(hit.Finisher == (step == 3) && hit.Damage == (step == 3 ? 3 : 2), "Finisher did not occupy exactly the third hit.");
            Check(game.BestChain == beat + 1 && game.TotalHits == beat + 1 && game.OnBeatHits == beat + 1,
                "Longer successful chain statistics were lost when the three-hit phrase wrapped.");
        }
    }

    private static void MissesAndTimingBreaks()
    {
        var game = new FreeCombatRules();
        game.Attack(0, 0, true); game.Attack(1, 0, true);
        AttackOutcome miss = game.Attack(2, 0, false);
        Check(miss.Accepted && !miss.Hit && miss.OnBeat && miss.Perfect && miss.Damage == 0 && !miss.Finisher, "An on-beat empty swing dealt damage or finished a phrase.");
        Check(game.ComboStep == 0 && game.TotalHits == 2 && game.OnBeatHits == 2 && game.BestChain == 2, "An empty swing advanced hit statistics.");
        Check(game.Attack(3, 0, true).ComboStep == 1, "The next hit after a miss inherited a previous phrase.");
        AttackOutcome ordinary = game.Attack(4, .2, true);
        Check(ordinary.Damage == 1 && game.ComboStep == 0, "An off-beat hit did not clear the active phrase.");
        Check(game.Attack(5, 0, true).ComboStep == 1, "A timed hit did not restart after an ordinary hit.");
        Check(game.Attack(7, 0, true).ComboStep == 1, "Skipping an attack beat preserved a consecutive-hit phrase.");
        Check(game.BestChain == 2, "An interrupted chain inflated the best chain.");
    }

    private static void RepeatedAndOldInputs()
    {
        var game = new FreeCombatRules();
        game.Attack(4, -.1, true);
        AttackOutcome duplicate = game.Attack(4, .1, false);
        Check(!duplicate.Accepted && !duplicate.Hit && duplicate.Damage == 0, "A second input on the same beat was accepted.");
        Check(game.ComboStep == 1 && game.TotalHits == 1, "A rejected repeat consumed or reset the valid hit.");
        Check(!game.Attack(3, 0, true).Accepted && game.TotalHits == 1, "A stale attack mutated the run.");
        Check(game.Attack(5, 0, true).ComboStep == 2, "Rejected repeat/stale input broke valid consecutive hits.");
        game.Reset();
        game.Attack(0, 0, false);
        Check(!game.Attack(0, 0, true).Accepted && game.TotalHits == 0, "An empty swing allowed a retry on the same beat.");
        Check(game.Attack(1, 0, true).ComboStep == 1, "Missing did not release the following beat.");
    }

    private static void HurtDeathAndVictory()
    {
        var game = new FreeCombatRules();
        game.Attack(0, 0, true); game.Attack(1, 0, true);
        game.Hurt(0);
        Check(game.Health == 10 && game.ComboStep == 2, "Zero damage changed health or broke a chain.");
        game.Hurt(2);
        Check(game.Health == 8 && game.ComboStep == 0 && game.BestChain == 2, "Damage failed to clear the active chain while preserving history.");
        Check(game.Attack(2, 0, true).ComboStep == 1, "Hurt chain did not restart on the next attack.");
        game.Hurt(int.MaxValue);
        Check(game.Health == 0 && game.Dead && !game.Won, "Lethal overkill did not clamp to zero HP.");
        int before = game.TotalHits;
        Check(!game.Attack(3, 0, true).Accepted && game.TotalHits == before, "Dead player still attacked.");
        game.MarkWon();
        Check(!game.Won, "Dead run was changed to victory.");
        game.Reset(); game.Attack(0, 0, true); game.MarkWon();
        Check(game.Won && !game.Dead && game.Health == 10, "Winning did not preserve a living player.");
        game.Hurt(2);
        Check(game.Health == 10 && !game.Attack(1, 0, true).Accepted && game.TotalHits == 1, "Finished run kept taking damage or attacking.");
        bool rejected = false;
        try { new FreeCombatRules().Hurt(-1); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "Negative damage could heal the player.");
    }

    private static void ResetAndInvalidClockInputs()
    {
        var game = new FreeCombatRules();
        game.Attack(10, 0, true); game.Hurt(3); game.MarkWon(); game.Reset();
        Check(game.Health == 10 && !game.Won && !game.Dead && game.ComboStep == 0 && game.BestChain == 0 && game.OnBeatHits == 0 && game.TotalHits == 0,
            "Reset retained health, end state or previous statistics.");
        Check(!game.Attack(-1, 0, true).Accepted, "Count-in/negative beat accepted an attack.");
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Check(!game.Attack(0, invalid, true).Accepted && game.TotalHits == 0, "Invalid clock value mutated the run.");
        Check(game.Attack(0, 0, true).Accepted, "Rejected clock values or reset consumed the first valid beat.");
        var nearLimit = new FreeCombatRules();
        Check(nearLimit.Attack(int.MaxValue - 1, 0, true).ComboStep == 1 && nearLimit.Attack(int.MaxValue, 0, true).ComboStep == 2,
            "Large beat indices broke continuity arithmetic.");
        bool rejected = false;
        try { new FreeCombatRules(.04, .06); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "A perfect window larger than the accepted timing window was allowed.");
    }

    private static void SequencedContactScoring()
    {
        var game = new FreeCombatRules();
        var first = game.ResolveSequencedAttack(1, false, true, true, true, false);
        var second = game.ResolveSequencedAttack(2, false, false, false, true, false);
        var heavy = game.ResolveSequencedAttack(3, true, true, true, true, true);
        Check(first.Damage == 2 && second.Damage == 1 && heavy.Damage == 5,
            "Timed light / ordinary light / timed heavy finisher damage differs.");
        Check(second.ComboStep == 2 && heavy.ComboStep == 3 && heavy.Finisher,
            "Off-beat input erased an action phrase owned by the sequencer.");
        Check(game.TotalHits == 3 && game.OnBeatHits == 2 && game.BestChain == 1,
            "Action phrase and rhythm accuracy statistics were conflated.");
        var miss = game.ResolveSequencedAttack(3, true, true, true, false, true);
        Check(miss.Accepted && !miss.Hit && !miss.Finisher && miss.Damage == 0 && game.TotalHits == 3,
            "A missed heavy finisher awarded damage or hit statistics.");
        Check(!game.ResolveSequencedAttack(4, true, true, true, true, true).Accepted,
            "An invalid action step was scored.");
        game.Hurt(10);
        Check(!game.ResolveSequencedAttack(1, false, true, true, true, false).Accepted && game.TotalHits == 3,
            "A contact after death changed scoring.");
        game.Reset(); game.MarkWon();
        Check(!game.ResolveSequencedAttack(1, false, true, true, true, false).Accepted && game.TotalHits == 0,
            "A contact after victory changed scoring.");
    }

    public static void Run()
    {
        TimingAndOrdinaryAttacks(); RepeatingThreeHitPhrases(); MissesAndTimingBreaks();
        RepeatedAndOldInputs(); HurtDeathAndVictory(); ResetAndInvalidClockInputs(); SequencedContactScoring();
        Console.WriteLine("PASS: 7 free-rhythm combat test groups; " + assertions + " assertions.");
    }
}
