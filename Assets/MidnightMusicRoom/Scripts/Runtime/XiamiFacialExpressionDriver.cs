using UnityEngine;
using System.Collections.Generic;

namespace MidnightMusicRoom
{
    // Writes facial blend-shape weights only. The existing motion graph owns every bone.
    [DisallowMultipleComponent]
    public sealed class XiamiFacialExpressionDriver : MonoBehaviour
    {
        public SkinnedMeshRenderer face;
        public string focusShape = "BrowFocus", hurtShape = "HurtConcern", smileShape = "MicroSmile";
        [Range(0, 1)] public float focusStrength = .9f, hurtStrength = .95f, smileStrength = .9f;

        public float AppliedFocus { get; private set; }
        public float AppliedHurt { get; private set; }
        public float AppliedSmile { get; private set; }
        public double ExpressionTime => elapsed;

        // Eye-only local morphs. This component remains the sole facial weight writer.
        public bool eyeLookEnabled = true;
        public string eyeLeftShape = "EyeLookL", eyeRightShape = "EyeLookR", eyeUpShape = "EyeLookU", eyeDownShape = "EyeLookD";
        [Range(0, 1)] public float idleEyeStrength = .42f, attackEyeStrength = .7f, turnEyeStrength = .45f;
        [Min(.5f)] public float idleEyeDwellMin = 1.35f, idleEyeDwellMax = 3.2f;
        [Range(.02f, .15f)] public float eyeSaccadeSeconds = .065f;
        [Range(10, 90)] public float eyeTargetConeDegrees = 55;
        [Min(.3f)] public float eyeTargetRange = 3.2f;
        public int eyeRandomSeed = 7351;
        public Vector2 AppliedEyeLook { get; private set; }
        public double EyeLookTime => eyeElapsed;
        public Transform EyeIntentTarget { get; private set; }

        int lookL = -1, lookR = -1, lookU = -1, lookD = -1;
        uint eyeRng;
        double eyeElapsed, nextEyeAimAt;
        Vector2 idleEyeAim;
        Transform eyeHead;
        Vector3 headRightInBind, headUpInBind, headForwardInBind, eyeCenterInHead;
        bool eyeFrameReady;
        float ownerRetryCountdown, eyeFrameRetryCountdown;
        readonly Dictionary<Transform, Renderer[]> gazeRenderers = new Dictionary<Transform, Renderer[]>();
        readonly RaycastHit[] gazeOcclusionHits = new RaycastHit[16];


        FreeRhythmCombatController owner;
        int focus = -1, hurt = -1, smile = -1;
        double elapsed, hurtUntil = -100, focusedUntil = -100;

        void Start()
        {
            if (face == null)
                foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (Index(skin, focusShape) >= 0) { face = skin; break; }
            focus = Index(face, focusShape); hurt = Index(face, hurtShape); smile = Index(face, smileShape);
            TryBindOwner();
            CacheEyeLook();
            ResetExpression();
        }

        void OnGameplay(string kind)
        {
            if (!isActiveAndEnabled) return;
            if (kind == "Restart") ResetExpression();
            else if (kind == "Hurt")
                hurtUntil = elapsed + (owner.FullBodyMotion != null ? owner.FullBodyMotion.ReceivingDuration : .7f);
            else if (kind == "Parry") focusedUntil = elapsed + .35;
        }

