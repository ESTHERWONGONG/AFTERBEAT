using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WorldContactJudgment
    {
        readonly StageWord[] comboWords=new StageWord[3];
        readonly Card[] comboSparks=new Card[14];
        double comboMilestoneAt=-100;
        int lastMilestone, observedCombo, milestoneTier, milestoneWordCount;
        Vector3 milestoneCentre, milestoneRight, milestoneUp;
        float milestoneWidth;
        OnboardingLessonPresentation lessonCard;
        public int ComboMilestonesShown { get; private set; }

        void PrepareComboMilestones(Transform group)
        {
            for(int i=0;i<comboWords.Length;i++)comboWords[i]=new StageWord{card=NewWordCard("ComboMilestoneWord"+(i+1),group)};
            for(int i=0;i<comboSparks.Length;i++){comboSparks[i]=NewCard("ComboMilestoneGlint"+(i+1),group);comboSparks[i].image=spark;}
        }

        public void ShowComboMilestone(int count,Vector3 contact)
        {
            if(count<observedCombo)lastMilestone=0;
            observedCombo=count;
            if(count<=0||count%5!=0||count==lastMilestone||!game||game.Clock==null||!game.ActiveCamera)return;
            lastMilestone=count;
            var camera=game.ActiveCamera;var view=camera.transform;
            var projected=camera.WorldToViewportPoint(contact+Vector3.up*.65f);
            if(projected.z<camera.nearClipPlane)return;
            milestoneTier=Mathf.Clamp(count/5,1,3);milestoneWordCount=milestoneTier;
            // Anchor above the encounter, leaving the floor and the enemy's attack warning clear.
            // These are fixed world positions after contact, never screen-overlay lettering.
            projected.x=Mathf.Clamp(projected.x,.38f,.63f);projected.y=Mathf.Clamp(projected.y+.09f,.66f,.77f);
            projected.z=Mathf.Max(3.2f,projected.z);
            milestoneCentre=camera.ViewportToWorldPoint(projected);
            if(!lessonCard)lessonCard=Object.FindAnyObjectByType<OnboardingLessonPresentation>(FindObjectsInactive.Include);
            if(lessonCard&&lessonCard.IsShowing)projected.x=Mathf.Min(projected.x,.40f);
            milestoneCentre=camera.ViewportToWorldPoint(projected);
            var ray=milestoneCentre-view.position;
            // Keep the celebration out of walls; never pull it into the camera to defeat occlusion.
            if(Physics.Raycast(view.position,ray.normalized,out var wall,ray.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&wall.distance<3f)return;
            milestoneRight=view.right;milestoneUp=view.up;
            milestoneWidth=Mathf.Lerp(.86f,1.38f,(milestoneTier-1)*.5f)*Mathf.Clamp(projected.z/4f,.85f,1.35f);
            string lead=milestoneTier==1?"Nice":milestoneTier==2?"Bravo":"Encore";
            for(int i=0;i<comboWords.Length;i++)
            {
                var word=comboWords[i];HideWord(word.card);word.card.image=Load(i==0?lead:i==1?"Nice":"Bravo");
                word.width=milestoneWidth*(i==0?1:.42f);word.roll=i==0?-5:i==1?10:-8;
                word.point=milestoneCentre+milestoneRight*(i==0?0:i==1?-.64f:.67f)*milestoneWidth+
                    milestoneUp*(i==0?0:.26f)*milestoneWidth;
                word.drift=(milestoneUp*.14f+milestoneRight*(i==1?-.045f:i==2?.045f:0))*milestoneWidth;
            }
            foreach(var glint in comboSparks)glint.renderer.enabled=false;
            comboMilestoneAt=game.Clock.AudioElapsed;ComboMilestonesShown++;
            TickComboMilestones(comboMilestoneAt);
        }

        void TickComboMilestones(double now)
        {
            float age=(float)(now-comboMilestoneAt);
            if(age<0||age>=.6f){HideComboMilestone();return;}
            float t=age/.6f,fade=Mathf.SmoothStep(0,1,age/.035f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,1,t)));
            float bounce=1+.22f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.42f));
            var camera=game.ActiveCamera;
            for(int i=0;i<milestoneWordCount;i++)
            {
                var word=comboWords[i];var point=word.point+word.drift*t;
                if(Vector3.Distance(point,camera.transform.position)<3f){HideWord(word.card);continue;}
                var tint=new Color(1,.91f,.72f,fade*(i==0?1:.70f));
                DrawWord(word.card,point,camera.transform.rotation*Quaternion.Euler(0,0,word.roll),word.width*bounce,tint,age);
            }
            int n=milestoneTier==1?6:milestoneTier==2?10:14;
            for(int i=0;i<n;i++)
            {
                float a=(i*137.5077f)*Mathf.Deg2Rad,travel=.19f+(.12f+i%3*.04f)*t;
                var point=milestoneCentre+(milestoneRight*Mathf.Cos(a)+milestoneUp*Mathf.Sin(a)*.60f)*milestoneWidth*(.55f+travel);
                if(Vector3.Distance(point,camera.transform.position)<3f){comboSparks[i].renderer.enabled=false;continue;}
                DrawCard(comboSparks[i],point,camera.transform.rotation,milestoneWidth*(.035f+.012f*(i%3)),new Color(1.5f,1.13f,.49f,fade*.70f));
            }
        }

        void HideComboMilestone()
        {
            foreach(var word in comboWords)if(word!=null)HideWord(word.card);
            foreach(var glint in comboSparks)if(glint!=null)glint.renderer.enabled=false;
        }
        void ResetComboMilestones()
        {comboMilestoneAt=-100;lastMilestone=observedCombo=ComboMilestonesShown=0;HideComboMilestone();}
    }
}
