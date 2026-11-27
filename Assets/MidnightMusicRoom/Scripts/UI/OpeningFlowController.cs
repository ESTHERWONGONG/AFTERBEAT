using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MidnightMusicRoom
{
    /// <summary>Configured opening comics or optional video, then title, then the tutorial scene.</summary>
    public sealed class OpeningFlowController : MonoBehaviour
    {
        public TMP_FontAsset font;
        public TextAsset storyJson;
        public string tutorialScene = "Tutorial";
        [Tooltip("Optional finished opening animation. Leave empty to show the configured comic cards.")]
        public VideoClip openingVideo;
        public bool autoAdvance = true;
        [Min(20)] public float bpm = 100;
        [Tooltip("Optional opening music. Its constant BPM determines comic-card duration.")]
        public MusicTrack musicTrack;
        public bool showStoryboardNotes=false;

        public string Mode { get; private set; } = "Intro";
        public int CardIndex { get; private set; }
        public int CardCount => cards == null ? 0 : cards.Length;
        public float AutoAdvanceProgress { get; private set; }

        [Serializable] private sealed class StoryDocument { public ComicCard[] cards; }
        [Serializable] private sealed class ComicCard
        {
            public string title;
            public string body;
            public string visualCue;
            public float beatDuration = 4;
        }

        private ComicCard[] cards;
        private RectTransform canvasRoot, drawing;
        private GameObject comicRoot, titleRoot, videoRoot;
        private TextMeshProUGUI chapterText, cardTitle, cardBody, cueText, progressText, titleHint;
        private UnityEngine.UI.Image progressFill;
        private UnityEngine.UI.RawImage videoImage;
        private VideoPlayer videoPlayer;
        private AudioSource videoAudio;
        private RenderTexture videoTexture;
        private RhythmAudio introMusic;
        private Sprite circle;
        private Texture2D circleTexture;
        private float cardStartedAt;
        private int lastAdvanceFrame = -1;
        private bool transitioning;

        private void Awake()
        {
            var script = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            if (script) font = script;
            if (font == null) font = TMP_Settings.defaultFontAsset;
            LoadCards();
            EnsureCameraAndEvents();
            BuildCanvas();
            ReplayIntro();
        }

        private void Update()
        {
            bool next = false, skip = false;
            if (CanReadKeyboard())
            {
#if ENABLE_INPUT_SYSTEM
                var keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    next = keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame;
                    skip = keyboard.escapeKey.wasPressedThisFrame;
                }
#else
                next = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space);
                skip = Input.GetKeyDown(KeyCode.Escape);
#endif
            }
            if (Mode == "Intro")
            {
                float duration = Mathf.Max(1f, cards[CardIndex].beatDuration) * 60f / EffectiveBpm;
                AutoAdvanceProgress = Mathf.Clamp01((Time.unscaledTime - cardStartedAt) / duration);
                progressFill.rectTransform.localScale = new Vector3(AutoAdvanceProgress, 1, 1);
                if (skip) ShowTitle();
                else if (next || (autoAdvance && AutoAdvanceProgress >= 1f)) NextCard();
            }
            else if (Mode == "Video")
            {
                if (next || skip) ShowTitle();
            }
            else if (Mode == "Title" && next) BeginTutorial();
        }

        private float EffectiveBpm => Mathf.Max(20, musicTrack != null ? musicTrack.bpm : bpm);

        public void NextCard()
        {
            if (Mode != "Intro" || lastAdvanceFrame == Time.frameCount) return;
            lastAdvanceFrame = Time.frameCount;
            if (CardIndex + 1 >= CardCount) { ShowTitle(); return; }
            CardIndex++;
            RenderCard();
        }

        public void ShowTitle()
        {
            StopVideo();
            StopIntroMusic();
            Mode = "Title";
            comicRoot.SetActive(false);
            titleRoot.SetActive(true);
            titleHint.text = "从节拍练习开始，再进入第一关。";
            ClearSelection();
        }

        public void ReplayIntro()
        {
            transitioning = false;
            lastAdvanceFrame = Time.frameCount;
            titleRoot.SetActive(false);
            StopVideo();
            StopIntroMusic();
            CardIndex = 0;
            if (openingVideo != null) PlayOpeningVideo();
            else ShowComicIntro();
            ClearSelection();
        }

        public void BeginTutorial()
        {
            if (Mode != "Title" || transitioning) return;
            if (string.IsNullOrWhiteSpace(tutorialScene) || !Application.CanStreamedLevelBeLoaded(tutorialScene))
            {
                titleHint.text = "教程场景尚未加入构建列表，请检查场景配置。";
                Debug.LogWarning("Opening flow cannot load tutorial scene: " + tutorialScene);
                return;
            }
            transitioning = true;
            Mode = "Loading";
            StopVideo();
            StopIntroMusic();
            SceneManager.LoadScene(tutorialScene);
        }

        private void ShowComicIntro()
        {
            Mode = "Intro";
            videoRoot.SetActive(false);
            comicRoot.SetActive(true);
            titleRoot.SetActive(false);
            if (musicTrack != null)
            {
                if (introMusic == null)
                {
                    introMusic = gameObject.AddComponent<RhythmAudio>();
                    introMusic.Initialize();
                }
                introMusic.StartTrack(musicTrack, AudioSettings.dspTime + .1);
            }
            RenderCard();
        }

        private void RenderCard()
        {
            ComicCard card = cards[CardIndex];
            chapterText.text = $"前情  {CardIndex + 1:00} / {CardCount:00}";
            cardTitle.text = card.title ?? "午夜音乐室";
            cardBody.text = card.body ?? "";
            cueText.text = showStoryboardNotes ? "分镜占位" + (string.IsNullOrEmpty(card.visualCue) ? "" : "  ·  " + card.visualCue) : "";
            progressText.text = autoAdvance ? "Enter / 空格 下一幕    ·    Esc 跳过前情" : "Enter / 空格 下一幕";
            cardStartedAt = Time.unscaledTime;
            AutoAdvanceProgress = 0;
            progressFill.rectTransform.localScale = new Vector3(0, 1, 1);
            DrawCardArt(CardIndex);
        }

        private void PlayOpeningVideo()
        {
            Mode = "Video";
            comicRoot.SetActive(false);
            titleRoot.SetActive(false);
            videoRoot.SetActive(true);
            if (videoPlayer == null)
            {
                videoPlayer = gameObject.AddComponent<VideoPlayer>();
                videoPlayer.playOnAwake = false;
                videoPlayer.isLooping = false;
                videoPlayer.waitForFirstFrame = true;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.prepareCompleted += PreparedVideo;
                videoPlayer.loopPointReached += CompletedVideo;
                videoPlayer.errorReceived += FailedVideo;
                videoAudio = gameObject.AddComponent<AudioSource>();
                videoAudio.playOnAwake = false;
            }
            if (videoTexture != null) { videoTexture.Release(); Destroy(videoTexture); }
            double aspect = openingVideo.width > 0 && openingVideo.height > 0
                ? (double)openingVideo.width / openingVideo.height : 16.0 / 9;
            int width = Mathf.Clamp((int)openingVideo.width, 640, 1920);
            int height = Mathf.Clamp((int)(width / aspect), 360, 1080);
            videoTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "OpeningMovieTarget" };
            videoTexture.Create();
            videoImage.texture = videoTexture;
            videoImage.GetComponent<UnityEngine.UI.AspectRatioFitter>().aspectRatio = (float)aspect;
            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.clip = openingVideo;
            videoPlayer.targetTexture = videoTexture;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            ushort audioTracks = (ushort)Math.Min(1, (int)openingVideo.audioTrackCount);
            videoPlayer.controlledAudioTrackCount = audioTracks;
            if (audioTracks > 0)
            {
                videoPlayer.EnableAudioTrack(0, true);
                videoPlayer.SetTargetAudioSource(0, videoAudio);
            }
            videoPlayer.Prepare();
        }

        private void PreparedVideo(VideoPlayer source) { if (Mode == "Video") source.Play(); }
        private void CompletedVideo(VideoPlayer source) { if (Mode == "Video") ShowTitle(); }
        private void FailedVideo(VideoPlayer source, string message)
        {
            if (Mode != "Video") return;
            Debug.LogWarning("Opening movie could not play; using comic cards instead. " + message);
            StopVideo();
            CardIndex = 0;
            ShowComicIntro();
        }
        private void StopVideo()
        {
            if (videoPlayer != null) videoPlayer.Stop();
            if (videoAudio != null) videoAudio.Stop();
            if (videoRoot != null) videoRoot.SetActive(false);
        }
        private void StopIntroMusic() { if (introMusic != null && introMusic.Music != null) introMusic.Music.Stop(); }

        private void EnsureCameraAndEvents()
        {
            if (Camera.main == null)
            {
                var cameraObject = new GameObject("OpeningCamera", typeof(Camera));
                cameraObject.transform.SetParent(transform, false);
                cameraObject.tag = "MainCamera";
                var camera = cameraObject.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Palette.Shadow;
                cameraObject.transform.position = new Vector3(0, 0, -10);
                if (FindAnyObjectByType<AudioListener>() == null) cameraObject.AddComponent<AudioListener>();
            }
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("OpeningEventSystem", typeof(EventSystem));
                events.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private void BuildCanvas()
        {
            circle = MakeCircle();
            var canvasObject = new GameObject("OpeningFlowCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasRoot = (RectTransform)canvasObject.transform;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.GetComponent<Canvas>().sortingOrder = 200;
            var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            Fill("Background", canvasRoot, Theme.Background);

            comicRoot = Group("ComicCards", canvasRoot);
            var comic = (RectTransform)comicRoot.transform;
            chapterText = Text("Chapter", comic, new Vector2(0, 1), new Vector2(140, -45), new Vector2(700, 48), "", 25, TextAlignmentOptions.MidlineLeft);
            Text("OpeningLabel", comic, new Vector2(1, 1), new Vector2(-140, -45), new Vector2(520, 48), "午夜音乐室  /  OPENING", 21, TextAlignmentOptions.MidlineRight, Theme.Muted);
            var panel = Box("ComicVisualFrame", comic, Vector2.zero, new Vector2(1320, 430), Theme.Panel);
            panel.rectTransform.anchoredPosition = new Vector2(0, 55);
            drawing = Rect("Drawing", panel.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1320, 430));
            cueText = Text("VisualCue", panel.transform, new Vector2(1, 1), new Vector2(-24, -16), new Vector2(1040, 64), "分镜占位", 18, TextAlignmentOptions.TopRight, Theme.Muted);
            cardTitle = Text("CardTitle", comic, new Vector2(.5f, 0), new Vector2(0, 221), new Vector2(1320, 66), "", 38, TextAlignmentOptions.Center);
            cardTitle.fontStyle = FontStyles.Bold;
            cardBody = Text("CardBody", comic, new Vector2(.5f, 0), new Vector2(0, 124), new Vector2(1320, 92), "", 27, TextAlignmentOptions.Center);
            Button("NextCard", comic, new Vector2(1, 0), new Vector2(-140, 48), new Vector2(210, 60), "下一幕 →", NextCard);
            Button("SkipIntro", comic, new Vector2(0, 0), new Vector2(140, 48), new Vector2(210, 60), "跳过前情", ShowTitle, false);
            progressText = Text("ProgressHint", comic, new Vector2(.5f, 0), new Vector2(0, 57), new Vector2(700, 42), "", 18, TextAlignmentOptions.Center, Theme.Muted);
            var track = Box("ProgressTrack", comic, Vector2.zero, new Vector2(600, 3), Theme.Dim);
            track.rectTransform.anchorMin = track.rectTransform.anchorMax = new Vector2(.5f, 0);
            track.rectTransform.anchoredPosition = new Vector2(0, 36);
            progressFill = Box("ProgressFill", track.transform, Vector2.zero, new Vector2(600, 3), Theme.Amber);
            progressFill.rectTransform.pivot = new Vector2(0, .5f);
            progressFill.rectTransform.anchorMin = progressFill.rectTransform.anchorMax = new Vector2(0, .5f);

            titleRoot = Group("TitleScreen", canvasRoot);
            var title = (RectTransform)titleRoot.transform;
            Text("TitleEyebrow", title, new Vector2(.5f, .5f), new Vector2(0, 180), new Vector2(1000, 58), "MIDNIGHT MUSIC ROOM", 25, TextAlignmentOptions.Center, Theme.Amber);
            var titleName = Text("TitleName", title, new Vector2(.5f, .5f), new Vector2(0, 55), new Vector2(1300, 160), "午夜音乐室", 86, TextAlignmentOptions.Center);
            titleName.fontStyle = FontStyles.Bold;
            titleHint = Text("TitleHint", title, new Vector2(.5f, .5f), new Vector2(0, -65), new Vector2(1200, 80), "", 24, TextAlignmentOptions.Center, Theme.Muted);
            Button("StartTutorial", title, new Vector2(.5f, .5f), new Vector2(0, -190), new Vector2(380, 74), "开始  /  Enter", BeginTutorial);
            Button("ReplayIntro", title, new Vector2(.5f, .5f), new Vector2(0, -280), new Vector2(300, 58), "重看前情", ReplayIntro, false);
            Text("TitleFooter", title, new Vector2(.5f, 0), new Vector2(0, 44), new Vector2(1200, 48), "节拍练习区 → 第一关「午夜第一课」", 20, TextAlignmentOptions.Center, Theme.Muted);

            videoRoot = Group("OpeningVideo", canvasRoot);
            var video = (RectTransform)videoRoot.transform;
            Fill("VideoBackdrop", video, Theme.Background);
            var surface = Rect("VideoImage", video, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1600, 900));
            videoImage = surface.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            videoImage.raycastTarget = false;
            surface.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>().aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            Button("SkipVideo", video, new Vector2(1, 1), new Vector2(-70, -48), new Vector2(210, 60), "跳过前情", ShowTitle);
        }

        private void DrawCardArt(int index)
        {
            foreach (Transform child in drawing) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            Box("Floor", drawing, new Vector2(0, -180), new Vector2(1320, 45), Theme.Dim);
            for (int i = 0; i < 5; i++) Box("MusicStaff" + i, drawing, new Vector2(80, 70 + i * 18), new Vector2(1020, 2), Theme.Dim);
            Box("Window", drawing, new Vector2(-390, 32), new Vector2(205, 260), Theme.Window);
            Box("WindowVertical", drawing, new Vector2(-390, 32), new Vector2(9, 260), Theme.Background);
            Box("WindowHorizontal", drawing, new Vector2(-390, 32), new Vector2(205, 9), Theme.Background);
            Box("Piano", drawing, new Vector2(-260, -95), new Vector2(310, 130), Theme.Piano);
            Box("Keys", drawing, new Vector2(-260, -60), new Vector2(285, 24), Theme.Paper);
            for (int i = 0; i < 13; i++) Box("Key" + i, drawing, new Vector2(-390 + i * 21, -55), new Vector2(8, 18), Theme.Background);
            Text("PanelNumber", drawing, new Vector2(1, .5f), new Vector2(-50, 0), new Vector2(180, 220), (index + 1).ToString("00"), 130, TextAlignmentOptions.Center, Theme.Dim);
            DrawGirl(new Vector2(-35, -62));
            if (index == 1)
            {
                Circle("Clock", drawing, new Vector2(240, 45), 132, Theme.Paper);
                var hand = Box("ClockHand", drawing, new Vector2(240, 65), new Vector2(6, 56), Theme.Background);
                hand.rectTransform.localRotation = Quaternion.Euler(0, 0, -12);
                Box("ClockOtherHand", drawing, new Vector2(264, 45), new Vector2(54, 5), Theme.Background);
            }
            else if (index == 2 || index == 5)
            {
                DrawDoll(new Vector2(235, -58), index == 5);
                if (index == 2) DrawDoll(new Vector2(390, -70), false);
            }
            else if (index >= 3)
            {
                Box("ExitFrame", drawing, new Vector2(310, -15), new Vector2(160, 290), Theme.Amber);
                Box("ExitDoor", drawing, new Vector2(300, -15), new Vector2(135, 280), Theme.Piano);
                for (int i = 0; i < 4; i++)
                    Box("BeatStep" + i, drawing, new Vector2(75 + i * 52, -148 + i * 14), new Vector2(38, 14), i % 2 == 0 ? Theme.Amber : Theme.Dim);
            }
            else
            {
                var score = Box("UnfinishedScore", drawing, new Vector2(215, 0), new Vector2(190, 130), Theme.Paper);
                score.rectTransform.localRotation = Quaternion.Euler(0, 0, -8);
                for (int i = 0; i < 4; i++) Box("ScoreLine" + i, score.transform, new Vector2(0, -30 + i * 20), new Vector2(150, 2), Theme.Dim);
            }
        }

        private void DrawGirl(Vector2 position)
        {
            var actor = Rect("GirlSilhouette", drawing, new Vector2(.5f, .5f), position, Vector2.zero);
            Circle("Hair", actor, new Vector2(0, 80), 61, Theme.Piano);
            Circle("Face", actor, new Vector2(6, 75), 45, Theme.Paper);
            Box("Coat", actor, Vector2.zero, new Vector2(48, 90), Theme.Girl);
            Box("LegL", actor, new Vector2(-13, -68), new Vector2(17, 55), Theme.Piano);
            Box("LegR", actor, new Vector2(14, -68), new Vector2(17, 55), Theme.Piano);
            var arm = Box("MalletHandle", actor, new Vector2(48, -4), new Vector2(7, 88), Theme.Paper);
            arm.rectTransform.localRotation = Quaternion.Euler(0, 0, -35);
            var mallet = Box("WoodenMallet", actor, new Vector2(72, 30), new Vector2(48, 28), Theme.Amber);
            mallet.rectTransform.localRotation = Quaternion.Euler(0, 0, -35);
        }

        private void DrawDoll(Vector2 position, bool conductor)
        {
            var doll = Rect(conductor ? "ConductorSilhouette" : "DollSilhouette", drawing, new Vector2(.5f, .5f), position, Vector2.zero);
            Circle("ClothHead", doll, new Vector2(0, 70), 64, Theme.Paper);
            Box("ClothBody", doll, Vector2.zero, new Vector2(58, 85), Theme.Muted);
            Box("LegL", doll, new Vector2(-18, -65), new Vector2(20, 52), Theme.Muted);
            Box("LegR", doll, new Vector2(18, -65), new Vector2(20, 52), Theme.Muted);
            if (conductor)
            {
                var baton = Box("Baton", doll, new Vector2(65, 40), new Vector2(6, 125), Theme.Amber);
                baton.rectTransform.localRotation = Quaternion.Euler(0, 0, -40);
            }
        }

        private void LoadCards()
        {
            if (storyJson != null && !string.IsNullOrWhiteSpace(storyJson.text))
            {
                try
                {
                    var document = JsonUtility.FromJson<StoryDocument>(storyJson.text);
                    if (document != null && document.cards != null && document.cards.Length > 0) cards = document.cards;
                }
                catch (Exception exception) { Debug.LogWarning("Opening JSON could not be read; using fallback cards. " + exception.Message); }
            }
            if (cards != null) return;
            cards = new[]
            {
                Card("未完的告别曲", "搬走前的夜晚，小弥回到旧音乐教室，取那张没写完的乐谱。", "旧钢琴与未完成乐谱", 4),
                Card("零点停拍", "午夜，节拍器卡在最后一小节。门锁住了，桌椅高过她的头顶。", "停住的时钟与锁门", 4),
                Card("练习还没结束", "旧布偶踏着练习节奏醒来，把她拦在通道里。", "布偶醒来", 4),
                Card("第一声回答", "她握紧木琴槌，敲出记忆里的第一拍。脚下地板随之亮起。", "木琴槌与交错舞池", 8),
                Card("把旋律走完", "每踏准一拍，就有一枚音符归位。出口在墙角后亮起微光。", "脚步通向门后的光", 4),
                Card("下一拍由你来写", "走廊深处传来代课指挥的敲击声。小弥举起木琴槌，准备接住下一拍。", "远处的指挥与下一拍", 8)
            };
        }

        private static ComicCard Card(string title, string body, string cue, float duration)
            => new ComicCard { title = title, body = body, visualCue = cue, beatDuration = duration };

        private static bool CanReadKeyboard()
        {
            if (!Application.isFocused) return false;
#if UNITY_EDITOR
            var window = UnityEditor.EditorWindow.focusedWindow;
            return window != null && window.GetType().Name == "GameView";
#else
            return true;
#endif
        }
        private static void ClearSelection() { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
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
        private static GameObject Group(string name, Transform parent)
        {
            var rect = Rect(name, parent, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect.gameObject;
        }
        private static UnityEngine.UI.Image Fill(string name, Transform parent, Color color)
        {
            var go = Group(name, parent);
            var image = go.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return image;
        }
        private static UnityEngine.UI.Image Box(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(name, parent, new Vector2(.5f, .5f), position, size);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return image;
        }
        private void Circle(string name, Transform parent, Vector2 position, float size, Color color)
        { Box(name, parent, position, Vector2.one * size, color).sprite = circle; }
        private TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string value, float fontSize, TextAlignmentOptions alignment, Color? color = null)
        {
            var rect = Rect(name, parent, anchor, position, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = fontSize; text.color = color ?? Theme.Paper;
            text.alignment = alignment; text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate; text.raycastTarget = false;
            return text;
        }
        private void Button(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string label, Action action, bool primary = true)
        {
            var rect = Rect(name, parent, anchor, position, size);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = primary ? Theme.Button : Theme.Panel; image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image;
            var navigation = button.navigation; navigation.mode = UnityEngine.UI.Navigation.Mode.None; button.navigation = navigation;
            button.onClick.AddListener(() => action?.Invoke());
            Text("Label", rect, new Vector2(.5f, .5f), Vector2.zero, size - new Vector2(18, 8), label, 23, TextAlignmentOptions.Center);
        }
        private Sprite MakeCircle()
        {
            const int side = 64;
            circleTexture = new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "OpeningCircle" };
            var pixels = new Color[side * side];
            for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
            {
                var pixel = Theme.White;
                pixel.a = Mathf.Clamp01(31 - Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * 32));
                pixels[y * side + x] = pixel;
            }
            circleTexture.SetPixels(pixels); circleTexture.Apply(false, true);
            return Sprite.Create(circleTexture, new UnityEngine.Rect(0, 0, side, side), Vector2.one * .5f, side);
        }
        private void OnDestroy()
        {
            StopIntroMusic();
            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -= PreparedVideo; videoPlayer.loopPointReached -= CompletedVideo;
                videoPlayer.errorReceived -= FailedVideo; videoPlayer.Stop(); videoPlayer.targetTexture = null;
            }
            if (videoTexture != null) { videoTexture.Release(); Destroy(videoTexture); }
            if (circle != null) Destroy(circle);
            if (circleTexture != null) Destroy(circleTexture);
        }
        private static class Theme
        {
            public static readonly Color Background = Hex("101D25");
            public static readonly Color Panel = Hex("20313A");
            public static readonly Color Dim = Hex("3D5157");
            public static readonly Color Paper = Hex("E9DBC0");
            public static readonly Color Muted = Hex("ABB8B3");
            public static readonly Color Amber = Hex("E8B465");
            public static readonly Color Window = Hex("557B92");
            public static readonly Color Piano = Hex("192228");
            public static readonly Color Girl = Hex("AB805C");
            public static readonly Color Button = Hex("566B6B");
            public static readonly Color White = Hex("FFFFFF");
            private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color result); return result; }
        }
    }
}
