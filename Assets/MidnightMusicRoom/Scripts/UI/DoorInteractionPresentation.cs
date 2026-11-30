using UnityEngine;
using UnityEngine.UI;

namespace MidnightMusicRoom
{
    [DefaultExecutionOrder(30010)]
    public sealed class DoorInteractionPresentation : MonoBehaviour
    {
        [System.Serializable] sealed class AtlasEntry { public float x=0,y=0,width=0,height=0; }
        [System.Serializable] sealed class AtlasLayout { public AtlasEntry[] entries=System.Array.Empty<AtlasEntry>(); }
        FreeRhythmCombatController game;
        RectTransform host,root;
        Image key,progress,keyBacking;
        Sprite idle,active,ring;
        Material promptInk;
        public bool IsShowing => root && root.localScale.x>.01f;
        public float DisplayedProgress => progress?progress.fillAmount:0;
        public bool UsesStairSpaceArt => idle&&active&&ring;

        public static void Attach(FreeRhythmCombatController game,FreeCombatHud hud)
        {
            if(!hud||hud.GetComponentInChildren<DoorInteractionPresentation>(true))return;
            const string art="Clockyard/RhythmJumpV48/";
            var atlas=Resources.Load<Texture2D>(art+"JumpCueAtlas");
            var json=Resources.Load<TextAsset>(art+"JumpCueAtlas");
            var ink=Resources.Load<Material>(art+"JumpCueGlow");
            if(!atlas||!json||!ink)return;
            var layout=JsonUtility.FromJson<AtlasLayout>(json.text);
            if(layout==null||layout.entries==null||layout.entries.Length<5)return;
            var obj=new GameObject("DoorHoldPrompt",typeof(RectTransform));obj.transform.SetParent(hud.transform,false);
            var view=obj.AddComponent<DoorInteractionPresentation>();view.game=game;view.host=(RectTransform)hud.transform;
            view.root=(RectTransform)obj.transform;view.root.anchorMin=view.root.anchorMax=new Vector2(.5f,.5f);
            view.root.sizeDelta=new Vector2(220,280);view.root.pivot=new Vector2(.5f,.5f);
            // Door text must read against the bright brass door, while the shared stair art keeps its original gain.
            view.promptInk=new Material(ink){name="DoorHoldPrompt_Contrast"};
            view.promptInk.SetFloat("_InkIntensity",3.2f);
            view.idle=Slice(atlas,layout.entries[0],new Rect(0,0,1,1),"StairSpaceIdle_Reused");
            view.active=Slice(atlas,layout.entries[1],new Rect(0,0,1,1),"StairSpaceActive_Reused");
            // Centre the original gold ring's ink, then correct its source ellipse to a true circle.
            // Both the track and the radial fill sample the very same V48 pixels.
            view.ring=Slice(atlas,layout.entries[4],new Rect(.037f,.075f,.92f,.92f),"StairGoldRing_Reused");
            const float radius=74;
            var ringSize=new Vector2(radius*.92f/.341f,radius*.92f/.252f);
            var track=Picture(view.root,"HoldRingTrack",view.ring,view.promptInk,ringSize);track.color=new Color(1,1,1,.5f);
            view.progress=Picture(view.root,"HoldRingProgress",view.ring,view.promptInk,ringSize);
            view.progress.type=Image.Type.Filled;view.progress.fillMethod=Image.FillMethod.Radial360;
            view.progress.fillOrigin=(int)Image.Origin360.Top;view.progress.fillClockwise=true;view.progress.fillAmount=0;
            // Reuse the keycap's own alpha as a dark backing so brass highlights cannot wash out SPACE.
            view.keyBacking=Picture(view.root,"SpaceContrastBacking",view.idle,null,new Vector2(160,80));
            view.keyBacking.color=new Color(0,0,0,.94f);
            view.key=Picture(view.root,"StairSPACE",view.idle,view.promptInk,new Vector2(160,80));
            view.root.localScale=Vector3.zero;
        }
        static Sprite Slice(Texture2D atlas,AtlasEntry entry,Rect crop,string name)
        {
            var rect=new Rect((entry.x+crop.x*entry.width)*atlas.width,(entry.y+crop.y*entry.height)*atlas.height,
                crop.width*entry.width*atlas.width,crop.height*entry.height*atlas.height);
            var sprite=Sprite.Create(atlas,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);sprite.name=name;return sprite;
        }
        static Image Picture(RectTransform parent,string name,Sprite sprite,Material ink,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=size;
            var image=go.GetComponent<Image>();image.sprite=sprite;image.material=ink;image.raycastTarget=false;return image;
        }
        void LateUpdate()
        {
            if(!root||!game)return;
            bool visible=game.DoorPromptAvailable&&game.ActiveCamera;
            Vector3 v=visible?game.ActiveCamera.WorldToViewportPoint(game.DoorPromptWorld):Vector3.zero;
            visible=visible&&v.z>0&&v.x>.05f&&v.x<.95f&&v.y>.12f&&v.y<.88f;
            root.localScale=visible?Vector3.one:Vector3.zero;
            if(!visible)return;
            root.anchoredPosition=new Vector2((v.x-.5f)*host.rect.width,(v.y-.5f)*host.rect.height);
            float held=game.DoorHoldProgress;progress.fillAmount=held;key.sprite=held>.001f?active:idle;
            keyBacking.sprite=key.sprite;
        }
        void OnDestroy()
        {if(idle)Destroy(idle);if(active)Destroy(active);if(ring)Destroy(ring);if(promptInk)Destroy(promptInk);}
    }
}
