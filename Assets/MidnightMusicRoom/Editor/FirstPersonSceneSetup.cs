#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMusicRoom.EditorTools
{
    public static class FirstPersonSceneSetup
    {
        public const string Opening="Assets/Scenes/OpeningFP.unity";
        public const string Tutorial="Assets/Scenes/TutorialFP.unity";
        public const string Level="Assets/Scenes/Level01FP.unity";
        const string Config="Assets/MidnightMusicRoom/Config/";

        [MenuItem("Midnight Music Room/Build BC1 First Person macOS")]
        public static void BuildMac()
        {
            AssetDatabase.SaveAssets();
            string output=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"MidnightMusicRoom-FP.app");
            var scenes=new List<string>();foreach(var scene in EditorBuildSettings.scenes)if(scene.enabled)scenes.Add(scene.path);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes.ToArray(),target=BuildTarget.StandaloneOSX,locationPathName=output,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("First-person macOS build failed.");
            Debug.Log("First-person build: "+output+"; errors="+report.summary.totalErrors+"; warnings="+report.summary.totalWarnings);
        }

        [MenuItem("Midnight Music Room/Create BC1 First Person Comparison")]
        public static void Create()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            var music=AssetDatabase.LoadAssetAtPath<MusicTrack>(Config+"PrototypeMusic.asset");
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset");
            if(music==null||font==null)throw new FileNotFoundException("Prototype music and Chinese font are required.");
            var camera=GetOrCreate<CameraProfile>("BC1FirstPersonCamera.asset");
            camera.stageId="BC1_FirstPerson";camera.firstPersonEyeHeight=1;camera.firstPersonFieldOfView=68;
            camera.firstPersonDownwardPitch=6;camera.firstPersonJumpEyeRise=.38f;EditorUtility.SetDirty(camera);
            var level=CreateLayout("BC1FirstPersonLevel.asset");
            var tutorial=CreateLayout("BC1FirstPersonTutorial.asset");
            // Save fresh scenes under distinct names; all original oblique scenes and shared assets stay intact.
            font.TryAddCharacters("第一人称前进后退相邻原地挥槌两拍预告安全观察转向对齐墙后传来木敲琴柜排练间沿落脚点自动躲避",out string missing);
            EditorUtility.SetDirty(font);AssetDatabase.SaveAssets();
            MakeGame(Tutorial,"BC1FirstPersonTutorial.asset",true,"Level01FP","教学：先听见，再看见");
            MakeGame(Level,"BC1FirstPersonLevel.asset",false,"","关卡1：琴柜排练间 · 第一人称");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var flow=new GameObject("OpeningFP_StoryFlow_Runtime").AddComponent<OpeningFlowController>();
            flow.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset");
            flow.storyJson=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MidnightMusicRoom/Story/opening-story.json");
            flow.musicTrack=AssetDatabase.LoadAssetAtPath<MusicTrack>(Config+"PrototypeMusic.asset");
            flow.bpm=flow.musicTrack.bpm;flow.tutorialScene="TutorialFP";flow.showStoryboardNotes=false;
            if(!EditorSceneManager.SaveScene(scene,Opening))throw new IOException("Could not save FP opening.");
            var scenes=new List<EditorBuildSettingsScene>{new EditorBuildSettingsScene(Opening,true),new EditorBuildSettingsScene(Tutorial,true),new EditorBuildSettingsScene(Level,true)};
            foreach(string path in new[]{FlowSceneSetup.OpeningPath,FlowSceneSetup.TutorialPath,FlowSceneSetup.Level01Path,SceneSetup.ScenePath})
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)!=null)scenes.Add(new EditorBuildSettingsScene(path,true));
            EditorBuildSettings.scenes=scenes.ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Level,OpenSceneMode.Single);
            Debug.Log("BC1-FP ready: OpeningFP → TutorialFP → Level01FP. Original oblique scenes preserved.");
        }

        static LevelLayout CreateLayout(string name)
        {
            var value=GetOrCreate<LevelLayout>(name);value.usePrototypeDecor=false;
            value.floorRegions=new[]{new RectInt(0,0,7,5),new RectInt(2,5,3,1),new RectInt(0,6,9,6),new RectInt(9,9,2,3),new RectInt(11,7,6,6)};
            var blocked=new List<Vector2Int>();
            foreach(var rect in new[]{new RectInt(0,0,1,4),new RectInt(1,2,1,2),new RectInt(0,11,5,1),new RectInt(5,6,4,2),new RectInt(16,7,1,1)})
                for(int x=rect.xMin;x<rect.xMax;x++)for(int z=rect.yMin;z<rect.yMax;z++)blocked.Add(new Vector2Int(x,z));
            value.blockedCells=blocked.ToArray();value.start=new Vector2Int(3,1);value.exit=new Vector2Int(15,12);
            value.approachSpawn=new Vector2Int(6,10);value.sweeperSpawn=new Vector2Int(14,10);
            value.CreateDefinition();EditorUtility.SetDirty(value);return value;
        }
        static T GetOrCreate<T>(string filename) where T:ScriptableObject
        {
            string path=Config+filename;var value=AssetDatabase.LoadAssetAtPath<T>(path);
            if(value==null){value=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(value,path);}return value;
        }
        static void MakeGame(string path,string layoutName,bool tutorial,string next,string title)
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var game=new GameObject(tutorial?"TutorialFP_Runtime":"Level01FP_Runtime").AddComponent<RhythmGameController>();
            game.levelLayout=AssetDatabase.LoadAssetAtPath<LevelLayout>(Config+layoutName);
            game.cameraProfile=AssetDatabase.LoadAssetAtPath<CameraProfile>(Config+"BC1FirstPersonCamera.asset");
            game.musicTrack=AssetDatabase.LoadAssetAtPath<MusicTrack>(Config+"PrototypeMusic.asset");
            game.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset");
            game.firstPersonMode=true;game.isTutorial=tutorial;game.autoStartOnLoad=true;game.nextScene=next;game.stageTitle=title;
            EditorUtility.SetDirty(game);if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("Could not save "+path);
        }
    }
}
#endif
