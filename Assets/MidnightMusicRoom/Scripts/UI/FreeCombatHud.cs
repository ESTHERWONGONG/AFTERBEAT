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
            bool perfect = feedbackText.text.IndexOf("perfect", StringComparison.OrdinalIgnoreCase) >= 0;
            feedbackText.color = snapshot.Finisher ? HudTheme.Amber : perfect ? HudTheme.HealthFilled : HudTheme.Ivory;

            int beat = Mathf.Max(0, snapshot.BeatIndex) % 4;
            float pulse = Mathf.Exp(-Mathf.Clamp01(snapshot.BeatPhase) * 8);
            for (int i = 0; i < beatDots.Length; i++)
            {
                bool lit = (running || countIn || paused) && beat == i;
                beatDots[i].color = lit ? HudTheme.Amber : HudTheme.DimDot;
                beatDots[i].rectTransform.localScale = Vector3.one * (lit && !paused ? 1 + pulse * .25f : 1);
            }
            int combo = snapshot.Finisher ? 3 : Mathf.Clamp(snapshot.ComboStep, 0, 3);
            for (int i = 0; i < comboPips.Length; i++)
                comboPips[i].color = i < combo ? HudTheme.Amber : HudTheme.HealthEmpty;
            comboText.text = snapshot.Finisher ? "第三击 · 重音收尾" : combo == 2 ? "连段 2/3 · 下一击踩拍收尾" : $"连段 {combo}/3 · 连续合拍命中";
            if (countIn)
            {
                int remaining = Mathf.Clamp(4 - Mathf.Max(0, snapshot.BeatIndex), 1, 4);
                beatCaption.text = $"准备  {remaining}  ·  跟着四拍灯听节奏";
                comboText.text = "自由走动，合拍挥槌";
            }
            else beatCaption.text = paused ? "音乐与拍点已暂停" : end ? "" : "踩准拍点，挥槌更有力";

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
                stateBody.text = "自由走动，跟着音乐挥槌。\n<size=22>WASD 移动 · 鼠标左键攻击 · 空格闪避\n连续三次合拍命中，第三击重音收尾\n击败布偶，再走到暖光出口</size>";
                primaryLabel.text = "开始战斗  /  Enter";
            }
            primaryButton.interactable = true;
        }

        void Build()
        {
            dotSprite = CreateDot();
            var root = (RectTransform)transform;
            Image("LeftReadability", root, new Vector2(0, 1), new Vector2(22, -20), new Vector2(395, 178), new Color(.025f, .045f, .055f, .58f));
            Text("Title", root, new Vector2(0, 1), new Vector2(42, -36), new Vector2(350, 45), "午夜音乐室", 31, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;
            Text("Subtitle", root, new Vector2(0, 1), new Vector2(43, -84), new Vector2(350, 25), "自由节奏战斗 · 实验场", 17, TextAlignmentOptions.MidlineLeft, HudTheme.SecondaryText);
            healthText = Text("HealthValue", root, new Vector2(0, 1), new Vector2(43, -120), new Vector2(300, 27), "生命 10/10", 20, TextAlignmentOptions.MidlineLeft);
            var hpRow = Rect("TenHealthPips", root, new Vector2(0, 1), new Vector2(43, -160), new Vector2(300, 16));
            for (int i = 0; i < healthPips.Length; i++) healthPips[i] = Image("HP" + (i + 1), hpRow, new Vector2(0, .5f), new Vector2(i * 30, 0), new Vector2(25, 14), HudTheme.HealthFilled);

            Image("RightReadability", root, new Vector2(1, 1), new Vector2(-22, -20), new Vector2(330, 194), new Color(.025f, .045f, .055f, .58f));
            tempoText = Text("Tempo", root, new Vector2(1, 1), new Vector2(-42, -36), new Vector2(290, 32), "100 BPM · 4/4", 21, TextAlignmentOptions.MidlineRight, HudTheme.Amber);
            goalText = Text("Goal", root, new Vector2(1, 1), new Vector2(-42, -82), new Vector2(290, 72), "", 25, TextAlignmentOptions.TopRight);
            pauseButton = Button("Pause", root, new Vector2(1, 1), new Vector2(-42, -164), new Vector2(120, 35), "暂停 / Esc", 17, () => PauseRequested?.Invoke());
            feedbackText = Text("AttackFeedback", root, new Vector2(.5f, 1), new Vector2(0, -75), new Vector2(690, 44), "", 30, TextAlignmentOptions.Center);
            feedbackText.fontStyle = FontStyles.Bold;

            Image("FooterReadability", root, new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(1600, 180), new Color(.025f, .04f, .05f, .38f));
            comboText = Text("ComboCaption", root, new Vector2(.5f, 0), new Vector2(0, 164), new Vector2(800, 28), "连段 0/3", 19, TextAlignmentOptions.Center, HudTheme.Amber);
            var comboRow = Rect("ThreeHitPhrase", root, new Vector2(.5f, 0), new Vector2(0, 149), new Vector2(104, 8));
            for (int i = 0; i < comboPips.Length; i++) comboPips[i] = Image("Combo" + (i + 1), comboRow, new Vector2(.5f, .5f), new Vector2((i - 1) * 36, 0), new Vector2(30, 6), HudTheme.HealthEmpty);
            var beats = Rect("FourBeatLights", root, new Vector2(.5f, 0), new Vector2(0, 102), new Vector2(240, 34));
            for (int i = 0; i < beatDots.Length; i++)
            {
                beatDots[i] = Image("Beat" + (i + 1), beats, new Vector2(.5f, .5f), new Vector2((i - 1.5f) * 55, 0), new Vector2(22, 22), HudTheme.DimDot);
                beatDots[i].sprite = dotSprite;
            }
            beatCaption = Text("BeatCaption", root, new Vector2(.5f, 0), new Vector2(0, 64), new Vector2(900, 27), "踩准拍点，挥槌更有力", 18, TextAlignmentOptions.Center, HudTheme.SecondaryText);
            var keys = Text("Controls", root, new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(1500, 28), "WASD 自由移动   ·   鼠标左键 挥槌   ·   空格 闪避   ·   Esc 暂停   ·   R 重开", 18, TextAlignmentOptions.Center);
            keys.enableAutoSizing = true; keys.fontSizeMin = 15; keys.fontSizeMax = 18;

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
