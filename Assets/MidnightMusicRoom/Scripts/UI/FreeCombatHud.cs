using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MidnightMusicRoom
{
    [Serializable]
    public sealed class FreeCombatHudSnapshot
    {
        public string Mode = "Ready";
        public string Feedback = "";
        public string Goal = "Defeat the puppets to open the exit.";
        public int BeatIndex = -1;
        public float BeatPhase;
        public float Bpm = 100;
        public int Health = 10;
        public int MaxHealth = 10;
        public int DefeatedCount;
        public int EnemyCount = 3;
        public int ComboStep;
        public int BestChain;
        public float ElapsedSeconds;
        public bool Finisher;
        // These describe the action timeline; input timing is a reward, never an action gate.
        public string ActionName = "";
        public string ActionPhase = "Idle";
        public string BufferedAction = "";
        public string ComboPhrase = "";
        public float ContactInSeconds = -1;
        public float ActionProgress;
        public int ActionBeats = 1;
        public bool ActionActive;
        public bool LastInputOnBeat;
        public int GrooveValue;
        public int GrooveCapacity = 4;
        public bool GrooveFull;
        public bool PoweredAttackActive;
        public string GrooveToast = "";
        public MusicTrack Music;
        public double SongTime;
        public bool CombatEngaged;
        public bool TutorialActive;
        public bool TutorialEnemyNear;
        // Actual resolved contact only: 1 = hit, -1 = whiff, 0 = none. Not a rhythm grade.
        public int TutorialContactResult;
        public double TutorialContactAt = -100;
        // Authoritative lesson state is supplied by the controller; presentation never counts inputs.
        public int LessonStage = -1;
        public int LessonStep = -1;
        public string LessonTitle = "", LessonInstruction = "", LessonKey = "O";
        public int LessonProgress, LessonGoal = 3, LessonDirectionMask;
        public float LessonIntroProgress;
        public bool LessonShowTiming, LessonInputOnBeat;
        public double LessonSucceededAt = -100, LessonInputAt = -100;
        public double LessonEnteredAt = -100;
    }

    /// <summary>Presentation and button events only; combat and audio time belong to the controller.</summary>
    public sealed partial class FreeCombatHud : MonoBehaviour
    {
        public Action StartRequested;
        public Action RestartRequested;
        public Action PauseRequested;
        public Action ReturnToTitleRequested;
        public string MenuPage { get; private set; } = "";
        public bool ConsumedMenuInput => menuInputFrame == Time.frameCount;
        int menuInputFrame = -1;

        TMP_FontAsset font, brassFace, brushFace, dialogueFace, menuFace, menuHeadings;
        RightSideMessagePresentation messages;
        OnboardingLessonPresentation lesson;
        FreeRhythmCombatController observedGame;
        TMP_FontAsset DisplayFace => brassFace != null ? brassFace : font;
        MidnightHudPresentation presentation;
        CombatPhrasePresentation combatPhrase;
        MidnightEnemyHealthPresentation enemyHealth;
        GameObject modal;
        AfterbeatTitlePlaceholder titlePage;
        AfterbeatMenuPanel menuPanel;
        FreeCombatHudSnapshot latestSnapshot;
        string mode = "";

        public static FreeCombatHud Create(TMP_FontAsset requestedFont)
        {
            var go = new GameObject("FreeCombatHUD", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("FreeCombatUIEventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                var input = events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                input.AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }
            // The combat input reader routes menu keys. This module handles raycasts and pointer clicks.
            var eventSystem = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem) eventSystem.sendNavigationEvents = false;
            var hud = go.AddComponent<FreeCombatHud>();
            hud.font = requestedFont != null ? requestedFont : TMP_Settings.defaultFontAsset;
            hud.LoadDisplayFaces();
            hud.Build();
            hud.InstallPresentation();
            hud.Render(new FreeCombatHudSnapshot());
            return hud;
        }

        public void Render(FreeCombatHudSnapshot snapshot)
        {
            if (snapshot == null) return;
            latestSnapshot = snapshot;
            string nextMode = snapshot.Mode ?? "Ready";
            bool changed = mode != nextMode;
            mode = nextMode;
            bool running = mode == "Running";
            if (changed)
                SetMenuPage(running || mode == "CountIn" ? "" : mode);
            if (presentation != null) presentation.GalleryViewBlend = observedGame && observedGame.CameraRig ? observedGame.CameraRig.LaserCorridorBlend : 0;
            presentation?.Render(snapshot);
            combatPhrase?.Render(snapshot);
            lesson?.Render(snapshot);
            messages.SetVisible(running && (snapshot.LessonStage < 0 || snapshot.LessonStage >= 4) && !(observedGame && observedGame.LaserGalleryCameraActive));
            if (running)
            {
                if (changed && observedGame && observedGame.Section == FreeRhythmCombatController.ClockyardSection.EntranceBattle)
                    Speak("door-voice", "Someone beyond the door\nis counting the beats.", snapshot.SongTime);
                messages.Advance(snapshot.SongTime, snapshot.BeatPhase);
            }
            enemyHealth?.SetVisible(running && (snapshot.LessonStage < 0 || snapshot.LessonStage >= 3));
        }

        void SetMenuPage(string page)
        {
            MenuPage = page;
            modal.SetActive(page.Length != 0);
            titlePage.Show(page == "Ready");
            menuPanel.Show(page == "Ready" || page.Length == 0 ? null : page, latestSnapshot);
        }

        public void MoveMenu(int direction)
        {
            if (direction == 0 || MenuPage.Length == 0) return;
            if (MenuPage == "Ready") titlePage.Move(direction);
            else menuPanel.Move(direction);
        }

        public void SubmitMenu()
        {
            if (MenuPage == "Ready") titlePage.Submit();
            else if (MenuPage.Length != 0) menuPanel.Submit();
        }

        public void BackMenu()
        {
            if (MenuPage == "Guide") HandleMenuAction("Back");
            else if (MenuPage == "Paused") HandleMenuAction("Resume");
        }

        void HandleMenuAction(string action)
        {
            if (ConsumedMenuInput || MenuPage.Length == 0) return;
            menuInputFrame = Time.frameCount;
            switch (action)
            {
                case "Start" when MenuPage == "Ready": StartRequested?.Invoke(); break;
                case "Guide" when MenuPage == "Ready" || MenuPage == "Paused": SetMenuPage("Guide"); break;
                case "Back" when MenuPage == "Guide":
                    SetMenuPage(mode);
                    if (mode == "Ready") titlePage.RestoreGuideFocus();
                    else if (mode == "Paused") menuPanel.FocusGuide();
                    break;
                case "Resume" when MenuPage == "Paused": PauseRequested?.Invoke(); break;
                case "Restart" when MenuPage == "Lost" || MenuPage == "Won": RestartRequested?.Invoke(); break;
                case "Title" when MenuPage == "Paused" || MenuPage == "Lost" || MenuPage == "Won":
                    ReturnToTitleRequested?.Invoke();
                    break;
                case "Quit" when MenuPage == "Ready":
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        public void BindEnemyHealth(FreeRhythmCombatController game)
        {
            if (observedGame != game)
            {
                if (observedGame) observedGame.GameplayEvent -= OnRoomSound;
                observedGame = game;
                if (game) game.GameplayEvent += OnRoomSound;
            }
            presentation?.BindChargeSource(game);
            combatPhrase?.Bind(game);
            if (enemyHealth == null) enemyHealth = MidnightEnemyHealthPresentation.Create((RectTransform)transform, game);
            else enemyHealth.Bind(game);
            if (enemyHealth != null) enemyHealth.transform.SetSiblingIndex(modal.transform.GetSiblingIndex());
        }

        public void ResetPresentation()
        {
            presentation?.ResetPresentation();
            combatPhrase?.ResetPresentation();
            messages?.Reset();
            lesson?.Reset();
        }

        void OnRoomSound(string which)
        {
            if (!observedGame || observedGame.Clock == null) return;
            double now = observedGame.Clock.AudioElapsed;
            if (which == "CloisterEntered")
                Speak("cloister", "I stopped.\nThe footsteps did not.", now);
            else if (which == "SideDoorOpened")
                messages.Show("last-resonance", "", RightSideMessagePresentation.MessageKind.Hint, now);
        }

        public void ReportAcceptedAttack(MidnightMusicRoom.Core.RhythmAttackPlan plan, bool buffered)
        {
            combatPhrase?.ReportAcceptedAttack(plan, buffered);
            // Accepted buffered input is acknowledged now, not when the queued action starts.
            if (plan != null && plan.OnBeat)
                presentation?.ReportAcceptedTiming(plan.InputSongTime,
                    plan.Kind == MidnightMusicRoom.Core.RhythmAttackKind.Heavy);
        }

        public void ReportStartedAttack(MidnightMusicRoom.Core.RhythmAttackPlan plan)
        {
            combatPhrase?.ReportStartedAttack(plan);
        }

        public void ReportContactFeedback(bool hit, bool onBeat, bool perfect, bool heavy, bool powered, bool beatHit, bool killed, double now, int sequenceStep = 0)
        {
            presentation?.ReportContact(hit, onBeat, perfect, heavy, powered, beatHit, killed, now);
            combatPhrase?.ReportContact(hit, onBeat, beatHit, now, sequenceStep);
        }

        public bool ShowTutorialMessage(string id, string line, double songTime)
        {
            return messages != null && messages.Show(id, line, RightSideMessagePresentation.MessageKind.Dialogue,
                songTime, "Xiami", 30);
        }

        void Speak(string id, string line, double now)
        {
            messages.Show(id, line, RightSideMessagePresentation.MessageKind.Dialogue, now, "Xiami");
        }

        void LoadDisplayFaces()
        {
            // Shared Roman-inscription typography: readable regular text, stronger headings and numerals.
            var regular = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            var semibold = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF");
            if (regular) font = regular;
            dialogueFace = menuFace = font;
            menuHeadings = brushFace = brassFace = semibold ? semibold : font;
        }

        void OnDestroy()
        {
            if (observedGame) observedGame.GameplayEvent -= OnRoomSound;
            // These are shared project assets; their lifetime is managed by Resources.
        }

        void InstallPresentation()
        {
            var root = (RectTransform)transform;
            presentation = MidnightHudPresentation.Create(root, DisplayFace);
            presentation.transform.SetSiblingIndex(modal.transform.GetSiblingIndex());
            combatPhrase = CombatPhrasePresentation.Create(root, DisplayFace);
            combatPhrase.transform.SetSiblingIndex(modal.transform.GetSiblingIndex());
            messages=RightSideMessagePresentation.Bind(root,dialogueFace?dialogueFace:font,brushFace?brushFace:font);
            messages.transform.SetSiblingIndex(modal.transform.GetSiblingIndex());
            lesson=OnboardingLessonPresentation.Create(root,dialogueFace?dialogueFace:font,menuFace?menuFace:font);
            lesson.transform.SetSiblingIndex(modal.transform.GetSiblingIndex());
        }

        void Build()
        {
            modal = new GameObject("RunStateOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            var overlay = (RectTransform)modal.transform;
            overlay.SetParent(transform, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var blocker = modal.GetComponent<UnityEngine.UI.Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
            var heading = menuHeadings ? menuHeadings : font;
            var body = menuFace ? menuFace : font;
            titlePage = AfterbeatTitlePlaceholder.Attach(overlay, heading, body, DisplayFace, HandleMenuAction);
            menuPanel = AfterbeatMenuPanel.Attach(overlay, heading, body, DisplayFace, HandleMenuAction);
        }
    }
}
