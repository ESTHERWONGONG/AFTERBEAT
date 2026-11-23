using UnityEngine;
using UnityEngine.Rendering.Universal;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>
    /// Ground-anchored RPG follow view. The room heading is explicit and independent of the girl's
    /// attack or sidestep facing. Body animation supplies action feedback, so the camera does not bob.
    /// </summary>
    public sealed class RearFollowCameraRig : MonoBehaviour
    {
        [Min(.8f)] public float distance = 3.5f;
        [Min(.6f)] public float height = 1.9f;
        [Range(0f, 1.5f)] public float lookAhead = .5f;
        [Range(.1f, 1.2f)] public float lookHeight = .5f;
        [Range(45f, 80f)] public float fieldOfView = 62f;
        [Range(.01f, .3f)] public float positionSmoothTime = .055f;
        [Range(.05f, .35f)] public float collisionRadius = .16f;
        [Range(.01f, .2f)] public float collisionPadding = .07f;
        [Range(.05f, .6f)] public float collisionRecoveryTime = .18f;
        [Range(62f, 90f)] public float nearWallFieldOfView = 78f;
        public LayerMask collisionLayers = ~0;
        [Tooltip("Optional visual/actor root excluded from camera collision queries.")]
        public Transform ignoredRoot;

        public Camera OutputCamera { get; private set; }
        public Transform GroundTarget { get; private set; }
        public bool IsTurning { get; private set; }
        public bool Paused { get; private set; }
        public Cell Facing { get; private set; } = new Cell(0, 1);
        public float CurrentDistance { get; private set; }
        public bool CollisionCompressed { get; private set; }

        readonly RaycastHit[] collisionHits = new RaycastHit[32];
        Vector3 followedGround, followVelocity;
        Quaternion currentYaw = Quaternion.identity, turnFrom, turnTo;
        float localClock, turnStarted, turnDuration = .45f;
        float armLength, armVelocity, lensVelocity;
        bool initialized;

        public void Initialize(Transform groundTarget, float cellSize = 1.2f)
        {
            if (groundTarget == null) throw new System.ArgumentNullException(nameof(groundTarget));
            GroundTarget = groundTarget;
            if (OutputCamera == null)
            {
                var output = new GameObject("Rear Follow Main Camera", typeof(Camera));
                output.tag = "MainCamera";
                output.transform.SetParent(transform, false);
                OutputCamera = output.GetComponent<Camera>();
                OutputCamera.clearFlags = CameraClearFlags.SolidColor;
                OutputCamera.backgroundColor = Palette.Shadow;
                OutputCamera.nearClipPlane = .06f;
                OutputCamera.farClipPlane = Mathf.Max(70f, cellSize * 60f);
                OutputCamera.fieldOfView = fieldOfView;
                OutputCamera.allowHDR = true;
                var data = output.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                bool hasListener = false;
                foreach (var listener in Object.FindObjectsByType<AudioListener>())
                    if (listener.enabled && listener.gameObject.activeInHierarchy) { hasListener = true; break; }
                if (!hasListener) output.AddComponent<AudioListener>();
            }
            initialized = true;
            ResetView(new Cell(0, 1));
        }

        public void SetFacing(Cell direction, bool snap = false, float duration = .45f)
        {
            if (OutputCamera == null || (direction.X == 0 && direction.Z == 0)) return;
            Facing = direction;
            Quaternion requested = Quaternion.LookRotation(new Vector3(direction.X, 0, direction.Z), Vector3.up);
            if (snap)
            {
                currentYaw = turnFrom = turnTo = requested;
                IsTurning = false;
                return;
            }
            if (IsTurning && Quaternion.Angle(turnTo, requested) < .01f) return;
            if (Quaternion.Angle(currentYaw, requested) < .01f)
            {
                currentYaw = turnFrom = turnTo = requested;
                IsTurning = false;
                return;
            }
            turnFrom = currentYaw;
            turnTo = requested;
            turnStarted = localClock;
            turnDuration = Mathf.Clamp(duration, .05f, 2f);
            IsTurning = true;
        }

        public void SetPaused(bool paused) { Paused = paused; }

        public void ResetView(Cell facing)
        {
            Paused = false;
            localClock = 0;
            followVelocity = Vector3.zero;
            armVelocity = lensVelocity = 0;
            if (GroundTarget != null) followedGround = GroundTarget.position;
            SetFacing(facing, true);
            armLength = Mathf.Sqrt(distance * distance + (height - 1f) * (height - 1f));
            ApplyPose(0, true);
        }

        // The visible girl's body and mallet already express these actions. Keep the view stable.
        public void Attack() { }
        public void Jump(float duration = .6f) { }
        public void Hurt() { }

        void LateUpdate()
        {
            if (Paused || !initialized || OutputCamera == null || GroundTarget == null) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, .1f);
            localClock += Time.unscaledDeltaTime;
            ApplyPose(delta, false);
        }

        void OnValidate()
        {
            if (!initialized || OutputCamera == null || GroundTarget == null) return;
            bool wasPaused = Paused;
            ResetView(Facing);
            Paused = wasPaused;
        }

        void ApplyPose(float delta, bool snap)
        {
            if (OutputCamera == null || GroundTarget == null) return;
            followedGround = snap ? GroundTarget.position : Vector3.SmoothDamp(followedGround,
                GroundTarget.position, ref followVelocity, Mathf.Max(.01f, positionSmoothTime), Mathf.Infinity, delta);
            // A ground-only anchor also protects the view if a visual jump changes the body height.
            followedGround.y = GroundTarget.position.y;
            transform.SetPositionAndRotation(followedGround, Quaternion.identity);
            if (IsTurning)
            {
                float progress = Mathf.Clamp01((localClock - turnStarted) / turnDuration);
                float smooth = progress * progress * (3f - 2f * progress);
                currentYaw = Quaternion.Slerp(turnFrom, turnTo, smooth);
                if (progress >= 1f) { currentYaw = turnTo; IsTurning = false; }
            }
            else currentYaw = turnTo;

            Vector3 forward = currentYaw * Vector3.forward;
            Vector3 desired = followedGround - forward * distance + Vector3.up * height;
            // Cast from the girl's chest, not the forward-biased aiming point. Low classroom props
            // should not overlap the cast origin, and the girl's own sight line must stay clear.
            Vector3 origin = followedGround + Vector3.up;
            Vector3 arm = desired - origin;
            float maximum = arm.magnitude;
            Vector3 armDirection = maximum > .001f ? arm / maximum : -forward;
            float allowed = FindAllowedDistance(origin, armDirection, maximum);
            CollisionCompressed = allowed < maximum - .025f;
            // Immediate inward response never interpolates through a wall; outward recovery is damped.
            if (snap || allowed < armLength) { armLength = allowed; armVelocity = 0; }
            else armLength = Mathf.SmoothDamp(armLength, allowed, ref armVelocity,
                Mathf.Max(.05f, collisionRecoveryTime), Mathf.Infinity, delta);
            armLength = Mathf.Clamp(armLength, .025f, maximum);
            Vector3 position = origin + armDirection * armLength;
            CurrentDistance = Vector3.ProjectOnPlane(position - followedGround, Vector3.up).magnitude;

            float compression = 1f - Mathf.Clamp01((CurrentDistance - .9f) / Mathf.Max(.1f, distance - .9f));
            float targetLens = Mathf.Lerp(fieldOfView, Mathf.Max(fieldOfView, nearWallFieldOfView), compression);
            OutputCamera.fieldOfView = snap ? targetLens : Mathf.SmoothDamp(OutputCamera.fieldOfView,
                targetLens, ref lensVelocity, .12f, Mathf.Infinity, delta);
            float framedHeight = Mathf.Lerp(lookHeight, Mathf.Min(lookHeight, .12f), compression);
            Vector3 aim = followedGround + forward * lookAhead + Vector3.up * framedHeight;
            Vector3 view = aim - position;
            OutputCamera.transform.SetPositionAndRotation(position,
                view.sqrMagnitude > .001f ? Quaternion.LookRotation(view, Vector3.up) : currentYaw);
        }

        float FindAllowedDistance(Vector3 origin, Vector3 direction, float maximum)
        {
            float allowed = maximum;
            int count = Physics.SphereCastNonAlloc(origin, collisionRadius, direction, collisionHits,
                maximum, collisionLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = collisionHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                if (ignoredRoot != null && hit.collider.transform.IsChildOf(ignoredRoot)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(.025f, hit.distance - collisionPadding));
            }
            return allowed;
        }
    }
}
