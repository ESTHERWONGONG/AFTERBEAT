using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>The original painted title with live, keyboard- and pointer-selectable options.</summary>
    public sealed class AfterbeatTitlePlaceholder : MonoBehaviour
    {
        static readonly string[] Actions = { "Start", "Guide", "Quit" };
        static readonly string[] Captions = { "START", "PERFORMANCE GUIDE", "QUIT GAME" };
        static readonly Color Parchment = new Color(.85f, .84f, .78f);
        static readonly Color Candle = new Color(1f, .86f, .59f);

        readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[3];
        readonly CanvasGroup[] glints = new CanvasGroup[3];
        readonly float[] focus = new float[3];
        Action<string> emit;
        CanvasGroup chrome;
        CanvasGroup candlelight;
        AfterbeatTitleVideoBackdrop videoBackdrop;
        int selected;
        float age;

        public static AfterbeatTitlePlaceholder Attach(RectTransform parent, TMP_FontAsset heading,
            TMP_FontAsset body, TMP_FontAsset latin, Action<string> onAction)
        {
            var outer = Region(parent, "AfterbeatTitle", Vector2.zero, Vector2.one);
            var matte = outer.gameObject.AddComponent<Image>();
            // Opaque title-only matte fills letterbox/pillarbox gaps; in-game menu veils stay translucent.
            matte.color = Color.black;
            matte.raycastTarget = true;
            var page = outer.gameObject.AddComponent<AfterbeatTitlePlaceholder>();
            page.emit = onAction;

            var texture = Resources.Load<Texture2D>("Clockyard/AfterbeatTitle");
            var art = Region(outer, "TitlePainting", Vector2.zero, Vector2.one);
            var image = art.gameObject.AddComponent<RawImage>();
            var poster = Resources.Load<Texture2D>("MidnightHUD/TitleVideo/Poster");
            image.texture = poster ? poster : texture;
            image.raycastTarget = false;
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = poster ? 2550f / 1440f : texture ? (float)texture.width / texture.height : 2810f / 1558f;
            if (poster)
            {
                page.videoBackdrop = AfterbeatTitleVideoBackdrop.Attach(image, poster);
                var veil=Region(art,"TitleLegibilityVeil",Vector2.zero,Vector2.one).gameObject.AddComponent<Image>();
                veil.color=new Color(0,0,0,.5f);veil.raycastTarget=false;
                page.BuildLiveTitle(art, body ? body : heading, latin);
            }

            // This soft score-shaped scrim covers the printed options in the original painting.
            var ink = Region(art, "ScoreInk", new Vector2(.293f, .055f), new Vector2(.707f, .351f));
            Graphic<AfterbeatTitleInk>(ink);
            ink.gameObject.SetActive(!poster);
            var lights = Region(art, "Candlelight", Vector2.zero, Vector2.one);
            Graphic<AfterbeatTitleCandlelight>(lights);
            page.candlelight = lights.gameObject.AddComponent<CanvasGroup>();
            var rule = Region(art, "MenuThreshold", new Vector2(.39f, .710f), new Vector2(.61f, .737f));
            Graphic<AfterbeatTitleRule>(rule);
            page.chrome = rule.gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < Actions.Length; i++)
                page.BuildOption(art, i, body ? body : heading);

            var keys=Region(art,"KeyboardLegend",new Vector2(.67f,.025f),new Vector2(.959f,.067f));
            AfterbeatMenuNavigation.Create(keys,body?body:heading).Show("Ready");
            page.SetFocus(0, true);
            return page;
        }

        void BuildLiveTitle(RectTransform art, TMP_FontAsset heading, TMP_FontAsset latin)
        {
            // The moving painting and restrained light sweep remain; the live title is upright Roman lettering.
            var english=Region(art,"LiveTitleEnglish",new Vector2(.25f,.733f),new Vector2(.75f,.833f));
            var main=Label(english,heading?heading:latin,"AFTERBEAT",84,56,TextAlignmentOptions.Center);
            main.characterSpacing=25;
            main.gameObject.AddComponent<AfterbeatTitleLetterMotion>();
            main.color = new Color(.94f,.76f,.45f,1f);
            // An owned TMP material gives the lettering a soft gold aura without duplicated words.
            var ink = main.fontMaterial;
            if (ink && ink.HasProperty("_UnderlayColor"))
            {
                ink.EnableKeyword("UNDERLAY_ON");
                ink.SetColor("_UnderlayColor", new Color(1f,.89f,.68f,.10f));
                ink.SetFloat("_UnderlayDilate", .04f);
                ink.SetFloat("_UnderlaySoftness", .32f);
                ink.SetFloat("_UnderlayOffsetX", 0f);
                ink.SetFloat("_UnderlayOffsetY", 0f);
                main.UpdateMeshPadding();
            }
        }

        void BuildOption(RectTransform art, int index, TMP_FontAsset face)
        {
            float y = .268f - .059f * index;
            var row = Region(art, Actions[index], new Vector2(.322f,y-.024f),new Vector2(.69f,y+.024f));
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { SetFocus(index); Submit(); });
            var hover = row.gameObject.AddComponent<AfterbeatTitlePointer>();
            hover.enter = () => SetFocus(index);

            var flourish = Region(row, "FocusEngraving", Vector2.zero, Vector2.one);
            Graphic<AfterbeatTitleFocus>(flourish);
            glints[index] = flourish.gameObject.AddComponent<CanvasGroup>();
            var caption = Region(row, "Label", new Vector2(.065f,0),new Vector2(.985f,1));
            labels[index] = Label(caption, face, Captions[index],28,22,TextAlignmentOptions.Left);
            labels[index].characterSpacing = 5.5f;
        }

        public void Show(bool visible)
        {
            if (gameObject.activeSelf == visible) return;
            gameObject.SetActive(visible);
            if (visible) { age = 0f; SetFocus(0, true); }
        }

        public void RestoreGuideFocus() => SetFocus(1, true);

        public void Move(int direction)
        {
            if (gameObject.activeInHierarchy && direction != 0)
                SetFocus((selected + Math.Sign(direction) + Actions.Length) % Actions.Length);
        }

        public void Submit()
        {
            if (gameObject.activeInHierarchy) emit?.Invoke(Actions[selected]);
        }

        void SetFocus(int index, bool immediate = false)
        {
            selected = index;
            if (!immediate) return;
            for (int i = 0; i < labels.Length; i++) ApplyFocus(i, i == selected ? 1f : 0f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            chrome.alpha = Mathf.SmoothStep(.48f, 1f, age * 3f);
            // Lobby lights breathe independently of combat. The DSP transport starts on Start only.
            candlelight.alpha = videoBackdrop ? 0 : .55f + .18f * Mathf.Sin(age*1.8f) + .09f * Mathf.Sin(age*4.1f);
            float ease = 1f - Mathf.Exp(-16f * dt);
            for (int i = 0; i < focus.Length; i++)
            {
                float target = i == selected ? 1f : 0f;
                if (focus[i] != target)
                {
                    float value = Mathf.Lerp(focus[i], target, ease);
                    ApplyFocus(i, Mathf.Abs(value-target) < .002f ? target : value);
                }
            }
        }

        void ApplyFocus(int index, float amount)
        {
            focus[index] = amount;
            var label = labels[index];
            if (!label) return;
            label.color = Color.Lerp(Parchment, Candle, amount);
            label.rectTransform.localScale = Vector3.one;
            glints[index].alpha = amount;
        }

        static RectTransform Region(RectTransform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        static void Graphic<T>(RectTransform rect) where T : MaskableGraphic
        {
            rect.gameObject.AddComponent<CanvasRenderer>();
            rect.gameObject.AddComponent<T>().raycastTarget = false;
        }

        static TextMeshProUGUI Label(RectTransform rect,TMP_FontAsset face,string value,float size,
            float minimum,TextAlignmentOptions alignment)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (face) text.font = face;
            text.text = value; text.fontSize = size; text.enableAutoSizing = true;
            text.fontSizeMin = minimum; text.fontSizeMax = size; text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }

    public sealed class AfterbeatTitlePointer : MonoBehaviour, IPointerEnterHandler
    {
        public Action enter;
        public void OnPointerEnter(PointerEventData eventData) => enter?.Invoke();
    }

    // A continuous ink wash sampled at normalised positions; soft edges allow the stairs to show outside the lettering.
    internal sealed class AfterbeatTitleInk : MaskableGraphic
    {
        static readonly float[] X = {0f,.08f,.17f,.242f,.30f,.70f,.758f,.83f,.92f,1f};
        static readonly float[] Y = {0f,.12f,.226f,.355f,.57f,.795f,.856f,.935f,1f};
        static readonly float[] AX = {0,.13f,.6f,.98f,1f,1f,.98f,.6f,.13f,0};
        static readonly float[] AY = {0,.28f,1,1,1,1,.90f,.29f,0};
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); var r=rectTransform.rect;
            for (int y=0; y<Y.Length; y++)
            {
                for (int x=0; x<X.Length; x++)
                {
                    Color c=new Color(0f,0f,0f,.5f*AX[x]*AY[y]);
                    v.AddVert(new Vector2(r.xMin+r.width*X[x],r.yMin+r.height*Y[y]),c,Vector2.zero);
                    if(x==0 || y==0) continue;
                    int n=y*X.Length+x;
                    v.AddTriangle(n-X.Length-1,n-1,n); v.AddTriangle(n,n-X.Length,n-X.Length-1);
                }
            }
        }
    }

    internal abstract class AfterbeatTitleEngraving : MaskableGraphic
    {
        protected static readonly Color Gold = new Color(.98f,.73f,.34f,.92f);
        protected static readonly Color Light = new Color(1f,.91f,.69f,1f);
        protected static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,Color ca,Color cb,Color cc,Color cd)
        {
            int s=vh.currentVertCount;
            vh.AddVert(a,ca,Vector2.zero); vh.AddVert(b,cb,Vector2.zero);
            vh.AddVert(c,cc,Vector2.zero); vh.AddVert(d,cd,Vector2.zero);
            vh.AddTriangle(s,s+1,s+2); vh.AddTriangle(s,s+2,s+3);
        }
        protected static void Gleam(VertexHelper v,Vector2 p,float w,float h,Color c)
        {
            Quad(v,p+Vector2.left*w,p+Vector2.up*h,p+Vector2.right*w,p+Vector2.down*h,c,c,c,c);
        }
        protected static void Glow(VertexHelper v,Vector2 p,float width,float height,Color c)
        {
            int center=v.currentVertCount; v.AddVert(p,c,Vector2.zero);
            var clear=new Color(c.r,c.g,c.b,0);
            const int segments=24;
            for(int i=0;i<segments;i++)
            {
                float a=i*2f*Mathf.PI/segments;
                v.AddVert(p+new Vector2(Mathf.Cos(a)*width,Mathf.Sin(a)*height),clear,Vector2.zero);
            }
            for(int i=0;i<segments;i++) v.AddTriangle(center,center+1+i,center+1+(i+1)%segments);
        }
        protected static void Rule(VertexHelper v,Vector2 inner,Vector2 outer,float halfHeight,Color c)
        {
            Color faint=new Color(c.r,c.g,c.b,0);
            Quad(v,inner+Vector2.up*halfHeight,outer+Vector2.up*.25f,outer+Vector2.down*.25f,
                inner+Vector2.down*halfHeight,c,faint,faint,c);
        }
    }

    internal sealed class AfterbeatTitleFocus : AfterbeatTitleEngraving
    {
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); var r=rectTransform.rect;
            var brass=new Color(.92f,.72f,.36f,.95f);
            Gleam(v,new Vector2(r.xMin+10,r.center.y),7,7,brass);
            // A fine trailing rule follows the selected label, with no opaque selection plate.
            var word=transform.parent.Find("Label");
            var text=word ? word.GetComponent<TMP_Text>() : null;
            float textWidth=text ? text.GetPreferredValues(text.text).x : 160;
            float start=r.xMin+r.width*.065f+textWidth+24;
            float end=Mathf.Min(r.xMax,start+180);
            if(end>start)Rule(v,new Vector2(start,r.center.y),new Vector2(end,r.center.y),.7f,brass);
        }
    }

    internal sealed class AfterbeatTitleRule : AfterbeatTitleEngraving
    {
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); var r=rectTransform.rect; var mid=r.center;
            Color brass=new Color(.87f,.68f,.32f,.88f);
            float radius=Mathf.Min(14,r.height*.44f);
            Rule(v,mid+Vector2.left*(radius+26),new Vector2(r.xMin,mid.y),.65f,brass);
            Rule(v,mid+Vector2.right*(radius+26),new Vector2(r.xMax,mid.y),.65f,brass);
            Gleam(v,mid+Vector2.left*(radius+24),2,2,brass);
            Gleam(v,mid+Vector2.right*(radius+24),2,2,brass);
            for(int i=0;i<60;i++)
            {
                float a=(i*5+30)*Mathf.Deg2Rad,b=(i*5+35)*Mathf.Deg2Rad;
                var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var e=new Vector2(Mathf.Cos(b),Mathf.Sin(b));
                Quad(v,mid+d*(radius-.65f),mid+d*(radius+.65f),mid+e*(radius+.65f),mid+e*(radius-.65f),brass,brass,brass,brass);
            }
            for(int i=-1;i<=1;i++)
            {
                var c=mid+new Vector2(i*3,-radius-3);
                Quad(v,c+new Vector2(-.5f,-2),c+new Vector2(-.5f,2),c+new Vector2(.5f,2),c+new Vector2(.5f,-2),brass,brass,brass,brass);
            }
        }
    }

    internal sealed class AfterbeatTitleCandlelight : AfterbeatTitleEngraving
    {
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); var r=rectTransform.rect;
            Glow(v,r.min+new Vector2(r.width*.796f,r.height*.872f),r.width*.034f,r.height*.054f,new Color(1,.63f,.29f,.24f));
            Glow(v,r.min+new Vector2(r.width*.402f,r.height*.457f),r.width*.025f,r.height*.047f,new Color(1,.64f,.23f,.244f));
            Glow(v,r.min+new Vector2(r.width*.595f,r.height*.458f),r.width*.025f,r.height*.045f,new Color(1,.64f,.23f,.22f));
        }
    }
}
