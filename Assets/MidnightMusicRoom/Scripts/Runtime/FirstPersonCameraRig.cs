using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>
    /// First-person presentation only. Grid position and turn safety remain in the simulation.
    /// Ordinary steps follow the ground anchor without head bob; only an explicit dodge jump
    /// raises the eye. All view animation shares a pausable local clock.
    /// </summary>
    public sealed class FirstPersonCameraRig : MonoBehaviour
    {
        [Min(.5f)] public float eyeHeight = 1.0f;
        [Range(55f, 80f)] public float fieldOfView = 68f;
        [Range(0f, 15f)] public float downwardPitch = 6f;
        [Range(.1f, .65f)] public float jumpEyeRise = .38f;

        public Camera OutputCamera { get; private set; }
        public Transform GroundTarget { get; private set; }
        public bool IsTurning { get; private set; }
        public bool Paused { get; private set; }
        public Cell Facing { get; private set; } = new Cell(0, 1);

        Transform handPivot;
        Vector3 handRestPosition = new Vector3(.32f, -.36f, .58f);
        Quaternion handRestRotation = Quaternion.Euler(-12f, -12f, -10f);
        Quaternion turnFrom, turnTo;
        float localClock, turnStarted, turnDuration;
        float attackStarted = -100f;
        float jumpStarted = -100f;
        float jumpDuration = .6f;
        float hurtStarted = -100f;
        const float AttackDuration = .36f;
        const float HurtDuration = .22f;

        public void Initialize(Transform groundTarget, float cellSize = 1.2f)
        {
            if (groundTarget == null)
                throw new System.ArgumentNullException(nameof(groundTarget));

            GroundTarget = groundTarget;
            if (OutputCamera == null)
            {
                var output = new GameObject("First Person Main Camera", typeof(Camera));
                output.tag = "MainCamera";
                output.transform.SetParent(transform, false);
                OutputCamera = output.GetComponent<Camera>();
                OutputCamera.clearFlags = CameraClearFlags.SolidColor;
                OutputCamera.backgroundColor = Palette.Shadow;
                OutputCamera.nearClipPlane = .04f;
                OutputCamera.farClipPlane = Mathf.Max(70f, cellSize * 60f);
                OutputCamera.fieldOfView = fieldOfView;
                OutputCamera.allowHDR = true;
                var data = output.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                // Scenes choose either this rig or FixedCameraRig. Do not create a second
                // listener if a scene already supplies an enabled one.
                bool hasListener = false;
                foreach (var listener in Object.FindObjectsByType<AudioListener>())
                    if (listener.enabled && listener.gameObject.activeInHierarchy) { hasListener = true; break; }
                if (!hasListener) output.AddComponent<AudioListener>();

                CreateHandAndMallet(output.transform);
            }
            ResetView(new Cell(0, 1));
        }

        public void SetFacing(Cell direction, bool snap = false, float duration = .5f)
        {
            if (OutputCamera == null || (direction.X == 0 && direction.Z == 0)) return;
            Facing = direction;
            Quaternion requested = Quaternion.LookRotation(new Vector3(direction.X, 0, direction.Z), Vector3.up)
                * Quaternion.Euler(downwardPitch, 0, 0);
            if (snap)
            {
                turnFrom = turnTo = requested;
                OutputCamera.transform.localRotation = requested;
                IsTurning = false;
                return;
            }
            if (IsTurning && Quaternion.Angle(turnTo, requested) < .01f) return;
            if (Quaternion.Angle(OutputCamera.transform.localRotation, requested) < .01f)
            {
                turnFrom = turnTo = requested;
                IsTurning = false;
                return;
            }
            turnFrom = OutputCamera.transform.localRotation;
            turnTo = requested;
            turnStarted = localClock;
            turnDuration = Mathf.Clamp(duration, .05f, 2f);
            IsTurning = true;
        }

        public void Attack()
        {
            if (!Paused) attackStarted = localClock;
        }

        public void Jump(float duration = .6f)
        {
            if (Paused) return;
            jumpDuration = Mathf.Max(.15f, duration);
            jumpStarted = localClock;
        }

        public void Hurt()
        {
            if (!Paused) hurtStarted = localClock;
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
        }

        public void ResetView(Cell facing)
        {
            Paused = false;
            localClock = 0;
            attackStarted = jumpStarted = hurtStarted = -100f;
            IsTurning = false;
            SetFacing(facing, true);
            ApplyPose();
        }

        void LateUpdate()
        {
            if (Paused || OutputCamera == null || GroundTarget == null) return;
            localClock += Time.unscaledDeltaTime;
            ApplyPose();
        }

        void OnValidate()
        {
            if (OutputCamera == null) return;
            OutputCamera.fieldOfView = fieldOfView;
            SetFacing(Facing, true);
        }

        void ApplyPose()
        {
            if (OutputCamera == null || GroundTarget == null) return;
            transform.SetPositionAndRotation(GroundTarget.position, Quaternion.identity);
            float jump = Pulse(localClock - jumpStarted, jumpDuration);
            float attackAge = localClock - attackStarted;
            float attack = Pulse(attackAge, AttackDuration);
            float hurtAge = localClock - hurtStarted;
            float hurt = Pulse(hurtAge, HurtDuration);
            OutputCamera.transform.localPosition = Vector3.up * (eyeHeight + jump * jumpEyeRise);

            if (IsTurning)
            {
                float progress = Mathf.Clamp01((localClock - turnStarted) / turnDuration);
                float smooth = progress * progress * (3f - 2f * progress);
                OutputCamera.transform.localRotation = Quaternion.Slerp(turnFrom, turnTo, smooth);
                if (progress >= 1f) IsTurning = false;
            }
            else OutputCamera.transform.localRotation = turnTo;

            // Small recoil preserves grid readability; no continuous camera shake or walk bob.
            if (hurt > 0)
                OutputCamera.transform.localRotation *= Quaternion.Euler(-hurt * .7f, 0, hurt * .8f);

            if (handPivot != null)
            {
                handPivot.localPosition = handRestPosition
                    + new Vector3(-attack * .10f, attack * .025f - jump * .035f, attack * .13f - hurt * .025f);
                handPivot.localRotation = handRestRotation
                    * Quaternion.Euler(-attack * 58f + jump * 8f, -attack * 25f, -attack * 30f);
            }
        }

        static float Pulse(float age, float duration)
        {
            if (age <= 0 || age >= duration) return 0;
            return Mathf.Sin(age / duration * Mathf.PI);
        }

        void CreateHandAndMallet(Transform parent)
        {
            handPivot = new GameObject("FirstPersonHandAndMallet_ReplaceVisualOnly").transform;
            handPivot.SetParent(parent, false);
            handPivot.localPosition = handRestPosition;
            handPivot.localRotation = handRestRotation;

            var wood = PrimitiveFactory.Material("FP_Mallet_MatteWood", Palette.WoodLight, .07f);
            var handle = PrimitiveFactory.Material("FP_Mallet_Handle", Palette.Wood, .05f);
            var glove = PrimitiveFactory.Material("FP_Glove_Cloth", Palette.Cloth, .07f);
            var sleeve = PrimitiveFactory.Material("FP_Sleeve_Coat", Palette.Girl, .05f);
            Part("WoodenHandle", PrimitiveType.Cylinder, new Vector3(0, .07f, 0),
                new Vector3(.035f, .16f, .035f), handle);
            Part("SquareWoodenMallet", PrimitiveType.Cube, new Vector3(0, .235f, 0),
                new Vector3(.20f, .10f, .108f), wood);
            Part("GlovedGrip", PrimitiveType.Sphere, new Vector3(0, -.055f, -.012f),
                new Vector3(.11f, .135f, .105f), glove);
            Part("Thumb", PrimitiveType.Sphere, new Vector3(-.04f, -.045f, -.042f),
                new Vector3(.05f, .075f, .055f), glove).localRotation = Quaternion.Euler(0, 0, -25);
            Part("Cuff", PrimitiveType.Cube, new Vector3(.025f, -.135f, -.035f),
                new Vector3(.14f, .065f, .14f), sleeve).localRotation = Quaternion.Euler(0, 0, -15);
            Part("Sleeve", PrimitiveType.Capsule, new Vector3(.07f, -.26f, -.065f),
                new Vector3(.14f, .135f, .14f), sleeve).localRotation = Quaternion.Euler(-10, 0, -20);
        }

        Transform Part(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var obj = PrimitiveFactory.Create(name, type, handPivot, position, scale, material);
            var renderer = obj.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj.transform;
        }
    }
}
