using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Finish the verification Play Mode session before building.");
string output = "/Users/huangszehan/Documents/Codex/2026-11-23/midnight-level1-art-story/outputs/Pause-Menu-and-Studio-Refresh-v2";
string app = "/Users/huangszehan/Documents/Codex/2026-11-23/midnight-level1-art-story/outputs/教堂钟院-Unity首轮替换-v1/Clockyard-Free.app";
Directory.CreateDirectory(output);
string previousName=PlayerSettings.productName;
var group=UnityEditor.Build.NamedBuildTarget.Standalone;
string previousId=PlayerSettings.GetApplicationIdentifier(group);
BuildReport report;
try
{
    PlayerSettings.productName="Clockyard - Free";
    PlayerSettings.SetApplicationIdentifier(group,"com.midnight.clockyard.free");
    report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
        scenes = new[] { "Assets/Scenes/StudioIntroBoot.unity", "Assets/Scenes/FreeCombatPrototype.unity" },
        target = BuildTarget.StandaloneOSX, locationPathName = app, options = BuildOptions.None
    });
}
finally
{
    PlayerSettings.productName=previousName;
    PlayerSettings.SetApplicationIdentifier(group,previousId);
    AssetDatabase.SaveAssets();
}
var summary = report.summary;
var result = new { result = summary.result.ToString(), errors = summary.totalErrors, warnings = summary.totalWarnings,
    bytes = summary.totalSize, seconds = summary.totalTime.TotalSeconds, path = app,
    studioMovie = "New supplied movie, same streaming path", pauseMenu = "Reference gold ring and restrained English typography" };
File.WriteAllText(Path.Combine(output, "build-result.json"), Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Refreshed player build failed.");
return result;
