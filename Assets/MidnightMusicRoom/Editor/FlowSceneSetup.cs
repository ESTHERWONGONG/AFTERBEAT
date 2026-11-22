#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>
    /// Creates the requested actual scene flow using the existing replaceable foundation assets.
    /// Each scene saves one runtime root only; no generated meshes/materials or persistent singletons.
    /// </summary>
    public static class FlowSceneSetup
    {
        public const string OpeningPath = "Assets/Scenes/Opening.unity";
        public const string TutorialPath = "Assets/Scenes/Tutorial.unity";
        public const string Level01Path = "Assets/Scenes/Level01.unity";
        const string ConfigPath = "Assets/MidnightMusicRoom/Config/";
        const string FontPath = "Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset";
        const string StoryPath = "Assets/MidnightMusicRoom/Story/opening-story.json";
        const string TutorialTitle = "教学：节拍练习室";
        const string LevelTitle = "关卡1：午夜第一课";

        [MenuItem("Midnight Music Room/Build Story Flow Scenes")]
        public static void CreateFlowScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before creating the story flow scenes.");

            // Validate references before touching any scene so a missing incoming file is actionable.
            var music = Required<MusicTrack>(ConfigPath + "PrototypeMusic.asset");
            var camera = Required<CameraProfile>(ConfigPath + "PrototypeCamera.asset");
            var level = Required<LevelLayout>(ConfigPath + "PrototypeLevel.asset");
            var font = Required<TMP_FontAsset>(FontPath);
            var story = Required<TextAsset>(StoryPath);
            if (string.IsNullOrWhiteSpace(story.text))
                throw new InvalidOperationException("The opening story JSON is empty: " + StoryPath);
            if (!music.Validate(out string musicError))
                throw new InvalidOperationException("PrototypeMusic is invalid: " + musicError);
            level.CreateDefinition();
            EnsureFolder("Assets/Scenes");
            BakeFlowGlyphs(font, story.text + TutorialTitle + LevelTitle);

            Scene opening = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var openingRoot = new GameObject("Opening_StoryFlow_Runtime");
            var openingController = openingRoot.AddComponent<OpeningFlowController>();
            openingController.font = font;
            openingController.storyJson = story;
            openingController.tutorialScene = "Tutorial";
            openingController.bpm = music.bpm;
            openingController.musicTrack = music;
            EditorUtility.SetDirty(openingController);
            Save(opening, OpeningPath);

            CreateGameplayScene(TutorialPath, "Tutorial_RhythmGame_Runtime", true, "Level01", TutorialTitle,
                music, camera, level, font);
            CreateGameplayScene(Level01Path, "Level01_RhythmGame_Runtime", false, "", LevelTitle,
                music, camera, level, font);

            var scenes = new List<EditorBuildSettingsScene> {
                new EditorBuildSettingsScene(OpeningPath, true),
                new EditorBuildSettingsScene(TutorialPath, true),
                new EditorBuildSettingsScene(Level01Path, true)
            };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneSetup.ScenePath) != null)
                scenes.Add(new EditorBuildSettingsScene(SceneSetup.ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();

            Scene active = EditorSceneManager.OpenScene(OpeningPath, OpenSceneMode.Single);
            SceneManager.SetActiveScene(active);
            GameObject[] roots = active.GetRootGameObjects();
            Selection.activeGameObject = roots.Length > 0 ? roots[0] : null;
            Debug.Log("Story flow saved: Opening (intro → title) → Tutorial → Level01. " +
                "Opening is active. Both gameplay scenes temporarily reuse PrototypeLevel; edit the assigned LevelLayout when replacing maps.");
        }

        static void CreateGameplayScene(string path, string name, bool tutorial, string next, string title,
            MusicTrack music, CameraProfile camera, LevelLayout level, TMP_FontAsset font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(name);
            var controller = root.AddComponent<RhythmGameController>();
            controller.musicTrack = music;
            controller.cameraProfile = camera;
            controller.levelLayout = level;
            controller.font = font;
            controller.cellSize = 1.2f;
            controller.isTutorial = tutorial;
            controller.autoStartOnLoad = true;
            controller.nextScene = next;
            controller.stageTitle = title;
            EditorUtility.SetDirty(controller);
            Save(scene, path);
        }

        static T Required<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                throw new FileNotFoundException("Story flow setup requires this imported " + typeof(T).Name + ": " + path, path);
            return asset;
        }

        static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Could not save " + path);
        }

        static void BakeFlowGlyphs(TMP_FontAsset font, string characters)
        {
            if (!font.TryAddCharacters(characters, out string missing))
                Debug.LogWarning("Some optional story glyphs could not be baked into the flow font: " + missing);
            if (font.material != null && !AssetDatabase.Contains(font.material))
                AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (Texture2D atlas in font.atlasTextures)
            {
                if (atlas == null) continue;
                if (!AssetDatabase.Contains(atlas))
                {
                    atlas.hideFlags = HideFlags.None;
                    AssetDatabase.AddObjectToAsset(atlas, font);
                }
                EditorUtility.SetDirty(atlas);
            }
            EditorUtility.SetDirty(font);
        }

        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string parent = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = parent + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, parts[i]);
                parent = next;
            }
        }
    }
}
#endif
