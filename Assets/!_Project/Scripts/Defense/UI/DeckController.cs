using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The deck's controller, on the DeckUI module in Defense.unity (UI.unity holds one with no battle, for editing). The dock
    // shows the battle's status line, how many robots stand (with the one-of-a-kind limits once that robot is in the game),
    // a card per unlocked robot kind (pickable while preparing with one left) and 전투 시작 while a wave can start. The
    // selected robot's menu shows while the battle allows it (preparing, no window open); a Play button stands under each
    // robot with code while a battle is on and calls its function (locked while it runs).
    public sealed class DeckController : MonoBehaviour
    {
        [SerializeField] DeckView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The battle's camera: the menu and the Play buttons stand by their robots on screen")] Camera battleCamera;

        // Whether the selected robot's menu is up this frame (its tag and code chip step aside, DefensePlayerHUD).
        public bool ActionsOpen => isActiveAndEnabled && view && battle && battle.Simulation is DefenseSimulation sim && sim.FindRobot(battle.SelectedId) != null && battle.CanShowRobotActions;

        readonly List<int> playIds = new List<int>();
        int playShown;
        (int, int, int) shownPlaced = (-1, -1, -1);

        void Awake()
        {
            if (!view) return;
            view.ShowActions(false);
            view.HidePlays(0);
            view.RobotChosen += i => { if (battle) battle.ChooseRobot(i); };
            view.StartClicked += () => { if (battle) battle.RequestStartBattle(); };
            view.UpgradeClicked += () => { if (battle) battle.UpgradeSelected(); };
            view.DevelopClicked += () => { if (battle) battle.DevelopSelected(); };
            view.RecallClicked += () => { if (battle) battle.RemoveSelected(); };
            view.MoveClicked += () => { if (battle) battle.MoveSelected(); };
            view.PlayClicked += slot => { if (battle && slot < playIds.Count) battle.PlayRobot(playIds[slot]); };
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            view.ShowNotice(battle.StatusMessage);
            // The one-of-a-kind limits only once that robot is in the game (유틸 from stage 3, 탱커 from 2-4). Strings only when a number changes.
            int unlocked = (sim.RobotUnlocked(RobotRole.Utility) ? 1 : 0) | (sim.RobotUnlocked(RobotRole.Tank) ? 2 : 0);
            var placed = (sim.Robots.Count, sim.Setup.RobotLimit, unlocked);
            if (placed != shownPlaced)
            {
                shownPlaced = placed;
                string Limit(RobotRole role) => sim.RobotUnlocked(role) ? $"  ·  {Rules.RoleName(role).Replace(" 로봇", "")} 최대 {sim.Setup.RulesConfig.roleLimits[(int)role]}대" : "";
                view.ShowPlaced($"설치 {sim.Robots.Count} / {sim.Setup.RobotLimit}대{Limit(RobotRole.Tank)}{Limit(RobotRole.Utility)}  ·  Esc 메뉴", sim.Robots.Count >= sim.Setup.RobotLimit);
            }
            view.ShowStart(sim.CanPrepare);
            RefreshRobotButtons(battle, view.RobotButtons, view.RobotLabels, "\nx");
            RefreshActions(sim);
            RefreshPlayButtons(sim);
        }

        // Shared with the inventory window: unlocked robots show, and only stocked ones can be picked while preparing.
        internal static void RefreshRobotButtons(DefenseBattle battle, Button[] buttons, TMP_Text[] labels, string separator)
        {
            var sim = battle.Simulation;
            for (int i = 0; i < buttons.Length && i < labels.Length; i++)
            {
                if (!buttons[i]) continue;
                var role = battle.DefinitionRole(i);
                int count = sim.RobotAvailable(role);
                buttons[i].gameObject.SetActive(sim.RobotUnlocked(role));
                buttons[i].interactable = sim.CanPrepare && count > 0;
                if (buttons[i].TryGetComponent<LearningRobotBadge>(out var badge))
                {
                    if (labels[i]) labels[i].text = count.ToString();
                    badge.Refresh(count, battle.IsPlacing && battle.PlacingDefinition == i, buttons[i].interactable);
                }
                else if (labels[i]) labels[i].text = battle.DefinitionName(i) + separator + count;
            }
        }

        void RefreshActions(DefenseSimulation sim)
        {
            var selected = sim.FindRobot(battle.SelectedId);
            bool open = ActionsOpen && battleCamera;
            view.ShowActions(open);
            if (!open) return;
            // Above the robot's head and below its feet, measured on screen (the robot models are 2.5 tall).
            view.PlaceActions(battleCamera.WorldToScreenPoint(DefenseViews.World(selected.Position, 0)), battleCamera.WorldToScreenPoint(DefenseViews.World(selected.Position, DefenseBattle.RobotHeight)));
            view.ShowActionState(sim.UpgradeError(selected.Id) == null, sim.RecallUnlocked,
                !sim.UpgradeUnlocked ? "레벨업\n1-2 해금" : selected.IsMaxLevel ? "최고 레벨" : $"레벨업\n{sim.UpgradeCostFor(selected)} 코인");
        }

        // A Play button under each robot with code while a battle is on (play feedback 4, like 'The Farmer Was Replaced'): it
        // calls the robot's function and shows a small "···" (locked) until the function ends. Registered for the tutorial.
        void RefreshPlayButtons(DefenseSimulation sim)
        {
            var ordered = TutorialWatcher.OrderedRobots(sim);
            bool battleOn = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            int shown = 0;
            for (int index = 0; battleOn && battleCamera && index < ordered.Count; index++)
            {
                var bot = ordered[index];
                if (bot.Program == null || bot.Program.IsEmpty || bot.Program.Fault != null) continue;
                bool running = bot.Program.Running;
                var rect = view.ShowPlay(shown, battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position)), running, !running && sim.Phase == BattlePhase.Running);
                if (!rect) break;
                while (playIds.Count <= shown) playIds.Add(0);
                playIds[shown++] = bot.Id;
                battle.Tutorial?.RegisterUITarget(TutorialKeys.Play(index), rect);
            }
            view.HidePlays(shown);
            for (int i = shown; i < playShown; i++) battle.Tutorial?.UnregisterRuntimeTarget(TutorialKeys.Play(i), null);
            playShown = shown;
        }
    }
}
