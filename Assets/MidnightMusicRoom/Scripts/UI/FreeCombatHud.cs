using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MidnightMusicRoom
{
    [Serializable]
    public sealed class FreeCombatHudSnapshot
    {
        public string Mode = "Ready";
        public string Feedback = "";
        public string Goal = "击败布偶，打开出口";
        public int BeatIndex = -1;
        public float BeatPhase;
        public float Bpm = 100;
        public int Health = 10;
        public int MaxHealth = 10;
        public int DefeatedCount;
        public int EnemyCount = 3;
        public int ComboStep;
        public int BestChain;
        public float ElapsedSeconds;
        public bool Finisher;
        // These describe the action timeline; input timing is a reward, never an action gate.
        public string ActionName = "";
        public string ActionPhase = "待机";
        public string BufferedAction = "";
        public string ComboPhrase = "";
        public float ContactInSeconds = -1;
        public float ActionProgress;
        public int ActionBeats = 1;
        public bool ActionActive;
        public bool LastInputOnBeat;
    }

    /// <summary>Presentation and button events only; combat and audio time belong to the controller.</summary>
    public sealed class FreeCombatHud : MonoBehaviour
    {
        public Action StartRequested;
        public Action RestartRequested;
        public Action PauseRequested;

        TMP_FontAsset font;
        TextMeshProUGUI tempoText, healthText, goalText, feedbackText, beatCaption, comboText;
        TextMeshProUGUI stateTitle, stateBody, primaryLabel;
        TextMeshProUGUI actionText, bufferedText;
        readonly TextMeshProUGUI[] actionStages = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] phraseLabels = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] phraseArrows = new TextMeshProUGUI[2];
        UnityEngine.UI.Image actionProgressFill;
        readonly float[] phraseWidths = new float[3];
        readonly string[] phraseWords = new string[3];
        string renderedPhrase;
        int renderedCombo = -1;
        UnityEngine.UI.Button pauseButton, primaryButton;
        readonly UnityEngine.UI.Image[] healthPips = new UnityEngine.UI.Image[10];
        readonly UnityEngine.UI.Image[] beatDots = new UnityEngine.UI.Image[4];
        readonly UnityEngine.UI.Image[] comboPips = new UnityEngine.UI.Image[3];
        GameObject modal;
        Sprite dotSprite;
        Texture2D dotTexture;
        string mode = "";

        public static FreeCombatHud Create(TMP_FontAsset requestedFont)
        {
            var go = new GameObject("FreeCombatHUD", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("FreeCombatUIEventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                var input = events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                input.AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }
            var hud = go.AddComponent<FreeCombatHud>();
            hud.font = requestedFont != null ? requestedFont : TMP_Settings.defaultFontAsset;
            hud.Build();
            hud.Render(new FreeCombatHudSnapshot());
            return hud;
        }

        public void Render(FreeCombatHudSnapshot snapshot)
        {
            if (snapshot == null) return;
            string nextMode = snapshot.Mode ?? "Ready";
            bool changed = mode != nextMode;
            mode = nextMode;
            bool running = mode == "Running", countIn = mode == "CountIn", paused = mode == "Paused";
            bool end = mode == "Won" || mode == "Lost";
            modal.SetActive(!running && !countIn);
            pauseButton.gameObject.SetActive(running || countIn);
            tempoText.text = $"{snapshot.Bpm:0} BPM  ·  4/4";
            int maximum = Mathf.Max(1, snapshot.MaxHealth);
            int health = Mathf.Clamp(snapshot.Health, 0, maximum);
            bool low = health <= maximum * .25f;
            healthText.text = $"生命 {health}/{maximum}";
            healthText.color = low ? HudTheme.Warning : HudTheme.Ivory;
            int filled = Mathf.CeilToInt(health / (float)maximum * healthPips.Length);
            for (int i = 0; i < healthPips.Length; i++)
                healthPips[i].color = i < filled ? low ? HudTheme.Warning : HudTheme.HealthFilled : HudTheme.HealthEmpty;
            goalText.text = $"布偶 {snapshot.DefeatedCount}/{snapshot.EnemyCount}\n<size=19>{snapshot.Goal ?? ""}</size>";
            feedbackText.text = running ? snapshot.Feedback ?? "" : "";
            bool perfect = feedbackText.text.IndexOf("perfect", StringComparison.OrdinalIgnoreCase) >= 0 || feedbackText.text.IndexOf("精准", StringComparison.Ordinal) >= 0;
            feedbackText.color = snapshot.Finisher ? HudTheme.Amber : perfect ? HudTheme.HealthFilled : HudTheme.Ivory;

            int beat = Mathf.Max(0, snapshot.BeatIndex) % 4;
            float pulse = Mathf.Exp(-Mathf.Clamp01(snapshot.BeatPhase) * 8);
            for (int i = 0; i < beatDots.Length; i++)
            {
                bool lit = (running || countIn || paused) && beat == i;
                beatDots[i].color = lit ? HudTheme.Amber : HudTheme.DimDot;
                beatDots[i].rectTransform.localScale = Vector3.one * (lit && !paused ? 1 + pulse * .25f : 1);
            }
            RenderAction(snapshot, running, countIn);
            RenderPhrase(snapshot);
            comboText.text = snapshot.Finisher ? "第三击 · 收尾命中" : snapshot.ActionActive ?
                "轻重动作连起来 · 下一招可以提前输入" : "连段  轻→轻→轻  /  轻→轻→重";
            if (countIn)
            {
                int remaining = Mathf.Clamp(4 - Mathf.Max(0, snapshot.BeatIndex), 1, 4);
                beatCaption.text = $"准备  {remaining}  ·  跟着四拍灯听节奏";
                comboText.text = "轻击 1 拍 · 重击 2 拍 · 第三击收尾";
            }
            else beatCaption.text = paused ? "音乐与动作已暂停" : end ? "" : "随时出招，合拍输入有奖励";

            if (changed && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (running || countIn) return;
            stateTitle.color = mode == "Lost" ? HudTheme.Warning : HudTheme.Ivory;
            if (paused)
            {
                stateTitle.text = "稍作休息";
                stateBody.text = "音乐与战斗已暂停。\n<size=21>继续后跟着原来的拍点挥槌。</size>";
                primaryLabel.text = "继续  /  Esc";
            }
            else if (mode == "Won")
            {
                stateTitle.text = "奏响出口";
                stateBody.text = $"布偶已退场，门为你打开。\n<size=21>{snapshot.ElapsedSeconds:0.0} 秒  ·  最长连续合拍 {snapshot.BestChain}</size>";
                primaryLabel.text = "再来一场  /  R";
            }
            else if (mode == "Lost")
            {
                stateTitle.text = "生命耗尽";
                stateBody.text = "看见布偶蓄势，用空格闪避再回击。\n<size=21>按 R 重开，恢复全部生命。</size>";
                primaryLabel.text = "重新开始  /  R";
            }
            else
            {
                stateTitle.text = "午夜音乐室";
                stateBody.text = "自由移动，动作跟着音乐落点。\n<size=22>左键轻击 · 右键重击 · 空格闪避\n轻击1拍，重击2拍；可提前接下一招\n轻→轻→轻 / 轻→轻→重，第三击收尾\n按得准有奖励，离拍也能出招</size>";
                primaryLabel.text = "开始战斗  /  Enter";
            }
            primaryButton.interactable = true;
        }

        void RenderAction(FreeCombatHudSnapshot snapshot, bool running, bool countIn)
        {
            bool active = snapshot.ActionActive && running;
            string phase = snapshot.ActionPhase ?? "待机";
            if (countIn) actionText.text = "四拍预备 · 自由移动，随时接招";
            else if (!running) actionText.text = "";
            else if (!active) actionText.text = "随时出招，动作会落在音乐拍点";
            else
            {
                string action = string.IsNullOrEmpty(snapshot.ActionName) ? "挥槌" : snapshot.ActionName;
                actionText.text = phase == "起手" && snapshot.ActionBeats > 1 ? action + " · 蓄势" : action;
            }
            actionText.color = snapshot.Finisher || phase == "接触" ? HudTheme.Amber : HudTheme.Ivory;
            string buffered = snapshot.BufferedAction ?? "";
            bufferedText.text = !running ? "" : buffered.Length > 0 ? $"已接下一招：{buffered}" : active ? "下一招可以提前按" : "左键轻击 · 右键重击";
            bufferedText.color = buffered.Length > 0 && snapshot.LastInputOnBeat ? HudTheme.Amber : HudTheme.Ivory;
            for (int i = 0; i < actionStages.Length; i++)
                actionStages[i].color = active && actionStages[i].text == phase ? HudTheme.Amber : HudTheme.SecondaryText;
            float width = active ? 300 * Mathf.Clamp01(snapshot.ActionProgress) : 0;
            actionProgressFill.rectTransform.sizeDelta = new Vector2(width, 4);
            actionProgressFill.color = phase == "接触" ? HudTheme.Ivory : HudTheme.Amber;
        }

        void RenderPhrase(FreeCombatHudSnapshot snapshot)
        {
            string phrase = snapshot.ComboPhrase ?? "";
            int fallback = Mathf.Clamp(snapshot.ComboStep, 0, 3);
            if (phrase == renderedPhrase && fallback == renderedCombo) return;
            renderedPhrase = phrase; renderedCombo = fallback;
            string[] tokens = phrase.Split(new[] { '→', '>' }, StringSplitOptions.RemoveEmptyEntries);
            int count = tokens.Length > 0 ? Mathf.Min(3, tokens.Length) : Mathf.Clamp(snapshot.ComboStep, 0, 3);
            var widths = phraseWidths;
            var labels = phraseWords;
            float total = 60;
            for (int i = 0; i < 3; i++)
            {
                string token = i < tokens.Length ? tokens[i].Trim() : i < count ? "轻" : i == 2 ? "轻/重" : "轻";
                bool heavy = token.IndexOf("重", StringComparison.Ordinal) >= 0 && token.IndexOf("/", StringComparison.Ordinal) < 0;
                widths[i] = heavy ? 96 : token == "轻/重" ? 80 : 48;
                labels[i] = heavy ? "重 · 2拍" : token;
                total += widths[i];
            }
            float x = -total * .5f;
            for (int i = 0; i < 3; i++)
            {
                var chip = comboPips[i];
                chip.rectTransform.anchoredPosition = new Vector2(x + widths[i] * .5f, 0);
                chip.rectTransform.sizeDelta = new Vector2(widths[i], 26);
                chip.color = i < count ? new Color(HudTheme.Amber.r, HudTheme.Amber.g, HudTheme.Amber.b, .28f) : HudTheme.HealthEmpty;
                phraseLabels[i].rectTransform.sizeDelta = new Vector2(widths[i] - 4, 24);
                phraseLabels[i].text = labels[i];
                phraseLabels[i].color = i < count ? HudTheme.Ivory : HudTheme.SecondaryText;
                if (i < phraseArrows.Length)
                    phraseArrows[i].rectTransform.anchoredPosition = new Vector2(x + widths[i] + 15, 0);
                x += widths[i] + 30;
            }
        }

        void Build()
        {
            dotSprite = CreateDot();
            var root = (RectTransform)transform;
            Image("LeftReadability", root, new Vector2(0, 1), new Vector2(22, -20), new Vector2(395, 178), new Color(.025f, .045f, .055f, .58f));
            Text("Title", root, new Vector2(0, 1), new Vector2(42, -36), new Vector2(350, 45), "午夜音乐室", 31, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;
            Text("Subtitle", root, new Vector2(0, 1), new Vector2(43, -84), new Vector2(350, 25), "自由音乐动作 · 轻重连段", 17, TextAlignmentOptions.MidlineLeft, HudTheme.SecondaryText);
            healthText = Text("HealthValue", root, new Vector2(0, 1), new Vector2(43, -120), new Vector2(300, 27), "生命 10/10", 20, TextAlignmentOptions.MidlineLeft);
            var hpRow = Rect("TenHealthPips", root, new Vector2(0, 1), new Vector2(43, -160), new Vector2(300, 16));
            for (int i = 0; i < healthPips.Length; i++) healthPips[i] = Image("HP" + (i + 1), hpRow, new Vector2(0, .5f), new Vector2(i * 30, 0), new Vector2(25, 14), HudTheme.HealthFilled);

            Image("RightReadability", root, new Vector2(1, 1), new Vector2(-22, -20), new Vector2(330, 194), new Color(.025f, .045f, .055f, .58f));
            tempoText = Text("Tempo", root, new Vector2(1, 1), new Vector2(-42, -36), new Vector2(290, 32), "100 BPM · 4/4", 21, TextAlignmentOptions.MidlineRight, HudTheme.Amber);
            goalText = Text("Goal", root, new Vector2(1, 1), new Vector2(-42, -82), new Vector2(290, 72), "", 25, TextAlignmentOptions.TopRight);
            pauseButton = Button("Pause", root, new Vector2(1, 1), new Vector2(-42, -164), new Vector2(120, 35), "暂停 / Esc", 17, () => PauseRequested?.Invoke());
            feedbackText = Text("AttackFeedback", root, new Vector2(.5f, 1), new Vector2(0, -75), new Vector2(690, 44), "", 30, TextAlignmentOptions.Center);
            feedbackText.fontStyle = FontStyles.Bold;

            Image("FooterReadability", root, new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(1600, 178), new Color(.025f, .04f, .05f, .40f));
            actionText = Text("CurrentAction", root, new Vector2(.5f, 0), new Vector2(0, 152), new Vector2(900, 28), "随时出招，动作会落在音乐拍点", 21, TextAlignmentOptions.Center);
            actionText.fontStyle = FontStyles.Bold;
            var stages = Rect("ActionTimeline", root, new Vector2(.5f, 0), new Vector2(-150, 172), new Vector2(300, 18));
            string[] stageNames = { "起手", "接触", "收势" };
            for (int i = 0; i < actionStages.Length; i++)
                actionStages[i] = Text("Phase" + i, stages, new Vector2(.5f, .5f), new Vector2((i - 1) * 100, 0), new Vector2(90, 18), stageNames[i], 15, TextAlignmentOptions.Center, HudTheme.SecondaryText);
            stages.gameObject.SetActive(false);
            var progress = Image("ActionProgressTrack", root, new Vector2(.5f, 0), new Vector2(-150, 166), new Vector2(300, 4), HudTheme.HealthEmpty);
            actionProgressFill = Image("ActionProgressFill", progress.transform, new Vector2(0, .5f), Vector2.zero, new Vector2(0, 4), HudTheme.Amber);
            progress.gameObject.SetActive(false);
            bufferedText = Text("BufferedAction", root, new Vector2(.5f, 0), new Vector2(0, 129), new Vector2(550, 25), "左键轻击 · 右键重击", 17, TextAlignmentOptions.Center, HudTheme.Ivory);
            comboText = Text("ComboCaption", root, new Vector2(.5f, 0), new Vector2(0, 108), new Vector2(950, 20), "连段  轻→轻→轻 / 轻→轻→重", 16, TextAlignmentOptions.Center, HudTheme.Amber);
            var comboRow = Rect("ThreeHitPhrase", root, new Vector2(.5f, 0), new Vector2(0, 81), new Vector2(400, 28));
            for (int i = 0; i < comboPips.Length; i++)
            {
                comboPips[i] = Image("PhraseAction" + (i + 1), comboRow, new Vector2(.5f, .5f), Vector2.zero, new Vector2(48, 26), HudTheme.HealthEmpty);
                phraseLabels[i] = Text("ActionLabel", comboPips[i].transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(44, 24), "轻", 16, TextAlignmentOptions.Center, HudTheme.SecondaryText);
                if (i < phraseArrows.Length)
                    phraseArrows[i] = Text("Next" + i, comboRow, new Vector2(.5f, .5f), Vector2.zero, new Vector2(22, 24), "→", 19, TextAlignmentOptions.Center, HudTheme.SecondaryText);
            }
            var beats = Rect("FourBeatLights", root, new Vector2(.5f, 0), new Vector2(0, 48), new Vector2(240, 30));
            for (int i = 0; i < beatDots.Length; i++)
            {
                beatDots[i] = Image("Beat" + (i + 1), beats, new Vector2(.5f, .5f), new Vector2((i - 1.5f) * 48, 0), new Vector2(20, 20), HudTheme.DimDot);
                beatDots[i].sprite = dotSprite;
            }
            beatCaption = Text("BeatCaption", root, new Vector2(.5f, 0), new Vector2(0, 28), new Vector2(900, 20), "随时出招，合拍输入有奖励", 14, TextAlignmentOptions.Center, HudTheme.SecondaryText);
            var keys = Text("Controls", root, new Vector2(.5f, 0), new Vector2(0, 12), new Vector2(1500, 23), "WASD 自由移动   ·   左键 轻击   ·   右键 重击   ·   空格 闪避   ·   Esc 暂停   ·   R 重开", 16, TextAlignmentOptions.Center);
            keys.enableAutoSizing = true; keys.fontSizeMin = 14; keys.fontSizeMax = 16;

            modal = Rect("RunStateOverlay", root, Vector2.zero, Vector2.zero, Vector2.one).gameObject;
            var overlay = (RectTransform)modal.transform;
            overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one; overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var shade = modal.AddComponent<UnityEngine.UI.Image>(); shade.color = HudTheme.Overlay; shade.raycastTarget = true;
            var card = Image("StateCard", overlay, new Vector2(.5f, .5f), Vector2.zero, new Vector2(700, 390), HudTheme.Panel).rectTransform;
            stateTitle = Text("StateTitle", card, new Vector2(.5f, .5f), new Vector2(0, 116), new Vector2(630, 70), "午夜音乐室", 42, TextAlignmentOptions.Center);
            stateTitle.fontStyle = FontStyles.Bold;
            stateBody = Text("StateBody", card, new Vector2(.5f, .5f), new Vector2(0, 8), new Vector2(630, 150), "", 24, TextAlignmentOptions.Center);
            primaryButton = Button("StateAction", card, new Vector2(.5f, .5f), new Vector2(0, -128), new Vector2(340, 54), "开始", 23, HandlePrimary);
            primaryLabel = primaryButton.GetComponentInChildren<TextMeshProUGUI>();
        }

        void HandlePrimary()
        {
            if (mode == "Ready") StartRequested?.Invoke();
            else if (mode == "Paused") PauseRequested?.Invoke();
            else if (mode == "Won" || mode == "Lost") RestartRequested?.Invoke();
        }

        RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = position; rt.sizeDelta = size; return rt;
        }
        UnityEngine.UI.Image Image(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return image;
        }
        TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string value, float sizePoints, TextAlignmentOptions alignment, Color? color = null)
        {
            var text = Rect(name, parent, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = sizePoints; text.alignment = alignment; text.color = color ?? HudTheme.Ivory;
            text.raycastTarget = false; text.richText = true; text.textWrappingMode = TextWrappingModes.Normal; text.overflowMode = TextOverflowModes.Truncate; return text;
        }
        UnityEngine.UI.Button Button(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string value, float sizePoints, Action action)
        {
            var image = Image(name, parent, anchor, position, size, HudTheme.Button); image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image;
            var navigation = button.navigation; navigation.mode = UnityEngine.UI.Navigation.Mode.None; button.navigation = navigation;
            var colors = button.colors; colors.normalColor = HudTheme.WhiteMultiplier; colors.highlightedColor = colors.selectedColor = HudTheme.HighlightMultiplier;
            colors.pressedColor = HudTheme.PressedMultiplier; colors.disabledColor = HudTheme.DisabledMultiplier; colors.fadeDuration = .1f; button.colors = colors;
            Text("Label", image.transform, new Vector2(.5f, .5f), Vector2.zero, size - new Vector2(20, 6), value, sizePoints, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            button.onClick.AddListener(() => action?.Invoke()); return button;
        }
        Sprite CreateDot()
        {
            const int size = 48; dotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "FreeCombatBeatDot", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            { float a = Mathf.Clamp01(size * .5f - 1 - Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * size * .5f)); pixels[y * size + x] = new Color(1, 1, 1, a); }
            dotTexture.SetPixels(pixels); dotTexture.Apply(false, true); return Sprite.Create(dotTexture, new UnityEngine.Rect(0, 0, size, size), Vector2.one * .5f, size);
        }
        void OnDestroy() { if (dotSprite != null) Destroy(dotSprite); if (dotTexture != null) Destroy(dotTexture); }
    }
}
