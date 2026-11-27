using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>A treble clef in hammered brass, engraved at the same scale as the ten life inlays.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class AfterbeatHealthEngraving : MaskableGraphic
    {
        public bool Silhouette;
        static readonly Color Gold = new Color32(242, 179, 98, 255);
        static readonly Color Light = new Color32(255, 232, 186, 255);
        static readonly Color Glaze = new Color32(221, 145, 59, 56);
        static readonly Color Inset = new Color32(12, 20, 29, 146);

        static Vector2 P(float x, float y) => new Vector2(x, -y);

        protected override void OnPopulateMesh(VertexHelper h)
        {
            h.Clear();
            Vector2 centre = P(42, 41);
            if (!Silhouette)
            {
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI / 24;
                    float b = (i+1) * Mathf.PI / 24;
                    int n = h.currentVertCount;
                    h.AddVert(centre, Inset, Vector2.zero);
                    h.AddVert(centre + new Vector2(Mathf.Cos(a)*31,Mathf.Sin(a)*33), Inset, Vector2.zero);
                    h.AddVert(centre + new Vector2(Mathf.Cos(b)*31,Mathf.Sin(b)*33), Inset, Vector2.zero);
                    h.AddTriangle(n,n+1,n+2);
                }
            }
            Orbit(h, centre, 34, 32, -16, .9f, Gold);
            Orbit(h, centre, 38, 28, 42, .55f, Gold);
            Orbit(h, centre, 42, 27, -38, .64f, Gold);
            Strand(h,P(21,61),P(0,53),P(-4,37),P(17,37),.72f,Gold);
            Strand(h,P(75,43),P(139,32),P(164,55),P(228,43),1.05f,Gold);
            Strand(h,P(75,43),P(178,45),P(284,46),P(342,43),1.35f,Light);
            Strand(h,P(233,44),P(280,43),P(308,29),P(341,42),.70f,Gold);
            Strand(h,P(341,42),P(365,58),P(375,20),P(399,24),.69f,Gold);
            Strand(h,P(334,44),P(368,33),P(387,43),P(394,31),.60f,Gold);
            Star(h,P(42,7),3.7f,4.8f); Star(h,P(42,74),3.0f,4.7f);
            Star(h,P(78,43),5.2f,5.5f); Star(h,P(191,45),3.4f,4.0f); Star(h,P(311,41),4.5f,5.0f);
            if (!Silhouette)
            {
                // Ascender crosses the spiral, then falls below the staff into its terminal.
                Strand(h,P(46,67),P(54,66),P(49,55),P(47,46),1.9f,Light);
                Strand(h,P(47,46),P(44,30),P(36,19),P(45,12),2.3f,Light);
                Strand(h,P(45,12),P(55,24),P(39,31),P(32,40),2.8f,Light);
                Strand(h,P(32,40),P(18,58),P(48,66),P(55,51),3.0f,Light);
                Strand(h,P(55,51),P(63,36),P(41,33),P(38,45),3.3f,Light);
                Strand(h,P(38,45),P(37,52),P(43,54),P(44,53),2.0f,Light);
                Strand(h,P(46,67),P(41,69),P(34,64),P(39,61),2.9f,Light);
            }
        }

        static void Orbit(VertexHelper h, Vector2 c, float rx, float ry, float angle, float width, Color tint)
        {
            Vector2 previous = Vector2.zero;
            float turn=angle*Mathf.Deg2Rad, cs=Mathf.Cos(turn), sn=Mathf.Sin(turn);
            for(int i=0;i<=84;i++)
            {
                float a=i*(2*Mathf.PI/84);
                float x=rx*Mathf.Cos(a), y=ry*Mathf.Sin(a);
                Vector2 point=c+new Vector2(x*cs-y*sn,x*sn+y*cs);
                if(i>0) Stroke(h,previous,point,width,tint);
                previous=point;
            }
        }

        static void Strand(VertexHelper h, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float width, Color color)
        {
            Vector2 prev=a;
            for(int i=1;i<=24;i++)
            {
                float t=i/24f,u=1-t;
                Vector2 next=u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;
                float w=width*(.65f+.35f*Mathf.Sin(Mathf.PI*t));
                Stroke(h,prev,next,w+1.8f,Glaze);
                Stroke(h,prev,next,w,color); prev=next;
            }
        }

        static void Stroke(VertexHelper h,Vector2 a,Vector2 b,float width,Color color)
        {
            Vector2 d=b-a, n=new Vector2(-d.y,d.x).normalized*(width*.5f);
            Quad(h,a-n,a+n,b+n,b-n,color);
        }

        static void Star(VertexHelper h,Vector2 c,float w,float height)
        {
            Quad(h,c+Vector2.up*height,c+Vector2.left*w*.26f,c+Vector2.down*height,c+Vector2.right*w*.26f,Light);
            Quad(h,c+Vector2.left*w,c+Vector2.up*height*.23f,c+Vector2.right*w,c+Vector2.down*height*.23f,Light);
        }

        static void Quad(VertexHelper h,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
        {
            int n=h.currentVertCount;
            h.AddVert(a,tint,Vector2.zero); h.AddVert(b,tint,Vector2.zero);
            h.AddVert(c,tint,Vector2.zero); h.AddVert(d,tint,Vector2.zero);
            h.AddTriangle(n,n+1,n+2); h.AddTriangle(n,n+2,n+3);
        }
    }
}
