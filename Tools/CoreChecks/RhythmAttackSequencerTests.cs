using System;
using System.Collections.Generic;
using System.Linq;
using MidnightMusicRoom.Core;

public static class RhythmAttackSequencerTests
{
    static int assertions;
    static void Check(bool value, string label) { assertions++; if (!value) throw new Exception(label); }
    static void Near(double actual, double expected, string label) { Check(Math.Abs(actual - expected) < 1e-7, label + ": " + actual); }
    static int Count(IReadOnlyList<RhythmAttackEvent> events, RhythmAttackEventKind kind) => events.Count(e => e.Kind == kind);
    // Most existing scheduling cases use the legacy short recovery explicitly.
    static RhythmAttackSequencer New() => new RhythmAttackSequencer(i => i * .6) { HeavyRecoveryBeats=.25 };
    static void Throws(Action action, string label)
    {
        try { action(); } catch (ArgumentException) { assertions++; return; }
        throw new Exception("Expected argument rejection: " + label);
    }

    public static string RunAll()
    {
        assertions = 0;
        OffbeatAndSingleContact();
        LateGraceBoundary();
        HeavyAndRecovery();
        FlyingKickRecoveryPreservesContactAndBuffer();
        SingleBufferRetainsOriginalInput();
        OffbeatLLL();
        OffbeatLLH();
        SequenceTimeout();
        HeavyRestartsPrefix();
        LargeTickOrdersEvents();
        CancelBeforeAndAfterContact();
        CancelOverdueBeforeTick();
        ExternalPauseAndReset();
        OffsetAndVariableTempo();
        InputAndTimelineValidation();
        NoNearestBeatGlobalLock();
        FastTempoDoesNotDoubleContact();
        MinimumWindupPreservesAnimation();
        return "PASS: 18 rhythm action scheduler groups; " + assertions + " assertions.";
    }

