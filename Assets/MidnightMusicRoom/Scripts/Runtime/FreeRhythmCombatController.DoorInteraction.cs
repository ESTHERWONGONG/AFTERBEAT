using UnityEngine;
using UnityEngine.InputSystem;

namespace MidnightMusicRoom
{
    public sealed partial class FreeRhythmCombatController
    {
        [Min(.2f)] public float doorHoldSeconds=.65f;
        bool chapelDoorRequested,finalDoorRequested,externalDoorHeld,doorReleaseRequired;
        int heldDoor;
        float doorHold;
        public float DoorHoldProgress => Mathf.Clamp01(doorHold/Mathf.Max(.2f,doorHoldSeconds));
        public bool DoorPromptAvailable => FindAvailableDoor()!=0;
        public Vector3 DoorPromptWorld => heldDoor==2 || FindAvailableDoor()==2 ? new Vector3(48.6f,-1.8f,53.4f) :
            heldDoor==3 || FindAvailableDoor()==3 ? new Vector3(58.8f,-1.8f,63.26f) : new Vector3(0,1.5f,11.8f);
        public int DoorInteractionCount {get;private set;}
        public void SetDoorHoldInput(bool held) { externalDoorHeld=held; }

        int FindAvailableDoor()
        {
            if(!linkedMap || !HasStarted || Paused || Rules==null || Rules.Dead || Rules.Won ||
                StoryIntroActive || TutorialCameraActive || TutorialTransitionActive || BossEntryTransitionActive ||
                !ExitReady || (GuidedLessonsActive && GuidedLessonStage<4))return 0;
            var p=PlayerPosition;
            if(Section==ClockyardSection.EntranceBattle && !TutorialTransitionComplete && !FirstDoorOpen &&
                Mathf.Abs(p.y)<1 && Mathf.Abs(p.x)<1.35f && p.z>=10.1f && p.z<12.5f)return 1;
            if(Section==ClockyardSection.LampCloister && !ChapelDoorOpen && Mathf.Abs(p.y+3.24f)<1 &&
                Mathf.Abs(p.z-53.4f)<1.35f && p.x>=46.6f && p.x<49.1f)return 2;
            if(Section==ClockyardSection.Chapel && !FinalDoorOpen && Mathf.Abs(p.y+3.24f)<1 &&
                Mathf.Abs(p.x-58.8f)<1.25f && p.z>=61.3f && p.z<63.8f)return 3;
            return 0;
        }
        void ResetDoorInteraction()
        {
            chapelDoorRequested=finalDoorRequested=externalDoorHeld=doorReleaseRequired=false;
            heldDoor=0;doorHold=0;DoorInteractionCount=0;
        }
        void TickDoorInteraction(Keyboard keyboard)
        {
            if(Paused || !HasStarted || Rules.Dead || Rules.Won || StoryIntroActive)
            {doorHold=0;heldDoor=0;externalDoorHeld=false;doorReleaseRequired=true;return;}
            bool held=externalDoorHeld || (keyboard!=null&&keyboard.spaceKey.isPressed);
            if(!held)doorReleaseRequired=false;
            int available=FindAvailableDoor();
            if(available==0 || !held || doorReleaseRequired || ActiveAttack!=null)
            {doorHold=0;heldDoor=0;return;}
            if(heldDoor!=available){heldDoor=available;doorHold=0;}
            doorHold+=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(doorHold<Mathf.Max(.2f,doorHoldSeconds))return;
            doorHold=0;heldDoor=0;doorReleaseRequired=true;externalDoorHeld=false;
            DoorInteractionCount++;
            if(available==1)BeginTutorialTransition();
            else if(available==2)chapelDoorRequested=true;
            else finalDoorRequested=true;
            GameplayEvent?.Invoke("DoorHoldCompleted");
        }
    }
}
