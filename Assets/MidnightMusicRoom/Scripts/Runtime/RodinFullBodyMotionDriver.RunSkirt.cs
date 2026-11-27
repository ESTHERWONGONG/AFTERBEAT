using System.Linq;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class RodinFullBodyMotionDriver
    {
        // Opt-in only for the reviewed, derived CC0 locomotion mesh. Original seven face shapes stay intact.
        public bool runSkirtCorrection;
        public Vector2 RunSkirtWeights { get; private set; }
        SkinnedMeshRenderer runSkirtSkin;
        Mesh runSkirtMesh;
        Transform runSkirtLeftHip, runSkirtLeftKnee, runSkirtRightHip, runSkirtRightKnee;
        int runSkirtLeft = -1, runSkirtRight = -1;

        void UpdateRunSkirtCorrection()
        {
            if (!runSkirtCorrection) { ResetRunSkirtCorrection(); return; }
            if (!runSkirtSkin || runSkirtSkin.sharedMesh != runSkirtMesh)
            {
                runSkirtSkin = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.sharedMesh && s.sharedMesh.GetBlendShapeIndex("RunSkirtLeft") >= 0);
                if (!runSkirtSkin) return;
                runSkirtMesh = runSkirtSkin.sharedMesh;
                runSkirtLeft = runSkirtMesh.GetBlendShapeIndex("RunSkirtLeft");
                runSkirtRight = runSkirtMesh.GetBlendShapeIndex("RunSkirtRight");
                var b = runSkirtSkin.bones;
                runSkirtLeftHip = b.FirstOrDefault(x => x && x.name == "LeftUpLeg");
                runSkirtLeftKnee = b.FirstOrDefault(x => x && x.name == "LeftLeg");
                runSkirtRightHip = b.FirstOrDefault(x => x && x.name == "RightUpLeg");
                runSkirtRightKnee = b.FirstOrDefault(x => x && x.name == "RightLeg");
            }
            if (runSkirtLeft < 0 || runSkirtRight < 0 || !runSkirtLeftHip || !runSkirtLeftKnee || !runSkirtRightHip || !runSkirtRightKnee) return;
            // Use the final graph contribution, never raw input. Native full-body moves own their original cloth.
            float locomotion = Mathf.Clamp01(weights[1] + weights[2]);
            for (int i = 5; i < weights.Length; i++) if (weights[i] >= .99f) locomotion = 0;
            RunSkirtWeights = new Vector2(RunSkirtLift(runSkirtLeftHip, runSkirtLeftKnee), RunSkirtLift(runSkirtRightHip, runSkirtRightKnee)) * locomotion;
            runSkirtSkin.SetBlendShapeWeight(runSkirtLeft, RunSkirtWeights.x * 100f);
            runSkirtSkin.SetBlendShapeWeight(runSkirtRight, RunSkirtWeights.y * 100f);
        }
        float RunSkirtLift(Transform hip, Transform knee)
        {
            Vector3 leg = knee.position - hip.position;
            float angle = Mathf.Atan2(Vector3.Dot(leg, transform.forward), -Vector3.Dot(leg, Vector3.up)) * Mathf.Rad2Deg;
            return Mathf.Clamp01((angle - 3f) / 60f);
        }
        void ResetRunSkirtCorrection()
        {
            if (runSkirtSkin && runSkirtSkin.sharedMesh == runSkirtMesh)
            {
                if (runSkirtLeft >= 0) runSkirtSkin.SetBlendShapeWeight(runSkirtLeft, 0);
                if (runSkirtRight >= 0) runSkirtSkin.SetBlendShapeWeight(runSkirtRight, 0);
            }
            RunSkirtWeights = Vector2.zero;
        }
    }
}
