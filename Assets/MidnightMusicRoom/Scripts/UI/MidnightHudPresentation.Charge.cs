using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    public sealed partial class MidnightHudPresentation
    {
        FreeRhythmCombatController chargeSource;
        HeartChargeArcGraphic chargeArcs;
        int previousCharge;
        double chargeChangedAt=-100;
        public int CurrentChargePips { get; private set; }
        public bool HeavyChargeVisuallyLocked { get; private set; }
        public float HeavyChargeRefusalContraction { get; private set; } = 1;
        public void BindChargeSource(FreeRhythmCombatController source) => chargeSource=source;
        void BuildChargeArcs()
        {
            var arc=Rect("FourLightCharges",resonantRim,Middle,Vector2.zero,Vector2.one*246);
            arc.gameObject.AddComponent<CanvasRenderer>();
            chargeArcs=arc.gameObject.AddComponent<HeartChargeArcGraphic>();chargeArcs.raycastTarget=false;
            // A single fine outer etching follows the existing ring pose, including contraction.
            arc.SetAsFirstSibling();
        }
        void RenderChargeArcs(FreeCombatHudSnapshot snapshot,double now,float beatGlow)
        {
            if(!chargeArcs)return;
            bool show=chargeSource&&chargeSource.UsesHeavyCharge;
            chargeArcs.gameObject.SetActive(show);
            if(!show){CurrentChargePips=0;HeavyChargeVisuallyLocked=false;HeavyChargeRefusalContraction=1;return;}
            int value=snapshot!=null&&chargeSource&&chargeSource.HasStarted?Mathf.Clamp(chargeSource.LightChargePips,0,4):0;
            if(value!=previousCharge){chargeChangedAt=now;previousCharge=value;}
            CurrentChargePips=value;
            float age=(float)(now-chargeChangedAt);
            float fill=age>=0&&age<.28f?1-Mathf.SmoothStep(0,1,age/.28f):0;
            bool ready=snapshot!=null&&chargeSource&&chargeSource.HeavyChargeReady;
            bool reserved=chargeSource&&chargeSource.HeavyChargeReserved;
            HeavyChargeVisuallyLocked=!ready;
            float deniedAge=chargeSource?(float)(now-chargeSource.LastHeavyChargeBlockedSongTime):100;
            float refusal=deniedAge>=0&&deniedAge<.24f?Mathf.Sin(Mathf.PI*deniedAge/.24f):0;
            HeavyChargeRefusalContraction=1-.14f*refusal;
            chargeArcs.rectTransform.localScale=Vector3.one*HeavyChargeRefusalContraction;
            chargeArcs.SetCharge(value,ready,reserved,beatGlow,fill,refusal);
        }
    }

    /// <summary>Four distinct gold quarter engravings, not a second opaque medallion.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class HeartChargeArcGraphic : MaskableGraphic
    {
        int pips;bool ready,reserved;float beat,newPip,refusal;
        internal void SetCharge(int count,bool full,bool queued,float pulse,float recent,float denied)
        {pips=count;ready=full;reserved=queued;beat=pulse;newPip=recent;refusal=denied;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();var center=rectTransform.rect.center;float radius=114;
            for(int i=0;i<4;i++)
            {
                bool lit=i<pips;float start=83-i*90,end=start-76;
                float alpha=lit?(reserved?.56f:.76f+.18f*beat):.18f+.18f*refusal;
                float shine=i==pips-1?newPip:0;
                var ink=LessonGoldMesh.Alpha(ready?LessonGoldMesh.Pale:LessonGoldMesh.Gold,Mathf.Clamp01(alpha+shine*.22f));
                LessonGoldMesh.Arc(v,center,radius,start,end,lit?1.65f:1,ink);
                LessonGoldMesh.Arc(v,center,radius+3.4f,start-5,end+5,.62f,LessonGoldMesh.Alpha(ink,alpha*.46f));
                for(int tip=0;tip<2;tip++)
                {
                    float a=tip==0?start:end;
                    Vector2 d=new Vector2(Mathf.Cos(a*Mathf.Deg2Rad),Mathf.Sin(a*Mathf.Deg2Rad));
                    LessonGoldMesh.Line(v,center+d*(radius-2),center+d*(radius+4.5f),.85f,ink);
                }
                if(!lit)
                {
                    // Fine brass latch across the uncharged quarter: no extra badge or opaque plate.
                    float mid=(start+end)*.5f*Mathf.Deg2Rad;
                    Vector2 radial=new Vector2(Mathf.Cos(mid),Mathf.Sin(mid)),tangent=new Vector2(-radial.y,radial.x);
                    Vector2 latch=center+radial*radius;
                    var lockedInk=LessonGoldMesh.Alpha(LessonGoldMesh.Gold,.26f+.34f*refusal);
                    LessonGoldMesh.Line(v,latch-tangent*4-radial*2,latch+tangent*4-radial*2,.85f,lockedInk);
                    LessonGoldMesh.Line(v,latch-tangent*4+radial*2,latch+tangent*4+radial*2,.85f,lockedInk);
                }
                if(lit)
                {
                    float a=(start+end)*.5f*Mathf.Deg2Rad;
                    LessonGoldMesh.Star(v,center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,
                        2.4f+shine*2.3f+(ready?beat*1.1f:0),LessonGoldMesh.Alpha(LessonGoldMesh.Pale,alpha));
                }
            }
        }
    }
}
