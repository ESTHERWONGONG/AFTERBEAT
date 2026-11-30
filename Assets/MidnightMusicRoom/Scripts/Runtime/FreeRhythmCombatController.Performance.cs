using System;
using System.Collections.Generic;
using MidnightMusicRoom.Core;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        readonly CounterOpportunity counterOpening = new CounterOpportunity();
        readonly Dictionary<FreeEnemy,int> performancePoise = new Dictionary<FreeEnemy,int>();
        readonly HashSet<FreeEnemy> secondPhaseBosses = new HashSet<FreeEnemy>();
        FreeEnemy preciseDodgeTarget;
        int preciseDodgeBeat = -1, perfectGuardBeat = -1;
        public bool LastFourthBeatHeavy { get; private set; }
        public bool LastCounterHit { get; private set; }
        public int FourthBeatHeavyCount { get; private set; }
        public int CounterHitCount { get; private set; }
        public int PrecisionDodgeCount { get; private set; }
        public int PoiseBreakCount { get; private set; }
        public bool CounterAvailable => Clock != null && counterOpening.Available && Clock.AudioElapsed <= counterOpening.ExpiresAt &&
            counterOpening.Recipient > 0 && counterOpening.Recipient <= enemies.Count && enemies[counterOpening.Recipient-1].IsAlive;
        public double CounterSecondsRemaining => CounterAvailable ? Math.Max(0,counterOpening.ExpiresAt-Clock.AudioElapsed) : 0;
        public float CounterWindowFraction => CounterAvailable ? Mathf.Clamp01((float)(CounterSecondsRemaining /
            (musicTrack.Interval(Math.Max(0,Clock.CurrentBeat))*3))) : 0;
        internal bool PrecisionDodgeArmed => preciseDodgeTarget != null;
        public int BossPhase(FreeEnemy enemy) => enemy != null && enemy.IsBoss && secondPhaseBosses.Contains(enemy) ? 2 : 1;
        public FreeEnemy PerformanceRecipient { get; private set; }

        void ResetCombatPerformance()
        {
            counterOpening.Clear(); performancePoise.Clear(); secondPhaseBosses.Clear(); bossCadence.Clear(); preciseDodgeTarget = null;
            preciseDodgeBeat = perfectGuardBeat = -1;
            LastFourthBeatHeavy = LastCounterHit = false;
            FourthBeatHeavyCount = CounterHitCount = PrecisionDodgeCount = PoiseBreakCount = 0;
            PerformanceRecipient = null;
        }

        void CapturePrecisionDodge()
        {
            preciseDodgeTarget = null; preciseDodgeBeat = -1;
            if (!referenceGroundCombat) return;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive || !HasCombatLineTo(enemy)) continue;
                // Rush strikes while travelling: judge the actual incoming lane, not its launch beat at a distance.
                if (enemy.BossRushPhase == 2)
                {
                    Vector3 delta=Vector3.ProjectOnPlane(PlayerPosition-enemy.Root.position,Vector3.up);
                    float along=Vector3.Dot(delta,enemy.RushDirection);
                    float width=enemy.Body.radius+body.radius+.18f;
                    float across=(delta-enemy.RushDirection*along).magnitude;
                    double speed=enemy.RushDistance / musicTrack.Interval(enemy.RushLaunchBeat);
                    double arrival=(along-width)/Math.Max(.1,speed);
                    if(along>=0 && across<=width && arrival>=-.02 && arrival<=Rules.PerfectWindow)
                    {preciseDodgeTarget=enemy;preciseDodgeBeat=enemy.RushLaunchBeat;break;}
                    continue;
                }
                if (!enemy.Telegraphing || enemy.ResolveBeat < 0 || enemy.BossRushActive) continue;
                bool threatened=enemy.Slam.Active ? Vector3.ProjectOnPlane(PlayerPosition-BossGroundPoint(enemy),Vector3.up).magnitude<=bossSlamHitRadius : EnemyStrikeContainsPlayer(enemy);
                if (!threatened || Math.Abs(Clock.AudioElapsed - SongAt(enemy.ResolveBeat)) > Rules.PerfectWindow) continue;
                preciseDodgeTarget = enemy; preciseDodgeBeat = enemy.ResolveBeat; break;
            }
        }

        bool ResolvePrecisionDodge(FreeEnemy enemy, int strikeBeat)
        {
            if (!referenceGroundCombat || enemy != preciseDodgeTarget || strikeBeat != preciseDodgeBeat || localTime >= invulnerableUntil) return false;
            preciseDodgeTarget = null; preciseDodgeBeat = -1;
            PrecisionDodgeCount++; SuccessfulDodges++;
            OpenCounterOpportunity(enemy, "PerfectDodge");
            return true;
        }

        void OpenCounterOpportunity(FreeEnemy enemy, string cause)
        {
            if (!referenceGroundCombat || enemy == null || !enemy.IsAlive) return;
            counterOpening.Open(enemies.IndexOf(enemy) + 1, Clock.AudioElapsed, musicTrack.Interval(Clock.CurrentBeat) * 3);
            PerformanceRecipient = enemy;
            if(enemy.IsBoss) ProtectBossCounterWindow(enemy,counterOpening.ExpiresAt);
            Feedback = "Counter ready · strike on the beat";
            if (cause.Length > 0) GameplayEvent?.Invoke(cause);
            GameplayEvent?.Invoke("CounterReady");
        }

        bool ConsumeCounter(FreeEnemy enemy, RhythmAttackPlan plan)
        {
            return referenceGroundCombat && enemy != null && counterOpening.Consume(enemies.IndexOf(enemy) + 1, Clock.AudioElapsed, plan.OnBeat);
        }

        bool ApplyPerformancePoise(FreeEnemy enemy, RhythmAttackPlan plan, bool fourth, bool counter)
        {
            if (!referenceGroundCombat || !enemy.IsAlive) return false;
            int points = CombatPerformanceRules.PoiseDamage(plan.OnBeat, plan.Perfect, fourth, counter);
            if (points == 0) return false;
            performancePoise.TryGetValue(enemy, out int current);
            int limit = CombatPerformanceRules.PoiseLimit(enemy.DesignId == 1, enemy.IsBoss);
            current = Math.Min(limit, current + points); performancePoise[enemy] = current;
            // A committed airborne slam/running collision keeps its native animation. No midair snap.
            if (current < limit || enemy.Slam.Active || enemy.BossRushActive) return false;
            performancePoise[enemy] = 0; PoiseBreakCount++; PerformanceRecipient = enemy;
            if (enemy.IsBoss && enemy.Telegraphing) enemy.PhraseStep=(enemy.PhraseStep+1)%3;
            else if (!enemy.IsBoss) enemy.PhraseStep=0;
            enemy.Telegraphing = false; enemy.ResolveBeat = -1; enemy.Warning.enabled = false;
            enemy.HeavyStrike = false;
            enemy.HurtAt = localTime;
            enemy.StaggerUntil = Math.Max(enemy.StaggerUntil, localTime + (float)musicTrack.Interval(plan.ContactBeat) * 2);
            enemy.NextAttackBeat = Math.Max(enemy.NextAttackBeat, plan.ContactBeat + 3);
            GameplayEvent?.Invoke("PoiseBroken");
            return true;
        }

        void ResetPerformanceActor(FreeEnemy enemy)
        {
            performancePoise.Remove(enemy); secondPhaseBosses.Remove(enemy); bossCadence.Remove(enemy);
            if(counterOpening.Recipient==enemies.IndexOf(enemy)+1)counterOpening.Clear();
        }

        int BossRestBeats(FreeEnemy enemy) => referenceGroundCombat && BossPhase(enemy)==2 ? 2 : 3;
        int BossRecoveryBeats(FreeEnemy enemy) => referenceGroundCombat && BossPhase(enemy)==2 ? Math.Max(2,bossRecoveryBeats-1) : bossRecoveryBeats;

        bool TryEnterBossSecondPhase(FreeEnemy enemy, int beat)
        {
            if(!referenceGroundCombat || !enemy.IsBoss || !enemy.IsAlive || enemy.Health*2>enemy.MaxHealth ||
                secondPhaseBosses.Contains(enemy) || enemy.Telegraphing || enemy.Slam.Active || enemy.BossRushActive ||
                localTime<enemy.KnockbackUntil) return false;
            secondPhaseBosses.Add(enemy);
            // Finish the current native movement before changing cadence. Keep all windup tells readable.
            enemy.PhraseStep=3; enemy.HeavyStrike=false;
            BossCadence(enemy).Followup=false;
            enemy.StaggerUntil=Math.Max(enemy.StaggerUntil,localTime+(float)musicTrack.Interval(beat)*2);
            enemy.NextAttackBeat=beat+2;
            PerformanceRecipient=enemy; Feedback="Finale II · the conductor quickens";
            GameplayEvent?.Invoke("BossPhaseTwo"); return true;
        }

        internal bool AttackUnblockable(FreeEnemy enemy) => IsUnblockable(enemy);

        bool IsUnblockable(FreeEnemy enemy) => referenceGroundCombat &&
            (IsBossSlam(enemy) || (enemy.DesignId == 1 && !enemy.IsBoss && enemy.HeavyStrike));

        void PresentPerformanceContact(FreeEnemy target, bool fourth, bool counter)
        {
            LastFourthBeatHeavy = fourth; LastCounterHit = counter; PerformanceRecipient = target;
            if (fourth) { FourthBeatHeavyCount++; GameplayEvent?.Invoke("FourthBeatHeavy"); }
            if (counter) { CounterHitCount++; GameplayEvent?.Invoke("CounterHit"); }
        }
    }
}
