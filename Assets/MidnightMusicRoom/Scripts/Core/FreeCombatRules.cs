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
        public int CurrentChain => chain;
        public void ExpireChain(double musicalBeat)
        {
            if(lastOnBeatHitBeat >= 0 && musicalBeat > lastOnBeatHitBeat + 4.0) chain = 0;
        }
        public int OnBeatHits { get; private set; }
        public int TotalHits { get; private set; }
        public double OnBeatWindow { get; private set; }
        public double PerfectWindow { get; private set; }

        private int lastAttackBeat, lastOnBeatHitBeat, chain;
        int lastSequencedContactBeat = -1;
        long lastDirectLightActionId;
        int beatHitBaseBeat=-1;bool beatHitBaseLanded,beatHitBaseClosed;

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
        public AttackOutcome ResolveSequencedAttack(int sequenceStep,bool heavy,bool onBeat,bool perfect,bool hit,bool finisher,int contactBeat = -1,long directLightActionId=0)
        {
            if(Won||Dead||sequenceStep<1||sequenceStep>3||
                (directLightActionId>0 ? directLightActionId<=lastDirectLightActionId : contactBeat>=0&&contactBeat<=lastSequencedContactBeat))
                return new AttackOutcome(false,false,false,false,false,0,ComboStep);
            // Direct light contacts are idempotent by action, not by a future beat slot.
            // Keep the beat ledger for P and Beat Hit; their existing contracts are unchanged.
            if(directLightActionId>0)lastDirectLightActionId=directLightActionId;
            if(contactBeat>=0)lastSequencedContactBeat=Math.Max(lastSequencedContactBeat,contactBeat);
            ComboStep=sequenceStep;
            int damage=0;
            if(hit)
            {
                TotalHits++;damage=(heavy?3:1)+(onBeat?1:0)+(finisher?1:0);
                if(onBeat){ExpireChain(contactBeat);lastOnBeatHitBeat=contactBeat;OnBeatHits++;chain++;BestChain=Math.Max(BestChain,chain);}else chain=0;
            }
            else chain=0;
            return new AttackOutcome(true,hit,onBeat,perfect,hit&&finisher,damage,ComboStep);
        }

        /// <summary>The already-judged response uses the same scoring and one-contact-per-beat ledger.
        /// No timing is judged again and no synthetic normal attack plan is created.</summary>
        public AttackOutcome ResolveBeatHit(int contactBeat, bool hit, bool perfect)
        {
            if(Won||Dead||contactBeat<0||contactBeat<=lastSequencedContactBeat)
                return new AttackOutcome(false,false,false,false,false,0,ComboStep);
            lastSequencedContactBeat=contactBeat;
            if(!hit){chain=0;return new AttackOutcome(true,false,true,perfect,false,0,ComboStep);}
            ExpireChain(contactBeat);lastOnBeatHitBeat=contactBeat;
            ComboStep=4;TotalHits++;OnBeatHits++;chain++;BestChain=Math.Max(BestChain,chain);
            return new AttackOutcome(true,true,true,perfect,true,3,ComboStep);
        }

        // A combo-ending physical strike is one contact. Timing may upgrade that same
        // contact later within the input grace; it must not count another physical hit.
        public AttackOutcome ResolveBeatHitBase(int contactBeat,bool hit)
        {
            if(Won||Dead||contactBeat<0||contactBeat<=lastSequencedContactBeat)
                return new AttackOutcome(false,false,false,false,false,0,ComboStep);
            lastSequencedContactBeat=beatHitBaseBeat=contactBeat;
            beatHitBaseLanded=hit;beatHitBaseClosed=false;ComboStep=4;
            if(hit)TotalHits++;else chain=0;
            return new AttackOutcome(true,hit,false,false,false,hit?1:0,ComboStep);
        }

        public AttackOutcome UpgradeBeatHit(int contactBeat,bool hit,bool perfect)
        {
            if(Won||Dead||contactBeat<0||contactBeat!=beatHitBaseBeat||contactBeat!=lastSequencedContactBeat||beatHitBaseClosed)
                return new AttackOutcome(false,false,false,false,false,0,ComboStep);
            beatHitBaseClosed=true;
            if(!hit||!beatHitBaseLanded){chain=0;return new AttackOutcome(true,false,true,perfect,false,0,ComboStep);}
            ExpireChain(contactBeat);lastOnBeatHitBeat=contactBeat;
            ComboStep=4;OnBeatHits++;chain++;BestChain=Math.Max(BestChain,chain);
            return new AttackOutcome(true,true,true,perfect,true,2,ComboStep);
        }

        public void CloseBeatHitResponse(int contactBeat)
        {
            if(contactBeat>=0&&contactBeat==beatHitBaseBeat&&contactBeat==lastSequencedContactBeat&&!beatHitBaseClosed){beatHitBaseClosed=true;chain=0;}
        }

        public void BreakCombo() { ClearChain(); }

        public void Hurt(int damage)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (damage == 0 || Won || Dead) return;
            Health = Math.Max(0, Health - damage);
            ClearChain();
        }

        // Healing preserves the current score, combo and musical timing ledger.
        public int RestoreHealth(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (Dead || Won || amount == 0) return 0;
            int before = Health;
            Health = Math.Min(MaxHealth, Health + amount);
            return Health - before;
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
            lastAttackBeat = lastSequencedContactBeat = beatHitBaseBeat = -1;
            lastDirectLightActionId=0;
            beatHitBaseLanded=beatHitBaseClosed=false;
            ClearChain();
        }

        private void ClearChain()
        {
            ComboStep = chain = 0;
            lastOnBeatHitBeat = -1;
        }
    }
}
