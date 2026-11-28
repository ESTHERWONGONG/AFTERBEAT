using TMPro;
using UnityEngine;

namespace MidnightMusicRoom
{
    // Independent, removable test UI. Disable the controller toggle to hide it.
    public sealed class TemporaryBossJumpButton : MonoBehaviour
    {
        FreeRhythmCombatController game;
        FreeCombatHud hud;
        UnityEngine.UI.Button button;
        GameObject view;

        public static void Attach(FreeRhythmCombatController owner, FreeCombatHud host)
        {
            if (host.GetComponent<TemporaryBossJumpButton>()) return;
            var component = host.gameObject.AddComponent<TemporaryBossJumpButton>();
            component.game = owner;
            component.hud = host;
            component.Build();
        }

        void Build()
        {
            view = new GameObject("Temporary_JumpToBoss_Button", typeof(RectTransform),
                typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            var rect = (RectTransform)view.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24, -24);
            rect.sizeDelta = new Vector2(194, 44);
            var fill = view.GetComponent<UnityEngine.UI.Image>();
            fill.color = new Color(.065f, .075f, .09f, .95f);
            fill.raycastTarget = true;
            var border = view.AddComponent<UnityEngine.UI.Outline>();
            border.effectColor = new Color(.72f, .55f, .25f, .9f);
            border.effectDistance = Vector2.one;
            border.useGraphicAlpha = false;
            button = view.GetComponent<UnityEngine.UI.Button>();
            button.targetGraphic = fill;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.8f, 1.6f, 1.25f);
            colors.pressedColor = new Color(2.3f, 1.9f, 1.2f);
            colors.disabledColor = new Color(.6f, .6f, .6f, .6f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            button.onClick.AddListener(Click);
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var lr = (RectTransform)label.transform;
            lr.SetParent(rect, false);lr.anchorMin = Vector2.zero;lr.anchorMax = Vector2.one;
            lr.offsetMin = lr.offsetMax = Vector2.zero;
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = Resources.Load<TMP_FontAsset>("MidnightHUD/Typography/Cinzel-SemiBold SDF") ?? TMP_Settings.defaultFontAsset;
            text.fontSize = 18;text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.95f, .82f, .56f);text.text = "JUMP TO BOSS";
            text.raycastTarget = false;
            Refresh();
        }
        void Click() { if (game && game.JumpToBossForPlaytest()) Refresh(); }
        void Update() => Refresh();
        void Refresh()
        {
            if (!view || !game) return;
            bool visible = game.enableTemporaryBossJump && !game.StoryIntroVisible &&
                !game.TutorialCameraActive && !game.TutorialTransitionActive && !game.BossEntryTransitionActive &&
                (!game.MouseCaptured || game.Paused || game.Rules.Dead || game.Rules.Won) && hud.MenuPage != "Guide";
            view.SetActive(visible);
            button.interactable = visible && game.CanUseTemporaryBossJump;
        }
        void OnDisable() { if (view) view.SetActive(false); }
        void OnDestroy() { if (view) Destroy(view); }
    }
}
