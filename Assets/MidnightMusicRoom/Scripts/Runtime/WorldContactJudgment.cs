using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Brief judgements live beside the actual point of contact and stay in scene perspective.</summary>
    [DefaultExecutionOrder(875)]
    public sealed partial class WorldContactJudgment : MonoBehaviour
    {
        enum Accent { Whiff, OffBeat, Good, Perfect }

        sealed class Card
        {
            public Transform pose;
            public MeshRenderer renderer;
            public readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
            public Texture2D image;
            public WordTrail word;
        }

        sealed class Mark
        {
            public Card glint, ring, lettering, echo;
            public Accent accent;
            public Transform recipient;
            public bool live, flourish;
            public Vector3 point;
            public float side, scale;
            public double onset;
        }

        sealed class StageWord
        {
            public Card card;
            public Vector3 point, drift;
            public Quaternion angle;
            public float width;
            public float roll;
        }

        StageWord nice, bravo;
        double stageOnset = -100;
        readonly Mark[] marks = new Mark[6];
        Material ink;
        Mesh quad;
        Texture2D perfectWord, missWord, goodWord, encoreWord, neutralArc, spark, ringTexture;
        FreeRhythmCombatController game;
        int cursor;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int Image = Shader.PropertyToID("_MainTex");

        public static WorldContactJudgment Attach(FreeRhythmCombatController game)
        {
            var fx = game.GetComponent<WorldContactJudgment>();
            if (fx != null) return fx;
            fx = game.gameObject.AddComponent<WorldContactJudgment>();
            fx.Prepare(game);
            return fx;
        }

        void Prepare(FreeRhythmCombatController controller)
        {
            game = controller;
            ink = new Material(Resources.Load<Shader>("MidnightHUD/WorldBeatNotes")) { name = "ContactLetteringInk" };
            quad = new Mesh { name = "ContactLetteringCard" };
            quad.vertices = new[] {new Vector3(-.5f,-.5f), new Vector3(-.5f,.5f), new Vector3(.5f,.5f), new Vector3(.5f,-.5f)};
            quad.uv = new[] {new Vector2(0,0), new Vector2(0,1), new Vector2(1,1), new Vector2(1,0)};
            quad.colors32 = new Color32[] {Color.white, Color.white, Color.white, Color.white};
            quad.triangles = new[] {0,1,2,0,2,3};
            quad.RecalculateBounds();
            perfectWord = Load("Perfect");
            goodWord = Load("Good");
            missWord = Load("Miss");
            encoreWord = Load("Encore");
            neutralArc = Load("Arc");
            ringTexture = Load("Ring");
            spark = Resources.Load<Texture2D>("MidnightHUD/hit_spark");
            PrepareLetteringMaterials();
            var group = new GameObject("ContactJudgments_World").transform;
            group.SetParent(transform,false);
            PrepareReplies(group);
            PrepareComboMilestones(group);
            nice = new StageWord { card = NewWordCard("StageLeft_NICE", group) };
            bravo = new StageWord { card = NewWordCard("StageRight_BRAVO", group) };
            nice.card.image = Load("Nice");
            bravo.card.image = Load("Bravo");
            for (int i=0; i<marks.Length; i++)
                marks[i] = new Mark {ring=NewCard("StrikeRing",group),glint=NewCard("StrikeGlint",group),lettering=NewWordCard("TimingWord",group),echo=NewWordCard("EncoreEcho",group)};
        }

        static Texture2D Load(string word) => Resources.Load<Texture2D>("Clockyard/ContactWords/" + word);

        Card NewCard(string label, Transform group)
        {
            var obj = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(group,false);
            obj.GetComponent<MeshFilter>().sharedMesh = quad;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return new Card {pose=obj.transform,renderer=renderer};
        }

        public void Hit(Vector3 point, bool onBeat, bool perfect, bool flourish, bool stageAccent = false, Transform recipient = null)
        {
            if (recipient != null && onBeat)
            {
                // Refresh the word at a fast follow-up on this puppet. Keep both physical impacts.
                foreach (var previous in marks)
                    if (previous.live && previous.recipient == recipient)
                    {
                        previous.lettering.image = null;
                        previous.echo.image = null;
                        HideWord(previous.lettering);
                        HideWord(previous.echo);
                        previous.flourish = false;
                    }
            }
            Begin(point, onBeat ? (perfect ? Accent.Perfect : Accent.Good) : Accent.OffBeat, flourish && !stageAccent, recipient, flourish || stageAccent);
            // Broad stage words are reserved for actual 5-hit combo milestones.
        }

        // Off-beat inputs and empty swings keep their motion; no negative word interrupts the music.
        public void Miss(Vector3 point) { }

        void Begin(Vector3 point, Accent accent, bool flourish, Transform recipient = null, bool showWord = false)
        {
            if (game == null || game.Clock == null || !game.ActiveCamera) return;
            var camera = game.ActiveCamera;
            Vector3 projected = camera.WorldToViewportPoint(point);
            if (projected.z <= camera.nearClipPlane) return;
            var m = marks[cursor++ % marks.Length];
            Hide(m);
            m.live = true;
            m.accent = accent;
            m.recipient = recipient;
            m.point = point;
            m.side = projected.x > .69f ? -1 : 1;
            m.scale = Mathf.Clamp(.77f + .042f * projected.z, .84f, 1.12f);
            m.onset = game.Clock.AudioElapsed;
            m.flourish = flourish;
            m.lettering.image = showWord ? (accent == Accent.Perfect ? perfectWord : accent == Accent.Good ? goodWord : null) : null;
            m.echo.image = flourish ? encoreWord : null;
            m.ring.image = accent == Accent.Perfect ? ringTexture : null;
            m.glint.image = accent == Accent.Whiff || accent == Accent.OffBeat ? neutralArc : spark;
            Draw(m, camera.transform, 0);
        }

        void StartStageCall(Vector3 contact, Camera camera, double now)
        {
            float depth = camera.WorldToViewportPoint(contact).z;
            if (depth < camera.nearClipPlane || now - stageOnset < .10) return;
            // The positions are chosen once at impact. Camera movement afterwards reveals parallax.
            PlaceStageWord(nice, camera, .19f, .60f, Mathf.Clamp(depth*.76f,1.2f,6.7f), .255f, 11);
            PlaceStageWord(bravo, camera, .81f, .66f, Mathf.Clamp(depth*.83f,1.3f,7.2f), .265f, 7);
            stageOnset = now;
            HideWord(nice.card);
            HideWord(bravo.card);
            DrawStageCall(0);
        }

        void PlaceStageWord(StageWord word, Camera camera, float x, float y,
                                   float depth, float frameWidth, float roll)
        {
            var sample = new Vector3(x,y,depth);
            Vector3 start = camera.transform.position;
            Vector3 ray = camera.ViewportToWorldPoint(sample) - start;
            // On a tight corner a physical pillar can occupy a wing. Bring the cheer in front of it.
            if (Physics.Raycast(start,ray.normalized,out var hit,ray.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                sample.z = Mathf.Max(camera.nearClipPlane+.15f,depth*hit.distance/ray.magnitude*.79f);
            word.point = camera.ViewportToWorldPoint(sample);
            word.point = AvoidDialogue(camera,word.point,word.point,frameWidth*1.35f,
                word.card.image.height/(float)word.card.image.width);
            sample = camera.WorldToViewportPoint(word.point);
            word.width = Vector3.Distance(word.point, camera.ViewportToWorldPoint(sample+Vector3.right*frameWidth));
            float side = x < .5f ? -1 : 1;
            word.drift = (camera.transform.right*side*.042f+camera.transform.up*.075f)*word.width;
            word.angle = camera.transform.rotation * Quaternion.Euler(0,-side*11f,roll);
            word.roll = roll;
        }

        void DrawStageCall(float age)
        {
            DrawCheer(nice,age-.025f,Color.white);
            DrawCheer(bravo,age-.105f,Color.white);
        }

        void DrawCheer(StageWord word, float age, Color color)
        {
            const float duration = .47f;
            if (age < 0 || age >= duration) { HideWord(word.card); return; }
            float t = age/duration;
            color.a = Mathf.SmoothStep(0,1,age/.035f) * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1,t)));
            float pulse = Mathf.Exp(-game.Clock.Phase*9f);
            float pop = 1 + .19f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.42f)) + .12f*pulse;
            var angle = game.ActiveCamera.transform.rotation*Quaternion.Euler(0,0,word.roll);
            DrawWord(word.card,word.point+word.drift*t,angle,word.width*pop,color,age);
        }

        void LateUpdate()
        {
            if (game == null || game.Clock == null || !game.ActiveCamera) return;
            var camera = game.ActiveCamera.transform;
            double now = game.Clock.AudioElapsed;
            TickReplies(camera, now);
            TickComboMilestones(now);
            TickHealthGrade(now);
            if (stageOnset > -99)
            {
                float age = (float)(now-stageOnset);
                DrawStageCall(age);
                if (age >= .58f || age < 0) stageOnset = -100;
            }
            foreach (var mark in marks)
                if (mark.live) Draw(mark,camera,(float)(now-mark.onset));
        }

        void Draw(Mark m, Transform view, float age)
        {
            bool perfect = m.accent == Accent.Perfect;
            bool good = m.accent == Accent.Good;
            bool scored = perfect || good;
            bool whiff = m.accent == Accent.Whiff;
            float wordLife = perfect ? .68f : whiff ? .39f : .48f;
            float glintLife = perfect ? .23f : good ? .16f : .13f;
            if (age < 0 || age >= (m.flourish ? .74f : scored || whiff ? wordLife : glintLife))
            {
                Hide(m);
                return;
            }
            Vector3 towardCamera = -view.forward;
            Vector3 center = m.point + towardCamera * .075f;
            float t = Mathf.Clamp01(age/glintLife);
            float size = perfect ? .72f : good ? .43f : .32f;
            var glintColor = scored ? new Color(1.6f,1.30f,.86f) : new Color(.83f,.74f,.57f);
            glintColor.a = (1-t) * (perfect ? 1f : good ? .78f : .60f);
            DrawCard(m.glint,center,view.rotation, size * (.60f+.60f*(1-(1-t)*(1-t))),glintColor);

            if (perfect)
            {
                float decay = Mathf.Clamp01(age/.19f);
                DrawCard(m.ring,center - view.forward*.007f,view.rotation*Quaternion.Euler(0,0,decay*14),
                    .14f + .48f * (1-(1-decay)*(1-decay)), new Color(1.75f,1.20f,.63f,1-decay));
            }
            if (scored || whiff)
            {
                float life = Mathf.Clamp01(age / wordLife);
                var camera = game.ActiveCamera;
                Vector3 projected = camera.WorldToViewportPoint(m.point);
                if (projected.z <= camera.nearClipPlane || projected.x < -.04f || projected.x > 1.04f ||
                    projected.y < -.05f || projected.y > 1.05f) { HideWord(m.lettering); HideWord(m.echo); return; }
                float pulse = Mathf.Exp(-game.Clock.Phase * 9f);
                float spring = Mathf.Exp(-age * 15f)*Mathf.Sin(age * 41f);
                float beatScale = 1 + pulse * (perfect ? .21f : whiff ? .10f : .14f);
                float pop = .82f + .18f*Mathf.SmoothStep(0,1,age/.055f) + (whiff ? .16f : .34f)*spring;
                float frameWidth = (perfect ? .265f : whiff ? .190f : .205f) * pop * beatScale;
                float tilt = (whiff ? -4 : 4) + m.side * (perfect ? 12 : 7)*spring;
                float shoulder = (perfect ? .104f : .081f) * m.side;
                float rise = (whiff ? .038f : .078f) + life*.024f;
                Vector3 at = CaptionPoint(camera,projected,shoulder,rise,frameWidth);
                at = AvoidDialogue(camera,at,CaptionPoint(camera,projected,-shoulder,rise,frameWidth),
                    frameWidth,m.lettering.image ? m.lettering.image.height/(float)m.lettering.image.width : .25f);
                // A second shoulder is useful when a pillar is between the camera and the ink.
                if (Blocked(camera,at))
                {
                    var opposite = CaptionPoint(camera,projected,-shoulder,rise+.018f,frameWidth);
                    if (!Blocked(camera,opposite)) at=opposite;
                    else
                    {
                        var ray = at-camera.transform.position;
                        if (Physics.Raycast(camera.transform.position,ray.normalized,out var obstacle,ray.magnitude,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                            at=camera.transform.position+ray.normalized*Mathf.Max(camera.nearClipPlane+.08f,obstacle.distance-.12f);
                    }
                }
                float depth = camera.WorldToViewportPoint(at).z;
                float width = Vector3.Distance(camera.ViewportToWorldPoint(new Vector3(0,.5f,depth)),
                    camera.ViewportToWorldPoint(new Vector3(frameWidth,.5f,depth)));
                var color = Color.white;
                color.a = (perfect ? 1f : whiff ? .82f : .94f) * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,1,life)));
                DrawWord(m.lettering,at,view.rotation*Quaternion.Euler(0,0,tilt),width,color,age);
            }
            if (m.flourish && age >= .12f)
            {
                float life = Mathf.Clamp01((age-.12f)/.62f);
                // An echo on the other shoulder leaves the centre and the regular judgement free.
                float opacity = Mathf.SmoothStep(0,1,life/.13f) * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,life)));
                var camera = game.ActiveCamera;
                Vector3 projected = camera.WorldToViewportPoint(m.point);
                float frameWidth = .185f*(1+.13f*Mathf.Exp(-game.Clock.Phase*9f));
                var at = CaptionPoint(camera,projected,-m.side*.12f,.13f+life*.015f,frameWidth);
                at = AvoidDialogue(camera,at,at,frameWidth,encoreWord.height/(float)encoreWord.width);
                float depth = camera.WorldToViewportPoint(at).z;
                float width = Vector3.Distance(camera.ViewportToWorldPoint(new Vector3(0,.5f,depth)),
                    camera.ViewportToWorldPoint(new Vector3(frameWidth,.5f,depth)));
                DrawWord(m.echo,at,view.rotation*Quaternion.Euler(0,0,9),width,new Color(1,1,1,opacity),age-.12f);
            }
        }

        static Vector3 CaptionPoint(Camera cam, Vector3 contact, float shoulder, float rise, float width)
        {
            float x = Mathf.Clamp(contact.x + shoulder,.027f+width*.54f,.973f-width*.54f);
            float y = Mathf.Clamp(contact.y + rise,.19f,.82f);
            return cam.ViewportToWorldPoint(new Vector3(x,y,Mathf.Max(cam.nearClipPlane+.09f,contact.z-.25f)));
        }

        static bool Blocked(Camera cam, Vector3 point)
        {
            return Physics.Linecast(cam.transform.position,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        static void DrawCard(Card card, Vector3 position, Quaternion rotation, float width, Color color)
        {
            bool visible = card.image && color.a > .008f;
            card.renderer.enabled = visible;
            if (!visible) return;
            card.pose.SetPositionAndRotation(position,rotation);
            card.pose.localScale = new Vector3(width, width*card.image.height/card.image.width, 1);
            card.props.SetTexture(Image,card.image);
            card.props.SetColor(Tint,color);
            card.renderer.SetPropertyBlock(card.props);
        }

        static void Hide(Mark mark)
        {
            mark.live = false;
            mark.ring.renderer.enabled = mark.glint.renderer.enabled = mark.lettering.renderer.enabled = mark.echo.renderer.enabled = false;
            HideWord(mark.lettering);
            HideWord(mark.echo);
        }

        public void Clear()
        {
            cursor = 0;
            HideGuardSigns();
            criticalWeight = brokenWeight = 0; lastGrade = double.NaN;
            if (colorPulse) colorPulse.weight = 0;
            ResetReplies();
            ResetComboMilestones();
            stageOnset = -100;
            if (nice != null) HideWord(nice.card);
            if (bravo != null) HideWord(bravo.card);
            foreach(var mark in marks) if (mark != null) Hide(mark);
        }

        void OnDisable() => Clear();
        void OnDestroy()
        {
            DisposeReplies();
            if (ink) Destroy(ink);
            if (quad) Destroy(quad);
        }
    }
}
