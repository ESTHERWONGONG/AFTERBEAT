using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>One passive lesson card and a DSP-driven practice lane; never owns input or grading.</summary>
    public sealed class OnboardingLessonPresentation : MonoBehaviour
    {
        RectTransform host, panel;
        CanvasGroup visibility;
        TextMeshProUGUI title, instruction, progress, key;
        readonly TextMeshProUGUI[] directionKeys=new TextMeshProUGUI[4];
        LessonScoreGraphic score;
        LessonSuccessGraphic dissolve;
        LessonCurtainGraphic curtain;
        int shownStage=-1;
        double enteredAt=-100, transitionAt=-100, lastTime=-100;
        int shownGoal=3;
        public int DisplayedStage => shownStage;
        public bool IsShowing => panel && panel.gameObject.activeInHierarchy && visibility.alpha>.01f;
        public RectTransform Panel => panel;

        public static OnboardingLessonPresentation Create(RectTransform parent,TMP_FontAsset body,TMP_FontAsset headings)
        {
            var romanBody=Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            var romanTitle=Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF");
            if(romanBody)body=romanBody;
            if(romanTitle)headings=romanTitle;
            var go=new GameObject("EntranceLessonPresentation",typeof(RectTransform));
            var result=go.AddComponent<OnboardingLessonPresentation>();
            result.host=(RectTransform)go.transform;result.host.SetParent(parent,false);Stretch(result.host);
            var veil=Child(result.host,"OpeningCurtain",Vector2.zero,Vector2.one);
            result.curtain=veil.gameObject.AddComponent<LessonCurtainGraphic>();result.curtain.raycastTarget=false;
            result.panel=Child(result.host,"LessonCard",new Vector2(1,.69f),new Vector2(1,.69f));
            result.panel.pivot=new Vector2(1,.5f);result.panel.sizeDelta=new Vector2(533.3333f,216.6667f);
            result.visibility=result.panel.gameObject.AddComponent<CanvasGroup>();
            result.visibility.blocksRaycasts=result.visibility.interactable=false;
            var frame=Child(result.panel,"SingleBlackGlass",Vector2.zero,Vector2.one).gameObject.AddComponent<RightSideMessageFrame>();
            frame.raycastTarget=false;frame.SetDialogue(true,false);
            result.title=Label(result.panel,"LessonTitle",new Vector2(.13f,.76f),new Vector2(.95f,.92f),headings,22);
            result.title.color=new Color(.77f,.66f,.47f,1);result.title.characterSpacing=1.8f;
            result.instruction=Label(result.panel,"LessonInstruction",new Vector2(.05f,.43f),new Vector2(.95f,.73f),body,23);
            result.instruction.textWrappingMode=TextWrappingModes.Normal;result.instruction.maxVisibleLines=2;result.instruction.lineSpacing=0;
            result.instruction.color=new Color(.93f,.91f,.86f,1);result.instruction.characterSpacing=.2f;
            result.key=Label(result.panel,"InputKey",new Vector2(.0635f,.125f),new Vector2(.1535f,.385f),headings,35);
            result.key.alignment=TextAlignmentOptions.Center;result.key.color=new Color(.93f,.91f,.86f,1);
            result.progress=Label(result.panel,"Progress",new Vector2(.79f,.125f),new Vector2(.95f,.385f),headings,25);
            result.progress.alignment=TextAlignmentOptions.MidlineRight;result.progress.color=new Color(.77f,.66f,.47f,1);
            var lane=Child(result.panel,"PracticeScore",new Vector2(.05f,.125f),new Vector2(.95f,.385f));
            result.score=lane.gameObject.AddComponent<LessonScoreGraphic>();result.score.raycastTarget=false;
            var keyFace=headings;
            string[] captions={"W","A","S","D"};
            for(int i=0;i<4;i++)
            {
                float x=.05f+.90f*(.065f+i*.17f);
                result.directionKeys[i]=Label(result.panel,"DirectionKey_"+captions[i],
                    new Vector2(x-.045f,.125f),new Vector2(x+.045f,.385f),keyFace,35);
                result.directionKeys[i].alignment=TextAlignmentOptions.Center;
                result.directionKeys[i].text=captions[i];
                result.directionKeys[i].enableAutoSizing=true;
            }
            // The key label stays above the key outline. Neither intercepts a pointer or a key.
            result.key.transform.SetAsLastSibling();result.progress.transform.SetAsLastSibling();
            result.dissolve=Child(result.panel,"SuccessGoldRelease",Vector2.zero,Vector2.one).gameObject.AddComponent<LessonSuccessGraphic>();
            result.dissolve.raycastTarget=false;
            result.Reset();return result;
        }

        public void Reset()
        {
            shownStage=-1;enteredAt=transitionAt=lastTime=-100;
            if(panel)panel.gameObject.SetActive(false);
            if(curtain)curtain.gameObject.SetActive(false);
        }

        public void Render(FreeCombatHudSnapshot value)
        {
            if(value==null)return;
            double now=value.SongTime;
            if(double.IsNaN(now)||double.IsInfinity(now))return;
            if(now<lastTime-.001 || value.Mode=="Ready")Reset();
            lastTime=now;
            bool visible=value.Mode=="Running"||value.Mode=="CountIn";
            // Intro curtains and the lesson card are mutually exclusive: never stack two veils.
            curtain.gameObject.SetActive(visible&&value.LessonStage==0);
            if(curtain.gameObject.activeSelf)curtain.SetProgress(value.LessonIntroProgress);
            if(!visible){panel.gameObject.SetActive(false);return;}
            int incoming=value.LessonStage;
            bool rhythmComplete=incoming==2&&shownStage==2&&value.LessonProgress>=Mathf.Max(1,value.LessonGoal)&&value.LessonSucceededAt>=0;
            if(rhythmComplete)
            {
                transitionAt=value.LessonSucceededAt;
                progress.text=shownGoal+" / "+shownGoal;
            }
            else if(incoming!=shownStage && shownStage>=1 && shownStage<=3 && value.LessonSucceededAt>=0 &&
               now>=value.LessonSucceededAt && now-value.LessonSucceededAt<.45)
            {
                transitionAt=value.LessonSucceededAt;
                progress.text=shownGoal+" / "+shownGoal;
            }
            else if(incoming!=shownStage)
            {
                shownStage=incoming;enteredAt=now;transitionAt=-100;
            }
            bool showing=shownStage>=1&&shownStage<=3;
            panel.gameObject.SetActive(showing);
            if(!showing)return;
            // 1600 x 900 reference canvas: 533 1/3 x 216 2/3 becomes 640 x 260 at 1920.
            float width=Mathf.Clamp(host.rect.width/3f,400,533.3333f);
            panel.sizeDelta=new Vector2(width,width*(260f/640f));
            panel.anchoredPosition=new Vector2(-Mathf.Clamp(host.rect.width*.02f,18,32),0);
            float outgoing=transitionAt>=0?Mathf.Clamp01((float)((now-transitionAt)/.45)):0;
            double cardAt=shownStage==2?Math.Max(enteredAt,LessonPresentationTiming.PracticeCardAt(value)):enteredAt;
            visibility.alpha=transitionAt>=0?1-Mathf.SmoothStep(0,1,outgoing):Mathf.SmoothStep(0,1,(float)((now-cardAt)/.18));
            panel.localScale=new Vector3(1-.07f*Mathf.SmoothStep(0,1,outgoing),1-.02f*outgoing,1);
            dissolve.SetPhase(transitionAt>=0?outgoing:-1);
            if(transitionAt>=0)return;
            bool movement=shownStage==0||shownStage==1;
            title.text=(movement?"Move":value.LessonTitle??string.Empty).ToUpperInvariant();
            instruction.text=(shownStage==0?"Move with W A S D.\nFeel the rhythm of the courtyard.":value.LessonInstruction??string.Empty).ToUpperInvariant();
            shownGoal=movement?4:Mathf.Max(1,value.LessonGoal);
            progress.text=Mathf.Clamp(value.LessonProgress,0,shownGoal)+" / "+shownGoal;
            key.text=movement?"":string.IsNullOrEmpty(value.LessonKey)?"O":value.LessonKey.ToUpperInvariant();
            for(int i=0;i<4;i++)
            {
                directionKeys[i].gameObject.SetActive(movement);
                bool done=(value.LessonDirectionMask&(1<<i))!=0;
                directionKeys[i].color=done?new Color(.96f,.94f,.88f):new Color(.68f,.64f,.56f,.85f);
            }
            score.SetState(value,movement?1:shownStage);
        }

        static RectTransform Child(RectTransform parent,string name,Vector2 a,Vector2 b)
        {var r=(RectTransform)new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).transform;r.SetParent(parent,false);r.anchorMin=a;r.anchorMax=b;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        static TextMeshProUGUI Label(RectTransform parent,string name,Vector2 a,Vector2 b,TMP_FontAsset face,float size)
        {
            var t=Child(parent,name,a,b).gameObject.AddComponent<TextMeshProUGUI>();if(face)t.font=face;
            t.fontSize=size;t.fontSizeMin=size*.75f;t.fontSizeMax=size;t.enableAutoSizing=true;
            t.alignment=TextAlignmentOptions.MidlineLeft;t.textWrappingMode=TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;return t;
        }
    }

    internal static class LessonGoldMesh
    {
        internal static readonly Color Gold=new Color(1,.79f,.40f,1), Pale=new Color(1,.94f,.72f,1);
        internal static Color Alpha(Color c,float a){c.a=a;return c;}
        internal static void Quad(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ink)
        {int n=v.currentVertCount;v.AddVert(a,ink,Vector2.zero);v.AddVert(b,ink,Vector2.zero);v.AddVert(c,ink,Vector2.zero);v.AddVert(d,ink,Vector2.zero);v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);}
        internal static void Line(VertexHelper v,Vector2 a,Vector2 b,float width,Color ink)
        {
            Vector2 n=new Vector2(-(b-a).y,(b-a).x).normalized;
            for(int i=2;i>=0;i--){float w=width*.5f+i*1.1f;Quad(v,a-n*w,a+n*w,b+n*w,b-n*w,Alpha(ink,ink.a*(i==0?1:i==1?.18f:.055f)));}
        }
        internal static void Star(VertexHelper v,Vector2 p,float r,Color ink)
        {
            Quad(v,p+Vector2.up*r,p+Vector2.left*r*.16f,p-Vector2.up*r,p-Vector2.left*r*.16f,ink);
            Quad(v,p+Vector2.left*r*.70f,p+Vector2.up*r*.14f,p-Vector2.left*r*.70f,p-Vector2.up*r*.14f,ink);
        }
        internal static void Arc(VertexHelper v,Vector2 c,float r,float from,float to,float width,Color ink)
        {
            Vector2 old=c+new Vector2(Mathf.Cos(from*Mathf.Deg2Rad),Mathf.Sin(from*Mathf.Deg2Rad))*r;
            int count=Mathf.CeilToInt(Mathf.Abs(to-from)/4);
            for(int i=1;i<=count;i++){float a=Mathf.Lerp(from,to,i/(float)count)*Mathf.Deg2Rad;Vector2 p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;Line(v,old,p,width,ink);old=p;}
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LessonCurtainGraphic : MaskableGraphic
    {
        float progress;
        internal void SetProgress(float value){progress=Mathf.Clamp01(value);SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();var r=rectTransform.rect;float height=r.height*.5f*(1-Mathf.SmoothStep(0,1,progress));
            var ink=new Color(0,0,0,.5f);
            LessonGoldMesh.Quad(v,new Vector2(r.xMin,r.yMin),new Vector2(r.xMin,r.yMin+height),new Vector2(r.xMax,r.yMin+height),new Vector2(r.xMax,r.yMin),ink);
            LessonGoldMesh.Quad(v,new Vector2(r.xMin,r.yMax-height),new Vector2(r.xMin,r.yMax),new Vector2(r.xMax,r.yMax),new Vector2(r.xMax,r.yMax-height),ink);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LessonScoreGraphic : MaskableGraphic
    {
        readonly FreeCombatHudSnapshot data=new FreeCombatHudSnapshot();int stage;bool bound;
        internal void SetState(FreeCombatHudSnapshot value,int next)
        {
            data.SongTime=value.SongTime;data.BeatIndex=value.BeatIndex;data.Music=value.Music;data.Bpm=value.Bpm;
            data.LessonDirectionMask=value.LessonDirectionMask;data.LessonShowTiming=value.LessonShowTiming;
            data.LessonInputAt=value.LessonInputAt;data.LessonInputOnBeat=value.LessonInputOnBeat;
            stage=next;bound=true;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();if(!bound)return;var r=rectTransform.rect;float w=r.width,h=r.height;
            Vector2 P(float x,float y)=>r.min+new Vector2(x*w,y*h);
            var gold=new Color(.68f,.54f,.34f,1);var pale=new Color(.93f,.91f,.86f,1);
            if(stage==1)
            {
                // Four large keycaps share a single row below the sentence, with real progress glow.
                for(int i=0;i<4;i++)
                {
                    bool earned=(data.LessonDirectionMask&(1<<i))!=0;
                    var c=LessonGoldMesh.Alpha(earned?pale:gold,earned?1:.58f);
                    Vector2 a=P(.065f+i*.17f,.50f);float s=Mathf.Min(h*.38f,23f);
                    LessonGoldMesh.Line(v,a+new Vector2(-s,-s),a+new Vector2(s,-s),1.2f,c);
                    LessonGoldMesh.Line(v,a+new Vector2(s,-s),a+new Vector2(s,s),1.2f,c);
                    LessonGoldMesh.Line(v,a+new Vector2(s,s),a+new Vector2(-s,s),1.2f,c);
                    LessonGoldMesh.Line(v,a+new Vector2(-s,s),a+new Vector2(-s,-s),1.2f,c);
                    if(earned)LessonGoldMesh.Line(v,a+new Vector2(-s,-s-4),a+new Vector2(s,-s-4),2.2f,pale);
                }
                return;
            }
            // A square keycap matches the functional menu keys. Only the lane carries rhythm motion.
            Vector2 keyCentre=P(.065f,.50f);float keyHalf=Mathf.Min(h*.38f,23f);
            KeyOutline(v,keyCentre,keyHalf,LessonGoldMesh.Alpha(gold,.8f));
            if(!data.LessonShowTiming)
            {
                // A small directional strike sign; the actual instruction and counter remain live text.
                LessonGoldMesh.Line(v,P(.23f,.50f),P(.45f,.50f),1.2f,LessonGoldMesh.Alpha(gold,.8f));
                LessonGoldMesh.Line(v,P(.45f,.50f),P(.42f,.68f),1.2f,pale);
                LessonGoldMesh.Line(v,P(.45f,.50f),P(.42f,.32f),1.2f,pale);
                return;
            }
            float left=.22f,right=.82f,centre=.51f;
            LessonGoldMesh.Line(v,P(left,.53f),P(right,.53f),1.4f,LessonGoldMesh.Alpha(gold,.68f));
            LessonGoldMesh.Line(v,P(centre,.19f),P(centre,.85f),1.8f,LessonGoldMesh.Alpha(pale,.65f));
            double now=data.SongTime;int beat=Math.Max(0,data.BeatIndex);
            double At(int b)=>data.Music!=null?data.Music.BeatTime(Math.Max(0,b)):Math.Max(0,b)*60.0/Math.Max(20,data.Bpm);
            while(beat>0&&At(beat)>now)beat--;while(At(beat+1)<=now)beat++;
            float interval=(float)Math.Max(.05,At(beat+1)-At(beat));
            for(int b=Math.Max(0,beat-1);b<=beat+2;b++)
            {
                float delta=(float)((At(b)-now)/interval);float x=centre+delta*.17f;
                if(x<left||x>right)continue;
                float accent=b%4==0?1:.72f;LessonGoldMesh.Star(v,P(x,.53f),h*(b%4==0?.20f:.15f),LessonGoldMesh.Alpha(pale,accent));
                LessonGoldMesh.Line(v,P(x+.018f,.53f),P(Mathf.Min(right,x+.065f),.53f),.65f,LessonGoldMesh.Alpha(gold,.26f));
            }
            float pulse=Mathf.Exp(-(float)Math.Max(0,now-At(beat))*18);
            LessonGoldMesh.Star(v,P(centre,.53f),h*(.09f+.10f*pulse),LessonGoldMesh.Alpha(pale,.30f+.5f*pulse));
            float age=(float)(now-data.LessonInputAt);
            if(age>=0&&age<.32f)
            {
                var c=data.LessonInputOnBeat?pale:new Color(.38f,.66f,.80f,1);
                float fade=1-age/.32f;float reach=h*(.14f+.08f*(1-fade));
                LessonGoldMesh.Line(v,P(centre,.53f)+new Vector2(-reach,-h*.28f),P(centre,.53f)+new Vector2(reach,-h*.28f),1.8f,LessonGoldMesh.Alpha(c,fade));
            }
        }

        static void KeyOutline(VertexHelper v,Vector2 c,float s,Color ink)
        {
            LessonGoldMesh.Line(v,c+new Vector2(-s,-s),c+new Vector2(s,-s),1.1f,ink);
            LessonGoldMesh.Line(v,c+new Vector2(s,-s),c+new Vector2(s,s),1.1f,ink);
            LessonGoldMesh.Line(v,c+new Vector2(s,s),c+new Vector2(-s,s),1.1f,ink);
            LessonGoldMesh.Line(v,c+new Vector2(-s,s),c+new Vector2(-s,-s),1.1f,ink);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LessonSuccessGraphic : MaskableGraphic
    {
        float phase=-1;
        internal void SetPhase(float t){phase=t;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();if(phase<0||phase>=1)return;var r=rectTransform.rect;
            float alpha=Mathf.Sin(Mathf.PI*phase), reach=Mathf.SmoothStep(0,1,phase);
            // A brief copper underline withdraws with the existing .45 s card fade; no particle confetti.
            var copper=new Color(.77f,.66f,.47f,alpha*.9f);
            float y=r.yMin+r.height*.075f;
            Vector2 a=new Vector2(r.xMin+r.width*.05f,y), b=new Vector2(r.xMin+r.width*(.05f+.18f*reach),y);
            LessonGoldMesh.Line(v,a,b,2f,copper);

        }
    }
}
