using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    public sealed partial class DefensePlayerHUD : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] GameObject canvasRoot;
        [SerializeField, Tooltip("상단 바 왼쪽: 스테이지-웨이브와 섬 이름")] TMP_Text brand;
        [SerializeField] TMP_Text counters;
        [SerializeField] TMP_Text waveCounter, enemyCounter, timeCounter, coinCounter;
        [SerializeField] CanvasGroup placementToast;
        [SerializeField] TMP_Text placementToastText;
        [SerializeField] Camera battleCamera;
        [SerializeField, Tooltip("The DeckUI module: a robot's tag and code chip step aside while its action menu is up")] DeckController deck;
        Coroutine placementFeedback;
        Vector2 toastPosition;
        void Start()
        {
            if (!battleCamera || !placementToast || !placementToastText || !battle || !brand || !canvasRoot || !counters) throw new InvalidOperationException("DefensePlayerHUD Inspector 참조를 연결하세요.");
            // No wave time limit (the user, 2026-11-19): the header's 시간 stat goes, and 웨이브 and 남은 적 move one slot right
            // to close the gap before 코인. Set here so the scene stays as it is.
            if (timeCounter && waveCounter && enemyCounter)
            {
                var timeStat = (RectTransform)timeCounter.transform.parent; var enemyStat = (RectTransform)enemyCounter.transform.parent;
                var step = new Vector2(timeStat.anchoredPosition.x - enemyStat.anchoredPosition.x, 0);
                timeStat.gameObject.SetActive(false);
                enemyStat.anchoredPosition += step; ((RectTransform)waveCounter.transform.parent).anchoredPosition += step;
            }
            toastPosition = ((RectTransform)placementToast.transform).anchoredPosition;
            placementToast.alpha = 0;
            // The goal bar is the TargetUI module's (TargetController); the next-wave panel, pause/speed and the wave call are the
            // WaveUI module's (WaveController); the dock, the robot cards, the action menu and the Play buttons the DeckUI module's
            // (DeckController); the result the ResultUI module's (ResultController).
            // Parts baked in the scene (BakeParts) get their listeners and pools here.
            foreach (var label in floaterLabels) floaters.Add(new Floater { label = label });
            if (escMenu) escMenu.Toggled += MenuToggled;
        }
#if UNITY_EDITOR
        // The parts the battle used to build the first time it needed them (combat numbers, the leak glow, the code chips'
        // layer), built once in the editor and saved with the scene (13차); the glow and the Play triangle are textures in
        // Resources/LearningSkins instead of made at load. Rerunnable: what is there stays. (The wave call, the Play buttons
        // and the result's parts are the WaveUI, DeckUI and ResultUI modules'.)
        public void BakeParts(Sprite glow, Sprite triangle)
        {
            edgeGlow = glow; playIcon = triangle;
            if (!floaterLayer) BuildFloaterLayer();
            while (floaterLabels.Count < MaxFloaters) MakeFloaterLabel();
            if (!leakFlash) BuildLeakFlash();
            if (!statusLayer) BuildStatusLayer();
        }
        public bool PartsBaked => floaterLayer && leakFlash && statusLayer;
