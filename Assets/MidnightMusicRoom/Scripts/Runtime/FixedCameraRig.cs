using UnityEngine;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;

namespace MidnightMusicRoom
{
    /// <summary>Camera follows a ground-only anchor; visual jumps and facing never affect its pose.</summary>
    public class FixedCameraRig : MonoBehaviour
    {
        public CameraProfile profile;
        public Transform GroundTarget { get; private set; }
        public CinemachineCamera VirtualCamera { get; private set; }
        public Camera OutputCamera { get; private set; }
        CinemachineFollow follow;
        public void Initialize(Transform groundTarget,CameraProfile cameraProfile)
        {
            GroundTarget=groundTarget; profile=cameraProfile;
            var output=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener),typeof(CinemachineBrain));
            output.tag="MainCamera"; output.transform.SetParent(transform,false);
            OutputCamera=output.GetComponent<Camera>();
            OutputCamera.clearFlags=CameraClearFlags.SolidColor;
            OutputCamera.backgroundColor=Palette.Shadow;
            OutputCamera.nearClipPlane=.1f; OutputCamera.farClipPlane=90;
            OutputCamera.allowHDR=true;
            var data=output.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing=true;
            data.antialiasing=UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var go=new GameObject("Classroom Fixed Camera",typeof(CinemachineCamera),typeof(CinemachineFollow));
            go.transform.SetParent(transform,false);
            VirtualCamera=go.GetComponent<CinemachineCamera>();
            VirtualCamera.Follow=groundTarget;
            follow=go.GetComponent<CinemachineFollow>();
            ApplyProfile(profile,true);
        }
        public void ApplyProfile(CameraProfile next,bool snap=false)
        {
            if(next==null || VirtualCamera==null) return;
            profile=next;
            follow.FollowOffset=profile.followOffset;
            follow.TrackerSettings.BindingMode=BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping=Vector3.one*profile.positionDamping;
            VirtualCamera.Lens.FieldOfView=profile.fieldOfView;
            VirtualCamera.transform.rotation=Quaternion.LookRotation(profile.groundLookAhead-profile.followOffset,Vector3.up);
            if(snap) VirtualCamera.PreviousStateIsValid=false;
        }
        void OnValidate(){ if(Application.isPlaying) ApplyProfile(profile); }
    }
}
