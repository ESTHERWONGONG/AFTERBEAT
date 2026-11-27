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
    /// <summary>Two floor-plane rings on the next actual slab. One DSP downbeat bursts gold, then clears before the next approach.</summary>
    internal sealed class BeatStairTimingRings : UnityEngine.UI.MaskableGraphic
    {
        FreeRhythmCombatController game;RectTransform root;CanvasGroup group;Camera view,canvasCamera;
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
            // The existing side card owns the SPACE label; this marker contains only light on the floor.
            return cue;
        }
        void LateUpdate()
        {
            var route=game?game.BeatStairRoute:null;
            if(route==null||game.Clock==null||!game.ActiveCamera){group.alpha=0;return;}
            double song=game.Clock.AudioElapsed;
            if(!double.IsNaN(previousSong)&&song<previousSong-.001)
            {lastBurstBeat=int.MinValue;burstAt=double.NegativeInfinity;burstPlatform=-1;BurstCount=0;}
            bool running=game.HasStarted&&!game.Rules.Dead&&!game.Rules.Won&&!game.TutorialCameraActive&&!game.TutorialTransitionActive&&!game.BossEntryTransitionActive;
            if(game.Paused){group.alpha=0;return;} // DSP is frozen; do not replay a burst on resume.
            int stride=route.JumpBeatStride,phase=route.JumpBeatPhase;
            int accent=(int)System.Math.Floor((game.Clock.CurrentBeat-phase)/(double)stride)*stride+phase;
            double accentAt=game.musicTrack.BeatTime(System.Math.Max(0,accent));
            double age=accent<0?double.PositiveInfinity:song-accentAt;
            bool crossed=double.IsNaN(previousSong)?age>=0&&age<.035:previousSong<accentAt&&song>=accentAt;
            if(running&&route.CueVisible&&accent>=0&&lastBurstBeat!=accent&&crossed&&age<BurstDuration)
            {lastBurstBeat=accent;burstAt=accentAt;burstPlatform=route.CuePlatformIndex;BurstCount++;}
            previousSong=song;
            burstAge=(float)(song-burstAt);
            drawBurst=running&&burstPlatform>=0&&burstAge>=0&&burstAge<BurstDuration&&
                (ClockyardBeatStairRoute.InLane(game.PlayerPosition)||route.JumpActive||route.CueVisible);
            if(!running||(!route.CueVisible&&!drawBurst)){group.alpha=0;return;}
            // Hold the burst on its destination while the player leaves; never move old sparks to the next slab.
            center=drawBurst?route.CuePlatformCenter(burstPlatform,song):route.CueWorldPosition;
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
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper v)
        {
            v.Clear();if(!view||!root)return;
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
