#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>Creates a separate experimental scene and app without replacing existing flows.</summary>
    public static class FreeCombatSceneSetup
    {
        public const string ScenePath = "Assets/Scenes/FreeCombatPrototype.unity";

        [MenuItem("Midnight Music Room/Create Free Rhythm Combat Prototype")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before creating the free combat scene.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("FreeRhythmCombat_Runtime").AddComponent<FreeRhythmCombatController>();
            game.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset");
            game.musicTrack = AssetDatabase.LoadAssetAtPath<MusicTrack>("Assets/MidnightMusicRoom/Config/PrototypeMusic.asset");
            game.cameraProfile = AssetDatabase.LoadAssetAtPath<CameraProfile>("Assets/MidnightMusicRoom/Config/BC1RearCamera.asset");
            game.autoStartOnLoad = true;
            EditorUtility.SetDirty(game);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save the independent free combat scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("Independent free rhythm combat scene created. Existing opening, tutorial, grid and FP scenes were preserved.");
        }

        [MenuItem("Midnight Music Room/Build Free Rhythm Combat macOS")]
        public static void BuildMac()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before building.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) throw new InvalidOperationException("Create the independent free combat scene first.");
            AssetDatabase.SaveAssets();
            string oldProduct = PlayerSettings.productName;
            try
            {
                PlayerSettings.productName = "Midnight Music Room - Free Rhythm Combat";
                string output = Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, "MidnightMusicRoom-Free.app");
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = BuildTarget.StandaloneOSX, locationPathName = output, options = BuildOptions.None });
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Free rhythm combat build failed.");
                Debug.Log("Free rhythm combat build succeeded; errors=" + report.summary.totalErrors + "; warnings=" + report.summary.totalWarnings);
            }
            finally { PlayerSettings.productName = oldProduct; AssetDatabase.SaveAssets(); }
        }
    }
}
#endif
