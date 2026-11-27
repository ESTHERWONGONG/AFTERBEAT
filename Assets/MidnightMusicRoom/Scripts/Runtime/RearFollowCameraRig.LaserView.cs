using UnityEngine;
namespace MidnightMusicRoom
{
    public sealed partial class RearFollowCameraRig
    {
        bool laserViewRequested,scriptedCameraPriority;
        float laserViewBlend;
        public float LaserCorridorBlend=>laserViewBlend;
        public bool LaserViewReady=>laserViewBlend>=.999f&&!scriptedCameraPriority&&!IsTurning;
        public bool ScriptedCameraPriority=>scriptedCameraPriority;
        public void SetLaserCorridorView(bool enabled){laserViewRequested=enabled&&!scriptedCameraPriority;}
        public void SetScriptedCameraPriority(bool value)
        {scriptedCameraPriority=value;if(value){laserViewRequested=false;laserViewBlend=0;}}
        void ResetLaserView(){laserViewRequested=false;laserViewBlend=0;}
        void ApplyLaserCorridorPose(ref Vector3 position,ref Quaternion rotation,float delta,bool snap)
        {
            if(scriptedCameraPriority){ResetLaserView();return;}
            // V23 keeps the ordinary rear pose AND its collision boom. Blend is only a settled-entry/UI quiet-mode timer.
            // In particular, never interpolate to overhead, rotate input, or bypass the normal wall probes here.
            laserViewBlend=Mathf.MoveTowards(laserViewBlend,laserViewRequested?1:0,Mathf.Max(0,delta)/.50f);
        }
    }
}
