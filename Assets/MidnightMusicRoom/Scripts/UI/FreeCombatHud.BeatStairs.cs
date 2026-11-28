using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace MidnightMusicRoom
{
    public sealed partial class FreeCombatHud
    {
        BeatStairHintKeycap beatStairKeycap;
        BeatStairTimingRings beatStairRings;
        public bool ShowBeatStairHint(double songTime)
        {
            if(!beatStairRings)
            {
                beatStairRings=BeatStairTimingRings.Create((RectTransform)transform,observedGame,dialogueFace?dialogueFace:font);
                beatStairRings.transform.SetSiblingIndex(modal.transform.GetSiblingIndex());
            }
            if(messages==null||!messages.Show("beat-stair-intro","Match the rings.\nSPACE to jump.",RightSideMessagePresentation.MessageKind.Dialogue,songTime,"Downbeat Steps",12))return false;
            if(!beatStairKeycap)
            {
                var go=new GameObject("BeatSteps_ExistingCardKeycap",typeof(RectTransform),typeof(CanvasRenderer),typeof(CanvasGroup));
                var rect=(RectTransform)go.transform;rect.SetParent(messages.Panel,false);
                rect.anchorMin=new Vector2(.72f,.18f);rect.anchorMax=new Vector2(.87f,.40f);rect.offsetMin=rect.offsetMax=Vector2.zero;
                beatStairKeycap=go.AddComponent<BeatStairHintKeycap>();beatStairKeycap.raycastTarget=false;beatStairKeycap.Bind(messages);
                var label=new GameObject("SPACE",typeof(RectTransform),typeof(TextMeshProUGUI));var r=(RectTransform)label.transform;r.SetParent(rect,false);
                r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
                var text=label.GetComponent<TextMeshProUGUI>();text.font=dialogueFace?dialogueFace:font;text.text="SPACE";
                text.enableAutoSizing=true;text.fontSizeMin=10;text.fontSizeMax=17;text.alignment=TextAlignmentOptions.Center;text.color=LessonGoldMesh.Pale;text.raycastTarget=false;
            }
            return true;
        }
    }
    /// <summary>Depth-tested floor rings on the next real slab, DSP overlap glint, and a distinct successful-jump ripple.</summary>
    internal sealed class BeatStairTimingRings : UnityEngine.UI.MaskableGraphic
    {
        FreeRhythmCombatController game;RectTransform root;CanvasGroup group;Camera view,canvasCamera;
        [System.Serializable] sealed class AtlasEntry {public float x=0,y=0,width=0,height=0;}
        [System.Serializable] sealed class AtlasLayout {public AtlasEntry[] entries=System.Array.Empty<AtlasEntry>();}
        Texture2D jumpAtlas;AtlasLayout atlasLayout;
        GameObject worldCue;Mesh worldMesh;MeshRenderer worldRenderer;readonly VertexHelper worldVertices=new VertexHelper();
        public override Texture mainTexture=>jumpAtlas?jumpAtlas:base.mainTexture;
        double hitAt=double.NegativeInfinity;int hitPlatform=-1,seenAccepted=-1;float hitAge;bool drawHit;
        internal const float HitDuration=.50f;
        internal int SuccessfulBurstCount {get;private set;}
        internal bool HitVisible=>drawHit;
        Vector3 center;Vector2 projectedCenter;float distance,ringAlpha,burstAge;bool accepts,drawBurst;
        double previousSong=double.NaN,burstAt=double.NegativeInfinity;int burstPlatform=-1,lastBurstBeat=int.MinValue;
        // Diagnostics are read-only and use the same rendered clock/anchor; no independent animation timer.
        internal int BurstCount {get;private set;}
        internal int BurstBeat=>lastBurstBeat;
        internal float RingAlpha=>ringAlpha;
        internal bool BurstVisible=>drawBurst;
        internal Vector3 DisplayWorldCenter=>center;
        internal const float RingRadius=.55f,ApproachRadius=.83f,BurstDuration=.36f,QuietUntil=.46f;
        static readonly Color Blue=new Color(.40f,.70f,.91f,1);
        internal static BeatStairTimingRings Create(RectTransform parent,FreeRhythmCombatController owner,TMP_FontAsset font)
        {
            var g=new GameObject("BeatSteps_DSP_Overlap",typeof(RectTransform),typeof(CanvasRenderer),typeof(CanvasGroup));
            var r=(RectTransform)g.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(384,384);
            var cue=g.AddComponent<BeatStairTimingRings>();cue.root=parent;cue.game=owner;cue.raycastTarget=false;
            cue.group=g.GetComponent<CanvasGroup>();cue.group.blocksRaycasts=cue.group.interactable=false;cue.group.alpha=0;
            cue.jumpAtlas=Resources.Load<Texture2D>("Clockyard/RhythmJumpV48/JumpCueAtlas");
            var layout=Resources.Load<TextAsset>("Clockyard/RhythmJumpV48/JumpCueAtlas");
            var ink=Resources.Load<Material>("Clockyard/RhythmJumpV48/JumpCueGlow");
            if(cue.jumpAtlas&&layout&&ink)
            {
                cue.atlasLayout=JsonUtility.FromJson<AtlasLayout>(layout.text);
                if(cue.atlasLayout!=null&&cue.atlasLayout.entries!=null&&cue.atlasLayout.entries.Length==10)cue.material=ink;
                else {cue.jumpAtlas=null;cue.atlasLayout=null;}
            }
            else cue.jumpAtlas=null;
            return cue;
        }
        void LateUpdate()
        {
            if(worldRenderer)worldRenderer.enabled=false;
            var route=game?game.BeatStairRoute:null;
            if(route==null||game.Clock==null||!game.ActiveCamera){group.alpha=0;return;}
            double song=game.Clock.AudioElapsed;
            if(!double.IsNaN(previousSong)&&song<previousSong-.001)
            {lastBurstBeat=int.MinValue;burstAt=double.NegativeInfinity;burstPlatform=-1;BurstCount=0;hitAt=double.NegativeInfinity;hitPlatform=-1;seenAccepted=-1;SuccessfulBurstCount=0;}
            bool running=game.HasStarted&&!game.Rules.Dead&&!game.Rules.Won&&!game.TutorialCameraActive&&!game.TutorialTransitionActive&&!game.BossEntryTransitionActive;
            if(game.Paused){group.alpha=0;return;} // DSP is frozen; do not replay a burst on resume.
            int stride=route.JumpBeatStride,phase=route.JumpBeatPhase;
            int accent=(int)System.Math.Floor((game.Clock.CurrentBeat-phase)/(double)stride)*stride+phase;
            double accentAt=game.musicTrack.BeatTime(System.Math.Max(0,accent));
            double age=accent<0?double.PositiveInfinity:song-accentAt;
            bool crossed=double.IsNaN(previousSong)?age>=0&&age<.035:previousSong<accentAt&&song>=accentAt;
            if(running&&route.CueVisible&&accent>=0&&lastBurstBeat!=accent&&crossed&&age<BurstDuration)
            {lastBurstBeat=accent;burstAt=accentAt;burstPlatform=route.CuePlatformIndex;BurstCount++;}
            if(seenAccepted<0||route.AcceptedJumps<seenAccepted)seenAccepted=route.AcceptedJumps;
            if(running&&route.AcceptedJumps>seenAccepted)
            {
                hitAt=System.Math.Max(song,route.TimingCue.at);hitPlatform=route.CuePlatformIndex;
                SuccessfulBurstCount+=route.AcceptedJumps-seenAccepted;
            }
            seenAccepted=route.AcceptedJumps;hitAge=(float)(song-hitAt);
            drawHit=running&&hitPlatform>=0&&hitAge>=0&&hitAge<HitDuration&&
                (ClockyardBeatStairRoute.InLane(game.PlayerPosition)||route.JumpActive||route.CueVisible);
            previousSong=song;
            burstAge=(float)(song-burstAt);
            drawBurst=running&&burstPlatform>=0&&burstAge>=0&&burstAge<BurstDuration&&
                (ClockyardBeatStairRoute.InLane(game.PlayerPosition)||route.JumpActive||route.CueVisible);
            if(!running||(!route.CueVisible&&!drawBurst&&!drawHit)){group.alpha=0;return;}
            // Hold the burst on its destination while the player leaves; never move old sparks to the next slab.
            center=drawHit?route.CuePlatformCenter(hitPlatform,song):drawBurst?route.CuePlatformCenter(burstPlatform,song):route.CueWorldPosition;
            view=game.ActiveCamera;var canvas=root.GetComponentInParent<Canvas>();
            canvasCamera=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            var screen=view.WorldToScreenPoint(center);
            if(screen.z<=view.nearClipPlane||screen.x<0||screen.x>Screen.width||screen.y<0||screen.y>Screen.height||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,canvasCamera,out projectedCenter))
            {group.alpha=0;return;}
            // No edge clamping: the light always remains on the world centre it explains.
            rectTransform.anchoredPosition=projectedCenter;group.alpha=1;
            var timing=route.TimingCue;distance=Mathf.Clamp01((float)timing.RingDistance(song));accepts=timing.accepts;
            if(age>=0&&age<QuietUntil)
                ringAlpha=age<.12?1-Mathf.SmoothStep(0,1,(float)age/.12f):0;
            else ringAlpha=Mathf.SmoothStep(0,1,(float)(age-QuietUntil)/.14f);
            if(!route.CueVisible)ringAlpha=0;
            if(jumpAtlas&&atlasLayout!=null)UpdateWorldCue();
            SetVerticesDirty();
        }
        bool Project(Vector3 p,out Vector2 local)
        {
            var screen=view.WorldToScreenPoint(p);local=Vector2.zero;
            if(screen.z<=view.nearClipPlane||!RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,canvasCamera,out var point))return false;
            local=point-projectedCenter;return true;
        }
        void FloorRing(UnityEngine.UI.VertexHelper v,float radius,float width,Color ink)
        {
            const int count=64;Vector2 previous=Vector2.zero;bool valid=false;
            for(int i=0;i<=count;i++)
            {
                float angle=i*Mathf.PI*2/count;
                bool next=Project(center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius,out var p);
                if(valid&&next)LessonGoldMesh.Line(v,previous,p,width,ink);
                previous=p;valid=next;
            }
        }
        void TexturedQuad(UnityEngine.UI.VertexHelper v,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Rect uv,Color ink)
        {
            int n=v.currentVertCount;
            v.AddVert(a,ink,new Vector2(uv.xMin,uv.yMin));v.AddVert(b,ink,new Vector2(uv.xMin,uv.yMax));
            v.AddVert(c,ink,new Vector2(uv.xMax,uv.yMax));v.AddVert(d,ink,new Vector2(uv.xMax,uv.yMin));
            v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
        }
        Rect AtlasRect(int index,Rect source)
        {
            var a=atlasLayout.entries[index];return new Rect(a.x+source.x*a.width,a.y+source.y*a.height,source.width*a.width,source.height*a.height);
        }
        void FloorSprite(UnityEngine.UI.VertexHelper v,int index,float radius,Color ink,Vector2 ellipseCenter,Vector2 ellipseRadius,Rect crop)
        {
            if(ink.a<.001f)return;
            Vector3 right=Vector3.ProjectOnPlane(view.transform.right,Vector3.up).normalized;
            Vector3 forward=Vector3.Cross(right,Vector3.up);
            const int divisions=8;
            for(int y=0;y<divisions;y++)for(int x=0;x<divisions;x++)
            {
                float u0=crop.x+crop.width*x/divisions,u1=crop.x+crop.width*(x+1)/divisions;
                float v0=crop.y+crop.height*y/divisions,v1=crop.y+crop.height*(y+1)/divisions;
                Vector3 At(float u,float t)=>center+right*((u-ellipseCenter.x)/ellipseRadius.x*radius)+forward*((t-ellipseCenter.y)/ellipseRadius.y*radius);
                TexturedQuad(v,At(u0,v0),At(u0,v1),At(u1,v1),At(u1,v0),AtlasRect(index,new Rect(u0,v0,u1-u0,v1-v0)),ink);
            }
        }
        void Billboard(UnityEngine.UI.VertexHelper v,int index,Vector3 at,float width,float height,Color ink)
        {
            if(ink.a<.001f)return;
            Vector3 right=view.transform.right*(width*.5f),up=view.transform.up*(height*.5f);
            TexturedQuad(v,at-right-up,at-right+up,at+right+up,at+right-up,AtlasRect(index,new Rect(0,0,1,1)),ink);
        }
        void UpdateWorldCue()
        {
            if(!worldCue)
            {
                worldCue=new GameObject("BeatSteps_WorldLuminousCue",typeof(MeshFilter),typeof(MeshRenderer));
                worldMesh=new Mesh{name="BeatSteps_PooledWorldMesh"};worldMesh.MarkDynamic();
                worldCue.GetComponent<MeshFilter>().sharedMesh=worldMesh;worldRenderer=worldCue.GetComponent<MeshRenderer>();
                worldRenderer.sharedMaterial=material;worldRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                worldRenderer.receiveShadows=false;worldRenderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                worldRenderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            worldVertices.Clear();DrawTexturedCue(worldVertices);worldVertices.FillMesh(worldMesh);
            worldRenderer.enabled=group.alpha>.001f&&worldMesh.vertexCount>0;
        }
        protected override void OnDisable()
        {if(worldRenderer)worldRenderer.enabled=false;base.OnDisable();}
        protected override void OnDestroy()
        {
            if(worldCue)Destroy(worldCue);if(worldMesh)Destroy(worldMesh);worldVertices.Dispose();base.OnDestroy();
        }
        void DrawTexturedCue(UnityEngine.UI.VertexHelper v)
        {
            var full=new Rect(0,0,1,1);var targetCenter=new Vector2(.497f,.535f);var targetRadius=new Vector2(.341f,.252f);
            if(ringAlpha>.001f)
            {
                FloorSprite(v,4,RingRadius,LessonGoldMesh.Alpha(Color.white,ringAlpha*(accepts?1:.82f)),targetCenter,targetRadius,full);
                FloorSprite(v,3,Mathf.Lerp(RingRadius,ApproachRadius,distance),LessonGoldMesh.Alpha(accepts?new Color(1,.83f,.48f):Color.white,ringAlpha),new Vector2(.506f,.539f),new Vector2(.359f,.279f),full);
                FloorSprite(v,5,RingRadius*1.35f,LessonGoldMesh.Alpha(Color.white,ringAlpha*(accepts?.75f:.38f)),new Vector2(.504f,.591f),new Vector2(.412f,.314f),full);
                Vector3 right=Vector3.ProjectOnPlane(view.transform.right,Vector3.up).normalized;
                for(int side=-1;side<=1;side+=2)
                    Billboard(v,6,center+right*(side*.38f)+Vector3.up*.41f,.32f,.90f,LessonGoldMesh.Alpha(Color.white,ringAlpha*(accepts?.38f:.10f)));
                Billboard(v,accepts?1:0,center+Vector3.up*.96f,1.18f,.61f,LessonGoldMesh.Alpha(Color.white,ringAlpha*(accepts?1:.62f)));
            }
            if(drawBurst&&!drawHit)
            {
                // Musical overlap glints even without input; only accepted jumps earn the expanding hit wave.
                float fade=1-Mathf.Clamp01(burstAge/BurstDuration);
                FloorSprite(v,4,RingRadius,LessonGoldMesh.Alpha(Color.white,fade*.85f),targetCenter,targetRadius,full);
                Billboard(v,1,center+Vector3.up*.96f,1.18f,.61f,LessonGoldMesh.Alpha(Color.white,fade*.70f));
            }
            if(!drawHit)return;
            float t=Mathf.Clamp01(hitAge/HitDuration),fadeHit=(1-t)*(1-t);
            FloorSprite(v,9,RingRadius+.36f*Mathf.Sin(t*Mathf.PI*.5f),LessonGoldMesh.Alpha(Color.white,fadeHit),new Vector2(.727f,.510f),new Vector2(.178f,.151f),new Rect(.47f,.10f,.52f,.88f));
            Billboard(v,2,center+Vector3.up*(.96f+t*.12f),1.18f,.62f,LessonGoldMesh.Alpha(Color.white,fadeHit));
            Billboard(v,8,center+Vector3.up*(.30f+t*.35f),1.0f,1.12f,LessonGoldMesh.Alpha(Color.white,fadeHit*.72f));
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f;var at=center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(.36f+.20f*t)+Vector3.up*(.12f+.25f*Mathf.Sin(t*Mathf.PI));
                Billboard(v,7,at,.16f*(1-t)+.04f,.17f*(1-t)+.04f,LessonGoldMesh.Alpha(Color.white,fadeHit));
            }
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper v)
        {
            v.Clear();if(!view||!root)return;
            if(jumpAtlas&&atlasLayout!=null)return; // Real floor mesh supplies depth-tested luminous ink.
            var gold=LessonGoldMesh.Gold;var color=accepts?gold:Blue;
            if(ringAlpha>.001f)
            {
                FloorRing(v,RingRadius,accepts?2.2f:1.35f,LessonGoldMesh.Alpha(gold,ringAlpha*(accepts?1:.72f)));
                FloorRing(v,Mathf.Lerp(RingRadius,ApproachRadius,distance),accepts?2.6f:1.7f,LessonGoldMesh.Alpha(color,ringAlpha*(accepts?1:.88f)));
                // Scale the core in the same perspective as the platform, keeping distant cues subordinate.
                if(Project(center+Vector3.right*.07f,out var rim))
                {
                    float r=Mathf.Clamp(rim.magnitude,2.5f,10);
                    LessonGoldMesh.Star(v,Vector2.zero,r*(accepts?1.8f:1),LessonGoldMesh.Alpha(LessonGoldMesh.Pale,ringAlpha*.9f));
                }
            }
            if(!drawBurst)return;
            float t=Mathf.Clamp01(burstAge/BurstDuration),fade=(1-t)*(1-t);
            FloorRing(v,RingRadius+Mathf.Sin(t*Mathf.PI*.5f)*.25f,2.8f*(1-t)+.4f,LessonGoldMesh.Alpha(gold,fade));
            // Deterministic pooled geometry: 14 small golden sparks, no allocations or ParticleSystem per beat.
            for(int i=0;i<14;i++)
            {
                float angle=(i*137.508f+lastBurstBeat*17)*Mathf.Deg2Rad;
                float travel=(.22f+(i%4)*.09f)*Mathf.Sin(t*Mathf.PI*.5f);
                float rise=(.32f+(i%3)*.12f)*Mathf.Sin(t*Mathf.PI);
                Vector3 dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var world=center+dir*travel+Vector3.up*rise;
                var tail=center+dir*Mathf.Max(0,travel-.12f*(1-t))+Vector3.up*Mathf.Max(0,rise-.09f*(1-t));
                if(Project(world,out var tip)&&Project(tail,out var from))
                {
                    LessonGoldMesh.Line(v,from,tip,1.6f*(1-t)+.35f,LessonGoldMesh.Alpha(gold,fade));
                    LessonGoldMesh.Star(v,tip,2.5f*(1-t)+.6f,LessonGoldMesh.Alpha(LessonGoldMesh.Pale,fade));
                }
            }
            LessonGoldMesh.Star(v,Vector2.zero,19*(1-t)+2,LessonGoldMesh.Alpha(LessonGoldMesh.Pale,fade));
        }
    }
    internal sealed class BeatStairHintKeycap : MaskableGraphic
    {
        RightSideMessagePresentation owner;CanvasGroup group;
        internal void Bind(RightSideMessagePresentation value){owner=value;group=GetComponent<CanvasGroup>();group.interactable=group.blocksRaycasts=false;}
        void LateUpdate(){if(group)group.alpha=owner&&owner.IsShowing&&owner.CurrentId=="beat-stair-intro"?1:0;}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();var r=rectTransform.rect;var a=r.min+Vector2.one*2;var b=r.max-Vector2.one*2;
            var ink=LessonGoldMesh.Alpha(LessonGoldMesh.Gold,.9f);
            LessonGoldMesh.Line(v,a,new Vector2(b.x,a.y),1.2f,ink);LessonGoldMesh.Line(v,new Vector2(b.x,a.y),b,1.2f,ink);
            LessonGoldMesh.Line(v,b,new Vector2(a.x,b.y),1.2f,ink);LessonGoldMesh.Line(v,new Vector2(a.x,b.y),a,1.2f,ink);
        }
    }
}
