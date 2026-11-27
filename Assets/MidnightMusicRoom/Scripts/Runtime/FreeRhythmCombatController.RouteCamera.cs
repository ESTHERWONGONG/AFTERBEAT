using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        bool routeCameraOwned, stairEstablishSeen, stairEstablishConsumed;
        float routeSavedYaw, routeSavedPitch;
        double stairEstablishAt;
        int routeCameraMode;
        public bool RouteCameraOwnsLook => routeCameraOwned && routeCameraMode != 2;
        public string RouteCameraState => routeCameraMode == 1 ? "E_Establishing" : routeCameraMode == 2 ? "E_RearRaised" : routeCameraMode == 3 ? "F_FixedDescending" : "Normal";
        public double StairEstablishElapsed => Clock == null || !stairEstablishSeen ? 0 : stairEstablishConsumed ? 2.4 : System.Math.Max(0, Clock.AudioElapsed - stairEstablishAt);

        // The F staircase's collision treads stay discrete. Only its camera follows this slope.
        public static float DescendingCameraFloor(float worldX)
        {
            float start = ClockyardOrigin.x + ClockyardRouteGeometry.StairStartCell * ChoirCell;
            float end = ClockyardOrigin.x + ClockyardRouteGeometry.StairEndCell * ChoirCell;
            return ClockyardOrigin.y - Mathf.InverseLerp(start, end, worldX) * ClockyardRouteGeometry.LowerDrop;
        }

        void ResetRouteCameraPresentation(bool forgetIntroduction)
        {
            routeCameraOwned = false; routeCameraMode = 0;
            if (forgetIntroduction) { stairEstablishSeen = stairEstablishConsumed = false; stairEstablishAt = 0; }
            // A checkpoint restart begins a new DSP clock; the already-seen shot belongs to the run,
            // not its old song timestamp. Even an interrupted first viewing is not replayed on retry.
            else if (stairEstablishSeen) stairEstablishConsumed = true;
            CameraRig?.ResetRoutePresentation();
        }

        void PrepareRouteCamera()
        {
            if (Paused) return;
            int requested = 0;
            bool available = HasStarted && linkedMap != null && Rules != null && !Rules.Dead && !Rules.Won &&
                OnboardingAbilitiesUnlocked && Section != ClockyardSection.EntranceBattle &&
                !StoryIntroActive && !TutorialCameraActive && !TutorialTransitionActive && !BossEntryTransitionActive;
            Vector3 p = PlayerPosition;
            if (available)
            {
                // Hysteresis prevents strafe/edge contact from repeatedly switching the camera.
                float margin = routeCameraMode == 1 || routeCameraMode == 2 ? .35f : 0;
                bool inE = p.x >= 5.2f - margin && p.x < 27.9f + margin &&
                    p.z >= 45.0f - margin && p.z <= 49.8f + margin;
                float fMargin = routeCameraMode == 3 ? .35f : 0;
                bool inF = p.x >= 35.0f - fMargin && p.x <= 47.0f + fMargin &&
                    p.z >= 51.3f - fMargin && p.z <= 55.5f + fMargin;
                if (inE)
                {
                    if (!stairEstablishSeen)
                    {
                        stairEstablishSeen = true;
                        // A later checkpoint/entry from the arena must not replay an old entrance shot.
                        stairEstablishAt = Clock.AudioElapsed - (p.x > 9.5f ? 2.4 : 0);
                    }
                    requested = StairEstablishElapsed < 2.4 ? 1 : 2;
                }
                else if (inF) requested = 3;
            }
            if (requested != 0 && !routeCameraOwned)
            {
                routeSavedYaw = cameraYaw; routeSavedPitch = cameraPitch;
                routeCameraOwned = true;
            }
            else if (requested == 0 && routeCameraOwned)
            {
                routeCameraOwned = false;
                SetCameraAngles(routeSavedYaw, routeSavedPitch, true);
                ignoreMouseDeltaFrames = 2;
            }
            bool enteringRearView = requested == 2 && routeCameraMode != 2;
            routeCameraMode = requested;
            if (routeCameraOwned && (RouteCameraOwnsLook || enteringRearView))
            {
                // Input has one stable axis even while the establishing shot is looking diagonally.
                cameraYaw = cameraYawTarget = 90;
                cameraPitch = cameraPitchTarget = routeCameraMode == 3 ? 22 : Mathf.Clamp(Mathf.Atan2(CameraRig.height-CameraRig.lookHeight,Mathf.Max(.1f,CameraRig.distance+CameraRig.lookAhead))*Mathf.Rad2Deg,10,30);
                cameraYawVelocity = cameraPitchVelocity = 0;
                CameraRig.SetOrbitAngles(cameraYaw, cameraPitch);
            }
        }

        void UpdateRouteCameraPose()
        {
            if (CameraRig != null)
                CameraRig.SetRoutePresentation(routeCameraMode, PlayerPosition, cameraYaw, cameraPitch, Mathf.Clamp01((float)(StairEstablishElapsed/2.4)));
        }
    }
}
