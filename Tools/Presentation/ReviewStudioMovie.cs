using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MidnightMusicRoom;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

if (!Application.isPlaying) throw new InvalidOperationException("Review requires the verification Play Mode session.");
string output = "/Users/huangszehan/Documents/Codex/2026-11-23/midnight-level1-art-story/outputs/Pause-Menu-and-Studio-Refresh-v2";
Directory.CreateDirectory(output);
var loaded = SceneManager.LoadSceneAsync("StudioIntroBoot", LoadSceneMode.Single);
while (!loaded.isDone) await Task.Delay(30);
var intro = UnityEngine.Object.FindAnyObjectByType<StudioIntroBoot>();
if (intro == null) throw new InvalidOperationException("Studio intro was not created.");
var samples = new List<object>();
bool captured = false, heardAudio = false;
long highestFrame = -1;
var timer = System.Diagnostics.Stopwatch.StartNew();
while (timer.Elapsed.TotalSeconds < 18)
{
    if (intro != null && intro.State == "Playing")
    {
        highestFrame = Math.Max(highestFrame, intro.PlaybackFrame);
        heardAudio |= intro.MovieAudioPlaying;
        samples.Add(new { time = intro.PlaybackTime, frame = intro.PlaybackFrame, audio = intro.MovieAudioPlaying });
        if (!captured && intro.PlaybackTime > 1.3 && intro.HasPresentedFrame)
        {
            var player = intro.GetComponent<VideoPlayer>();
            var previous = RenderTexture.active;
            var texture = player.targetTexture;
            RenderTexture.active = texture;
            var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(output, "Studio-New-Video-Playback.png"), pixels.EncodeToPNG());
            UnityEngine.Object.Destroy(pixels);
            RenderTexture.active = previous;
            captured = true;
        }
    }
    if (intro.FinishReason != null && SceneManager.GetActiveScene().name == "FreeCombatPrototype") break;
    await Task.Delay(100);
}
var game = UnityEngine.Object.FindAnyObjectByType<FreeRhythmCombatController>();
var report = new {
    finishReason = intro.FinishReason, highestFrame, audioObserved = heardAudio, captured,
    nextScene = SceneManager.GetActiveScene().name,
    returnedToTitle = game != null && !game.HasStarted,
    samples
};
File.WriteAllText(Path.Combine(output, "studio-playback-review.json"), Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
return report;
