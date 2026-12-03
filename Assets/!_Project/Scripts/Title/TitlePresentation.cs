using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CodingGame.TitleScreen
{
    // The title's controller: its intro, one timeline over the title's modules (UI/Modules/Title, MVC 2026-11-29), which it
    // drives through their views: the DF team splash on black, the battlefield fading in as the armies enter in depth layers,
    // the game logo, then the menu, which opens to clicks once it is in. Esc opens the
    // Esc menu, the intro included (the splash skips with a click, Space or Enter). A module switched off (or missing) is left out: without the splash the battlefield comes in at once.
    public sealed class TitlePresentation : MonoBehaviour
    {
        public RectTransform canvasRect;
        [Header("Modules")]
        public TitleSplashView splash;
        public TitleBattlefieldView battlefield;
        public TitleLogoView logo;
        public TitleMenuView menu;
        public TitleSkipView skip;
        [Header("Intro timing (unscaled seconds)")]
        [Min(0)] public float openingBlackHold = .4f;
        [Min(.1f)] public float teamFadeIn = .8f;
        [Min(0)] public float teamHold = 1.15f;
        [Min(.1f)] public float teamFadeOut = .55f;
        [Min(.1f)] public float battlefieldFadeIn = .75f;
        [Min(.1f)] public float factionEntrance = 1.4f;
        [Min(.1f)] public float titleFadeIn = .65f;
        [Min(.1f)] public float menuFadeIn = .55f;
        [Header("Restrained idle motion")]
        public bool idleMotion = true;
        [Range(0, 3)] public float idlePixels = .8f;

        // The modules' parts by their old names (the title probes read these).
        public Image teamLogo => splash ? splash.Logo : null;
        public CanvasGroup teamGroup => splash ? splash.Group : null;
        public CanvasGroup logoGroup => logo ? logo.Group : null;
        public RectTransform logoRect => logo ? logo.Logo : null;
        public CanvasGroup menuGroup => menu ? menu.Group : null;
        public Button startButton => menu ? menu.StartButton : null;
        public Button quitButton => menu ? menu.QuitButton : null;
        public TitleEntranceLayer[] entranceLayers => battlefield ? battlefield.Layers : new TitleEntranceLayer[0];
        public CanvasGroup battlefieldGroup => battlefield ? battlefield.Group : null;
        public RectTransform battlefieldRect => battlefield ? battlefield.Area : null;
        public CanvasGroup skipGroup => skip ? skip.Group : null;

        float elapsed, idleTime;
        UI.EscMenuController escMenu; // the scene's EscMenuUI module: Esc opens it once the intro is over
        TitleExperienceView experience; // the scene's TitleExperienceUI: the coding-experience question after 게임 시작
        int readyFrame = -1;
        bool preview;
        public bool IsReady { get; private set; }
        // The Esc menu or the coding-experience question is up over the title (the turret takes no clicks then).
        public bool OverlayOpen => (escMenu && escMenu.IsOpen) || (experience && experience.IsShowing);
        public bool CanSkipTeamLogo => !IsReady && elapsed < TeamEnd;
        public float Elapsed => elapsed;
        static bool On(Component module) => module && module.gameObject.activeInHierarchy;
        public float TeamEnd => On(splash) ? openingBlackHold + teamFadeIn + teamHold + teamFadeOut : 0;
        public float FactionsStart => TeamEnd + battlefieldFadeIn * .65f;
        public float EntranceDuration => battlefield ? battlefield.EntranceEnd(factionEntrance) : factionEntrance;
        public float LogoStart => FactionsStart + EntranceDuration;
        public float FactionElapsed => elapsed - FactionsStart;
        public float MenuStart => LogoStart + titleFadeIn;
        public float Duration => MenuStart + menuFadeIn;

        void Awake()
        {
            preview = false;
            elapsed = 0;
            idleTime = 0;
            readyFrame = -1;
            IsReady = false;
            var backdrop = canvasRect.Find("Black Backdrop");
            if (backdrop && backdrop.TryGetComponent<Image>(out var black)) black.color = Color.black;
            ConfigureMouseOnlyMenu();
            escMenu = FindFirstObjectByType<UI.EscMenuController>();
            experience = FindFirstObjectByType<TitleExperienceView>();
            Apply(0);
            SetInteraction(false);
        }

        void Update()
        {
            if (preview) return;
            if (GameFlow.Loading) return; // the intro starts when the scene shows
            // Esc opens and closes the menu in every phase, the intro included (it no longer skips the team logo).
            if (escMenu && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) escMenu.Toggle();
            if (!IsReady)
            {
                bool skipped = Keyboard.current != null &&
                    (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame);
                skipped |= Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
                skipped |= Gamepad.current != null && (Gamepad.current.startButton.wasPressedThisFrame || Gamepad.current.buttonSouth.wasPressedThisFrame);
                // Let the opening black frame render before a held launch click can skip.
                if (skipped && CanSkipTeamLogo && elapsed > openingBlackHold + .15f) SkipIntro();
                else
                {
                    // Cold-start shader/driver stalls must not jump over the splash.
                    elapsed = Mathf.Min(Duration, elapsed + Mathf.Min(Time.unscaledDeltaTime, 1f / 15f));
                    Apply(elapsed);
                    if (elapsed >= Duration) CompleteIntro();
                }
            }
            else if (readyFrame >= 0 && Time.frameCount > readyFrame + 1)
            {
                SetInteraction(true);
                readyFrame = -1;
            }
            if (IsReady && idleMotion && battlefield)
            {
                idleTime += Time.unscaledDeltaTime;
                battlefield.Idle(EntranceDuration, idleTime, idlePixels);
            }
            FitBattlefield();
        }

        public void SkipIntro()
        {
            // Skip only the team splash. The battlefield and all entrance beats still play.
            if (!CanSkipTeamLogo) return;
            elapsed = TeamEnd;
            Apply(elapsed);
        }

        void CompleteIntro()
        {
            IsReady = true;
            readyFrame = Time.frameCount;
            if (skip) skip.Show(0);
        }

        void SetInteraction(bool value) { if (menu) menu.SetInteractable(value); }

        public void ConfigureMouseOnlyMenu()
        {
            foreach (var button in new[] { startButton, quitButton })
            {
                if (!button) continue;
                var navigation = button.navigation;
                navigation.mode = Navigation.Mode.None;
                button.navigation = navigation;
            }
            foreach (var events in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            {
                if (events.gameObject.scene != gameObject.scene) continue;
                events.sendNavigationEvents = false;
                events.firstSelectedGameObject = null;
                if (Application.isPlaying) events.SetSelectedGameObject(null);
                var input = events.GetComponent<InputSystemUIInputModule>();
                if (input) { input.move = null; input.submit = null; input.cancel = null; }
            }
        }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        static float Progress(float t, float start, float duration) => Ease((t - start) / Mathf.Max(.01f, duration));

        void Apply(float time)
        {
            if (splash) splash.Show(Progress(time, openingBlackHold, teamFadeIn) * (1 - Progress(time, openingBlackHold + teamFadeIn + teamHold, teamFadeOut)));
            if (battlefield)
            {
                battlefield.Show(Progress(time, TeamEnd, battlefieldFadeIn));
                battlefield.Enter(time - FactionsStart, Progress(time, FactionsStart, factionEntrance));
            }
            if (logo) logo.Show(Progress(time, LogoStart, titleFadeIn));
            if (menu) menu.Show(Progress(time, MenuStart, menuFadeIn));
            if (skip) skip.Show(time > openingBlackHold + .5f && time < TeamEnd ? .55f : 0);
            FitBattlefield();
        }

        void FitBattlefield()
        {
            if (canvasRect && battlefield) battlefield.Fit(canvasRect.rect.size);
        }

#if UNITY_EDITOR
        // Deterministic authoring previews; runtime always begins with DF on black.
        public void PreviewAt(float seconds)
        {
            preview = true;
            Apply(seconds);
            SetInteraction(false);
        }
#endif
    }
}
