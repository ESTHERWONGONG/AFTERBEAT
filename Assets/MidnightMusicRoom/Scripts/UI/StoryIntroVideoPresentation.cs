using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;

namespace MidnightMusicRoom
{
    /// <summary>One movie plane in the existing HUD canvas, followed by a short black-to-game reveal.</summary>
    public sealed class StoryIntroVideoPresentation : MonoBehaviour
    {
        public string State { get; private set; } = "FadingTitle";
        public string FinishReason { get; private set; }
        public bool IsPaused { get; private set; }
        public bool BlocksGameplay => State != "Revealing" && State != "Done" && State != "Aborted";
        public bool HasPresentedFrame { get; private set; }
        public bool TitleTransitionActive => State == "FadingTitle";
        public bool IsPlaying => video && video.isPlaying;
        public long Frame => video ? video.frame : -1;
        public double MovieTime => video ? video.time : 0;
        public bool NativeAudioPlaying => audioOutput && audioOutput.isPlaying && !audioOutput.mute && audioOutput.volume > 0;
        public bool NativeAudioMuted => audioOutput && audioOutput.mute;
        public float NativeAudioVolume => audioOutput ? audioOutput.volume : 0;
        public float BlackAlpha => black ? black.color.a : 0;
        public int HandoffCount { get; private set; }
        public bool SkipButtonVisible=>!IsPaused&&skipArmed&&shownAge>=MovieFadeSeconds&&State=="Playing";
        public bool SkipButtonHovered=>SkipButtonVisible&&Application.isFocused&&Mouse.current!=null&&skipRoot&&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)skipRoot.transform,Mouse.current.position.ReadValue(),null);
        GameObject skipRoot;
        UnityEngine.UI.Button skipButton;
        VideoPlayer video;
        AudioSource audioOutput;
        RenderTexture texture;
        UnityEngine.UI.RawImage picture;
        UnityEngine.UI.Image black;
        GameObject letterbox;
        Action releaseGame;
        float age, shownAge, transitionAge, releasedFor, closingFrom;
        bool skipArmed, destroyed, prepared;
        string pendingFinish;
        const float MovieVolume = 1;
        const float TitleChoiceHoldSeconds = .45f;
        const float TitleFadeSeconds = 1.25f;
        const float BlackHoldSeconds = .32f;
        const float MovieFadeSeconds = .65f;

        public static StoryIntroVideoPresentation Create(Transform canvasRoot, string filename, Action onRelease)
        {
            var go = new GameObject("StoryIntroMovie", typeof(RectTransform));
            var rect=(RectTransform)go.transform;rect.SetParent(canvasRoot,false);
            Stretch(rect);
            var self=go.AddComponent<StoryIntroVideoPresentation>();self.releaseGame=onRelease;
            var background=new GameObject("MovieLetterbox",typeof(RectTransform),typeof(CanvasRenderer),typeof(UnityEngine.UI.Image));
            background.transform.SetParent(rect,false);Stretch((RectTransform)background.transform);
            background.GetComponent<UnityEngine.UI.Image>().color=Color.black;
            self.letterbox=background;self.letterbox.SetActive(false);
            var plane=new GameObject("OriginalStoryMovie",typeof(RectTransform),typeof(CanvasRenderer),typeof(UnityEngine.UI.RawImage),typeof(UnityEngine.UI.AspectRatioFitter));
            plane.transform.SetParent(rect,false);Stretch((RectTransform)plane.transform);
            self.picture=plane.GetComponent<UnityEngine.UI.RawImage>();self.picture.raycastTarget=false;
            plane.SetActive(false);
            var fit=plane.GetComponent<UnityEngine.UI.AspectRatioFitter>();fit.aspectMode=UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=2562f/1440f;
            var cover=new GameObject("StoryTransitionBlack",typeof(RectTransform),typeof(CanvasRenderer),typeof(UnityEngine.UI.Image));
            cover.transform.SetParent(rect,false);Stretch((RectTransform)cover.transform);
            self.black=cover.GetComponent<UnityEngine.UI.Image>();self.black.color=Color.clear;self.black.raycastTarget=true;
            self.texture=new RenderTexture(2562,1440,0,RenderTextureFormat.ARGB32){name="StoryIntro_RT",filterMode=FilterMode.Bilinear};self.texture.Create();
            self.picture.texture=self.texture;
            self.audioOutput=go.AddComponent<AudioSource>();self.audioOutput.playOnAwake=false;self.audioOutput.loop=false;
            self.audioOutput.spatialBlend=0;self.audioOutput.volume=0;self.audioOutput.priority=48;
            self.video=go.AddComponent<VideoPlayer>();self.video.playOnAwake=false;self.video.isLooping=false;
            self.video.source=VideoSource.Url;self.video.renderMode=VideoRenderMode.RenderTexture;self.video.targetTexture=self.texture;
            self.video.aspectRatio=VideoAspectRatio.FitInside;self.video.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;
            self.video.waitForFirstFrame=true;self.video.skipOnDrop=true;self.video.sendFrameReadyEvents=true;
            self.video.audioOutputMode=VideoAudioOutputMode.AudioSource;self.video.controlledAudioTrackCount=1;
            self.video.EnableAudioTrack(0,true);self.video.SetTargetAudioSource(0,self.audioOutput);
            self.video.prepareCompleted+=self.Prepared;self.video.frameReady+=self.FirstFrame;
            self.video.loopPointReached+=self.Ended;self.video.errorReceived+=self.Failed;
            string file=Path.Combine(Application.streamingAssetsPath,filename);
            if(!File.Exists(file)){self.BeginFinish("Unavailable");return self;}
            self.BuildSkipButton(rect);
            self.video.url=new Uri(file).AbsoluteUri;self.video.Prepare();return self;
        }
        static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        void BuildSkipButton(Transform parent)
        {
            skipRoot=new GameObject("SkipButton",typeof(RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));
            var rect=(RectTransform)skipRoot.transform;rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,0);
            rect.anchoredPosition=new Vector2(-46,34);rect.sizeDelta=new Vector2(310,50);
            var hitArea=skipRoot.GetComponent<UnityEngine.UI.Image>();hitArea.color=Color.clear;hitArea.raycastTarget=true;
            skipButton=skipRoot.GetComponent<UnityEngine.UI.Button>();skipButton.targetGraphic=hitArea;
            skipButton.transition=UnityEngine.UI.Selectable.Transition.None;
            skipButton.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};
            var label=new GameObject("Label",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));
            label.transform.SetParent(rect,false);Stretch((RectTransform)label.transform);
            var text=label.GetComponent<TMPro.TextMeshProUGUI>();
            var font=Resources.Load<TMPro.TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            if(font)text.font=font;
            text.text="CLICK TO SKIP →";text.fontSize=20;text.color=Color.white;
            text.alignment=TMPro.TextAlignmentOptions.MidlineRight;text.raycastTarget=false;
            skipButton.onClick.AddListener(()=>{RequestSkip();});
            skipRoot.SetActive(false);
        }
        void UpdateSkipButton()
        {
            bool visible=SkipButtonVisible;
            if(skipRoot&&skipRoot.activeSelf!=visible)skipRoot.SetActive(visible);
            if(skipButton)skipButton.interactable=visible;
        }
        void Prepared(VideoPlayer source)
        {
            prepared=true;
        }
        void FirstFrame(VideoPlayer source,long frame)
        {
            if(State!="Starting"&&State!="Playing")return;
            HasPresentedFrame=true;State="Playing";source.sendFrameReadyEvents=false;
        }
        void Ended(VideoPlayer source){BeginFinish("Completed");}
        void Failed(VideoPlayer source,string message)
        {
            Debug.LogWarning("Story movie could not play; continuing to the lesson. "+message);BeginFinish("PlaybackFallback");
        }
        public bool RequestSkip()
        {
            if(IsPaused||!skipArmed||shownAge<.45f||(State!="Playing"&&State!="Starting"))return false;
            BeginFinish("Skipped");return true;
        }
        public void SetPaused(bool paused)
        {
            if(IsPaused==paused||State=="Done"||State=="Aborted")return;
            IsPaused=paused;audioOutput.mute=paused;UpdateSkipButton();
            if(paused){video.Pause();audioOutput.Pause();}
            else if(State=="Playing"||State=="Starting"){video.Play();audioOutput.UnPause();}
        }
        public void Advance(float deltaTime,bool anyControlHeld)
        {
            if(destroyed||IsPaused)return;
            UpdateSkipButton();
            float dt=Mathf.Clamp(deltaTime,0,.1f);age+=dt;
            if(!anyControlHeld)skipArmed=true;
            if(State=="FadingTitle")
            {
                transitionAge+=dt;
                SetBlack(Mathf.SmoothStep(0,1,(transitionAge-TitleChoiceHoldSeconds)/TitleFadeSeconds));
                if(transitionAge<TitleChoiceHoldSeconds+TitleFadeSeconds)return;
                // Only replace the live title once it is completely covered.
                SetBlack(1);letterbox.SetActive(true);picture.gameObject.SetActive(true);
                State="Preparing";transitionAge=0;
                if(pendingFinish!=null){BeginFinish(pendingFinish);return;}
                return;
            }
            if(State=="Preparing"||State=="Starting")
            {
                transitionAge+=dt;
                if(State=="Preparing"&&prepared&&transitionAge>=BlackHoldSeconds)
                {State="Starting";audioOutput.volume=0;video.Play();}
                if(age>12)BeginFinish("PrepareTimeout");return;
            }
            if(State=="Playing")
            {
                shownAge+=dt;float reveal=Mathf.SmoothStep(0,1,shownAge/MovieFadeSeconds);
                SetBlack(1-reveal);audioOutput.volume=MovieVolume*reveal;return;
            }
            if(State=="Closing")
            {
                transitionAge+=dt;float u=Mathf.Clamp01(transitionAge/.32f);
                SetBlack(Mathf.Lerp(closingFrom,1,Mathf.SmoothStep(0,1,u)));audioOutput.volume=MovieVolume*(1-u);
                if(u<1)return;
                video.Stop();audioOutput.Stop();picture.gameObject.SetActive(false);
                // Remove the opaque letterbox only after the matching real camera has been prepared.
                State="AwaitingRelease";transitionAge=0;releasedFor=0;
            }
            if(State=="AwaitingRelease")
            {
                releasedFor=anyControlHeld?0:releasedFor+dt;
                if(releasedFor<.10f)return;
                State="Revealing";transitionAge=0;HandoffCount++;
                var callback=releaseGame;releaseGame=null;callback?.Invoke();
                letterbox.SetActive(false);return;
            }
            if(State=="Revealing")
            {
                transitionAge+=dt;SetBlack(1-Mathf.SmoothStep(0,1,transitionAge/.65f));
                black.raycastTarget=false;
                if(transitionAge>=.65f){State="Done";Destroy(gameObject);}
            }
        }
        void BeginFinish(string reason)
        {
            if(State=="FadingTitle"){pendingFinish=reason;return;}
            if(State=="Closing"||State=="AwaitingRelease"||State=="Revealing"||State=="Done"||State=="Aborted")return;
            FinishReason=reason;closingFrom=BlackAlpha;State="Closing";transitionAge=0;UpdateSkipButton();
        }
        void SetBlack(float a){black.color=new Color(0,0,0,Mathf.Clamp01(a));}
        public void Abort()
        {State="Aborted";releaseGame=null;if(video)video.Stop();if(audioOutput)audioOutput.Stop();Destroy(gameObject);}
        void OnDestroy()
        {
            destroyed=true;releaseGame=null;
            if(video){video.prepareCompleted-=Prepared;video.frameReady-=FirstFrame;video.loopPointReached-=Ended;video.errorReceived-=Failed;video.Stop();video.targetTexture=null;}
            if(audioOutput)audioOutput.Stop();
            if(texture){texture.Release();Destroy(texture);}
        }
    }
}
