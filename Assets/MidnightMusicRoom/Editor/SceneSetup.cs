#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MidnightMusicRoom.EditorTools
{
    /// <summary>
    /// Repeatable editor entry point. All scene/asset changes go through Unity's APIs.
    /// The saved scene contains only the configured runtime root; its replaceable world
    /// hierarchy is generated on Play so no transient mesh/material references are saved.
    /// </summary>
    public static class SceneSetup
    {
        public const string ScenePath = "Assets/Scenes/MidnightMusicRoom.unity";
        private const string ConfigDirectory = "Assets/MidnightMusicRoom/Config";
        private const string FontSourcePath = "Assets/MidnightMusicRoom/Fonts/NotoSansSC.ttf";
        private const string FontAssetPath = "Assets/MidnightMusicRoom/Fonts/NotoSansSC SDF.asset";
        private const string ShaderDirectory = "Assets/MidnightMusicRoom/Resources/PrototypeShaders";

        [MenuItem("Midnight Music Room/Rebuild Prototype Scene")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before rebuilding the prototype scene.");

            EnsureFolder("Assets/Scenes");
            EnsureFolder(ConfigDirectory);
            EnsureFolder(ShaderDirectory);
            PrepareTextResources();

            var music = GetOrCreate<MusicTrack>(ConfigDirectory + "/PrototypeMusic.asset");
            var camera = GetOrCreate<CameraProfile>(ConfigDirectory + "/PrototypeCamera.asset");
            var level = GetOrCreate<LevelLayout>(ConfigDirectory + "/PrototypeLevel.asset");
            var font = PrepareFont();
            PreserveRuntimeShaders();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("MidnightMusicRoom_Runtime");
            var controller = root.AddComponent<RhythmGameController>();
            controller.musicTrack = music;
            controller.cameraProfile = camera;
            controller.levelLayout = level;
            controller.font = font;
            controller.cellSize = 1.2f;
            EditorUtility.SetDirty(controller);

            PlayerSettings.companyName = "Midnight Classroom";
            PlayerSettings.productName = "Midnight Music Room";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save " + ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(7.2f, 0, 4.8f), Quaternion.Euler(42, 0, 0), 12f);
            Debug.Log("Midnight Music Room scene saved. Press Play to generate the classroom, actors, camera and HUD.");
        }

        /// <summary>Noninteractive TMP import; safe to run independently before CreateScene.</summary>
        [MenuItem("Midnight Music Room/Prepare Text Resources")]
        public static void PrepareTextResources()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null)
                return;
            // The installed TMP importer still resolves a physical Packages/com.unity.ugui
            // path on some editor versions. Cache-based UPM installs have no such folder.
            // Prefer its canonical importer, then use the same noninteractive package API
            // with PackageInfo's real path when that legacy resolver cannot find the archive.
            var resolver = typeof(TMP_PackageResourceImporter).GetMethod("GetPackageFullPath",
                BindingFlags.Static | BindingFlags.NonPublic);
            string legacyPath = resolver?.Invoke(null, null) as string;
            const string archiveRelative = "Package Resources/TMP Essential Resources.unitypackage";
            if (!string.IsNullOrEmpty(legacyPath) && File.Exists(Path.Combine(legacyPath, archiveRelative)))
                TMP_PackageResourceImporter.ImportResources(true, false, false);
            else
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Text).Assembly);
                string archive = package == null ? null : Path.Combine(package.resolvedPath, archiveRelative);
                if (string.IsNullOrEmpty(archive) || !File.Exists(archive))
                    throw new FileNotFoundException("Cannot locate TMP Essentials in the installed uGUI package.");
                UnityEditor.AssetPackage.Package.Import(archive, false);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") == null)
                throw new InvalidOperationException("TMP Essentials are still importing. Wait for import to finish, then run CreateScene again.");
        }

        [MenuItem("Midnight Music Room/Build macOS Prototype")]
        public static void BuildMac()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            AssetDatabase.SaveAssets();
            var projectDirectory = Directory.GetParent(Application.dataPath);
            if (projectDirectory == null || projectDirectory.Parent == null)
                throw new IOException("Cannot resolve the project's output folder.");
            string output = Path.Combine(projectDirectory.Parent.FullName, "MidnightMusicRoom.app");
            var options = new BuildPlayerOptions
            {
                scenes = System.Array.FindAll(EditorBuildSettings.scenes,s=>s.enabled).Length>0
                    ? System.Array.ConvertAll(System.Array.FindAll(EditorBuildSettings.scenes,s=>s.enabled),s=>s.path)
                    : new[] { ScenePath },
                target = BuildTarget.StandaloneOSX,
                locationPathName = output,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("macOS build failed: " + report.summary.result);
            Debug.Log("Built macOS prototype: " + output);
        }

        private static TMP_FontAsset PrepareFont()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(FontSourcePath);
            if (source == null)
            {
                AssetDatabase.ImportAsset(FontSourcePath, ImportAssetOptions.ForceSynchronousImport);
                source = AssetDatabase.LoadAssetAtPath<Font>(FontSourcePath);
            }
            if (source == null)
                throw new FileNotFoundException("Expected the bundled OFL-licensed Noto Sans SC source font.", FontSourcePath);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                font = TMP_FontAsset.CreateFontAsset(source, 64, 8, GlyphRenderMode.SDFAA,
                    2048, 2048, AtlasPopulationMode.Dynamic, true);
                if (font == null)
                    throw new InvalidOperationException("Noto Sans SC could not be loaded by the font engine.");
                font.name = "NotoSansSC Prototype SDF";
                // Keep baked prototype characters in the player while allowing future text to populate.
                AssetDatabase.CreateAsset(font, FontAssetPath);
            }

            string glyphs = BuildPrototypeGlyphSet();
            if (!font.TryAddCharacters(glyphs, out string missing))
                Debug.LogWarning("Some optional font characters could not be added: " + missing);
            if (font.material != null && !AssetDatabase.Contains(font.material))
            {
                font.material.name = "NotoSansSC Prototype SDF Material";
                AssetDatabase.AddObjectToAsset(font.material, font);
            }
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                var atlas = font.atlasTextures[i];
                if (atlas != null && !AssetDatabase.Contains(atlas))
                {
                    atlas.name = "NotoSansSC Prototype Atlas " + i;
                    atlas.hideFlags = HideFlags.None;
                    AssetDatabase.AddObjectToAsset(atlas, font);
                }
                if (atlas != null) EditorUtility.SetDirty(atlas);
            }
            TMP_Settings.defaultFontAsset = font;
            EditorUtility.SetDirty(TMP_Settings.instance);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }

        private static string BuildPrototypeGlyphSet()
        {
            var unique = new SortedSet<char>();
            for (int i = 32; i <= 126; i++) unique.Add((char)i);
            const string extra = "午夜音乐室跟着节拍穿过教找到出口开始准备出发预备暂停稍作休息继续重再走一次布偶击败低扫蓄力攻击恢复挥槌跳步前后左右方向键原地大躲避普通移动不能被命中成功失败错偏早晚有效输入每一听点行动调试网格判定秒按下松开脚落当前目标墙体障碍占位，。：；！？（）【】·±—…↑↓←→";
            foreach (char c in extra) unique.Add(c);
            string sourceDirectory = "Assets/MidnightMusicRoom";
            if (Directory.Exists(sourceDirectory))
            {
                foreach (string path in Directory.GetFiles(sourceDirectory, "*.cs", SearchOption.AllDirectories))
                {
                    foreach (char c in File.ReadAllText(path))
                    {
                        // Bake all CJK text used by gameplay and UI; code's ASCII is already covered.
                        if ((c >= '\u3000' && c <= '\u9fff') || (c >= '\uff00' && c <= '\uffef')) unique.Add(c);
                    }
                }
            }
            var result = new StringBuilder(unique.Count);
            foreach (char c in unique) result.Append(c);
            return result.ToString();
        }

        private static void PreserveRuntimeShaders()
        {
            PreserveMaterial("Lit", "Universal Render Pipeline/Lit", false);
            PreserveMaterial("LitEmission", "Universal Render Pipeline/Lit", true);
            PreserveMaterial("Unlit", "Universal Render Pipeline/Unlit", false);
            string fadePath=ShaderDirectory+"/LitCameraFade.mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(fadePath)==null)
            {
                var fade=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fade.SetFloat("_Surface",1);fade.SetFloat("_ZWrite",0);
                fade.SetFloat("_SrcBlend",5);fade.SetFloat("_DstBlend",10);
                fade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");fade.renderQueue=3000;
                var tint=Palette.Wall;tint.a=.18f;fade.SetColor("_BaseColor",tint);
                AssetDatabase.CreateAsset(fade,fadePath);
            }
        }

        private static void PreserveMaterial(string name, string shaderName, bool emissive)
        {
            string path = ShaderDirectory + "/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Required URP shader is missing: " + shaderName);
            var material = new Material(shader) { name = "PrototypeShaderReference_" + name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Palette.Floor);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .16f);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Palette.Accent);
            }
            AssetDatabase.CreateAsset(material, path);
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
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
