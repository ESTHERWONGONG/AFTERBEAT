using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Reads the existing attack schedule and one-use counter state. Never submits or judges input.
    [DefaultExecutionOrder(30020)]
    public sealed class DefenceTimingPresentation : MonoBehaviour
    {
        FreeRhythmCombatController game;
        RectTransform canvas, badge;
        CanvasGroup group;
        DefenceTimingGraphic rim;
        TextMeshProUGUI key, caption;
        RawImage shield;
        Material lettering, flashInk;
        readonly List<Sprite> ownedSprites=new List<Sprite>();
        readonly List<Flash> flashes=new List<Flash>();
        public string VisibleState { get; private set; }="Hidden";
        public string VisibleKey => group&&group.alpha>0?key.text:"";
        public bool TimingFlashVisible { get; private set; }
        public bool PreciseTimingNow { get; private set; }
        public float DisplayProgress { get; private set; }
        public Vector3 TimingFlashWorld { get; private set; }
        public int VisibleEnemyId { get; private set; }=-1;
        double lastSong=-100;
        sealed class Flash
        {
            public FreeRhythmCombatController.FreeEnemy enemy;
            public SpriteRenderer renderer;
            public Transform limb;
            public Renderer[] body;
            public int beat=-1;
            public double at=-100;
        }

        public static DefenceTimingPresentation Attach(FreeRhythmCombatController owner,FreeCombatHud hud)
        {
            var present=hud.GetComponentInChildren<DefenceTimingPresentation>(true);if(present)return present;
            var obj=new GameObject("DefenceTimingCue",typeof(RectTransform),typeof(CanvasGroup));obj.transform.SetParent(hud.transform,false);
            var view=obj.AddComponent<DefenceTimingPresentation>();view.game=owner;view.canvas=(RectTransform)hud.transform;view.badge=(RectTransform)obj.transform;
            view.badge.anchorMin=view.badge.anchorMax=view.badge.pivot=Vector2.one*.5f;view.badge.sizeDelta=new Vector2(160,150);
            view.group=obj.GetComponent<CanvasGroup>();view.group.interactable=view.group.blocksRaycasts=false;view.group.alpha=0;
            view.Build();return view;
        }
        RectTransform Child(string name,Vector2 size,Vector2 at)
        {
            var obj=new GameObject(name,typeof(RectTransform));obj.transform.SetParent(badge,false);var r=(RectTransform)obj.transform;
            r.anchorMin=r.anchorMax=r.pivot=Vector2.one*.5f;r.sizeDelta=size;r.anchoredPosition=at;return r;
        }
        void Build()
        {
            rim=Child("GoldTimingInlay",new Vector2(150,150),Vector2.zero).gameObject.AddComponent<DefenceTimingGraphic>();rim.raycastTarget=false;
            var face=Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF")??TMP_Settings.defaultFontAsset;
            if(face&&face.material){lettering=new Material(face.material){name="DefenceKey_Contrast"};lettering.SetColor("_OutlineColor",new Color(.02f,.012f,.008f,1));lettering.SetFloat("_OutlineWidth",.17f);lettering.EnableKeyword("OUTLINE_ON");}
            key=Label("ActionKey",face,29,new Vector2(124,48),new Vector2(0,-9));
            caption=Label("Reward",face,12,new Vector2(150,26),new Vector2(0,-64));
            shield=Child("GuardShield",new Vector2(36,40),new Vector2(0,33)).gameObject.AddComponent<RawImage>();
            shield.texture=Resources.Load<Texture2D>("Clockyard/ContactWords/GuardShield");shield.raycastTarget=false;
            flashInk=new Material(Resources.Load<Shader>("MidnightHUD/WorldBeatNotes")){name="EnemyTiming_RedFlash"};
            flashInk.SetColor("_Tint",new Color(3.8f,.13f,.055f,1));
            var tex=Resources.Load<Texture2D>("MidnightHUD/hit_spark");
            if(tex)
            {
                var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100);ownedSprites.Add(sprite);
                foreach(var e in game.Enemies)
                {
                    var obj=new GameObject("AttackHandTimingFlash");obj.transform.SetParent(e.Root,false);
                    var sr=obj.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.sharedMaterial=flashInk;sr.shadowCastingMode=ShadowCastingMode.Off;sr.receiveShadows=false;sr.enabled=false;
                    flashes.Add(new Flash{enemy=e,renderer=sr,body=e.Root.GetComponentsInChildren<Renderer>()});
                }
            }
        }
        TextMeshProUGUI Label(string name,TMP_FontAsset face,int size,Vector2 bounds,Vector2 at)
        {
            var text=Child(name,bounds,at).gameObject.AddComponent<TextMeshProUGUI>();text.font=face;if(lettering)text.fontSharedMaterial=lettering;
            text.fontSize=size;text.alignment=TextAlignmentOptions.Center;text.color=new Color(1,.94f,.72f,1);text.raycastTarget=false;
            text.textWrappingMode=TextWrappingModes.NoWrap;return text;
        }
        bool Active => game&&game.Clock!=null&&game.HasStarted&&!game.Paused&&!game.Rules.Dead&&!game.Rules.Won&&game.OnboardingAbilitiesUnlocked&&
            !game.StoryIntroActive&&!game.TutorialCameraActive&&!game.TutorialTransitionActive&&!game.BossEntryTransitionActive&&game.ActiveCamera;
        bool Timing(FreeRhythmCombatController.FreeEnemy e,out double remaining,out bool dodge)
        {
            remaining=0;dodge=false;
            if(!e.IsAlive||!e.Root.gameObject.activeInHierarchy||!game.HasCombatLineTo(e)||(game.Encounter!=null&&!game.Encounter.IsCombatActive(e)))return false;
            if(Vector3.ProjectOnPlane(e.Root.position-game.PlayerPosition,Vector3.up).sqrMagnitude>64)return false;
            if(e.BossRushPhase==2)
            {
                if(e.RushHitConsumed)return false;
                var delta=Vector3.ProjectOnPlane(game.PlayerPosition-e.Root.position,Vector3.up);float along=Vector3.Dot(delta,e.RushDirection);
                var body=game.PlayerRoot.GetComponent<CharacterController>();float width=e.Body.radius+body.radius+.18f;
                if(along<0||(delta-e.RushDirection*along).magnitude>width)return false;
                remaining=(along-width)/Math.Max(.1,e.RushDistance/game.musicTrack.Interval(e.RushLaunchBeat));dodge=true;
                return remaining>=-.025&&remaining<=game.musicTrack.Interval(e.RushLaunchBeat);
            }
            if(!e.Telegraphing||e.ResolveBeat<0)return false;
            remaining=game.musicTrack.BeatTime(e.ResolveBeat)-game.Clock.AudioElapsed;
            dodge=game.AttackUnblockable(e)||game.TutorialDodgeExercise;
            return remaining>=-.025&&remaining<=game.musicTrack.Interval(e.ResolveBeat);
        }
        Vector3 LimbPoint(Flash f)
        {
            var e=f.enemy;var m=e.PuppetMotion;var a=m?m.modelAnimator:null;
            if(a&&a.isHuman)f.limb=a.GetBoneTransform(!e.PlaysDrumPhrase&&!e.IsBoss&&m.SelectedStrikeSlot!=6?HumanBodyBones.RightFoot:HumanBodyBones.RightHand);
            return f.limb?f.limb.position:e.Root.position+Vector3.up*e.HeadHeight*.65f;
        }
        Vector3 VisibleLimbPoint(Flash f,Vector3 limb)
        {
            // Keep the animated hand's exact screen position, but put its brief glow on
            // the front of this enemy's own geometry (not behind its drum or gauntlet).
            // Normal depth testing still lets the room and other actors occlude it.
            Vector3 origin=game.ActiveCamera.transform.position;Vector3 direction=limb-origin;
            float distance=direction.magnitude;var ray=new Ray(origin,direction.normalized);
            foreach(var body in f.body)
                if(body&&body.enabled&&body.gameObject.activeInHierarchy&&(body is SkinnedMeshRenderer||body is MeshRenderer)&&
                    body.bounds.IntersectRay(ray,out float front)&&front>0)distance=Mathf.Min(distance,front);
            return ray.GetPoint(Mathf.Max(game.ActiveCamera.nearClipPlane+.1f,distance-.045f));
        }
        void Hide()
        {
            if(group)group.alpha=0;VisibleState="Hidden";VisibleEnemyId=-1;PreciseTimingNow=TimingFlashVisible=false;DisplayProgress=0;
            foreach(var f in flashes)if(f.renderer)f.renderer.enabled=false;
        }
        void LateUpdate()
        {
            if(!Active){Hide();return;}
            double now=game.Clock.AudioElapsed;
            if(now<lastSong)foreach(var f in flashes){f.beat=-1;f.at=-100;}
            lastSong=now;TimingFlashVisible=false;PreciseTimingNow=false;
            Flash selected=null;double nearest=double.PositiveInfinity;bool selectedDodge=false;
            foreach(var f in flashes)
            {
                f.renderer.enabled=false;
                if(!Timing(f.enemy,out double remaining,out bool dodge))continue;
                var p=game.ActiveCamera.WorldToViewportPoint(f.enemy.Root.position+Vector3.up*f.enemy.HeadHeight*.75f);
                if(p.z<=game.ActiveCamera.nearClipPlane||p.x<.03f||p.x>.97f||p.y<.06f||p.y>.94f)continue;
                if(remaining<nearest){selected=f;nearest=remaining;selectedDodge=dodge;}
            }
            // One nearby threat at a time. The red hand flash announces imminent contact;
            // E/shield versus SPACE/chevrons identifies the permitted response independently of color.
            if(selected!=null&&!game.EchoActive)
            {
                int id=selected.enemy.ResolveBeat;
                if(nearest>=0&&nearest<=game.Rules.PerfectWindow&&selected.beat!=id){selected.beat=id;selected.at=now;}
                float age=(float)(now-selected.at);
                if(nearest>=0&&nearest<=game.Rules.PerfectWindow&&age>=0&&age<.30f)
                {
                    Vector3 point=VisibleLimbPoint(selected,LimbPoint(selected));var view=game.ActiveCamera.transform;
                    selected.renderer.transform.SetPositionAndRotation(point,view.rotation);
                    float worldSize=(selected.enemy.IsBoss?.72f:.50f)*(1+.20f*Mathf.Sin(Mathf.Clamp01(age/.30f)*Mathf.PI));
                    float extent=Mathf.Max(.01f,selected.renderer.sprite.bounds.size.x);float parentScale=Mathf.Max(.001f,selected.renderer.transform.parent.lossyScale.x);
                    selected.renderer.transform.localScale=Vector3.one*(worldSize/(extent*parentScale));
                    selected.renderer.color=new Color(1,1,1,Mathf.Lerp(.65f,1,1-Mathf.Clamp01(Mathf.Abs((float)nearest-.035f)/.16f)));
                    selected.renderer.enabled=true;TimingFlashVisible=true;TimingFlashWorld=point;
                }
            }
            bool counter=game.CounterAvailable&&!game.EchoActive&&!game.BeatHitPending&&game.ActiveAttack==null;
            if(counter)
            {
                VisibleState="Counter";VisibleEnemyId=game.PerformanceRecipient!=null?game.PerformanceRecipient.DesignId:-1;
                DisplayProgress=game.CounterWindowFraction;key.text="O";key.fontSize=31;caption.text="COUNTER";shield.enabled=false;
                rim.SetState(2,DisplayProgress,1-game.Clock.Phase);Place(game.PlayerPosition+Vector3.up*1.15f,new Vector2(92,28));
            }
            else if(selected!=null&&!game.EchoActive)
            {
                VisibleState=selectedDodge?"Dodge":"Guard";VisibleEnemyId=selected.enemy.DesignId;
                PreciseTimingNow=nearest>=0&&nearest<=game.Rules.PerfectWindow;
                DisplayProgress=1-Mathf.Clamp01((float)(nearest/game.musicTrack.Interval(selected.enemy.ResolveBeat)));
                key.text=selectedDodge?"SPACE":"E";key.fontSize=selectedDodge?20:29;caption.text="";shield.enabled=!selectedDodge;
                // A suggested tutorial dodge does not turn a blockable strike into a red hazard.
                bool unblockable=game.AttackUnblockable(selected.enemy)||selected.enemy.BossRushPhase==2;
                rim.SetState(selectedDodge?(unblockable?1:3):0,DisplayProgress,PreciseTimingNow?1:0);
                Place(selected.enemy.Root.position+Vector3.up*selected.enemy.HeadHeight*.60f,new Vector2(88,24));
            }
            else {group.alpha=0;VisibleState="Hidden";VisibleEnemyId=-1;DisplayProgress=0;}
        }
        void Place(Vector3 world,Vector2 offset)
        {
            var p=game.ActiveCamera.WorldToViewportPoint(world);
            if(p.z<=game.ActiveCamera.nearClipPlane||p.x<0||p.x>1||p.y<0||p.y>1){group.alpha=0;return;}
            Vector2 at=new Vector2((p.x-.5f)*canvas.rect.width,(p.y-.5f)*canvas.rect.height)+offset;
            at.x=Mathf.Clamp(at.x,-canvas.rect.width*.5f+85,canvas.rect.width*.5f-85);at.y=Mathf.Clamp(at.y,-canvas.rect.height*.5f+82,canvas.rect.height*.5f-82);
            badge.anchoredPosition=at;badge.localScale=Vector3.one*(PreciseTimingNow?1.07f:1);group.alpha=1;
        }
        void OnDisable()=>Hide();
        void OnDestroy(){foreach(var f in flashes)if(f.renderer)Destroy(f.renderer.gameObject);foreach(var s in ownedSprites)if(s)Destroy(s);if(flashInk)Destroy(flashInk);if(lettering)Destroy(lettering);}
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class DefenceTimingGraphic : MaskableGraphic
    {
        int state;float progress,accent;
        internal void SetState(int next,float amount,float glow){state=next;progress=Mathf.Clamp01(amount);accent=Mathf.Clamp01(glow);SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();Vector2 c=rectTransform.rect.center;Color gold=LessonGoldMesh.Gold,pale=LessonGoldMesh.Pale;
            Color ink=state==1?new Color(1,.30f,.16f,1):gold;
            // Ivory lettering, dark lacquer backing, engraved double rule and four small star points.
            LessonGoldMesh.Quad(v,c+new Vector2(-54,-31),c+new Vector2(-54,14),c+new Vector2(54,14),c+new Vector2(54,-31),new Color(.025f,.018f,.013f,.94f));
            LessonGoldMesh.Line(v,c+new Vector2(-54,-31),c+new Vector2(54,-31),1.4f,gold);
            LessonGoldMesh.Line(v,c+new Vector2(-54,14),c+new Vector2(54,14),1.4f,gold);
            for(int sign=-1;sign<=1;sign+=2){LessonGoldMesh.Line(v,c+new Vector2(sign*54,-31),c+new Vector2(sign*61,-22),1.4f,gold);LessonGoldMesh.Line(v,c+new Vector2(sign*61,-22),c+new Vector2(sign*61,5),1.4f,gold);LessonGoldMesh.Line(v,c+new Vector2(sign*61,5),c+new Vector2(sign*54,14),1.4f,gold);}
            LessonGoldMesh.Arc(v,c,63,0,360,5,new Color(.02f,.014f,.01f,.82f));
            LessonGoldMesh.Arc(v,c,63,0,360,1.1f,LessonGoldMesh.Alpha(ink,.35f));
            if(progress>.001f)LessonGoldMesh.Arc(v,c,63,90-360*progress,90,2.2f+accent,Color.Lerp(ink,pale,accent));
            LessonGoldMesh.Star(v,c+Vector2.right*63,3.5f,gold);LessonGoldMesh.Star(v,c+Vector2.left*63,3.5f,gold);
            if(state==1||state==3){for(int x=-1;x<=1;x++){Vector2 a=c+new Vector2(x*14,34);LessonGoldMesh.Line(v,a+new Vector2(-5,-8),a+new Vector2(4,0),2,pale);LessonGoldMesh.Line(v,a+new Vector2(4,0),a+new Vector2(-5,8),2,pale);}}
            else if(state==2){LessonGoldMesh.Star(v,c+Vector2.up*33,14,pale);LessonGoldMesh.Arc(v,c+Vector2.up*33,19,32,146,1,gold);LessonGoldMesh.Arc(v,c+Vector2.up*33,19,212,326,1,gold);}
        }
    }
}
