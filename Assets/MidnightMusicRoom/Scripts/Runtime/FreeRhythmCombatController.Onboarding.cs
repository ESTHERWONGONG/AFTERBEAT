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
        // Keep the established route contracts: 0 intro, 1 movement, 3 combat, 4 complete.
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
        int lessonDirectionMask, lessonStreak, lessonCombatStep;
        bool lessonComboLearned, lessonRhythmLearned;
        int lessonDefencePart, lessonDodgeBeat=-1;
        FreeEnemy lessonDodgeTarget;
        public bool LessonComboLearned => lessonComboLearned;
        public int LessonDefencePart => lessonDefencePart;
        public bool TutorialDodgeExercise => GuidedLessonsActive && GuidedLessonStage==3 && lessonCombatStep==2 && lessonDefencePart==1;
        public int TutorialStep => GuidedLessonStage == 1 ? 1 : GuidedLessonStage == 3 ? lessonCombatStep + 2 : GuidedLessonStage >= 4 ? 6 : 0;
        public bool CarpetMovementRestricted => HasStarted && GuidedLessonsActive && GuidedLessonStage <= 1;
        public Bounds MovementLessonBounds { get; private set; }
        readonly float[] lessonTravel = new float[4];
        double lessonEnteredAt, lessonSucceededAt = -100, lessonInputAt = -100, lessonAdvanceAt = -100;
        bool lessonInputOnBeat;
        LessonCameraPullback lessonCamera;

        void ResetGuidedLessons()
        {
            teachingDropAt = -100; teachingDropShown = false; lessonAttackIds.Clear();
            GuidedLessonStage = GuidedLessonsActive ? 0 : 4;
            lessonDirectionMask = lessonStreak = lessonCombatStep = lessonDefencePart = 0;
            lessonComboLearned=lessonRhythmLearned=false;lessonDodgeBeat=-1;lessonDodgeTarget=null;
            Array.Clear(lessonTravel, 0, lessonTravel.Length);
            lessonEnteredAt = 0; lessonAdvanceAt = lessonSucceededAt = lessonInputAt = -100; lessonInputOnBeat = false;
            // Conservative fallback lies entirely on the opening runner; replace with its real bounds when loaded.
            MovementLessonBounds = new Bounds(new Vector3(0,0,-7.2f),new Vector3(2.2f,4,14.4f));
            if (lessonCamera == null) lessonCamera = CameraRig.gameObject.AddComponent<LessonCameraPullback>();
            lessonCamera.Bind(this, girlVisual, girlRenderers);
            DoorInteractionPresentation.Attach(this,hud);
        }

        void TickGuidedLessons(Keyboard keyboard)
        {
            if (!HasStarted || !GuidedLessonsActive || Paused) return;
            if (GuidedLessonStage == 0 && LessonIntroProgress >= 1) EnterLesson(1);
            if (GuidedLessonStage == 3 && lessonAdvanceAt >= 0 && Clock.AudioElapsed >= lessonAdvanceAt && ActiveAttack == null && !Attacks.HasBuffered && !BeatHitPending)
            {
                lessonCombatStep++; lessonAdvanceAt = -100; lessonEnteredAt = Clock.AudioElapsed;
                // One actor demonstrates one task. Give the new prompt time to settle before its first tell.
                if(tutorialLead!=null)
                {
                    tutorialLead.PhraseStep=0;
                    tutorialLead.NextAttackBeat=Math.Max(tutorialLead.NextAttackBeat,Clock.CurrentBeat+3);
                }
                GameplayEvent?.Invoke("TutorialAttackStep");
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
            lessonSucceededAt = Clock.AudioElapsed; lessonEnteredAt = Clock.AudioElapsed;
            GuidedLessonStage = stage;
            if (stage == 3)
            {
                lessonCombatStep = 0; lessonAdvanceAt = -100; ClearGrooveIntent();
                if (PlayerPosition.z > 2.8f) encounter?.TryStartMappedWave(CrossGuardMotionClock.FromClock(Clock,localTime));
            }
            GameplayEvent?.Invoke(stage == 1 ? "LessonMovement" : stage == 3 ? "LessonCombat" : "LessonComplete");
        }

        void ObserveLessonMovement(Vector2 input, Vector3 before)
        {
            if (!GuidedLessonsActive || GuidedLessonStage != 1) return;
            Vector3 delta = PlayerPosition - before; delta.y = 0;
            Vector3 forward = CameraSpaceDirection(Vector2.up), right = CameraSpaceDirection(Vector2.right);
            if (input.y > .1f) lessonTravel[0] += Mathf.Max(0,Vector3.Dot(delta,forward));
            if (input.x < -.1f) lessonTravel[1] += Mathf.Max(0,-Vector3.Dot(delta,right));
            if (input.y < -.1f) lessonTravel[2] += Mathf.Max(0,-Vector3.Dot(delta,forward));
            if (input.x > .1f) lessonTravel[3] += Mathf.Max(0,Vector3.Dot(delta,right));
            for (int i = 0; i < 4; i++) if (lessonTravel[i] >= .45f) lessonDirectionMask |= 1 << i;
            if (lessonDirectionMask == 15) EnterLesson(3);
        }

        Vector3 ClampLessonTravel(Vector3 travel)
        {
            if (!CarpetMovementRestricted) return travel;
            // Use the actual visible runner closest to the original spawn. No extra collider remains after the lesson.
            var art = GameObject.Find("Clockyard_FreeCombat_Art/01_StaticArchitecture");
            if (art)
                foreach (Transform child in art.transform)
                    if (child.name == "Tripo_WovenRunner" && child.position.z < 0)
                    {
                        var renderers = child.GetComponentsInChildren<Renderer>(true);
                        if (renderers.Length > 0)
                        {
                            Bounds b = renderers[0].bounds;
                            for (int i=1;i<renderers.Length;i++) b.Encapsulate(renderers[i].bounds);
                            if (b.size.x > 1 && b.size.z > 2) MovementLessonBounds = b;
                        }
                        break;
                    }
            float inset = body.radius + body.skinWidth + .03f;
            var bnd = MovementLessonBounds; var next = PlayerPosition + travel;
            next.x = Mathf.Clamp(next.x,bnd.min.x+inset,bnd.max.x-inset);
            next.z = Mathf.Clamp(next.z,bnd.min.z+inset,bnd.max.z-inset);
            return new Vector3(next.x-PlayerPosition.x,travel.y,next.z-PlayerPosition.z);
        }

        bool TryConsumeLessonAttack(RhythmAttackKind kind, out bool accepted)
        {
            accepted=false;
            return GuidedLessonsActive && GuidedLessonStage < 3;
        }

        // The one teaching actor cannot disappear before the requested four exercises are learned.
        // Damage, hit reactions and grading are unchanged for every later encounter.
        int TutorialHealthFloor(FreeEnemy target) => GuidedLessonsActive && GuidedLessonStage == 3 && IsTeachingEnemy(target) ? 1 : 0;
        void ObserveTutorialAttack(FreeEnemy target,RhythmAttackPlan plan)
        {
            if (!GuidedLessonsActive || GuidedLessonStage != 3 || !IsTeachingEnemy(target) || lessonAdvanceAt >= 0) return;
            lessonInputAt=Clock.AudioElapsed; lessonInputOnBeat=plan.OnBeat;
            if(lessonCombatStep==3)
            {
                // Rhythm is a reward to discover, not a compulsory frame-perfect exam.
                if(plan.Kind==RhythmAttackKind.Light && plan.OnBeat)lessonRhythmLearned=true;
                TryFinishRhythmLesson();return;
            }
            bool success=lessonCombatStep==0?plan.Kind==RhythmAttackKind.Light:
                lessonCombatStep==1&&plan.Kind==RhythmAttackKind.Heavy;
            if(!success)return;
            lessonSucceededAt=Clock.AudioElapsed;lessonAdvanceAt=Clock.AudioElapsed+.45;
        }
        void ObserveTutorialCombo(FreeEnemy target)
        {
            if (!GuidedLessonsActive || GuidedLessonStage != 3 || !IsTeachingEnemy(target) || lessonCombatStep != 3 || lessonAdvanceAt >= 0) return;
            lessonComboLearned=true;GameplayEvent?.Invoke("LessonComboLearned");TryFinishRhythmLesson();
        }

        void TryFinishRhythmLesson()
        {
            if(!lessonComboLearned||!lessonRhythmLearned)return;
            lessonStreak=1;EnterLesson(4);
        }

        bool TutorialPractice(FreeEnemy enemy) => GuidedLessonsActive && GuidedLessonStage==3 && IsTeachingEnemy(enemy);
        bool PrepareTutorialStrike(FreeEnemy enemy,int beat)
        {
            if(!TutorialPractice(enemy))return true;
            // No unsolicited attacks while learning O, P or the musical phrase.
            if(lessonCombatStep!=2||lessonAdvanceAt>=0)return false;
            enemy.PhraseStep=lessonDefencePart==0?0:1;
            return true;
        }
        void CaptureTutorialDodge()
        {
            lessonDodgeTarget=null;lessonDodgeBeat=-1;
            if(!TutorialDodgeExercise||tutorialLead==null||!tutorialLead.Telegraphing||!EnemyStrikeContainsPlayer(tutorialLead))return;
            double remaining=SongAt(tutorialLead.ResolveBeat)-Clock.AudioElapsed;
            if(remaining<-.02||remaining>.36)return;
            lessonDodgeTarget=tutorialLead;lessonDodgeBeat=tutorialLead.ResolveBeat;
        }
        void ObserveTutorialStrike(FreeEnemy enemy,int beat,bool guarded)
        {
            if(!TutorialPractice(enemy)||lessonCombatStep!=2||lessonAdvanceAt>=0)return;
            if(lessonDefencePart==0&&guarded)
            {
                lessonDefencePart=1;lessonSucceededAt=lessonEnteredAt=Clock.AudioElapsed;
                enemy.NextAttackBeat=Math.Max(enemy.NextAttackBeat,beat+4);
                GameplayEvent?.Invoke("TutorialGuardLearned");
            }
            else if(lessonDefencePart==1&&enemy==lessonDodgeTarget&&beat==lessonDodgeBeat&&localTime<invulnerableUntil)
            {
                lessonDefencePart=2;lessonSucceededAt=Clock.AudioElapsed;lessonAdvanceAt=Clock.AudioElapsed+.65;
                GameplayEvent?.Invoke("TutorialDodgeLearned");
            }
            lessonDodgeTarget=null;lessonDodgeBeat=-1;
        }

        void PopulateGuidedLessonSnapshot(FreeCombatHudSnapshot value)
        {
            value.LessonStage = !HasStarted || !GuidedLessonsActive ? -1 : GuidedLessonStage;
            value.LessonStep = !HasStarted || !GuidedLessonsActive ? -1 : TutorialStep;
            if (TeachingDropCameraActive) value.LessonStep=0;
            value.LessonDirectionMask=lessonDirectionMask;value.LessonIntroProgress=LessonIntroProgress;
            value.LessonEnteredAt=lessonEnteredAt;value.LessonSucceededAt=lessonSucceededAt;
            value.LessonInputAt=lessonInputAt;value.LessonInputOnBeat=lessonInputOnBeat;
            value.LessonShowTiming=GuidedLessonStage==3&&lessonCombatStep==3;
            value.LessonTitle=value.LessonInstruction=value.LessonKey="";
            value.LessonProgress=lessonAdvanceAt>=0?1:0;value.LessonGoal=1;
            if (GuidedLessonStage==1)
            {
                value.LessonTitle="Move";value.LessonKey="W A S D";value.LessonInstruction="Walk on the carpet.";value.LessonGoal=4;value.LessonProgress=0;
                for(int i=0;i<4;i++)if((lessonDirectionMask&(1<<i))!=0)value.LessonProgress++;
            }
            else if(GuidedLessonStage==3)
            {
                if(lessonCombatStep==0){value.LessonTitle="Light attack";value.LessonKey="O";value.LessonInstruction=encounter!=null&&!encounter.Triggered?"Follow the carpet to your foe.":"Land one hit.";}
                else if(lessonCombatStep==1){value.LessonTitle="Heavy attack";value.LessonKey="P";value.LessonInstruction="One press. Two beats.";}
                else if(lessonCombatStep==2)
                {
                    value.LessonTitle=lessonDefencePart==0?"Guard the strike":"Slip the strike";
                    value.LessonKey=lessonDefencePart==0?"E":"SPACE";
                    value.LessonInstruction=lessonDefencePart==0?"Tap at the red flash.":"Roll past the incoming swing.";
                    value.LessonGoal=2;value.LessonProgress=lessonDefencePart;
                }
                else
                {
                    value.LessonTitle="Find your rhythm";value.LessonKey=lessonComboLearned?"O":"O  O  O";
                    value.LessonInstruction=!lessonComboLearned?"Link three hits. Catch the beat.":"Tap O as the lights meet.";
                    value.LessonGoal=2;value.LessonProgress=(lessonComboLearned?1:0)+(lessonRhythmLearned?1:0);
                }
            }
        }
    }
}
