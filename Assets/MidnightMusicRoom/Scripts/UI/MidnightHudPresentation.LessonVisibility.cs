using System;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        CanvasGroup lessonHeartGroup;
        public float LessonHeartAlpha { get; private set; }
        public bool LessonCombatChromeVisible { get; private set; }
        void ApplyLessonVisibility(FreeCombatHudSnapshot snapshot,double now)
        {
            int stage=snapshot.LessonStage;
            bool teaching=stage>=0&&stage<3;
            bool early=stage==0||stage==1;
            GetComponent<CanvasGroup>().alpha=early?0:1;
            LessonCombatChromeVisible=!teaching;
            healthRoot.gameObject.SetActive(!teaching);
            foreach(var e in healthEcho)if(e)e.gameObject.SetActive(!teaching);
            // All combo objects already belong to this one heart/HUD parent.
            foreach(var image in comboInk)if(image)image.gameObject.SetActive(!teaching);
            if(comboValue)comboValue.gameObject.SetActive(!teaching);
            if(outgoingComboValue)outgoingComboValue.gameObject.SetActive(!teaching);
            if(!lessonHeartGroup)
            {
                lessonHeartGroup=target.gameObject.AddComponent<CanvasGroup>();
                lessonHeartGroup.blocksRaycasts=lessonHeartGroup.interactable=false;
            }
            LessonHeartAlpha=early?0:stage==2?LessonPresentationTiming.HeartFade(snapshot,now):1;
            lessonHeartGroup.alpha=LessonHeartAlpha;
        }
    }

    public static class LessonPresentationTiming
    {
        public const float SuccessSeconds=.45f, HeartFadeSeconds=.35f;
        public static double HeartRevealAt(FreeCombatHudSnapshot value)
        {
            double start=value.LessonEnteredAt;
            if(start<0)return value.SongTime; // The controller supplies this once, never wall time.
            // If stage 2 is entered immediately on movement completion, let that old card finish.
            // A later stage-2 success must not restart the heart fade.
            if(value.LessonSucceededAt>=0&&value.LessonSucceededAt<=start+.001)
                start=Math.Max(start,value.LessonSucceededAt+SuccessSeconds);
            return start;
        }
        public static float HeartFade(FreeCombatHudSnapshot value,double now)
            =>Mathf.SmoothStep(0,1,Mathf.Clamp01((float)((now-HeartRevealAt(value))/HeartFadeSeconds)));
        public static double PracticeCardAt(FreeCombatHudSnapshot value)=>HeartRevealAt(value)+HeartFadeSeconds;
    }
}