#endif
        public void SetVisible(bool visible) => canvasRoot.SetActive(visible);
        public void ShowPlacementError(string reason)
        {
            if (placementFeedback != null) StopCoroutine(placementFeedback);
            placementToastText.text = "설치 불가능!\n" + reason;
            placementFeedback = StartCoroutine(PlacementFeedback());
        }
        IEnumerator PlacementFeedback()
        {
            var rect = (RectTransform)placementToast.transform;
            for (float elapsed = 0; elapsed < 1.8f; elapsed += Time.unscaledDeltaTime)
            {
                rect.anchoredPosition = toastPosition + Vector2.right * (elapsed < .35f ? Mathf.Sin(elapsed * 90) * 9 * (1 - elapsed / .35f) : 0);
                placementToast.alpha = 1 - Mathf.Clamp01((elapsed - 1.1f) / .7f);
                yield return null;
            }
            rect.anchoredPosition = toastPosition; placementToast.alpha = 0; placementFeedback = null;
        }
        void LateUpdate()
        {
            var sim = battle.Simulation;
            if (sim == null) return;
            FlashLeak(sim);
            AnimateFloaters();
            bool ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            bool fighting = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            string state = ended ? "작전 종료" : fighting ? "전투 중" : "정비 중";
            // Strings are made only when the number behind them changes (13차 132): this ran every frame.
            if (Changed(ref shownCounters, (battle.Stage, ended ? 2 : fighting ? 1 : 0, 0)))
                counters.text = $"{battle.Stage} 스테이지  ·  {state}";
            if (waveCounter && Changed(ref shownWave, (sim.WaveIndex, sim.Setup.Waves.Length, 0))) waveCounter.text = $"{sim.WaveIndex+1} / {sim.Setup.Waves.Length}";
            int enemies = sim.RemainingEnemies;
            if (enemyCounter && Changed(ref shownEnemies, (enemies, 0, 0))) enemyCounter.text = enemies.ToString();
            if (coinCounter && Changed(ref shownCoins, (sim.Coins, 0, 0))) coinCounter.text = sim.Coins.ToString("N0");
            RefreshRobotStatus(sim);
            RefreshCodeHolograms(sim); AnimateCoins(); // DefensePlayerHUD.Fx.cs
            ShowPrototypeEnd(ended && battle.PrototypeEnded, sim);
        }
        (int, int, int) shownCounters = (-1, -1, -1), shownWave = (-1, -1, -1), shownEnemies = (-1, -1, -1),
            shownCoins = (-1, -1, -1);
        static bool Changed(ref (int, int, int) shown, (int, int, int) now) { if (shown == now) return false; shown = now; return true; }
        // A layer that moves or changes every frame gets its own canvas, so only it is rebuilt, not the whole PlayerCanvas.
        static void OwnCanvas(GameObject layer, bool clickable)
        {
            if (!layer.GetComponent<Canvas>()) layer.AddComponent<Canvas>();
            if (clickable && !layer.GetComponent<GraphicRaycaster>()) layer.AddComponent<GraphicRaycaster>();
        }
        // The damage a hit did, over the enemy (a kill's coin flies to the counter, DefensePlayerHUD.Fx): rising and fading, so every attack the code makes
        // shows its result. A small pool is reused oldest first, so a burst of hits never piles up labels.
        // lastAt: the last hit rolled into it (its fade and pop count from there, its rise from born); enemy/total: whose hits it sums.
        sealed class Floater { public TextMeshProUGUI label; public Vector3 world; public float born, lastAt, life, rise, drift, pop = .35f, total; public int enemy; }
        float usualHit;
        // One number per enemy: hits on it within RollSeconds of the last add up in the number shown, so a group under
        // several robots reads "12.4" over each enemy, not "4.8 4 2 8.4" (2026-11-26).
        const float RollSeconds = .4f;
        readonly System.Collections.Generic.Dictionary<int, Floater> rolling = new System.Collections.Generic.Dictionary<int, Floater>();
        readonly System.Collections.Generic.List<Floater> floaters = new System.Collections.Generic.List<Floater>();
        [SerializeField, HideInInspector] RectTransform floaterLayer;
        [SerializeField, HideInInspector] System.Collections.Generic.List<TextMeshProUGUI> floaterLabels = new System.Collections.Generic.List<TextMeshProUGUI>();
        const int MaxFloaters = 24;
        const float EnemyHeadHeight = 1.8f;
        public void ShowCombatText(CombatEvent evt)
        {
            var sim = battle.Simulation;
            if (sim == null || !sim.Options.hitEffects) return;
            NoteAction(evt);
            if ((evt.Kind == "hit" || evt.Kind == "projectile-hit") && evt.AppliedAmount > 0)
            {
                // A hit well above the usual (the running average) pops bigger and golden.
                float amount = evt.AppliedAmount; usualHit = usualHit <= 0 ? amount : Mathf.Lerp(usualHit, amount, .08f);
                bool big = amount >= 6 && amount >= usualHit * 1.6f;
                float now = Time.unscaledTime;
                if (rolling.TryGetValue(evt.Target, out var shown) && shown.enemy == evt.Target && shown.label.gameObject.activeSelf && now - shown.lastAt < RollSeconds)
                {
                    shown.total += amount; shown.lastAt = now; shown.label.text = shown.total.ToString("0.#");
                    if (big) { shown.label.color = new Color(1, .8f, .3f); shown.label.fontSize = Mathf.Max(shown.label.fontSize, 40); shown.pop = .8f; }
                    return;
                }
                var floater = Float(evt.Position, amount.ToString("0.##"), big ? new Color(1, .8f, .3f) : Color.white, big ? 40 : 30, big ? .8f : .6f, big ? 64 : 46, big ? .8f : .35f);
                floater.enemy = evt.Target; floater.total = amount; rolling[evt.Target] = floater;
            }
            else if (evt.Kind == "reflect") // a reflector sent the hit back: over the robot that made it
                Float(evt.Position, "반사 -" + evt.Amount.ToString("0.#"), new Color(1, .42f, .36f), 32, .8f, 60);
            else if (evt.Kind == "reflect-on")
                Float(evt.Position, "반사!", new Color(.8f, .97f, 1), 28, .7f, 50);
            else if (evt.Kind == "hold") // a tank's shield stopped an enemy on the road
                Float(evt.Position, "붙잡음", new Color(.86f, .74f, 1), 26, .6f, 44);
            else if (evt.Kind == "guard-break") // the guard is gone: the tank is knocked back, the ones it held walk on
                Float(evt.Position, "가드 붕괴!", DefenseHealthBars.KnockedColor, 36, 1.1f, 70, .8f);
            else if (evt.Kind == "blocked") // a centipede segment that is not its open end
                Float(evt.Position, "막힘", new Color(.62f, .7f, .82f), 28, .6f, 46);
            else if (evt.Kind == "killed" && sim.Setup.PlayerFlow && sim.KillCoins > 0)
                FlyCoin(evt.Position, sim.KillCoins); // a coin with "+n" flies into the header's coin count
        }
        Floater Float(System.Numerics.Vector2 position, string text, Color color, float size, float life, float rise, float pop = .35f)
        {
            if (!floaterLayer) BuildFloaterLayer();
            // A resting label, else a new one up to the pool's size, else the oldest (a loop, not a query per hit).
            Floater floater = null, oldest = null;
            foreach (var f in floaters)
            {
                if (!f.label.gameObject.activeSelf) { floater = f; break; }
                if (oldest == null || f.born < oldest.born) oldest = f;
            }
            if (floater == null && floaters.Count < MaxFloaters) floaters.Add(floater = new Floater { label = MakeFloaterLabel() });
            floater ??= oldest;
            // Scattered round the head and rising at its own pace, so hits landing together read as separate numbers.
            floater.world = DefenseViews.World(position, EnemyHeadHeight) + DefenseHitVisuals.Scatter();
            floater.born = floater.lastAt = Time.unscaledTime; floater.life = life; floater.rise = rise * UnityEngine.Random.Range(.85f, 1.15f); floater.enemy = 0;
            // px to the side; a number landing on one just shown over the same enemy goes to its other side, so two hits
            // together never read as one number ("78.4"). ponytail: a third at once may overlap the first; fine at 0.6 s life.
            Floater beside = null;
            foreach (var f in floaters)
                if (f != floater && f.label.gameObject.activeSelf && Time.unscaledTime - f.born < .3f && (f.world - floater.world).sqrMagnitude < 1) beside = f;
            floater.label.text = text; floater.label.fontSize = size; floater.label.color = color; floater.pop = pop;
            floater.drift = UnityEngine.Random.Range(-30f, 30f);
            if (beside != null)
            {
                // From the same point as that one, clear of its width (with the pop's 1.35x) on its other side; the world
                // scatter could otherwise undo the side.
                float gap = (beside.label.preferredWidth + floater.label.preferredWidth) * .5f * 1.35f + UnityEngine.Random.Range(4f, 16f);
                floater.world = beside.world + Vector3.up * UnityEngine.Random.Range(-.1f, .15f);
                floater.drift = beside.drift - (beside.drift < 0 ? -1 : 1) * gap;
            }
            floater.label.gameObject.SetActive(true);
            return floater;
        }
        void BuildFloaterLayer()
        {
            floaterLayer = new GameObject("Combat text", typeof(RectTransform)).GetComponent<RectTransform>();
            floaterLayer.SetParent(canvasRoot.transform, false); floaterLayer.SetSiblingIndex(0); OwnCanvas(floaterLayer.gameObject, false);
            floaterLayer.anchorMin = Vector2.zero; floaterLayer.anchorMax = Vector2.one; floaterLayer.sizeDelta = Vector2.zero;
        }
        TextMeshProUGUI MakeFloaterLabel()
        {
            var label = new GameObject("Floater", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(floaterLayer, false); label.rectTransform.sizeDelta = new Vector2(200, 40);
            label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap; label.raycastTarget = false;
            // Numbers over the world share Jalnan's thin-outline Label look (one material, not an instance per floater).
            if (UITheme.Display && UITheme.Label) { label.font = UITheme.Display; label.fontSharedMaterial = UITheme.Label; }
            else { label.font = counters.font; label.outlineWidth = .32f; label.outlineColor = UITheme.Ink; }
            label.gameObject.SetActive(false);
            floaterLabels.Add(label);
            return label;
        }
        void AnimateFloaters()
        {
            var canvas = (RectTransform)canvasRoot.transform;
            float now = Time.unscaledTime;
            foreach (var f in floaters)
            {
                if (!f.label.gameObject.activeSelf) continue;
                // k: the fade and pop since the last hit rolled in; the rise runs once from the first.
                float k = (now - f.lastAt) / f.life, up = Mathf.Min(1, (now - f.born) / f.life);
                if (k >= 1) { f.label.gameObject.SetActive(false); if (rolling.TryGetValue(f.enemy, out var r) && r == f) rolling.Remove(f.enemy); continue; }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, battleCamera.WorldToScreenPoint(f.world), null, out var at);
                // Pops up fast, then drifts; fades over the last half.
                f.label.rectTransform.anchoredPosition = at + new Vector2(f.drift, f.rise * (1 - (1 - up) * (1 - up)));
                f.label.alpha = k < .5f ? 1 : 1 - (k - .5f) * 2;
                f.label.transform.localScale = Vector3.one * (k < .12f ? 1 + f.pop * (1 - k / .12f) : 1);
                shownFloaters.Add(f.label);
            }
            // Numbers over a crowd that would overlap: each one (lowest first) moves up clear of those below it.
            shownFloaters.Sort((a, b) => a.rectTransform.anchoredPosition.y.CompareTo(b.rectTransform.anchoredPosition.y));
            for (int i = 0; i < shownFloaters.Count; i++)
            {
                var upper = shownFloaters[i]; var p = upper.rectTransform.anchoredPosition;
                for (int j = 0; j < i; j++)
                {
                    var lower = shownFloaters[j]; var q = lower.rectTransform.anchoredPosition;
                    float clear = q.y + (upper.fontSize + lower.fontSize) * .5f + 2;
                    if (Mathf.Abs(p.x - q.x) < (upper.preferredWidth + lower.preferredWidth) * .5f + 4 && p.y < clear) p.y = clear;
                }
                upper.rectTransform.anchoredPosition = p;
            }
            shownFloaters.Clear();
        }
        readonly System.Collections.Generic.List<TextMeshProUGUI> shownFloaters = new System.Collections.Generic.List<TextMeshProUGUI>();

        // When an enemy reaches the core the screen's edges glow red for a moment (the core bar shakes with it), so a leak
        // is felt even while the player is looking at the other end of the road.
        [SerializeField, HideInInspector] Image leakFlash;
        [SerializeField, HideInInspector] Sprite edgeGlow, playIcon; // Resources/LearningSkins/LeakEdgeGlow, PlayTriangle
        int shownCoreHealth = -1;
        float leakFlashAt = -100;
        const float LeakFlashSeconds = .7f;
        void FlashLeak(DefenseSimulation sim)
        {
            if (!leakFlash) BuildLeakFlash();
            if (shownCoreHealth >= 0 && sim.BaseHealth < shownCoreHealth) leakFlashAt = Time.unscaledTime;
            shownCoreHealth = sim.BaseHealth;
            float k = 1 - Mathf.Clamp01((Time.unscaledTime - leakFlashAt) / LeakFlashSeconds);
            leakFlash.color = new Color(1, .16f, .12f, .6f * k * k);
            leakFlash.enabled = k > 0;
        }
        void BuildLeakFlash()
        {
            leakFlash = new GameObject("Leak flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = leakFlash.rectTransform; rect.SetParent(canvasRoot.transform, false); rect.SetSiblingIndex(1);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            leakFlash.sprite = edgeGlow ? edgeGlow : Sprite.Create(EdgeGlowTexture(), new Rect(0, 0, 128, 128), new Vector2(.5f, .5f));
            leakFlash.raycastTarget = false; leakFlash.enabled = false;
        }
        // Clear in the middle, opaque toward the edges (saved as Resources/LearningSkins/LeakEdgeGlow by the editor).
        public static Texture2D EdgeGlowTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                    float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * .6f + Mathf.Sqrt(dx * dx + dy * dy) / 1.414f * .4f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, edge))));
                }
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }

        // A right-pointing triangle, antialiased (saved as Resources/LearningSkins/PlayTriangle by the editor).
        public static Texture2D PlayTriangleTexture()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float u = (x + .5f) / 64, v = (y + .5f) / 64;
                float inside = Mathf.Min(u - .12f, (.5f - Mathf.Abs(v - .5f)) * 1.6f - (u - .12f) * .8f);
                pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(inside * 40)));
            }
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }
        [SerializeField, HideInInspector] RectTransform statusLayer; // the code holograms' layer (Fx)
        static Sprite playTriangle;
        // A tag over each robot's head (DefenseDebrief.LiveStatus), a world object standing on its health bar
        // (DefenseActorView.ShowTag, 2026-11-28); the selected robot's tag hides while its action menu is open over its head.
        void RefreshRobotStatus(DefenseSimulation sim)
        {
            bool results = sim.Phase == BattlePhase.Reward || sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            foreach (var bot in sim.Robots)
            {
                // With the result up, every robot wears its debrief name so the advice points at a robot on the map.
                string text = results ? DefenseDebrief.ResultTag(sim, bot, ResultController.RobotLabel(battle, sim, bot)) : DefenseDebrief.LiveStatus(sim, bot);
                if (deck && deck.ActionsOpen && bot.Id == battle.SelectedId) text = null;
                var view = battle.RobotView(bot.Id);
                if (view) view.ShowTag(text, battleCamera.transform.rotation);
            }
        }
        void BuildStatusLayer()
        {
            var canvas = (RectTransform)canvasRoot.transform;
            statusLayer = new GameObject("Robot status", typeof(RectTransform)).GetComponent<RectTransform>();
            statusLayer.SetParent(canvas, false); statusLayer.SetSiblingIndex(0); OwnCanvas(statusLayer.gameObject, true);
            statusLayer.anchorMin = Vector2.zero; statusLayer.anchorMax = Vector2.one; statusLayer.sizeDelta = Vector2.zero; statusLayer.pivot = canvas.pivot;
        }
        // The prototype's last stage won: the whole screen goes black with white Jalnan letters (the planner); a click goes to the stage map.
        // On its own canvas over the result banner (ResultUI, sorting order 6), under the Esc menu (90).
        GameObject prototypeEnd;
        void ShowPrototypeEnd(bool show, DefenseSimulation sim)
        {
            if (!show) { if (prototypeEnd) prototypeEnd.SetActive(false); return; }
            if (!prototypeEnd)
            {
                var cover = new GameObject("Prototype end", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
                cover.SetParent(canvasRoot.transform, false);
                cover.anchorMin = Vector2.zero; cover.anchorMax = Vector2.one; cover.offsetMin = cover.offsetMax = Vector2.zero;
                var black = cover.GetComponent<Image>(); black.color = Color.black;
                var click = cover.GetComponent<Button>(); click.transition = Selectable.Transition.None; click.onClick.AddListener(battle.ContinueCampaign);
                var over = cover.gameObject.AddComponent<Canvas>(); over.overrideSorting = true; over.sortingOrder = 7; cover.gameObject.AddComponent<GraphicRaycaster>();
                var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                text.rectTransform.SetParent(cover, false);
                text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one; text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
                text.font = UITheme.Display ? UITheme.Display : counters.font; text.fontStyle = FontStyles.Bold; text.color = Color.white;
                text.fontSize = 88; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
                prototypeEnd = cover.gameObject;
                prototypeEnd.SetActive(false); // the text is filled below as it shows
            }
            if (!prototypeEnd.activeSelf)
            {
                prototypeEnd.GetComponentInChildren<TextMeshProUGUI>().text =
                    $"<size=45%>PROTOTYPE END</size>\n프로토타입은 여기까지 개발되었어요!\n\n<size=45%>스테이지 {battle.Stage} · {battle.Stage}-{sim.Setup.Waves.Length}까지가 지금 개발된 프로토타입이에요.\n다음 스테이지는 개발 중입니다.\n\n\n화면을 누르면 스테이지 맵으로 돌아가요</size>";
                prototypeEnd.SetActive(true);
                prototypeEnd.transform.SetAsLastSibling(); // once, as it shows: an Esc menu opened later stays above it
            }
        }
        // Esc: the EscMenuUI module (UI/Modules/EscMenuUI.prefab, its own controller) over the battle and over a lesson. A running
        // wave pauses while it is open and resumes when it closes; a lesson waits (DefenseBattle.MenuOpened). A module switched
        // off in the scene leaves Esc doing nothing.
        [SerializeField] UI.EscMenuController escMenu;
        bool pausedByMenu;
        public bool MenuOpen => escMenu && escMenu.IsOpen;
        public void ToggleMenu() { if (escMenu) escMenu.Toggle(); }
        void MenuToggled(bool open)
        {
            var sim = battle.Simulation;
            if (open) pausedByMenu = sim != null && sim.Phase == BattlePhase.Running;
            battle.MenuOpened(open, pausedByMenu);
            if (!open) pausedByMenu = false;
        }
        // The 전투 시작 check (the user, 2026-11-19): the ConfirmUI module (UI/Modules/ConfirmUI.prefab, its own controller).
        // Switched off in the scene, the battle starts without asking.
        [SerializeField] ConfirmController confirm;
        public bool ConfirmOpen => confirm && confirm.IsOpen;
        public void ConfirmStart(System.Collections.Generic.IEnumerable<string> problems, Action start) { if (confirm) confirm.Ask(problems, start); else start?.Invoke(); }
        public void CloseConfirm() { if (confirm) confirm.Close(); }
    }
}
