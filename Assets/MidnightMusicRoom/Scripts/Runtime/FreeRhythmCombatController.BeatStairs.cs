using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        ClockyardBeatStairRoute beatStairRoute;
        bool beatStairControlOwned,beatStairHintShown;
        public ClockyardBeatStairRoute BeatStairRoute=>beatStairRoute;
        public bool BeatStairJumpActive=>beatStairRoute&&beatStairRoute.JumpActive;
        bool BeatStairArenaGrace=>beatStairRoute&&beatStairRoute.ArenaGrace;

        public bool BeatStairLookEnabled=>beatStairControlOwned&&HasStarted&&!Paused&&!Rules.Dead&&!Rules.Won&&!StoryIntroActive&&!TutorialCameraActive&&!TutorialTransitionActive&&!BossEntryTransitionActive;
        void TickBeatStairLook(bool hardwareFocused)
        {
            if(!BeatStairLookEnabled)return;
            var mouse=hardwareFocused?Mouse.current:null;
            // Observation and click-to-capture remain available while E owns movement and blocks combat.
            if(!mouseCaptured&&mouse!=null&&mouse.leftButton.wasPressedThisFrame&&
                (EventSystem.current==null||!EventSystem.current.IsPointerOverGameObject()))CaptureMouseForCombat();
            if(mouseCaptured&&mouse!=null)
            {if(ignoreMouseDeltaFrames>0)ignoreMouseDeltaFrames--;else SetLookInput(mouse.delta.ReadValue());}
            UpdateLookAngles();
        }

        void InitializeBeatStairRoute()
        {
            if(!linkedMap||beatStairRoute)return;
            beatStairRoute=linkedMap.AddComponent<ClockyardBeatStairRoute>();
            beatStairRoute.Initialize(this);
        }
        void ResetBeatStairRoute()
        {beatStairControlOwned=false;if(beatStairRoute)beatStairRoute.ResetRoute();}

        // Called after the existing DSP tick and input-vector read, before combat can own movement.
        void TickBeatStairRoute(Vector2 move,Keyboard keyboard)
        {
            beatStairControlOwned=false;
            if(!beatStairRoute||Clock==null)return;
            beatStairRoute.UpdateSurfaces(Clock.AudioElapsed);
            if(!HasStarted||Paused||Rules.Dead||Rules.Won||!OnboardingAbilitiesUnlocked||Section==ClockyardSection.EntranceBattle)return;
            Vector3 intent=CameraSpaceDirection(move);
            bool owns=beatStairRoute.OwnsGround(PlayerPosition);
            if(!owns)return;
            beatStairControlOwned=true;
            if(!beatStairHintShown&&hud!=null)beatStairHintShown=hud.ShowBeatStairHint(Clock.AudioElapsed);
            if(ActiveAttack!=null||beatHitCommitted)CancelAttackPipeline();
            dodgeUntil=-100;ClearGrooveIntent();
            if(keyboard!=null&&keyboard.spaceKey.wasPressedThisFrame)SubmitBeatStairJump(move);
            int recovered=beatStairRoute.LocalRecoveries;
            Vector3 before=PlayerPosition;
            beatStairRoute.Move(body,intent,Time.unscaledDeltaTime,Clock.AudioElapsed,moveSpeed);
            if(beatStairRoute.LocalRecoveries!=recovered)
            {Feedback="MISSED STEP — BACK TO SAFE GROUND";GameplayEvent?.Invoke("BeatStairRecovered");}
            locomotionFrameDistance=beatStairRoute.JumpActive?0:Vector3.ProjectOnPlane(PlayerPosition-before,Vector3.up).magnitude;
            locomotionSpeed=beatStairRoute.JumpActive?0:locomotionFrameDistance/Mathf.Max(.001f,Time.unscaledDeltaTime);
            if(!beatStairRoute.JumpActive){locomotionCycle+=locomotionSpeed*Mathf.Min(Time.unscaledDeltaTime,.05f)*(Mathf.PI*2/1.3f);walkProgress=Mathf.Repeat(locomotionCycle/Mathf.PI,1);}
            if(beatStairRoute.JumpActive)Face(beatStairRoute.JumpDirection,false);
            else if(intent.sqrMagnitude>.001f)Face(intent,false);
        }
        public bool SubmitBeatStairJump(Vector2 direction)
        {
            if(!beatStairRoute||!HasStarted||Paused||Rules.Dead||Rules.Won||!OnboardingAbilitiesUnlocked||PlayerReceivingActive||PlayerLaunchActive||TutorialTransitionActive||BossEntryTransitionActive)return false;
            Vector3 intent=CameraSpaceDirection(direction);
            if(!beatStairRoute.WantsJump(PlayerPosition,intent))return false;
            bool accepted=beatStairRoute.RequestJump(body,intent,Clock.AudioElapsed);
            if(accepted)
            {
                CancelAttackPipeline();ClearGrooveIntent();dodgeUntil=-100;beatStairControlOwned=true;
                Feedback="ON BEAT — JUMP";GameplayEvent?.Invoke("BeatStairJumpAccepted");
            }
            else Feedback="SPACE ON THE BEAT — WAIT ON THE PLATFORM";
            return accepted;
        }
        bool ConsumeBeatStairDodge(Vector2 direction,out bool accepted)
        {
            accepted=false;
            if(!beatStairRoute||!beatStairRoute.WantsJump(PlayerPosition,CameraSpaceDirection(direction)))return false;
            accepted=SubmitBeatStairJump(direction);return true;
        }
        bool TryBeatStairCameraFloor(Vector3 point,out float height)
        {
            height=ClockyardBeatStairRoute.Upper;
            return beatStairRoute&&beatStairRoute.OwnsGround(point);
        }
    }
}
