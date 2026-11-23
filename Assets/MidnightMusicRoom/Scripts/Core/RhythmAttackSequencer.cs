using System;
using System.Collections.Generic;

namespace MidnightMusicRoom.Core
{
    public enum RhythmAttackKind { Light, Heavy }
    public enum RhythmAttackEventKind { Started, Contact, Finished, Cancelled }
    public enum RhythmAttackRequestStatus { Started, Buffered, BufferFull }

    /// <summary>A single visual action, with accuracy captured when its input arrived.</summary>
    public sealed class RhythmAttackPlan
    {
        public long Id { get; internal set; }
        public RhythmAttackKind Kind { get; internal set; }
        public int SequenceStep { get; internal set; }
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
        public bool Accepted => Status != RhythmAttackRequestStatus.BufferFull;
        public bool Buffered => Status == RhythmAttackRequestStatus.Buffered;
        public RhythmAttackRequestResult(RhythmAttackRequestStatus status, IReadOnlyList<RhythmAttackEvent> events)
        { Status = status; Events = events; }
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
        int lastContactBeat;
        double now;

        public RhythmAttackPlan Active { get; private set; }
        public bool HasBuffered => pending != null;
        public RhythmAttackKind? BufferedKind => pending != null ? (RhythmAttackKind?)pending.Kind : null;
        public double LateContactGraceSeconds { get; set; } = .06;
        public double OnBeatWindowSeconds { get; set; } = .12;
        public double PerfectWindowSeconds { get; set; } = .06;
        public double RecoveryBeats { get; set; } = .25;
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
            SetNow(songTime);
            ValidateSettings();
            var events = new List<RhythmAttackEvent>(6);
            Advance(events);
            if (Active != null && pending != null)
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.BufferFull, events);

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
            if (Active != null)
            {
                pending = request;
                return new RhythmAttackRequestResult(RhythmAttackRequestStatus.Buffered, events);
            }
            Begin(request, songTime, true, events);
            Advance(events); // A first light inside late grace can contact immediately.
            return new RhythmAttackRequestResult(RhythmAttackRequestStatus.Started, events);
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
            Active = pending = null;
            lightPrefix = 0;
            return events;
        }

        public void Reset(double songTime = 0)
        {
            if (!Finite(songTime)) throw new ArgumentOutOfRangeException(nameof(songTime));
            Active = pending = null;
            lightPrefix = 0;
            lastContactBeat = -1;
            nextId = 0;
            now = songTime;
        }

        void Begin(RhythmAttackPlan plan, double start, bool idleStart, List<RhythmAttackEvent> events)
        {
            if (lastContactBeat >= firstBeat && start > TimeOf(checked(lastContactBeat + 2)) + Epsilon)
                lightPrefix = 0;
            if (plan.Kind == RhythmAttackKind.Light)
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
            bool late = idleStart && previous >= firstBeat && previous > lastContactBeat &&
                start - TimeOf(previous) <= LateContactGraceSeconds + Epsilon;
            int lightCandidate = late ? previous : next;
            if (lightCandidate <= lastContactBeat) lightCandidate = checked(lastContactBeat + 1);
            plan.StartSongTime = start;
            plan.ContactBeat = checked(lightCandidate + (plan.Kind == RhythmAttackKind.Heavy ? 1 : 0));
            plan.ContactSongTime = late && plan.Kind == RhythmAttackKind.Light ? start : TimeOf(plan.ContactBeat);
            plan.EndSongTime = plan.ContactSongTime + IntervalAfter(plan.ContactBeat) * RecoveryBeats;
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
            if (!Finite(LateContactGraceSeconds) || LateContactGraceSeconds < 0 ||
                !Finite(OnBeatWindowSeconds) || OnBeatWindowSeconds <= 0 ||
                !Finite(PerfectWindowSeconds) || PerfectWindowSeconds <= 0 || PerfectWindowSeconds > OnBeatWindowSeconds ||
                !Finite(RecoveryBeats) || RecoveryBeats <= 0)
                throw new InvalidOperationException("Timing windows and recovery must be finite and positive.");
        }

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        static double Ratio(double time, double start, double end) => end <= start + Epsilon ? 1 :
            Math.Max(0, Math.Min(1, (time - start) / (end - start)));
    }
}
