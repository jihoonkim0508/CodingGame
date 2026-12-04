using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The deck's controller, on the DeckUI module in Defense.unity (UI.unity holds one with no battle, for editing). The dock
    // shows how many robots stand (with the one-of-a-kind limits once that robot is in the game),
    // a card per unlocked robot kind (pickable while preparing with one left) and 전투 시작 while a wave can start. The
    // selected robot's menu shows while the battle allows it (preparing, no window open), the robot's outline glowing with
    // it; a Play button stands under each robot with code while a battle is on and calls its function (locked while it runs).
    public sealed class DeckController : MonoBehaviour
    {
        [SerializeField] DeckView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The battle's camera: the menu and the Play buttons stand by their robots on screen")] Camera battleCamera;

        // Whether the selected robot's menu is up this frame (its tag and code chip step aside, DefensePlayerHUD).
        public bool ActionsOpen => isActiveAndEnabled && view && battle && battle.Simulation is DefenseSimulation sim && sim.FindRobot(battle.SelectedId) != null && battle.CanShowRobotActions;

        // A robot kind's card, its count label and a card's size in the dock: the result card shows a rewarded robot as a
        // copy of it (ResultController). The size is a shown card's: the dock sizes only those (DefensePlacementDock), and a
        // robot first handed out is not on the deck yet.
        public (RectTransform card, TMP_Text count, Vector2 size) RobotCard(RobotRole role)
        {
            for (int i = 0; view && battle && i < view.RobotButtons.Length && i < view.RobotLabels.Length; i++)
                if (view.RobotButtons[i] && battle.DefinitionRole(i) == role)
                {
                    var shown = System.Array.Find(view.RobotButtons, b => b && b.gameObject.activeSelf) ?? view.RobotButtons[i];
                    return ((RectTransform)view.RobotButtons[i].transform, view.RobotLabels[i], ((RectTransform)shown.transform).rect.size);
                }
            return default;
        }

        int[] shownCounts;
        int costShown = -1; string costText;
        readonly List<int> playIds = new List<int>();
        int playShown;
        (int, int, bool) shownPlaced = (-1, -1, false);
        // The dock slides down when a wave starts and back up when it ends (2026-12-02); its header strip toggles it while the wave
        // runs or is paused. Outside a wave it stays up, its strip inert (2026-12-03, '전투시작 전에 하단 바가 내려가지 않게').
        DefensePlacementDock dock;
        bool waveOn;

        void Awake()
        {
            if (!view) return;
            dock = view.GetComponentInChildren<DefensePlacementDock>(true);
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
            bool running = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            // Every frame, before the dock's own LateUpdate (it runs at 200): right on the first frame the HUD shows again after
            // the code editor or F1 hid it, and after a new session (retry, restart, the next stage).
            if (dock) dock.Collapsible = running;
            if (running != waveOn) { waveOn = running; if (dock) dock.Open(!running); }
            // The tank's limit only once it is in the game (탱커 from 2-6). Strings only when a number changes.
            var placed = (sim.Robots.Count, sim.Setup.RobotLimit, sim.RobotUnlocked(RobotRole.Tank));
            if (placed != shownPlaced)
            {
                shownPlaced = placed;
                string Limit(RobotRole role) => sim.RobotUnlocked(role) ? $"  ·  {Rules.RoleName(role).Replace(" 로봇", "")} 최대 {sim.Setup.RulesConfig.roleLimits[(int)role]}대" : "";
                view.ShowPlaced($"설치 {sim.Robots.Count} / {sim.Setup.RobotLimit}대{Limit(RobotRole.Tank)}", sim.Robots.Count >= sim.Setup.RobotLimit);
            }
            view.ShowStart(sim.CanPrepare);
            RefreshRobotButtons(battle, view.RobotButtons, view.RobotLabels, "\nx", ref shownCounts);
            RefreshActions(sim);
            RefreshPlayButtons(sim);
        }

        // Shared with the inventory window: unlocked robots show, and only stocked ones can be picked while preparing.
        // shown: each card's count as last written (+1, 0 for none yet), so the text is built only when it changes.
        internal static void RefreshRobotButtons(DefenseBattle battle, Button[] buttons, TMP_Text[] labels, string separator, ref int[] shown)
        {
            var sim = battle.Simulation;
            if (shown == null || shown.Length < buttons.Length) shown = new int[buttons.Length];
            for (int i = 0; i < buttons.Length && i < labels.Length; i++)
            {
                if (!buttons[i]) continue;
                var role = battle.DefinitionRole(i);
                int count = sim.RobotAvailable(role);
                buttons[i].gameObject.SetActive(sim.RobotUnlocked(role));
                buttons[i].interactable = sim.CanPrepare && count > 0;
                bool changed = shown[i] != count + 1;
                shown[i] = count + 1;
                if (buttons[i].TryGetComponent<LearningRobotBadge>(out var badge))
                {
                    if (labels[i] && changed) labels[i].text = count.ToString();
                    badge.Refresh(count, battle.IsPlacing && battle.PlacingDefinition == i, buttons[i].interactable);
                }
                else if (labels[i] && changed) labels[i].text = battle.DefinitionName(i) + separator + count;
            }
        }

        void RefreshActions(DefenseSimulation sim)
        {
            var selected = sim.FindRobot(battle.SelectedId);
            bool open = ActionsOpen && battleCamera;
            view.ShowActions(open);
            Glow(open ? battle.RobotView(selected.Id) : null);
            if (!open) return;
            // Above the robot's head and below its feet, measured on screen (the robot models are 2.5 tall).
            view.PlaceActions(battleCamera.WorldToScreenPoint(DefenseViews.World(selected.Position, 0)), battleCamera.WorldToScreenPoint(DefenseViews.World(selected.Position, DefenseBattle.RobotHeight)));
            view.ShowActionState(sim.UpgradeError(selected.Id) == null, sim.RecallUnlocked,
                !sim.UpgradeUnlocked ? "레벨업\n1-2 해금" : selected.IsMaxLevel ? "최고 레벨" : CostText(sim.UpgradeCostFor(selected)));
        }
        string CostText(int cost)
        {
            if (cost != costShown) { costShown = cost; costText = $"레벨업\n{cost} 코인"; }
            return costText;
        }
        // The menu's robot shows a twinkling black outline (DefenseActorView.ShowSelected; 2026-12-03, the user: "로봇 선택했을
        // 때 로봇 지금 선택된거 확실하게 알아볼수있도록 로봇 근처 테두리 반짝 거리게 해"; steady yellow earlier on 12-04, "너무
        // 반짝여 테두리만 노랗게 해서 알려줘"; pale gold and twinkling since, "외각선 부분만 반짝이게 해줘 너무 노래보여"; black
        // since 2026-12-05, "로봇 현재에서 색은 검은색으로 바꿔줘"; or one of DefenseSelectLooks' white shimmers to try, the
        // same day, "로봇 선택했을 때 흰색으로 반짝이는 거 시안 여러 개 뽑아서 보여줘"), one robot at a time, on and off in the
        // frame the menu shows and hides: another robot clicked, the ground clicked, 이동 (back on where it lands), 회수, 개발,
        // a wave starting.
        DefenseActorView glowing;
        void Glow(DefenseActorView robot)
        {
            if (robot == glowing) return;
            if (glowing) glowing.ShowSelected(false); // a recalled robot's view is switched off or destroyed by now
            glowing = robot;
            DefenseSelectLooks.Viewer = battleCamera; // the shimmer's stars start on the robot's side facing it
            if (robot) robot.ShowSelected(true);
        }
        void OnDisable() => Glow(null);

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
                bool running = bot.Program.Running || sim.CoolingDown(bot);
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
