using System;
using System.Collections.Generic;

namespace MidnightMusicRoom.Core
{
    public enum GrooveGainKind { Movement, Hit, Dodge }

    /// <summary>A four-point combat resource. Accuracy/range/actual-hit checks belong to callers.</summary>
    public sealed class GrooveEnergyRules
    {
        readonly HashSet<int> rewardedBeats = new HashSet<int>();
        public int Capacity => 4;
        public int Value { get; private set; }
        public bool Full => Value == Capacity;
        public int LastGainBeat { get; private set; } = -1;
        public int Gains { get; private set; }
        public int MovementGains { get; private set; }
        public int HitGains { get; private set; }
        public int DodgeGains { get; private set; }
        public int Spends { get; private set; }
        public int HurtLoss { get; private set; }

        /// <summary>One accepted point per musical beat across all three sources.</summary>
        public bool TryGain(int beat, GrooveGainKind kind)
        {
            if (beat < 0) throw new ArgumentOutOfRangeException(nameof(beat));
            if (!Enum.IsDefined(typeof(GrooveGainKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
            if (Full || !rewardedBeats.Add(beat)) return false;
            Value++; Gains++; LastGainBeat = Math.Max(LastGainBeat, beat);
            if (kind == GrooveGainKind.Movement) MovementGains++;
            else if (kind == GrooveGainKind.Hit) HitGains++;
            else DodgeGains++;
            return true;
        }

        public bool TrySpendFull()
        {
            if (!Full) return false;
            Value = 0; Spends++; return true;
        }

        /// <summary>For a reserved empowered action that was cancelled before contact.</summary>
        public void Refund(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Value = (int)Math.Min(Capacity, (long)Value + amount);
        }

        public void Hurt()
        {
            if (Value == 0) return;
            Value--; HurtLoss++;
        }

        /// <summary>Leaving combat clears stored energy, but never reopens previously rewarded beats.</summary>
        public void Clear() { Value = 0; }

        public void Reset()
        {
            Value = Gains = MovementGains = HitGains = DodgeGains = Spends = HurtLoss = 0;
            LastGainBeat = -1; rewardedBeats.Clear();
        }
    }

    /// <summary>
    /// Verifies a fresh on-beat movement intention against subsequent real ground displacement.
    /// Supply the same music clock to both methods; freeze it on pause and Reset on a new run.
    /// No free-running clock, beat extraction, navigation or Unity dependency is owned here.
    /// </summary>
    public sealed class GrooveMovementTracker
    {
        const double Epsilon = 1e-8;
        readonly double deadzone, turnCosine, maxSeconds, minDistanceSquared;
        bool inputActive, pending;
        double intentX, intentY, originX, originZ, pendingTime, lastTime = double.NaN;
        int pendingBeat;
        GrooveGainKind pendingKind;

        public bool HasPending => pending;
        public int? PendingBeat => pending ? (int?)pendingBeat : null;
        public GrooveGainKind PendingKind => pendingKind;
        public GrooveGainKind ValidatedKind { get; private set; } = GrooveGainKind.Movement;
        public int StartedIntents { get; private set; }
        public int ValidatedMovements { get; private set; }
        public int ExpiredIntents { get; private set; }
        public int IneligibleCancellations { get; private set; }

        public GrooveMovementTracker(double deadzone = .2, double turnDegrees = 45,
            double maxSeconds = .35, double minDistance = .35)
        {
            if (!Finite(deadzone) || deadzone < 0 || deadzone >= 1) throw new ArgumentOutOfRangeException(nameof(deadzone));
            if (!Finite(turnDegrees) || turnDegrees <= 0 || turnDegrees > 180) throw new ArgumentOutOfRangeException(nameof(turnDegrees));
            if (!Finite(maxSeconds) || maxSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(maxSeconds));
            if (!Finite(minDistance) || minDistance <= 0) throw new ArgumentOutOfRangeException(nameof(minDistance));
            this.deadzone = deadzone; turnCosine = Math.Cos(turnDegrees * Math.PI / 180);
            this.maxSeconds = maxSeconds; minDistanceSquared = minDistance * minDistance;
        }

        /// <returns>True only when this observation creates a pending on-beat intention.</returns>
        public bool ObserveIntent(double time, int nearestBeat, bool onBeat, bool eligible,
            double inputX, double inputY, double worldX, double worldZ)
        {
            ObserveTime(time); ValidatePosition(worldX, worldZ);
            if (!Finite(inputX) || !Finite(inputY)) throw new ArgumentException("Input must be finite.");
            Expire(time);
            if (!eligible) { ClearIneligible(); return false; }
            double magnitude = Math.Sqrt(inputX * inputX + inputY * inputY);
            if (magnitude <= deadzone) { inputActive = false; return false; }
            double x = inputX / magnitude, y = inputY / magnitude;
            bool fresh = !inputActive || x * intentX + y * intentY <= turnCosine + Epsilon;
            if (!fresh) return false;
            // Anchor each meaningful change, including off-beat input. Holding that direction
            // until a later beat must not turn an off-beat start into a fresh rewarded input.
            inputActive = true; intentX = x; intentY = y;
            // A forced dodge is validated as a dodge; ordinary input polling cannot overwrite it.
            if (pending && pendingKind == GrooveGainKind.Dodge) return false;
            pending = false;
            if (!onBeat || nearestBeat < 0) return false;
            Begin(time, nearestBeat, GrooveGainKind.Movement, worldX, worldZ);
            return true;
        }

        /// <summary>Call only after a real dodge was accepted. It still earns nothing until displacement verifies it.</summary>
        public bool ForceIntent(double time, int nearestBeat, bool onBeat, bool eligible,
            double worldX, double worldZ, GrooveGainKind kind = GrooveGainKind.Dodge)
        {
            ObserveTime(time); ValidatePosition(worldX, worldZ); Expire(time);
            if (kind != GrooveGainKind.Movement && kind != GrooveGainKind.Dodge)
                throw new ArgumentOutOfRangeException(nameof(kind));
            if (!eligible) { ClearIneligible(); return false; }
            pending = false;
            if (!onBeat || nearestBeat < 0) return false;
            Begin(time, nearestBeat, kind, worldX, worldZ); return true;
        }

        /// <returns>The original input beat once, only after enough net movement within the deadline.</returns>
        public int? ObservePosition(double time, double worldX, double worldZ, bool eligible)
        {
            ObserveTime(time); ValidatePosition(worldX, worldZ);
            if (!eligible) { ClearIneligible(); return null; }
            Expire(time);
            if (!pending) return null;
            double dx = worldX - originX, dz = worldZ - originZ;
            if (dx * dx + dz * dz + Epsilon < minDistanceSquared) return null;
            int beat = pendingBeat; ValidatedKind = pendingKind;
            pending = false; ValidatedMovements++; return beat;
        }

        public void Reset()
        {
            pending = inputActive = false; intentX = intentY = originX = originZ = pendingTime = 0;
            pendingBeat = 0; pendingKind = ValidatedKind = GrooveGainKind.Movement;
            lastTime = double.NaN;
            StartedIntents = ValidatedMovements = ExpiredIntents = IneligibleCancellations = 0;
        }

        void Begin(double time, int beat, GrooveGainKind kind, double x, double z)
        {
            pending = true; pendingTime = time; pendingBeat = beat; pendingKind = kind;
            originX = x; originZ = z; StartedIntents++;
        }
        void Expire(double time)
        {
            if (pending && time - pendingTime > maxSeconds + Epsilon) { pending = false; ExpiredIntents++; }
        }
        void ClearIneligible()
        {
            if (pending) IneligibleCancellations++;
            pending = inputActive = false;
        }
        void ObserveTime(double time)
        {
            if (!Finite(time)) throw new ArgumentException("Music time must be finite.");
            if (!double.IsNaN(lastTime) && time < lastTime - Epsilon)
                throw new ArgumentException("Music time cannot move backwards; Reset for a new run.");
            lastTime = time;
        }
        static void ValidatePosition(double x, double z)
        { if (!Finite(x) || !Finite(z)) throw new ArgumentException("Ground position must be finite."); }
        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
