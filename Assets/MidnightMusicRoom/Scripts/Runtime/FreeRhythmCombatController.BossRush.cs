using System;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        bool TryBeginBossRush(FreeEnemy enemy, int beat)
        {
            if (!enemy.IsBoss || enemy.PhraseStep != 0 || BossRecoveryRemaining(enemy)>0 || enemy.PuppetMotion == null ||
                !enemy.PuppetMotion.NativeRushReady || !HasCombatLineTo(enemy)) return false;
            Vector3 offset = Vector3.ProjectOnPlane(PlayerPosition - enemy.Root.position, Vector3.up);
            if (offset.magnitude > 5.4f) return false;
            enemy.BossRushPhase = 1;
            enemy.RushStartedAt = localTime;
            enemy.RushLaunchBeat = beat + 2;
            enemy.RushDirection = offset.sqrMagnitude > .001f ? offset.normalized : enemy.Root.forward;
            enemy.RushDistance = Mathf.Clamp(offset.magnitude + .6f, 1.8f, 5.5f);
            enemy.RushDistanceConsumed = enemy.BossRushTravel = 0;
            enemy.RushHitConsumed = false;
            enemy.Telegraphing = enemy.HeavyStrike = true;
            enemy.TelegraphStartBeat = beat;
            enemy.ResolveBeat = enemy.RushLaunchBeat;
            enemy.NextAttackBeat = enemy.RushLaunchBeat + 4;
            enemy.PuppetMotion.SelectStrike(false, false);
            enemy.PuppetMotion.SetRushMotion(1, 0);
            if (!enemy.RushLane) enemy.RushLane = BossRushLanePresentation.Create(enemy.Root);
            enemy.Warning.enabled = false; // The directional score lane is the actual rush warning, not a radial damage circle.
            audioSystem.KnockAt(enemy.Root.position);
            GameplayEvent?.Invoke("BossRushWarning");
            return true;
        }

        bool TickBossRush(FreeEnemy enemy, float deltaTime)
        {
            if (!enemy.IsBoss || enemy.PuppetMotion == null || !enemy.PuppetMotion.NativeRushReady) return false;
            if (!enemy.IsAlive || Rules.Dead || Rules.Won)
            { CancelBossRush(enemy); return true; }
            if (enemy.BossRushPhase == 0)
            {
                enemy.PuppetMotion.SetRushMotion(0, 0);
                if (!HasCombatLineTo(enemy)) return true;
                // Physical recoil still owns movement. Decision recovery blocks chase as well as attacks.
                if(enemy.PushPending)return false;
                if(BossRecoveryRemaining(enemy)>0)return true;
                // Reuse the native jog to approach while independent move cooldowns run.
                if (enemy.Telegraphing || enemy.Slam.Active || localTime < enemy.StaggerUntil ||
                    localTime < enemy.KnockbackUntil || localTime - enemy.HurtAt < .56f || localTime - enemy.SwingAt < .6f)
                    return false;
                Vector3 offset = Vector3.ProjectOnPlane(PlayerPosition - enemy.Root.position, Vector3.up);
                float stop = 1.85f;
                // The expanded arena can exceed the old 13 m chase cutoff. Keep its existing bounds.
                if (offset.magnitude <= stop || (offset.magnitude > 13 &&
                    (!linkedMap || !ClockyardBossHallLayout.FightBounds.Contains(PlayerPosition)))) return true;
                enemy.Root.rotation = Quaternion.Slerp(enemy.Root.rotation, Quaternion.LookRotation(offset), 1 - Mathf.Exp(-deltaTime * 8));
                MoveBossOnGround(enemy, offset.normalized, Mathf.Min(BossApproachSpeed(enemy) * deltaTime, offset.magnitude - stop));
                enemy.PuppetMotion.SetRushMotion(3, localTime);
                return true;
            }

            if (enemy.BossRushPhase == 1)
            {
                if (!enemy.Telegraphing || enemy.HurtAt > enemy.RushStartedAt)
                { CancelBossRush(enemy); return true; }
                double lockAt = SongAt(enemy.RushLaunchBeat - 1);
                if (Clock.AudioElapsed < lockAt && HasCombatLineTo(enemy))
                {
                    Vector3 offset = Vector3.ProjectOnPlane(PlayerPosition - enemy.Root.position, Vector3.up);
                    if (offset.sqrMagnitude > .001f) enemy.RushDirection = offset.normalized;
                    enemy.RushDistance = Mathf.Clamp(offset.magnitude + .6f, 1.8f, 5.5f);
                }
                enemy.Root.rotation = Quaternion.LookRotation(enemy.RushDirection);
                enemy.PuppetMotion.SetRushMotion(1, 0);
                float progress = Mathf.Clamp01((float)((Clock.AudioElapsed - SongAt(enemy.TelegraphStartBeat)) /
                    Math.Max(.001, SongAt(enemy.RushLaunchBeat) - SongAt(enemy.TelegraphStartBeat))));
                enemy.RushLane.Show(enemy.Root.position, enemy.RushDirection, enemy.RushDistance, enemy.Body.radius + body.radius + .18f, progress, Clock.Phase);
                if (Clock.AudioElapsed < SongAt(enemy.RushLaunchBeat)) return true;
                enemy.BossRushPhase = 2;
                enemy.Telegraphing = false;
                enemy.Warning.enabled = false;
                enemy.RushDashAt = Clock.AudioElapsed;
                enemy.RushLane.Hide();
                GameplayEvent?.Invoke("BossRushStarted");
            }

            double duration = musicTrack.Interval(enemy.RushLaunchBeat);
            float t = Mathf.Clamp01((float)((Clock.AudioElapsed - enemy.RushDashAt) / duration));
            float requested = enemy.RushDistance * t - enemy.RushDistanceConsumed;
            enemy.RushDistanceConsumed = enemy.RushDistance * t; // Blocked distance is consumed, never banked for a later teleport.
            bool wall = false;
            while (requested > .0001f)
            {
                float step = Mathf.Min(.18f, requested);
                Vector3 before = enemy.Root.position;
                wall |= MoveBossOnGround(enemy, enemy.RushDirection, step);
                enemy.BossRushTravel += Vector3.ProjectOnPlane(enemy.Root.position - before, Vector3.up).magnitude;
                requested -= step;
                float distance = Vector3.ProjectOnPlane(PlayerPosition - enemy.Root.position, Vector3.up).magnitude;
                if (!enemy.RushHitConsumed && distance <= enemy.Body.radius + body.radius + .18f && HasCombatLineTo(enemy))
                {
                    enemy.RushHitConsumed = true;
                    if (ResolvePrecisionDodge(enemy, enemy.RushLaunchBeat))
                    { enemy.StrikeFX?.Resolve(PuppetStrikeResult.Air); }
                    else if (guardBeat == enemy.RushLaunchBeat)
                    {
                        enemy.StaggerUntil = localTime + (float)musicTrack.Interval(enemy.RushLaunchBeat);
                        OpenEcho(enemy, enemy.RushLaunchBeat);
                        enemy.StrikeFX?.Resolve(PuppetStrikeResult.Guarded);
                    }
                    else
                    {
                        bool hit = ReceiveEnemyHit(enemy, enemy.Root.position, false);
                        if (hit) enemy.BossRushHitCount++;
                        enemy.StrikeFX?.Resolve(hit ? PuppetStrikeResult.Hit : PuppetStrikeResult.Air);
                    }
                }
                if (wall || enemy.RushHitConsumed) break;
            }
            enemy.PuppetMotion.SetRushMotion(2, (float)(Clock.AudioElapsed - enemy.RushDashAt));
            if (t >= 1 || wall || enemy.RushHitConsumed)
            {
                bool missed = !enemy.RushHitConsumed;
                if(missed)ResolvePrecisionDodge(enemy, enemy.RushLaunchBeat);
                CancelBossRush(enemy);
                enemy.PhraseStep = 3;
                enemy.SwingAt = -100; // A run does not borrow the previous punch's attack recovery clip.
                BeginBossRecovery(enemy, true);
                enemy.StaggerUntil = Math.Max(enemy.StaggerUntil, localTime + (float)musicTrack.Interval(Clock.CurrentBeat));
                if (missed) { enemy.StrikeFX?.Resolve(PuppetStrikeResult.Air); GameplayEvent?.Invoke("EnemyAttackMissed"); }
                GameplayEvent?.Invoke(wall ? "BossRushBlocked" : "BossRushFinished");
            }
            return true;
        }

        // CharacterController supplies contact resolution; the sweep also stops before narrow walls at a long frame.
        bool MoveBossOnGround(FreeEnemy enemy, Vector3 direction, float distance)
        {
            if (distance <= 0 || !enemy.Body.enabled) return false;
            Vector3 centre = enemy.Root.TransformPoint(enemy.Body.center);
            float radius = enemy.Body.radius;
            float half = Mathf.Max(0, enemy.Body.height * .5f - radius);
            float allowed = distance;
            foreach (var hit in Physics.CapsuleCastAll(centre + Vector3.up * half, centre - Vector3.up * half,
                radius * .95f, direction, distance + .025f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == enemy.Body || hit.collider.transform.IsChildOf(enemy.Root) ||
                    hit.collider == body || hit.collider.transform.IsChildOf(PlayerRoot) || hit.normal.y > .7f) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - .025f));
            }
            enemy.Body.Move(direction * allowed + Vector3.down * .015f);
            return allowed < distance - .001f;
        }

        void CancelBossRush(FreeEnemy enemy)
        {
            enemy.BossRushPhase = 0;
            enemy.Telegraphing = false;
            enemy.ResolveBeat = -1;
            enemy.Warning.enabled = false;
            enemy.RushLane?.Hide();
            enemy.PuppetMotion?.SetRushMotion(0, 0);
        }
    }
}
