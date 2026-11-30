using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    // Presentation only: rewards and timing are settled by the real contact/defence paths.
    [DefaultExecutionOrder(910)]
    public sealed class CombatPerformancePresentation : MonoBehaviour
    {
        FreeRhythmCombatController game;
        FreeCombatHud hud;
        public bool showCombatInstructionText;
        CombatActionReadability actionReadability;
        RectTransform canvas;
        TextMeshProUGUI accent, warning, count;
        TextMeshProUGUI counterCue;
        TextMeshProUGUI phaseCue;
        double phaseAt=-100;
        readonly UnityEngine.UI.Image[] counterBars=new UnityEngine.UI.Image[3];
        readonly UnityEngine.UI.Image[] counterTracks=new UnityEngine.UI.Image[3];
        Material textMaterial, ghostMaterial;
        readonly List<Ghost> ghosts = new List<Ghost>();
        double accentAt = -100, ghostAt = -100;
        string message = "";
        Vector3 accentWorld;
        static readonly Color Gold = new Color(1, .82f, .47f);
        public string VisibleAccent => accent && accent.enabled ? accent.text : "";
        public bool GhostVisible { get; private set; }
        public bool UnblockableVisible => VisibleThreatKind=="Unblockable";
        public string VisibleThreatKind { get; private set; } = "None";
        public int FourthBeatBursts { get; private set; }
        public int CounterBursts { get; private set; }
        public bool CounterWindowVisible => (counterCue && counterCue.enabled) || (actionReadability && actionReadability.CounterReadyVisible);
        public float CounterWindowFill { get; private set; }
        public bool BossPhaseBannerVisible=>phaseCue&&phaseCue.enabled;

        sealed class Ghost
        {
            public SkinnedMeshRenderer source;
            public Mesh mesh;
            public MeshRenderer renderer;
            public Transform root;
            public MaterialPropertyBlock properties = new MaterialPropertyBlock();
        }

        public static CombatPerformancePresentation Attach(FreeRhythmCombatController game, FreeCombatHud hud)
        {
            var go = new GameObject("CombatPerformanceFeedback", typeof(RectTransform));
            go.transform.SetParent(hud.transform, false);
            var fx = go.AddComponent<CombatPerformancePresentation>();
            fx.game = game; fx.hud = hud; fx.canvas = (RectTransform)hud.transform;
            var root = (RectTransform)go.transform;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            fx.Build(); game.GameplayEvent += fx.OnEvent;
            return fx;
        }

        void Build()
        {
            actionReadability=CombatActionReadability.Attach(game);
            DefenceTimingPresentation.Attach(game,hud);
            var font = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF");
            if (!font) font = TMP_Settings.defaultFontAsset;
            if (font && font.material)
            {
                textMaterial = new Material(font.material) { name = "PerformanceLettering_Runtime" };
                textMaterial.SetColor("_OutlineColor", new Color(.035f,.025f,.02f,1));
                textMaterial.SetFloat("_OutlineWidth", .15f); textMaterial.EnableKeyword("OUTLINE_ON");
            }
            accent = Label("ImpactReward", font, 29, new Vector2(520,88));
            warning = Label("UnblockableAttack", font, 19, new Vector2(390,60));
            warning.color = new Color(1,.53f,.34f);
            count = Label("FourBeatCount", font, 19, new Vector2(390,66));
            count.rectTransform.anchorMin = count.rectTransform.anchorMax = new Vector2(0,.235f);
            count.rectTransform.pivot = new Vector2(0,.5f);
            count.rectTransform.anchoredPosition = new Vector2(84,0);
            count.alignment = TextAlignmentOptions.Left;
            accent.enabled = warning.enabled = count.enabled = false;
            counterCue=Label("CounterOpening",font,23,new Vector2(320,64));
            counterCue.rectTransform.anchorMin=counterCue.rectTransform.anchorMax=new Vector2(.72f,.30f);
            counterCue.text="COUNTER OPEN\n<size=13>O / P  ·  STRIKE ON BEAT</size>";
            counterCue.enabled=false;
            phaseCue=Label("ConductorPhaseChange",font,34,new Vector2(520,94));
            phaseCue.rectTransform.anchorMin=phaseCue.rectTransform.anchorMax=new Vector2(.5f,.76f);
            phaseCue.text="FINALE II\n<size=14>THE CONDUCTOR QUICKENS</size>";
            phaseCue.enabled=false;
            for(int i=0;i<3;i++)
            {
                var obj=new GameObject("CounterBeat"+(i+1),typeof(RectTransform));
                var rect=(RectTransform)obj.transform;rect.SetParent(counterCue.transform,false);
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.sizeDelta=new Vector2(42,3);
                rect.anchoredPosition=new Vector2((i-1)*50,-4);
                counterTracks[i]=obj.AddComponent<UnityEngine.UI.Image>();counterTracks[i].color=new Color(.16f,.14f,.10f,.9f);counterTracks[i].raycastTarget=false;
                var fill=new GameObject("Remaining",typeof(RectTransform));var fr=(RectTransform)fill.transform;
                fr.SetParent(rect,false);fr.anchorMin=Vector2.zero;fr.anchorMax=Vector2.one;fr.offsetMin=fr.offsetMax=Vector2.zero;
                fr.pivot=new Vector2(0,.5f);
                counterBars[i]=fill.AddComponent<UnityEngine.UI.Image>();counterBars[i].color=Gold;counterBars[i].raycastTarget=false;
                counterTracks[i].enabled=counterBars[i].enabled=false;
            }
            var shader = Resources.Load<Shader>("MidnightHUD/WorldBeatNotes");
            if (shader) ghostMaterial = new Material(shader) { name = "PerfectDodgeAfterimage_Runtime" };
        }

        TextMeshProUGUI Label(string name, TMP_FontAsset font, int size, Vector2 bounds)
        {
            var obj = new GameObject(name, typeof(RectTransform)); obj.transform.SetParent(transform,false);
            var rect = (RectTransform)obj.transform; rect.anchorMin = rect.anchorMax = Vector2.one*.5f;
            rect.sizeDelta = bounds;
            var label = obj.AddComponent<TextMeshProUGUI>(); label.font = font;
            if(textMaterial) label.fontSharedMaterial = textMaterial;
            label.fontSize = size; label.alignment = TextAlignmentOptions.Center;
            label.color = Gold; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate; return label;
        }

        void OnEvent(string kind)
        {
            if (game.Clock == null) return;
            if(kind == "Dodge" && game.PrecisionDodgeArmed) CaptureGhost();
            else if(kind == "PerfectDodge") { ghostAt=game.Clock.AudioElapsed; Show("PERFECT DODGE",true); }
            else if(kind == "PerfectParry") Show("PERFECT PARRY",true);
            else if(kind == "FourthBeatHeavy") { FourthBeatBursts++; Show("CRESCENDO  IV",false); }
            else if(kind == "CounterHit") { CounterBursts++; Show("COUNTER",false); }
            else if(kind == "PoiseBroken") Show("STAGGER",false);
            else if(kind == "BossPhaseTwo") phaseAt=game.Clock.AudioElapsed;
            else if(kind == "Restart" || kind == "Ready" || kind == "Lost" || kind == "Won")
            { accentAt=ghostAt=phaseAt=-100; message=""; FourthBeatBursts=CounterBursts=0; }
            else if(kind == "Hurt") { accentAt=ghostAt=-100; message=""; }
        }

        void Show(string value, bool atPlayer)
        {
            message=value; accentAt=game.Clock.AudioElapsed;
            var enemy=game.PerformanceRecipient;
            accentWorld=atPlayer || enemy == null ? game.PlayerPosition+Vector3.up*1.9f :
                enemy.Root.position+Vector3.up*(enemy.Body ? enemy.Body.height+.48f : 2);
        }

        void LateUpdate()
        {
            if (!game || game.Clock == null) return;
            bool active=game.HasStarted && !game.Paused && !game.Rules.Dead && !game.Rules.Won &&
                hud.MenuPage.Length==0 && !game.TutorialCameraActive && !game.TutorialTransitionActive &&
                !game.BossEntryTransitionActive && (!game.GuidedLessonsActive || game.GuidedLessonStage>=3);
            double now=game.Clock.AudioElapsed;
            float phaseAge=(float)(now-phaseAt);
            phaseCue.enabled=active&&phaseAge>=0&&phaseAge<1.65f;
            if(phaseCue.enabled)
            {
                float fade=Mathf.SmoothStep(0,1,phaseAge/.10f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.12f,1.65f,phaseAge)));
                phaseCue.color=new Color(1,.90f,.69f,fade);
                float unit=Mathf.Min(canvas.rect.height/900f,canvas.rect.width/800f);
                phaseCue.rectTransform.localScale=Vector3.one*unit*(1+.035f*Mathf.Exp(-phaseAge*7));
                phaseCue.rectTransform.anchoredPosition=Vector2.down*(8*Mathf.Exp(-phaseAge*9));
            }
            float age=(float)(now-accentAt);
            bool reward=age>=0 && age<.52f;
            accent.enabled=active && reward;
            if(accent.enabled)
            {
                accent.text=message;
                var point=accentWorld;
                accent.enabled=Place(accent.rectTransform,point+Vector3.up*(reward?age*.13f:0));
                Color hue=message=="PERFECT DODGE"?new Color(.64f,.87f,1):message=="COUNTER"?new Color(1,.94f,.75f):Gold;
                accent.color=new Color(hue.r,hue.g,hue.b,Mathf.Clamp01((.52f-age)/.16f));
                accent.rectTransform.localScale=Vector3.one*(1+.26f*Mathf.Exp(-age*12)-.045f*Mathf.Exp(-Mathf.Pow((age-.15f)/.06f,2)));
            }
            CounterWindowFill=game.CounterWindowFraction;
            counterCue.enabled=active&&game.CounterAvailable&&showCombatInstructionText;
            for(int i=0;i<3;i++)
            {
                counterTracks[i].enabled=counterBars[i].enabled=counterCue.enabled;
                counterBars[i].rectTransform.localScale=new Vector3(Mathf.Clamp01(CounterWindowFill*3-i),1,1);
            }
            warning.enabled=false;VisibleThreatKind="None";
            bool nearby=false;
            FreeRhythmCombatController.FreeEnemy incoming=null;
            double soonest=double.PositiveInfinity;
            foreach(var e in game.Enemies)
            {
                if(!e.IsAlive || !e.Root.gameObject.activeInHierarchy || (e.Root.position-game.PlayerPosition).sqrMagnitude>64)continue;
                nearby=true;
                if(!active || !e.Telegraphing || e.ResolveBeat<0 || !game.ActiveCamera)continue;
                var view=game.ActiveCamera.WorldToViewportPoint(e.Root.position+Vector3.up*(e.Body?e.Body.height:1.6f));
                if(view.z<=0||view.x<0||view.x>1||view.y<0||view.y>1)continue;
                double at=game.musicTrack.BeatTime(e.ResolveBeat);
                if(at<soonest){soonest=at;incoming=e;}
            }
            if(incoming!=null)
            {
                bool red=game.AttackUnblockable(incoming);
                warning.enabled=showCombatInstructionText&&Place(warning.rectTransform,incoming.Root.position+Vector3.up*(incoming.Body?incoming.Body.height+.85f:2.4f));
                warning.text=red?"UNBLOCKABLE\n<size=16>SPACE · DODGE</size>":"PARRY\n<size=16>E · ON THE BEAT</size>";
                warning.color=red?new Color(1,.29f,.19f,1):Gold;
                VisibleThreatKind=red?"Unblockable":"Blockable";
                float urgency=1-Mathf.Clamp01((float)((soonest-now)/game.musicTrack.Interval(incoming.ResolveBeat)));
                warning.rectTransform.localScale=Vector3.one*(1+.12f*urgency*urgency);
            }
            count.enabled=showCombatInstructionText && active && nearby && !game.EchoActive;
            if(count.enabled)
            {
                int beat=(Math.Max(0,game.Clock.CurrentBeat)%4)+1;
                string row="";
                for(int i=1;i<=4;i++)row+=(i==beat?"<color=#FFE2A0><b>"+i+"</b></color>":"<color=#8A8171>"+i+"</color>")+(i==4?"":"     ");
                count.text=row+"\n<size=11>P: TWO BEATS · LAND ON 4</size>";
            }
            GhostVisible=active && now>=ghostAt && now-ghostAt<.48;
            foreach(var ghost in ghosts)
            {
                ghost.renderer.enabled=GhostVisible;
                if(!GhostVisible)continue;
                float fade=1-(float)((now-ghostAt)/.48);
                ghost.properties.SetColor("_Tint",new Color(.63f,.86f,1.15f,.24f*fade*fade));
                ghost.renderer.SetPropertyBlock(ghost.properties);
            }
        }

        bool Place(RectTransform rect, Vector3 world)
        {
            var camera=game.ActiveCamera;if(!camera)return false;
            var screen=camera.WorldToScreenPoint(world);if(screen.z<=0)return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen,null,out var point);
            var bounds=canvas.rect;
            point.x=Mathf.Clamp(point.x,bounds.xMin+rect.sizeDelta.x*.5f,bounds.xMax-rect.sizeDelta.x*.5f);
            point.y=Mathf.Clamp(point.y,bounds.yMin+50,bounds.yMax-70);
            rect.anchoredPosition=point;return true;
        }

        void CaptureGhost()
        {
            if(!ghostMaterial || !game.PlayerRoot)return;
            if(ghosts.Count==0)
                foreach(var skin in game.PlayerRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!skin.sharedMesh)continue;
                    var obj=new GameObject("PerfectDodge_Pose");obj.transform.SetParent(game.transform,false);
                    var mesh=new Mesh{name="PerfectDodge_BakedPose"};mesh.MarkDynamic();
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=ghostMaterial;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.enabled=false;
                    ghosts.Add(new Ghost{source=skin,mesh=mesh,renderer=renderer,root=obj.transform});
                }
            foreach(var ghost in ghosts)
            {
                ghost.source.BakeMesh(ghost.mesh);
                var colors=new Color32[ghost.mesh.vertexCount];for(int i=0;i<colors.Length;i++)colors[i]=new Color32(255,255,255,255);
                ghost.mesh.colors32=colors;
                var mats=new Material[ghost.mesh.subMeshCount];for(int i=0;i<mats.Length;i++)mats[i]=ghostMaterial;
                ghost.renderer.sharedMaterials=mats;
                ghost.root.SetPositionAndRotation(ghost.source.transform.position,ghost.source.transform.rotation);
                // This imported native skin bakes bone scale into its metric vertices. Applying its 61.6x lossy scale again creates a giant ghost.
                ghost.root.localScale=Vector3.one;
            }
        }

        void OnDestroy()
        {
            if(game)game.GameplayEvent-=OnEvent;
            foreach(var g in ghosts){if(g.mesh)Destroy(g.mesh);if(g.root)Destroy(g.root.gameObject);}
            if(ghostMaterial)Destroy(ghostMaterial);if(textMaterial)Destroy(textMaterial);
        }
    }
}
