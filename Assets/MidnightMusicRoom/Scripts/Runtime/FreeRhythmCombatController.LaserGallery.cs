using UnityEngine;
namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        ClockyardLaserGallery laserGallery;
        float laserRecoveryUntil=-100;
        public bool LaserGalleryActive=>laserGallery&&laserGallery.InZone;
        public bool LaserGalleryCameraActive=>LaserGalleryActive||(CameraRig&&CameraRig.LaserCorridorBlend>.001f);
        public ClockyardLaserGallery LaserGallery=>laserGallery;
        void TickLaserGallery()
        {
            if(!linkedMap||Clock==null||CameraRig==null)return;
            if(!laserGallery){laserGallery=gameObject.AddComponent<ClockyardLaserGallery>();laserGallery.Initialize(this);}
            laserGallery.Tick();
        }
        internal bool ReceiveLaserGalleryHit(Vector3 point,Vector3 pushDirection)
        {
            if(!CanAct()||PlayerLaunchActive||PlayerReceivingActive||localTime<laserRecoveryUntil||localTime<invulnerableUntil)return false;
            bool hit=ReceiveEnemyHit(null,point,false);
            if(hit)
            {
                // Front/back contact returns along the approach; side contact follows the moving clapper.
                // The striking metal has stopped at true contact. Only this CC motion moves the player.
                // A real wall truncates the impulse; blocked distance is consumed, never stored for a later teleport.
                if(!Rules.Dead)bossLaunch.Begin(localTime,pushDirection.normalized,1.10f,.32f,.18f);
                // Keep complete native receiving plus a readable two-beat escape window.
                float duration=fullBodyMotion!=null?fullBodyMotion.ReceivingDuration:.65f;
                float twoBeats=Clock!=null&&Clock.CurrentBeat>=0?(float)(Clock.Track.BeatTime(Clock.CurrentBeat+2)-Clock.Track.BeatTime(Clock.CurrentBeat)):1.2f;
                laserRecoveryUntil=localTime+Mathf.Max(.65f,duration)+Mathf.Max(.35f,twoBeats);
                invulnerableUntil=Mathf.Max(invulnerableUntil,laserRecoveryUntil);
                Feedback="";GameplayEvent?.Invoke("LaserGalleryHit"); // Compatibility event now means an actual mechanical clapper hit.
            }
            return hit;
        }
        internal void LaserGalleryCue(Vector3 origin){audioSystem?.KnockAt(origin);}
        internal void ResetLaserGalleryRecovery(){laserRecoveryUntil=-100;}
    }
}
