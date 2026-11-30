using System;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        [Header("Boss cadence — beats on the existing music clock")]
        [Min(4)] public int bossRushCooldownBeats=18, bossSlamCooldownBeats=22;
        [Min(4)] public int bossMajorSpacingBeats=10;
        [Range(2,4)] public float bossMajorRecoveryBeats=3;

        enum BossMove { None, Light, Heavy, Rush, Slam }
        sealed class BossCadenceState
        {
            public BossMove Move, Last, Previous;
            public int Serial, RushReadyBeat, SlamReadyBeat, MajorReadyBeat, IdleDecisions;
            public int OrdinarySinceMajor;
            public double RecoveryUntil, ObserveUntil;
            public bool Pending, Followup, IsFollowup;
            public uint Random=0x6B5F39A1u;
        }
        readonly Dictionary<FreeEnemy,BossCadenceState> bossCadence=new Dictionary<FreeEnemy,BossCadenceState>();
        BossCadenceState BossCadence(FreeEnemy enemy)
        {
            if(!bossCadence.TryGetValue(enemy,out var state))
                bossCadence.Add(enemy,state=new BossCadenceState());
            return state;
        }

        public double BossRecoveryRemaining(FreeEnemy enemy) => enemy!=null && bossCadence.TryGetValue(enemy,out var state)
            ? Math.Max(0,state.RecoveryUntil-Clock.AudioElapsed) : 0;

        bool BossDecisionLocked(FreeEnemy enemy,int beat)
        {
            var state=BossCadence(enemy);
            if(enemy.BossRushActive || enemy.Slam.Active)return true;
            // An interrupted ordinary tell still has a recovery; damage/poise rules decide the interruption.
            if(state.Pending && !enemy.Telegraphing)
                {
                if(state.Move==BossMove.Rush||state.Move==BossMove.Slam)BeginBossRecovery(enemy,true);
                else FinishBossOrdinaryAttack(enemy,true);
            }
            return BossRecoveryRemaining(enemy)>0 || Clock.AudioElapsed<state.ObserveUntil;
        }

        bool SelectBossAttack(FreeEnemy enemy,int beat)
        {
            var s=BossCadence(enemy);
            float distance=Vector3.Distance(PlayerPosition,enemy.Root.position);
            bool phase2=BossPhase(enemy)==2;
            // Finish one previously authored ordinary two-hit phrase, never a pair of large attacks.
            BossMove choice=BossMove.None;
            if(s.Followup)
            {
                s.Followup=false;
                if(distance<=2.7f){choice=BossMove.Heavy;s.IsFollowup=true;}
            }
            if(choice==BossMove.None)
            {
                s.IsFollowup=false;
                float light=distance<=2.3f?(phase2?5:7):0;
                float heavy=distance<=2.7f?(phase2?4:2):0;
                bool majorAllowed=beat>=s.MajorReadyBeat&&s.OrdinarySinceMajor>0;
                float rush=majorAllowed&&beat>=s.RushReadyBeat&&distance>=3.1f&&distance<=5.4f&&
                    enemy.PuppetMotion!=null&&enemy.PuppetMotion.NativeRushReady?(phase2?5:2):0;
                float slam=majorAllowed&&beat>=s.SlamReadyBeat&&distance<=bossSlamStartRange&&
                    enemy.PuppetMotion!=null&&enemy.PuppetMotion.bossJumpAttack?(phase2?2.8f:1.4f):0;
                // The last two attacks bias selection without a shared Unity random stream.
                light*=RepeatWeight(s,BossMove.Light);heavy*=RepeatWeight(s,BossMove.Heavy);
                rush*=RepeatWeight(s,BossMove.Rush);slam*=RepeatWeight(s,BossMove.Slam);
                float observe=s.IdleDecisions>=1?0:distance>2.7f?4:1;
                float total=light+heavy+rush+slam+observe;
                s.Random^=s.Random<<13;s.Random^=s.Random>>17;s.Random^=s.Random<<5;
                float pick=(s.Random&0xFFFFFF)/16777216f*total;
                if(total<=0)choice=BossMove.None;
                else if((pick-=light)<0)choice=BossMove.Light;
                else if((pick-=heavy)<0)choice=BossMove.Heavy;
                else if((pick-=rush)<0)choice=BossMove.Rush;
                else if((pick-=slam)<0)choice=BossMove.Slam;
            }
            if(choice==BossMove.None)
            {
                s.IdleDecisions++;
                s.ObserveUntil=Clock.AudioElapsed+musicTrack.Interval(beat)*.5;
                enemy.NextAttackBeat=Math.Max(enemy.NextAttackBeat,beat+1);
                return false;
            }
            s.IdleDecisions=0;s.Serial++;s.Move=choice;s.Pending=true;
            s.Previous=s.Last;s.Last=choice;
            enemy.PhraseStep=choice==BossMove.Rush?0:choice==BossMove.Heavy?1:choice==BossMove.Slam?2:3;
            // A light/charged strike uses the existing clips, shapes and defense rules.
            enemy.HeavyStrike=choice==BossMove.Heavy||choice==BossMove.Slam;
            return true;
        }

        static float RepeatWeight(BossCadenceState state,BossMove move) =>
            state.Last==move?(state.Previous==move?0:.2f):state.Previous==move?.65f:1;

        int BossStrikeWindup(FreeEnemy enemy)
        {
            var s=BossCadence(enemy);
            if(s.Move==BossMove.Light)return 1;
            // A familiar charged attack sometimes holds one extra beat in phase two.
            return BossPhase(enemy)==2&&!s.IsFollowup&&s.Serial%2==0?3:2;
        }

        void FinishBossOrdinaryAttack(FreeEnemy enemy,bool interrupted)
        {
            var s=BossCadence(enemy);
            if(!s.Pending)return;
            bool phase2=BossPhase(enemy)==2;
            s.Followup=!interrupted&&phase2&&s.Move==BossMove.Light&&!s.IsFollowup&&s.Serial%3==0&&
                !(CounterAvailable&&PerformanceRecipient==enemy);
            s.OrdinarySinceMajor++;
            double beats=phase2&&s.Move==BossMove.Light?1:2;
            double nativeTail=enemy.PuppetMotion!=null?Math.Max(0,enemy.PuppetMotion.SelectedEndTime-enemy.PuppetMotion.SelectedContactTime):0;
            s.RecoveryUntil=Math.Max(s.RecoveryUntil,Clock.AudioElapsed+Math.Max(nativeTail,musicTrack.Interval(Clock.CurrentBeat)*beats));
            s.Pending=false;enemy.PhraseStep=3;
            enemy.NextAttackBeat=Math.Max(enemy.NextAttackBeat,Clock.CurrentBeat+1);
            GameplayEvent?.Invoke("BossRecoveryStarted");
        }

        void BeginBossRecovery(FreeEnemy enemy,bool major)
        {
            var s=BossCadence(enemy);int beat=Clock.CurrentBeat;bool phase2=BossPhase(enemy)==2;
            double beats=Math.Max(2, bossMajorRecoveryBeats-(phase2?.5:0));
            // Start at actual contact/end of travel, not the previous integer beat.
            s.RecoveryUntil=Math.Max(s.RecoveryUntil,Clock.AudioElapsed+musicTrack.Interval(beat)*beats);
            if(enemy.Slam.Active)s.RecoveryUntil=Math.Max(s.RecoveryUntil,enemy.Slam.EndTime);
            if(major)
            {
                s.OrdinarySinceMajor=0;s.Followup=false;
                s.MajorReadyBeat=beat+Math.Max(4,bossMajorSpacingBeats-(phase2?2:0));
                if(s.Move==BossMove.Rush)s.RushReadyBeat=beat+Math.Max(4,bossRushCooldownBeats-(phase2?2:0));
                if(s.Move==BossMove.Slam)s.SlamReadyBeat=beat+Math.Max(4,bossSlamCooldownBeats-(phase2?4:0));
            }
            s.Pending=false;
            enemy.NextAttackBeat=Math.Max(enemy.NextAttackBeat,beat+1);
            GameplayEvent?.Invoke("BossRecoveryStarted");
        }

        void ProtectBossCounterWindow(FreeEnemy enemy,double expires)
        {
            var s=BossCadence(enemy);
            s.RecoveryUntil=Math.Max(s.RecoveryUntil,expires);s.Followup=false;
            // Do not cancel a committed rush/slam. Its native finish remains protected.
        }

        float BossApproachSpeed(FreeEnemy enemy)
        {
            float speed=BossPhase(enemy)==2?2.65f:2.25f;
            return bossCadence.TryGetValue(enemy,out var state)&&Clock.AudioElapsed<state.ObserveUntil?speed*.45f:speed;
        }
    }
}
