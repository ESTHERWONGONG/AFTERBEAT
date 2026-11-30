using UnityEngine;
using UnityEngine.InputSystem;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        [Header("Temporary playtest shortcut — press 1; disable to remove the hotkey")]
        public bool enableTemporaryBossJump = true;
        double temporaryBossJumpReadyAt;
        public int TemporaryBossJumpCount { get; private set; }
        public bool CanUseTemporaryBossJump => enableTemporaryBossJump && linkedMap && encounter != null &&
            EntranceTutorialConfigured && !returningToTitle && !StoryIntroActive &&
            !TutorialCameraActive && !TutorialTransitionActive && !BossEntryTransitionActive &&
            Time.unscaledTimeAsDouble >= temporaryBossJumpReadyAt;

        bool ReadTemporaryBossJump(Keyboard keyboard)
        {
            // Edge-triggered, using the same focus-gated keyboard as all gameplay input.
            // No HUD control is created; keep the existing reset/wave/music handoff.
            if (keyboard == null || !keyboard.digit1Key.wasPressedThisFrame ||
                (hud && hud.MenuPage == "Guide")) return false;
            return JumpToBossForPlaytest();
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
