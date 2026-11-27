using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>One non-interactive side card for an occasional hint or spoken line.</summary>
    public sealed class RightSideMessagePresentation : MonoBehaviour
    {
        public enum MessageKind { Hint, Dialogue }

        struct Message
        {
            public string id, title, text;
            public MessageKind kind;
            public int priority;
            public double queuedAt;
        }

        readonly HashSet<string> displayed = new HashSet<string>(StringComparer.Ordinal);
        RectTransform host, panel;
        CanvasGroup group;
        RightSideMessageFrame frame;
        TextMeshProUGUI title, body;
        Vector2 hostSize;
        Message active, next;
        bool allowed = true;
        double started, duration;
        float margin, beatPhase = -1f;

        public string CurrentId => active.id;
        public bool IsShowing => allowed && active.id != null;
        public RectTransform Panel => panel;

        public static RightSideMessagePresentation Bind(RectTransform parent, TMP_FontAsset bodyFont, TMP_FontAsset titleFont = null)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            var existing = parent.GetComponentInChildren<RightSideMessagePresentation>(true);
            if (existing) return existing;
            var go = new GameObject("RightSideMessage", typeof(RectTransform), typeof(CanvasGroup));
            var p = go.AddComponent<RightSideMessagePresentation>();
            p.host = parent;
            p.panel = (RectTransform)go.transform;
            p.panel.SetParent(parent, false);
            p.panel.pivot = new Vector2(1, .5f);
            p.group = go.GetComponent<CanvasGroup>();
            p.group.interactable = p.group.blocksRaycasts = false;
            // One plate only. Lettering is live TMP; the former gilded texture is not layered behind it.
            p.frame = AddFrame(p.panel, "RomanMessagePlate");
            var romanBody = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            var romanTitle = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF");
            p.title = MakeLabel("Attribution", p.panel, romanTitle ? romanTitle : titleFont ? titleFont : bodyFont);
            p.body = MakeLabel("Message", p.panel, romanBody ? romanBody : bodyFont);
            p.title.textWrappingMode = TextWrappingModes.NoWrap;
            p.title.maxVisibleLines = 1;
            p.title.alignment = TextAlignmentOptions.MidlineLeft;
            p.title.characterSpacing = 1.8f;
            p.body.maxVisibleLines = 3;
            p.body.characterSpacing = .35f;
            p.RefreshLayout();
            p.Reset();
            return p;
        }

        static RightSideMessageFrame AddFrame(RectTransform parent, string name)
        {
            var glass = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)glass.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var result = glass.AddComponent<RightSideMessageFrame>();
            result.raycastTarget = false;
            return result;
        }

        static TextMeshProUGUI MakeLabel(string name, RectTransform parent, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            var label = go.GetComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.raycastTarget = false;
            label.richText = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        public bool Show(string id, string text, MessageKind kind, double songTime, string speaker = null, int priority = 0)
        {
            if (!allowed || !panel || !Finite(songTime) || string.IsNullOrWhiteSpace(id) || (kind == MessageKind.Dialogue && string.IsNullOrWhiteSpace(text)))
                return false;
            if (displayed.Contains(id) || next.id == id) return false;
            Advance(songTime);
            var request = new Message
            {
                id = id, text = text, kind = kind, queuedAt = songTime,
                title = kind == MessageKind.Dialogue && !string.IsNullOrWhiteSpace(speaker) ? speaker : "",
                priority = priority != 0 ? priority : kind == MessageKind.Dialogue ? 20 : 10
            };
            if (active.id != null && request.priority <= active.priority)
            {
                // Only one equally important spoken line may wait; incidental hints never form a backlog.
                if (request.kind != MessageKind.Dialogue || request.priority < active.priority || next.id != null)
                    return false;
                next = request;
                return true;
            }
            next = default;
            Begin(request, songTime);
            return true;
        }

        void Begin(Message m, double timestamp)
        {
            active = m; displayed.Add(m.id);
            started = timestamp;
            duration = m.kind == MessageKind.Dialogue ? 4.5 : 2.8;
            bool spoken = m.kind == MessageKind.Dialogue;
            bool signed = !string.IsNullOrEmpty(m.title);
            frame.SetDialogue(spoken, false);
            title.gameObject.SetActive(spoken && signed);
            body.gameObject.SetActive(spoken);
            title.text = spoken ? (m.title ?? string.Empty).ToUpperInvariant() : string.Empty;
            body.text = spoken ? (m.text ?? string.Empty).ToUpperInvariant() : string.Empty;
            title.color = new Color(.77f,.66f,.47f,1);
            body.color = new Color(.93f,.91f,.86f,1);
            RefreshLayout();
            group.alpha = 0;
            group.gameObject.SetActive(true);
            Animate(0);
        }

        void RefreshLayout()
        {
            hostSize = host.rect.size;
            bool narrow = hostSize.x < hostSize.y * 1.10f;
            bool spoken = active.kind == MessageKind.Dialogue;
            margin = Mathf.Clamp(hostSize.x * .020f, 12f, 32f);
            float width = Mathf.Min(533.3333f, hostSize.x * (narrow ? .86f : .37f));
            width = Mathf.Min(width, Mathf.Max(1f, hostSize.x - margin * 2));
            if (!spoken) width = Mathf.Clamp(width*.22f,80,112);
            float height = spoken ? width*.34f : Mathf.Clamp(width*.50f,44,56);
            panel.anchorMin = panel.anchorMax = new Vector2(1,narrow ? .73f : .625f);
            panel.sizeDelta = new Vector2(width,height);
            panel.anchoredPosition = new Vector2(-margin,0);
            title.rectTransform.anchorMin = new Vector2(.13f,.76f);
            title.rectTransform.anchorMax = new Vector2(.95f,.92f);
            title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;
            title.fontSizeMin = Mathf.Clamp(width*.031f,14,18);
            title.fontSizeMax = Mathf.Clamp(width*.041f,18,22);
            body.rectTransform.anchorMin = new Vector2(.05f,.10f);
            body.rectTransform.anchorMax = new Vector2(.95f,.70f);
            body.rectTransform.offsetMin = body.rectTransform.offsetMax = Vector2.zero;
            body.fontSizeMin = Mathf.Clamp(width*.034f,16,19);
            body.fontSizeMax = Mathf.Clamp(width*.043f,19,23);
            body.lineSpacing = 1;

        }

        static bool Finite(double time) => !double.IsNaN(time) && !double.IsInfinity(time);

        public void Advance(double songTime, float phase = -1f)
        {
            if (!allowed || !panel || !Finite(songTime) || active.id == null) return;
            if (phase >= 0f) beatPhase = Mathf.Clamp01(phase);
            if (host.rect.size != hostSize) RefreshLayout();
            double age = Math.Max(0,songTime - started);
            if (age < duration) { Animate((float)age); return; }
            if (next.id != null && songTime - next.queuedAt <= 5.2)
            {
                var pending = next; next = default;
                Begin(pending,songTime);
                return;
            }
            End();
        }

        void Animate(float age)
        {
            float entry = Mathf.SmoothStep(0,1,age/.19f);
            float exit = Mathf.SmoothStep(0,1,(float)(duration-age)/.24f);
            group.alpha = entry * exit;
            // DSP-driven accent brightens the short copper stroke; type and card remain still.
            float resonance = beatPhase < 0 ? 0 : Mathf.Exp(-beatPhase*12f);
            frame.SetAccent(resonance*.35f);

        }

        void End()
        {
            active = next = default;
            if (!group) return;
            group.alpha = 0;
            group.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (allowed == visible) return;
            allowed = visible;
            if (active.id != null && group) group.gameObject.SetActive(visible);
        }

        public void Reset()
        {
            displayed.Clear();
            beatPhase = -1f;
            End();
        }
    }
}
