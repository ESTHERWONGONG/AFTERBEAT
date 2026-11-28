using System;
using MidnightMusicRoom.Core;
using TMPro;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Passive input phrase and final Beat Hit cue. All motion uses the authoritative song clock.</summary>
    public sealed class CombatPhrasePresentation : MonoBehaviour
    {
        const int MaxLinks = 6;
        public bool showCombatInstructionText;
        const float BeatHitCelebrationSeconds = .50f;
        RectTransform canvasRoot, phraseRoot, cueRoot, inputRoot;
        CanvasGroup phraseGroup, cueGroup, inputGroup;
        TextMeshProUGUI phraseTitle, inputGrade, contactGrade, queueLabel, cueKey, cueTitle;
        Material cueTitleMaterial;
        bool phraseCompleted;
        readonly TextMeshProUGUI[] keys = new TextMeshProUGUI[MaxLinks];
        readonly PhraseKeyGraphic[] keyFrames = new PhraseKeyGraphic[MaxLinks];
        readonly char[] links = new char[MaxLinks];
        readonly int[] results = new int[MaxLinks];
        readonly double[] linkTimes = new double[MaxLinks];
        BeatHitConvergenceGraphic rings;
        AcceptedTimingNoteGraphic timingNote;
        FreeRhythmCombatController game;
        Transform recipient;
        Vector3 cueWorld;
        float recipientHeight;
        int linkCount, cueSerial, successfulCueSerial = -1;
        long observedPlan;
        double lastSong = double.NaN, phraseAt = -100, inputAt = -100, contactAt = -100;
        double cueOpened = -100, cueTarget = -100, successAt = -100, failureAt = -100;
        bool onBeatInput, perfectInput, contactHit, contactOnBeat, contactBeatHit;

        public string DisplayPhrase { get; private set; } = "";
        public bool BeatHitCueVisible => cueGroup && cueGroup.alpha > .001f;
        public bool AcceptedTimingVisible => inputGroup && inputGroup.alpha > .001f;
        public bool PhraseVisible => phraseGroup && phraseGroup.alpha > .001f;
        public bool BeatHitBurstVisible { get; private set; }
        public float CueConvergence { get; private set; }
        public double CueTargetSongTime => cueTarget;
        public double InputFeedbackSongTime => inputAt;
        public string InputFeedbackText => inputGrade ? inputGrade.text : "";
        public Vector3 CueWorldPosition => cueWorld;
        public int AcceptedInputReports { get; private set; }
        public int SuccessfulBeatHitBursts { get; private set; }

        public static CombatPhrasePresentation Create(RectTransform parent, TMP_FontAsset face)
        {
            var go = new GameObject("CombatPhraseAndBeatHit", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var passive = go.GetComponent<CanvasGroup>();
            passive.interactable = passive.blocksRaycasts = false;
            var value = go.AddComponent<CombatPhrasePresentation>();
            value.canvasRoot = parent;
            value.Build(face ? face : TMP_Settings.defaultFontAsset);
            value.ResetPresentation();
            return value;
        }

        public void Bind(FreeRhythmCombatController owner)
        {
            if (game == owner) return;
            if (game) game.GameplayEvent -= OnGameplayEvent;
            game = owner;
            if (game) game.GameplayEvent += OnGameplayEvent;
            ResetPresentation();
        }

        // Called only for an accepted input, including a queued one. Contact is a different signal.
        public void ReportAcceptedAttack(RhythmAttackPlan plan, bool buffered)
        {
            if (plan == null) return;
            inputAt = plan.InputSongTime;
            onBeatInput = plan.OnBeat; perfectInput = plan.Perfect;
            inputGrade.text = showCombatInstructionText && plan.OnBeat ? "JUST TIMING" : "";
            AcceptedInputReports++;
        }

        public void ReportStartedAttack(RhythmAttackPlan plan)
        {
            if (plan != null) ObservePlan(plan, plan.StartSongTime);
        }

        public void ReportContact(bool hit, bool onBeat, bool beatHit, double now, int sequenceStep = 0)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) return;
            contactAt = now; contactHit = hit; contactOnBeat = onBeat; contactBeatHit = beatHit;
            // Contact FX can flush after the next action Started in this frame. Attribute
            // its mark to the actual resolved step, never whichever key happens to be last.
            if (!beatHit && sequenceStep > 0 && sequenceStep <= linkCount)
                results[sequenceStep - 1] = hit ? onBeat ? 3 : 2 : 4;
            contactGrade.text = beatHit && hit ? "BEAT HIT" : hit ? "HIT" : "";
            // Never celebrate mere ring alignment or accepted input as a physical hit.
            if (beatHit && hit) StartSuccess(now);
        }

        void OnGameplayEvent(string name)
        {
            if (!game || game.Clock == null) return;
            double now = game.Clock.AudioElapsed;
            if (name == "BeatHitReady")
            {
                var target = game.BeatHitRecipient;
                if (target == null || !target.Root) return;
                recipient = target.Root; recipientHeight = target.HeadHeight * .64f;
                cueWorld = recipient.position + Vector3.up * recipientHeight;
                cueOpened = now; cueTarget = game.BeatHitTargetSongTime; cueSerial++;
                successAt = failureAt = -100;
                cueTitle.text = showCombatInstructionText ? "BEAT HIT\n<size=12>O · WHEN RINGS MEET</size>" : ""; cueKey.text = "O";
            }
            else if (name == "BeatHit") StartSuccess(now);
            else if (name == "BeatHitMiss")
            {
                if (recipient) cueWorld = recipient.position + Vector3.up * recipientHeight;
                recipient = null; failureAt = now; successAt = -100;
            }
            else if (name == "Hurt")
            {
                recipient = null; cueOpened = cueTarget = -100;
                phraseAt = now - 1.5; phraseCompleted = false; failureAt = successAt = -100;
            }
            else if (name == "Restart" || name == "Ready" || name == "Lost" || name == "Won") ResetPresentation();
        }

        void StartSuccess(double now)
        {
            // The controller's BeatHit event and its contact report describe the same one impact.
            if (successfulCueSerial == cueSerial) return;
            successfulCueSerial = cueSerial;
            if (recipient) cueWorld = recipient.position + Vector3.up * recipientHeight;
            recipient = null; successAt = now; failureAt = -100;
            // Preserve the completed inputs long enough to connect the phrase with its payoff.
            phraseAt = now; phraseCompleted = true;
            cueKey.text = ""; cueTitle.text = "BEAT HIT!";
            SuccessfulBeatHitBursts++;
        }

        void ObservePlan(RhythmAttackPlan plan, double now)
        {
            if (plan == null || plan.Id == observedPlan) return;
            observedPlan = plan.Id; phraseCompleted = false;
            int step = Mathf.Clamp(plan.SequenceStep, 1, MaxLinks);
            if (step == 1 || step > linkCount + 1)
            {
                Array.Clear(links, 0, links.Length); Array.Clear(results, 0, results.Length);
                for (int i = 0; i < linkTimes.Length; i++) linkTimes[i] = -100;
                linkCount = 0;
            }
            // LastComboPhrase is the controller's presentation contract and supports future branches.
            string phrase = game.LastComboPhrase ?? "";
            int parsed = 0;
            for (int i = 0; i < phrase.Length && parsed < MaxLinks; i++)
                if (phrase[i] == 'O' || phrase[i] == 'P') links[parsed++] = phrase[i];
            links[step - 1] = plan.Kind == RhythmAttackKind.Heavy ? 'P' : 'O';
            linkCount = Math.Max(step, Math.Min(parsed, MaxLinks));
            results[step - 1] = plan.OnBeat ? 1 : 2;
            linkTimes[step - 1] = now; phraseAt = now;
            DisplayPhrase = new string(links, 0, linkCount);
        }

        public void Render(FreeCombatHudSnapshot snapshot)
        {
            if (snapshot == null || !game || game.Clock == null) { Hide(); return; }
            double now = snapshot.SongTime;
            if (double.IsNaN(now) || double.IsInfinity(now)) { Hide(); return; }
            if (!double.IsNaN(lastSong) && now < lastSong - .001) ResetPresentation();
            lastSong = now;
            bool visible = snapshot.Mode == "Running" && (snapshot.LessonStage < 0 || snapshot.LessonStage >= 2)
                && !game.TutorialCameraActive && !game.TutorialTransitionActive && !game.BossEntryTransitionActive;
            if (!visible) { Hide(); return; }
            RenderPhrase(snapshot, now);
            RenderAcceptedTiming(now);
            RenderCue(now);
        }

        void RenderPhrase(FreeCombatHudSnapshot snapshot, double now)
        {
            double keep = Math.Max(1.5, 3 * 60 / Math.Max(20, snapshot.Bpm));
            float age = (float)(now - phraseAt);
            bool held = game.ActiveAttack != null || game.BeatHitPending;
            phraseGroup.alpha = held ? 1 : Mathf.Clamp01((float)((keep - age) / .28));
            float scale = Mathf.Min(canvasRoot.rect.height / 900f, canvasRoot.rect.width / 800f);
            phraseRoot.localScale = Vector3.one * scale;
            phraseTitle.enabled = showCombatInstructionText;
            phraseTitle.text = game.BeatHitPending ? "FINISH THE PHRASE" : phraseCompleted ? "PHRASE COMPLETE" : "ATTACK PHRASE";
            float x = 0;
            for (int i = 0; i < MaxLinks; i++)
            {
                bool active = i < linkCount && links[i] != '\0';
                keys[i].transform.parent.gameObject.SetActive(active);
                if (!active) continue;
                float width = links[i] == 'P' ? 64 : 44;
                var box = (RectTransform)keys[i].transform.parent;
                box.anchoredPosition = new Vector2(x, 0); box.sizeDelta = new Vector2(width, 44);
                keys[i].text = links[i].ToString();
                float pop = Mathf.Exp(-Mathf.Max(0, (float)(now - linkTimes[i])) * 15);
                box.localScale = Vector3.one * (1 + .13f * pop);
                Color tone = results[i] == 4 ? new Color(.55f, .55f, .59f) : results[i] == 2 ? new Color(.65f, .57f, .44f) : LessonGoldMesh.Pale;
                keys[i].color = tone;
                keyFrames[i].SetState(links[i] == 'P' ? 2 : 1, results[i], pop);
                x += width + 13;
            }
            queueLabel.enabled = showCombatInstructionText;
            queueLabel.text = string.IsNullOrEmpty(snapshot.BufferedAction) ? "" : snapshot.BufferedAction.Contains("Heavy") ? "P  NEXT" : "O  NEXT";
            queueLabel.rectTransform.anchoredPosition = new Vector2(Mathf.Min(x + 6, 450), -1);
            queueLabel.color = LessonGoldMesh.Alpha(LessonGoldMesh.Gold, .70f);
            float contactAge = (float)(now - contactAt);
            contactGrade.enabled = showCombatInstructionText && contactAge >= 0 && contactAge < .38f && !contactBeatHit;
            if (contactGrade.enabled) contactGrade.color = LessonGoldMesh.Alpha(contactHit && contactOnBeat ? LessonGoldMesh.Gold : new Color(.58f, .56f, .52f), 1 - Mathf.Clamp01(contactAge / .38f));
        }

        void RenderAcceptedTiming(double now)
        {
            float age = (float)(now - inputAt);
            // Missed timing is not a red failure popup: the normal action still plays.
            if (!onBeatInput || age < 0 || age >= .38f || !game.ActiveCamera)
            { inputGroup.alpha = 0; return; }
            var camera = game.ActiveCamera;
            Vector3 world = game.PlayerPosition + Vector3.up * 1.12f + camera.transform.right * .37f;
            var point = camera.WorldToScreenPoint(world);
            var canvas = canvasRoot.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (point.z <= camera.nearClipPlane || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, point, uiCamera, out var local))
            { inputGroup.alpha = 0; return; }
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .38f, age));
            inputGroup.alpha = fade;
            inputRoot.anchoredPosition = local + Vector2.up * (age * 21);
            float unit = Mathf.Min(canvasRoot.rect.height / 900f, canvasRoot.rect.width / 800f);
            inputRoot.localScale = Vector3.one * unit * (1 + (perfectInput ? .17f : .10f) * Mathf.Exp(-age * 18));
            timingNote.SetAccent(Mathf.Exp(-age * 15), perfectInput);
            inputGrade.color = perfectInput ? LessonGoldMesh.Pale : LessonGoldMesh.Gold;
        }

        void RenderCue(double now)
        {
            bool pending = game.BeatHitPending && recipient;
            float successAge = (float)(now - successAt), failureAge = (float)(now - failureAt);
            bool success = successAge >= 0 && successAge < BeatHitCelebrationSeconds;
            bool failure = failureAge >= 0 && failureAge < .22f;
            BeatHitBurstVisible = success;
            if (!pending && !success && !failure) { cueGroup.alpha = 0; return; }
            if (pending)
            {
                cueWorld = recipient.position + Vector3.up * recipientHeight;
                cueTarget = game.BeatHitTargetSongTime;
            }
            var camera = game.ActiveCamera;
            if (!camera) { cueGroup.alpha = 0; return; }
            Vector3 point = camera.WorldToScreenPoint(cueWorld);
            if (point.z <= camera.nearClipPlane || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height)
            { cueGroup.alpha = 0; return; }
            var canvas = canvasRoot.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, point, uiCamera, out var local)) { cueGroup.alpha = 0; return; }
            float unit = Mathf.Min(canvasRoot.rect.height / 900f, canvasRoot.rect.width / 800f);
            // Keep both circles AND the instruction readable near the viewport edge.
            // This only shifts the overlay; the recipient and DSP hit target are untouched.
            Rect safe = canvasRoot.rect;
            local.x = Mathf.Clamp(local.x, safe.xMin + 130 * unit, safe.xMax - 130 * unit);
            local.y = Mathf.Clamp(local.y, safe.yMin + 120 * unit, safe.yMax - 170 * unit);
            cueRoot.anchoredPosition = local;
            cueRoot.localScale = Vector3.one * unit;
            cueGroup.alpha = 1;
            CueConvergence = Mathf.Clamp01((float)((now - cueOpened) / Math.Max(.001, cueTarget - cueOpened)));
            float targetAge = (float)(now - cueTarget);
            // White coincidence is just a timing target. Gold sparks require the actual damage event.
            float coincidence = pending ? Mathf.Clamp01(1 - Mathf.Abs(targetAge) / .065f) : 0;
            rings.SetCue(CueConvergence, coincidence, success ? successAge / BeatHitCelebrationSeconds : -1, failure ? failureAge / .22f : -1);
            cueKey.enabled = pending;
            cueTitle.color = LessonGoldMesh.Alpha(success ? LessonGoldMesh.Pale : LessonGoldMesh.Gold,
                success ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, BeatHitCelebrationSeconds, successAge)) : failure ? 1 - failureAge / .22f : 1);
        }

        public void ResetPresentation()
        {
            Array.Clear(links, 0, links.Length); Array.Clear(results, 0, results.Length);
            for (int i = 0; i < linkTimes.Length; i++) linkTimes[i] = -100;
            linkCount = cueSerial = 0; successfulCueSerial = -1; observedPlan = 0; DisplayPhrase = ""; recipient = null;
            lastSong = double.NaN;
            phraseAt = inputAt = contactAt = cueOpened = cueTarget = successAt = failureAt = -100;
            CueConvergence = 0; BeatHitBurstVisible = false; phraseCompleted = false;
            AcceptedInputReports = SuccessfulBeatHitBursts = 0;
            Hide();
        }

        void Hide() {
            BeatHitBurstVisible = false; if (phraseGroup) phraseGroup.alpha = 0; if (cueGroup) cueGroup.alpha = 0; if (inputGroup) inputGroup.alpha = 0; }
        void OnDestroy()
        {
            if (game) game.GameplayEvent -= OnGameplayEvent;
            if (cueTitleMaterial) Destroy(cueTitleMaterial);
        }

        void Build(TMP_FontAsset font)
        {
            phraseRoot = Rect("AttackPhrase", transform, new Vector2(0, .34f), new Vector2(84, 0), new Vector2(460, 96));
            phraseRoot.pivot = new Vector2(0, .5f);
            phraseGroup = phraseRoot.gameObject.AddComponent<CanvasGroup>();
            phraseGroup.interactable = phraseGroup.blocksRaycasts = false;
            phraseTitle = Label("PhraseLabel", phraseRoot, new Vector2(0, 40), new Vector2(400, 24), "ATTACK PHRASE", 13, font, TextAlignmentOptions.Left);
            for (int i = 0; i < MaxLinks; i++)
            {
                var key = Rect("AttackLink" + i, phraseRoot, new Vector2(0, .5f), new Vector2(i * 57, 0), new Vector2(44, 44));
                key.pivot = new Vector2(0, .5f);
                keyFrames[i] = key.gameObject.AddComponent<PhraseKeyGraphic>(); keyFrames[i].raycastTarget = false;
                keys[i] = Label("Key", key, Vector2.zero, new Vector2(44, 44), "O", 27, font, TextAlignmentOptions.Center);
                var k = keys[i].rectTransform; k.anchorMin = Vector2.zero; k.anchorMax = Vector2.one; k.offsetMin = k.offsetMax = Vector2.zero;
            }
            contactGrade = Label("ResolvedContact", phraseRoot, new Vector2(0, -43), new Vector2(200, 28), "", 13, font, TextAlignmentOptions.Left);
            queueLabel = Label("BufferedInput", phraseRoot, new Vector2(300, 0), new Vector2(110, 40), "", 14, font, TextAlignmentOptions.Left);
            inputRoot = Rect("JustTiming_AtPlayer", transform, Vector2.one * .5f, Vector2.zero, new Vector2(140, 60));
            inputGroup = inputRoot.gameObject.AddComponent<CanvasGroup>(); inputGroup.interactable = inputGroup.blocksRaycasts = false;
            timingNote = inputRoot.gameObject.AddComponent<AcceptedTimingNoteGraphic>(); timingNote.raycastTarget = false;
            inputGrade = Label("AcceptedInputTiming", inputRoot, new Vector2(10, -29), new Vector2(170, 25), "", 12, font, TextAlignmentOptions.Center, true);
            cueRoot = Rect("BeatHit_TargetCue", transform, Vector2.one * .5f, Vector2.zero, new Vector2(252, 252));
            cueGroup = cueRoot.gameObject.AddComponent<CanvasGroup>(); cueGroup.interactable = cueGroup.blocksRaycasts = false;
            rings = cueRoot.gameObject.AddComponent<BeatHitConvergenceGraphic>(); rings.raycastTarget = false;
            cueKey = Label("BeatHitKey", cueRoot, Vector2.zero, new Vector2(64, 64), "O", 34, font, TextAlignmentOptions.Center, true);
            cueTitle = Label("BeatHitLabel", cueRoot, new Vector2(0, 135), new Vector2(240, 50), "BEAT HIT", 18, font, TextAlignmentOptions.Center, true);
            // Bright world lights may sit behind the cue. Own this small outline material;
            // the shared font, original Combo material, and every other label stay unchanged.
            if (cueTitle.fontSharedMaterial)
            {
                cueTitleMaterial = new Material(cueTitle.fontSharedMaterial) { name = "BeatHitCueTitle_Outline_Runtime" };
                cueTitleMaterial.SetColor("_OutlineColor", new Color(.055f, .04f, .025f, 1));
                cueTitleMaterial.SetFloat("_OutlineWidth", .16f);
                cueTitleMaterial.EnableKeyword("OUTLINE_ON");
                cueTitle.fontSharedMaterial = cueTitleMaterial;
                cueKey.fontSharedMaterial = cueTitleMaterial;
                cueTitle.UpdateMeshPadding();
                cueKey.UpdateMeshPadding();
            }
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)go.transform;
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = anchor; r.pivot = Vector2.one * .5f;
            r.anchoredPosition = position; r.sizeDelta = size; return r;
        }

        static TextMeshProUGUI Label(string name, Transform parent, Vector2 position, Vector2 size,
            string value, float fontSize, TMP_FontAsset font, TextAlignmentOptions alignment, bool centered = false)
        {
            var rect = Rect(name, parent, centered ? Vector2.one * .5f : new Vector2(0, .5f), position, size);
            if (!centered) rect.pivot = new Vector2(0, .5f);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>(); text.font = font;
            text.fontSize = fontSize; text.text = value; text.alignment = alignment;
            text.color = LessonGoldMesh.Pale; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Truncate;
            text.enableAutoSizing = false; return text;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class AcceptedTimingNoteGraphic : UnityEngine.UI.MaskableGraphic
    {
        float accent; bool perfect;
        internal void SetAccent(float value, bool exact) { accent = value; perfect = exact; SetVerticesDirty(); }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper v)
        {
            v.Clear(); Vector2 c = rectTransform.rect.center;
            Color ink = perfect ? LessonGoldMesh.Pale : LessonGoldMesh.Gold;
            LessonGoldMesh.Line(v, c + new Vector2(6, -6), c + new Vector2(6, 20), 2.6f, ink);
            LessonGoldMesh.Quad(v, c + new Vector2(6, 20), c + new Vector2(20, 13), c + new Vector2(20, 6), c + new Vector2(6, 13), ink);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2 / 12, b = (i + 1) * Mathf.PI * 2 / 12;
                var center = c + new Vector2(1, -7);
                LessonGoldMesh.Quad(v, center, center + new Vector2(Mathf.Cos(a) * 7, Mathf.Sin(a) * 4.5f),
                    center + new Vector2(Mathf.Cos(b) * 7, Mathf.Sin(b) * 4.5f), center, ink);
            }
            if (perfect) LessonGoldMesh.Star(v, c + new Vector2(28, 15), 3 + 3 * accent, LessonGoldMesh.Alpha(ink, .9f));
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PhraseKeyGraphic : UnityEngine.UI.MaskableGraphic
    {
        int beats, state; float accent;
        internal void SetState(int duration, int result, float pop)
        { beats = duration; state = result; accent = pop; SetVerticesDirty(); }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper v)
        {
            v.Clear(); var r = rectTransform.rect;
            Color ink = state == 4 ? new Color(.45f, .48f, .53f, .65f) : state == 2 ? new Color(.60f, .49f, .32f, .68f) : LessonGoldMesh.Gold;
            ink.a = Mathf.Clamp01(ink.a * .65f + .35f * accent);
            Vector2 a = new Vector2(r.xMin + 2, r.yMin + 3), b = new Vector2(r.xMax - 2, r.yMax - 3);
            LessonGoldMesh.Line(v, a, new Vector2(b.x, a.y), state == 3 ? 1.8f : 1.1f, ink);
            LessonGoldMesh.Line(v, a, a + Vector2.up * 9, 1.1f, ink);
            LessonGoldMesh.Line(v, new Vector2(b.x, a.y), new Vector2(b.x, a.y + 9), 1.1f, ink);
            for (int i = 0; i < beats; i++)
                LessonGoldMesh.Star(v, new Vector2(r.center.x + (i - (beats - 1) * .5f) * 9, r.yMin - 4), 2, ink);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class BeatHitConvergenceGraphic : UnityEngine.UI.MaskableGraphic
    {
        float convergence, coincidence, burst, failure;
        internal void SetCue(float progress, float matched, float successAge, float failureAge)
        { convergence = progress; coincidence = matched; burst = successAge; failure = failureAge; SetVerticesDirty(); }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper v)
        {
            v.Clear(); Vector2 c = rectTransform.rect.center;
            const float radius = 48;
            if (burst >= 0)
            {
                float t = Mathf.Clamp01(burst), fade = (1 - t) * (1 - t);
                LessonGoldMesh.Arc(v, c, radius + 27 * Mathf.Sin(t * Mathf.PI * .5f), 0, 360, 3 * (1 - t) + .6f, LessonGoldMesh.Alpha(LessonGoldMesh.Gold, fade));
                LessonGoldMesh.Arc(v, c, radius + 52 * t, 0, 360, 1.8f * (1 - t) + .4f, LessonGoldMesh.Alpha(LessonGoldMesh.Pale, fade * .7f));
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6 + .13f;
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float start = 40 + 44 * t, end = start + (i % 3 == 0 ? 31 : 18) * (1 - t);
                    LessonGoldMesh.Line(v, c + d * start, c + d * end, 2 * (1 - t) + .5f, LessonGoldMesh.Alpha(LessonGoldMesh.Pale, fade));
                    LessonGoldMesh.Star(v, c + d * end, 3 * (1 - t), LessonGoldMesh.Alpha(LessonGoldMesh.Gold, fade));
                }
                LessonGoldMesh.Star(v, c, 25 * (1 - t), LessonGoldMesh.Alpha(LessonGoldMesh.Pale, fade));
                return;
            }
            if (failure >= 0)
            {
                float t = Mathf.Clamp01(failure);
                var ink = new Color(.63f, .32f, .24f, (1 - t) * .52f);
                for (int i = 0; i < 4; i++) LessonGoldMesh.Arc(v, c, radius + t * 16, i * 90 + t * 8, i * 90 + 63, 1.3f, ink);
                return;
            }
            var gold = LessonGoldMesh.Alpha(LessonGoldMesh.Gold, .95f);
            float approaching = Mathf.Lerp(106, radius, convergence);
            var shadow = new Color(.025f, .018f, .012f, .82f);
            LessonGoldMesh.Arc(v, c, radius, 0, 360, 6.4f + coincidence, shadow);
            LessonGoldMesh.Arc(v, c, approaching, 0, 360, 7, shadow);
            LessonGoldMesh.Arc(v, c, radius, 0, 360, 2.4f + coincidence, gold);
            LessonGoldMesh.Arc(v, c, approaching, 0, 360, 2.8f, LessonGoldMesh.Alpha(LessonGoldMesh.Pale, .75f + coincidence * .25f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f; Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                LessonGoldMesh.Line(v, c + d * (radius - 5), c + d * (radius + 7), 1.7f, gold);
            }
            if (coincidence > .001f) LessonGoldMesh.Arc(v, c, radius + 5, 0, 360, 4, LessonGoldMesh.Alpha(LessonGoldMesh.Pale, coincidence * .65f));
        }
    }
}
