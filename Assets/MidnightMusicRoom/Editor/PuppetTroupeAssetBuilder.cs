using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom.Editor
{
    /// <summary>Rebuilds the three approved complete models, including their attached instruments.</summary>
    public static class PuppetTroupeAssetBuilder
    {
        const string Art = "Assets/MidnightMusicRoom/Art/PuppetTroupeV2";
        const string Prefabs = "Assets/MidnightMusicRoom/Resources/Enemies/PuppetTroupe";
        static readonly string[] Names = { "EN01_CymbalAttendant", "EN02_SnareDeacon", "EN03_FinaleConductor" };
        static readonly string[] Roles = { "普通怪 · 铜钹侍偶", "精英 · 军鼓执事", "Boss · 终幕团长" };

        [MenuItem("Midnight/Art/Rebuild Approved Puppet Troupe")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Build puppet assets outside Play Mode.");
            Directory.CreateDirectory(Prefabs);
            var paths = AssetDatabase.FindAssets("t:Model", new[] { Art }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToArray();
            if (paths.Length != 3) throw new InvalidOperationException("Expected the three approved full FBX files.");
            foreach (var path in paths) ConfigureImporter(path);
            var sharedClips = AssetDatabase.LoadAllAssetsAtPath(paths[0]).OfType<AnimationClip>().ToArray();
            for (int i = 0; i < paths.Length; i++) BuildPrefab(paths[i], i, sharedClips);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Approved puppet troupe rebuilt: three avatars, attached instruments and five Rodin preset states each.");
        }

        static void ConfigureImporter(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = true;
            importer.importCameras = importer.importLights = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.loopTime = clip.name.Contains("Idle") || clip.name.Contains("Walk");
                clip.loopPose = clip.loopTime;
                clip.lockRootPositionXZ = clip.lockRootRotation = clip.lockRootHeightY = true;
                clip.keepOriginalPositionXZ = clip.keepOriginalPositionY = clip.keepOriginalOrientation = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        static AnimationClip Clip(AnimationClip[] clips, string suffix)
        {
            return clips.First(c => !c.name.StartsWith("__preview__") && c.name.EndsWith(suffix, StringComparison.Ordinal));
        }

        static void BuildPrefab(string path, int index, AnimationClip[] sharedClips)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var wrapper = new GameObject(Names[index]);
            try
            {
                // Keep the imported model's native axis correction and nested unit conversions.
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.transform.SetParent(wrapper.transform, false);
                var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Single();
                if (!animator.avatar.isHuman || !animator.avatar.isValid) throw new InvalidOperationException(path + " has an invalid avatar.");
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                string materialFolder = Path.GetDirectoryName(path).Replace('\\', '/') + "/Materials";
                Directory.CreateDirectory(materialFolder);
                var normalPath = Path.ChangeExtension(path, ".fbm") + "/texture_normal.png";
                var normalImporter = (TextureImporter)AssetImporter.GetAtPath(normalPath);
                normalImporter.textureType = TextureImporterType.NormalMap;
                normalImporter.SaveAndReimport();
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int m = 0; m < materials.Length; m++)
                    {
                        var imported = materials[m];
                        var material = new Material(imported) { name = Names[index] + "_" + imported.name };
                        material.shader = Shader.Find("Universal Render Pipeline/Lit");
                        bool body = renderer.name.EndsWith("_Body", StringComparison.Ordinal);
                        bool brass = imported.name.Contains("Brass");
                        material.SetFloat("_Smoothness", body ? .26f : brass ? .32f : .20f);
                        material.SetFloat("_Metallic", brass ? .55f : 0);
                        if (body)
                        {
                            material.SetTexture("_BumpMap", normal);
                            material.SetFloat("_BumpScale", .45f);
                            material.EnableKeyword("_NORMALMAP");
                        }
                        string assetPath = materialFolder + "/" + material.name + ".mat";
                        var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        if (existing == null) AssetDatabase.CreateAsset(material, assetPath);
                        else { EditorUtility.CopySerialized(material, existing); UnityEngine.Object.DestroyImmediate(material); material = existing; }
                        materials[m] = material;
                    }
                    renderer.sharedMaterials = materials;
                    renderer.updateWhenOffscreen = true;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                }
                var motion = wrapper.AddComponent<PuppetTroupeMotionDriver>();
                motion.role = Roles[index]; motion.modelAnimator = animator;
                motion.modelHeight = new[] { 1.65f, 2f, 3.2f }[index];
                motion.bodyRadius = new[] { .26f, .30f, .40f }[index];
                motion.idleClip = Clip(sharedClips, "_Idle");
                motion.walkingClip = Clip(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray(), "_Walk_InPlace");
                motion.attackClip = Clip(sharedClips, "_Attack_Boxing");
                motion.hitClip = Clip(sharedClips, "_Hit");
                motion.deathClip = Clip(sharedClips, "_Death");
                PuppetTroupeMotionFitting.Fit(motion, index);
                PrefabUtility.SaveAsPrefabAsset(wrapper, Prefabs + "/" + Names[index] + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(wrapper); }
        }
    }
}