        void LateUpdate()
        {
            if (owner == null)
            {
                ownerRetryCountdown -= Mathf.Min(Time.unscaledDeltaTime, .1f);
                if (ownerRetryCountdown <= 0) { ownerRetryCountdown = .25f; TryBindOwner(); }
            }
            if (owner == null || owner.Rules == null || owner.Paused) return;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0, .1f);
            elapsed += dt;
            bool receiving = owner.PlayerReceivingActive || elapsed < hurtUntil;
            bool dead = owner.Rules.Dead, won = owner.Rules.Won;
            float hurtTarget = receiving ? hurtStrength : dead ? hurtStrength * .3f : 0;
            float focusTarget = !dead && !won && !receiving && (owner.ActiveAttack != null || elapsed < focusedUntil) ? focusStrength : 0;
            float smileTarget = won && !dead && !receiving ? smileStrength : 0;
            AppliedFocus = Ease(AppliedFocus, focusTarget, dt);
            AppliedHurt = Ease(AppliedHurt, hurtTarget, dt);
            AppliedSmile = Ease(AppliedSmile, smileTarget, dt);
            Set(face, focus, AppliedFocus); Set(face, hurt, AppliedHurt); Set(face, smile, AppliedSmile);
            TickEyeLook(dt);
        }

        void ResetExpression()
        {
            elapsed = 0; hurtUntil = focusedUntil = -100;
            AppliedFocus = AppliedHurt = AppliedSmile = 0;
            ClearWeights();
            ResetEyeLook();
        }


        void TryBindOwner()
        {
            if (owner != null) return;
            owner = FindAnyObjectByType<FreeRhythmCombatController>();
            if (owner != null) owner.GameplayEvent += OnGameplay;
        }

        void CacheEyeLook()
        {
            lookL = Index(face, eyeLeftShape); lookR = Index(face, eyeRightShape);
            lookU = Index(face, eyeUpShape); lookD = Index(face, eyeDownShape);
            TryBuildEyeFrame();
        }

        void TryBuildEyeFrame()
        {
            eyeFrameReady = false;
            if (face == null || face.sharedMesh == null || owner == null || owner.PlayerRoot == null) return;
            int headIndex = -1;
            for (int i = 0; i < face.bones.Length; i++)
                if (face.bones[i] != null && face.bones[i].name == "Head") { headIndex = i; break; }
            var binds = face.sharedMesh.bindposes;
            if (headIndex < 0 || headIndex >= binds.Length) return;
            eyeHead = face.bones[headIndex];
            Matrix4x4 headToActorBind = transform.worldToLocalMatrix * face.transform.localToWorldMatrix * binds[headIndex].inverse;
            Matrix4x4 actorToHeadBind = headToActorBind.inverse;
            headRightInBind = actorToHeadBind.MultiplyVector(Vector3.right).normalized;
            headUpInBind = actorToHeadBind.MultiplyVector(Vector3.up).normalized;
            headForwardInBind = actorToHeadBind.MultiplyVector(Vector3.forward).normalized;
            // Actual V3 eye midpoint from reviewed original-triangle landmarks, mapped
            // to raw Unity Mesh coordinates. Transform through original Head bind only.
            Vector3 eyeCenterRaw = new Vector3(-.0000416111f, -.0016196663f, .0163224444f);
            eyeCenterInHead = binds[headIndex].MultiplyPoint3x4(eyeCenterRaw);
            eyeFrameReady = true;
        }

        void ResetEyeLook()
        {
            AppliedEyeLook = idleEyeAim = Vector2.zero;
            eyeElapsed = 0; nextEyeAimAt = .65;
            eyeRng = (uint)(eyeRandomSeed == 0 ? 7351 : eyeRandomSeed);
            EyeIntentTarget = null;
            eyeFrameRetryCountdown = 0;
            gazeRenderers.Clear();
            WriteEyeWeights();
        }

        float NextEyeRandom()
        {
            // Private state preserves gameplay/drop RNG sequences and pause determinism.
            eyeRng ^= eyeRng << 13; eyeRng ^= eyeRng >> 17; eyeRng ^= eyeRng << 5;
            return (eyeRng & 0x00ffffffu) / 16777216f;
        }

