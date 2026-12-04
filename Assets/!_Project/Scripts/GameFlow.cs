using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CodingGame
{
    // Created before the first scene loads and kept across scenes: owns the fade and the Title → Stage → Defense flow.
    public sealed class GameFlow : MonoBehaviour
    {
        public const string TitleScene = "Title", StageScene = "Stage", DefenseScene = "Defense";
        const float FadeSeconds = 0.35f; // without the FadeUI module
        static GameFlow instance;
        // The FadeUI module (UI/Modules/Common/Resources/FadeUI.prefab), made under this canvas before the first scene.
        UI.FadeView fade;
        // The music (Resources/Music, sources and licences in Resources/Music/CREDITS.txt), under the interface sounds, fading
        // with the screen: title on the title, battle on the stage map and in battle (it plays on through the change between
        // them), boss while a boss is out.
        AudioSource music;
        const float MusicVolume = .55f;
        bool changingScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            if (instance) SceneManager.sceneLoaded -= instance.OnSceneLoaded;
            instance = null; Loading = false; Developer = Application.isEditor; // only the Editor starts with it; a build needs the corner clicks
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var root = new GameObject("GameFlow");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<GameFlow>();
            root.AddComponent<Defense.DefenseDevWindow>(); // F1·F2 in every scene (developer rights)
        }

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<GraphicRaycaster>();

            var module = Resources.Load<GameObject>("FadeUI");
            fade = module ? Instantiate(module, transform, false).GetComponent<UI.FadeView>() : null;
            music = VolumeSettings.Route(gameObject.AddComponent<AudioSource>());
            music.loop = true; music.playOnAwake = false; music.spatialBlend = 0; music.volume = 0;

            // Subscribed before the first scene loads, so this also fires for it.
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            loadingWork.Clear(); // the scene before's; this one's Start comes after
            if (scene.name == StageScene) StageMap.StageMapBootstrap.Install(); // the title's buttons: TitleMenuUI's controller
            PlayMusic(scene.name == TitleScene ? "title" : "battle");
            blackOnly = BlackOnly(scene.name);
            StartCoroutine(FadeInAfterLoad());
        }

        // From the start of the track named, unless it is the one playing already.
        public static void PlayMusic(string name)
        {
            var clip = instance ? Resources.Load<AudioClip>("Music/" + name) : null;
            if (!clip || instance.music.clip == clip) return;
            instance.music.clip = clip; instance.music.Play();
        }

        // Loading screen: true while the screen is covered for a scene change. Intros that run on their own clock (the map's
        // build, the title, 디버's typing, the system alert) wait for it, so they start when the scene shows.
        public static bool Loading { get; private set; }
        // What the new scene does under the loading screen before it shows (the battle makes its pools' first copies): asked
        // for from Awake or Start, run here one MoveNext a frame, so the work spreads itself and the screen keeps moving.
        // ponytail: each step is a frame whatever it yields; a step that throws is logged and that work dropped.
        static readonly System.Collections.Generic.Queue<IEnumerator> loadingWork = new System.Collections.Generic.Queue<IEnumerator>();
        public static void WhileLoading(IEnumerator work) => loadingWork.Enqueue(work);
        // The Editor compiles shaders in the background and draws them blank until done; a build has them ready.
        public static bool CompilingShaders =>
#if UNITY_EDITOR
            !Application.isBatchMode && UnityEditor.ShaderUtil.anythingCompiling;
#else
            false;
