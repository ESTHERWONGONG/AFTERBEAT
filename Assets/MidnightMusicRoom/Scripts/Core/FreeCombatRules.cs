using System;

namespace MidnightMusicRoom.Core
{
    /// <summary>The result of one attack input, independent of animation and spatial hit detection.</summary>
    public readonly struct AttackOutcome
    {
        public readonly bool Accepted, Hit, OnBeat, Perfect, Finisher;
        public readonly int Damage, ComboStep;

        public AttackOutcome(bool accepted, bool hit, bool onBeat, bool perfect, bool finisher, int damage, int comboStep)
        {
            Accepted = accepted; Hit = hit; OnBeat = onBeat; Perfect = perfect;
            Finisher = finisher; Damage = damage; ComboStep = comboStep;
        }
    }

    /// <summary>
    /// Health and hit scoring for free combat. The action sequencer owns musical contact timing;
    /// the beat-indexed Attack API remains available to the earlier prototype.
    /// </summary>
    public sealed class FreeCombatRules
    {
        public int MaxHealth { get { return 10; } }
        public int Health { get; private set; }
        public bool Won { get; private set; }
        public bool Dead { get { return Health <= 0; } }
        public int ComboStep { get; private set; }
        public int BestChain { get; private set; }
        public int OnBeatHits { get; private set; }
        public int TotalHits { get; private set; }
        public double OnBeatWindow { get; private set; }
        public double PerfectWindow { get; private set; }

        private int lastAttackBeat, lastOnBeatHitBeat, chain;

        public FreeCombatRules(double onBeatWindow = .12, double perfectWindow = .06)
        {
            if (double.IsNaN(onBeatWindow) || double.IsInfinity(onBeatWindow) || onBeatWindow <= 0)
                throw new ArgumentOutOfRangeException(nameof(onBeatWindow));
            if (double.IsNaN(perfectWindow) || double.IsInfinity(perfectWindow) || perfectWindow <= 0 || perfectWindow > onBeatWindow)
                throw new ArgumentOutOfRangeException(nameof(perfectWindow));
            OnBeatWindow = onBeatWindow;
            PerfectWindow = perfectWindow;
            Reset();
        }

        public AttackOutcome Attack(int beatIndex, double timingErrorSeconds, bool hit)
        {
            if (Won || Dead || beatIndex < 0 || beatIndex <= lastAttackBeat ||
                double.IsNaN(timingErrorSeconds) || double.IsInfinity(timingErrorSeconds))
                return new AttackOutcome(false, false, false, false, false, 0, ComboStep);

            lastAttackBeat = beatIndex;
            double error = Math.Abs(timingErrorSeconds);
            bool onBeat = error <= OnBeatWindow;
            bool perfect = error <= PerfectWindow;
            bool finisher = false;
            int damage = 0;

            if (hit)
            {
                TotalHits++;
                damage = 1;
                if (onBeat)
                {
                    bool continued = lastOnBeatHitBeat >= 0 && (long)beatIndex - lastOnBeatHitBeat == 1;
                    chain = continued ? chain + 1 : 1;
                    ComboStep = continued ? ComboStep % 3 + 1 : 1;
                    lastOnBeatHitBeat = beatIndex;
                    BestChain = Math.Max(BestChain, chain);
                    OnBeatHits++;
                    finisher = ComboStep == 3;
                    damage = finisher ? 3 : 2;
                }
                else ClearChain();
            }
            else ClearChain();

            return new AttackOutcome(true, hit, onBeat, perfect, finisher, damage, ComboStep);
        }

        /// <summary>Records a sequenced action at its musical contact, independent of input gating.</summary>
        public AttackOutcome ResolveSequencedAttack(int sequenceStep,bool heavy,bool onBeat,bool perfect,bool hit,bool finisher)
        {
            if(Won||Dead||sequenceStep<1||sequenceStep>3)
                return new AttackOutcome(false,false,false,false,false,0,ComboStep);
            ComboStep=sequenceStep;
            int damage=0;
            if(hit)
            {
                TotalHits++;damage=(heavy?3:1)+(onBeat?1:0)+(finisher?1:0);
                if(onBeat){OnBeatHits++;chain++;BestChain=Math.Max(BestChain,chain);}else chain=0;
            }
            else chain=0;
            return new AttackOutcome(true,hit,onBeat,perfect,hit&&finisher,damage,ComboStep);
        }

        public void Hurt(int damage)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (damage == 0 || Won || Dead) return;
            Health = Math.Max(0, Health - damage);
            ClearChain();
        }

        public void MarkWon()
        {
            if (!Dead) Won = true;
        }

        public void Reset()
        {
            Health = MaxHealth;
            Won = false;
            BestChain = OnBeatHits = TotalHits = 0;
            lastAttackBeat = -1;
            ClearChain();
        }

        private void ClearChain()
        {
            ComboStep = chain = 0;
            lastOnBeatHitBeat = -1;
        }
    }
}
