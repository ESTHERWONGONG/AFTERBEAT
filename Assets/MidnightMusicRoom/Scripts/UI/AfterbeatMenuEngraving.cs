using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>Vector brass work for the menu. Coordinates follow the engraver's plate, measured from its top left.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class AfterbeatMenuEngraving : MaskableGraphic
    {
        public enum Plate { Veil, Rule, Seal, Focus, Arrow, Keycap, QuietFocus }
        public enum State { Rest, Broken, Coda, Guide }
        public Plate Kind { get; set; }
        State mode;
        public State Mode
        {
            set { if(mode==value)return; mode=value; SetVerticesDirty(); }
        }
        static readonly Color Gold=new Color32(226,184,117,255);
        static readonly Color Pale=new Color32(248,223,169,255);
        static readonly Color Silver=new Color32(172,196,204,255);
        VertexHelper vh;
        Rect box;

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            vh=helper;vh.Clear();box=GetPixelAdjustedRect();
            if(box.width<=0 || box.height<=0) return;
            switch(Kind)
            {
                case Plate.Veil: Veil(); break;
                case Plate.Rule: Rule(); break;
                case Plate.Seal: Seal(); break;
                case Plate.Focus: Ribbon(); break;
                case Plate.QuietFocus: QuietFocus(); break;
                case Plate.Arrow:
                    Stroke(.12f,.5f,.85f,.5f,1.3f,Gold);
                    Stroke(.60f,.26f,.85f,.5f,1.4f,Gold);
                    Stroke(.85f,.5f,.60f,.74f,1.4f,Gold);
                    break;
                case Plate.Keycap:
                    Fill(0,0,1,1,Alpha(Gold,.025f),Alpha(Gold,.025f));
                    Stroke(.01f,.03f,.99f,.03f,1,Alpha(Gold,.70f));
                    Stroke(.01f,.03f,.01f,.97f,1,Alpha(Gold,.70f));
                    Stroke(.01f,.97f,.99f,.97f,1,Alpha(Gold,.70f));
                    Stroke(.99f,.97f,.99f,.03f,1,Alpha(Gold,.70f));
                    break;
            }
            vh=null;
        }

        void Veil()
        {
            // One black mask only: 50% opacity leaves 50% of the room visible.
            // Additional gradient layers would accidentally make the same area opaque again.
            var ink=new Color(0f,0f,0f,.5f);
            Fill(0,0,1,1,ink,ink);
        }

        void Rule()
        {Fill(0,.12f,1,.88f,Alpha(Gold,.9f),Alpha(Gold,.9f));}

        void Ribbon()
        {
            Fill(0,0,.70f,1,Alpha(Gold,.17f),Alpha(Gold,.075f));
            Fill(.70f,0,1,1,Alpha(Gold,.075f),Alpha(Gold,.01f));
            Fill(.002f,.07f,.005f,.93f,Gold,Gold);
            Fill(0,.013f,.94f,.027f,Alpha(Gold,.62f),Alpha(Gold,.03f));
            Fill(0,.965f,.94f,.979f,Alpha(Gold,.51f),Alpha(Gold,.02f));
            Diamond(.021f,.5f,.006f,.061f,Pale);
        }

        void QuietFocus()
        {
            Fill(0,0,.68f,1,Alpha(Gold,.22f),Alpha(Gold,.10f));
            Fill(.68f,0,1,1,Alpha(Gold,.10f),Alpha(Gold,0));
            float edge=Mathf.Clamp(3f/Mathf.Max(1,box.width),.004f,.018f);
            Fill(0,0,edge,1,Alpha(Gold,.95f),Alpha(Gold,.95f));
        }

        void Seal()
        {
            Color line=mode==State.Broken ? Silver : Gold;
            var rim=Alpha(line,.42f);
            var fine=Alpha(line,.25f);
            const float cx=.5f,cy=.5f;
            // Three interrupted registration arcs keep the live scene visible through the etching.
            Arc(cx,cy,.44f,-82,-20,1,rim);
            Arc(cx,cy,.44f,14,78,1,rim);
            Arc(cx,cy,.44f,103,163,1,rim);
            Arc(cx,cy,.44f,196,254,1,rim);
            Arc(cx,cy,.416f,-88,268,.85f,fine);
            for(int i=0;i<60;i+=2)
            {
                float angle=(i*6-90)*Mathf.Deg2Rad;
                float reach=i%10==0?.425f:.414f;
                var d=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var center=new Vector2(cx,cy);
                Segment(center+d*.403f,center+d*reach,i%10==0?1.5f:.86f,rim);
            }
            Diamond(.5f,.052f,.011f,.021f,Alpha(line,.85f));
            Diamond(.5f,.948f,.009f,.015f,Alpha(line,.7f));
            Stroke(.012f,.5f,.089f,.5f,1,rim);
            Stroke(.91f,.5f,.988f,.5f,1,rim);
            if(mode==State.Broken) BrokenStrings();
            else if(mode==State.Coda) Bell();
            else Pendulum();
        }

        void Pendulum()
        {
            var etch=Alpha(Gold,.80f);
            var second=Alpha(Gold,.46f);
            // The metronome is held at the top of its swing while the performance is paused.
            Stroke(.46f,.23f,.53f,.23f,1.6f,etch);
            Stroke(.46f,.23f,.32f,.70f,1.75f,etch);
            Stroke(.53f,.23f,.68f,.70f,1.75f,etch);
            Stroke(.32f,.70f,.68f,.70f,2.1f,etch);
            Stroke(.33f,.72f,.67f,.72f,1,second);
            Stroke(.45f,.32f,.365f,.655f,1,second);
            Stroke(.45f,.32f,.54f,.32f,1,second);
            Stroke(.54f,.32f,.63f,.655f,1,second);
            Stroke(.365f,.655f,.63f,.655f,1,second);
            for(int i=0;i<6;i++)
            {
                float y=.37f+.043f*i;
                Stroke(.48f,y,.52f,y,.85f,second);
            }
            Stroke(.499f,.66f,.669f,.31f,1.9f,Pale);
            Stroke(.499f,.66f,.463f,.729f,1.3f,etch);
            Poly(new Vector2(.578f,.44f),new Vector2(.605f,.453f),
                new Vector2(.644f,.378f),new Vector2(.618f,.365f),etch);
            Arc(.499f,.66f,.015f,0,360,1.4f,etch);
            Arc(.499f,.66f,.323f,-108,-63,.9f,second);
        }

        void BrokenStrings()
        {
            var steel=Alpha(Silver,.68f);
            var gilt=Alpha(Gold,.72f);
            Stroke(.27f,.33f,.70f,.33f,1.7f,steel);
            Stroke(.29f,.35f,.70f,.35f,1,Alpha(Silver,.34f));
            Stroke(.30f,.70f,.73f,.70f,1.7f,steel);
            Stroke(.30f,.72f,.71f,.72f,1,Alpha(Silver,.34f));
            for(int i=0;i<5;i++)
            {
                float top=.34f+i*.078f, bottom=top+.017f;
                Diamond(top,.33f,.006f,.009f,steel);
                Diamond(bottom,.70f,.006f,.009f,steel);
                if(i==2)
                {
                    Stroke(top,.34f,top+.009f,.467f,1.65f,gilt);
                    Stroke(top+.009f,.467f,top-.040f,.488f,1.55f,gilt);
                    Stroke(top-.040f,.488f,top-.063f,.455f,1.2f,gilt);
                    Stroke(bottom,.692f,bottom-.002f,.59f,1.65f,gilt);
                    Stroke(bottom-.002f,.59f,bottom+.044f,.552f,1.55f,gilt);
                    Stroke(bottom+.044f,.552f,bottom+.055f,.573f,1.2f,gilt);
                }
                else Stroke(top,.34f,bottom,.69f,1,Alpha(Silver,.42f));
            }
        }

        void Bell()
        {
            var bright=Alpha(Pale,.87f);
            Arc(.50f,.343f,.038f,176,364,1.75f,bright);
            Arc(.50f,.468f,.129f,183,357,1.8f,bright);
            Stroke(.371f,.467f,.356f,.544f,1.8f,bright);
            Stroke(.356f,.544f,.305f,.605f,1.8f,bright);
            Stroke(.305f,.605f,.695f,.605f,1.8f,bright);
            Stroke(.695f,.605f,.642f,.544f,1.8f,bright);
            Stroke(.642f,.544f,.629f,.467f,1.8f,bright);
            Stroke(.328f,.578f,.672f,.578f,1,Alpha(Gold,.52f));
            Arc(.50f,.612f,.042f,2,178,1.55f,bright);
            Arc(.5f,.5f,.239f,130,190,1.1f,Alpha(Gold,.59f));
            Arc(.5f,.5f,.239f,-10,50,1.1f,Alpha(Gold,.59f));
            Arc(.5f,.5f,.26f,142,179,1,Alpha(Gold,.32f));
            Arc(.5f,.5f,.26f,2,38,1,Alpha(Gold,.32f));
        }

        void Arc(float x,float y,float radius,float start,float end,float width,Color ink)
        {
            int steps=Mathf.Max(2,Mathf.CeilToInt((end-start)/5));
            var center=new Vector2(x,y);
            Vector2 previous=default;
            for(int i=0;i<=steps;i++)
            {
                float a=Mathf.Lerp(start,end,(float)i/steps)*Mathf.Deg2Rad;
                var p=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
                if(i>0) Segment(previous,p,width,ink);
                previous=p;
            }
        }

        static Color Alpha(Color color,float alpha){color.a=alpha;return color;}

        Vector2 Pos(Vector2 p)=>new Vector2(box.xMin+p.x*box.width,box.yMax-p.y*box.height);
        void Stroke(float x,float y,float x2,float y2,float width,Color ink)
            =>Segment(new Vector2(x,y),new Vector2(x2,y2),width,ink);

        void Segment(Vector2 from,Vector2 to,float width,Color ink)
        {
            Vector2 a=Pos(from),b=Pos(to),d=b-a;
            Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;
            Quad(a+n,b+n,b-n,a-n,ink,ink,ink,ink);
        }

        void Fill(float l,float t,float r,float b,Color left,Color right)
        {
            Quad(Pos(new Vector2(l,t)),Pos(new Vector2(r,t)),Pos(new Vector2(r,b)),Pos(new Vector2(l,b)),
                left,right,right,left);
        }

        void Vertical(float l,float t,float r,float b,Color top,Color bottom)
        {
            Quad(Pos(new Vector2(l,t)),Pos(new Vector2(r,t)),Pos(new Vector2(r,b)),Pos(new Vector2(l,b)),
                top,top,bottom,bottom);
        }

        void Diamond(float x,float y,float w,float h,Color ink)
            =>Poly(new Vector2(x-w,y),new Vector2(x,y-h),new Vector2(x+w,y),new Vector2(x,y+h),ink);

        void Poly(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ink)
            =>Quad(Pos(a),Pos(b),Pos(c),Pos(d),ink,ink,ink,ink);

        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb,Color cc,Color cd)
        {
            int start=vh.currentVertCount;
            vh.AddVert(a,ca*color,Vector2.zero);vh.AddVert(b,cb*color,Vector2.zero);
            vh.AddVert(c,cc*color,Vector2.zero);vh.AddVert(d,cd*color,Vector2.zero);
            vh.AddTriangle(start,start+1,start+2);
            vh.AddTriangle(start,start+2,start+3);
        }
    }
}
