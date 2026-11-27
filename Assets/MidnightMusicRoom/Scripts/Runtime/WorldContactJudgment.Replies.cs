using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMusicRoom
{
    public sealed partial class WorldContactJudgment
    {
        Card replyLeft, replyRight;
        CombatPhrasePresentation finalHitHud;
        Transform replyTarget;
        Vector3 replyPoint;
        float replyHeight;
        double breakStart = double.NegativeInfinity;
        bool inviting;
        Volume colorPulse;
        VolumeProfile pulseProfile;
        float criticalWeight, brokenWeight;
        double lastGrade = double.NaN;

        void TickHealthGrade(double now)
        {
            if (!colorPulse || game.Rules == null) return;
            float health = game.Rules.Health / (float)game.Rules.MaxHealth;
            bool playing = game.HasStarted && !game.Paused && !game.Rules.Dead && !game.Rules.Won;
            float target = playing ? Mathf.Clamp01((.4f-health)/.30f) : 0;
            // The one existing colour volume remains the authority. Menus never breathe.
            if (!playing) { criticalWeight=0; colorPulse.weight=0; lastGrade=now; return; }
            double delta = now - lastGrade;
            float dt = delta > 0 ? Mathf.Min((float)delta,.20f) : 0;
            lastGrade = now;
            criticalWeight = Mathf.Lerp(criticalWeight,target,1-Mathf.Exp(-dt*11f));
            colorPulse.weight = Mathf.Max(criticalWeight,brokenWeight);
        }

        void PrepareReplies(Transform group)
        {
            replyLeft = NewCard("RepeatSign_Left", group);
            replyRight = NewCard("RepeatSign_Right", group);
            replyLeft.image = replyRight.image = Load("RepeatWing");
            var camera = game.ActiveCamera;
            if (camera && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                && data.volumeLayerMask.value != 0 && data.renderPostProcessing)
            {
                var go = new GameObject("CadenceAndHealth_Color");
                go.transform.SetParent(group, false);
                int layer = 0;
                while ((data.volumeLayerMask.value & (1 << layer)) == 0) layer++;
                go.layer = layer;
                pulseProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                pulseProfile.Add<ColorAdjustments>().saturation.Override(-78);
                colorPulse = go.AddComponent<Volume>();
                colorPulse.isGlobal = true;
                colorPulse.priority = 90;
                colorPulse.weight = 0;
                colorPulse.sharedProfile = pulseProfile;
            }
            PrepareGuardSigns(group);
            game.GameplayEvent += OnReply;
        }

        void OnReply(string evt)
        {
            if (evt == "CounterReady") counterAt=game.Clock.AudioElapsed;
            if (evt == "BeatHitReady")
            {
                var enemy = game.BeatHitRecipient;
                if (enemy == null) return;
                replyTarget = enemy.Root;
                replyHeight = enemy.HeadHeight * .62f;
                replyPoint = replyTarget.position + Vector3.up * replyHeight;
                inviting = true;
                breakStart = double.NegativeInfinity;
            }
            else if (evt == "BeatHitMiss" || evt == "ParryMiss" || evt == "EchoMiss")
            {
                if (evt == "BeatHitMiss" && replyTarget)
                    replyPoint = replyTarget.position + Vector3.up * replyHeight;
                else
                    replyPoint = game.PlayerPosition + Vector3.up * .87f + game.PlayerFacing * .31f;
                inviting = false;
                replyTarget = null;
                breakStart = game.Clock.AudioElapsed;
            }
            else if (evt == "BeatHit" || evt == "Restart" || evt == "Hurt" || evt == "Lost" || evt == "Won")
                ResetReplies();
        }

        void TickReplies(Transform view, double now)
        {
            TickGuardSigns(view,now);
            if (!finalHitHud) finalHitHud = Object.FindAnyObjectByType<CombatPhrasePresentation>();
            if (finalHitHud)
            {
                // The new pair of target-anchored circles owns Beat Hit. Never stack the
                // older repeat-sign wings or apply a screen-wide penalty for a missed cue.
                replyLeft.renderer.enabled = replyRight.renderer.enabled = false;
                brokenWeight = 0;
                return;
            }
            bool waiting = inviting && game.BeatHitPending && replyTarget;
            float elapsed = (float)(now - breakStart);
            bool breaking = elapsed >= 0 && elapsed < .30f;
            if (!waiting && !breaking) { ResetReplies(); return; }

            float spread, width, roll;
            Color tint;
            if (waiting)
            {
                replyPoint = replyTarget.position + Vector3.up * replyHeight;
                float t = game.BeatHitProgress;
                spread = Mathf.Lerp(.52f,.16f,t*t);
                roll = Mathf.Lerp(14,0,t);
                width = .46f + .18f*t;
                tint = new Color(1.5f, 1.04f + .24f*t, .56f + .18f*t, .90f);
            }
            else
            {
                float t = Mathf.Clamp01(elapsed / .30f);
                spread = .16f + .50f * Mathf.Sqrt(t);
                width = .47f*(1-t*.32f);
                roll = -33*t;
                tint = Color.Lerp(new Color(.97f,.82f,.65f),new Color(.44f,.52f,.61f),Mathf.Clamp01(t*4));
                tint.a = 1 - t*t;
            }
            brokenWeight = breaking ? .18f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed/.30f)) : 0;
            Vector3 point = replyPoint - view.forward * .22f;
            DrawCard(replyLeft,point-view.right*spread,view.rotation*Quaternion.Euler(0,0,roll),width,tint);
            DrawCard(replyRight,point+view.right*spread,view.rotation*Quaternion.Euler(0,0,180-roll),width,tint);
        }

        void ResetReplies()
        {
            inviting = false;
            replyTarget = null;
            breakStart = double.NegativeInfinity;
            brokenWeight = 0;
            if (replyLeft != null) replyLeft.renderer.enabled = replyRight.renderer.enabled = false;
        }

        void DisposeReplies()
        {
            if (game) game.GameplayEvent -= OnReply;
            if (pulseProfile)
            {
                // A runtime profile owns the transient override it created.
                foreach (var effect in pulseProfile.components) Destroy(effect);
                Destroy(pulseProfile);
            }
        }
    }
}
