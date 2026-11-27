using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MidnightMusicRoom
{
    /// <summary>
    /// A real native52 Cross Jumps Rotation clip drives the existing rabbit primitives.
    /// Free combat explicitly attaches/ticks this component; shared legacy factories are unchanged.
    /// No autonomous Update, gameplay displacement, procedural oscillation, or girl mesh is used.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DollCrossIdleMotionDriver : MonoBehaviour
    {
        const string TemplateResource = "Characters/Xiami04/Xiami04";
        const string ClipResource = "Animation/RodinFullBody/GuardIdle";
        const string WalkClipResource = "Animation/RodinFullBody/Walking";
        [Min(.02f)] public float blendInSeconds = .16f;
        [Min(.02f)] public float walkTransitionSeconds = .12f;
        [Min(0)] public float stationarySpeedLimit = .035f;
        [Min(1)] public int beatsPerCycle = 4;
        [Min(20)] public float fallbackBpm = 100;

        public bool IsReady => initialized && graph.IsValid();
        public bool OwnsPose { get; private set; }
        public int NativeBoneCount { get; private set; }
        public int MappedPartCount => followers.Count;
        public int Samples { get; private set; }
        public float ClipTime { get; private set; }
        public float PoseWeight { get; private set; }
        public string SourceClipName => clip != null ? clip.name : "Unavailable";
        public string WalkingClipName => walkingClip != null ? walkingClip.name : "Unavailable";
        public float WalkingSourceTime { get; private set; }
        public float WalkingBlend { get; private set; }
        public int WalkingSamples { get; private set; }
        public string State { get; private set; } = "Rest";
        public float MaxBoneDeltaDegrees { get; private set; }
        public float HipVerticalScale { get; private set; } = 1;
        public float RestFloorLocalY { get; private set; }
        public float SoleMinLocalY { get; private set; }
        public float GroundBaselineOffset { get; private set; }
        public float WalkingGroundBaselineOffset { get; private set; }
        public float GroundLift { get; private set; }
        public double BeatPosition { get; private set; }
        public float NormalizedPhase { get; private set; }
        public Transform RightAttackPivot { get; private set; }

        sealed class Follower
        {
            public Transform part, bone;
            public Vector3 restLocalPosition, restLocalScale;
            public Quaternion restLocalRotation, bindBoneRotation;
            public Matrix4x4 inverseBindBone, partBindInHost;
        }

        struct RestTransform
        {
            public Transform target;
            public Vector3 position, scale;
            public Quaternion rotation;
        }

        sealed class FootSurface
        {
            public Transform target;
            public Vector3[] vertices;
        }

        readonly List<Follower> followers = new List<Follower>();
        readonly List<RestTransform> rigBind = new List<RestTransform>();
        readonly List<RestTransform> attackPivots = new List<RestTransform>();
        readonly List<FootSurface> feet = new List<FootSurface>();
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>(StringComparer.Ordinal);
        Transform physicsRoot, rigRoot;
        AnimationClip clip, walkingClip;
        Animator animator;
        PlayableGraph graph;
        AnimationClipPlayable motion, walkingMotion;
        AnimationMixerPlayable motionMixer;
        Vector3 previousPhysicsPosition;
        bool initialized, hasPreviousPhysicsPosition;
        float nativeBindHipZ;
        double fallbackSeconds;

        public static DollCrossIdleMotionDriver Attach(GameObject visual, Transform actorPhysicsRoot)
        {
            if (visual == null) throw new ArgumentNullException(nameof(visual));
            var existing = visual.GetComponent<DollCrossIdleMotionDriver>();
            if (existing != null) return existing;
            var driver = visual.AddComponent<DollCrossIdleMotionDriver>();
            try { driver.Initialize(actorPhysicsRoot); return driver; }
            catch (Exception)
            {
                // No silent sine-motion replacement when the source clip/rig is missing.
                driver.enabled = false;
                UnityEngine.Object.Destroy(driver);
                throw;
            }
        }

        void Initialize(Transform actorPhysicsRoot)
        {
            physicsRoot = actorPhysicsRoot != null ? actorPhysicsRoot : transform.parent;
            var template = Resources.Load<GameObject>(TemplateResource);
            clip = Resources.Load<AnimationClip>(ClipResource);
            walkingClip = Resources.Load<AnimationClip>(WalkClipResource);
            if (template == null || clip == null || clip.length <= 0 || walkingClip == null || walkingClip.length <= 0)
                throw new InvalidOperationException("Rabbit motion requires the approved native52 template and real GuardIdle/Walking clips.");

            var sourceBones = new HashSet<Transform>();
            foreach (var skin in template.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in skin.bones) if (bone != null) sourceBones.Add(bone);
            if (sourceBones.Count != 52)
                throw new InvalidOperationException("Rabbit Cross idle expects the approved 52-bone skeleton.");

            rigRoot = new GameObject("DollCrossNative52").transform;
            rigRoot.SetParent(transform, false);
            var clones = new Dictionary<Transform, Transform>();
            // Create Transform-only copies. Instantiating the girl prefab would run her driver.
            foreach (Transform child in template.transform) CloneTransformTree(child, rigRoot, clones);
            foreach (var source in sourceBones)
            {
                if (!clones.TryGetValue(source, out var clone)) throw new InvalidOperationException("Missing skeleton path: " + source.name);
                bones.Add(source.name, clone);
            }
            NativeBoneCount = bones.Count;
            FitRabbitBindPositions();
            foreach (var node in rigRoot.GetComponentsInChildren<Transform>(true)) rigBind.Add(Capture(node));

            // Keep the original RightArm name as an empty attack-control pivot, so existing
            // telegraph/swing code still rotates the whole articulated arm when Cross is off.
            SplitArm("LeftArm", "Left");
            SplitArm("RightArm", "Right");
            RightAttackPivot = DirectChild("RightArm");
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.enabled || renderer.transform.IsChildOf(rigRoot)) continue;
                var bone = BoneForPart(renderer.name);
                if (bone == null) continue;
                var p = renderer.transform;
                var bind = transform.worldToLocalMatrix * bone.localToWorldMatrix;
                followers.Add(new Follower
                {
                    part = p, bone = bone, restLocalPosition = p.localPosition,
                    restLocalRotation = p.localRotation, restLocalScale = p.localScale,
                    inverseBindBone = bind.inverse, bindBoneRotation = bind.rotation,
                    partBindInHost = transform.worldToLocalMatrix * p.localToWorldMatrix
                });
                if (p.name == "LeftFoot" || p.name == "RightFoot")
                {
                    var filter = p.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null)
                        feet.Add(new FootSurface { target = p, vertices = filter.sharedMesh.vertices });
                }
            }
            if (followers.Count < 10) throw new InvalidOperationException("Rabbit Cross idle did not bind the expected visual parts.");
            animator = rigRoot.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;
            initialized = true;
            previousPhysicsPosition = physicsRoot != null ? physicsRoot.position : transform.position;
            hasPreviousPhysicsPosition = true;
            CreateGraph();
            RestFloorLocalY = SoleMinLocalY = MeasureSoleMin();
            CalibrateGroundBaseline();
        }

        static void CloneTransformTree(Transform source, Transform parent, Dictionary<Transform, Transform> clones)
        {
            var copy = new GameObject(source.name).transform;
            copy.SetParent(parent, false);
            copy.localPosition = source.localPosition;
            copy.localRotation = source.localRotation;
            copy.localScale = source.localScale;
            clones.Add(source, copy);
            foreach (Transform child in source) CloneTransformTree(child, copy, clones);
        }

        void FitRabbitBindPositions()
        {
            // Native Hips.localZ is world up under the imported -90-degree Armature.
            // Keep that absolute source coordinate intact; align by moving the wrapper instead.
            var hips = bones["Hips"];
            nativeBindHipZ = hips.localPosition.z;
            float sourceLeg = Vector3.Distance(bones["LeftUpLeg"].position, bones["LeftLeg"].position) +
                Vector3.Distance(bones["LeftLeg"].position, bones["LeftFoot"].position);
            // Retarget only the source vertical displacement, never the absolute hip origin.
            float targetLeg = Vector3.Distance(new Vector3(-.14f, .34f, 0), new Vector3(-.14f, .20f, .045f)) +
                Vector3.Distance(new Vector3(-.14f, .20f, .045f), new Vector3(-.14f, .10f, .065f));
            HipVerticalScale = Mathf.Clamp(targetLeg / Mathf.Max(.001f, sourceLeg), .2f, 2);
            rigRoot.localPosition += new Vector3(0, .43f, 0) - transform.InverseTransformPoint(hips.position);
            SetBindPosition("Spine", new Vector3(0, .48f, 0));
            SetBindPosition("Spine1", new Vector3(0, .55f, 0));
            SetBindPosition("Spine2", new Vector3(0, .63f, .015f));
            SetBindPosition("Neck", new Vector3(0, .71f, .015f));
            SetBindPosition("Head", new Vector3(0, .85f, .015f));
            foreach (int side in new[] { -1, 1 })
            {
                string prefix = side < 0 ? "Left" : "Right";
                SetBindPosition(prefix + "Shoulder", new Vector3(side * .20f, .61f, .015f));
                SetBindPosition(prefix + "Arm", new Vector3(side * .29f, .62f, .015f));
                SetBindPosition(prefix + "ForeArm", new Vector3(side * .29f, .45f, .015f));
                SetBindPosition(prefix + "Hand", new Vector3(side * .29f, .28f, .015f));
                SetBindPosition(prefix + "UpLeg", new Vector3(side * .14f, .34f, 0));
                SetBindPosition(prefix + "Leg", new Vector3(side * .14f, .20f, .045f));
                SetBindPosition(prefix + "Foot", new Vector3(side * .14f, .10f, .065f));
                SetBindPosition(prefix + "ToeBase", new Vector3(side * .14f, .045f, .17f));
            }
        }

        void SetBindPosition(string name, Vector3 position)
        {
            bones[name].position = transform.TransformPoint(position);
        }

        void SplitArm(string name, string side)
        {
            var pivot = DirectChild(name);
            if (pivot == null) throw new InvalidOperationException("Missing rabbit attack pivot " + name);
            var renderer = pivot.GetComponent<MeshRenderer>();
            if (renderer == null) throw new InvalidOperationException("Expected primitive rabbit arm " + name);
            var material = renderer.sharedMaterial;
            float halfHeight = pivot.localScale.y;
            float diameter = Mathf.Max(pivot.localScale.x, pivot.localScale.z) * .84f;
            renderer.enabled = false;
            pivot.localScale = Vector3.one;
            attackPivots.Add(Capture(pivot));
            PrimitiveFactory.Create(side + "UpperArmMesh", PrimitiveType.Capsule, pivot,
                new Vector3(0, halfHeight * .5f, 0), new Vector3(diameter, halfHeight * .5f, diameter), material);
            PrimitiveFactory.Create(side + "ForeArmMesh", PrimitiveType.Capsule, pivot,
                new Vector3(0, -halfHeight * .5f, 0), new Vector3(diameter * .9f, halfHeight * .5f, diameter * .9f), material);
            PrimitiveFactory.Create(side + "FistMesh", PrimitiveType.Sphere, pivot,
                new Vector3(0, -halfHeight * .99f, 0), Vector3.one * diameter * 1.12f, material);
        }

        Transform DirectChild(string name)
        {
            foreach (Transform child in transform) if (child.name == name) return child;
            return null;
        }

        Transform BoneForPart(string name)
        {
            if (name.StartsWith("LeftUpperArm", StringComparison.Ordinal)) return bones["LeftArm"];
            if (name.StartsWith("RightUpperArm", StringComparison.Ordinal)) return bones["RightArm"];
            if (name.StartsWith("LeftForeArm", StringComparison.Ordinal)) return bones["LeftForeArm"];
            if (name.StartsWith("RightForeArm", StringComparison.Ordinal)) return bones["RightForeArm"];
            if (name.StartsWith("LeftFist", StringComparison.Ordinal)) return bones["LeftHand"];
            if (name.StartsWith("RightFist", StringComparison.Ordinal)) return bones["RightHand"];
            if (name == "LeftFoot") return bones["LeftFoot"];
            if (name == "RightFoot") return bones["RightFoot"];
            if (name == "Body") return bones["Spine1"];
            if (name == "NeckRibbon" || name == "RibbonTail") return bones["Spine2"];
            if (name == "Head" || name.EndsWith("Ear", StringComparison.Ordinal) || name.StartsWith("Stitch_", StringComparison.Ordinal)) return bones["Head"];
            return null;
        }

        void CreateGraph()
        {
            if (graph.IsValid() || !initialized) return;
            RestoreRigBind();
            animator.enabled = true;
            graph = PlayableGraph.Create("Rabbit_Hyper3D_CrossJumpsRotation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            motion = AnimationClipPlayable.Create(graph, clip);
            motion.SetSpeed(0);
            motion.SetApplyFootIK(false);
            motion.SetApplyPlayableIK(false);
            walkingMotion = AnimationClipPlayable.Create(graph, walkingClip);
            walkingMotion.SetSpeed(0);
            walkingMotion.SetApplyFootIK(false);
            walkingMotion.SetApplyPlayableIK(false);
            motionMixer = AnimationMixerPlayable.Create(graph, 2);
            graph.Connect(motion, 0, motionMixer, 0);
            graph.Connect(walkingMotion, 0, motionMixer, 1);
            motionMixer.SetInputWeight(0, 1);
            motionMixer.SetInputWeight(1, 0);
            var output = AnimationPlayableOutput.Create(graph, "Native52RabbitCrossIdle", animator);
            output.SetSourcePlayable(motionMixer);
            graph.Play();
        }

        /// <summary>
        /// Call once after enemy root feedback, before the legacy RightArm swing assignment.
        /// Return true means this driver owns the visual parts and the legacy arm must not write.
        /// Eligibility must exclude dead, telegraph, swing, hurt and knockback states.
        /// </summary>
        public bool TickIdle(bool eligible, float deltaTime, double beatPosition = double.NaN)
            => TickMotion(eligible, deltaTime, beatPosition, false, 0, 0);

        /// <summary>
        /// The encounter director owns root movement. It supplies a beat-derived one-step phase;
        /// alternating native Walking half cycles move opposite feet on successive bars.
        /// Cross keeps its shared musical phase even while Walking or gameplay interrupts it.
        /// </summary>
        public bool TickMotion(bool eligible, float deltaTime, double beatPosition,
            bool stepping, float stepPhase, int halfCycle)
        {
            if (!initialized || !isActiveAndEnabled) return false;
            float dt = Mathf.Clamp(deltaTime, 0, .05f);
            if (dt <= 0) return OwnsPose; // Manual graph: pause freezes the exact rendered pose.
            // Raw elapsed time is only a pre-clock fallback. Once music is running,
            // the very same DSP-derived beatPosition drives girl and every rabbit.
            fallbackSeconds += Mathf.Max(0, deltaTime);
            BeatPosition = CrossGuardMotionClock.ResolveBeats(beatPosition, fallbackSeconds, fallbackBpm);
            ClipTime = CrossGuardMotionClock.SourceTime(BeatPosition, clip.length, Mathf.Max(1, beatsPerCycle));
            NormalizedPhase = ClipTime / clip.length;
            var position = physicsRoot != null ? physicsRoot.position : transform.position;
            var movement = position - previousPhysicsPosition;
            movement.y = 0;
            bool stationary = !hasPreviousPhysicsPosition || movement.magnitude <= stationarySpeedLimit * dt + .0001f;
            previousPhysicsPosition = position; hasPreviousPhysicsPosition = true;
            // Keep the final movement frame owned while the Walking pose blends back;
            // gameplay interruptions still win immediately through eligible=false.
            if (!eligible || (!stationary && !stepping && WalkingBlend <= .001f))
            {
                StopAndRestore();
                return false;
            }
            CreateGraph();
            if (!OwnsPose)
            {
                RestoreParts();
                foreach (var pivot in attackPivots) Restore(pivot);
                PoseWeight = 0;
            }
            OwnsPose = true;
            // One full source motion spans an integer number of shared music beats.
            // Re-entering idle never restarts the clip or inserts a held first frame.
            PoseWeight = Mathf.MoveTowards(PoseWeight, 1, dt / Mathf.Max(.02f, blendInSeconds));
            WalkingBlend = Mathf.MoveTowards(WalkingBlend, stepping ? 1 : 0,
                dt / Mathf.Max(.02f, walkTransitionSeconds));
            if (stepping || WalkingBlend > .001f)
            {
                // The director keeps the completed phase/half-cycle cached while Cross
                // fades back in, so the last movement frame reaches its true contact pose.
                float half = (halfCycle & 1) * .5f;
                WalkingSourceTime = (half + Mathf.Clamp01(stepPhase) * .5f) * walkingClip.length;
                WalkingSamples++;
            }
            motion.SetTime(ClipTime);
            walkingMotion.SetTime(WalkingSourceTime);
            motionMixer.SetInputWeight(0, 1 - WalkingBlend);
            motionMixer.SetInputWeight(1, WalkingBlend);
            graph.Evaluate(0);
            ScaleSourceHipVertical();
            ApplyFollowers(PoseWeight);
            // A constant whole-cycle baseline keeps the source's real airborne phases.
            // Per-frame lift only prevents penetration, measured from actual foot vertices.
            GroundLift = Mathf.Lerp(GroundBaselineOffset, WalkingGroundBaselineOffset, WalkingBlend) * PoseWeight;
            OffsetParts(GroundLift);
            float sole = MeasureSoleMin();
            float penetration = Mathf.Max(0, RestFloorLocalY - sole);
            OffsetParts(penetration);
            GroundLift += penetration;
            SoleMinLocalY = MeasureSoleMin();
            State = stepping || WalkingBlend > .001f ? "Walking" : "Cross";
            Samples++;
            return true;
        }

        void ScaleSourceHipVertical()
        {
            var hips = bones["Hips"];
            var p = hips.localPosition;
            p.z = nativeBindHipZ + (p.z - nativeBindHipZ) * HipVerticalScale;
            hips.localPosition = p;
        }

        void ApplyFollowers(float weight)
        {
            MaxBoneDeltaDegrees = 0;
            foreach (var follower in followers)
            {
                if (follower.part == null || follower.bone == null) continue;
                var currentBone = transform.worldToLocalMatrix * follower.bone.localToWorldMatrix;
                var targetInHost = currentBone * follower.inverseBindBone * follower.partBindInHost;
                var local = follower.part.parent.worldToLocalMatrix * transform.localToWorldMatrix * targetInHost;
                follower.part.localPosition = Vector3.Lerp(follower.restLocalPosition, local.GetColumn(3), weight);
                follower.part.localRotation = Quaternion.Slerp(follower.restLocalRotation, local.rotation, weight);
                follower.part.localScale = follower.restLocalScale;
                MaxBoneDeltaDegrees = Mathf.Max(MaxBoneDeltaDegrees, Quaternion.Angle(follower.bindBoneRotation, currentBone.rotation));
            }
        }

        void CalibrateGroundBaseline()
        {
            GroundBaselineOffset = CalibrateClipBaseline(motion, clip, 0);
            WalkingGroundBaselineOffset = CalibrateClipBaseline(walkingMotion, walkingClip, 1);
            motionMixer.SetInputWeight(0, 1);
            motionMixer.SetInputWeight(1, 0);
            RestoreParts();
            RestoreRigBind();
            ClipTime = WalkingSourceTime = WalkingBlend = PoseWeight = MaxBoneDeltaDegrees = 0;
            SoleMinLocalY = RestFloorLocalY;
        }

        float CalibrateClipBaseline(AnimationClipPlayable sampledMotion, AnimationClip sampledClip, int index)
        {
            float minimum = float.PositiveInfinity;
            motionMixer.SetInputWeight(0, index == 0 ? 1 : 0);
            motionMixer.SetInputWeight(1, index == 1 ? 1 : 0);
            int steps = Mathf.Max(2, Mathf.CeilToInt(sampledClip.length * 30));
            for (int i = 0; i <= steps; i++)
            {
                sampledMotion.SetTime(sampledClip.length * i / steps);
                graph.Evaluate(0);
                ScaleSourceHipVertical();
                ApplyFollowers(1);
                minimum = Mathf.Min(minimum, MeasureSoleMin());
            }
            return float.IsInfinity(minimum) ? 0 : RestFloorLocalY - minimum;
        }

        float MeasureSoleMin()
        {
            float min = float.PositiveInfinity;
            foreach (var foot in feet)
            {
                var matrix = transform.worldToLocalMatrix * foot.target.localToWorldMatrix;
                foreach (var vertex in foot.vertices) min = Mathf.Min(min, matrix.MultiplyPoint3x4(vertex).y);
            }
            return float.IsInfinity(min) ? 0 : min;
        }

        void OffsetParts(float localY)
        {
            if (Mathf.Abs(localY) < .000001f) return;
            var worldOffset = transform.TransformVector(Vector3.up * localY);
            foreach (var follower in followers)
                if (follower.part != null) follower.part.position += worldOffset;
        }

        public void StopAndRestore()
        {
            if (OwnsPose)
            {
                RestoreParts();
                foreach (var pivot in attackPivots) Restore(pivot);
            }
            OwnsPose = false; PoseWeight = 0; MaxBoneDeltaDegrees = GroundLift = 0;
            WalkingBlend = 0; State = "Rest";
            SoleMinLocalY = RestFloorLocalY;
            previousPhysicsPosition = physicsRoot != null ? physicsRoot.position : transform.position;
            hasPreviousPhysicsPosition = true;
        }

        void RestoreParts()
        {
            foreach (var follower in followers)
            {
                if (follower.part == null) continue;
                follower.part.localPosition = follower.restLocalPosition;
                follower.part.localRotation = follower.restLocalRotation;
                follower.part.localScale = follower.restLocalScale;
            }
        }

        static RestTransform Capture(Transform target) => new RestTransform
        { target = target, position = target.localPosition, rotation = target.localRotation, scale = target.localScale };

        static void Restore(RestTransform rest)
        {
            if (rest.target == null) return;
            rest.target.localPosition = rest.position;
            rest.target.localRotation = rest.rotation;
            rest.target.localScale = rest.scale;
        }

        void RestoreRigBind() { foreach (var rest in rigBind) Restore(rest); }
        void OnEnable() { if (initialized) CreateGraph(); }
        void OnDisable()
        {
            StopAndRestore();
            if (graph.IsValid()) graph.Destroy();
            RestoreRigBind();
        }
        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (rigRoot != null) Destroy(rigRoot.gameObject);
        }
    }
}
