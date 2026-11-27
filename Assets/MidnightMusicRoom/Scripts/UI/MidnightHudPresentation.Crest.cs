using System;
using TMPro;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        public float CurrentArrivalStarScale { get; private set; } = 1;
        public float CurrentArrivalStarStrength { get; private set; }
        static readonly Vector2 Middle=new Vector2(.5f,.5f);
        static readonly Vector2 ArtSize=new Vector2(654.72f,327.36f);
        static readonly Vector2 ArtPivot=new Vector2(.5f,416f/887f);
        readonly RimPose[] trail=new RimPose[48];
        readonly CanvasGroup[] echoes=new CanvasGroup[2];
        readonly UnityEngine.UI.Image[] echoArt=new UnityEngine.UI.Image[2];
        readonly UnityEngine.UI.Image[] rimStars=new UnityEngine.UI.Image[4];
        readonly UnityEngine.UI.Image[] stateArt=new UnityEngine.UI.Image[3];
        Sprite idleArt,noteArt,accentArt,chainArt;
        RectTransform resonantRim;
        UnityEngine.UI.Image face,core;
        int trailEnd,trailCount;
        struct RimPose { public double Time; public float Scale,Roll; public Vector2 Offset; public Sprite Art; }

        UnityEngine.UI.Image ReferenceImage(string name,Transform parent,Sprite sprite,Vector2 size)
        {
            var picture=Image(name,parent,Middle,Vector2.zero,size,sprite);
            picture.material=ReferenceUIArt.MaterialFor(sprite);
            picture.preserveAspect=false;
            return picture;
        }
        UnityEngine.UI.Image RingImage(string name,Transform parent,Sprite sprite)
        {
            var picture=ReferenceImage(name,parent,sprite,ArtSize);
            picture.rectTransform.pivot=ArtPivot;
            return picture;
        }
        void BuildCrest()
        {
            idleArt=ReferenceUIArt.Load("BeatIdle");noteArt=ReferenceUIArt.Load("BeatNote");
            accentArt=ReferenceUIArt.Load("BeatAccent");chainArt=ReferenceUIArt.Load("BeatCombo");
            target=Rect("SmallBeatTarget",root,new Vector2(.5f,.23f),Vector2.zero,new Vector2(52,52));
            target.pivot=Middle;
            for(int i=1;i>=0;i--)
            {
                var echo=Rect("PulseEcho"+(i+1),target,Middle,Vector2.zero,Vector2.one*200);
                echoes[i]=echo.gameObject.AddComponent<CanvasGroup>();
                echoes[i].alpha=0;echoes[i].blocksRaycasts=false;
                echoArt[i]=RingImage("OriginalArtEcho",echo,idleArt);
                echoCoreCutouts[i]=echoArt[i].gameObject.AddComponent<CrestCoreCutout>();
            }
            resonantRim=Rect("ResonantRim",target,Middle,Vector2.zero,Vector2.one*200);
            face=RingImage("ReferenceIdle",resonantRim,idleArt);
            idleCoreCutout=face.gameObject.AddComponent<CrestCoreCutout>();
            stateArt[0]=RingImage("ReferenceHit",resonantRim,noteArt);
            stateArt[1]=RingImage("ReferenceDownbeat",resonantRim,accentArt);
            stateArt[2]=RingImage("ReferenceCombo",resonantRim,chainArt);
            var star=ReferenceUIArt.Load("CoreStar");
            core=ReferenceImage("StarCore",resonantRim,star,Vector2.one*56.76f);
            Vector2[] cardinal={new Vector2(0,85),new Vector2(90,0),new Vector2(0,-83),new Vector2(-92,0)};
            for(int i=0;i<4;i++)
            {
                rimStars[i]=ReferenceImage("QuarterStar"+(i+1),resonantRim,star,Vector2.one*31.9f);
                rimStars[i].rectTransform.anchoredPosition=cardinal[i]*1.10f;
            }
            bpm=Text("Tempo",resonantRim,Middle,Vector2.zero,new Vector2(158,148),"100 BPM",12,
                TextAlignmentOptions.Center,Brass);
            bpm.characterSpacing=0;bpm.OnPreRenderText+=CurveTempo;
            BuildComboLettering();
            BuildChargeArcs();
        }
        static float Tail(float age,float seconds)
        {
            if(age<0||age>=seconds)return 0;
            float t=1-age/seconds;return t*t*(3-2*t);
        }
        // A signed DSP envelope: impact, below-rest contraction, rebound, settle.
        // No integration: revisiting a song time gives exactly the same pose.
        internal static float BeatBreath(float age, float interval)
        {
            if(age<0 || age>=interval)return 0;
            float phase=age/Mathf.Max(.05f,interval);
            if(phase<.23f)return Mathf.Lerp(1,-.85f,Mathf.SmoothStep(0,1,phase/.23f));
            if(phase<.43f)return Mathf.Lerp(-.85f,.24f,Mathf.SmoothStep(0,1,(phase-.23f)/.20f));
            if(phase<.65f)return Mathf.Lerp(.24f,-.06f,Mathf.SmoothStep(0,1,(phase-.43f)/.22f));
            if(phase<.84f)return Mathf.Lerp(-.06f,0,Mathf.SmoothStep(0,1,(phase-.65f)/.19f));
            return 0;
        }
        static void CurveTempo(TMP_TextInfo text)
        {
            if(text.characterCount==0)return;
            const float radius=75.9f;
            float center=(text.characterInfo[0].origin+text.characterInfo[text.characterCount-1].xAdvance)*.5f;
            for(int i=0;i<text.characterCount;i++)
            {
                var glyph=text.characterInfo[i];if(!glyph.isVisible)continue;
                float mid=(glyph.origin+glyph.xAdvance)*.5f,angle=(mid-center)/radius;
                float s=Mathf.Sin(angle),c=Mathf.Cos(angle);
                Vector2 baseline=new Vector2(radius*s,-radius*c);
                var v=text.meshInfo[glyph.materialReferenceIndex].vertices;
                for(int j=0;j<4;j++)
                {
                    int ix=glyph.vertexIndex+j;var original=v[ix];
                    float x=original.x-mid,y=original.y-glyph.baseLine;
                    Vector2 p=baseline+new Vector2(c*x-s*y,s*x+c*y);
                    v[ix]=new Vector3(p.x,p.y,original.z);
                }
            }
        }
        void ResetCrest()
        {
            trailCount=trailEnd=0;if(!face)return;
            RenderCrest(null,-1,0);trailCount=trailEnd=0;
        }
        static void Ink(UnityEngine.UI.Image picture,float opacity)
        {
            picture.color=new Color(1,1,1,Mathf.Clamp01(opacity));
            picture.enabled=opacity>.001f;
        }
        void RenderCrest(FreeCombatHudSnapshot snapshot,int beat,double now)
        {
            double beatAt=beat<0||snapshot==null?-10:BeatTime(snapshot,beat);
            float age=(float)(now-beatAt);
            float interval=beat<0||snapshot==null?.6f:Mathf.Max(.05f,(float)(BeatTime(snapshot,beat+1)-beatAt));
            bool down=beat>=0&&beat%4==0;
            float glow=Tail(age,Mathf.Min(BeatPulseSeconds,interval*.36f));
            float rebound=age>0&&age<interval*.58f?Mathf.Exp(-Mathf.Pow((age-Mathf.Min(.20f,interval*.40f))/.027f,2)):0;
            float breath=BeatBreath(age,interval);
            var feedback=SampleHeartFeedback(snapshot,beat,now,age,interval,glow);
            idleCoreCutout.SetCutout(true);
            float tier=feedback.tier/3f;
            float amplitude=down?Mathf.Lerp(.40f,.50f,tier):Mathf.Lerp(.34f,.44f,tier);
            float contraction=down?Mathf.Lerp(.44f,.52f,tier):Mathf.Lerp(.40f,.48f,tier);
            // Every beat visibly crosses rest size: strong idle 1.40 -> 1.00 -> .56,
            // weak idle 1.34 -> 1.00 -> .60; tier three reaches 1.50 then .48.
            float ringBreath=breath>=0?amplitude*breath:contraction*(breath/.85f);
            float knock=glow*Mathf.Sin(age*78f);
            float suppress=Mathf.Max(Mathf.Max(feedback.whiff,feedback.hurt),Mathf.Max(feedback.broken,feedback.tutorialMiss));
            float success=Mathf.Max(feedback.success,feedback.tutorialHit);
            float chainMix=(feedback.flow+.18f*feedback.tierFlash)*(1-suppress);
            float accentMix=success*Mathf.Min(1,(feedbackPerfect?1:.88f)+feedback.powered*.08f+feedback.killed*.05f)*(1-suppress);
            float noteMix=Mathf.Max(feedback.ready,feedback.pending)*(1-accentMix)*(1-suppress);
            float total=chainMix+accentMix+noteMix;
            if(total>1){chainMix/=total;accentMix/=total;noteMix/=total;}
            float idleMix=Mathf.Clamp01(1-chainMix-accentMix-noteMix);
            // The music alone breathes the idle orbit. Only real contacts illuminate its
            // success plate; centre stars are controlled separately from the baked idle art.
            Ink(face,idleMix*(.85f+.07f*glow)*(1-.40f*suppress));
            Ink(stateArt[0],noteMix);Ink(stateArt[1],accentMix);Ink(stateArt[2],chainMix);
            Sprite dominant=chainMix>=accentMix&&chainMix>=noteMix&&chainMix>.25f?chainArt:
                accentMix>=noteMix&&accentMix>.25f?accentArt:noteMix>.25f?noteArt:idleArt;
            float contactAge=(float)(now-feedbackAt);
            float hurtShake=feedback.hurt*Mathf.Sin(contactAge*79f);
            var pose=new RimPose {Time=now,Art=dominant,
                Scale=Mathf.Clamp(1+ringBreath+feedback.bounce-.16f*feedback.whiff-.19f*feedback.hurt-.12f*feedback.broken,.46f,1.50f),
                Roll=knock*(down?2.4f:1.7f)+success*Mathf.Sin(contactAge*61f)*(feedback.heavy>.001f?1.8f:1.0f)+hurtShake*1.3f,
                Offset=new Vector2(knock*(down?5.8f:4.2f)+hurtShake*4.5f,knock*1.50f+hurtShake*.8f)};
            CurrentFeedbackScale=pose.Scale;
            ApplyPose(resonantRim,pose);Remember(pose);
            for(int i=0;i<2;i++)
            {
                float lag=i==0?.052f:.104f;
                bool sampled=Recall(now-lag,out RimPose earlier);
                // Both inward and outward motion leave real delayed poses. A broken combo
                // releases these same two traces sideways, then extinguishes them.
                float motion=sampled?Mathf.Clamp01(Mathf.Abs(earlier.Scale-pose.Scale)*7f+
                    Vector2.Distance(earlier.Offset,pose.Offset)*.08f):0;
                float energetic=Mathf.Max(success,Mathf.Max(feedback.flow,feedback.pending));
                float ghost=motion*(i==0?.26f:.14f)*(1+.65f*energetic);
                float scatter=feedback.broken*(1-feedback.broken);
                if(sampled&&feedback.broken>0)
                {
                    earlier.Offset+=new Vector2((i==0?-1:1)*scatter*34f,scatter*9f);
                    ghost=Mathf.Max(ghost,feedback.broken*(i==0?.20f:.11f));
                }
                echoes[i].alpha=sampled?ghost:0;
                if(sampled)
                {
                    ApplyPose((RectTransform)echoes[i].transform,earlier);
                    echoArt[i].sprite=earlier.Art;
                    echoCoreCutouts[i].SetCutout(earlier.Art==idleArt);
                }
            }
            // Arrival is a visible music cue, independently swelling and shrinking inside
            // the orbit. Its moderate light never turns on the confirmed-contact plate.
            float arrival=beat>=0?Tail(age,Mathf.Min(.24f,interval*.52f)):0;
            CurrentArrivalStarStrength=beat>=0?.10f+(down?.46f:.34f)*arrival:0;
            CurrentArrivalStarScale=1+(breath>=0?(down?.50f:.36f)*breath:(down?.40f:.32f)*(breath/.85f));
            // Hurt and whiffs can still fully extinguish the arrival cue, making the centre hollow.
            float star=(CurrentArrivalStarStrength+feedback.offBeat*.15f+success*.96f+
                feedback.ready*.16f+feedback.pending*.18f)*(1-suppress);
            if(TutorialContactEmphasisActive) star=Mathf.Max(star,feedback.tutorialHit)*(1-feedback.tutorialMiss);
            CurrentStarStrength=Mathf.Clamp01(star);
            Ink(core,star);
            core.rectTransform.localScale=Vector3.one*(CurrentArrivalStarScale+success*.25f);
            int current=beat<0?-1:beat%4;
            for(int i=0;i<4;i++)
            {
                bool leading=i==current;
                float quarter=current<0?0:leading?.08f+.15f*glow:i<current?.06f:0;
                quarter+=feedback.pending*.18f+feedback.ready*.08f+success*.42f;
                Ink(rimStars[i],quarter*(1-.75f*suppress));
                rimStars[i].rectTransform.localScale=Vector3.one*(1+(leading?.22f*glow:0)+success*.18f);
            }
            RenderChargeArcs(snapshot,now,glow);
            bpm.color=Color.Lerp(new Color(1,.84f,.58f,.94f),new Color(1,.96f,.82f),glow);
            bool number=combatHudVisible&&comboCount>0&&now>=comboAt&&now<comboUntil;
            RenderComboLettering(number,now,age,interval,down,glow,rebound);
        }
        static void ApplyPose(RectTransform r,RimPose pose)
        {r.localScale=Vector3.one*pose.Scale;r.anchoredPosition=pose.Offset;r.localRotation=Quaternion.Euler(0,0,pose.Roll);}
        void Remember(RimPose pose)
        {
            if(trailCount>0&&pose.Time-trail[trailEnd].Time<.004)return;
            trailEnd=(trailEnd+1)%trail.Length;trail[trailEnd]=pose;trailCount=Math.Min(trail.Length,trailCount+1);
        }
        bool Recall(double time,out RimPose found)
        {
            var later=trail[trailEnd];found=later;
            for(int j=0;j<trailCount;j++)
            {
                var older=trail[(trailEnd-j+trail.Length)%trail.Length];
                if(older.Time<=time)
                {
                    float k=(float)((time-older.Time)/Math.Max(.00001,later.Time-older.Time));
                    found=older;found.Scale=Mathf.Lerp(older.Scale,later.Scale,k);
                    found.Roll=Mathf.Lerp(older.Roll,later.Roll,k);found.Offset=Vector2.Lerp(older.Offset,later.Offset,k);return true;
                }
                later=older;
            }
            return false;
        }
    }
}
