using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        double healthOnBeatAt=-100,healthMilestoneAt=-100;
        float healthOnBeatWeight;
        int lastHealthMilestoneCount;
        public double LastHealthRhythmAccentAt => healthOnBeatAt;
        public double LastHealthMilestoneAt => healthMilestoneAt;
        void ObserveRhythmicHealthContact(double now,bool heavy)
        {healthOnBeatAt=now;healthOnBeatWeight=heavy?1.15f:1;}
        void ObserveRhythmicComboAccent(int count,double now)
        {
            if(count<lastHealthMilestoneCount)lastHealthMilestoneCount=0;
            if(count>0&&count%5==0&&count!=lastHealthMilestoneCount)
            {lastHealthMilestoneCount=count;healthMilestoneAt=now;}
        }
        float RhythmicHealthStrength(double now)
        {
            float hit=Tail((float)(now-healthOnBeatAt),.27f)*healthOnBeatWeight;
            float chain=Tail((float)(now-healthMilestoneAt),.34f)*1.45f;
            return Mathf.Max(hit,chain);
        }
        void ApplyRhythmicHealthPose(RectTransform r,double now)
        {
            float hit=Tail((float)(now-healthOnBeatAt),.27f)*healthOnBeatWeight;
            float chain=Tail((float)(now-healthMilestoneAt),.34f);
            float age=(float)(now-(chain>hit?healthMilestoneAt:healthOnBeatAt));
            float strength=Mathf.Max(hit,chain*1.45f);
            if(strength<=0)return;
            r.anchoredPosition+=new Vector2(Mathf.Sin(age*66f+.45f)*8.5f,Mathf.Cos(age*49f)*2.6f)*strength;
            r.localScale*=1+.037f*hit+.055f*chain;
        }
        void ResetRhythmicHealth(){healthOnBeatAt=healthMilestoneAt=-100;healthOnBeatWeight=0;lastHealthMilestoneCount=0;}
    }
}
