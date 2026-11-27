using System.Collections.Generic;
using MidnightMusicRoom.Core;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        // Reference ground rules use free light/heavy attacks. The previous four-hit policy is retained as an explicit rollback setting.
        public bool referenceGroundCombat = true;
        public bool UsesHeavyCharge => !referenceGroundCombat;
        readonly HashSet<long> chargedLightContacts = new HashSet<long>();
        public int LightChargePips => UsesHeavyCharge ? Groove.Value : 0;
        public bool HeavyChargeReady => !UsesHeavyCharge || Attacks != null && Attacks.HeavyCharge != null && Attacks.HeavyCharge.CanReserve;
        public bool HeavyChargeReserved => Attacks != null && Attacks.HeavyCharge != null && Attacks.HeavyCharge.HasReservation;
        public int HeavyChargeRejectedCount { get; private set; }
        public int HeavyChargeErrorSoundCount { get; private set; }
        public double LastHeavyChargeBlockedSongTime { get; private set; } = -100;

        void RejectLockedHeavy()
        {
            HeavyChargeRejectedCount++;
            double now = Clock != null ? Clock.AudioElapsed : 0;
            // Freeze-aware debounce: a held/repeated key cannot stack error voices or pulse the ring every frame.
            if (now - LastHeavyChargeBlockedSongTime < .18) return;
            LastHeavyChargeBlockedSongTime = now;
            if (audioSystem != null) { audioSystem.ChargeBlocked(); HeavyChargeErrorSoundCount++; }
            GameplayEvent?.Invoke("HeavyChargeBlocked");
        }



        public bool HasNearbyCombatEnemy(float range = 4.8f)
        {
            float squared = Mathf.Max(0, range) * Mathf.Max(0, range);
            foreach (var enemy in enemies)
                if (enemy.IsAlive && enemy.Root.gameObject.activeInHierarchy &&
                    (encounter == null || encounter.IsCombatActive(enemy)) &&
                    Vector3.ProjectOnPlane(enemy.Root.position - PlayerPosition, Vector3.up).sqrMagnitude <= squared &&
                    HasCombatLineTo(enemy))
                    return true;
            return false;
        }

        void GainLightCharge(RhythmAttackPlan plan)
        {
            if (!UsesHeavyCharge || plan.Kind != RhythmAttackKind.Light || !plan.OnBeat || LastAttackDamage <= 0 ||
                !chargedLightContacts.Add(plan.Id)) return;
            GainConfirmedOContact(plan.ContactBeat);
        }

        // Both a normal on-beat O and its successful Beat Hit response use the same inventory.
        // Accuracy and real damage are already confirmed by the caller; the pool deduplicates the beat.
        void GainConfirmedOContact(int contactBeat)
        {
            if (!UsesHeavyCharge || !Groove.TryGain(contactBeat, GrooveGainKind.Hit)) return;
            grooveToast = "";
            grooveSource.PlayOneShot(Groove.Full ? grooveReadySound : grooveGainSound, Groove.Full ? .18f : .10f);
            GameplayEvent?.Invoke("LightChargeGained");
            if (Groove.Full) GameplayEvent?.Invoke("HeavyChargeReady");
            // Legacy score presentation remains compatible, but no other gameplay source awards this pool.
            GameplayEvent?.Invoke(Groove.Full ? "GrooveReady" : "GrooveGained");
        }

        void ResetLightCharge()
        {
            chargedLightContacts.Clear();
            HeavyChargeRejectedCount = HeavyChargeErrorSoundCount = 0;
            LastHeavyChargeBlockedSongTime = -100;
        }
    }
}
