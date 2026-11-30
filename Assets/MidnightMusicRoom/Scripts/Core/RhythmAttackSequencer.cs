using System;
using System.Collections.Generic;

namespace MidnightMusicRoom.Core
{
    public enum RhythmAttackKind { Light, Heavy }
    public enum RhythmAttackVariant { Standard, PursuitKick }
    public enum RhythmAttackEventKind { Started, Contact, Finished, Cancelled }
    public enum RhythmAttackRequestStatus { Started, Buffered, BufferFull, ChargeLocked }

    /// <summary>A single visual action, with accuracy captured when its input arrived.</summary>
    public sealed class RhythmAttackPlan
    {
        public long Id { get; internal set; }
        public RhythmAttackKind Kind { get; internal set; }
        public int SequenceStep { get; internal set; }
        public string Phrase { get; internal set; } = "";
        public int PhraseLength => Phrase.Length;
        public bool Finisher { get; internal set; }
        public double InputSongTime { get; internal set; }
        public double StartSongTime { get; internal set; }
        public double ContactSongTime { get; internal set; }
        public double EndSongTime { get; internal set; }
        public int ContactBeat { get; internal set; }
        public int InputBeat { get; internal set; }
        public double InputErrorSeconds { get; internal set; }
        public bool OnBeat { get; internal set; }
        public bool Perfect { get; internal set; }
        public bool ContactOccurred { get; internal set; }
        public bool DirectLight { get; internal set; }
        public RhythmAttackVariant Variant { get; internal set; }
        public double PursuitApproachStartSongTime { get; internal set; }
        public double PursuitTakeoffSongTime { get; internal set; }
        public float PursuitApproachMetres { get; internal set; }
    }

    public readonly struct RhythmAttackEvent
    {
        public readonly RhythmAttackEventKind Kind;
        public readonly RhythmAttackPlan Plan;
        public readonly double SongTime;
        public RhythmAttackEvent(RhythmAttackEventKind kind, RhythmAttackPlan plan, double songTime)
        { Kind = kind; Plan = plan; SongTime = songTime; }
    }

    public readonly struct RhythmAttackRequestResult
    {
        public readonly RhythmAttackRequestStatus Status;
        public readonly IReadOnlyList<RhythmAttackEvent> Events;
        public RhythmAttackPlan RequestedPlan { get; }
        public bool Accepted => Status == RhythmAttackRequestStatus.Started || Status == RhythmAttackRequestStatus.Buffered;
        public bool Buffered => Status == RhythmAttackRequestStatus.Buffered;
        public RhythmAttackRequestResult(RhythmAttackRequestStatus status, IReadOnlyList<RhythmAttackEvent> events, RhythmAttackPlan requestedPlan = null)
        { Status = status; Events = events; RequestedPlan = requestedPlan; }
    }

    /// <summary>
    /// Pure musical action scheduling. It never queries a target or applies damage. The supplied
    /// song clock must freeze on pause. The beat provider must be finite, strictly increasing and
    /// support indices beyond the current song position (MusicTrack extrapolates its final interval).
    /// </summary>
    public sealed class RhythmAttackSequencer
    {
        const double Epsilon = 1e-8;
        readonly Func<int, double> beatTime;
        readonly int firstBeat;
        RhythmAttackPlan pending;
        long nextId;
        int lightPrefix;
        string groundPrefix = "";
        int lastContactBeat;
        int lastDirectRhythmBeat=-1;
        double now;