#endif
        const float LoadingMinSeconds = 1.5f; // once shown, the loading screen stays this long (real time) even for a quick load
        // Assets/ThisIsCodingLoading (the team's loading screen), a nested canvas drawn above the fade.
        GameObject loadingScreen;
        float loadingShownAt;
        // The title and the stage map load under plain black; only the battle shows the loading screen.
        bool blackOnly;
        static bool BlackOnly(string scene) => scene == TitleScene || scene == StageScene;
        void ShowLoading()
        {
            if (!loadingScreen)
            {
                loadingScreen = Instantiate(Resources.Load<GameObject>("LoadingScreen"), transform, false);
                var rect = (RectTransform)loadingScreen.transform; // the prefab's root is a 0x0 canvas: stretch it over the screen
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
                loadingScreen.SetActive(false);
            }
            if (blackOnly || loadingScreen.activeSelf) return;
            loadingScreen.SetActive(true); loadingShownAt = Time.realtimeSinceStartup;
        }

        // Developer rights (the F1 jump panel and F2 balance window in every scene, the battle's F1 panel, 5x speed, the dialogue ids, the stage map's Z/Q keys):
        // on from the start in the Editor only; in any build, development builds included (their play testers met the map's Q
        // wiping progress and 5x speed, play feedback 2-9), ten clicks in a row on the screen's top-left corner, in any scene,
        // turn them on, ten more off. They last while the game runs, shown by "Dev" in the bottom-left corner.
        public static bool Developer { get; private set; }
        // 5x battle speed: whenever developer rights are on.
        public static bool FastSpeed => Developer;
        TMPro.TextMeshProUGUI devMark;
        const int DeveloperClicks = 10;
        const float DeveloperCorner = 120, DeveloperClickGap = 1; // 1080p pixels from the corner; seconds between clicks
        int cornerClicks; float lastCornerClick;
        int fpsFrames; float fpsSeconds; // the mark's frame rate, counted over half a second
        TMPro.TextMeshProUGUI toast; float toastUntil;
        void Update()
        {
            if (toast) toast.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / .4f);
            if (Developer && !devMark)
            {
                devMark = new GameObject("Dev", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TextMeshProUGUI>();
                var rect = devMark.rectTransform; rect.SetParent(transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero; rect.anchoredPosition = new Vector2(16, 10); rect.sizeDelta = new Vector2(320, 40);
                devMark.font = UITheme.Display; devMark.fontSize = 28; devMark.color = UITheme.Primary; devMark.text = "Dev"; devMark.raycastTarget = false;
                devMark.outlineWidth = .25f; devMark.outlineColor = UITheme.Ink;
            }
            if (devMark) devMark.gameObject.SetActive(Developer);
            if (Developer && devMark)
            {
                fpsFrames++; fpsSeconds += Time.unscaledDeltaTime;
                if (fpsSeconds >= .5f) { devMark.text = $"Dev : {Mathf.RoundToInt(fpsFrames / fpsSeconds)}fps"; fpsFrames = 0; fpsSeconds = 0; }
            }
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) CornerClick(mouse.position.ReadValue());
        }
        // A click in any scene (screen pixels): the tenth in a row on the corner, each within a second, toggles developer mode.
        void CornerClick(Vector2 at)
        {
            float corner = DeveloperCorner * Screen.height / 1080f;
            bool inCorner = at.x <= corner && at.y >= Screen.height - corner;
            cornerClicks = !inCorner ? 0 : Time.unscaledTime - lastCornerClick <= DeveloperClickGap ? cornerClicks + 1 : 1;
            lastCornerClick = Time.unscaledTime;
            if (cornerClicks < DeveloperClicks) return;
            cornerClicks = 0; Developer = !Developer;
            ShowToast(Developer ? "개발자 모드 켜짐" : "개발자 모드 꺼짐");
        }
        void ShowToast(string text)
        {
            if (!toast)
            {
                toast = new GameObject("Toast", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TextMeshProUGUI>();
                var rect = toast.rectTransform; rect.SetParent(transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(24, -20); rect.sizeDelta = new Vector2(600, 50);
                toast.font = UITheme.Display; toast.fontSize = 30; toast.color = UITheme.Primary; toast.raycastTarget = false;
                toast.outlineWidth = .25f; toast.outlineColor = UITheme.Ink;
            }
            toast.text = text; toastUntil = Time.unscaledTime + 2;
        }


        // The new scene renders under the black for a few frames before it shows: its shaders compile and its textures upload
        // there (the Editor compiles shaders in the background and draws them blank until done), not in sight.
        IEnumerator FadeInAfterLoad()
        {
            if (fade) fade.Show(1, true);
            Loading = true; // also the first scene, or one loaded without LoadScene
            ShowLoading();
            for (int frame = 0; frame < 3; frame++) yield return null;
            while (loadingWork.Count > 0)
            {
                bool more = false;
                try { more = loadingWork.Peek().MoveNext(); } catch (System.Exception error) { Debug.LogException(error); }
                if (more) yield return null; else loadingWork.Dequeue();
            }
            for (float waited = 0; CompilingShaders && waited < 15; waited += Time.unscaledDeltaTime) yield return null;
            if (loadingScreen.activeSelf)
            {
                while (Time.realtimeSinceStartup - loadingShownAt < LoadingMinSeconds) yield return null;
                loadingScreen.SetActive(false);
            }
            Loading = false;
            // One frame still under full black with Loading off, so what waits for it (1-1's alarm) is up before the black lifts.
            yield return null;
            yield return FadeTo(0f);
            changingScene = false;
            if (fade) fade.Hide();
        }

        IEnumerator FadeTo(float target)
        {
            float start = fade ? fade.Alpha : target, seconds = fade ? fade.Seconds : FadeSeconds;
            for (float elapsed = 0f; elapsed < seconds;)
            {
                elapsed += Time.unscaledDeltaTime;
                SetFade(Mathf.Lerp(start, target, elapsed / seconds));
                yield return null;
            }
            SetFade(target);
        }

        void SetFade(float alpha)
        {
            if (fade) fade.Show(alpha, alpha > 0.001f || changingScene);
            music.volume = MusicVolume * (1 - alpha);
        }

        IEnumerator ChangeScene(string sceneName, float delay)
        {
            changingScene = true;
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            yield return FadeTo(1f);
            Loading = true; blackOnly = BlackOnly(sceneName);
            ShowLoading();
            // The loading screen is drawn before the load starts: the load holds the frame it starts in (longer the first
            // time a scene loads), and that frame still showed the black alone (entering stage 2: black, then the loading screen).
            if (loadingScreen.activeSelf) yield return null;
            yield return SceneManager.LoadSceneAsync(sceneName);
        }

        // delay: seconds to wait before the fade starts (the stage map's camera flies to the stage first). False while a
        // change is under way (nothing happens then).
        public static bool LoadScene(string sceneName, float delay = 0)
        {
            if (!instance || instance.changingScene) return false;
            instance.StartCoroutine(instance.ChangeScene(sceneName, delay));
            return true;
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
