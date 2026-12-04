using System;
using UnityEngine;

namespace CodingGame.Defense
{
    // The battle's HUD as DefenseBattle reaches it: what it calls (ConfirmStart, Confirm, CloseConfirm, ConfirmOpen, ShowCombatText,
    // ShowPlacementError, ToggleMenu, MenuOpen, SetVisible) handed to the UI modules, and the tag over each robot's head (a
    // world object). Everything on screen is a module's (UI/Modules, each with its controller): the top bar HeaderUI, the goal
    // bar TargetUI, the next-wave panel WaveUI, the deck DeckUI, the result ResultUI and 디버's corner GuideUI, the start check
    // ConfirmUI, combat numbers and the placement error FeedbackUI, the code chips CodeChipUI, the hover card TooltipUI, the
    // prototype's end PrototypeEndUI, the Esc menu EscMenuUI and the boss's plate BossBarUI.
    public sealed class DefensePlayerHUD : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] GameObject canvasRoot;
        [SerializeField] Camera battleCamera;
        [SerializeField, Tooltip("The DeckUI module: a robot's tag steps aside while its action menu is up")] DeckController deck;
        [SerializeField, Tooltip("The FeedbackUI module: combat numbers, kill coins, the leak glow, the placement error")] FeedbackController feedback;
        [SerializeField, Tooltip("The CodeChipUI module: a robot's action wakes its code chip")] CodeChipController codeChips;
        void Start()
        {
            if (!battleCamera || !battle || !canvasRoot) throw new InvalidOperationException("DefensePlayerHUD Inspector 참조를 연결하세요.");
            // The menu has no 이 웨이브 다시하기 (2026-12-04, '이 창에 웨이브 다시 시작 버튼 없애줘'): the HUD's 웨이브 재시작 is the one.
            if (escMenu) escMenu.Toggled += MenuToggled;
        }
        public void SetVisible(bool visible) => canvasRoot.SetActive(visible);
        public void ShowPlacementError(string reason) { if (feedback) feedback.ShowPlacementError(reason); }
        // A hit's number, a kill's coin (FeedbackUI); a robot's action wakes its code chip (CodeChipUI).
        public void ShowCombatText(CombatEvent evt)
        {
            var sim = battle.Simulation;
            if (sim == null || !sim.Options.hitEffects) return;
            if (codeChips) codeChips.NoteAction(evt);
            if (feedback) feedback.ShowCombatText(evt);
        }
        void LateUpdate()
        {
            var sim = battle.Simulation;
            if (sim != null) RefreshRobotStatus(sim);
        }
        // A tag over each robot's head (DefenseDebrief.LiveStatus), a world object standing on its repair icon while it is down
        // (DefenseActorView.ShowTag, 2026-11-28); the selected robot's tag hides while its action menu is open over its head.
        readonly System.Collections.Generic.Dictionary<int, string> resultTags = new System.Collections.Generic.Dictionary<int, string>();
        BattlePhase tagsPhase; int tagsWave;
        void RefreshRobotStatus(DefenseSimulation sim)
        {
            bool results = sim.Phase == BattlePhase.Reward || sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            // The result's tags stand as they are made until the result changes or goes.
            if (!results || tagsPhase != sim.Phase || tagsWave != sim.WaveIndex) { resultTags.Clear(); tagsPhase = sim.Phase; tagsWave = sim.WaveIndex; }
            foreach (var bot in sim.Robots)
            {
                // With the result up, every robot wears its debrief name so the advice points at a robot on the map.
                string text;
                if (!results) text = DefenseDebrief.LiveStatus(sim, bot);
                else if (!resultTags.TryGetValue(bot.Id, out text)) resultTags[bot.Id] = text = DefenseDebrief.ResultTag(sim, bot, ResultController.RobotLabel(battle, sim, bot));
                if (deck && deck.ActionsOpen && bot.Id == battle.SelectedId) text = null;
                var view = battle.RobotView(bot.Id);
                if (view) view.ShowTag(text, battleCamera.transform.rotation);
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
        // The same card with other words (웨이브 재시작's check, 2026-12-05): cancel runs when it closes without yes.
        public void Confirm(string title, System.Collections.Generic.IEnumerable<string> lines, string question, string yes, string no, Action confirmed, Action cancel)
        { if (confirm) confirm.Ask(title, lines, question, yes, no, confirmed, cancel); else confirmed?.Invoke(); }
        public void CloseConfirm() { if (confirm) confirm.Close(); }
    }
}