        public RhythmAttackPlan Active { get; private set; }
        public bool HasBuffered => pending != null;
        public HeavyChargeGate HeavyCharge { get; set; }
        public bool ReferenceBeatDurations { get; set; }
        public void DiscardBuffered()
        {
            if (pending != null && pending.Kind == RhythmAttackKind.Heavy) HeavyCharge?.Release(pending.Id);
            pending = null;
        }
        public RhythmAttackKind? BufferedKind => pending != null ? (RhythmAttackKind?)pending.Kind : null;
        public double LateContactGraceSeconds { get; set; } = .06;
        public double OnBeatWindowSeconds { get; set; } = .12;
        public double PerfectWindowSeconds { get; set; } = .06;
        public double RecoveryBeats { get; set; } = .25;
        public double HeavyRecoveryBeats { get; set; } = 1.5;
        // Opt-in per motion profile. Keep a complete native recovery while reserving the
        // next beat's light preparation; legacy/Flying Kick profiles retain zero defaults.
        public double HeavyMinimumRecoverySeconds { get; set; }
        public double HeavyNextLightReserveSeconds { get; set; }
        public double MinimumWindupSeconds { get; set; }
        // Opt-in for responsive boxing. Accuracy stays on the input; physical contact
        // follows the existing short punch, independently of the next musical beat.
        public double DirectLightContactSeconds { get; set; }
        public double DirectLightRecoverySeconds { get; set; } = .24;
        public double DirectLightBufferSeconds { get; set; } = .08;
        public double DirectLightLinkRecoverySeconds { get; set; } = .08;
        // Generic legacy profiles retain their timing; the current charged Martelo profile opts into zero extra lead.
        public double HeavyMinimumWindupSeconds { get; set; }
        public int HeavyLeadBeats { get; set; } = 1;
        public double Progress => Active == null ? 0 : Ratio(now, Active.StartSongTime, Active.EndSongTime);
        public double ContactProgress => Active == null ? 0 : Ratio(now, Active.StartSongTime, Active.ContactSongTime);
        public double RecoveryProgress => Active == null || !Active.ContactOccurred ? 0 :
            Ratio(now, Active.ContactSongTime, Active.EndSongTime);

        public RhythmAttackSequencer(Func<int, double> beatTime, int firstBeat = 0)
        {
            this.beatTime = beatTime ?? throw new ArgumentNullException(nameof(beatTime));
            if (firstBeat < 0) throw new ArgumentOutOfRangeException(nameof(firstBeat));
            this.firstBeat = firstBeat;
            TimeOf(firstBeat);
            IntervalAfter(firstBeat);
            Reset();
        }

