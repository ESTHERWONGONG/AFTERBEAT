using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace MidnightMusicRoom
{
    /// <summary>Studio ident only. Gameplay is loaded after the movie and starts at its own Ready screen.</summary>
    [DefaultExecutionOrder(-10000), DisallowMultipleComponent]
    public sealed class StudioIntroBoot : MonoBehaviour
    {
        public string movieFile = "URANUSN_StudioIntro.mp4";
        public string nextScene = "FreeCombatPrototype";
        public TMP_FontAsset promptFont;
        [Min(0)] public float skipDelay = .45f;
        [Range(0, 1)] public float movieVolume = 1f;
        [Min(3)] public float prepareTimeout = 15f;
        public int movieWidth = 2562, movieHeight = 1440;

        public string State { get; private set; } = "Preparing";
        public string FinishReason { get; private set; }
        public bool HasPresentedFrame => video != null && video.frame >= 0;
        public long PlaybackFrame => video != null ? video.frame : -1;
        public double PlaybackTime => video != null ? video.time : 0;
        public bool MovieAudioPlaying => audioOutput != null && audioOutput.isPlaying;

        VideoPlayer video;
        AudioSource audioOutput;
        AudioListener listener;
        RenderTexture texture;
        UnityEngine.UI.RawImage picture;
        TextMeshProUGUI prompt;
        UnityEngine.UI.Button skipButton;
        public bool SkipButtonVisible=>State=="Playing"&&!finishing&&playAge>=.8f;
        public bool SkipButtonHovered=>SkipButtonVisible&&Application.isFocused&&Mouse.current!=null&&prompt&&
            RectTransformUtility.RectangleContainsScreenPoint(prompt.rectTransform,Mouse.current.position.ReadValue(),null);
        AsyncOperation preload;
        bool finishing;
        float prepareAge, playAge;

        void Awake()
        {
            var script = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            if (script) promptFont = script;
            var cameraObject = new GameObject("StudioIntroCamera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            var camera = cameraObject.GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black; camera.cullingMask = 0; camera.allowHDR = false;
            listener = cameraObject.GetComponent<AudioListener>();

            var canvasObject = new GameObject("StudioIntroCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32760;
            var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var black = new GameObject("BlackLetterbox", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            black.transform.SetParent(canvasObject.transform, false); Stretch((RectTransform)black.transform);
            black.GetComponent<UnityEngine.UI.Image>().color = Color.black; black.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            var imageObject = new GameObject("OriginalStudioMovie", typeof(RectTransform), typeof(UnityEngine.UI.RawImage), typeof(UnityEngine.UI.AspectRatioFitter));
            imageObject.transform.SetParent(canvasObject.transform, false); Stretch((RectTransform)imageObject.transform);
            picture = imageObject.GetComponent<UnityEngine.UI.RawImage>(); picture.raycastTarget = false;
            picture.color = Color.white; // White deliberately preserves the supplied movie's original colours.
            var fit = imageObject.GetComponent<UnityEngine.UI.AspectRatioFitter>();
            fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = movieWidth / (float)movieHeight;
            texture = new RenderTexture(movieWidth, movieHeight, 0, RenderTextureFormat.ARGB32) { name = "StudioIntroMovie_RT" };
            texture.Create(); var previous = RenderTexture.active; RenderTexture.active = texture;
            GL.Clear(true, true, Color.black); RenderTexture.active = previous; picture.texture = texture;

            var promptObject = new GameObject("SkipHint", typeof(RectTransform), typeof(TextMeshProUGUI));
            promptObject.transform.SetParent(canvasObject.transform, false);
            var rect = (RectTransform)promptObject.transform; rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-48, -42); rect.sizeDelta = new Vector2(390, 38);
            prompt = promptObject.GetComponent<TextMeshProUGUI>(); prompt.raycastTarget = true;
            if (promptFont != null) prompt.font = promptFont;
            prompt.text = "CLICK TO SKIP →";
            prompt.fontSize = 20; prompt.alignment = TextAlignmentOptions.MidlineRight;
            prompt.color = new Color(1, 1, 1, 0);
            skipButton=promptObject.AddComponent<UnityEngine.UI.Button>();skipButton.targetGraphic=prompt;
            skipButton.transition=UnityEngine.UI.Selectable.Transition.None;
            skipButton.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};
            skipButton.interactable=false;skipButton.onClick.AddListener(RequestSkip);
            if(UnityEngine.Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>()==null)
            {
                var events=new GameObject("StudioIntroEventSystem",typeof(UnityEngine.EventSystems.EventSystem));
                events.transform.SetParent(transform,false);
                var input=events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                input.AssignDefaultActions();
            }


            audioOutput = gameObject.AddComponent<AudioSource>(); audioOutput.playOnAwake = false;
            audioOutput.loop = false; audioOutput.spatialBlend = 0; audioOutput.volume = movieVolume;
            video = gameObject.AddComponent<VideoPlayer>(); video.playOnAwake = false; video.isLooping = false;
            video.source = VideoSource.Url; video.renderMode = VideoRenderMode.RenderTexture; video.targetTexture = texture;
            video.aspectRatio = VideoAspectRatio.FitInside; video.waitForFirstFrame = true;
            video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource; video.controlledAudioTrackCount = 1;
            video.prepareCompleted += Prepared; video.loopPointReached += MovieEnded; video.errorReceived += MovieError;
        }

        void OnEnable()=>ApplyBootCursor();
        void LateUpdate()=>ApplyBootCursor();
        void OnApplicationFocus(bool focused)
        {
            if(!focused)AfterbeatCursorPresentation.Set(this,false,false);
            else ApplyBootCursor();
        }
        void OnDisable()=>AfterbeatCursorPresentation.Release(this);
        void ApplyBootCursor()
        {
            bool focused=Application.isFocused;
#if UNITY_EDITOR
            var window=UnityEditor.EditorWindow.focusedWindow;
            focused&=window!=null&&window.GetType().Name=="GameView";
#endif
            // Preparing, playback, held-skip release and scene loading all belong to the ident.
            AfterbeatCursorPresentation.Set(this,focused&&!SkipButtonHovered,false);
        }

        void Start()
        {
            if (!Application.CanStreamedLevelBeLoaded(nextScene))
                throw new InvalidOperationException("Studio intro target is missing from this build: " + nextScene);
            preload = SceneManager.LoadSceneAsync(nextScene, LoadSceneMode.Single);
            preload.allowSceneActivation = false;
            string root = Application.streamingAssetsPath;
            video.url = root.Contains("://") ? root.TrimEnd('/') + "/" + Uri.EscapeDataString(movieFile) : new Uri(Path.Combine(root, movieFile)).AbsoluteUri;
            video.EnableAudioTrack(0, true); video.SetTargetAudioSource(0, audioOutput);
            video.Prepare();
        }

        void Prepared(VideoPlayer player)
        {
            if (finishing) return;
            State = "Playing"; playAge = 0; player.Play();
        }
        void MovieEnded(VideoPlayer player) => Finish("Completed");
        void MovieError(VideoPlayer player, string message)
        {
            Debug.LogWarning("Studio movie could not be played; continuing to the start screen. " + message);
            Finish("VideoError");
        }
        void Update()
        {
            if (finishing) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (State == "Preparing") { prepareAge += dt; if (prepareAge > prepareTimeout) Finish("PrepareTimeout"); return; }
            playAge += dt;
            prompt.color = SkipButtonVisible ? Color.white : new Color(1,1,1,0);
            if(skipButton)skipButton.interactable=SkipButtonVisible;
            if (Application.isFocused && playAge >= skipDelay && SkipPressed()) RequestSkip();
            if (playAge > 20) Finish("PlaybackTimeout");
        }
        public void RequestSkip() { if (!finishing && State == "Playing" && playAge >= skipDelay) Finish("Skipped"); }
        static bool SkipPressed() =>
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));
        static bool SkipHeld() =>
            (Keyboard.current != null && Keyboard.current.anyKey.isPressed) ||
            (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.startButton.isPressed));
        void Finish(string reason)
        {
            if (finishing) return;
            finishing = true; FinishReason = reason; State = "Ending";
            video.Stop(); audioOutput.Stop(); picture.color = Color.black; prompt.enabled = false;
            if(skipButton)skipButton.interactable=false;
            StartCoroutine(ActivateStartScreen());
        }
        IEnumerator ActivateStartScreen()
        {
            // Consume the skip key before the next scene can read Enter/Click as Start.
            while (SkipHeld()) yield return null;
            yield return null;
            listener.enabled = false; State = "Loading";
            if (preload != null) preload.allowSceneActivation = true;
        }
        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        void OnDestroy()
        {
            if (video != null) { video.prepareCompleted -= Prepared; video.loopPointReached -= MovieEnded; video.errorReceived -= MovieError; video.Stop(); }
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (Application.isPlaying && preload != null && !preload.isDone) preload.allowSceneActivation = true;
        }
    }
}
