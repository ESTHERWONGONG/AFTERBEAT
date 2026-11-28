using System;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        [Tooltip("Two weak cymbal puppets teach combat outside the first church door.")]
        public bool entranceTutorialEnabled = true;
        public bool EntranceTutorialConfigured => useClockyardEnvironment && entranceTutorialEnabled;
        public EntranceCombatTutorial EntranceTutorial => entranceTutorial;
        EntranceCombatTutorial entranceTutorial;
        FreeEnemy tutorialLead, tutorialPartner, routeElite, routeBoss;

        // Fixed, separated arrivals in the clear centre of the existing [-6,6] × [-6,12] courtyard.
        public static readonly Vector3 TutorialLandingA = new Vector3(-1.2f, 0, 6f);
        public static readonly Vector3 TutorialLandingB = new Vector3(1.2f, 0, 7.2f);

        void InitializeEntranceTutorial()
        {
            if (!EntranceTutorialConfigured || tutorialLead == null || tutorialPartner == null) return;
            entranceTutorial = new EntranceCombatTutorial(this, tutorialLead, tutorialPartner,
                (id, line, now) => GuidedLessonsActive || (hud != null && hud.ShowTutorialMessage(id, line, now)));
            encounter.Landed += TutorialEnemyLanded;
            encounter.TriggeredEvent += BeginTeachingDropCamera;
        }

        void ResetEntranceTutorial()
        {
            if (entranceTutorial == null || encounter == null) return;
            entranceTutorial.Reset();
            var slots = new List<Vector3?>(enemies.Count);
            foreach (var enemy in enemies)
            {
                bool teaching = entranceTutorial.Owns(enemy);
                PrepareRouteActor(enemy, teaching, teaching ? 12 : RouteEnemyHealth(enemy));
                slots.Add(ReferenceEquals(enemy, tutorialLead) ? TutorialLandingA :
                    ReferenceEquals(enemy, tutorialPartner) ? TutorialLandingB : (Vector3?)null);
            }
            encounter.SetMappedWave(
                new Bounds(new Vector3(0, 0, 2.1f), new Vector3(4.8f, 2, 1.4f)),
                ClockyardCourtyardLayout.ApproachBounds, slots);
        }

        void TutorialEnemyLanded(FreeEnemy enemy)
        {
            if (entranceTutorial == null || !entranceTutorial.Active || !entranceTutorial.Owns(enemy)) return;
            // Four safe beats for the first puppet; the partner enters its attack phrase two beats later.
            enemy.NextAttackBeat = Math.Max(enemy.NextAttackBeat,
                Clock.CurrentBeat + (entranceTutorial.IsSecond(enemy) ? 6 : 4));
        }

        bool IsTeachingEnemy(FreeEnemy enemy) => entranceTutorial != null && entranceTutorial.Active && entranceTutorial.Owns(enemy);
        int TutorialAttackInterval(FreeEnemy enemy) => IsTeachingEnemy(enemy) ? 8 : 4;

        void RecordTutorialContact(FreeEnemy enemy)
        {
            if (Clock != null) entranceTutorial?.RecordContact(enemy, Clock.AudioElapsed);
        }

        void PopulateTutorialSnapshot(FreeCombatHudSnapshot value)
        {
            value.TutorialActive = value.TutorialEnemyNear = false;
            value.TutorialContactResult = 0; value.TutorialContactAt = -100;
            entranceTutorial?.Populate(value);
            PopulateGuidedLessonSnapshot(value);
        }

        void PrepareRouteActor(FreeEnemy enemy, bool selected, int maxHealth)
        {
            ResetPerformanceActor(enemy);
            enemy.MaxHealth = Mathf.Max(1, maxHealth);
            enemy.Health = selected ? enemy.MaxHealth : 0;
            enemy.Telegraphing = false; enemy.ResolveBeat = -1;
            enemy.PhraseStep=0;enemy.HeavyStrike=false;enemy.TelegraphStartBeat=-1;enemy.ChargeInterruptions=0;
            enemy.SwingAt = enemy.HurtAt = enemy.DefeatedAt = -100;
            enemy.StaggerUntil = -100; enemy.ResetPush(); enemy.DefeatDelay = 0;
            enemy.HeavyReaction = enemy.UppercutReaction = false;
            enemy.Slam.Reset(); enemy.BossStartedAt = -100;
            enemy.PuppetMotion?.ResetMotion(); enemy.GuardIdle?.StopAndRestore();
            enemy.NextAttackBeat = Clock.CurrentBeat + 3;
            enemy.Warning.enabled = false; SetEnemyHealth(enemy);
        }

        bool ArmTutorialRouteWave(bool chapel)
        {
            if (entranceTutorial == null || encounter == null) return false;
            entranceTutorial.ClearFeedback();
            var slots = new List<Vector3?>(enemies.Count);
            foreach (var enemy in enemies)
            {
                bool selected = chapel ? ReferenceEquals(enemy, routeBoss) :
                    ReferenceEquals(enemy, tutorialLead) || ReferenceEquals(enemy, routeElite);
                PrepareRouteActor(enemy, selected, RouteEnemyHealth(enemy));
                slots.Add(!selected ? (Vector3?)null : chapel ? MapPoint(16, 10) :
                    ClockyardBeatStairRoute.GuardPoint(ReferenceEquals(enemy, tutorialLead)));
            }
            var trigger = chapel ? new Bounds(MapPoint(11.7f, 10), new Vector3(3, 3, 5.4f)) :
                ClockyardBeatStairRoute.ArenaTrigger;
            var arena = chapel ? ClockyardBossHallLayout.FightBounds :
                ClockyardBeatStairRoute.ArenaBounds;
            encounter.SetMappedWave(trigger, arena, slots);
            Physics.SyncTransforms();
            return true;
        }
    }
}
