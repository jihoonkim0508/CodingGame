using System;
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
        [SerializeField] Camera battleCamera;
        [SerializeField, Tooltip("The DeckUI module: a robot's tag and code chip step aside while its action menu is up")] DeckController deck;
        [SerializeField, Tooltip("The FeedbackUI module: combat numbers, kill coins (the coin count bumps as one lands), the leak glow, the placement error")] FeedbackController feedback;
        void Start()
        {
            if (!battleCamera || !battle || !brand || !canvasRoot || !counters) throw new InvalidOperationException("DefensePlayerHUD Inspector 참조를 연결하세요.");
            // No wave time limit (the user, 2026-11-19): the header's 시간 stat goes, and 웨이브 and 남은 적 move one slot right
            // to close the gap before 코인. Set here so the scene stays as it is.
            if (timeCounter && waveCounter && enemyCounter)
            {
                var timeStat = (RectTransform)timeCounter.transform.parent; var enemyStat = (RectTransform)enemyCounter.transform.parent;
                var step = new Vector2(timeStat.anchoredPosition.x - enemyStat.anchoredPosition.x, 0);
                timeStat.gameObject.SetActive(false);
                enemyStat.anchoredPosition += step; ((RectTransform)waveCounter.transform.parent).anchoredPosition += step;
            }
            // The goal bar is the TargetUI module's (TargetController); the next-wave panel, pause/speed and the wave call are the
            // WaveUI module's (WaveController); the dock, the robot cards, the action menu and the Play buttons the DeckUI module's
            // (DeckController); the result the ResultUI module's (ResultController), 디버's corner the GuideUI module's
            // (GuideController), the start check the ConfirmUI module's (ConfirmController), combat numbers, coins, the leak glow
            // and the placement error the FeedbackUI module's (FeedbackController).
            if (feedback) feedback.CoinLanded += () => coinLandedAt = Time.unscaledTime;
            if (escMenu) escMenu.Toggled += MenuToggled;
        }
#if UNITY_EDITOR
        // The code chips' layer, built once in the editor and saved with the scene (13차), and the Play triangle their ▶ uses
        // (Resources/LearningSkins/PlayTriangle). Rerunnable: what is there stays. (What else the HUD built is the modules'.)
        public void BakeParts(Sprite triangle)
        {
            playIcon = triangle;
            if (!statusLayer) BuildStatusLayer();
        }
        public bool PartsBaked => statusLayer;
#endif
        public void SetVisible(bool visible) => canvasRoot.SetActive(visible);
        public void ShowPlacementError(string reason) { if (feedback) feedback.ShowPlacementError(reason); }
        // A hit's number, a kill's coin (FeedbackUI); a robot's action wakes its code chip (Fx).
        public void ShowCombatText(CombatEvent evt)
        {
            var sim = battle.Simulation;
            if (sim == null || !sim.Options.hitEffects) return;
            NoteAction(evt);
            if (feedback) feedback.ShowCombatText(evt);
        }
        void LateUpdate()
        {
            var sim = battle.Simulation;
            if (sim == null) return;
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
            RefreshCodeHolograms(sim); // DefensePlayerHUD.Fx.cs
            // The coin count bumps as a kill's coin lands in it.
            float bump = Mathf.Clamp01(1 - (Time.unscaledTime - coinLandedAt) / .25f);
            if (coinCounter && (bump > 0 || bumped)) { coinCounter.transform.localScale = Vector3.one * (1 + .3f * bump * bump); bumped = bump > 0; }
            ShowPrototypeEnd(ended && battle.PrototypeEnded, sim);
        }
        (int, int, int) shownCounters = (-1, -1, -1), shownWave = (-1, -1, -1), shownEnemies = (-1, -1, -1),
            shownCoins = (-1, -1, -1);
        static bool Changed(ref (int, int, int) shown, (int, int, int) now) { if (shown == now) return false; shown = now; return true; }
        float coinLandedAt = -9; bool bumped;
        // A layer that moves or changes every frame gets its own canvas, so only it is rebuilt, not the whole PlayerCanvas.
        static void OwnCanvas(GameObject layer, bool clickable)
        {
            if (!layer.GetComponent<Canvas>()) layer.AddComponent<Canvas>();
            if (clickable && !layer.GetComponent<GraphicRaycaster>()) layer.AddComponent<GraphicRaycaster>();
        }
        [SerializeField, HideInInspector] Sprite playIcon; // Resources/LearningSkins/PlayTriangle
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
