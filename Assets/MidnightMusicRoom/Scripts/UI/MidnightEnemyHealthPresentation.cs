using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>
    /// Passive enemy-health skin. Reads combat state only; it never writes HP, transforms,
    /// encounter stages or AI. Its four bars are built once, then projected after the camera.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class MidnightEnemyHealthPresentation : MonoBehaviour
    {
        const int Capacity = 4;
        static readonly Vector2 BarSize = new Vector2(140, 33);
        readonly Slot[] slots = new Slot[Capacity];
        RectTransform parentRect;
        Canvas canvas;
        FreeRhythmCombatController game;
        bool requestedVisible = true;

        public bool Ready { get; private set; }
        public int VisibleCount { get; private set; }
        public int PooledCount => Capacity;
        public float HeadHeight { get; set; } = 1.4f;
        public FreeRhythmCombatController BoundGame => game;

        sealed class Slot
        {
            public RectTransform Root;
            public UnityEngine.UI.Image Fill, Trail;
            public FreeRhythmCombatController.FreeEnemy Owner;
            public int PreviousHealth=-1;
            public double HurtTime=-100, LastSongTime=-100;
            public float LossFrom;

            public void UpdateHealth(FreeRhythmCombatController.FreeEnemy enemy, double now, double beats)
            {
                float fraction=Mathf.Clamp01(enemy.Health/(float)Mathf.Max(1,enemy.MaxHealth));
                if (Owner!=enemy || now<LastSongTime || enemy.Health>PreviousHealth)
                    HurtTime=-100;
                else if (enemy.Health<PreviousHealth)
                {
                    LossFrom=Mathf.Max(Fill.fillAmount,Trail.enabled?Trail.fillAmount:0);
                    HurtTime=now;
                }
                Owner=enemy;LastSongTime=now;PreviousHealth=enemy.Health;
                float age=Mathf.Max(0,(float)(now-HurtTime));
                float pulse=MidnightHudPresentation.Heartbeat(beats,fraction);
                float kick=enemy.IsAlive && age<.30f ? Mathf.Exp(-11*age)*Mathf.Cos(age*51) : 0;
                float weight=fraction<=.30f?.030f:fraction<=.6f?.015f:.0065f;
                Root.localScale=Vector3.one*(1+pulse*weight+.038f*kick);
                Fill.fillAmount=fraction;
                Fill.color=fraction<=.30f?Color.Lerp(new Color(1,.64f,.55f),new Color(1,.86f,.75f),pulse):Color.white;
                Trail.enabled=enemy.IsAlive && age<.42f && LossFrom>fraction;
                if (Trail.enabled)
                    Trail.fillAmount=Mathf.Lerp(LossFrom,fraction,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.045f,.42f,age)));
            }
        }

        /// <summary>
        /// Call once beneath the existing HUD canvas (before its modal sibling), after the
        /// real controller has created its enemies. Returns null if approved sprites are absent,
        /// leaving all existing legacy pips available as fallback.
        /// </summary>
        public static MidnightEnemyHealthPresentation Create(RectTransform parent, FreeRhythmCombatController source)
        {
            if (parent == null || source == null) return null;
            var ownerCanvas = parent.GetComponentInParent<Canvas>();
            if (ownerCanvas == null) return null;
            var frame = Resources.Load<Sprite>("MidnightHUD/enemy_health_frame");
            var full = Resources.Load<Sprite>("MidnightHUD/enemy_health_full");
            var empty = Resources.Load<Sprite>("MidnightHUD/enemy_health_empty");
            if (frame == null || full == null || empty == null) return null;

            var go = new GameObject("MidnightEnemyHealthPresentation", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f); rect.offsetMin = rect.offsetMax = Vector2.zero;
            var group = go.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
            var view = go.AddComponent<MidnightEnemyHealthPresentation>();
            view.parentRect = rect; view.canvas = ownerCanvas.rootCanvas; view.game = source;
            view.Build(frame, full, empty);
            view.Ready = true;
            return view;
        }

        public void Bind(FreeRhythmCombatController source)
        {
            RestoreLegacyPips();
            game = source; HideAll();
        }

        public void SetVisible(bool visible)
        {
            requestedVisible = visible;
            if (!visible) HideAll();
        }

        void Build(Sprite frame, Sprite full, Sprite empty)
        {
            for (int i = 0; i < Capacity; i++)
            {
                var root = Rect("TrackedEnemyHealth_" + i, parentRect, new Vector2(.5f, .5f), Vector2.zero, BarSize);
                Image("Empty", root, new Vector2(0, .5f), new Vector2(29.5f, 0), new Vector2(102, 7), empty);
                var trail = Image("HurtRemnant", root, new Vector2(0, .5f), new Vector2(29.5f, 0), new Vector2(102, 7), full);
                trail.type=UnityEngine.UI.Image.Type.Filled;trail.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;
                trail.fillOrigin=0;trail.color=new Color(1,.72f,.44f,.78f);trail.enabled=false;
                var fill = Image("Full", root, new Vector2(0, .5f), new Vector2(29.5f, 0), new Vector2(102, 7), full);
                fill.type = UnityEngine.UI.Image.Type.Filled;
                fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fill.fillOrigin = 0; fill.fillAmount = 1;
                Image("BrassFrame", root, new Vector2(.5f, .5f), Vector2.zero, BarSize, frame);
                slots[i] = new Slot { Root = root, Fill = fill, Trail = trail };
                root.gameObject.SetActive(false);
            }
        }

        // Projection follows the camera's LateUpdate, so lateral camera smoothing does not
        // leave a one-frame screen-space trail behind the enemy's head.
        void LateUpdate() { Render(); }
        void OnEnable() { Canvas.willRenderCanvases += Render; }

        public void Render()
        {
            VisibleCount = 0;
            if (!Ready || game == null || parentRect == null || canvas == null) { HideAll(); return; }
            var camera = game.ActiveCamera;
            var enemies = game.Enemies;
            bool running = requestedVisible && game.HasStarted && game.Rules != null && !game.Rules.Dead && !game.Rules.Won;
            double song=game.Clock!=null?game.Clock.AudioElapsed:0;
            double beats=game.Clock!=null?Mathf.Max(0,game.Clock.CurrentBeat)+game.Clock.Phase:0;
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            for (int i = 0; i < Capacity; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                if (i >= enemies.Count) { slot.Root.gameObject.SetActive(false); continue; }
                var enemy = enemies[i];
                // Only after all three sprites and all four bars exist do we suppress legacy
                // display renderers. SetEnemyHealth may re-enable them on a hit; this later pass
                // suppresses that display again without touching health or destroying objects.
                SetLegacyPips(enemy, false);
                if (enemy!=null)slot.UpdateHealth(enemy,song,beats);
                bool active = running && camera != null && enemy != null && enemy.Root != null && enemy.IsAlive &&
                    (game.Encounter == null || game.Encounter.IsCombatActive(enemy));
                if (!active) { slot.Root.gameObject.SetActive(false); continue; }
                Vector3 world = enemy.Root.position + Vector3.up * (enemy.PuppetMotion != null ? enemy.HeadHeight : HeadHeight);
                Vector3 viewport = camera.WorldToViewportPoint(world);
                if (viewport.z <= camera.nearClipPlane || viewport.z >= camera.farClipPlane ||
                    viewport.x <= 0 || viewport.x >= 1 || viewport.y <= 0 || viewport.y >= 1 ||
                    Physics.Linecast(camera.transform.position, world, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                { slot.Root.gameObject.SetActive(false); continue; }
                // Map the final camera viewport into the actual overlay canvas, not a stale Screen size.
                Vector3 screen = camera.WorldToScreenPoint(world);
                Vector2 local;
                if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    local = new Vector2(parentRect.rect.xMin + viewport.x * parentRect.rect.width, parentRect.rect.yMin + viewport.y * parentRect.rect.height);
                else if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, new Vector2(screen.x, screen.y), uiCamera, out local))
                { slot.Root.gameObject.SetActive(false); continue; }
                Rect bounds = parentRect.rect;
                Vector2 half = BarSize * (.5f*slot.Root.localScale.x);
                if (local.x - half.x < bounds.xMin || local.x + half.x > bounds.xMax ||
                    local.y - half.y < bounds.yMin || local.y + half.y > bounds.yMax)
                { slot.Root.gameObject.SetActive(false); continue; }
                // The utility returns coordinates in parentRect's local space. Direct local
                // position avoids inventing a second Screen/CanvasScaler conversion.
                slot.Root.localPosition = new Vector3(local.x, local.y, 0);
                slot.Root.gameObject.SetActive(true); VisibleCount++;
            }
        }

        void HideAll()
        {
            VisibleCount = 0;
            foreach (var slot in slots) if (slot != null && slot.Root != null) slot.Root.gameObject.SetActive(false);
        }

        static void SetLegacyPips(FreeRhythmCombatController.FreeEnemy enemy, bool visible)
        {
            if (enemy == null || enemy.Pips == null) return;
            foreach (var renderer in enemy.Pips) if (renderer != null) renderer.enabled = visible;
        }

        void RestoreLegacyPips()
        {
            if (!Ready || game == null) return;
            var enemies = game.Enemies;
            for (int i = 0; i < Mathf.Min(Capacity, enemies.Count); i++)
            {
                var enemy = enemies[i];
                bool visible = enemy != null && enemy.IsAlive && (game.Encounter == null || game.Encounter.IsCombatActive(enemy));
                SetLegacyPips(enemy, visible);
            }
        }

        void OnDisable() { Canvas.willRenderCanvases -= Render; HideAll(); RestoreLegacyPips(); }
        void OnDestroy() { RestoreLegacyPips(); }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }

        static UnityEngine.UI.Image Image(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Sprite sprite)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite; image.color = Color.white; image.raycastTarget = false; image.preserveAspect = false; return image;
        }
    }
}