    static void OffbeatAndSingleContact()
    {
        var s = New(); var r = s.Request(RhythmAttackKind.Light, .25);
        Check(r.Accepted && !r.Buffered, "Offbeat starts");
        Check(Count(r.Events, RhythmAttackEventKind.Started) == 1 && Count(r.Events, RhythmAttackEventKind.Contact) == 0, "Windup before contact");
        Check(!s.Active.OnBeat && !s.Active.Perfect, "Offbeat rating retained");
        Near(s.Active.ContactSongTime, .6, "Upcoming contact");
        Check(s.Tick(.599).Count == 0, "Not early");
        var e = s.Tick(.6); Check(Count(e, RhythmAttackEventKind.Contact) == 1, "Contact once");
        Check(s.Tick(.6).Count == 0, "Repeat tick no duplicate");
        Near(s.ContactProgress, 1, "At contact");
        Check(Count(s.Tick(.75), RhythmAttackEventKind.Finished) == 1 && s.Active == null, "Recovery ends");
    }
    static void LateGraceBoundary()
    {
        var s = New(); var r = s.Request(RhythmAttackKind.Light, .06);
        Check(Count(r.Events, RhythmAttackEventKind.Contact) == 1, "60ms late contact immediate");
        Near(s.Active.ContactSongTime, .06, "Late contact is actual now, not past beat");
        Check(s.Active.Perfect && s.Active.OnBeat, "Grace accuracy");
        var t = New(); var x = t.Request(RhythmAttackKind.Light, .0602);
        Check(Count(x.Events, RhythmAttackEventKind.Contact) == 0, "Outside grace waits");
        Near(t.Active.ContactSongTime, .6, "Outside grace next beat");
        Check(t.Active.OnBeat && !t.Active.Perfect, "Input rating separate from contact");
    }
    static void HeavyAndRecovery()
    {
        var s = New(); s.Request(RhythmAttackKind.Heavy, .25);
        Near(s.Active.ContactSongTime, 1.2, "Heavy adds one candidate beat");
        Near(s.Active.EndSongTime, 1.35, "Quarter beat recovery");
        Check(s.Tick(.6).Count == 0, "Heavy does not contact at light time");
        Check(Count(s.Tick(1.2), RhythmAttackEventKind.Contact) == 1, "Heavy contact");
        Near(s.RecoveryProgress, 0, "Recovery begins");
        s.Tick(1.275); Near(s.RecoveryProgress, .5, "Recovery normalized");
        Check(s.Active.Kind == RhythmAttackKind.Heavy && s.Active.SequenceStep == 1 && !s.Active.Finisher, "Standalone heavy not finisher");
    }
    static void FlyingKickRecoveryPreservesContactAndBuffer()
    {
        var s = new RhythmAttackSequencer(i => i*.6);
        s.Request(RhythmAttackKind.Heavy,.25);
        Near(s.Active.ContactSongTime,1.2,"Flying kick retains the two-beat contact");
        Near(s.Active.EndSongTime,2.1,"Flying kick has 1.5 beats to land");
        Check(Count(s.Tick(1.2),RhythmAttackEventKind.Contact)==1,"Flying kick contact exactly once");
        var queued=s.Request(RhythmAttackKind.Light,1.4);
        Check(queued.Accepted&&queued.Buffered,"Light can queue during flight recovery");
        Check(s.Tick(2.099).Count==0&&s.Active.Kind==RhythmAttackKind.Heavy,"Heavy cannot finish before landing duration");
        var events=s.Tick(2.1);
        Check(events.Select(e=>e.Kind).SequenceEqual(new[]{RhythmAttackEventKind.Finished,RhythmAttackEventKind.Started}),"Buffered light starts after complete flight recovery");
        Near(s.Active.StartSongTime,2.1,"Buffered light starts on landing completion");
        Near(s.Active.ContactSongTime,2.4,"Next light still contacts on beat");
        Near(s.Active.EndSongTime,2.55,"Light retains quarter-beat recovery");
        var invalid=new RhythmAttackSequencer(i=>i*.6){HeavyRecoveryBeats=0};bool rejected=false;
        try{invalid.Request(RhythmAttackKind.Heavy,.25);}catch(InvalidOperationException){rejected=true;}
        Check(rejected,"Nonpositive heavy recovery is rejected");
    }
    static void SingleBufferRetainsOriginalInput()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .25);
        var queued = s.Request(RhythmAttackKind.Heavy, .50);
        Check(queued.Accepted && queued.Buffered && s.HasBuffered, "One buffered");
        var full = s.Request(RhythmAttackKind.Light, .55);
        Check(!full.Accepted && full.Status == RhythmAttackRequestStatus.BufferFull, "No overwrite");
        Check(s.BufferedKind == RhythmAttackKind.Heavy, "First intent retained");
        var events = s.Tick(.75);
        Check(events.Select(e => e.Kind).SequenceEqual(new[] { RhythmAttackEventKind.Contact, RhythmAttackEventKind.Finished, RhythmAttackEventKind.Started }), "Old contact, finish, next start");
        Near(s.Active.InputSongTime, .5, "Original input time"); Near(s.Active.InputErrorSeconds, -.1, "Original accuracy");
        Check(s.Active.OnBeat && !s.Active.Perfect, "Contact scheduling does not make every input perfect");
        Near(s.Active.StartSongTime, .75, "Buffer starts after recovery"); Near(s.Active.ContactSongTime, 1.8, "Heavy two-beat followup");
    }
    static void OffbeatLLL()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Request(RhythmAttackKind.Light, .4); s.Tick(.75);
        Check(s.Active.SequenceStep == 2, "LL step2");
        s.Request(RhythmAttackKind.Light, 1.0); s.Tick(1.35);
        Check(s.Active.SequenceStep == 3 && s.Active.Finisher, "LLL finisher despite offbeat input");
        Check(!s.Active.OnBeat && !s.Active.Perfect, "Offbeat finisher still low rating");
        Near(s.Active.ContactSongTime, 1.8, "LLL contacts one beat apart");
        s.Tick(1.95); s.Request(RhythmAttackKind.Light, 2.0);
        Check(s.Active.SequenceStep == 1 && !s.Active.Finisher, "Completed phrase restarts");
    }
    static void OffbeatLLH()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Request(RhythmAttackKind.Light, .4); s.Tick(.75);
        s.Request(RhythmAttackKind.Heavy, 1.0); s.Tick(1.35);
        Check(s.Active.SequenceStep == 3 && s.Active.Finisher && s.Active.Kind == RhythmAttackKind.Heavy, "LLH finisher");
        Near(s.Active.ContactSongTime, 2.4, "LLH heavy two beats after second contact");
        Check(!s.Active.OnBeat, "Combo independent of perfect inputs and spatial hit results");
    }
    static void SequenceTimeout()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Tick(.75); s.Request(RhythmAttackKind.Light, 1.8);
        Check(s.Active.SequenceStep == 2, "Exactly two beats still continues");
        var t = New(); t.Request(RhythmAttackKind.Light, .2); t.Tick(.75); t.Request(RhythmAttackKind.Light, 1.8002);
        Check(t.Active.SequenceStep == 1, "More than two beats resets");
    }
    static void HeavyRestartsPrefix()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Request(RhythmAttackKind.Heavy, .4); s.Tick(.75);
        Check(s.Active.SequenceStep == 1 && !s.Active.Finisher, "LH not LLH");
        s.Request(RhythmAttackKind.Light, 1.0); s.Tick(1.95);
        Check(s.Active.SequenceStep == 1, "Light after standalone heavy restarts");
    }
    static void LargeTickOrdersEvents()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Request(RhythmAttackKind.Heavy, .4);
        var e = s.Tick(100);
        Check(e.Count == 5, "Large tick consumes only active plus buffered");
        Check(e.Select(x => x.Kind).SequenceEqual(new[] { RhythmAttackEventKind.Contact, RhythmAttackEventKind.Finished, RhythmAttackEventKind.Started, RhythmAttackEventKind.Contact, RhythmAttackEventKind.Finished }), "Chronological event kinds");
        for (int i = 1; i < e.Count; i++) Check(e[i].SongTime >= e[i - 1].SongTime, "Chronological event times");
        Check(s.Active == null && !s.HasBuffered && s.Tick(100).Count == 0, "No repeated catch-up hits");
    }
    static void CancelBeforeAndAfterContact()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Request(RhythmAttackKind.Heavy, .3);
        var e = s.Cancel(.5);
        Check(e.Count == 1 && e[0].Kind == RhythmAttackEventKind.Cancelled && !e[0].Plan.ContactOccurred, "Cancel windup");
        Check(s.Active == null && !s.HasBuffered && s.Tick(4).Count == 0, "No ghost buffered attack");
        s.Request(RhythmAttackKind.Light, 4.1); Check(s.Active.SequenceStep == 1, "Cancel clears phrase");
        var t = New(); t.Request(RhythmAttackKind.Light, .2); var hit = t.Tick(.6); var cancel = t.Cancel(.61);
        Check(Count(hit, RhythmAttackEventKind.Contact) == 1 && cancel[0].Plan.ContactOccurred, "Committed contact not rolled back");
        Check(t.Tick(5).Count == 0, "No extra hit after contact cancellation");
    }
    static void CancelOverdueBeforeTick()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); var e = s.Cancel(.7);
        Check(Count(e, RhythmAttackEventKind.Contact) == 0 && e.Count == 1, "Input-priority cancel prevents un-emitted overdue contact");
        Check(s.Tick(1).Count == 0, "Cancelled overdue contact stays gone");
    }
    static void ExternalPauseAndReset()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .2); s.Tick(.3); double progress = s.Progress;
        for (int i = 0; i < 20; i++) { Check(s.Tick(.3).Count == 0, "Paused no event"); Near(s.Progress, progress, "Paused progress unchanged"); }
        Throws(() => s.Tick(.2), "Clock rewind requires reset");
        s.Reset(-.15); Check(s.Active == null && !s.HasBuffered && s.Tick(-.14).Count == 0, "Scheduled audio lead supported after reset");
        var r = s.Request(RhythmAttackKind.Light, .03); Check(r.Accepted && s.Active.SequenceStep == 1, "Reset fresh phrase");
    }
    static void OffsetAndVariableTempo()
    {
        double[] beat = { .25, .85, 1.35, 2.15, 2.55 };
        Func<int, double> timeline = i => i < beat.Length ? beat[i] : beat[4] + (i - 4) * .4;
        var s = new RhythmAttackSequencer(timeline, 2); s.Request(RhythmAttackKind.Light, .3);
        Near(s.Active.ContactSongTime, 1.35, "First allowed beat and offset"); Near(s.Active.EndSongTime, 1.55, "Variable recovery interval");
        s.Request(RhythmAttackKind.Heavy, 1.5); s.Tick(1.55);
        Near(s.Active.ContactSongTime, 2.55, "Heavy uses beat provider, not assumed BPM"); Near(s.Active.EndSongTime, 3.15, "Heavy recovery uses the post-contact variable interval");
        Near(s.Active.InputErrorSeconds, .15, "Original variable timeline rating");
    }
    static void InputAndTimelineValidation()
    {
        Throws(() => new RhythmAttackSequencer(null), "Null timeline");
        Throws(() => new RhythmAttackSequencer(i => double.NaN), "NaN timeline");
        Throws(() => new RhythmAttackSequencer(i => -i), "Descending timeline");
        var s = New(); Throws(() => s.Request((RhythmAttackKind)7, .2), "Invalid attack");
        Throws(() => s.Tick(double.NaN), "NaN clock"); Throws(() => s.Reset(double.PositiveInfinity), "Infinite reset");
        Check(s.Active == null && !s.HasBuffered, "Bad requests no state");
    }
    static void NoNearestBeatGlobalLock()
    {
        var s = New(); s.Request(RhythmAttackKind.Light, .55); s.Tick(.75);
        var r = s.Request(RhythmAttackKind.Light, .76);
        Check(r.Accepted && Count(r.Events, RhythmAttackEventKind.Started) == 1, "Input not blocked by a nearest-beat counter");
        Check(!s.Active.OnBeat && s.Active.SequenceStep == 2, "Late offbeat still advances executed sequence");
    }
    static void FastTempoDoesNotDoubleContact()
    {
        var s = new RhythmAttackSequencer(i => i * .2);
        var first = s.Request(RhythmAttackKind.Light, 0); s.Request(RhythmAttackKind.Light, .01); s.Tick(.05);
        Near(s.Active.ContactSongTime, .2, "Buffered link cannot exploit late grace at same beat");
        s.Request(RhythmAttackKind.Light, .051); s.Tick(.25);
        Near(s.Active.ContactSongTime, .4, "Third contact has own beat");
        Check(s.Active.Finisher && Count(first.Events, RhythmAttackEventKind.Contact) == 1, "Fast tempo phrase");
    }
    static void MinimumWindupPreservesAnimation()
    {
        var s=New();s.MinimumWindupSeconds=.12;
        var r=s.Request(RhythmAttackKind.Light,.03);
        Check(Count(r.Events,RhythmAttackEventKind.Contact)==0,"On-beat light keeps a visible windup");
        Check(s.Active.OnBeat&&s.Active.Perfect,"Input accuracy survives future contact scheduling");
        Near(s.Active.ContactSongTime,.6,"On-beat first light contacts next beat");
        var early=New();early.MinimumWindupSeconds=.12;early.Request(RhythmAttackKind.Light,.55);
        Near(early.Active.ContactSongTime,1.2,"Very short pre-beat input does not snap to contact pose");
        Check(early.Active.Perfect,"Early input retains its accuracy rating");
        var fast=new RhythmAttackSequencer(i=>i*.2){MinimumWindupSeconds=.12};
        fast.Request(RhythmAttackKind.Light,.19);
        Near(fast.Active.ContactSongTime,.4,"Minimum windup works at a faster tempo");
        Check(Count(fast.Tick(.4),RhythmAttackEventKind.Contact)==1,"Deferred contact is emitted once");
    }
}
