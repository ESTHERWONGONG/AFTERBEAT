using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using MidnightMusicRoom;
using UnityEngine;

if(!Application.isPlaying)throw new InvalidOperationException("Review requires Play Mode.");
var game=UnityEngine.Object.FindAnyObjectByType<FreeRhythmCombatController>();
var hud=UnityEngine.Object.FindAnyObjectByType<FreeCombatHud>();
if(!game||game.HasStarted||game.StoryIntroActive)throw new InvalidOperationException("Review needs a fresh title screen.");
game.ReadHardwareInput=false;
string output="/Users/huangszehan/Documents/Codex/2026-11-23/midnight-level1-art-story/outputs/Start-to-CG-Transition-v1";
var title=UnityEngine.Object.FindAnyObjectByType<AfterbeatTitlePlaceholder>(FindObjectsInactive.Include);
var backdrop=UnityEngine.Object.FindAnyObjectByType<AfterbeatTitleVideoBackdrop>(FindObjectsInactive.Include);
var ready=System.Diagnostics.Stopwatch.StartNew();
while(backdrop&&!backdrop.IsPlaying&&ready.Elapsed.TotalSeconds<8)await Task.Delay(50);
ScreenCapture.CaptureScreenshot(Path.Combine(output,"01-Title-Before-Start.png"));
await Task.Delay(100);
int originalCount=game.StoryIntroPlayCount;
var timer=System.Diagnostics.Stopwatch.StartNew();
game.StartRun();
var movie=game.StoryIntroPresentation;
var immediate=new {state=movie.State,alpha=movie.BlackAlpha,titleVisible=title.isActiveAndEnabled,gameStarted=game.HasStarted,menuPage=hud.MenuPage,volume=movie.NativeAudioVolume};
bool immediatePass=movie.TitleTransitionActive&&movie.BlackAlpha<.001f&&title.isActiveAndEnabled&&!game.HasStarted&&hud.MenuPage=="";
bool skipBlocked=!game.SkipStoryIntro();
hud.MoveMenu(1);hud.SubmitMenu();game.StartRun();
bool singleStart=movie==game.StoryIntroPresentation&&game.StoryIntroPlayCount==originalCount+1;
var samples=new List<object>();
bool titleFade=false,cgFade=false,blackHold=false,steady=false;
bool titleStayed=true,menuStayedLocked=true,movieStayedSilent=true,monotonic=true;
float previousAlpha=0;double firstMovieAt=-1;long maxFrame=-1;
while(timer.Elapsed.TotalSeconds<4)
{
    if(movie==null)throw new InvalidOperationException("Movie disappeared during the opening transition.");
    float alpha=movie.BlackAlpha;bool entering=movie.TitleTransitionActive;
    if(entering)
    {
        titleStayed&=title.isActiveAndEnabled;
        menuStayedLocked&=hud.MenuPage=="";
        movieStayedSilent&=!movie.IsPlaying&&movie.NativeAudioVolume==0;
        monotonic&=alpha>=previousAlpha;previousAlpha=alpha;
        if(!titleFade&&alpha>.25f&&alpha<.8f)
        {ScreenCapture.CaptureScreenshot(Path.Combine(output,"02-Title-Fading-Out.png"));titleFade=true;}
        game.StartRun();hud.SubmitMenu();
    }
    else if(movie.State=="Preparing"&&alpha>.999f)
    {
        if(!blackHold)ScreenCapture.CaptureScreenshot(Path.Combine(output,"03-Black-Bridge.png"));
        blackHold=true;
    }
    if(movie.State=="Playing")
    {
        if(firstMovieAt<0)firstMovieAt=timer.Elapsed.TotalSeconds;
        maxFrame=Math.Max(maxFrame,movie.Frame);
        if(!cgFade&&alpha>.1f&&alpha<.8f)
        {ScreenCapture.CaptureScreenshot(Path.Combine(output,"04-CG-Fading-In.png"));cgFade=true;}
        if(!steady&&alpha<.001f)
        {ScreenCapture.CaptureScreenshot(Path.Combine(output,"05-CG-Playing.png"));steady=true;}
    }
    samples.Add(new {elapsed=timer.Elapsed.TotalSeconds,state=movie.State,alpha,volume=movie.NativeAudioVolume,frame=movie.Frame,titleVisible=title.isActiveAndEnabled,menuPage=hud.MenuPage,started=game.HasStarted});
    await Task.Delay(16);
}
bool guarded=singleStart&&game.StoryIntroPlayCount==originalCount+1;
game.TogglePause();await Task.Delay(100);
bool paused=game.Paused&&movie.IsPaused&&movie.NativeAudioMuted&&hud.MenuPage=="Paused";
game.TogglePause();await Task.Delay(120);
bool resumed=!game.Paused&&!movie.IsPaused&&hud.MenuPage=="";
bool skipAfterPlayback=game.SkipStoryIntro();
var handoffTimer=System.Diagnostics.Stopwatch.StartNew();
while(movie!=null&&handoffTimer.Elapsed.TotalSeconds<5)await Task.Delay(30);
bool released=game.HasStarted&&!game.StoryIntroVisible;
int countBeforeRestart=game.StoryIntroPlayCount;
game.RestartRun();
bool retryDoesNotReplay=!game.StoryIntroActive&&game.StoryIntroPlayCount==countBeforeRestart;
var report=new {passed=immediatePass&&skipBlocked&&guarded&&titleStayed&&menuStayedLocked&&movieStayedSilent&&monotonic&&titleFade&&blackHold&&cgFade&&steady&&firstMovieAt>=.7&&maxFrame>2&&paused&&resumed&&skipAfterPlayback&&released&&retryDoesNotReplay,immediate,skipBlocked,guarded,titleStayed,menuStayedLocked,movieStayedSilent,monotonic,titleFade,blackHold,cgFade,steady,firstMovieAt,maxFrame,paused,resumed,skipAfterPlayback,released,retryDoesNotReplay,samples};
File.WriteAllText(Path.Combine(output,"transition-review.json"),Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
if(!report.passed)throw new InvalidOperationException("Transition review failed; inspect transition-review.json.");
return new {report.passed,report.firstMovieAt,report.maxFrame,report.titleFade,report.cgFade,report.guarded,report.paused,report.resumed,report.released,report.retryDoesNotReplay};
