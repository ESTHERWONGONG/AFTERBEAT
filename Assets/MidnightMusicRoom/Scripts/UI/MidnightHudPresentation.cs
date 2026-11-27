using System;
using TMPro;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Passive HUD skin. Render is driven only by the game's snapshot/music clock.</summary>
    public sealed partial class MidnightHudPresentation : MonoBehaviour
    {
        const float BeatPulseSeconds = .15f;
        static readonly Color Brass = new Color(.95f, .73f, .40f, 1);
        readonly UnityEngine.UI.Image[] health = new UnityEngine.UI.Image[10];
        readonly UnityEngine.UI.Image[] fadingHealth = new UnityEngine.UI.Image[10];
        readonly double[] depletedAt = new double[10];
        RectTransform healthRoot;
        readonly CanvasGroup[] healthEcho = new CanvasGroup[2];
        int previousHealth = -1, previousFilled;
        double damageAt = -100;
        TMP_FontAsset font;
        RectTransform root, target;
        public RectTransform BeatTargetRect => target;
        public float GalleryViewBlend { get; set; }
        TextMeshProUGUI bpm, comboValue;
        UnityEngine.UI.Image lifeGlint;
        Sprite healthFull, healthEmpty;
        double lastSongTime, comboAt=-100, comboUntil=-100, accentAt=-100;
        int comboCount, displayedBpm=-1;
        bool hasSongTime, combatHudVisible;
        static readonly Color Gold = new Color(1, .83f, .52f);

        public void ShowCombo(int count, string phrase, bool killed, double now, float duration)
        {
            comboCount = count;
            comboAt = now;
            comboUntil = now + duration;
            // The approved COMBO word is artwork; only the live count is typeset.
            comboValue.text = count.ToString();
            ObserveComboFeedback(count, now);
            ObserveRhythmicComboAccent(count, now);
            if (killed) accentAt = now;
        }

        public void ShowAccent(string text, double now)
        {
            if (text == "Defeated" || text == "Parry" || text == "Echo") accentAt = now;
        }

        public void ClearCombo() => ClearComboInternal(false);

        void ClearComboInternal(bool silent)
        {
            if (!silent) BeginComboBreak(lastSongTime);
            comboCount = 0;
            lastHealthMilestoneCount = 0;
            comboUntil = -100;
            comboValue.enabled = false;
            ClearComboLettering();
        }

        public static MidnightHudPresentation Create(RectTransform parent, TMP_FontAsset font)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var go = new GameObject("MidnightHudPresentation", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var presentation = go.AddComponent<MidnightHudPresentation>();
            presentation.root = (RectTransform)go.transform;
            Stretch(presentation.root);
            var passive = go.GetComponent<CanvasGroup>();
            passive.interactable = false;
            passive.blocksRaycasts = false;
            presentation.font = font != null ? font : TMP_Settings.defaultFontAsset;
            presentation.Build();
            presentation.ResetPresentation();
            return presentation;
        }

        public void Render(FreeCombatHudSnapshot snapshot)
        {
            if (snapshot == null) return;
            double now = Finite(snapshot.SongTime) ? snapshot.SongTime : 0;
            if (hasSongTime && now < lastSongTime - .0000001) ResetPresentation();
            lastSongTime = now;
            hasSongTime = true;

            string mode = snapshot.Mode ?? "Ready";
            if (mode == "Ready" && feedbackHasRun) ResetHeartFeedback();
            bool running = mode == "Running";
            bool timelineVisible = running || mode == "CountIn";
            root.gameObject.SetActive(timelineVisible);
            RenderVitality(snapshot, now);
            int beat = PreviousBeat(snapshot, now);
            double beatTime = BeatTime(snapshot, beat);
            double length = BeatTime(snapshot, beat+1) - beatTime;
            float fraction = Mathf.Clamp01((float)((now-beatTime)/Math.Max(.001,length)));
            RenderHealth(snapshot.Health, snapshot.MaxHealth, now, Math.Max(0,beat+fraction), beat<0?1:(float)(now-beatTime), (float)length);
            if (!timelineVisible) return;
            combatHudVisible = running;
            int tempo = Mathf.RoundToInt(snapshot.Bpm);
            if (displayedBpm != tempo)
            {
                displayedBpm = tempo;
                bpm.text = $"{tempo} BPM";
            }
            // Retain the physical ring diameter as a fraction of screen height, including on
            // ultrawide canvases where the existing CanvasScaler also considers width.
            float galleryWeight = Mathf.SmoothStep(0, 1, Mathf.Clamp01(GalleryViewBlend));
            target.localScale = Vector3.one * Mathf.Min(root.rect.height / 900f, root.rect.width / 400f) * Mathf.Lerp(1, .68f, galleryWeight);
            target.anchorMin = target.anchorMax = new Vector2(.5f, Mathf.Lerp(.23f, .11f, galleryWeight));
            RenderCrest(snapshot, beat, now);
            ApplyLessonVisibility(snapshot, now);
        }

        internal static float Heartbeat(double beats, float remaining)
        {
            if (remaining <= 0) return 0;
            double cycles = beats * (remaining <= .30f ? 2 : remaining <= .50f ? 1 : .5);
            float phase = (float)(cycles - Math.Floor(cycles));
            float primary = (phase-.06f)/.062f;
            float afterbeat = (phase-.24f)/.095f;
            return Mathf.Exp(-primary*primary) + .37f*Mathf.Exp(-afterbeat*afterbeat);
        }

        void RenderHealth(int hp, int maximum, double now, double beats, float beatAge, float beatSeconds)
        {
            int max = Mathf.Max(1,maximum);
            hp = Mathf.Clamp(hp,0,max);
            float fraction = hp/(float)max;
            int fill = Mathf.CeilToInt(fraction*health.Length);
            if (previousHealth >= 0 && hp < previousHealth)
            {
                damageAt=now;
                for(int i=fill;i<previousFilled;i++) depletedAt[i]=now;
            }
            if (hp>previousHealth || hp==0)
            {
                damageAt=-100;
                for(int i=0;i<depletedAt.Length;i++) depletedAt[i]=-100;
            }
            previousHealth=hp;previousFilled=fill;
            double age=Math.Max(0,now-damageAt);
            float beat=Heartbeat(beats,fraction);
            ApplyHealthPose(healthRoot, age, beats, fraction);
            ApplyRhythmicHealthPose(healthRoot, now);
            // Sample the same physical engraving at two earlier instants. The live pips stay singular.
            for (int i=0;i<healthEcho.Length;i++)
            {
                var echo=healthEcho[i];
                float delay=i==0?.040f:.082f;
                double pastBeats=beats-delay/Mathf.Max(.001f,beatSeconds);
                float damage=i==0?.57f:.34f;
                float damageStrength=age>=delay && age<.41f ? Mathf.Exp(-(float)(age-delay)*7f) : 0;
                float pulse=beats>0 && fraction<=.30f ? .23f*Heartbeat(pastBeats,fraction) : 0;
                echo.alpha=Mathf.Max(damage*damageStrength,pulse*(i==0?1f:.65f));
                echo.alpha=Mathf.Max(echo.alpha,RhythmicHealthStrength(now-delay)*(i==0?.38f:.21f));
                if(echo.alpha>.002f)
                {
                    ApplyHealthPose((RectTransform)echo.transform,age-delay,pastBeats,fraction);
                    ApplyRhythmicHealthPose((RectTransform)echo.transform,now-delay);
                }
            }
            // A small reflection travels across the first lit health segments after each beat.
            lifeGlint.enabled=hp>0 && beatAge>=0 && beatAge<.19f;
            if(lifeGlint.enabled)
            {
                float t=Mathf.Clamp01(beatAge/.19f);
                float x=146+Mathf.Min(3,fill)*23*t;
                lifeGlint.rectTransform.anchoredPosition=new Vector2(x,-61);
                var sheen=new Color(1,.94f,.77f,(fraction<=.30f?.88f:.64f)*Mathf.Sin(t*Mathf.PI));
                lifeGlint.color=sheen;
            }
            var fullTone=fraction<=.30f?Color.Lerp(new Color(.88f,.66f,.44f),new Color(1,.92f,.73f),beat):Color.white;
            for(int i=0;i<health.Length;i++)
            {
                bool lit=i<fill;
                health[i].sprite=healthFull;
                health[i].color=lit?fullTone:new Color(.40f,.40f,.40f,.36f);
                float lossAge=(float)(now-depletedAt[i]);
                bool linger=!lit&&hp>0&&lossAge>=0&&lossAge<.52f;
                fadingHealth[i].enabled=linger;
                if (!linger)continue;
                float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.52f,lossAge));
                var ember=Color.Lerp(new Color(1,.78f,.48f),new Color(.53f,.37f,.18f),fade);
                ember.a=1-fade;fadingHealth[i].color=ember;
            }
        }

        static void ApplyHealthPose(RectTransform rect, double damageAge, double beats, float hp)
        {
            float shock = damageAge>=0 && damageAge<.38 ? Mathf.Exp(-(float)damageAge*9.8f) : 0;
            float angle=(float)damageAge*72f;
            float throb=beats>=0 ? Heartbeat(beats,hp) : 0;
            float amplitude=hp<=.30f?.048f:hp<=.50f?.021f:.009f;
            rect.localScale=Vector3.one*(1+amplitude*throb+.014f*shock);
            rect.anchoredPosition=new Vector2(20+(6.8f+2f*(1-hp))*shock*Mathf.Cos(angle),
                -17+2.1f*shock*Mathf.Sin(angle));
        }

        void BuildLifeEngraving(RectTransform status, bool echo)
        {
            var engraving=Image(echo?"Reflection":"TrebleHealthFrame",status,Vector2.up,Vector2.zero,
                new Vector2(430,144),ReferenceUIArt.Load("Health"));
            engraving.material=ReferenceUIArt.IsHD(engraving.sprite)?ReferenceUIArt.MaterialFor(engraving.sprite):ReferenceUIArt.HealthFrameMaterial;
        }

        public void ResetPresentation()
        {
            hasSongTime = combatHudVisible = false;
            previousHealth=-1;previousFilled=0;damageAt=-100;
            ResetRhythmicHealth();
            ResetVitality();
            for(int i=0;i<depletedAt.Length;i++){depletedAt[i]=-100;if(fadingHealth[i])fadingHealth[i].enabled=false;}
            lastSongTime = 0;
            comboAt = accentAt = -100;
            ClearComboInternal(true);
            ResetHeartFeedback();
            if (bpm) bpm.rectTransform.localScale = Vector3.one;
            if (lifeGlint)lifeGlint.enabled=false;
            foreach(var echo in healthEcho) if(echo) echo.alpha=0;
            ResetCrest();
        }

        static int PreviousBeat(FreeCombatHudSnapshot snapshot, double now)
        {
            if (now < BeatTime(snapshot, 0)) return -1;
            if (snapshot.Music == null) return (int)Math.Floor(now / (60 / Math.Max(20, snapshot.Bpm)));
            int beat = Math.Max(0, snapshot.BeatIndex);
            // The snapshot's DSP time may cross a beat between the transport tick and HUD render.
            while (beat > 0 && BeatTime(snapshot, beat) > now) beat--;
            while (beat < int.MaxValue - 1 && BeatTime(snapshot, beat + 1) <= now) beat++;
            return beat;
        }

        static double BeatTime(FreeCombatHudSnapshot snapshot, int beat)
        {
            return snapshot.Music != null ? snapshot.Music.BeatTime(beat) : beat * (60 / Math.Max(20, snapshot.Bpm));
        }

        void Build()
        {
            BuildVitality();
            healthFull = ReferenceUIArt.Load("HealthPip"); healthEmpty=healthFull;
            var sizeOfFrame=new Vector2(430,144);
            for(int i=healthEcho.Length-1;i>=0;i--)
            {
                var shadow=Rect("HealthEcho"+(i+1),root,Vector2.up,new Vector2(20,-17),sizeOfFrame);
                healthEcho[i]=shadow.gameObject.AddComponent<CanvasGroup>();
                healthEcho[i].alpha=0; healthEcho[i].blocksRaycasts=false;
                BuildLifeEngraving(shadow,true);
            }
            var status=Rect("HealthAndGroove",root,Vector2.up,new Vector2(20,-17),sizeOfFrame);
            BuildLifeEngraving(status,false);
            healthRoot=status;
            for (int i = 0; i < health.Length; i++)
            {
                var slot=new Vector2(134+i*23,-50); var size=new Vector2(34.76f,21);
                health[i]=Image("Health_"+(i+1),status,new Vector2(0,1),slot,size,healthFull);
                fadingHealth[i]=Image("LostHealth_"+(i+1),status,new Vector2(0,1),slot,size,healthFull);
                health[i].material=ReferenceUIArt.GoldMaterial;
                fadingHealth[i].material=ReferenceUIArt.GoldMaterial;
                fadingHealth[i].enabled=false;
            }
            lifeGlint=Image("LifePulse",status,new Vector2(0,1),new Vector2(146,-61),new Vector2(25,25),ReferenceUIArt.Load("CoreStar"));
            lifeGlint.rectTransform.pivot=Vector2.one*.5f;
            lifeGlint.material=ReferenceUIArt.MaterialFor(lifeGlint.sprite);
            BuildCrest();
        }

        void OnDestroy()
        {
            if(bpm)bpm.OnPreRenderText -= CurveTempo;
            DisposeComboLettering();
        }

        static Sprite Load(string name) => Resources.Load<Sprite>("MidnightHUD/" + name);
        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static UnityEngine.UI.Image Image(string name, Transform parent, Vector2 anchor,
            Vector2 position, Vector2 size, Sprite sprite, Color? color = null)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite; image.color = color ?? Color.white;
            image.preserveAspect = sprite != null; image.raycastTarget = false;
            return image;
        }

        TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position,
            Vector2 size, string value, float fontSize, TextAlignmentOptions alignment, Color color)
        {
            var text = Rect(name, parent, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            // The project's CJK font has a 1.448 line-height ratio; leave enough room
            // before Truncate checks the first line, including short Tempo/Groove labels.
            var box = text.rectTransform.sizeDelta; box.y = Mathf.Max(box.y, fontSize * 1.6f);
            text.rectTransform.sizeDelta = box;
            text.font = font; text.fontSize = fontSize; text.text = value; text.color = color;
            text.alignment = alignment; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Truncate;
            return text;
        }
    }
}
