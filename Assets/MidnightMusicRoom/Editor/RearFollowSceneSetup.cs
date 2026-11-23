#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace MidnightMusicRoom.EditorTools
{
    public static class RearFollowSceneSetup
    {
        public const string Opening="Assets/Scenes/OpeningRear.unity",Tutorial="Assets/Scenes/TutorialRear.unity",Level="Assets/Scenes/Level01Rear.unity";
        const string Config="Assets/MidnightMusicRoom/Config/";
        [MenuItem("Midnight Music Room/Create Rear Follow RPG Comparison")]
        public static void Create()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            var camera=AssetDatabase.LoadAssetAtPath<CameraProfile>(Config+"BC1RearCamera.asset");
            if(camera==null){camera=ScriptableObject.CreateInstance<CameraProfile>();AssetDatabase.CreateAsset(camera,Config+"BC1RearCamera.asset");}
            camera.stageId="BC1_RearFollow";
            camera.rearDistance=3.2f;camera.rearHeight=1.85f;camera.rearLookAhead=.5f;camera.rearLookHeight=.65f;camera.rearFieldOfView=60;
            camera.rearPositionSmoothTime=.12f;camera.rearLateralSmoothTime=.10f;camera.rearMotionPredictionTime=.07f;
            camera.rearTurnDuration=.66f;camera.rearCollisionRecoveryTime=.36f;
            EditorUtility.SetDirty(camera);
            MakeLayout("BC1RearLevel.asset");MakeLayout("BC1RearTutorial.asset");
            AssetDatabase.SaveAssets();
            MakeGame(Tutorial,"BC1RearTutorial.asset",true,"Level01Rear","教学：背后跟随 · 四向踩拍");
            MakeGame(Level,"BC1RearLevel.asset",false,"","关卡1：琴柜排练间 · 背后跟随");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var flow=new GameObject("OpeningRear_Runtime").AddComponent<OpeningFlowController>();
            flow.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset");
            flow.storyJson=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MidnightMusicRoom/Story/opening-story.json");
            flow.musicTrack=AssetDatabase.LoadAssetAtPath<MusicTrack>(Config+"PrototypeMusic.asset");flow.bpm=flow.musicTrack.bpm;
            flow.tutorialScene="TutorialRear";flow.showStoryboardNotes=false;
            if(!EditorSceneManager.SaveScene(scene,Opening))throw new IOException("Could not save rear opening.");
            var scenes=new List<EditorBuildSettingsScene>{new EditorBuildSettingsScene(Opening,true),new EditorBuildSettingsScene(Tutorial,true),new EditorBuildSettingsScene(Level,true)};
            foreach(string path in new[]{FirstPersonSceneSetup.Opening,FirstPersonSceneSetup.Tutorial,FirstPersonSceneSetup.Level,FlowSceneSetup.OpeningPath,FlowSceneSetup.TutorialPath,FlowSceneSetup.Level01Path,SceneSetup.ScenePath})
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)!=null)scenes.Add(new EditorBuildSettingsScene(path,true));
            EditorBuildSettings.scenes=scenes.ToArray();AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Level,OpenSceneMode.Single);
            Debug.Log("Rear-follow scenes ready. Four-direction input restored; original and FP comparisons retained.");
        }
        static void MakeLayout(string filename)
        {
            string path=Config+filename;
            var layout=AssetDatabase.LoadAssetAtPath<LevelLayout>(path);
            if(layout==null){layout=ScriptableObject.CreateInstance<LevelLayout>();AssetDatabase.CreateAsset(layout,path);}
            layout.usePrototypeDecor=false;
            // Extend only the rear version's entrance to make room for a camera behind the girl.
            layout.floorRegions=new[]{new RectInt(0,-2,7,7),new RectInt(2,5,3,1),new RectInt(0,6,9,6),new RectInt(9,9,2,3),new RectInt(11,7,6,6)};
            var blocked=new List<Vector2Int>();
            foreach(var rect in new[]{new RectInt(0,0,1,4),new RectInt(1,2,1,2),new RectInt(0,11,5,1),new RectInt(5,6,4,2),new RectInt(16,7,1,1)})
                for(int x=rect.xMin;x<rect.xMax;x++)for(int z=rect.yMin;z<rect.yMax;z++)blocked.Add(new Vector2Int(x,z));
            layout.blockedCells=blocked.ToArray();layout.start=new Vector2Int(3,1);layout.exit=new Vector2Int(15,12);
            layout.approachSpawn=new Vector2Int(6,10);layout.sweeperSpawn=new Vector2Int(14,10);
            var barriers=new List<GridBarrier>();
            for(int z=6;z<=9;z++)barriers.Add(new GridBarrier(new Vector2Int(4,z),new Vector2Int(5,z)));
            layout.barriers=barriers.ToArray();layout.CreateDefinition();EditorUtility.SetDirty(layout);
        }
        static void MakeGame(string path,string layoutName,bool tutorial,string next,string title)
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var game=new GameObject(tutorial?"TutorialRear_Runtime":"Level01Rear_Runtime").AddComponent<RhythmGameController>();
            game.levelLayout=AssetDatabase.LoadAssetAtPath<LevelLayout>(Config+layoutName);
            game.cameraProfile=AssetDatabase.LoadAssetAtPath<CameraProfile>(Config+"BC1RearCamera.asset");
            game.musicTrack=AssetDatabase.LoadAssetAtPath<MusicTrack>(Config+"PrototypeMusic.asset");
            game.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset");
            game.firstPersonMode=false;game.rearFollowMode=true;game.isTutorial=tutorial;game.autoStartOnLoad=true;game.nextScene=next;game.stageTitle=title;
            EditorUtility.SetDirty(game);if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("Could not save "+path);
        }
        [MenuItem("Midnight Music Room/Build Rear Follow macOS")]
        public static void BuildMac()
        {
            AssetDatabase.SaveAssets();
            string previous=PlayerSettings.productName;
            try
            {
                PlayerSettings.productName="Midnight Music Room - Rear Camera";
                var scenes=new List<string>();foreach(var scene in EditorBuildSettings.scenes)if(scene.enabled)scenes.Add(scene.path);
                string path=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"MidnightMusicRoom-Rear.app");
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes.ToArray(),target=BuildTarget.StandaloneOSX,locationPathName=path,options=BuildOptions.None});
                if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Rear build failed.");
                Debug.Log("Rear-follow build succeeded; errors="+report.summary.totalErrors+"; warnings="+report.summary.totalWarnings);
            }
            finally{PlayerSettings.productName=previous;AssetDatabase.SaveAssets();}
        }
    }
}
#endif

