using System;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Visual-only posing of the imported Rodin skeleton. Grid movement and combat remain in the simulation.</summary>
    public sealed class Xiami04PoseDriver : MonoBehaviour
    {
        [Tooltip("The independently removable prop socket, parented to the right hand bone.")]
        public Transform weaponSocket;
        public Transform rightHand;
        public Transform leftHand;
        public int BoundBoneCount => rest.Count;
        public string CurrentPose { get; private set; } = "Ready";

        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        Transform spine, neck, head, rightArm, rightForearm, leftArm, leftForearm, rightThigh, leftThigh, rightShin, leftShin;
        float previousProgress = 1;
        int stride = 1;

        void Awake() { CaptureBindPose(); }

        public void CaptureBindPose()
        {
            if (rest.Count != 0) return;
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in skin.bones)
                {
                    if (bone == null || rest.ContainsKey(bone)) continue;
                    rest.Add(bone, bone.localRotation);
                    var key = bone.name;
                    int colon = key.LastIndexOf(':');
                    if (colon >= 0) key = key.Substring(colon + 1);
                    key = key.Replace("mixamorig", "");
                    bones[key] = bone;
                }
            spine = Bone("Spine1", "Spine"); neck = Bone("Neck"); head = Bone("Head");
            rightArm = Bone("RightArm", "RightUpperArm"); rightForearm = Bone("RightForeArm", "RightLowerArm"); rightHand = Bone("RightHand");
            leftArm = Bone("LeftArm", "LeftUpperArm"); leftForearm = Bone("LeftForeArm", "LeftLowerArm"); leftHand = Bone("LeftHand");
            rightThigh = Bone("RightUpLeg", "RightUpperLeg"); leftThigh = Bone("LeftUpLeg", "LeftUpperLeg");
            rightShin = Bone("RightLeg", "RightLowerLeg"); leftShin = Bone("LeftLeg", "LeftLowerLeg");
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        }

        Transform Bone(params string[] names)
        {
            foreach (var name in names) if (bones.TryGetValue(name, out var bone)) return bone;
            return null;
        }

        public void RestoreBindPose()
        {
            foreach (var item in rest) if (item.Key != null) item.Key.localRotation = item.Value;
        }

        static float Pulse(float age, float duration)
        {
            return age >= 0 && age < duration ? Mathf.Sin(age / duration * Mathf.PI) : 0;
        }

        void Rotate(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, transform.TransformDirection(axis)) * bone.rotation;
        }

        void Aim(Transform bone, Transform child, Vector3 direction)
        {
            if (bone == null || child == null) return;
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < .0000001f) return;
            bone.rotation = Quaternion.FromToRotation(current, transform.TransformDirection(direction.normalized)) * bone.rotation;
        }

        /// <summary>Called by the same actor tick that drives hop, attack and hurt feedback.</summary>
        public void EvaluatePose(float moveProgress, bool moving, float attackAge, float hurtAge)
        {
            CaptureBindPose();
            RestoreBindPose();
            if (moving && moveProgress < previousProgress - .2f) stride = -stride;
            previousProgress = moveProgress;
            float step = moving ? Mathf.Sin(moveProgress * Mathf.PI) * stride : 0;
            float hit = Pulse(hurtAge, .48f);
            float attack = attackAge >= 0 && attackAge < .46f ? attackAge / .46f : -1;
            CurrentPose = hit > .01f ? "Hurt" : attack >= 0 ? "Attack" : moving ? "Step" : "Ready";

            Rotate(spine, Vector3.right, -hit * 14);
            Rotate(neck, Vector3.right, hit * 5);
            Rotate(head, Vector3.forward, hit * -5);
            Rotate(rightThigh, Vector3.right, step * -11);
            Rotate(leftThigh, Vector3.right, step * 11);
            Rotate(rightShin, Vector3.right, Mathf.Max(0, -step) * 9);
            Rotate(leftShin, Vector3.right, Mathf.Max(0, step) * 9);

            Vector3 ru = new Vector3(.40f, -.90f, .06f), rf = new Vector3(.05f, -.78f, .45f);
            Vector3 lu = new Vector3(-.36f, -.92f, .04f), lf = new Vector3(-.05f, -.85f, .24f);
            if (attack >= 0)
            {
                Vector3 windUpper = new Vector3(.85f, -.10f, -.35f), windFore = new Vector3(.10f, .98f, .12f);
                Vector3 strikeUpper = new Vector3(.28f, -.62f, .82f), strikeFore = new Vector3(.02f, -.22f, .98f);
                if (attack < .28f)
                {
                    float t = Mathf.SmoothStep(0, 1, attack / .28f);
                    ru = Vector3.Slerp(ru, windUpper, t); rf = Vector3.Slerp(rf, windFore, t);
                }
                else if (attack < .58f)
                {
                    float t = Mathf.SmoothStep(0, 1, (attack - .28f) / .30f);
                    ru = Vector3.Slerp(windUpper, strikeUpper, t); rf = Vector3.Slerp(windFore, strikeFore, t);
                }
                else
                {
                    float t = Mathf.SmoothStep(0, 1, (attack - .58f) / .42f);
                    ru = Vector3.Slerp(strikeUpper, ru, t); rf = Vector3.Slerp(strikeFore, rf, t);
                }
                // The mallet is held by the right hand. Keep the free left arm in its
                // relaxed balancing pose; chest rotation can carry it naturally.
                Rotate(spine, Vector3.up, Mathf.Sin(attack * Mathf.PI * 2) * -9);
            }
            if (hit > 0)
            {
                lu = Vector3.Slerp(lu, new Vector3(-.5f, -.6f, .42f), hit);
                lf = Vector3.Slerp(lf, new Vector3(.45f, .70f, .45f), hit);
                rf = Vector3.Slerp(rf, new Vector3(.10f, -.95f, .12f), hit);
            }
            Aim(rightArm, rightForearm, ru); Aim(rightForearm, rightHand, rf);
            Aim(leftArm, leftForearm, lu); Aim(leftForearm, leftHand, lf);
            CurlGrip();
        }

        void CurlGrip()
        {
            if (rightHand == null) return;
            var index = Finger("Index", 1); var pinky = Finger("Pinky", 1) ?? Finger("Little", 1);
            // FBX-to-Unity handedness makes this ordered cross point out of the palm.
            // Curl toward the physical palm, rather than opening fingers over its back.
            Vector3 palmNormal = index != null && pinky != null ? -Vector3.Cross(index.position - rightHand.position, pinky.position - rightHand.position).normalized : -transform.forward;
            if (palmNormal.sqrMagnitude < .1f) palmNormal = transform.forward;
            foreach (var name in new[] { "Index", "Middle", "Ring", "Pinky", "Little" })
            {
                var first = Finger(name, 1); var second = Finger(name, 2); var third = Finger(name, 3);
                if (first == null || second == null) continue;
                Vector3 axis = Vector3.Cross(second.position - first.position, palmNormal).normalized;
                if (axis.sqrMagnitude < .1f) continue;
                first.rotation = Quaternion.AngleAxis(48, axis) * first.rotation;
                second.rotation = Quaternion.AngleAxis(65, axis) * second.rotation;
                if (third != null) third.rotation = Quaternion.AngleAxis(36, axis) * third.rotation;
            }
            var thumb1 = Finger("Thumb", 1); var thumb2 = Finger("Thumb", 2);
            if (thumb1 != null && thumb2 != null && index != null)
            {
                Vector3 current = thumb2.position - thumb1.position;
                Vector3 toward = index.position - thumb1.position;
                if (current.sqrMagnitude > .000001f && toward.sqrMagnitude > .000001f)
                    thumb1.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(current, toward), .55f) * thumb1.rotation;
            }
        }

        Transform Finger(string name, int joint) => Bone("RightHand" + name + joint, "Right" + name + joint);
    }
}
