using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        internal float EnemyStrikeHalfAngle(FreeEnemy enemy) => !enemy.HeavyStrike ? 45f :
            enemy.IsBoss ? 70f : enemy.DesignId == 1 ? 60f : 35f;

        void BeginEnemyStrikeFacing(FreeEnemy enemy)
        {
            Vector3 direction=Vector3.ProjectOnPlane(PlayerPosition-enemy.Root.position,Vector3.up);
            enemy.StrikeDirection=direction.sqrMagnitude>.0001f?direction.normalized:enemy.Root.forward;
            enemy.Root.rotation=Quaternion.LookRotation(enemy.StrikeDirection);
        }

        void UpdateEnemyStrikeFacing(FreeEnemy enemy)
        {
            if(!enemy.Telegraphing || enemy.BossRushActive || enemy.Slam.Active || !enemy.HeavyStrike ||
                enemy.ResolveBeat<0 || Clock.AudioElapsed>=SongAt(enemy.ResolveBeat-1) || !HasCombatLineTo(enemy))return;
            BeginEnemyStrikeFacing(enemy);
        }

        internal bool EnemyStrikeContainsPlayer(FreeEnemy enemy) => HasCombatLineTo(enemy) &&
            ContainsEnemySector(PlayerPosition,enemy.Root.position,enemy.StrikeDirection,
                StrikeRadius(enemy),EnemyStrikeHalfAngle(enemy));

        // The warning shader receives this exact radius and half-angle. Player feet define membership.
        public static bool ContainsEnemySector(Vector3 point,Vector3 origin,Vector3 forward,float radius,float halfAngle)
        {
            Vector3 delta=Vector3.ProjectOnPlane(point-origin,Vector3.up);
            if(delta.sqrMagnitude>radius*radius)return false;
            if(delta.sqrMagnitude<.000001f)return true;
            Vector3 direction=Vector3.ProjectOnPlane(forward,Vector3.up);
            if(direction.sqrMagnitude<.000001f)direction=Vector3.forward;
            return Vector3.Dot(delta.normalized,direction.normalized)>=Mathf.Cos(halfAngle*Mathf.Deg2Rad);
        }
    }
}
