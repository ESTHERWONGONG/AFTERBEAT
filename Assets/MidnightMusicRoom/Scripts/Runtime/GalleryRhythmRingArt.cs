using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace MidnightMusicRoom
{
    /// <summary>Sprite-only presentation of the existing gallery score. No timing, collision or input ownership.</summary>
    public sealed class GalleryRhythmRingArt : MonoBehaviour
    {
        [Serializable] sealed class Entry { public float x=0,y=0,width=0,height=0; }
        [Serializable] sealed class Layout { public Entry[] entries=Array.Empty<Entry>(); }
        sealed class Ink { public SpriteRenderer renderer;public Sprite sprite;public float radiusX,radiusY; }
        Ink target,approach,star,particles,ripple;Ink[] inks=Array.Empty<Ink>();Texture2D atlas;Layout layout;Material material;MaterialPropertyBlock block;
        FreeRhythmCombatController game;float previousBurst;bool showing;
        public bool Ready {get;private set;}
        public int OverlapFlashes {get;private set;}
        public float TargetRadius {get;private set;}
        public float ApproachRadius {get;private set;}
        public float Burst {get;private set;}
        public Vector3 Center=>transform.position;
        public static GalleryRhythmRingArt Create(Transform parent,int station)
        {
            var go=new GameObject("Arch_Rhythm_Sprites_"+station);go.layer=2;go.transform.SetParent(parent,false);
            var art=go.AddComponent<GalleryRhythmRingArt>();art.Initialize();return art;
        }
        void Initialize()
        {
            atlas=Resources.Load<Texture2D>("Clockyard/RhythmJumpV48/JumpCueAtlas");
            var json=Resources.Load<TextAsset>("Clockyard/RhythmJumpV48/JumpCueAtlas");
            material=Resources.Load<Material>("Clockyard/ArchRhythmV49/ArchRingGlow");
            if(!atlas||!json||!material)return;
            layout=JsonUtility.FromJson<Layout>(json.text);if(layout==null||layout.entries.Length!=10)return;
            block=new MaterialPropertyBlock();game=FindAnyObjectByType<FreeRhythmCombatController>();
            target=Make("WarmGold_Inner_05",4,new Vector2(.497f,.535f),new Vector2(.341f,.252f),new Rect(0,0,1,1));
            approach=Make("ColdBlue_Outer_04",3,new Vector2(.506f,.539f),new Vector2(.359f,.279f),new Rect(0,0,1,1));
            star=Make("Overlap_Star_08",7,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Rect(0,0,1,1));
            particles=Make("Overlap_Sparks_09",8,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Rect(0,0,1,1));
            ripple=Make("Overlap_Ripple_10",9,new Vector2(.727f,.510f),new Vector2(.178f,.151f),new Rect(.47f,.10f,.52f,.88f));
            inks=new[]{target,approach,star,particles,ripple};Ready=true;Hide();
        }
        Ink Make(string label,int index,Vector2 centre,Vector2 ellipseRadius,Rect crop)
        {
            var e=layout.entries[index];float width=e.width*atlas.width,height=e.height*atlas.height;
            var rect=new Rect((e.x+crop.x*e.width)*atlas.width,(e.y+crop.y*e.height)*atlas.height,crop.width*width,crop.height*height);
            var pivot=new Vector2((centre.x-crop.x)/crop.width,(centre.y-crop.y)/crop.height);
            var sprite=Sprite.Create(atlas,rect,pivot,100,0,SpriteMeshType.FullRect);sprite.name=label;
            var go=new GameObject(label,typeof(SpriteRenderer));go.layer=2;go.transform.SetParent(transform,false);
            var renderer=go.GetComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return new Ink{renderer=renderer,sprite=sprite,radiusX=ellipseRadius.x*width/100,radiusY=ellipseRadius.y*height/100};
        }
        void Draw(Ink ink,float radius,Color tint,float glow,bool visible)
        {
            ink.renderer.enabled=visible&&tint.a>.001f;
            ink.renderer.transform.localPosition=Vector3.zero;
            // Independent X/Y scale corrects the photographed ellipse; the visible ring is a circle.
            ink.renderer.transform.localScale=new Vector3(radius/ink.radiusX,radius/ink.radiusY,1);
            block.Clear();block.SetColor("_Tint",tint);block.SetFloat("_Glow",glow);ink.renderer.SetPropertyBlock(block);
        }
        public void Show(Vector3 center,float radius,float outer,bool ringsVisible,float burst)
        {
            if(!Ready)return;
            transform.position=center;TargetRadius=radius;ApproachRadius=outer;Burst=burst;
            if(burst>0&&previousBurst<=0)OverlapFlashes++;previousBurst=burst;
            showing=ringsVisible||burst>0;
            float flash=Mathf.Pow(Mathf.Clamp01((burst-.64f)/.36f),1.4f);
            Draw(target,radius,new Color(1,1,1,burst>0?burst:.82f),1.05f+flash*2.3f,ringsVisible);
            Draw(approach,outer,new Color(.26f,.61f,1,burst>0?burst:.92f),1.55f+flash*2.8f,ringsVisible);
            Draw(star,.13f+flash*.08f,new Color(1,.85f,.56f,flash),2.4f,burst>0);
            Draw(particles,.28f+(1-burst)*.13f,new Color(1,.85f,.62f,burst*burst*.48f),1.2f,burst>0);
            Draw(ripple,radius+(1-burst)*.18f,new Color(1,.91f,.73f,burst*burst*.55f),1.5f,burst>0);
            FaceCamera();
        }
        void FaceCamera(){if(showing&&game&&game.ActiveCamera)transform.rotation=game.ActiveCamera.transform.rotation;}
        void LateUpdate(){FaceCamera();}
        public void Hide()
        {
            showing=false;previousBurst=0;Burst=0;
            foreach(var ink in inks)if(ink!=null&&ink.renderer)ink.renderer.enabled=false;
        }
        void OnDisable(){Hide();}
        void OnDestroy(){foreach(var ink in inks)if(ink!=null&&ink.sprite)Destroy(ink.sprite);}
    }
}
