using System;
namespace MidnightMusicRoom.Core
{
    /// <summary>One reservation over the existing four-point pool, never a second energy inventory.</summary>
    public sealed class HeavyChargeGate
    {
        readonly GrooveEnergyRules energy;
        public long ReservedPlanId { get; private set; } = -1;
        public bool HasReservation => ReservedPlanId > 0;
        public bool CanReserve => energy.Full && !HasReservation;
        public HeavyChargeGate(GrooveEnergyRules energy) { this.energy = energy ?? throw new ArgumentNullException(nameof(energy)); }
        public bool TryReserve(long planId)
        {
            if (planId <= 0 || !CanReserve) return false;
            ReservedPlanId = planId;
            return true;
        }
        // The controller calls this in event order at Started, after any earlier light contact.
        public bool TryCommit(long planId)
        {
            if (planId != ReservedPlanId || planId <= 0) return false;
            ReservedPlanId = -1;
            return energy.TrySpendFull();
        }
        public void Release(long planId) { if (ReservedPlanId == planId) ReservedPlanId = -1; }
        public void Reset() { ReservedPlanId = -1; }
    }
}
