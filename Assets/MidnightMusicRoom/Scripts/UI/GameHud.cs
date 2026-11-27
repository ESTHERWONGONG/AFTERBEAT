using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MidnightMusicRoom
{
    [Serializable]
    public sealed class HudSnapshot
    {
        public string Mode = "Ready";
        public int BeatIndex;
        public float BeatPhase;
        public float Bpm = 100f;
        public string Feedback = "";
        public int DefeatedCount;
        public int EnemyCount = 2;
        public int Health = 10;
        public int MaxHealth = 10;
        public string StageTitle="";
        public string GoalOverride="";
        public string PrimaryButtonText="";
        public bool FirstPerson;
        public bool RearFollow;
        public float ElapsedSeconds;
        public bool DebugGrid;
        public float TimingWindowMs = 120f;
    }

    /// <summary>Presentation only. The game controller owns time, keyboard input and run state.</summary>
    public sealed class GameHud : MonoBehaviour
    {
        public Action StartRequested;
        public Action RestartRequested;
        public Action PauseRequested;

        private TMP_FontAsset font;
        private TextMeshProUGUI tempoText, goalText, feedbackText, debugText, healthText, subtitleText;
        private TextMeshProUGUI stateTitle, stateBody, buttonLabel, beatCaption, instructions,keyboardHints;
        private GameObject modal;
        private RectTransform modalCard;
        private GameObject firstPersonLeftBackdrop,firstPersonRightBackdrop;
        private UnityEngine.UI.Button primaryButton, pauseButton;
        private readonly UnityEngine.UI.Image[] dots = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Image[] healthSegments = new UnityEngine.UI.Image[10];
        private Sprite circleSprite;
        private Texture2D circleTexture;
        private string mode = "Ready";

        public static GameHud Create(TMP_FontAsset font)
        {
            var go = new GameObject("GameHUD", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var eventObject = new GameObject("UIEventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                var module = eventObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                module.AssignDefaultActions();
#else
                eventObject.AddComponent<StandaloneInputModule>();
#endif
            }

            var hud = go.AddComponent<GameHud>();
            var script = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            hud.font = script ? script : (font != null ? font : TMP_Settings.defaultFontAsset);
            hud.Build();
            hud.Render(new HudSnapshot());
            return hud;
        }

        public void Render(HudSnapshot snapshot)
        {
            if (snapshot == null) return;
            string nextMode = snapshot.Mode ?? "Ready";
            bool modeChanged = nextMode != mode;
            mode = nextMode;
            bool isRunning = mode == "Running";
            bool isCountIn = mode == "CountIn";
            bool isPaused = mode == "Paused";
            bool isEnd = mode == "Won" || mode == "Lost";
            bool showModal = !isRunning;

            modal.SetActive(showModal);
            pauseButton.gameObject.SetActive(isRunning);
            tempoText.text = $"{snapshot.Bpm:0} BPM  ·  4/4";
            goalText.text = string.IsNullOrEmpty(snapshot.GoalOverride)?$"找到出口\n<size=19>布偶 {snapshot.DefeatedCount}/{snapshot.EnemyCount}</size>":snapshot.GoalOverride;
            subtitleText.text=string.IsNullOrEmpty(snapshot.StageTitle)?"MIDNIGHT MUSIC ROOM   /   RHYTHM PROTOTYPE":snapshot.StageTitle;
            firstPersonLeftBackdrop.SetActive(snapshot.FirstPerson||snapshot.RearFollow);
            firstPersonRightBackdrop.SetActive(snapshot.FirstPerson||snapshot.RearFollow);
            instructions.text=snapshot.FirstPerson?"W / ↑ 前进  ·  S / ↓ 后退  ·  相邻布偶：前进即挥槌  ·  空格大跳":
                snapshot.RearFollow?"WASD / 方向键：前后左右踩拍  ·  朝相邻布偶挥槌  ·  空格大跳  ·  R 重开  ·  Esc 暂停":
                "WASD / 方向键踩拍跳步  ·  朝布偶方向挥槌  ·  空格大跳";
            instructions.rectTransform.anchoredPosition=new Vector2(0,snapshot.RearFollow?31:186);
            keyboardHints.gameObject.SetActive(!snapshot.RearFollow);
            feedbackText.rectTransform.anchorMin=feedbackText.rectTransform.anchorMax=new Vector2(.5f,snapshot.RearFollow?1:0);
            feedbackText.rectTransform.pivot=new Vector2(.5f,snapshot.RearFollow?1:0);
            feedbackText.rectTransform.anchoredPosition=new Vector2(0,snapshot.RearFollow?-80:237);
            RenderHealth(snapshot.Health, snapshot.MaxHealth);
            feedbackText.text = snapshot.Feedback ?? "";
            feedbackText.gameObject.SetActive(isRunning && !string.IsNullOrEmpty(snapshot.Feedback));
            feedbackText.color = HasMissWord(snapshot.Feedback) ? HudTheme.Warning : HudTheme.Ivory;

            debugText.gameObject.SetActive(snapshot.DebugGrid);
            debugText.text = $"调试网格 ON  ·  判定 ±{snapshot.TimingWindowMs:0} ms  ·  {snapshot.ElapsedSeconds:0.0}s";

            int currentBeat = ((snapshot.BeatIndex % 4) + 4) % 4;
            float pulse = Mathf.Exp(-Mathf.Clamp01(snapshot.BeatPhase) * 7f);
            for (int i = 0; i < dots.Length; i++)
            {
                bool active = (isRunning || isCountIn || isPaused) && i == currentBeat;
                dots[i].color = active ? HudTheme.Amber : HudTheme.DimDot;
                dots[i].rectTransform.localScale = Vector3.one * (active && !isPaused ? 1f + pulse * .24f : 1f);
            }
            beatCaption.text = isCountIn ? "听四拍，准备出发" : isPaused ? "已暂停" : "听拍点，再行动";

            if (!showModal)
            {
                if (modeChanged && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
                return;
            }
            primaryButton.gameObject.SetActive(!isCountIn);
            modalCard.sizeDelta = isCountIn ? new Vector2(410, 290) : new Vector2(690, 410);
            stateTitle.rectTransform.anchoredPosition = isCountIn ? new Vector2(0, 52) : new Vector2(0, 115);
            stateTitle.fontSize = isCountIn ? 86 : 44;
            stateBody.rectTransform.anchoredPosition = isCountIn ? new Vector2(0, -58) : new Vector2(0, 10);
            stateBody.rectTransform.sizeDelta = isCountIn ? new Vector2(350, 62) : new Vector2(610, 140);

            if (isCountIn)
            {
                int remaining = snapshot.BeatIndex < 0
                    ? Mathf.Clamp(-snapshot.BeatIndex, 1, 4) : 4 - currentBeat;
                stateTitle.text = remaining.ToString();
                stateBody.text = "跟着四拍灯，准备出发";
            }
            else if (mode == "Won")
            {
                stateTitle.text = "找到出口了";
                stateBody.text = $"音乐室的门，为你打开。\n<size=21>{snapshot.ElapsedSeconds:0.0} 秒  ·  击败布偶 {snapshot.DefeatedCount}/{snapshot.EnemyCount}</size>";
                buttonLabel.text = "再走一次  /  R";
                if(!string.IsNullOrEmpty(snapshot.PrimaryButtonText))
                {stateTitle.text="教学完成";stateBody.text="你已学会踩拍移动、挥槌和躲避。\n<size=21>穿过门，进入关卡1：午夜第一课。</size>";buttonLabel.text=snapshot.PrimaryButtonText;}
            }
            else if (mode == "Lost")
            {
                stateTitle.text = "生命耗尽";
                stateBody.text = $"留意布偶的攻击预告，在出招拍按空格大跳。\n<size=21>按 R 重开，恢复 {Mathf.Max(1, snapshot.MaxHealth)} 点生命。</size>";
                buttonLabel.text = "重新开始  /  R";
            }
            else if (isPaused)
            {
                stateTitle.text = "稍作休息";
                stateBody.text = "音乐和节拍已一起暂停。\n<size=21>继续后保持同一拍点；R 可重新开始。</size>";
                buttonLabel.text = "继续  /  Esc";
            }
            else
            {
                stateTitle.text = "午夜音乐室";
                stateBody.text = "跟着节拍，穿过音乐教室，找到出口。\n<size=22>WASD / 方向键：每拍一步\n朝相邻布偶移动：原地挥槌\n空格：原地大跳，躲避低扫</size>";
                if(snapshot.FirstPerson)stateBody.text="先听见，再看见。跟着拍点，找到出口。\n<size=22>W / ↑ 前进；S / ↓ 后退；每拍一步\n前方相邻有布偶：按 W 原地挥槌\n空格大跳；转角自动对齐并安排安全拍</size>";
                if(snapshot.RearFollow)stateBody.text="跟在女孩身后，踩拍穿过音乐教室。\n<size=22>WASD / 方向键：相对镜头前后左右，每拍一步\n朝相邻布偶方向按键：原地挥槌\n空格大跳；转角自动对齐，留安全拍</size>";
                buttonLabel.text = "开始  /  Enter";
            }
            stateTitle.color = mode == "Lost" ? HudTheme.Warning : HudTheme.Ivory;
            if (modeChanged && !isCountIn && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(primaryButton.gameObject);
        }

        private void Build()
        {
            circleSprite = CreateCircle();
            var root = (RectTransform)transform;

            firstPersonLeftBackdrop=Image("FirstPersonHeaderReadability",root,new Vector2(0,1),new Vector2(20,-20),new Vector2(600,205),new Color(.025f,.045f,.055f,.58f)).gameObject;
            firstPersonRightBackdrop=Image("FirstPersonGoalReadability",root,new Vector2(1,1),new Vector2(-20,-20),new Vector2(395,210),new Color(.025f,.045f,.055f,.58f)).gameObject;

            var title = Text("Title", root, new Vector2(0, 1), new Vector2(40, -42), new Vector2(720, 58),
                "午夜音乐室", 38, TextAlignmentOptions.MidlineLeft);
            title.fontStyle = FontStyles.Bold;
            subtitleText=Text("Subtitle", root, new Vector2(0, 1), new Vector2(42, -108), new Vector2(700, 30),
                "MIDNIGHT MUSIC ROOM   /   RHYTHM PROTOTYPE", 16, TextAlignmentOptions.MidlineLeft,
                HudTheme.SecondaryText);
            healthText = Text("HealthValue", root, new Vector2(0, 1), new Vector2(42, -151),
                new Vector2(310, 38), "生命 10/10", 21, TextAlignmentOptions.MidlineLeft);
            var healthRow = Rect("HealthTenSegments", root, new Vector2(0, 1),
                new Vector2(42, -192), new Vector2(296, 16));
            for (int i = 0; i < healthSegments.Length; i++)
                healthSegments[i] = Image("Health" + (i + 1).ToString("00"), healthRow,
                    new Vector2(0, .5f), new Vector2(i * 30, 0), new Vector2(26, 16), HudTheme.HealthFilled);
            tempoText = Text("Tempo", root, new Vector2(1, 1), new Vector2(-40, -48), new Vector2(310, 32),
                "100 BPM  ·  4/4", 22, TextAlignmentOptions.MidlineRight, HudTheme.Amber);
            goalText = Text("Goal", root, new Vector2(1, 1), new Vector2(-40, -104), new Vector2(330, 80),
                "找到出口", 26, TextAlignmentOptions.TopRight);
            pauseButton = Button("Pause", root, new Vector2(1, 1), new Vector2(-40, -192),
                new Vector2(112, 39), "暂停 / Esc", 17, () => PauseRequested?.Invoke());

            feedbackText = Text("ActionFeedback", root, new Vector2(.5f, 0), new Vector2(0, 237),
                new Vector2(1100, 42), "", 28, TextAlignmentOptions.Center);
            feedbackText.fontStyle = FontStyles.Bold;
            instructions = Text("MoveInstructions", root, new Vector2(.5f, 0), new Vector2(0, 186),
                new Vector2(1430, 35), "WASD / 方向键踩拍跳步  ·  朝布偶方向挥槌  ·  空格大跳", 22,
                TextAlignmentOptions.Center);
            instructions.enableAutoSizing = true;
            instructions.fontSizeMin = 16;
            instructions.fontSizeMax = 22;

            var beatRow = Rect("FourBeatLights", root, new Vector2(.5f, 0), new Vector2(0, 127), new Vector2(240, 42));
            for (int i = 0; i < dots.Length; i++)
            {
                var dot = Image("Beat" + (i + 1), beatRow, new Vector2(.5f, .5f),
                    new Vector2((i - 1.5f) * 55, 0), new Vector2(21, 21), HudTheme.DimDot);
                dot.sprite = circleSprite;
                dots[i] = dot;
            }
            beatCaption = Text("BeatCaption", root, new Vector2(.5f, 0), new Vector2(0, 80),
                new Vector2(800, 28), "听拍点，再行动", 18, TextAlignmentOptions.Center, HudTheme.SecondaryText);
            keyboardHints=Text("KeyboardHints", root, new Vector2(.5f, 0), new Vector2(0, 31), new Vector2(1450, 30),
                "Enter 开始   ·   R 重开   ·   Esc 暂停   ·   F1 调试网格", 17,
                TextAlignmentOptions.Center, HudTheme.SecondaryText);
            debugText = Text("DebugStatus", root, new Vector2(.5f, 1), new Vector2(0, -130),
                new Vector2(1050, 30), "", 18, TextAlignmentOptions.Center, HudTheme.Amber);

            modal = new GameObject("RunStateOverlay", typeof(RectTransform));
            modal.transform.SetParent(root, false);
            var overlayRect = (RectTransform)modal.transform;
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            var overlayImage = modal.AddComponent<UnityEngine.UI.Image>();
            overlayImage.color = HudTheme.Overlay;
            overlayImage.raycastTarget = true;
            var panel = Image("StateCard", overlayRect, new Vector2(.5f, .5f),
                new Vector2(0, 18), new Vector2(690, 410), HudTheme.Panel);
            modalCard = panel.rectTransform;
            stateTitle = Text("StateTitle", modalCard, new Vector2(.5f, .5f), new Vector2(0, 115),
                new Vector2(610, 92), "午夜音乐室", 44, TextAlignmentOptions.Center);
            stateTitle.fontStyle = FontStyles.Bold;
            stateBody = Text("StateInstructions", modalCard, new Vector2(.5f, .5f), new Vector2(0, 10),
                new Vector2(610, 140), "", 24, TextAlignmentOptions.Center);
            primaryButton = Button("StateAction", modalCard, new Vector2(.5f, .5f), new Vector2(0, -132),
                new Vector2(350, 58), "开始 / Enter", 23, HandlePrimary);
            buttonLabel = primaryButton.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void HandlePrimary()
        {
            if (mode == "Ready") StartRequested?.Invoke();
            else if (mode == "Won" || mode == "Lost") RestartRequested?.Invoke();
            else if (mode == "Paused") PauseRequested?.Invoke();
        }

        private void RenderHealth(int health, int maximum)
        {
            int maxHealth = Mathf.Max(1, maximum);
            int current = Mathf.Clamp(health, 0, maxHealth);
            int filled = Mathf.CeilToInt(current / (float)maxHealth * healthSegments.Length);
            bool low = current > 0 && current <= maxHealth * .25f;
            healthText.text = $"生命 {current}/{maxHealth}";
            healthText.color = current == 0 || low ? HudTheme.Warning : HudTheme.Ivory;
            for (int i = 0; i < healthSegments.Length; i++)
                healthSegments[i].color = i < filled
                    ? (low ? HudTheme.Warning : HudTheme.HealthFilled)
                    : HudTheme.HealthEmpty;
        }

        private RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private UnityEngine.UI.Image Image(string name, Transform parent, Vector2 anchor,
            Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(name, parent, anchor, position, size);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor,
            Vector2 position, Vector2 size, string value, float pointSize,
            TextAlignmentOptions alignment, Color? color = null)
        {
            var rect = Rect(name, parent, anchor, position, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = pointSize;
            text.color = color ?? HudTheme.Ivory;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.richText = true;
            return text;
        }

        private UnityEngine.UI.Button Button(string name, Transform parent, Vector2 anchor,
            Vector2 position, Vector2 size, string value, float pointSize, Action clicked)
        {
            var image = Image(name, parent, anchor, position, size, HudTheme.Button);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var navigation = button.navigation;
            navigation.mode = UnityEngine.UI.Navigation.Mode.None;
            button.navigation = navigation;
            var colors = button.colors;
            colors.normalColor = HudTheme.WhiteMultiplier;
            colors.highlightedColor = HudTheme.HighlightMultiplier;
            colors.selectedColor = HudTheme.HighlightMultiplier;
            colors.pressedColor = HudTheme.PressedMultiplier;
            colors.disabledColor = HudTheme.DisabledMultiplier;
            colors.fadeDuration = .10f;
            button.colors = colors;
            var label = Text("Label", image.transform, new Vector2(.5f, .5f), Vector2.zero,
                size - new Vector2(26, 8), value, pointSize, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            button.onClick.AddListener(() => clicked?.Invoke());
            return button;
        }

        private Sprite CreateCircle()
        {
            const int size = 64;
            circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            circleTexture.name = "HUD_BeatCircle";
            circleTexture.wrapMode = TextureWrapMode.Clamp;
            circleTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * size * .5f);
                Color pixel = HudTheme.WhiteMultiplier;
                pixel.a = Mathf.Clamp01(size * .5f - 1f - distance);
                pixels[y * size + x] = pixel;
            }
            circleTexture.SetPixels(pixels);
            circleTexture.Apply(false, true);
            return Sprite.Create(circleTexture, new UnityEngine.Rect(0, 0, size, size), Vector2.one * .5f, size);
        }

        private static bool HasMissWord(string message)
        {
            return !string.IsNullOrEmpty(message) &&
                (message.Contains("错拍") || message.Contains("偏早") || message.Contains("偏晚") ||
                 message.IndexOf("miss", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void OnDestroy()
        {
            if (circleSprite != null) Destroy(circleSprite);
            if (circleTexture != null) Destroy(circleTexture);
        }
    }

    internal static class HudTheme
    {
        public static readonly Color Ivory = Hex("#F1E3C9");
        public static readonly Color SecondaryText = Hex("#C4C4B7");
        public static readonly Color Amber = Hex("#F6BD64");
        public static readonly Color Warning = Hex("#F0A18B");
        public static readonly Color DimDot = Hex("#706E62");
        public static readonly Color HealthFilled = Hex("#B2D2B5");
        public static readonly Color HealthEmpty = Hex("#435357");
        public static readonly Color Panel = Hex("#14292FF2");
        public static readonly Color Overlay = Hex("#0712199E");
        public static readonly Color Button = Hex("#476266");
        public static readonly Color WhiteMultiplier = Hex("#FFFFFF");
        public static readonly Color HighlightMultiplier = Hex("#FFF3D1");
        public static readonly Color PressedMultiplier = Hex("#D0B27D");
        public static readonly Color DisabledMultiplier = Hex("#737B7E");

        private static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out Color color);
            return color;
        }
    }
}
