using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>Typesets the paused performance, results, and score-reading guide on the combat canvas.</summary>
    public sealed class AfterbeatMenuPanel : MonoBehaviour
    {
        static readonly Color Ivory = new Color32(248,238,215,255);
        static readonly Color Muted = new Color32(197,206,207,255);
        static readonly Color Brass = new Color32(224,186,125,255);
        static readonly Color FaintRule = new Color32(162,141,108,115);
        const float PlateWidth = 1440, PlateHeight = 810;

        RectTransform root, plate, actionArea, results, guide, pauseCrest, navigationRoot;
        TextMeshProUGUI overline, title, description;
        AfterbeatMenuNavigation navigation;
        TextMeshProUGUI pauseTempo;
        UnityEngine.UI.Image pauseRing;
        readonly TextMeshProUGUI[] figures = new TextMeshProUGUI[3];
        readonly AfterbeatMenuOption[] rows = new AfterbeatMenuOption[3];
        AfterbeatMenuEngraving engraved;
        AfterbeatMenuEngraving scrim;
        AfterbeatMenuEngraving chapterRule;
        CanvasGroup reveal;
        TMP_FontAsset headings, body, latin;
        Action<string> onAction;
        string page;
        int selected, rowCount;
        float openedAt;
        Vector2 lastSize;

        public static AfterbeatMenuPanel Attach(RectTransform parent, TMP_FontAsset headings,
            TMP_FontAsset body, TMP_FontAsset latin, Action<string> onAction)
        {
            var go = new GameObject("AfterbeatMenuPanel", typeof(RectTransform), typeof(CanvasGroup));
            var panel = go.AddComponent<AfterbeatMenuPanel>();
            panel.root = (RectTransform)go.transform;
            panel.root.SetParent(parent, false);
            panel.root.anchorMin = Vector2.zero;
            panel.root.anchorMax = Vector2.one;
            panel.root.offsetMin = panel.root.offsetMax = Vector2.zero;
            // Font roles are supplied by the shared UI theme, never overridden locally.
            panel.headings = headings;
            panel.body = body;
            panel.latin = latin;
            panel.onAction = onAction;
            panel.Build();
            go.SetActive(false);
            return panel;
        }

        void Build()
        {
            reveal=GetComponent<CanvasGroup>();
            scrim=Print(root,"RoomVeil",AfterbeatMenuEngraving.Plate.Veil,0,0,1,1);
            var veil=scrim.rectTransform;veil.anchorMin=Vector2.zero;veil.anchorMax=Vector2.one;
            veil.offsetMin=veil.offsetMax=Vector2.zero;scrim.raycastTarget=true;
            plate=Child(root,"MenuPlate",0,0,PlateWidth,PlateHeight);
            plate.pivot=plate.anchorMin=plate.anchorMax=new Vector2(.5f,.5f);plate.anchoredPosition=Vector2.zero;
            engraved=Print(plate,"ClockmakerEngraving",AfterbeatMenuEngraving.Plate.Seal,1002,188,298,298);
            engraved.gameObject.SetActive(false);
            chapterRule=Print(plate,"ChapterRule",AfterbeatMenuEngraving.Plate.Rule,120,296,48,2);
            overline=Text(plate,"Chapter",120,166,650,30,body,16,Brass);overline.characterSpacing=4;
            title=Text(plate,"PageTitle",116,211,1050,78,headings,52,Ivory);title.characterSpacing=2;
            description=Text(plate,"Description",120,316,900,40,body,17,Muted);
            actionArea=Child(plate,"Actions",120,349,430,158);
            for(int i=0;i<rows.Length;i++)
            {
                int index=i;var rect=Child(actionArea,"MenuRow",0,52*i,430,42);
                rect.gameObject.AddComponent<UnityEngine.UI.Image>().color=Color.clear;
                var row=rect.gameObject.AddComponent<AfterbeatMenuOption>();
                var ribbon=Print(rect,"FocusRibbon",AfterbeatMenuEngraving.Plate.QuietFocus,0,0,332,42);
                var label=Text(rect,"Label",22,0,400,42,headings,24,Ivory);
                var arrow=Print(rect,"Arrow",AfterbeatMenuEngraving.Plate.Arrow,402,8,20,24);
                var spark=ReferencePicture(rect,"SelectionStar",ReferenceUIArt.Load("CoreStar"),Vector2.one*14);
                row.Bind(ribbon,label,arrow,spark,()=>Select(index),()=>Activate(index));rows[i]=row;
            }
            results=Child(plate,"PerformanceRecord",120,366,700,90);
            string[] names={"TIME","DEFEATED","BEST COMBO"};
            for(int i=0;i<names.Length;i++)
            {
                float x=i*192;
                Text(results,"MetricLabel"+i,x,0,180,26,body,13,Muted).text=names[i];
                figures[i]=Text(results,"MetricValue"+i,x,28,180,48,headings,32,Ivory);
                if(i>0)Hairline(results,"MetricDivider"+i,x-24,8,1,56,FaintRule);
            }
            guide=Child(plate,"PerformanceGuide",120,330,1200,296);BuildGuide();
            navigationRoot=Child(root,"MenuNavigation",0,0,700,28);
            navigationRoot.anchorMin=navigationRoot.anchorMax=navigationRoot.pivot=Vector2.zero;
            navigation=AfterbeatMenuNavigation.Create(navigationRoot,body);
            BuildPauseCrest();
        }

        void BuildPauseCrest()
        {
            pauseCrest=Child(plate,"PauseResonance",875,164,460,460);
            var art=ReferencePicture(pauseCrest,"OriginalBeatRing",ReferenceUIArt.Load("BeatIdle"),new Vector2(1080,531));
            art.rectTransform.anchorMin=art.rectTransform.anchorMax=new Vector2(.5f,.5f);
            art.rectTransform.pivot=new Vector2(246f/496f,101f/244f);
            art.rectTransform.anchoredPosition=Vector2.zero;
            art.color=new Color(1,1,1,.70f);
            pauseRing=art;
            pauseTempo=Text(pauseCrest,"HeldTempo",0,0,360,220,latin,19,Brass);
            pauseTempo.rectTransform.pivot=pauseTempo.rectTransform.anchorMin=pauseTempo.rectTransform.anchorMax=new Vector2(.5f,.5f);
            pauseTempo.rectTransform.anchoredPosition=Vector2.zero;
            pauseTempo.alignment=TextAlignmentOptions.Center;
            pauseTempo.characterSpacing=0;
            pauseTempo.OnPreRenderText+=CurvePauseTempo;
            var caption=Text(pauseCrest,"HeldBeatCaption",-30,443,520,32,latin,13,new Color(Brass.r,Brass.g,Brass.b,.52f));
            caption.alignment=TextAlignmentOptions.Center;
            caption.characterSpacing=0;
            caption.text="A MOMENT BETWEEN BEATS";
            pauseCrest.gameObject.SetActive(false);
        }

        static UnityEngine.UI.Image ReferencePicture(RectTransform parent,string name,Sprite sprite,Vector2 size)
        {
            var rect=Child(parent,name,0,0,size.x,size.y);
            rect.pivot=new Vector2(.5f,.5f);
            var image=rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite=sprite;image.material=ReferenceUIArt.GoldMaterial;
            image.raycastTarget=false;
            return image;
        }

        static void CurvePauseTempo(TMP_TextInfo info)
        {
            if(info.characterCount==0)return;
            const float radius=115;
            float center=(info.characterInfo[0].origin+info.characterInfo[info.characterCount-1].xAdvance)*.5f;
            for(int i=0;i<info.characterCount;i++)
            {
                var glyph=info.characterInfo[i];if(!glyph.isVisible)continue;
                float mid=(glyph.origin+glyph.xAdvance)*.5f,angle=(mid-center)/radius;
                float s=Mathf.Sin(angle),c=Mathf.Cos(angle);
                var baseline=new Vector2(radius*s,-radius*c);
                var vertices=info.meshInfo[glyph.materialReferenceIndex].vertices;
                for(int j=0;j<4;j++)
                {
                    int index=glyph.vertexIndex+j;
                    var original=vertices[index];
                    float x=original.x-mid,y=original.y-glyph.baseLine;
                    Vector2 p=baseline+new Vector2(c*x-s*y,s*x+c*y);
                    vertices[index]=new Vector3(p.x,p.y,original.z);
                }
            }
        }

        void BuildGuide()
        {
            var left=Child(guide,"MovementAndAttack",0,0,590,298);
            var right=Child(guide,"ReadingTheBeat",670,0,530,298);
            Text(left,"BindingsHeading",0,0,560,34,headings,21,Brass).text="CONTROLS";
            Text(right,"RhythmHeading",0,0,530,34,headings,21,Brass).text="FOLLOW THE BEAT";
            Hairline(left,"KeyRule",0,43,560,1,FaintRule);Hairline(right,"ScoreRule",0,43,530,1,FaintRule);
            string[] keys={"W A S D","O","P","SPACE","E"};
            string[] moves={"MOVE","LIGHT ATTACK","HEAVY ATTACK / TWO BEATS","DODGE","PARRY / ECHO"};
            for(int i=0;i<keys.Length;i++)
            {
                var key=Child(left,"Binding"+i,0,55+i*44,570,38);
                Print(key,"Keycap",AfterbeatMenuEngraving.Plate.Keycap,0,1,108,34);
                var label=Text(key,"Key",0,1,108,34,body,15,Ivory);label.alignment=TextAlignmentOptions.Center;label.text=keys[i];
                Text(key,"Action",128,0,440,38,body,18,Ivory).text=moves[i];
            }
            Text(right,"Pulse",0,53,530,44,headings,20,Ivory).text="STRIKE AS THE STARS MEET.";
            Text(right,"Charge",0,105,530,85,body,17,Muted).text=
                "GOOD HITS HARDER. PERFECT ADDS POISE DAMAGE. O TAKES ONE BEAT; P TAKES TWO. LAND P ON COUNT 4 FOR CRESCENDO.";
            Hairline(right,"ReplyRule",0,201,530,1,FaintRule);
            Text(right,"Reply",0,211,530,86,body,17,Muted).text=
                "FINISH A PHRASE; O WHEN THE RINGS MEET. PERFECT DODGE / PARRY OPENS A TIMED COUNTER. ECHO THE DRUM WITH E; DODGE RED TELLS.";
        }

        public void Show(string nextPage, FreeCombatHudSnapshot snapshot)
        {
            if(nextPage!="Guide"&&nextPage!="Paused"&&nextPage!="Lost"&&nextPage!="Won")nextPage=null;
            if(page==nextPage)return;page=nextPage;gameObject.SetActive(page!=null);if(page==null)return;
            bool manual=page=="Guide",result=page=="Lost"||page=="Won",paused=page=="Paused";
            ApplyPageStyle(paused);results.gameObject.SetActive(result);guide.gameObject.SetActive(manual);
            description.gameObject.SetActive(result);engraved.gameObject.SetActive(false);pauseCrest.gameObject.SetActive(false);
            var mode=page=="Lost"?AfterbeatMenuEngraving.State.Broken:page=="Won"?AfterbeatMenuEngraving.State.Coda:
                manual?AfterbeatMenuEngraving.State.Guide:AfterbeatMenuEngraving.State.Rest;
            engraved.Mode=mode;scrim.Mode=mode;
            SetTop(actionArea,manual?638:result?494:349);
            if(manual)
            {overline.text="FIELD GUIDE";title.text="PERFORMANCE GUIDE";rowCount=1;Option(0,"Back","BACK");}
            else if(result)
            {
                bool won=page=="Won";overline.text=won?"CODA":"REQUIEM";
                title.text=won?"CODA COMPLETE":"SILENCED";
                description.text=won?"THE GATES OPEN. YOUR FINAL BEAT STILL ECHOES.":"THE BELLS FADE. YOUR MELODY FALLS SILENT.";
                int time=Mathf.FloorToInt(Mathf.Max(0,snapshot?.ElapsedSeconds??0));
                figures[0].text=$"{time/60:00}:{time%60:00}";figures[1].text=$"{snapshot?.DefeatedCount??0} / {snapshot?.EnemyCount??0}";
                figures[2].text=(snapshot?.BestChain??0).ToString();rowCount=2;
                Option(0,"Restart",won?"PLAY AGAIN":"TRY AGAIN");Option(1,"Title","RETURN TO TITLE");
            }
            else
            {overline.text="AFTERBEAT";title.text="PAUSED";rowCount=3;Option(0,"Resume","RESUME");Option(1,"Guide","PERFORMANCE GUIDE");Option(2,"Title","RETURN TO TITLE");}
            navigation.Show(page);
            for(int i=0;i<rows.Length;i++)rows[i].gameObject.SetActive(i<rowCount);
            Select(0);openedAt=Time.unscaledTime;reveal.alpha=.62f;Layout();
        }

        void ApplyPageStyle(bool paused)
        {
            Place(chapterRule.rectTransform,120,296,48,2);
            Place(overline.rectTransform,120,166,650,30);overline.font=body;overline.fontSize=16;overline.characterSpacing=4;
            Place(title.rectTransform,116,211,1050,78);title.font=headings?headings:latin;title.fontSize=52;title.characterSpacing=2;
            Place(description.rectTransform,120,316,900,40);description.font=body;description.fontSize=17;
            description.color=Muted;actionArea.anchoredPosition=new Vector2(120,-349);actionArea.sizeDelta=new Vector2(430,158);
            for(int i=0;i<rows.Length;i++)rows[i].Style(true,latin,headings?headings:body);
        }

        // The compact Roman layout is shared across all menu pages.

        static void Place(RectTransform rect,float x,float y,float w,float h)
        {rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);}

        void Option(int index,string command,string label)
        {
            var row=rows[index];
            row.Command=command;
            row.gameObject.name="MenuRow_"+command;
            row.Label.text=label;
        }

        public void FocusGuide()
        {
            if(page=="Paused") Select(1);
        }

        public void Move(int direction)
        {
            if(!gameObject.activeSelf || rowCount<2 || direction==0) return;
            Select((selected+(direction>0?1:rowCount-1))%rowCount);
        }

        public void Submit()
        {
            if(gameObject.activeSelf) Activate(selected);
        }

        void Activate(int index)
        {
            if (page==null || index<0 || index>=rowCount) return;
            onAction?.Invoke(rows[index].Command);
        }

        void Select(int index)
        {
            if(index<0 || index>=rowCount) return;
            selected=index;
            for(int i=0;i<rowCount;i++) rows[i].Focus(i==selected);
        }

        void Update()
        {
            var t=Mathf.Clamp01((Time.unscaledTime-openedAt)/.22f);
            reveal.alpha=1f-.38f*(1f-t)*(1f-t);
            if(page=="Paused" && pauseRing)
            {
                float breath=.70f+.025f*Mathf.Sin((Time.unscaledTime-openedAt)*1.15f);
                pauseRing.color=new Color(1,1,1,breath);
            }
            if(root.rect.size!=lastSize) Layout();
        }

        void Layout()
        {
            lastSize=root.rect.size;
            float zoom=Mathf.Min(lastSize.x/PlateWidth,lastSize.y/PlateHeight);
            if(zoom>.001f)
            {
                plate.localScale=new Vector3(zoom,zoom,1);
                // Bottom of the actual canvas, independent of the centred menu plate/aspect ratio.
                navigationRoot.localScale=new Vector3(zoom,zoom,1);
                navigationRoot.anchoredPosition=new Vector2((lastSize.x-PlateWidth*zoom)*.5f+120*zoom,8);
            }
        }

        static void SetTop(RectTransform rect,float top)
        {
            var p=rect.anchoredPosition;
            p.y=-top;rect.anchoredPosition=p;
        }

        static RectTransform Child(RectTransform parent,string name,float x,float y,float width,float height)
        {
            var go=new GameObject(name,typeof(RectTransform));
            var rect=(RectTransform)go.transform;
            rect.SetParent(parent,false);
            rect.pivot=rect.anchorMin=rect.anchorMax=Vector2.up;
            rect.anchoredPosition=new Vector2(x,-y);
            rect.sizeDelta=new Vector2(width,height);
            return rect;
        }

        static AfterbeatMenuEngraving Print(RectTransform parent,string name,AfterbeatMenuEngraving.Plate type,
            float x,float y,float width,float height)
        {
            var r=Child(parent,name,x,y,width,height);
            r.gameObject.AddComponent<CanvasRenderer>();
            var ink=r.gameObject.AddComponent<AfterbeatMenuEngraving>();
            ink.Kind=type;
            ink.raycastTarget=false;
            return ink;
        }

        static RectTransform Hairline(RectTransform parent,string name,float x,float y,float w,float h,Color color)
        {
            var r=Child(parent,name,x,y,w,h);
            var image=r.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.raycastTarget=false;image.color=color;
            return r;
        }

        static TextMeshProUGUI Text(RectTransform parent,string name,float x,float y,float w,float h,
            TMP_FontAsset face,float size,Color ink)
        {
            var rect=Child(parent,name,x,y,w,h);
            var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
            if(face)label.font=face;
            label.fontSize=size;label.fontSizeMin=size*.86f;label.fontSizeMax=size;label.enableAutoSizing=true;
            label.color=ink;label.raycastTarget=false;label.characterSpacing=.25f;
            label.alignment=TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode=TextWrappingModes.Normal;
            label.overflowMode=TextOverflowModes.Overflow;
            label.richText=false;
            return label;
        }
    }

    internal sealed class AfterbeatMenuNavigation
    {
        sealed class Hint
        {
            internal RectTransform root,first,second;
            internal TextMeshProUGUI firstText,secondText,label;
        }
        readonly Hint[] hints=new Hint[3];
        readonly TMP_FontAsset face;
        AfterbeatMenuNavigation(RectTransform parent,TMP_FontAsset font)
        {
            face=font;
            for(int i=0;i<hints.Length;i++)
            {
                var h=new Hint{root=Rect(parent,"Hint"+i,0,0,170,26)};
                h.first=Key(h.root,"FirstKey",out h.firstText);h.second=Key(h.root,"SecondKey",out h.secondText);
                h.label=Label(Rect(h.root,"HintLabel",0,0,118,26),"",14);hints[i]=h;
            }
        }
        internal static AfterbeatMenuNavigation Create(RectTransform parent,TMP_FontAsset face)=>new AfterbeatMenuNavigation(parent,face);
        internal void Show(string context)
        {
            bool guide=context=="Guide",title=context=="Ready";
            if(guide){Set(0,0,"ENTER",null,"SELECT");Set(1,151,"ESC",null,"BACK");}
            else{Set(0,0,"↑","↓","NAVIGATE");Set(1,171,"ENTER",null,"SELECT");}
            hints[2].root.gameObject.SetActive(!guide&&!title);
            if(!guide&&!title)Set(2,327,context=="Paused"?"ESC":"R",null,context=="Paused"?"RESUME":"TRY AGAIN");
        }
        void Set(int index,float x,string first,string second,string caption)
        {
            var h=hints[index];h.root.gameObject.SetActive(true);h.root.anchoredPosition=new Vector2(x,0);
            float a=first.Length>1?46:20;h.first.sizeDelta=new Vector2(a,22);h.firstText.text=first;
            h.second.gameObject.SetActive(second!=null);
            float end=a;
            if(second!=null){h.second.anchoredPosition=new Vector2(a+5,-2);h.second.sizeDelta=new Vector2(20,22);h.secondText.text=second;end+=25;}
            h.label.rectTransform.anchoredPosition=new Vector2(end+9,0);h.label.text=caption;
        }
        RectTransform Key(RectTransform parent,string name,out TextMeshProUGUI text)
        {
            var r=Rect(parent,name,0,2,46,22);r.gameObject.AddComponent<CanvasRenderer>();
            var ink=r.gameObject.AddComponent<AfterbeatMenuEngraving>();ink.Kind=AfterbeatMenuEngraving.Plate.Keycap;ink.raycastTarget=false;
            var label=Rect(r,"KeyLabel",0,0,46,22);label.anchorMin=Vector2.zero;label.anchorMax=Vector2.one;label.offsetMin=label.offsetMax=Vector2.zero;
            text=Label(label,"",12);text.alignment=TextAlignmentOptions.Center;return r;
        }
        TextMeshProUGUI Label(RectTransform rect,string value,float size)
        {
            var t=rect.gameObject.AddComponent<TextMeshProUGUI>();if(face)t.font=face;
            t.fontSize=t.fontSizeMax=size;t.fontSizeMin=size*.9f;t.enableAutoSizing=true;t.characterSpacing=.25f;
            t.text=value;t.color=new Color32(221,211,187,235);t.alignment=TextAlignmentOptions.MidlineLeft;
            t.textWrappingMode=TextWrappingModes.NoWrap;t.raycastTarget=false;t.richText=false;return t;
        }
        static RectTransform Rect(RectTransform parent,string name,float x,float y,float width,float height)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);
            r.pivot=r.anchorMin=r.anchorMax=Vector2.up;r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);return r;
        }
    }

    // Pointer-only. Keyboard submits are routed through the same command by the combat controller.
    internal sealed class AfterbeatMenuOption : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public string Command {get;set;}
        public TextMeshProUGUI Label {get;private set;}
        AfterbeatMenuEngraving ribbon,arrow;
        UnityEngine.UI.Image star;
        Action focus,activate;
        bool focused;

        public void Bind(AfterbeatMenuEngraving fill,TextMeshProUGUI label,AfterbeatMenuEngraving trail,UnityEngine.UI.Image spark,Action onFocus,Action onActivate)
        {
            ribbon=fill;Label=label;arrow=trail;star=spark;focus=onFocus;activate=onActivate;
            star.gameObject.SetActive(false);
        }
        public void Style(bool minimal,TMP_FontAsset latin,TMP_FontAsset body)
        {
            Label.font=body?body:latin;Label.fontSize=24;Label.fontSizeMin=20;Label.fontSizeMax=24;
            Label.enableAutoSizing=true;Label.characterSpacing=.45f;Label.textWrappingMode=TextWrappingModes.NoWrap;
            var rect=(RectTransform)transform;rect.anchoredPosition=new Vector2(0,-52*transform.GetSiblingIndex());rect.sizeDelta=new Vector2(430,42);
            ribbon.rectTransform.sizeDelta=new Vector2(332,42);
            Label.rectTransform.anchoredPosition=new Vector2(22,0);Label.rectTransform.sizeDelta=new Vector2(400,42);
            ribbon.Kind=AfterbeatMenuEngraving.Plate.QuietFocus;ribbon.SetVerticesDirty();Focus(focused);
        }
        public void Focus(bool value)
        {
            focused=value;ribbon.gameObject.SetActive(value);arrow.gameObject.SetActive(false);star.gameObject.SetActive(false);
            Label.color=value?new Color32(248,231,195,255):new Color32(212,212,202,255);
        }
        public void OnPointerEnter(PointerEventData data)=>focus?.Invoke();
        public void OnPointerClick(PointerEventData data)
        {
            if(data.button==PointerEventData.InputButton.Left) activate?.Invoke();
        }
    }
}