        void TickEyeLook(float dt)
        {
            if (!eyeLookEnabled || lookL < 0 || lookR < 0 || lookU < 0 || lookD < 0)
            { AppliedEyeLook = Vector2.zero; EyeIntentTarget = null; WriteEyeWeights(); return; }
            // Owner adds this read-only property; it reuses the existing actual hitstop
            // interval. Only eyes freeze here; the original three-expression logic above
            // is deliberately unchanged. The outer pause guard freezes both systems.
            if (owner.PlayerVisualHitstopActive) return;
            if (!eyeFrameReady && face != null && owner.PlayerRoot != null)
            {
                eyeFrameRetryCountdown -= dt;
                if (eyeFrameRetryCountdown <= 0) { eyeFrameRetryCountdown = .25f; TryBuildEyeFrame(); }
            }
            eyeElapsed += dt;
            if (eyeElapsed >= nextEyeAimAt)
            {
                float x = (NextEyeRandom() + NextEyeRandom() - 1) * idleEyeStrength;
                float y = (NextEyeRandom() + NextEyeRandom() - 1) * idleEyeStrength * .48f;
                // A proportion of dwells settle near the middle rather than oscillate.
                idleEyeAim = NextEyeRandom() < .25f ? Vector2.zero : new Vector2(x, y);
                nextEyeAimAt = eyeElapsed + Mathf.Lerp(Mathf.Max(.5f, idleEyeDwellMin), Mathf.Max(idleEyeDwellMin, idleEyeDwellMax), NextEyeRandom());
            }
            Vector2 target = idleEyeAim;
            bool purposeful = false;
            EyeIntentTarget = null;
            bool receiving = owner.PlayerReceivingActive || owner.PlayerLaunchActive || elapsed < hurtUntil;
            if (owner.Rules.Dead || receiving || owner.IsDodging)
                target = Vector2.zero;
            else if (owner.PlayerRoot != null)
            {
                float turn = Vector3.SignedAngle(owner.PlayerRoot.forward, owner.PlayerFacing, Vector3.up);
                purposeful = Mathf.Abs(turn) > 3;
                target.x = Mathf.Lerp(target.x, Mathf.Clamp(turn / 45f, -1, 1) * turnEyeStrength, Mathf.Clamp01(Mathf.Abs(turn) / 12));
                if (owner.ActiveAttack != null)
                {
                    purposeful = true;
                    var enemy = FrontalAttackEyeTarget();
                    if (enemy != null && eyeFrameReady && eyeHead != null)
                    {
                        Vector3 eyeWorld = eyeHead.TransformPoint(eyeCenterInHead);
                        Vector3 point = enemy.Root.position + Vector3.up * Mathf.Max(.3f, enemy.HeadHeight * .82f);
                        Vector3 offset = point - eyeWorld;
                        Vector3 forward = eyeHead.localToWorldMatrix.MultiplyVector(headForwardInBind).normalized;
                        Vector3 right = eyeHead.localToWorldMatrix.MultiplyVector(headRightInBind).normalized;
                        Vector3 up = eyeHead.localToWorldMatrix.MultiplyVector(headUpInBind).normalized;
                        float z = Vector3.Dot(offset, forward);
                        if (z > .08f)
                        {
                            float yaw = Mathf.Atan2(Vector3.Dot(offset, right), z) * Mathf.Rad2Deg;
                            float pitch = Mathf.Atan2(Vector3.Dot(offset, up), Mathf.Max(.1f, Vector3.ProjectOnPlane(offset, up).magnitude)) * Mathf.Rad2Deg;
                            target = Vector2.ClampMagnitude(new Vector2(yaw / 18f, pitch / 16f), 1) * attackEyeStrength;
                            EyeIntentTarget = enemy.Root;
                        }
                        else target = Vector2.zero; // native flip/roll must not force a backwards stare
                    }
                    else target = Vector2.zero; // no target: retain stable forward attack intent
                }
            }
            target = Vector2.ClampMagnitude(target, 1);
            float tau = purposeful ? Mathf.Min(.04f, eyeSaccadeSeconds) : eyeSaccadeSeconds;
            float blend = 1 - Mathf.Exp(-dt / Mathf.Max(.02f, tau));
            AppliedEyeLook = Vector2.Lerp(AppliedEyeLook, target, blend);
            WriteEyeWeights();
        }

