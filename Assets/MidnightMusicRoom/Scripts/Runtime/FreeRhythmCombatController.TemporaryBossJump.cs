using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        [Header("Temporary playtest shortcut — disable to remove the button")]
        public bool enableTemporaryBossJump = true;
        double temporaryBossJumpReadyAt;
        public int TemporaryBossJumpCount { get; private set; }
        public bool CanUseTemporaryBossJump => enableTemporaryBossJump && linkedMap && encounter != null &&
            EntranceTutorialConfigured && !returningToTitle && !StoryIntroActive &&
            !TutorialCameraActive && !TutorialTransitionActive && !BossEntryTransitionActive &&
            Time.unscaledTimeAsDouble >= temporaryBossJumpReadyAt;

        void InstallTemporaryBossJumpButton()
        {
            if (hud && linkedMap) TemporaryBossJumpButton.Attach(this, hud);
        }

        // Reuse the existing checkpoint restore, wave director and music event path.
        // Starting normally from the title still clears these per-run checkpoint flags.
        public bool JumpToBossForPlaytest()
        {
            if (!CanUseTemporaryBossJump) return false;
            temporaryBossJumpReadyAt = Time.unscaledTimeAsDouble + .75;
            ReleaseMouseCapture();
            ClearRunCheckpoint();
            firstDoorCheckpoint = upperLandingCheckpoint = true;
            upperLandingPoint = new Vector3(51.2f, ClockyardBossHallLayout.FloorY, 53.4f);
            bossEntrySeen = true;
            RestartRun();
            teachingDropShown = true;
            encounter.TryStartMappedWave(CrossGuardMotionClock.FromClock(Clock, localTime));
            UpdateScriptedCameraPriority();
            RenderHud();
            TemporaryBossJumpCount++;
            return true;
        }
    }
}
