using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace MidnightMusicRoom
{
    /// <summary>Silent moving menu painting. The entrance bell belongs to the menu visit, never the loop.</summary>
    [DisallowMultipleComponent]
    public sealed class AfterbeatTitleVideoBackdrop : MonoBehaviour
    {
        const string MovieFile = "AfterbeatTitleLoop.mp4";
        UnityEngine.UI.RawImage picture;
        Texture poster;
        VideoPlayer player;
        AudioSource bell;
        RenderTexture movieTexture;
        bool configured, bellPlayed;
        float prepareAge;
        public string State { get; private set; } = "Unbound";
        public int LoopCount { get; private set; }
        public int BellPlayCount { get; private set; }
        public long PlaybackFrame => player ? player.frame : -1;
        public double PlaybackTime => player ? player.time : 0;
        public bool IsPlaying => player && player.isPlaying;
        public bool VideoAudioMuted => player && player.audioOutputMode == VideoAudioOutputMode.None;

        public static AfterbeatTitleVideoBackdrop Attach(UnityEngine.UI.RawImage picture, Texture poster)
        {
            var backdrop = picture.gameObject.AddComponent<AfterbeatTitleVideoBackdrop>();
            backdrop.Configure(picture, poster);
            return backdrop;
        }

        void Configure(UnityEngine.UI.RawImage image, Texture still)
        {
            picture = image; poster = still; picture.texture = poster;
            movieTexture = new RenderTexture(2550,1440,0,RenderTextureFormat.ARGB32)
                { name = "AfterbeatTitleLoop_RT", filterMode = FilterMode.Bilinear };
            movieTexture.Create();
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false; player.isLooping = true;
            player.source = VideoSource.Url;
            string root = Application.streamingAssetsPath;
            player.url = root.Contains("://") ? root.TrimEnd('/') + "/" + MovieFile
                : new Uri(Path.Combine(root, MovieFile)).AbsoluteUri;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = movieTexture;
            player.aspectRatio = VideoAspectRatio.FitInside;
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.waitForFirstFrame = true; player.skipOnDrop = true;
            // The prepared file also has no audio track. Neither path can play the source music.
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.prepareCompleted += Prepared;
            player.frameReady += FirstFrame;
            player.loopPointReached += Looped;
            player.errorReceived += Failed;
            bell = gameObject.AddComponent<AudioSource>();
            bell.playOnAwake = false; bell.loop = false; bell.spatialBlend = 0;
            bell.ignoreListenerPause = true; bell.volume = .66f;
            bell.clip = Resources.Load<AudioClip>("MidnightHUD/TitleVideo/EntranceBell");
            configured = true;
            if (isActiveAndEnabled) Open();
        }

        void OnEnable() { if (configured) Open(); }

        void Open()
        {
            bell.volume=.66f;
            picture.texture = poster;
            State = "Preparing"; prepareAge = 0;
            player.sendFrameReadyEvents = true;
            player.Prepare();
            // Returning from the guide is the same menu visit; returning from gameplay reloads FreeCombat.
            if (!bellPlayed && bell.clip)
            {
                bellPlayed = true; BellPlayCount++; bell.Play();
            }
        }

        void Prepared(VideoPlayer source)
        {
            if (!isActiveAndEnabled) return;
            State = "Starting"; source.Play();
        }

        void FirstFrame(VideoPlayer source, long frame)
        {
            if (!isActiveAndEnabled) return;
            picture.texture = movieTexture;
            source.sendFrameReadyEvents = false;
            State = "Playing";
        }

        void Looped(VideoPlayer source) { LoopCount++; }

        public void SetDepartureFade(float amount)
        {
            if(bell)bell.volume=.66f*(1-Mathf.Clamp01(amount));
        }

        void Failed(VideoPlayer source, string message)
        {
            if (!configured) return;
            source.Stop(); picture.texture = poster; State = "PosterFallback";
            Debug.LogWarning("Afterbeat menu movie unavailable; retaining its still painting. " + message);
        }

        void Update()
        {
            if (State != "Preparing" && State != "Starting") return;
            prepareAge += Time.unscaledDeltaTime;
            if (prepareAge > 12) { player.Stop(); picture.texture = poster; State = "PosterFallback"; }
        }

        void OnDisable()
        {
            if (!configured) return;
            player.Stop(); bell.Stop(); picture.texture = poster; State = "Hidden";
        }

        void OnDestroy()
        {
            if (player)
            {
                player.prepareCompleted -= Prepared; player.frameReady -= FirstFrame;
                player.loopPointReached -= Looped; player.errorReceived -= Failed; player.Stop();
                player.targetTexture = null;
            }
            if (bell) bell.Stop();
            if (movieTexture) { movieTexture.Release(); Destroy(movieTexture); }
        }
    }
}
