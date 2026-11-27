using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        public const float CombatVerticalReach = 1.1f;
        readonly RaycastHit[] combatLineHits = new RaycastHit[32];

        // Every combat consumer uses the same feet-height and solid-world visibility rule.
        // Root positions are physical feet, independent of native jump / hurt mesh poses.
        public bool HasCombatLineTo(FreeEnemy enemy) => enemy != null && enemy.Root != null &&
            HasCombatLineToPoint(enemy.Root.position, enemy.Root);

        internal bool HasCombatLineToPoint(Vector3 targetFeet, Transform targetRoot)
        {
            if (PlayerRoot == null || Mathf.Abs(targetFeet.y - PlayerPosition.y) > CombatVerticalReach) return false;
            Vector3 origin = PlayerPosition + Vector3.up * .65f;
            Vector3 delta = targetFeet + Vector3.up * .65f - origin;
            float length = delta.magnitude;
            if (length < .001f) return true;
            int count = Physics.RaycastNonAlloc(origin, delta / length, combatLineHits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // A full buffer is ambiguous; never allow a through-wall hit on truncation.
            if (count == combatLineHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var collider = combatLineHits[i].collider;
                if (collider == null) continue;
                var item = collider.transform;
                if (item == PlayerRoot || item.IsChildOf(PlayerRoot) ||
                    targetRoot != null && (item == targetRoot || item.IsChildOf(targetRoot))) continue;
                return false;
            }
            return true;
        }
    }
}
