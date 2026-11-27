using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class WorldContactJudgment
    {
        struct WordFrame
        {
            public double time;
            public Vector3 point;
            public Quaternion rotation;
            public float width, pulse, sweep;
            public Color tint;
        }
        sealed class WordTrail
        {
            public readonly WordFrame[] frames = new WordFrame[32];
            public readonly Card[] ghosts = new Card[2];
            public int head, count;
            public Texture2D texture;
        }
        readonly Dictionary<Texture2D,Material> letteringMaterials = new Dictionary<Texture2D,Material>();
        static readonly int WordPulse=Shader.PropertyToID("_Pulse");
        static readonly int WordSweep=Shader.PropertyToID("_Sweep");
        static readonly int WordGhost=Shader.PropertyToID("_GhostStrength");
        RightSideMessagePresentation dialogue;
        readonly Vector3[] dialogueCorners=new Vector3[4];

        Vector3 AvoidDialogue(Camera camera,Vector3 at,Vector3 alternative,float frameWidth,float aspect)
        {
            if(!dialogue)dialogue=Object.FindAnyObjectByType<RightSideMessagePresentation>(FindObjectsInactive.Include);
            if(!dialogue || !dialogue.IsShowing || !dialogue.Panel.gameObject.activeInHierarchy)return at;
            var canvas=dialogue.GetComponentInParent<Canvas>();
            var uiCamera=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            dialogue.Panel.GetWorldCorners(dialogueCorners);
            Vector2 low=RectTransformUtility.WorldToScreenPoint(uiCamera,dialogueCorners[0]);
            Vector2 high=RectTransformUtility.WorldToScreenPoint(uiCamera,dialogueCorners[2]);
            var reserved=Rect.MinMaxRect(low.x/Screen.width-.014f,low.y/Screen.height-.025f,
                high.x/Screen.width+.014f,high.y/Screen.height+.025f);
            float halfWidth=frameWidth*.56f;
            float halfHeight=frameWidth*aspect*Screen.width/Screen.height*.70f;
            bool Overlap(Vector3 world)
            {
                Vector3 p=camera.WorldToViewportPoint(world);
                return reserved.Overlaps(Rect.MinMaxRect(p.x-halfWidth,p.y-halfHeight,p.x+halfWidth,p.y+halfHeight));
            }
            if(!Overlap(at))return at;
            if(!Overlap(alternative))return alternative;
            var below=camera.WorldToViewportPoint(at);
            below.y=Mathf.Max(.21f,reserved.yMin-halfHeight-.012f);
            return camera.ViewportToWorldPoint(below);
        }

        void PrepareLetteringMaterials()
        {
            foreach(var name in new[]{"Perfect","Good","Miss","Encore","Nice","Bravo"})
            {
                var texture=Load(name);
                var material=Resources.Load<Material>("Clockyard/ContactWords/Materials/"+name);
                if(texture && material) letteringMaterials[texture]=material;
                else Debug.LogError("Missing contact lettering asset: "+name,this);
            }
        }

        Card NewWordCard(string label,Transform parent)
        {
            var card=NewCard(label,parent);
            card.word=new WordTrail();
            card.renderer.sortingOrder=3;
            for(int i=0;i<2;i++)
            {
                card.word.ghosts[i]=NewCard(label+"_Afterimage"+(i+1),parent);
                card.word.ghosts[i].renderer.sortingOrder=2-i;
            }
            return card;
        }

        static void HideWord(Card card)
        {
            if(card==null)return;
            card.renderer.enabled=false;
            if(card.word==null)return;
            card.word.head=card.word.count=0;
            foreach(var echo in card.word.ghosts)echo.renderer.enabled=false;
        }

        void DrawWord(Card card,Vector3 point,Quaternion rotation,float width,Color tint,float age)
        {
            if(!card.image || tint.a<=.008f || !letteringMaterials.TryGetValue(card.image,out var material))
            {HideWord(card);return;}
            double now=game.Clock.AudioElapsed;
            var trail=card.word;
            if(trail.texture!=card.image || (trail.count>0 && now<trail.frames[trail.head].time))
                HideWord(card);
            trail.texture=card.image;
            card.renderer.sharedMaterial=material;
            var frame=new WordFrame{time=now,point=point,rotation=rotation,width=width,tint=tint,
                pulse=Mathf.Exp(-game.Clock.Phase*9f),sweep=Mathf.Clamp01(age/.32f)};
            PaintWord(card,frame,0);
            if(trail.count==0 || now-trail.frames[trail.head].time>=.003)
            {
                trail.head=(trail.head+1)%trail.frames.Length;
                trail.frames[trail.head]=frame;
                trail.count=Mathf.Min(trail.count+1,trail.frames.Length);
            }
            for(int i=0;i<2;i++)
            {
                var echo=trail.ghosts[i];
                bool sampled=RecallWord(trail,now-(i==0?.052:.104),out var past);
                echo.renderer.enabled=sampled;
                if(!sampled)continue;
                echo.image=card.image;echo.renderer.sharedMaterial=material;
                past.tint.a=Mathf.Min(past.tint.a,tint.a)*(i==0?.21f:.10f);
                // Genuine earlier transforms, not extra concentric outlines. Keep behind the live ink.
                past.point+=game.ActiveCamera.transform.forward*(.006f+.003f*i);
                PaintWord(echo,past,1);
            }
        }

        static void PaintWord(Card card,WordFrame frame,float ghost)
        {
            DrawCard(card,frame.point,frame.rotation,frame.width,frame.tint);
            card.props.SetFloat(WordPulse,frame.pulse);
            card.props.SetFloat(WordSweep,frame.sweep);
            card.props.SetFloat(WordGhost,ghost);
            card.renderer.SetPropertyBlock(card.props);
        }

        static bool RecallWord(WordTrail trail,double time,out WordFrame found)
        {
            var newer=trail.frames[trail.head];found=newer;
            for(int i=0;i<trail.count;i++)
            {
                var older=trail.frames[(trail.head-i+trail.frames.Length)%trail.frames.Length];
                if(older.time<=time)
                {
                    float t=(float)((time-older.time)/System.Math.Max(.000001,newer.time-older.time));
                    found=older;found.time=time;
                    found.point=Vector3.Lerp(older.point,newer.point,t);
                    found.rotation=Quaternion.Slerp(older.rotation,newer.rotation,t);
                    found.width=Mathf.Lerp(older.width,newer.width,t);
                    found.tint=Color.Lerp(older.tint,newer.tint,t);
                    found.pulse=Mathf.Lerp(older.pulse,newer.pulse,t);
                    found.sweep=Mathf.Lerp(older.sweep,newer.sweep,t);
                    return true;
                }
                newer=older;
            }
            return false;
        }
    }
}