        FreeRhythmCombatController.FreeEnemy FrontalAttackEyeTarget()
        {
            if (owner.PlayerRoot == null || owner.Enemies == null) return null;
            var origin = owner.PlayerPosition;
            Vector3 forward = Vector3.ProjectOnPlane(owner.PlayerFacing, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = owner.PlayerRoot.forward;
            float dotMin = Mathf.Cos(Mathf.Clamp(eyeTargetConeDegrees, 10, 90) * .5f * Mathf.Deg2Rad);
            float nearest = Mathf.Max(.3f, eyeTargetRange); FreeRhythmCombatController.FreeEnemy best = null;
            foreach (var enemy in owner.Enemies)
            {
                if (enemy == null || !enemy.IsAlive || enemy.Root == null || !enemy.Root.gameObject.activeInHierarchy || Mathf.Abs(enemy.Root.position.y - origin.y) > 1.5f) continue;
                bool visible = false;
                Renderer[] renderers;
                if (!gazeRenderers.TryGetValue(enemy.Root, out renderers))
                { renderers = enemy.Root.GetComponentsInChildren<Renderer>(true); gazeRenderers[enemy.Root] = renderers; }
                foreach (var renderer in renderers)
                    if (renderer != null && !(renderer is LineRenderer) && renderer.enabled && renderer.gameObject.activeInHierarchy) { visible = true; break; }
                if (!visible) continue;
                Vector3 delta = Vector3.ProjectOnPlane(enemy.Root.position - origin, Vector3.up);
                float range = delta.magnitude;
                if (range < .08f || range > nearest || Vector3.Dot(delta / range, forward) < dotMin) continue;
                if (EyeTargetOccluded(origin + Vector3.up * .65f, enemy.Root.position + Vector3.up * .65f, enemy.Root)) continue;
                best = enemy; nearest = range;
            }
            return best;
        }


        bool EyeTargetOccluded(Vector3 origin, Vector3 point, Transform target)
        {
            Vector3 delta = point - origin;
            if (delta.sqrMagnitude < .0001f) return false;
            int count = Physics.RaycastNonAlloc(new Ray(origin, delta.normalized), gazeOcclusionHits, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == gazeOcclusionHits.Length) return true; // conservative if the bounded buffer fills
            for (int i = 0; i < count; i++)
            {
                var hit = gazeOcclusionHits[i].transform;
                if (hit == null || hit == target || hit.IsChildOf(target) ||
                    hit == owner.PlayerRoot || hit.IsChildOf(owner.PlayerRoot)) continue;
                return true;
            }
            return false;
        }

        void WriteEyeWeights()
        {
            // At most one of each opposing pair is active. L/R are actor-space,
            // not image-left/image-right. The mesh payload owns the UV handedness.
            Set(face, lookL, Mathf.Max(0, -AppliedEyeLook.x));
            Set(face, lookR, Mathf.Max(0, AppliedEyeLook.x));
            Set(face, lookU, Mathf.Max(0, AppliedEyeLook.y));
            Set(face, lookD, Mathf.Max(0, -AppliedEyeLook.y));
        }

        static float Ease(float value, float target, float dt) => Mathf.Lerp(value, target, 1 - Mathf.Exp(-dt / (target > value ? .075f : .18f)));
        static int Index(SkinnedMeshRenderer skin, string name) => skin != null && skin.sharedMesh != null ? skin.sharedMesh.GetBlendShapeIndex(name) : -1;
        static void Set(SkinnedMeshRenderer skin, int index, float value) { if (skin != null && index >= 0) skin.SetBlendShapeWeight(index, Mathf.Clamp01(value) * 100); }
        void ClearWeights() { Set(face, focus, 0); Set(face, hurt, 0); Set(face, smile, 0); }
        void OnDisable() => ResetExpression();
        void OnDestroy() { if (owner != null) owner.GameplayEvent -= OnGameplay; }
    }
}
