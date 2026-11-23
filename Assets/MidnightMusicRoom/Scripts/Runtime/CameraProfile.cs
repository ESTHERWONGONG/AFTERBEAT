using UnityEngine;
namespace MidnightMusicRoom
{
    [CreateAssetMenu(menuName="Midnight Music Room/Camera Profile")]
    public class CameraProfile : ScriptableObject
    {
        public Vector3 followOffset = new Vector3(-5f,7f,-7.5f);
        [Tooltip("Keep the start room in frame; set a lower value for maps extending to negative X.")]
        public float minimumGroundX=3f;
        public Vector3 groundLookAhead = new Vector3(0,0,1.0f);
        [Range(25,75)] public float fieldOfView=48;
        [Range(0,2)] public float positionDamping=.35f;
        [Tooltip("Reserved named camera stage for future room profiles; never rotates the gameplay input basis.")]
        public string stageId="ClassroomFixed";
        [Header("First person comparison")]
        [Range(.7f,1.5f)] public float firstPersonEyeHeight=1f;
        [Range(55,80)] public float firstPersonFieldOfView=68;
        [Range(0,15)] public float firstPersonDownwardPitch=6;
        [Range(.1f,.65f)] public float firstPersonJumpEyeRise=.38f;
    }
}
