using System;

namespace MidnightMusicRoom.Core
{
    /// <summary>Mix changes use the shared musical beat position, including pause and loop crossings.</summary>
    public sealed class BeatMusicBlend
    {
        const double Epsilon = 1e-8;
        readonly int beatsPerBar;
        double now, from, to, fadeStart, fadeEnd;
        int pendingBeat;
        public double Value { get; private set; }
        public bool RequestedCombat { get; private set; }
        public bool HasPending { get; private set; }
        public int PendingBeat => HasPending ? pendingBeat : -1;
        public int LastTransitionBeat { get; private set; }

        public BeatMusicBlend(int beatsPerBar = 4)
        {
            if (beatsPerBar < 1) throw new ArgumentOutOfRangeException(nameof(beatsPerBar));
            this.beatsPerBar = beatsPerBar;
            Reset();
        }
        public void Reset()
        {
            now = -1; from = to = Value = 0; fadeStart = fadeEnd = 0;
            RequestedCombat = HasPending = false; LastTransitionBeat = -1;
        }
        public void Request(bool combat, double beatPosition)
        {
            Tick(beatPosition);
            if (combat == RequestedCombat) return;
            RequestedCombat = combat;
            double target = combat ? 1 : 0;
            if (Math.Abs(to - target) < Epsilon)
            { HasPending = false; return; }
            pendingBeat = Math.Max(0, checked(((int)Math.Floor(beatPosition / beatsPerBar) + 1) * beatsPerBar));
            HasPending = true;
        }
        public double Tick(double beatPosition)
        {
            if (double.IsNaN(beatPosition) || double.IsInfinity(beatPosition) || beatPosition < now - Epsilon)
                throw new ArgumentOutOfRangeException(nameof(beatPosition), "Reset before rewinding the beat clock.");
            if (HasPending && beatPosition >= pendingBeat - Epsilon)
            {
                from = At(pendingBeat);
                to = RequestedCombat ? 1 : 0;
                fadeStart = pendingBeat; fadeEnd = pendingBeat + beatsPerBar;
                LastTransitionBeat = pendingBeat; HasPending = false;
            }
            now = beatPosition; Value = At(beatPosition); return Value;
        }
        double At(double beatPosition)
        {
            if (fadeEnd <= fadeStart) return to;
            double t = Math.Max(0, Math.Min(1, (beatPosition - fadeStart) / (fadeEnd - fadeStart)));
            t = t * t * (3 - 2 * t);
            return from + (to - from) * t;
        }
    }
}