        public RhythmAttackRequestResult Request(RhythmAttackKind kind, double songTime)
        {
            if (kind != RhythmAttackKind.Light && kind != RhythmAttackKind.Heavy)
                throw new ArgumentOutOfRangeException(nameof(kind));
            // Refused P must not alter the prefix, pending action, or settle contacts through this input.
            if (kind == RhythmAttackKind.Heavy && HeavyCharge != null && !HeavyCharge.CanReserve)
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.ChargeLocked, Array.Empty<RhythmAttackEvent>());
            SetNow(songTime);
            ValidateSettings();
            var events = new List<RhythmAttackEvent>(6);
            Advance(events);
            // A confirmed direct punch may hand over its remaining recovery to the next O.
            // Never cut the wind-up, duplicate a contact, or bank a second early press.
            if (kind == RhythmAttackKind.Light && DirectLightContactSeconds > 0 &&
                pending == null && Active != null && Active.DirectLight && Active.ContactOccurred)
            {
                double linkAt = Active.ContactSongTime + DirectLightLinkRecoverySeconds;
                if (songTime + Epsilon >= linkAt)
                {
                    Active.EndSongTime = songTime;
                    events.Add(new RhythmAttackEvent(RhythmAttackEventKind.Finished, Active, songTime));
                    Active = null;
                }
                else
                {
                    // A post-contact press can wait through at most the short impact hold.
                    // This uses the same single-slot buffer, with no pre-contact mash banking.
                    Active.EndSongTime = Math.Min(Active.EndSongTime, linkAt);
                }
            }
            if (Active != null && pending != null)
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.BufferFull, events);
            // Do not bank an early mash for a punch half a second later. Retain a small
            // intentional link buffer at the end of the current native recovery.
            if(kind==RhythmAttackKind.Light&&DirectLightContactSeconds>0&&Active!=null&&
                songTime<Active.EndSongTime-DirectLightBufferSeconds-Epsilon)
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.BufferFull,events);

            Surround(songTime, out int previous, out int next);
            int judgedBeat = previous >= firstBeat && songTime - TimeOf(previous) <= TimeOf(next) - songTime ? previous : next;
            double error = songTime - TimeOf(judgedBeat);
            var request = new RhythmAttackPlan
            {
                Id = ++nextId, Kind = kind, InputSongTime = songTime,
                InputBeat = judgedBeat, InputErrorSeconds = error,
                OnBeat = Math.Abs(error) <= OnBeatWindowSeconds + Epsilon,
                Perfect = Math.Abs(error) <= PerfectWindowSeconds + Epsilon
            };
            if(kind==RhythmAttackKind.Light&&DirectLightContactSeconds>0)
            {
                request.DirectLight=true;
                // Multiple physical punches are possible, but a musical beat can only
                // reward one accepted light input. Rapid mashing cannot farm precision.
                if(request.OnBeat&&judgedBeat<=lastDirectRhythmBeat)request.OnBeat=request.Perfect=false;
                if(request.OnBeat)lastDirectRhythmBeat=judgedBeat;
            }
            if (kind == RhythmAttackKind.Heavy && HeavyCharge != null && !HeavyCharge.TryReserve(request.Id))
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.ChargeLocked, events);
            if (Active != null)
            {
                pending = request;
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.Buffered, events, request);
            }
            Begin(request, songTime, true, events);
            Advance(events); // A first light inside late grace can contact immediately.
            return new RhythmAttackRequestResult(RhythmAttackRequestStatus.Started, events, request);
        }

        public IReadOnlyList<RhythmAttackEvent> Tick(double songTime)
        {
            SetNow(songTime);
            ValidateSettings();
            var events = new List<RhythmAttackEvent>(6);
            Advance(events);
            return events;
        }

        /// <summary>
        /// Input-priority cancellation: un-emitted contacts are cancelled, even if this frame is late.
        /// Already emitted contacts remain history; the caller must never roll their damage back.
        /// </summary>
        public IReadOnlyList<RhythmAttackEvent> Cancel(double songTime)
        {
            SetNow(songTime);
            var events = new List<RhythmAttackEvent>(1);
            if (Active != null) events.Add(new RhythmAttackEvent(RhythmAttackEventKind.Cancelled, Active, songTime));
            Active = null;
            DiscardBuffered();
            HeavyCharge?.Reset();
            lightPrefix = 0; groundPrefix = "";
            return events;
        }

        public void Reset(double songTime = 0)
        {
            if (!Finite(songTime)) throw new ArgumentOutOfRangeException(nameof(songTime));
            Active = pending = null;
            HeavyCharge?.Reset();
            lightPrefix = 0; groundPrefix = "";
            lastContactBeat = lastDirectRhythmBeat = -1;
            nextId = 0;
            now = songTime;
        }

        // Promotion is permitted only at a real Started event before any contact was emitted.
        // A long hitch may already have settled the standard P; it cannot be rewritten afterward.
        public bool TryConfigurePursuit(long planId, double songTime, float approachMetres)
        {
            var plan = Active;
            if (plan == null || plan.Id != planId || plan.Kind != RhythmAttackKind.Heavy ||
                plan.ContactOccurred || plan.Finisher || plan.SequenceStep != 1 ||
                plan.Variant != RhythmAttackVariant.Standard) return false;
            if (!Finite(songTime) || float.IsNaN(approachMetres) || float.IsInfinity(approachMetres) ||
                approachMetres < 0 || approachMetres > PursuitKickTiming.MaximumApproachMetres) return false;
            double earliest = Math.Max(plan.StartSongTime, songTime) +
                approachMetres / PursuitKickTiming.ApproachSpeed + PursuitKickTiming.ContactSource;
            int beat = plan.ContactBeat;
            while (TimeOf(beat) < earliest - Epsilon) beat = checked(beat + 1);
            plan.ContactBeat = beat;
            plan.ContactSongTime = TimeOf(beat);
            plan.EndSongTime = plan.ContactSongTime + PursuitKickTiming.RecoverySeconds;
            plan.PursuitTakeoffSongTime = plan.ContactSongTime - PursuitKickTiming.ContactSource;
            plan.PursuitApproachStartSongTime = plan.PursuitTakeoffSongTime - approachMetres / PursuitKickTiming.ApproachSpeed;
            plan.PursuitApproachMetres = approachMetres;
            plan.Variant = RhythmAttackVariant.PursuitKick;
            return true;
        }

        void Begin(RhythmAttackPlan plan, double start, bool idleStart, List<RhythmAttackEvent> events)
        {
            if (lastContactBeat >= firstBeat && start > TimeOf(checked(lastContactBeat + 2)) + Epsilon)
            { lightPrefix = 0; groundPrefix = ""; }
            if (ReferenceBeatDurations)
            {
                string token=plan.Kind==RhythmAttackKind.Light?"O":"P";
                string nextPhrase=groundPrefix+token;
                if(nextPhrase!="O"&&nextPhrase!="OO"&&nextPhrase!="OOO"&&nextPhrase!="OOP"&&nextPhrase!="OP"&&nextPhrase!="OPP"&&nextPhrase!="P"&&nextPhrase!="PP"&&nextPhrase!="PPP")nextPhrase=token;
                plan.Phrase=nextPhrase;plan.SequenceStep=nextPhrase.Length;plan.Finisher=nextPhrase.Length==3;
                groundPrefix=plan.Finisher?"":nextPhrase;lightPrefix=0;
            }
            else if (plan.Kind == RhythmAttackKind.Light)
            {
                plan.SequenceStep = lightPrefix + 1;
                plan.Finisher = lightPrefix == 2;
                lightPrefix = plan.Finisher ? 0 : lightPrefix + 1;
            }
            else
            {
                plan.SequenceStep = lightPrefix == 2 ? 3 : 1;
                plan.Finisher = lightPrefix == 2;
                lightPrefix = 0;
            }

            Surround(start, out int previous, out int next);
            // Late grace is only for a fresh idle start, never a buffered link on the same beat.
            double minimumWindup=plan.Kind==RhythmAttackKind.Heavy?Math.Max(MinimumWindupSeconds,HeavyMinimumWindupSeconds):MinimumWindupSeconds;
            bool late = !ReferenceBeatDurations && minimumWindup <= Epsilon && idleStart && previous >= firstBeat && previous > lastContactBeat &&
                start - TimeOf(previous) <= LateContactGraceSeconds + Epsilon;
            int lightCandidate = late ? previous : next;
            if (lightCandidate <= lastContactBeat) lightCandidate = checked(lastContactBeat + 1);
            plan.StartSongTime = start;
            if(string.IsNullOrEmpty(plan.Phrase)) plan.Phrase = plan.SequenceStep == 3 ? (plan.Kind == RhythmAttackKind.Heavy ? "OOP" : "OOO") : plan.SequenceStep == 2 ? "OO" : plan.Kind == RhythmAttackKind.Heavy ? "P" : "O";
            if(plan.DirectLight)
            {
                plan.ContactBeat=plan.InputBeat;
                plan.ContactSongTime=start+DirectLightContactSeconds;
                plan.EndSongTime=plan.ContactSongTime+DirectLightRecoverySeconds;
                Active=plan;events.Add(new RhythmAttackEvent(RhythmAttackEventKind.Started,plan,start));
                return;
            }
            plan.ContactBeat = ReferenceBeatDurations
                ? checked(Math.Max(Math.Max(firstBeat, previous), plan.InputBeat) + (plan.Kind == RhythmAttackKind.Heavy ? 2 : 1))
                : checked(lightCandidate + (plan.Kind == RhythmAttackKind.Heavy ? HeavyLeadBeats : 0));
            if (TimeOf(plan.ContactBeat) < start + minimumWindup - Epsilon)
            {
                double earliest = start + minimumWindup;
                Surround(earliest, out int minimumPrevious, out int minimumNext);
                plan.ContactBeat = minimumPrevious >= firstBeat && TimeOf(minimumPrevious) >= earliest - Epsilon
                    ? minimumPrevious : minimumNext;
            }
            plan.ContactSongTime = late && plan.Kind == RhythmAttackKind.Light ? start : TimeOf(plan.ContactBeat);
            double interval = IntervalAfter(plan.ContactBeat);
            double recovery = interval * (plan.Kind == RhythmAttackKind.Heavy ? HeavyRecoveryBeats : RecoveryBeats);
            if (plan.Kind == RhythmAttackKind.Heavy)
            {
                if (HeavyNextLightReserveSeconds > 0)
                    recovery = Math.Min(recovery, interval - HeavyNextLightReserveSeconds);
                // At fast tempos, native landing wins over a one-beat link. Never truncate
                // the source clip or schedule the next action before this motion has ended.
                recovery = Math.Max(HeavyMinimumRecoverySeconds, recovery);
            }
            plan.EndSongTime = plan.ContactSongTime + recovery;
            Active = plan;
            events.Add(new RhythmAttackEvent(RhythmAttackEventKind.Started, plan, start));
        }

        void Advance(List<RhythmAttackEvent> events)
        {
            // There can only be one active and one buffered action. Each iteration consumes a
            // contact or finishes an action, so a large clock step cannot create an infinite loop.
            while (Active != null)
            {
                if (!Active.ContactOccurred)
                {
                    if (now + Epsilon < Active.ContactSongTime) return;
                    Active.ContactOccurred = true;
                    lastContactBeat = Active.ContactBeat;
                    events.Add(new RhythmAttackEvent(RhythmAttackEventKind.Contact, Active, Active.ContactSongTime));
                }
                if (now + Epsilon < Active.EndSongTime) return;
                var completed = Active;
                events.Add(new RhythmAttackEvent(RhythmAttackEventKind.Finished, completed, completed.EndSongTime));
                Active = null;
                if (pending == null) return;
                var next = pending;
                pending = null;
                Begin(next, completed.EndSongTime, false, events);
            }
        }

        void Surround(double time, out int previous, out int next)
        {
            if (time < TimeOf(firstBeat) - Epsilon) { previous = firstBeat - 1; next = firstBeat; return; }
            int low = firstBeat, high = checked(firstBeat + 1);
            long width = 1;
            while (TimeOf(high) <= time + Epsilon)
            {
                low = high;
                width *= 2;
                if ((long)firstBeat + width > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(time));
                high = firstBeat + (int)width;
            }
            while ((long)high - low > 1)
            {
                int middle = low + (high - low) / 2;
                if (TimeOf(middle) <= time + Epsilon) low = middle; else high = middle;
            }
            previous = low; next = high;
            if (TimeOf(next) <= TimeOf(previous)) throw new ArgumentException("Beat timeline must increase.");
        }

        double TimeOf(int beat)
        {
            double time = beatTime(beat);
            if (!Finite(time)) throw new ArgumentException("Beat times must be finite.");
            return time;
        }

        double IntervalAfter(int beat)
        {
            double interval = TimeOf(checked(beat + 1)) - TimeOf(beat);
            if (interval <= Epsilon) throw new ArgumentException("Beat timeline must strictly increase.");
            return interval;
        }

        void SetNow(double songTime)
        {
            if (!Finite(songTime) || songTime + Epsilon < now)
                throw new ArgumentOutOfRangeException(nameof(songTime), "Reset before rewinding the song clock.");
            now = songTime;
        }

        void ValidateSettings()
        {
            if (!Finite(DirectLightLinkRecoverySeconds)||DirectLightLinkRecoverySeconds<0||DirectLightLinkRecoverySeconds>DirectLightRecoverySeconds||
                !Finite(DirectLightContactSeconds)||DirectLightContactSeconds<0||!Finite(DirectLightRecoverySeconds)||DirectLightRecoverySeconds<=0||
                !Finite(DirectLightBufferSeconds)||DirectLightBufferSeconds<0||DirectLightBufferSeconds>DirectLightRecoverySeconds||
                !Finite(LateContactGraceSeconds) || LateContactGraceSeconds < 0 ||
                !Finite(OnBeatWindowSeconds) || OnBeatWindowSeconds <= 0 ||
                !Finite(PerfectWindowSeconds) || PerfectWindowSeconds <= 0 || PerfectWindowSeconds > OnBeatWindowSeconds ||
                !Finite(RecoveryBeats) || RecoveryBeats <= 0 || !Finite(HeavyRecoveryBeats) || HeavyRecoveryBeats <= 0 || !Finite(HeavyMinimumRecoverySeconds) || HeavyMinimumRecoverySeconds < 0 || !Finite(HeavyNextLightReserveSeconds) || HeavyNextLightReserveSeconds < 0 || (HeavyNextLightReserveSeconds > 0 && HeavyMinimumRecoverySeconds <= 0) || !Finite(MinimumWindupSeconds) || MinimumWindupSeconds < 0 || !Finite(HeavyMinimumWindupSeconds) || HeavyMinimumWindupSeconds < 0 || HeavyLeadBeats < 0)
                throw new InvalidOperationException("Timing windows and recovery must be finite and positive.");
        }

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        static double Ratio(double time, double start, double end) => end <= start + Epsilon ? 1 :
            Math.Max(0, Math.Min(1, (time - start) / (end - start)));
    }
}
