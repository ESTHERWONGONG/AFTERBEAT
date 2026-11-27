using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        public enum HeartFeedback
        {
            Idle, BeatTick, TimedWhiff, Whiff, OffBeatContact, OnBeatContact,
            PerfectContact, HeavyContact, PoweredContact, BeatHitPending,
            BeatHitSuccess, BeatHitFailure, ChargeReady, ComboFlow, ComboBreak,
            Hurt, ParrySuccess
        }

        public HeartFeedback CurrentFeedback { get; private set; }
        public int CurrentFeedbackTier { get; private set; }
        public float CurrentFeedbackStrength { get; private set; }
        public float CurrentFeedbackScale { get; private set; } = 1;
        public float CurrentStarStrength { get; private set; }
        public bool BeatHitFeedbackPending => feedbackPending;
        public bool ChargeFeedbackReady => feedbackChargeReady;
        public bool PoweredFeedbackActive => feedbackPoweredActive;
        public bool TutorialContactEmphasisActive { get; private set; }
        public int FeedbackReportCount { get; private set; }
        public bool LastContactHit { get; private set; }
        public bool LastContactOnBeat { get; private set; }
        public bool LastContactHeavy { get; private set; }
        public double LastContactAt { get; private set; } = -100;

        HeartFeedback feedbackTransient = HeartFeedback.Idle;
        double feedbackAt = -100, feedbackUntil = -100, feedbackBreakAt = -100;
        double feedbackTierAt = -100, feedbackReadyAt = -100;
        double feedbackPendingAt = -100, feedbackPendingTarget = -100;
        float feedbackDuration;
        bool feedbackHeavy, feedbackPerfect, feedbackPowered, feedbackKilled;
        bool feedbackPending, feedbackChargeReady, feedbackPoweredActive;
        bool feedbackHasRun;
        int feedbackPreviousTier;
        CrestCoreCutout idleCoreCutout;
        readonly CrestCoreCutout[] echoCoreCutouts = new CrestCoreCutout[2];

        struct HeartFrame
        {
            public float success, offBeat, whiff, timedWhiff, hurt, broken;
            public float bounce, heavy, powered, killed, ready, pending, flow, tierFlash;
            public float tutorialHit, tutorialMiss;
            public int tier;
        }

        // Input accuracy is acknowledged immediately, independently of range or future damage.
        // This only accents the health crest; it must not produce contact text or hit statistics.
        public void ReportAcceptedTiming(double now, bool heavy)
        {
            if (!Finite(now)) return;
            ObserveRhythmicHealthContact(now, heavy);
        }

        // A contact is reported once by the controller after its real damage/range decision.
        // An automatic music-note arrival must never call this method.
        public void ReportContact(bool hit, bool onBeat, bool perfect, bool heavy,
                                  bool powered, bool beatHit, bool killed, double now)
        {
            if (!Finite(now)) return;
            FeedbackReportCount++;
            if (onBeat) ObserveRhythmicHealthContact(now, heavy);
            LastContactHit = hit;
            LastContactOnBeat = onBeat;
            LastContactHeavy = heavy;
            LastContactAt = now;
            feedbackHeavy = heavy;
            feedbackPerfect = perfect;
            feedbackPowered = powered;
            feedbackKilled = hit && killed;
            if (beatHit) feedbackPending = false;
            HeartFeedback kind;
            float duration;
            if (!hit)
            {
                kind = onBeat ? HeartFeedback.TimedWhiff : HeartFeedback.Whiff;
                duration = heavy ? .38f : .25f;
            }
            else if (!onBeat)
            {
                kind = HeartFeedback.OffBeatContact;
                duration = heavy ? .34f : .22f;
            }
            else
            {
                kind = beatHit ? HeartFeedback.BeatHitSuccess : powered ? HeartFeedback.PoweredContact :
                    heavy ? HeartFeedback.HeavyContact : perfect ? HeartFeedback.PerfectContact : HeartFeedback.OnBeatContact;
                duration = beatHit ? .60f : powered ? .54f : heavy ? .46f : .28f;
            }
            SetHeartTransient(kind, now, duration);
        }

        // These are exact GameplayEvent names, not player-visible strings.
        // Real hit/miss judgement is supplied through ReportContact, never inferred here.
        public void NotifyFeedbackEvent(string message, double now)
        {
            if (!Finite(now) || String.IsNullOrEmpty(message)) return;
            switch (message)
            {
                case "Restart":
                case "Ready":
                case "Lost":
                case "Won":
                    ResetHeartFeedback();
                    return;
                case "LessonTimingHit":
                    ObserveRhythmicHealthContact(now, false);
                    feedbackHeavy = feedbackPerfect = feedbackPowered = feedbackKilled = false;
                    SetHeartTransient(HeartFeedback.OnBeatContact, now, .28f);
                    return;
                case "LessonTimingMiss":
                    SetHeartTransient(HeartFeedback.Whiff, now, .25f);
                    return;
                case "BeatHitReady":
                    feedbackPending = true;
                    feedbackPendingAt = now;
                    feedbackPendingTarget = -100;
                    CurrentFeedback = HeartFeedback.BeatHitPending;
                    return;
                case "BeatHit":
                    feedbackPending = false;
                    // ResolveBeatHit emits this only after damage was applied. The matching
                    // ReportContact may arrive later in the same frame and supplies its flags.
                    SetHeartTransient(HeartFeedback.BeatHitSuccess, now, .60f);
                    return;
                case "BeatHitMiss":
                    feedbackPending = false;
                    SetHeartTransient(HeartFeedback.BeatHitFailure, now, .43f);
                    return;
                case "GrooveReady":
                    feedbackChargeReady = true;
                    feedbackReadyAt = now;
                    return;
                case "PoweredHeavyStarted":
                    feedbackChargeReady = false;
                    feedbackPoweredActive = true;
                    return;
                case "Hurt":
                    feedbackPending = false;
                    BeginComboBreak(now);
                    SetHeartTransient(HeartFeedback.Hurt, now, .46f);
                    return;
                case "Miss":
                    BeginComboBreak(now);
                    return;
                case "Parry":
                case "EchoSuccess":
                    feedbackHeavy = feedbackPerfect = feedbackPowered = feedbackKilled = false;
                    SetHeartTransient(HeartFeedback.ParrySuccess, now, .30f);
                    return;
                case "AttackCancelled":
                    feedbackPoweredActive = false;
                    return;
            }
        }

        void SetHeartTransient(HeartFeedback kind, double now, float duration)
        {
            // A same-frame outgoing contact should not turn a player's hurt cue into success.
            if (feedbackTransient == HeartFeedback.Hurt && now < feedbackAt + .14 && kind != HeartFeedback.Hurt)
                return;
            feedbackTransient = kind;
            feedbackAt = now;
            feedbackDuration = duration;
            feedbackUntil = now + duration;
            CurrentFeedback = kind;
        }

        static int ComboFeedbackTier(int count) => count >= 10 ? 3 : count >= 6 ? 2 : count >= 3 ? 1 : 0;

        void ObserveComboFeedback(int count, double now)
        {
            int next = ComboFeedbackTier(count);
            if (next > feedbackPreviousTier) feedbackTierAt = now;
            feedbackPreviousTier = next;
            CurrentFeedbackTier = next;
        }

        void BeginComboBreak(double now)
        {
            if (!combatHudVisible || !hasSongTime || !feedbackHasRun || comboCount <= 0 || !Finite(now)) return;
            // Miss and ClearCombo can both report the same loss in one frame.
            if (Math.Abs(feedbackBreakAt - now) > .02) feedbackBreakAt = now;
            CurrentFeedbackTier = feedbackPreviousTier = 0;
        }

        void ResetHeartFeedback()
        {
            feedbackTransient = CurrentFeedback = HeartFeedback.Idle;
            feedbackAt = feedbackUntil = feedbackBreakAt = feedbackTierAt = feedbackReadyAt = -100;
            feedbackPendingAt = feedbackPendingTarget = LastContactAt = -100;
            feedbackDuration = 0;
            feedbackPending = feedbackChargeReady = feedbackPoweredActive = feedbackHasRun = false;
            feedbackHeavy = feedbackPerfect = feedbackPowered = feedbackKilled = false;
            LastContactHit = LastContactOnBeat = LastContactHeavy = false;
            CurrentFeedbackTier = feedbackPreviousTier = FeedbackReportCount = 0;
            CurrentFeedbackStrength = CurrentStarStrength = 0;
            CurrentFeedbackScale = CurrentArrivalStarScale = 1;
            CurrentArrivalStarStrength = 0;
            TutorialContactEmphasisActive = false;
        }

        HeartFrame SampleHeartFeedback(FreeCombatHudSnapshot snapshot, int beat, double now, float age, float interval, float glow)
        {
            var sample = new HeartFrame();
            if (snapshot == null || !combatHudVisible)
            {
                CurrentFeedback = HeartFeedback.Idle;
                CurrentFeedbackTier = 0;
                CurrentFeedbackStrength = 0;
                TutorialContactEmphasisActive = false;
                return sample;
            }
            feedbackHasRun = true;
            if (comboCount > 0 && now >= comboUntil)
                ClearCombo(); // Expiration is a visible release, not a permanent combo glow.
            bool charged = snapshot.GrooveFull && !snapshot.PoweredAttackActive;
            if (charged && !feedbackChargeReady) feedbackReadyAt = now;
            feedbackChargeReady = charged;
            feedbackPoweredActive = snapshot.PoweredAttackActive;
            // The controller owns cue lifetime, including cancellation without a BeatHitMiss.
            if (chargeSource && !chargeSource.BeatHitPending)
            {
                feedbackPending = false;
                feedbackPendingTarget = -100;
            }
            if (feedbackPending)
            {
                if (feedbackPendingTarget < -99)
                    feedbackPendingTarget = chargeSource && chargeSource.BeatHitPending
                        ? chargeSource.BeatHitTargetSongTime
                        : BeatTime(snapshot, PreviousBeat(snapshot, feedbackPendingAt) + 1);
                // The controller normally emits BeatHitMiss. Bound a missing notification so
                // a stale pending presentation cannot remain lit forever.
                if (now > feedbackPendingTarget + Math.Max(.25, interval * .7))
                    feedbackPending = false;
            }

            bool active = now >= feedbackAt && now < feedbackUntil;
            float transientAge = (float)(now - feedbackAt);
            float tail = active ? Tail(transientAge, feedbackDuration) : 0;
            float impulse = active ? BeatBreath(transientAge, feedbackDuration) : 0;
            var state = active ? feedbackTransient : HeartFeedback.Idle;
            switch (state)
            {
                case HeartFeedback.TimedWhiff: sample.timedWhiff = tail; sample.whiff = tail; break;
                case HeartFeedback.Whiff: sample.whiff = tail; break;
                case HeartFeedback.OffBeatContact: sample.offBeat = tail; sample.bounce = impulse * .045f; break;
                case HeartFeedback.OnBeatContact:
                case HeartFeedback.PerfectContact:
                case HeartFeedback.HeavyContact:
                case HeartFeedback.PoweredContact:
                case HeartFeedback.BeatHitSuccess:
                case HeartFeedback.ParrySuccess:
                    sample.success = tail;
                    sample.heavy = feedbackHeavy ? tail : 0;
                    sample.powered = feedbackPowered || state == HeartFeedback.PoweredContact || state == HeartFeedback.BeatHitSuccess ? tail : 0;
                    sample.killed = feedbackKilled ? tail : 0;
                    sample.bounce = impulse * (state == HeartFeedback.BeatHitSuccess ? .18f : feedbackHeavy ? .14f : .095f);
                    break;
                case HeartFeedback.BeatHitFailure: sample.whiff = tail; sample.broken = tail; break;
                case HeartFeedback.Hurt: sample.hurt = tail; break;
            }
            sample.broken = Mathf.Max(sample.broken, Tail((float)(now - feedbackBreakAt), .44f));
            bool chained = comboCount >= 3 && now >= comboAt && now < comboUntil;
            sample.tier = chained ? ComboFeedbackTier(comboCount) : 0;
            CurrentFeedbackTier = sample.tier;
            sample.flow = sample.tier == 0 ? 0 : (.10f + .10f * sample.tier) * (.68f + .32f * glow);
            sample.tierFlash = sample.tier > 0 ? Tail((float)(now - feedbackTierAt), .36f) : 0;
            sample.ready = feedbackChargeReady ? .24f + .12f * glow + .18f * Tail((float)(now - feedbackReadyAt), .42f) : 0;
            if (feedbackPending)
            {
                float progress = Mathf.Clamp01((float)((now - feedbackPendingAt) / Math.Max(.1, feedbackPendingTarget - feedbackPendingAt)));
                sample.pending = .25f + .55f * progress;
            }

            TutorialContactEmphasisActive = snapshot.TutorialActive && snapshot.TutorialEnemyNear;
            if (TutorialContactEmphasisActive)
            {
                float tutorialAge = (float)(now - snapshot.TutorialContactAt);
                float tutorialTail = Tail(tutorialAge, .40f);
                if (snapshot.TutorialContactResult > 0) sample.tutorialHit = tutorialTail;
                else if (snapshot.TutorialContactResult < 0) sample.tutorialMiss = tutorialTail;
            }
            if (!active)
            {
                state = sample.broken > .01f ? HeartFeedback.ComboBreak : feedbackPending ? HeartFeedback.BeatHitPending :
                    feedbackChargeReady ? HeartFeedback.ChargeReady : sample.tier > 0 ? HeartFeedback.ComboFlow :
                    glow > .02f ? HeartFeedback.BeatTick : HeartFeedback.Idle;
            }
            CurrentFeedback = state;
            CurrentFeedbackStrength = Mathf.Max(Mathf.Max(tail, sample.pending), Mathf.Max(Mathf.Max(sample.ready, sample.flow),
                Mathf.Max(sample.broken, Mathf.Max(sample.tutorialHit, sample.tutorialMiss))));
            return sample;
        }
    }

    // Cuts only the baked centre star out of the existing idle picture. Its orbit pixels are
    // untouched; the existing StarCore Image supplies the independently controlled heartbeat.
    // This is a mesh hole, not a dark patch, so real scene pixels remain visible through a whiff.
    internal sealed class CrestCoreCutout : BaseMeshEffect
    {
        bool cutout = true;
        readonly List<UIVertex> source = new List<UIVertex>(6);
        public void SetCutout(bool value)
        {
            if (cutout == value) return;
            cutout = value;
            if (graphic) graphic.SetVerticesDirty();
        }
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || !cutout || vh.currentVertCount == 0) return;
            source.Clear();
            vh.GetUIVertexStream(source);
            if (source.Count == 0) return;
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            Vector2 uvMin = Vector2.one * float.PositiveInfinity, uvMax = Vector2.one * float.NegativeInfinity;
            foreach (var v in source)
            {
                left = Mathf.Min(left, v.position.x); right = Mathf.Max(right, v.position.x);
                bottom = Mathf.Min(bottom, v.position.y); top = Mathf.Max(top, v.position.y);
                uvMin = Vector2.Min(uvMin, (Vector2)v.uv0); uvMax = Vector2.Max(uvMax, (Vector2)v.uv0);
            }
            if (right <= left || top <= bottom) return;
            var basis = source[0];
            vh.Clear();
            const float hole = 36f;
            float x0 = Mathf.Clamp(-hole, left, right), x1 = Mathf.Clamp(hole, left, right);
            float y0 = Mathf.Clamp(-hole, bottom, top), y1 = Mathf.Clamp(hole, bottom, top);
            AddPanel(vh, left, y1, right, top, left, bottom, right, top, uvMin, uvMax, basis);
            AddPanel(vh, left, bottom, right, y0, left, bottom, right, top, uvMin, uvMax, basis);
            AddPanel(vh, left, y0, x0, y1, left, bottom, right, top, uvMin, uvMax, basis);
            AddPanel(vh, x1, y0, right, y1, left, bottom, right, top, uvMin, uvMax, basis);
        }
        static void AddPanel(VertexHelper vh, float x0, float y0, float x1, float y1,
                             float left, float bottom, float right, float top,
                             Vector2 uvMin, Vector2 uvMax, UIVertex basis)
        {
            if (x1 <= x0 || y1 <= y0) return;
            int first = vh.currentVertCount;
            AddVertex(vh, x0, y0, left, bottom, right, top, uvMin, uvMax, basis);
            AddVertex(vh, x0, y1, left, bottom, right, top, uvMin, uvMax, basis);
            AddVertex(vh, x1, y1, left, bottom, right, top, uvMin, uvMax, basis);
            AddVertex(vh, x1, y0, left, bottom, right, top, uvMin, uvMax, basis);
            vh.AddTriangle(first, first + 1, first + 2); vh.AddTriangle(first + 2, first + 3, first);
        }
        static void AddVertex(VertexHelper vh, float x, float y, float left, float bottom, float right, float top,
                              Vector2 uvMin, Vector2 uvMax, UIVertex vertex)
        {
            vertex.position = new Vector3(x, y, vertex.position.z);
            vertex.uv0 = new Vector2(Mathf.Lerp(uvMin.x, uvMax.x, (x-left)/(right-left)),
                Mathf.Lerp(uvMin.y, uvMax.y, (y-bottom)/(top-bottom)));
            vh.AddVert(vertex);
        }
    }
}
