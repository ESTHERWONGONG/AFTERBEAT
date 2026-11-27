using UnityEngine;

namespace MidnightMusicRoom
{
    // One final camera presentation after the rear rig: intro, first encounter, and death.
    [DefaultExecutionOrder(20000)]
    public sealed class LessonCameraPullback : MonoBehaviour
    {
        FreeRhythmCombatController owner;
        Transform head;
        Renderer[] renderers;
        bool[] originalHidden;
        bool hiding, hadPose;
        Vector3 frozenPosition;
        Quaternion frozenRotation;
        float deathAge;
        public void Bind(FreeRhythmCombatController value, Transform subject, Renderer[] skins)
        {
            Restore(); owner=value; renderers=skins;
            originalHidden=new bool[skins.Length];
            for(int i=0;i<skins.Length;i++)if(skins[i])originalHidden[i]=skins[i].forceRenderingOff;
            head=null;
            foreach(var t in subject.GetComponentsInChildren<Transform>())
                if(t.name=="Head"||t.name.EndsWith(":Head")||t.name.EndsWith("_Head")){head=t;break;}
            hadPose=false;deathAge=0;
        }
        void LateUpdate()
        {
            if(owner==null||owner.Rules==null||owner.Clock==null||owner.PlayerRoot==null||owner.CameraRig==null||owner.CameraRig.OutputCamera==null){Restore();return;}
            var camera=owner.CameraRig.OutputCamera.transform;
            if(!owner.HasStarted){Restore();deathAge=0;hadPose=false;return;}
            if(owner.Paused&&hadPose&&(owner.TutorialCameraActive||owner.BossEntryTransitionActive))
            {camera.SetPositionAndRotation(frozenPosition,frozenRotation);return;}
            Vector3 eye=head?head.position:owner.PlayerPosition+Vector3.up*1.05f;
            eye+=owner.PlayerRoot.forward*.12f;
            Vector3 position=camera.position;Quaternion rotation=camera.rotation;
            bool active=false,hide=false;
            if(owner.Rules.Dead)
            {
                Restore();deathAge+=Mathf.Min(Time.unscaledDeltaTime,.1f);
                float lift=.70f*Mathf.SmoothStep(0,1,deathAge/.8f);
                // Raise the existing rear composition modestly, without clipping a ceiling.
                if(Physics.SphereCast(position,.12f,Vector3.up,out var hit,lift+.05f,owner.CameraRig.collisionLayers,QueryTriggerInteraction.Ignore))
                    lift=Mathf.Min(lift,Mathf.Max(0,hit.distance-.05f));
                position+=Vector3.up*lift;
                Quaternion look=Quaternion.LookRotation(owner.PlayerPosition+Vector3.up*.24f-position,Vector3.up);
                rotation=Quaternion.Slerp(rotation,look,Mathf.SmoothStep(0,1,deathAge/.8f)*.8f);
                active=true;
            }
            else
            {
                deathAge=0;
                if(owner.BossEntryTransitionActive)
                {
                    Vector3 shot=owner.BossEntryCameraAnchor?owner.BossEntryCameraAnchor.position:
                        FreeRhythmCombatController.BossEntrySafeGround+new Vector3(-1.15f,1.45f,.25f);
                    Quaternion look=owner.BossEntryCameraAnchor?owner.BossEntryCameraAnchor.rotation:
                        Quaternion.LookRotation(new Vector3(48.6f,-1.9f,53.4f)-shot,Vector3.up);
                    float blend=owner.BossEntryCameraWeight;
                    position=Vector3.Lerp(position,shot,blend);rotation=Quaternion.Slerp(rotation,look,blend);
                    active=true;
                }
                else if(owner.GuidedLessonsActive&&owner.GuidedLessonStage==0)
                {
                    float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,1,owner.LessonIntroProgress));
                    position=Vector3.Lerp(eye,position,u);
                    rotation=Quaternion.Slerp(Quaternion.LookRotation(owner.PlayerRoot.forward,Vector3.up),rotation,u);
                    hide=Vector3.Distance(position,eye)<.55f;active=true;
                }
                else if(owner.TeachingDropCameraActive)
                {
                    float p=owner.TeachingDropProgress;
                    Vector3 landing=(FreeRhythmCombatController.TutorialLandingA+FreeRhythmCombatController.TutorialLandingB)*.5f;
                    Vector3 arriving=landing+Vector3.up*Mathf.Lerp(3.4f,1.65f,Mathf.SmoothStep(0,1,p/.28f));
                    Quaternion arrivingLook=Quaternion.LookRotation(owner.PlayerPosition+Vector3.up*.8f-arriving,Vector3.up);
                    Quaternion eyeLook=Quaternion.LookRotation(landing+Vector3.up*1.1f-eye,Vector3.up);
                    if(p<.28f){position=arriving;rotation=arrivingLook;}
                    else if(p<.50f)
                    {
                        // Let the subjective perspective exchange breathe for a full second.
                        float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.50f,p));
                        position=Vector3.Lerp(arriving,eye,u);rotation=Quaternion.Slerp(arrivingLook,eyeLook,u);
                        hide=Vector3.Distance(position,eye)<.55f;
                    }
                    else
                    {
                        // Hold the girl's eye line, then return gently; the final tenth remains safe at rear view.
                        float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,.90f,p));
                        position=Vector3.Lerp(eye,position,u);rotation=Quaternion.Slerp(eyeLook,rotation,u);
                        hide=Vector3.Distance(position,eye)<.55f;
                    }
                    active=true;
                }
            }
            SetHidden(hide);
            if(!active){hadPose=false;return;}
            camera.SetPositionAndRotation(position,rotation);
            frozenPosition=position;frozenRotation=rotation;hadPose=true;
        }
        void SetHidden(bool hide)
        {
            if(hide==hiding||renderers==null)return;
            hiding=hide;
            for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=hide||originalHidden[i];
        }
        void Restore(){SetHidden(false);}
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();}
    }
}
