using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    /// <summary>One translucent black plate with a short copper accent; no raster ornament or stacked glass.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RightSideMessageFrame : MaskableGraphic
    {
        bool dialogue, silhouette;
        float accent;
        public override Texture mainTexture => Texture2D.whiteTexture;

        // Retained for callers compiled against the old card API. Reference art is deliberately unused.
        public void UseReference(Sprite source, Sprite mask, Material goldMaterial) { SetVerticesDirty(); }
        public void SetSilhouette() { silhouette=true; SetVerticesDirty(); }
        public void SetDialogue(bool spoken, bool originalSpeaker = true)
        {
            if(dialogue==spoken)return;
            dialogue=spoken; SetVerticesDirty();
        }
        public void SetAccent(float strength)
        {
            strength=Mathf.Clamp01(strength);
            if(Mathf.Abs(accent-strength)<.002f)return;
            accent=strength; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            if(r.width<4||r.height<4)return;
            if(!silhouette)Quad(vh,r,new Color(0,0,0,.5f));
            float pixel=1/Mathf.Max(.35f,canvas?canvas.scaleFactor:1f);
            Color copper=Color.Lerp(new Color(.68f,.54f,.34f,1),new Color(.91f,.82f,.66f,1),accent);
            if(dialogue)
            {
                // The title shares this baseline; no enclosing badge or full luminous border.
                Quad(vh,new Rect(r.xMin+r.width*.05f,r.yMin+r.height*.84f-pixel,r.width*.055f,2*pixel),copper);
                return;
            }
            // Incidental hints remain wordless and distinct from the bottom beat clock.
            Vector2 centre=r.center;float half=Mathf.Min(r.height*.18f,r.width*.09f);
            Quad(vh,new Rect(centre.x-half,centre.y-pixel,half*2,2*pixel),copper);
            Quad(vh,new Rect(centre.x-pixel,centre.y-half,2*pixel,half*2),copper);
            Quad(vh,new Rect(r.xMin+r.width*.20f,centre.y-pixel,r.width*.12f,2*pixel),copper);
            Quad(vh,new Rect(r.xMax-r.width*.32f,centre.y-pixel,r.width*.12f,2*pixel),copper);
        }

        static void Quad(VertexHelper vh,Rect r,Color ink)
        {
            int first=vh.currentVertCount;
            vh.AddVert(new Vector2(r.xMin,r.yMin),ink,Vector2.zero);
            vh.AddVert(new Vector2(r.xMin,r.yMax),ink,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax,r.yMax),ink,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax,r.yMin),ink,Vector2.zero);
            vh.AddTriangle(first,first+1,first+2);vh.AddTriangle(first,first+2,first+3);
        }
    }
}
