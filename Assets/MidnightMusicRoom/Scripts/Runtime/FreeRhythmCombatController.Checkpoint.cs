using MidnightMusicRoom.Core;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        // Per-run memory only. A new title-screen Start deliberately begins a fresh lesson.
        bool firstDoorCheckpoint, upperLandingCheckpoint;
        Vector3 upperLandingPoint;
        public int CurrentCheckpointIndex => upperLandingCheckpoint?2:firstDoorCheckpoint?1:0;
        public Vector3 LatestCheckpointPosition => upperLandingCheckpoint?upperLandingPoint:FirstDoorCheckpointPosition;
        public bool FirstDoorCheckpointUnlocked => firstDoorCheckpoint;
        public static Vector3 FirstDoorCheckpointPosition => new Vector3(0,ClockyardOrigin.y,14.6f);
        public int CheckpointRespawnCount { get; private set; }

        void ClearRunCheckpoint()
        {
            ClearBossEntryMemory();
            firstDoorCheckpoint=upperLandingCheckpoint=false;
            upperLandingPoint=Vector3.zero;
            CheckpointRespawnCount=0;
        }

        void CaptureFirstDoorCheckpoint()
        {
            if(firstDoorCheckpoint || !EntranceTutorialConfigured || linkedMap==null ||
                Section!=ClockyardSection.LampCloister || !TutorialTransitionComplete)return;
            firstDoorCheckpoint=true;
            GameplayEvent?.Invoke("CheckpointUnlocked");
        }

        // The map owns its new L-turn/stair coordinates and calls this only inside its safe bounds.
        internal void CaptureUpperLandingCheckpoint(Vector3 safeGroundPoint)
        {
            if(upperLandingCheckpoint || !firstDoorCheckpoint || linkedMap==null || Rules==null ||
                Rules.Dead || Rules.Won || RunDefeatedCount<PreBossEnemyCount)return;
            upperLandingCheckpoint=true;
            upperLandingPoint=safeGroundPoint;
            GameplayEvent?.Invoke("CheckpointUnlocked");
        }

        bool RestoreFirstDoorCheckpoint()
        {
            if(!firstDoorCheckpoint || !EntranceTutorialConfigured || linkedMap==null || encounter==null)return false;
            // RestartRun already resets HP, attack buffers, time and audio from sample zero.
            // Replace only the spawn / lesson / wave after that normal reset, before another frame runs.
            GuidedLessonStage=4;
            bool insideChapel = upperLandingCheckpoint && upperLandingPoint.x > 50.16f;
            Section=insideChapel?ClockyardSection.Chapel:ClockyardSection.LampCloister;
            TutorialTransitionActive=false;
            TutorialTransitionComplete=true;
            TutorialTransitionCount=1;
            entranceTutorial?.ClearFeedback();
            ArmMappedWave(insideChapel);
            if (upperLandingCheckpoint && !insideChapel)
            {
                // R2 is outside the still-closed door. Cleared guards stay cleared;
                // the Boss wave is armed only after the normal SPACE door handoff.
                foreach (var enemy in enemies)
                { enemy.Health=0; enemy.Body.enabled=false; enemy.Root.gameObject.SetActive(false); SetEnemyHealth(enemy); }
            }
            RunDefeatedCount=upperLandingCheckpoint?PreBossEnemyCount:TutorialEnemyCount; // Completed teaching/guards stay credited; only the remaining wave is re-armed.
            chapelDoorRequested=insideChapel;
            entryDoor?.Update(true,-1);
            chapelDoor?.Update(insideChapel,-1);
            sideDoor?.Update(false,-1);
            Vector3 point=LatestCheckpointPosition;
            point.y=RouteGroundHeight(point);
            Teleport(body,point+Vector3.up*body.skinWidth);
            facing=upperLandingCheckpoint?Vector3.right:Vector3.forward;
            PlayerRoot.rotation=Quaternion.LookRotation(facing);
            cameraYaw=cameraYawTarget=upperLandingCheckpoint?90:0;
            GroundAnchor.position=point;
            CameraRig.ResetView(upperLandingCheckpoint?new Cell(1,0):new Cell(0,1));
            CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
            PrepareRouteCamera(); UpdateRouteCameraPose(); CameraRig.SnapRoutePresentation();
            CheckpointRespawnCount++;
            GameplayEvent?.Invoke("CheckpointRestored");
            return true;
        }
    }
}
