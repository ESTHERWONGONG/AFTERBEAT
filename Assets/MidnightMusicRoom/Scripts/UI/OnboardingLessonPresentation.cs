using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>One contextual reminder. Four combat exercises, with an unnumbered movement warm-up.</summary>
    public sealed class OnboardingLessonPresentation : MonoBehaviour
    {
        RectTransform host,panel;
        CanvasGroup visibility;
        TextMeshProUGUI title,instruction,key,steps;
        readonly TextMeshProUGUI[] directionKeys=new TextMeshProUGUI[4];
        LessonScoreGraphic score;
        LessonSuccessGraphic dissolve;
        LessonCurtainGraphic curtain;
        int shownStage=-1;
        double enteredAt=-100,transitionAt=-100,lastTime=-100;
        public int DisplayedStage=>shownStage;
        public bool IsShowing=>panel&&panel.gameObject.activeInHierarchy&&visibility.alpha>.01f;
        public RectTransform Panel=>panel;
        public static OnboardingLessonPresentation Create(RectTransform parent,TMP_FontAsset body,TMP_FontAsset headings)
        {
            var regular=Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-Regular SDF");
            var bold=Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF");
            if(regular)body=regular;if(bold)headings=bold;
            var go=new GameObject("EntranceLessonPresentation",typeof(RectTransform));
            var r=go.AddComponent<OnboardingLessonPresentation>();r.host=(RectTransform)go.transform;r.host.SetParent(parent,false);Stretch(r.host);
            r.curtain=Child(r.host,"OpeningCurtain",Vector2.zero,Vector2.one).gameObject.AddComponent<LessonCurtainGraphic>();r.curtain.raycastTarget=false;
            r.panel=Child(r.host,"LessonCard",new Vector2(1,.70f),new Vector2(1,.70f));
            r.panel.pivot=new Vector2(1,.5f);r.panel.sizeDelta=new Vector2(320,158);
            r.visibility=r.panel.gameObject.AddComponent<CanvasGroup>();r.visibility.blocksRaycasts=r.visibility.interactable=false;
            var shade=Child(r.panel,"QuietBacking",Vector2.zero,Vector2.one).gameObject.AddComponent<UnityEngine.UI.Image>();
            shade.color=new Color(.018f,.024f,.032f,.86f);shade.raycastTarget=false;
            var border=Child(r.panel,"BrassUnderline",new Vector2(.08f,.07f),new Vector2(.92f,.075f)).gameObject.AddComponent<UnityEngine.UI.Image>();
            border.color=new Color(.65f,.51f,.30f,.65f);border.raycastTarget=false;
            r.steps=Label(r.panel,"FourStepProgress",new Vector2(.08f,.81f),new Vector2(.92f,.96f),body,12);
            r.steps.alignment=TextAlignmentOptions.Center;r.steps.characterSpacing=9;
            r.title=Label(r.panel,"LessonTitle",new Vector2(.06f,.62f),new Vector2(.94f,.82f),headings,19);r.title.alignment=TextAlignmentOptions.Center;
            r.key=Label(r.panel,"InputKey",new Vector2(.05f,.29f),new Vector2(.95f,.60f),headings,27);r.key.alignment=TextAlignmentOptions.Center;
            r.instruction=Label(r.panel,"LessonInstruction",new Vector2(.055f,.10f),new Vector2(.945f,.28f),body,15);r.instruction.alignment=TextAlignmentOptions.Center;
            var lane=Child(r.panel,"PracticeScore",new Vector2(.05f,.31f),new Vector2(.95f,.55f));r.score=lane.gameObject.AddComponent<LessonScoreGraphic>();r.score.raycastTarget=false;
            string[] keys={"W","A","S","D"};
            for(int i=0;i<4;i++)
            {
                float x=.05f+.9f*(.20f+i*.20f);
                r.directionKeys[i]=Label(r.panel,"DirectionKey_"+keys[i],new Vector2(x-.043f,.31f),new Vector2(x+.043f,.55f),headings,23);
                r.directionKeys[i].alignment=TextAlignmentOptions.Center;r.directionKeys[i].text=keys[i];
            }
            r.key.transform.SetAsLastSibling();
            r.dissolve=Child(r.panel,"SuccessGoldRelease",Vector2.zero,Vector2.one).gameObject.AddComponent<LessonSuccessGraphic>();r.dissolve.raycastTarget=false;
            r.Reset();return r;
        }
        public void Reset()
        {shownStage=-1;enteredAt=transitionAt=lastTime=-100;if(panel)panel.gameObject.SetActive(false);if(curtain)curtain.gameObject.SetActive(false);}
        public void Render(FreeCombatHudSnapshot v)
        {
            if(v==null||double.IsNaN(v.SongTime)||double.IsInfinity(v.SongTime))return;
            double now=v.SongTime;if(now<lastTime-.001||v.Mode=="Ready")Reset();lastTime=now;
            bool visible=v.Mode=="Running"||v.Mode=="CountIn";
            curtain.gameObject.SetActive(visible&&v.LessonStage==0);if(curtain.gameObject.activeSelf)curtain.SetProgress(v.LessonIntroProgress);
            if(!visible){panel.gameObject.SetActive(false);return;}
            int incoming=v.LessonStep;
            if(incoming!=shownStage && shownStage>=1 && shownStage<=5 && incoming>shownStage && v.LessonSucceededAt>=0 && now-v.LessonSucceededAt<.45)
                transitionAt=v.LessonSucceededAt;
            else if(incoming!=shownStage){shownStage=incoming;enteredAt=now;transitionAt=-100;}
            bool showing=shownStage>=1&&shownStage<=5;panel.gameObject.SetActive(showing);if(!showing)return;
            float width=Mathf.Min(320,host.rect.width*.28f);panel.sizeDelta=new Vector2(width,158);
            panel.anchoredPosition=new Vector2(-Mathf.Max(24,host.rect.width*.025f),0);
            float outgoing=transitionAt>=0?Mathf.Clamp01((float)((now-transitionAt)/.45)):0;
            visibility.alpha=transitionAt>=0?1-Mathf.SmoothStep(0,1,outgoing):Mathf.SmoothStep(0,1,(float)((now-enteredAt)/.18));
            panel.localScale=Vector3.one;dissolve.SetPhase(transitionAt>=0?outgoing:-1);if(transitionAt>=0)return;
            steps.text="";
            if(shownStage>1)for(int i=2;i<=5;i++)steps.text+=(i<shownStage?"<color=#C9AA73>◆</color>":i==shownStage?"<color=#FFF0C6>◆</color>":"<color=#77684E>◇</color>")+(i<5?" ":"");
            title.text=(v.LessonTitle??"").ToUpperInvariant();instruction.text=v.LessonInstruction??"";
            bool movement=shownStage==1;key.text=movement?"":v.LessonKey;
            for(int i=0;i<4;i++){directionKeys[i].gameObject.SetActive(movement);directionKeys[i].color=(v.LessonDirectionMask&(1<<i))!=0?new Color(1,.93f,.72f):new Color(.65f,.60f,.50f);}
            // Timing practice reuses the existing beat lane; other attack cards need only the key.
            score.gameObject.SetActive(movement||v.LessonShowTiming);
            key.rectTransform.anchorMin=v.LessonShowTiming?new Vector2(.05f,.42f):new Vector2(.05f,.29f);
            key.rectTransform.anchorMax=v.LessonShowTiming?new Vector2(.95f,.62f):new Vector2(.95f,.60f);
            var lane=(RectTransform)score.transform;
            lane.anchorMin=new Vector2(.05f,v.LessonShowTiming?.27f:.31f);lane.anchorMax=new Vector2(.95f,v.LessonShowTiming?.41f:.55f);
            key.fontSize=v.LessonShowTiming?22:27;
            score.SetState(v,movement?1:shownStage);
        }
        static RectTransform Child(RectTransform parent,string name,Vector2 a,Vector2 b)
        {var r=(RectTransform)new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).transform;r.SetParent(parent,false);r.anchorMin=a;r.anchorMax=b;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        static TextMeshProUGUI Label(RectTransform parent,string name,Vector2 a,Vector2 b,TMP_FontAsset font,float size)
        {
            var t=Child(parent,name,a,b).gameObject.AddComponent<TextMeshProUGUI>();if(font)t.font=font;
            t.fontSize=size;t.fontSizeMin=size*.85f;t.fontSizeMax=size;t.enableAutoSizing=true;t.color=new Color(.94f,.89f,.76f);
            t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;return t;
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
                    Vector2 a=P(.20f+i*.20f,.50f);float s=Mathf.Min(h*.38f,23f);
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
            if(!data.LessonShowTiming)KeyOutline(v,keyCentre,keyHalf,LessonGoldMesh.Alpha(gold,.8f));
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
