using System;
using TMPro;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        public enum ComboLayout
        {
            [InspectorName("A · Upper left / restrained punch")] UpperLeft = 0,
            [InspectorName("B · Left middle / sliding count")] LeftMiddle = 1,
            [InspectorName("C · Ring side / rolling count")] RingSide = 2
        }

        [SerializeField, Tooltip("Switch during Play to compare the three layouts using the same live combo.")]
        ComboLayout comboLayout = ComboLayout.LeftMiddle;
        public ComboLayout CurrentComboLayout => comboLayout;

        // All three layouts use the approved lettering, including its original blank digit slot.
        static readonly Vector2 ComboDigitsOffset = new Vector2(-87, 16);
        const float ComboArtAspect = 275f / 715f;
        readonly UnityEngine.UI.RawImage[] comboInk = new UnityEngine.UI.RawImage[3];
        readonly Material[] comboMaterials = new Material[3];
        readonly ComboPose[] comboTrail = new ComboPose[48];
        TextMeshProUGUI outgoingComboValue;
        ComboLayout appliedComboLayout = (ComboLayout)(-1);
        Vector2 appliedComboCanvasSize;
        int comboTrailEnd, comboTrailCount, shownComboCount, previousComboCount;
        double comboNumberChangedAt = -100;
        ComboLayoutSpec comboSpec;

        struct ComboLayoutSpec
        {
            public Vector2 home;
            public float width, fontSize, rise, dip, entrySeconds;
        }

        struct ComboPose
        {
            public double time;
            public float scale, roll, opacity, pulse, sweep;
            public Vector2 offset;
        }

        public void SetComboLayout(ComboLayout layout)
        {
            comboLayout = (ComboLayout)Mathf.Clamp((int)layout, 0, 2);
            appliedComboLayout = (ComboLayout)(-1);
            // Changing layout must not erase score or replay a count from the old position.
            ResetComboPoseHistory();
            previousComboCount = 0;
            if (outgoingComboValue) outgoingComboValue.enabled = false;
        }

        public void SetComboLayout(int layout) => SetComboLayout((ComboLayout)layout);

        void BuildComboLettering()
        {
            var texture = Resources.Load<Texture2D>("Clockyard/ContactWords/Combo");
            var template = Resources.Load<Material>("Clockyard/ContactWords/Materials/Combo");
            // Reuse the existing heartbeat parent and live counter; no second HUD or input handler.
            for (int i = 2; i >= 0; i--)
            {
                var rect = Rect(i == 0 ? "ComboWordmark" : "ComboWordEcho" + i,
                    target, Middle, Vector2.zero, new Vector2(360, 360 * ComboArtAspect));
                var image = rect.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                image.texture = texture;
                image.raycastTarget = false;
                image.enabled = false;
                if (template)
                {
                    comboMaterials[i] = new Material(template) { name = "ComboLettering_Runtime" + i };
                    image.material = comboMaterials[i];
                }
                comboInk[i] = image;
            }
            outgoingComboValue = Text("ComboCounterOutgoing", target, Middle, Vector2.zero,
                new Vector2(106, 88), "", 52, TextAlignmentOptions.Center, Gold);
            comboValue = Text("ComboCounter", target, Middle, Vector2.zero,
                new Vector2(106, 88), "", 52, TextAlignmentOptions.Center, Gold);
            // Restore the accepted counter face locally; Roman menus/dialogue/HUD labels keep their current fonts.
            var counterFace = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/GreatVibes-Regular SDF");
            if (counterFace)
            {
                comboValue.font = outgoingComboValue.font = counterFace;
                comboValue.fontSharedMaterial = outgoingComboValue.fontSharedMaterial = counterFace.material;
            }
            ConfigureComboNumber(comboValue, 52, 106);
            ConfigureComboNumber(outgoingComboValue, 52, 106);
            appliedComboLayout = (ComboLayout)(-1);
        }

        static void ConfigureComboNumber(TextMeshProUGUI number, float size, float width)
        {
            number.characterSpacing = 0;
            number.enableAutoSizing = true;
            number.fontSizeMin = 20;
            number.fontSizeMax = size;
            number.rectTransform.sizeDelta = new Vector2(width, size * 1.8f);
            number.enabled = false;
        }

        ComboLayoutSpec ResolveComboLayout()
        {
            // Coordinates are in the existing ring parent's 900-high reference space.
            float unit = Mathf.Max(.001f, Mathf.Min(root.rect.height / 900f, root.rect.width / 400f));
            float canvasWidth = root.rect.width / unit;
            float canvasHeight = root.rect.height / unit;
            float halfCanvas = canvasWidth * .5f;
            ComboLayoutSpec spec;
            if (comboLayout == ComboLayout.UpperLeft)
            {
                spec = new ComboLayoutSpec
                {
                    width = 310, fontSize = 48, rise = .17f, dip = .052f, entrySeconds = .17f,
                    home = new Vector2(-halfCanvas + 234, canvasHeight * (1 - target.anchorMin.y) - 184)
                };
            }
            else if (comboLayout == ComboLayout.RingSide)
            {
                spec = new ComboLayoutSpec
                {
                    width = 320, fontSize = 49, rise = .23f, dip = .075f, entrySeconds = .20f,
                    home = new Vector2(380, 142 - canvasHeight * target.anchorMin.y)
                };
                // Keep the roll out of the ring on narrow aspect ratios instead of overlapping it.
                if (halfCanvas < 620)
                    spec.home = new Vector2(-halfCanvas + 246, 275 - canvasHeight * target.anchorMin.y);
            }
            else
            {
                spec = new ComboLayoutSpec
                {
                    width = 390, fontSize = 64, rise = .36f, dip = .15f, entrySeconds = .19f,
                    home = new Vector2(-halfCanvas + 282, canvasHeight * (.5f - target.anchorMin.y))
                };
            }
            float safeHalfWidth = spec.width * (1 + spec.rise + .18f) * .5f + 26;
            spec.home.x = Mathf.Clamp(spec.home.x, -halfCanvas + safeHalfWidth, halfCanvas - safeHalfWidth);
            return spec;
        }

        void RefreshComboLayout()
        {
            var canvasSize = root.rect.size;
            if (appliedComboLayout == comboLayout &&
                (canvasSize - appliedComboCanvasSize).sqrMagnitude < .01f) return;
            comboLayout = (ComboLayout)Mathf.Clamp((int)comboLayout, 0, 2);
            comboSpec = ResolveComboLayout();
            appliedComboLayout = comboLayout;
            appliedComboCanvasSize = canvasSize;
            ResetComboPoseHistory();
            previousComboCount = 0;
            foreach (var image in comboInk)
                if (image) image.rectTransform.sizeDelta = new Vector2(comboSpec.width, comboSpec.width * ComboArtAspect);
            float digitsWidth = 98 * comboSpec.width / 360f;
            ConfigureComboNumber(comboValue, comboSpec.fontSize, digitsWidth);
            ConfigureComboNumber(outgoingComboValue, comboSpec.fontSize, digitsWidth);
        }

        void RenderComboLettering(bool visible, double now, float age, float interval,
                                  bool down, float glow, float rebound)
        {
            if (!comboValue) return;
            if (!visible)
            {
                ClearComboLettering();
                return;
            }
            RefreshComboLayout();
            comboValue.enabled = true;
            if (shownComboCount != comboCount)
            {
                previousComboCount = shownComboCount;
                shownComboCount = comboCount;
                comboNumberChangedAt = comboAt;
                if (previousComboCount > 0) outgoingComboValue.text = previousComboCount.ToString();
            }

            interval = Mathf.Max(.1f, interval);
            float beatPhase = Mathf.Clamp01(age / interval);
            float swell = Tail(age, interval * .24f);
            // Explicit undershoot: swell > normal > contract < normal > settle, once per DSP beat.
            float dip = Mathf.Exp(-Mathf.Pow((beatPhase - .39f) / .12f, 2));
            float strength = down ? 1 : .77f;
            // The same approved wordmark gains energy at 3 / 6 / 10 real contacts.
            // Its tier-three footprint stays inside the layout's existing safe bounds.
            float chainEnergy = .76f + .08f * CurrentFeedbackTier;
            float entryAge = Mathf.Max(0, (float)(now - comboNumberChangedAt));
            float enter = Mathf.Clamp01(entryAge / comboSpec.entrySeconds);
            float enterRemaining = Mathf.Pow(1 - enter, 3);
            float entryFlash = Tail(entryAge, comboSpec.entrySeconds);
            float milestoneAccent=Tail((float)(now-healthMilestoneAt),.30f);
            float recoil = glow * Mathf.Sin(age * 66f)+milestoneAccent*Mathf.Sin((float)(now-healthMilestoneAt)*68f)*3.2f;
            Vector2 offset = new Vector2(recoil * 1.0f, recoil * .36f);
            if (comboLayout == ComboLayout.LeftMiddle) offset.x += 12 * enterRemaining;
            else if (comboLayout == ComboLayout.RingSide) offset.y -= 4 * enterRemaining;
            var pose = new ComboPose
            {
                time = now,
                scale = 1 + comboSpec.rise * strength * swell * chainEnergy - comboSpec.dip * strength * dip * chainEnergy + milestoneAccent*.18f,
                roll = recoil * (down ? .9f : .5f),
                offset = offset,
                opacity = Mathf.Clamp01((float)(comboUntil - now) / .28f),
                pulse = Mathf.Clamp01(glow * chainEnergy + entryFlash * .23f + Tail((float)(now-feedbackTierAt),.30f)*.12f),
                sweep = Mathf.Clamp01(age / (interval * (.68f-.035f*CurrentFeedbackTier)))
            };
            RememberComboPose(pose);
            ApplyComboPose(0, pose, 1);

            Vector2 digitEntry;
            Vector2 digitExit;
            float digitPop = 1 + .13f * entryFlash + .10f * milestoneAccent;
            if (comboLayout == ComboLayout.LeftMiddle)
            {
                digitEntry = new Vector2(34 * enterRemaining, 0);
                digitExit = new Vector2(-28 * enter, 0);
            }
            else if (comboLayout == ComboLayout.RingSide)
            {
                digitEntry = new Vector2(0, -26 * enterRemaining);
                digitExit = new Vector2(0, 26 * enter);
            }
            else
            {
                digitEntry = Vector2.zero;
                digitExit = Vector2.zero;
                digitPop = 1 + .13f * entryFlash;
            }
            var color = Color.Lerp(Gold, Color.white, glow * .62f);
            color.a = pose.opacity;
            ApplyComboNumber(comboValue, pose, digitEntry, digitPop, color);
            bool previousVisible = comboLayout != ComboLayout.UpperLeft && previousComboCount > 0 && enter < 1;
            outgoingComboValue.enabled = previousVisible;
            if (previousVisible)
            {
                // The departing count is a brief trace, never a second legible score.
                color.a = pose.opacity * .12f * Tail(entryAge, .12f);
                ApplyComboNumber(outgoingComboValue, pose, digitExit, 1 - enter * .08f, color);
            }

            for (int i = 1; i <= 2; i++)
            {
                double lag = i == 1 ? .046 : .092;
                bool found = RecallComboPose(now - lag, out var oldPose);
                float motion = found ? Mathf.Clamp01(Mathf.Abs(oldPose.scale - pose.scale) * 5.5f
                    + Vector2.Distance(oldPose.offset, pose.offset) * .15f) : 0;
                if (found && motion > .012f)
                    ApplyComboPose(i, oldPose, motion * (i == 1 ? .29f : .14f) * pose.opacity);
                else if (comboInk[i]) comboInk[i].enabled = false;
            }
        }

        void ApplyComboNumber(TextMeshProUGUI number, ComboPose pose, Vector2 displacement, float pop, Color color)
        {
            var rotation = Quaternion.Euler(0, 0, pose.roll);
            Vector2 digitOffset = ComboDigitsOffset * (comboSpec.width / 360f);
            number.rectTransform.anchoredPosition = comboSpec.home + pose.offset
                + (Vector2)(rotation * (Vector3)((digitOffset + displacement) * pose.scale));
            number.rectTransform.localScale = Vector3.one * (pose.scale * pop);
            number.rectTransform.localRotation = rotation;
            number.color = color;
        }

        void ApplyComboPose(int index, ComboPose pose, float strength)
        {
            var image = comboInk[index];
            if (!image) return;
            float alpha = pose.opacity * strength;
            image.enabled = alpha > .002f;
            if (!image.enabled) return;
            image.rectTransform.anchoredPosition = comboSpec.home + pose.offset;
            image.rectTransform.localScale = Vector3.one * pose.scale;
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, pose.roll);
            image.color = new Color(1, 1, 1, alpha);
            var material = comboMaterials[index];
            if (!material) return;
            material.SetFloat("_Pulse", pose.pulse * (index == 0 ? 1 : .35f));
            material.SetFloat("_Sweep", pose.sweep);
            material.SetFloat("_GhostStrength", index == 0 ? 0 : 1);
        }

        void RememberComboPose(ComboPose pose)
        {
            if (comboTrailCount > 0 && pose.time < comboTrail[comboTrailEnd].time)
                ResetComboPoseHistory();
            if (comboTrailCount > 0 && pose.time - comboTrail[comboTrailEnd].time < .004) return;
            comboTrailEnd = (comboTrailEnd + 1) % comboTrail.Length;
            comboTrail[comboTrailEnd] = pose;
            comboTrailCount = Math.Min(comboTrail.Length, comboTrailCount + 1);
        }

        bool RecallComboPose(double time, out ComboPose found)
        {
            var later = comboTrail[comboTrailEnd];
            found = later;
            for (int j = 0; j < comboTrailCount; j++)
            {
                var older = comboTrail[(comboTrailEnd - j + comboTrail.Length) % comboTrail.Length];
                if (older.time <= time)
                {
                    float t = (float)((time - older.time) / Math.Max(.000001, later.time - older.time));
                    found = older;
                    found.scale = Mathf.Lerp(older.scale, later.scale, t);
                    found.roll = Mathf.LerpAngle(older.roll, later.roll, t);
                    found.offset = Vector2.Lerp(older.offset, later.offset, t);
                    found.opacity = Mathf.Lerp(older.opacity, later.opacity, t);
                    found.pulse = Mathf.Lerp(older.pulse, later.pulse, t);
                    found.sweep = Mathf.Lerp(older.sweep, later.sweep, t);
                    return true;
                }
                later = older;
            }
            return false;
        }

        void ResetComboPoseHistory()
        {
            comboTrailCount = comboTrailEnd = 0;
            for (int i = 1; i < comboInk.Length; i++) if (comboInk[i]) comboInk[i].enabled = false;
        }

        void ClearComboLettering()
        {
            ResetComboPoseHistory();
            shownComboCount = previousComboCount = 0;
            comboNumberChangedAt = -100;
            foreach (var image in comboInk) if (image) image.enabled = false;
            if (comboValue) comboValue.enabled = false;
            if (outgoingComboValue) outgoingComboValue.enabled = false;
        }

        void DisposeComboLettering()
        {
            foreach (var material in comboMaterials) if (material) Destroy(material);
        }
    }
}
