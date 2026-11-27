using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MidnightMusicRoom.Editor
{
    /// <summary>Fits the wearable snare and records clearance above the floor for the native clips.</summary>
    public static class PuppetTroupeMotionFitting
    {
        const string Art = "Assets/MidnightMusicRoom/Art/PuppetTroupeV2";
        const string Prefabs = "Assets/MidnightMusicRoom/Resources/Enemies/PuppetTroupe";
        static readonly string[] Names = { "EN01_CymbalAttendant", "EN02_SnareDeacon", "EN03_FinaleConductor" };

        [Serializable] sealed class SupportVertex { public Vector3 position; public string[] boneNames; public float[] weights; }
        [Serializable] sealed class SupportData { public SupportVertex[] vertices; public int[] triangles; }

        [MenuItem("Midnight/Art/Refit Puppet Native Motions")]
        public static void UpdatePrefabs()
        {
            for (int i = 0; i < Names.Length; i++)
            {
                string path = Prefabs + "/" + Names[i] + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (i == 1)
                    {
                        string modelPath = AssetDatabase.FindAssets("EN02 t:Model", new[] { Art })
                            .Select(AssetDatabase.GUIDToAssetPath).Single(p => p.EndsWith(".fbx"));
                        var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath).GetComponentsInChildren<SkinnedMeshRenderer>()
                            .Single(r => r.name.EndsWith("_RigidInstrument"));
                        var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name.EndsWith("_RigidInstrument"));
                        skin.sharedMesh = source.sharedMesh;
                    }
                    Fit(root.GetComponent<PuppetTroupeMotionDriver>(), i);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        public static void Fit(PuppetTroupeMotionDriver motion, int design)
        {
            var transforms = motion.GetComponentsInChildren<Transform>(true);
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var scales = transforms.Select(t => t.localScale).ToArray();
            bool enabled = motion.enabled;
            try
            {
                motion.groundingCurves = null;
                if (design == 1) FitSnare(motion);
                CalibrateFloor(motion);
            }
            finally
            {
                motion.enabled = false;
                for (int i = 0; i < transforms.Length; i++)
                {
                    transforms[i].localPosition = positions[i];
                    transforms[i].localRotation = rotations[i];
                    transforms[i].localScale = scales[i];
                }
                motion.enabled = enabled;
            }
        }

        static void FitSnare(PuppetTroupeMotionDriver motion)
        {
            var skins = motion.GetComponentsInChildren<SkinnedMeshRenderer>();
            var body = skins.Single(r => r.name.EndsWith("_Body"));
            var skin = skins.Single(r => r.name.EndsWith("_RigidInstrument"));
            var source = skin.sharedMesh;
            var data = JsonUtility.FromJson<SupportData>(File.ReadAllText(Art + "/NativeSnareSupports.json"));
            motion.modelAnimator.Rebind();
            var hips = motion.modelAnimator.GetBoneTransform(HumanBodyBones.Hips);
            Quaternion restRotation = hips.rotation;
            motion.ResetMotion();
            Quaternion idleRotation = hips.rotation;
            motion.modelAnimator.Rebind();
            Vector3 offset = new Vector3(-.16f, -.38f, .02f) +
                restRotation * Quaternion.Inverse(idleRotation) * new Vector3(-.56f, -.2f, -.45f);
            int hipIndex = Array.FindIndex(body.bones, b => b.name == "Hips");
            var core = new SortedSet<int>();
            int leatherSlot = -1;
            for (int sub = 0; sub < source.subMeshCount; sub++)
                if (skin.sharedMaterials[sub].name.Contains("Leather")) leatherSlot = sub;
                else foreach (int vi in source.GetTriangles(sub)) core.Add(vi);
            if (leatherSlot < 0) throw new InvalidOperationException("Snare requires its leather support material.");
            Vector3 center = Vector3.zero;
            foreach (int vi in core) center += skin.transform.TransformPoint(source.vertices[vi]);
            center /= core.Count;
            var vertices = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var remap = new Dictionary<int, int>();
            Matrix4x4 toRestMesh = body.sharedMesh.bindposes[hipIndex].inverse * hips.worldToLocalMatrix;
            foreach (int vi in core)
            {
                remap[vi] = vertices.Count;
                Vector3 world = skin.transform.TransformPoint(source.vertices[vi]);
                vertices.Add(toRestMesh.MultiplyPoint3x4(center + (world - center) * .9f + offset));
                weights.Add(new BoneWeight { boneIndex0 = hipIndex, weight0 = 1 });
            }
            int supportStart = vertices.Count;
            foreach (var vertex in data.vertices)
            {
                vertices.Add(vertex.position);
                var indices = vertex.boneNames.Select(n => Array.FindIndex(body.bones, b => b.name == n)).ToArray();
                if (indices.Any(i => i < 0)) throw new InvalidOperationException("A native support bone was not found.");
                var w = new BoneWeight();
                if (indices.Length > 0) { w.boneIndex0 = indices[0]; w.weight0 = vertex.weights[0]; }
                if (indices.Length > 1) { w.boneIndex1 = indices[1]; w.weight1 = vertex.weights[1]; }
                if (indices.Length > 2) { w.boneIndex2 = indices[2]; w.weight2 = vertex.weights[2]; }
                if (indices.Length > 3) { w.boneIndex3 = indices[3]; w.weight3 = vertex.weights[3]; }
                weights.Add(w);
            }
            var mesh = new Mesh { name = "EN02_RodinSafeSideSnare", vertices = vertices.ToArray(),
                boneWeights = weights.ToArray(), bindposes = body.sharedMesh.bindposes, subMeshCount = source.subMeshCount };
            mesh.uv = new Vector2[vertices.Count];
            for (int sub = 0; sub < source.subMeshCount; sub++)
                mesh.SetTriangles(sub == leatherSlot ? data.triangles.Select(v => v + supportStart).ToArray() :
                    source.GetTriangles(sub).Select(v => remap[v]).ToArray(), sub);
            mesh.RecalculateBounds(); mesh.RecalculateNormals();
            string folder = Art + "/FittedMeshes";
            Directory.CreateDirectory(folder);
            string path = folder + "/EN02_RodinSafeSideSnare.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.CopySerialized(mesh, saved); UnityEngine.Object.DestroyImmediate(mesh); mesh = saved; }
            skin.bones = body.bones; skin.rootBone = body.rootBone; skin.sharedMesh = mesh;
        }

        static void CalibrateFloor(PuppetTroupeMotionDriver motion)
        {
            motion.ResetMotion();
            var clips = new[] { motion.idleClip, motion.walkingClip, motion.attackClip, motion.hitClip, motion.deathClip };
            var curves = new AnimationCurve[clips.Length];
            var baked = new Mesh();
            try
            {
                var skins = motion.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int slot = 0; slot < clips.Length; slot++)
                {
                    var keys = new List<Keyframe>();
                    int frames = Mathf.CeilToInt(clips[slot].length * 30);
                    for (int frame = 0; frame <= frames; frame++)
                    {
                        float time = Mathf.Min(clips[slot].length - .001f, frame / 30f);
                        motion.SamplePreset(slot, time);
                        float min = float.PositiveInfinity;
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(baked, false);
                            // BakeMesh already includes the imported FBX unit scale.
                            foreach (var vertex in baked.vertices)
                                min = Mathf.Min(min, (skin.transform.position + skin.transform.rotation * vertex).y - motion.transform.position.y);
                        }
                        keys.Add(new Keyframe(time, Mathf.Max(0, .004f - min)));
                    }
                    curves[slot] = new AnimationCurve(keys.ToArray());
                }
                motion.groundingCurves = curves;
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }
    }
}
