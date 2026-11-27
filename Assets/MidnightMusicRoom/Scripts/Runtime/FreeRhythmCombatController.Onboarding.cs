using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        public bool guidedLessonsEnabled = true;
        [Min(4)] public float lessonIntroBeats = 6;
        [Min(4)] public float teachingDropCameraBeats = 12;
        public int GuidedLessonStage { get; private set; }
        public int LessonDirectionMask => lessonDirectionMask;
        public int LessonTimingStreak => lessonStreak;
        public bool GuidedLessonsActive => EntranceTutorialConfigured && guidedLessonsEnabled;
        public bool OnboardingAbilitiesUnlocked => !GuidedLessonsActive || GuidedLessonStage >= 3;
        public bool TutorialWorldFrozen => HasStarted && GuidedLessonsActive && GuidedLessonStage == 0;
        public float LessonIntroProgress => Mathf.Clamp01((float)(Clock.AudioElapsed / Math.Max(.1, musicTrack.Interval(0) * lessonIntroBeats)));
        readonly HashSet<long> lessonAttackIds = new HashSet<long>();
        double teachingDropAt = -100; bool teachingDropShown;
        public float TeachingDropProgress => teachingDropAt < 0 ? 1 : Mathf.Clamp01((float)((Clock.AudioElapsed - teachingDropAt) / (musicTrack.Interval(Clock.CurrentBeat) * teachingDropCameraBeats)));
        public bool TeachingDropCameraActive => HasStarted && teachingDropAt >= 0 && TeachingDropProgress < 1;
        public bool TutorialCameraActive => HasStarted && GuidedLessonsActive && (GuidedLessonStage == 0 || TeachingDropCameraActive);
        int lessonDirectionMask, lessonStreak, lessonLastAttemptBeat;
        bool lessonComboLearned; int lessonHeavyHitBaseline;
        public bool LessonComboLearned => lessonComboLearned;
        readonly float[] lessonTravel = new float[4];
        double lessonEnteredAt, lessonSucceededAt = -100, lessonInputAt = -100;
        bool lessonInputOnBeat;
        LessonCameraPullback lessonCamera;

        void ResetGuidedLessons()
        {
            teachingDropAt = -100; teachingDropShown = false; lessonAttackIds.Clear();
            GuidedLessonStage = GuidedLessonsActive ? 0 : 4;
            lessonDirectionMask = lessonStreak = 0; lessonComboLearned=false;lessonHeavyHitBaseline=0; lessonLastAttemptBeat = int.MinValue;
            Array.Clear(lessonTravel, 0, lessonTravel.Length);
            lessonEnteredAt = 0; lessonSucceededAt = lessonInputAt = -100; lessonInputOnBeat = false;
            if (lessonCamera == null) lessonCamera = CameraRig.gameObject.AddComponent<LessonCameraPullback>();
            lessonCamera.Bind(this, girlVisual, girlRenderers);
        }

        void TickGuidedLessons(Keyboard keyboard)
        {
            if (!HasStarted || !GuidedLessonsActive || Paused) return;
            if (GuidedLessonStage == 0 && LessonIntroProgress >= 1) EnterLesson(1);
            if (GuidedLessonStage == 2)
            {
                if (lessonStreak >= 3 && Clock.AudioElapsed - lessonSucceededAt >= .5 && ActiveAttack == null && !Attacks.HasBuffered)
                {
                    EnterLesson(3);
                    // Crossing the small trigger during the movement exercise must not strand the wave.
                    if (PlayerPosition.z > 2.8f) encounter?.TryStartMappedWave(CrossGuardMotionClock.FromClock(Clock, localTime));
                }
                // Input comes through the normal O route while movement and music continue.
            }
            if (GuidedLessonStage == 3)
            {
                if(referenceGroundCombat&&!lessonComboLearned&&FinisherCount>0)
                {lessonComboLearned=true;lessonHeavyHitBaseline=PoweredHeavyHitCount;GameplayEvent?.Invoke("LessonFinisherLearned");}
                bool learned=referenceGroundCombat?lessonComboLearned&&PoweredHeavyHitCount>lessonHeavyHitBaseline:PoweredHeavyHitCount>0;
                // A fully cleared teaching wave must not strand a successful player at a locked door.
                if(learned||(tutorialLead!=null&&tutorialPartner!=null&&!tutorialLead.IsAlive&&!tutorialPartner.IsAlive))EnterLesson(4);
            }
        }

        void BeginTeachingDropCamera()
        {
            if (!GuidedLessonsActive || teachingDropShown || entranceTutorial == null || !entranceTutorial.Active) return;
            teachingDropShown = true; teachingDropAt = Clock.AudioElapsed;
            ClearGrooveIntent(); CancelAttackPipeline();
            GameplayEvent?.Invoke("TeachingDropCamera");
        }

        void EnterLesson(int stage)
        {
            if (stage != 3) lessonSucceededAt = Clock.AudioElapsed;
            lessonEnteredAt = Clock.AudioElapsed;
            GuidedLessonStage = stage;
            if (stage == 2) ClearGrooveIntent();
            GameplayEvent?.Invoke(stage == 1 ? "LessonMovement" : stage == 2 ? "LessonRhythm" : stage == 3 ? "LessonCombat" : "LessonComplete");
        }

        void ObserveLessonMovement(Vector2 input, Vector3 before)
        {
            if (!GuidedLessonsActive || GuidedLessonStage != 1) return;
            Vector3 delta = PlayerPosition - before; delta.y = 0;
            Quaternion yaw = Quaternion.Euler(0, cameraYaw, 0);
            float forward = Vector3.Dot(delta, yaw * Vector3.forward);
            float right = Vector3.Dot(delta, yaw * Vector3.right);
            if (input.y > .1f) lessonTravel[0] += Mathf.Max(0, forward);
            if (input.x < -.1f) lessonTravel[1] += Mathf.Max(0, -right);
            if (input.y < -.1f) lessonTravel[2] += Mathf.Max(0, -forward);
            if (input.x > .1f) lessonTravel[3] += Mathf.Max(0, right);
            for (int i = 0; i < 4; i++) if (lessonTravel[i] >= .45f) lessonDirectionMask |= 1 << i;
            if (lessonDirectionMask == 15) EnterLesson(2);
        }

        bool TryConsumeLessonAttack(RhythmAttackKind kind, out bool accepted)
        {
            accepted = false;
            if (!GuidedLessonsActive || GuidedLessonStage >= 3) return false;
            if (!HasStarted || Paused || GuidedLessonStage != 2 || kind != RhythmAttackKind.Light ||
                Clock.AudioElapsed - lessonEnteredAt < .80 || lessonStreak >= 3) return true;
            int beat = Clock.NearestBeat(out double error);
            if (beat == lessonLastAttemptBeat) return true;
            lessonLastAttemptBeat = beat; lessonInputAt = Clock.AudioElapsed;
            lessonInputOnBeat = Math.Abs(error) <= musicTrack.timingWindowSeconds;
            lessonStreak = lessonInputOnBeat ? lessonStreak + 1 : 0;
            if (lessonInputOnBeat)
            {
                audioSystem.Hit(true, Math.Abs(error) <= .06);
                if (lessonStreak == 3) lessonSucceededAt = Clock.AudioElapsed;
            }
            // The same native light sequence animates the practice. Contacts are tagged so
            // empty practice swings cannot spend charge, count as misses, or damage actors.
            double songTime = Math.Max(actionClockCursor, Clock.AudioElapsed);
            var request = Attacks.Request(RhythmAttackKind.Light, songTime); actionClockCursor = songTime;
            ProcessAttackEvents(request.Events);
            if(request.Accepted)hud?.ReportAcceptedAttack(request.RequestedPlan,request.Buffered);
            GameplayEvent?.Invoke(lessonInputOnBeat ? "LessonTimingHit" : "LessonTimingMiss");
            accepted = lessonInputOnBeat;
            return true;
        }

        void PopulateGuidedLessonSnapshot(FreeCombatHudSnapshot value)
        {
            value.LessonStage = !HasStarted || !GuidedLessonsActive ? -1 : GuidedLessonStage;
            value.LessonDirectionMask = lessonDirectionMask;
            value.LessonIntroProgress = LessonIntroProgress;
            value.LessonEnteredAt = lessonEnteredAt;
            value.LessonSucceededAt = lessonSucceededAt;
            value.LessonInputAt = lessonInputAt; value.LessonInputOnBeat = lessonInputOnBeat;
            value.LessonShowTiming = GuidedLessonStage == 2;
            value.LessonTitle = value.LessonInstruction = value.LessonKey = "";
            value.LessonProgress = 0; value.LessonGoal = 4;
            if (GuidedLessonStage == 1)
            {
                value.LessonTitle = "Move"; value.LessonKey = "W A S D";
                value.LessonInstruction = "Take a few steps\nin each direction.";
                for (int i = 0; i < 4; i++) if ((lessonDirectionMask & (1 << i)) != 0) value.LessonProgress++;
            }
            else if (GuidedLessonStage == 2)
            {
                value.LessonTitle = "Rhythm"; value.LessonKey = "O";
                value.LessonInstruction = "Press O as light meets the star.\nStay on beat three times in a row.";
                value.LessonProgress = lessonStreak; value.LessonGoal = 3;
            }
            else if (GuidedLessonStage == 3)
            {
                if(referenceGroundCombat)
                {
                    value.LessonTitle=lessonComboLearned?"Heavy Attack":"Finish the Phrase";
                    value.LessonKey=lessonComboLearned?"P":"O";
                    value.LessonInstruction=lessonComboLearned?"P takes two beats.\nLand a heavy attack on a puppet.":BeatHitPending?"Press O when the rings meet.\nAdd the final energy strike!":"Land O - O - O on a puppet.\nThen follow the closing rings.";
                    value.LessonProgress=lessonComboLearned?1:0;value.LessonGoal=2;return;
                }
                value.LessonTitle = HeavyChargeReady ? "Ready" : "Charge";
                value.LessonKey = HeavyChargeReady ? "P" : "O";
                value.LessonInstruction = HeavyChargeReady ? "Press P to spend the full ring\nand unleash a heavy kick." : "Land 4 on-beat O hits.\nThe full ring unlocks one P.";
                value.LessonProgress = LightChargePips;
            }
        }
    }
}
