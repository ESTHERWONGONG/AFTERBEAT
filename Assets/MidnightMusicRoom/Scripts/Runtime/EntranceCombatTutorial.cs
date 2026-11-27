using System;
using UnityEngine;
using Enemy = MidnightMusicRoom.FreeRhythmCombatController.FreeEnemy;

namespace MidnightMusicRoom
{
    /// <summary>Non-blocking entrance lesson; combat authority stays in the existing controller.</summary>
    public sealed class EntranceCombatTutorial
    {
        readonly FreeRhythmCombatController game;
        readonly Enemy first, second;
        readonly Func<string, string, double, bool> showMessage;
        bool introShown;
        public const float ThreeCells = 3.6f;
        public bool EnemyNear { get; private set; }
        public int ContactResult { get; private set; }
        public double ContactAt { get; private set; } = -100;
        public bool IntroShown => introShown;
        public bool Active => game.EntranceTutorialConfigured && game.HasStarted &&
            game.Section == FreeRhythmCombatController.ClockyardSection.EntranceBattle &&
            game.Rules != null && !game.Rules.Dead && !game.Rules.Won;

        public EntranceCombatTutorial(FreeRhythmCombatController game, Enemy first, Enemy second,
                                     Func<string, string, double, bool> showMessage)
        {
            this.game = game; this.first = first; this.second = second; this.showMessage = showMessage;
        }

        public bool Owns(Enemy enemy) => enemy != null && (ReferenceEquals(enemy, first) || ReferenceEquals(enemy, second));
        public bool IsSecond(Enemy enemy) => ReferenceEquals(enemy, second);

        public void Reset()
        {
            introShown = false;
            ClearFeedback();
        }

        public void ClearFeedback()
        {
            EnemyNear = false; ContactResult = 0; ContactAt = -100;
        }

        public void Tick()
        {
            if (!Active) { ClearFeedback(); return; }
            if (game.Paused || game.Clock == null) return;
            double now = game.Clock.AudioElapsed;
            bool reachable = IsWithinWalkableApproach(first) || IsWithinWalkableApproach(second);
            // Preserve the killing blow's response briefly even though its target is now dead.
            EnemyNear = reachable || ContactAt > -50 && now >= ContactAt && now - ContactAt < .38;
            if (!introShown && reachable && showMessage != null)
                introShown = showMessage("tutorial-entrance-approach",
                    "Move close. Press O to strike.\nFollow the glow. Keep time.", now);
        }

        bool IsWithinWalkableApproach(Enemy enemy)
        {
            if (enemy == null || !enemy.IsAlive || game.Encounter == null || !game.Encounter.Triggered) return false;
            var stage = game.Encounter.StageOf(enemy);
            if (stage == FreeDollEncounterDirector.SpawnStage.Waiting) return false;
            Vector3 destination = stage == FreeDollEncounterDirector.SpawnStage.Active ?
                enemy.Root.position : game.Encounter.LandingPoint(enemy);
            Vector3 player = game.PlayerPosition;
            if (!game.HasCombatLineToPoint(destination, enemy.Root)) return false;
            Vector3 delta = destination - player; delta.y = 0;
            float distance = delta.magnitude;
            if (distance > ThreeCells) return false;
            if (distance < .001f) return true;
            // A clear capsule sweep is a traversable path segment, not a through-wall radius.
            // Actor bodies use Ignore Raycast; masonry and furniture still block this test.
            return !Physics.CapsuleCast(player + Vector3.up * .30f, player + Vector3.up * .90f,
                .22f, delta / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public void RecordContact(Enemy target, double songTime)
        {
            if (!Active || game.Paused || double.IsNaN(songTime) || double.IsInfinity(songTime)) return;
            if (target != null && !Owns(target)) return;
            if (target == null && !EnemyNear) return;
            ContactResult = target != null ? 1 : -1;
            ContactAt = songTime;
            EnemyNear = true;
        }

        public void Populate(FreeCombatHudSnapshot snapshot)
        {
            bool showing = Active && !game.Paused && game.Clock != null && game.Clock.CurrentBeat >= 4;
            snapshot.TutorialActive = showing;
            snapshot.TutorialEnemyNear = showing && EnemyNear;
            snapshot.TutorialContactResult = showing ? ContactResult : 0;
            snapshot.TutorialContactAt = showing ? ContactAt : -100;
        }
    }
}
