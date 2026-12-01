using System.Collections;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The rest of the battle scene's UI (2026-11-29, phase 3), each at a moment it shows, as the game shows it and with the
    // world cameras drawing nothing (_ui, for a pixel-by-pixel before/after comparison): the code editor on a robot (block
    // and Python tabs, the hint popup in each tab), the inventory and the block guide at 2-1; the team board and its lines in the editor
    // and the boss warning at 4-1; 1-1's lesson (the system alert, a line with the spotlight, a pointer into the editor).
    // Only calls that were there before the modules, so the same tour runs on both sides. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunBattleModules -logFile battle.log
    // TestResults/Editor/battle/NN_*.png, 1920x1080. RunBattleModulesEdited does the same after the modules' prefab edits
    // (UIModuleEdits) and puts them back.
    public static partial class ScreenTour
    {
        public static void RunBattleModules() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/battle", BattleModules(false)); }
        public static void RunBattleModulesEdited() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/battle-edited", BattleModules(true)); }

        static UnityEngine.UI.Button EditorHintButton() => Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .First(b => b.name == "Hint" && b.transform.parent && b.transform.parent.GetComponent<CommandCodingPanel>());

        static IEnumerator BattleModules(bool edited)
        {
            var restore = edited ? UIModuleEdits.Apply() : null;
            try
            {
                DevTest.PlayDefense(2, 1, true, Sandbox);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                Deploy();
                var battle = DevTest.Battle; var bot = DevTest.Sim.Robots.First();
                battle.SelectRobot(bot.Id); battle.CodeEditor.Open(bot.Id);
                yield return Seconds(1.5);
                yield return Pair("editor_2-1");
                battle.CodeEditor.Panel.SetMode(CodingMode.Python);
                yield return Seconds(.8);
                yield return Pair("editor_python_2-1");
                battle.CodeEditor.Panel.SetMode(CodingMode.Block);
                battle.CodeEditor.Close(false);
                yield return Seconds(.5);
                var inventory = Object.FindFirstObjectByType<DefenseInventoryUI>(FindObjectsInactive.Include);
                inventory.Toggle();
                yield return Seconds(.5);
                Debug.Log($"[ScreenTour] inventory open {inventory.IsOpen}");
                yield return Pair("inventory_2-1");
                inventory.Close();
                var help = Object.FindFirstObjectByType<DefenseBlockHelp>(FindObjectsInactive.Include);
                help.Open();
                yield return Seconds(.5);
                Debug.Log($"[ScreenTour] block guide open {help.IsOpen}");
                yield return Pair("blockhelp_2-1");
                help.Close();

                DevTest.PlayDefense(4, 1, true, Sandbox);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1.5);
                yield return Pair("teamboard_4-1");
                DevTest.Battle.CodeEditor.OpenBoard();
                yield return Seconds(1);
                yield return Pair("editor_board_4-1");
                DevTest.Battle.CodeEditor.Close(false);
                yield return Seconds(.5);
                Object.FindFirstObjectByType<DefenseBossWarning>(FindObjectsInactive.Include).Play(0);
                yield return Seconds(1);
                yield return Pair("boss_warning_4-1");
                yield return Seconds(DefenseBossWarning.Seconds);

                // 1-1's lesson: the opening alert, then the first line that points at something outside the editor and the
                // first that points into it.
                DevTest.PlayDefense(1, 1, true, new DefenseTestOptions { tutorial = true, tutorialInput = true });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1.2);
                yield return Pair("tutorial_alert_1-1");
                var steps = DevTest.Sequence(1, 1).steps;
                int outside = System.Array.FindIndex(steps, s => s.targetKeys.Length > 0 && !s.openEditor && !s.targetKeys.Any(k => k.StartsWith("Editor.")));
                int inside = System.Array.FindIndex(steps, s => s.targetKeys.Any(k => k.StartsWith("Editor.")));
                foreach (var (step, name) in new[] { (outside, "tutorial_line_1-1"), (inside, "tutorial_editor_1-1") })
                {
                    if (step < 0) continue;
                    DevTest.JumpTutorial(1, 1, step);
                    yield return Seconds(4);
                    Debug.Log($"[ScreenTour] {name}: step {steps[step].stepId}, targets {string.Join(" ", steps[step].targetKeys)}, tutorial active {DevTest.Battle.Tutorial.IsActive}");
                    yield return Pair(name);
                }
                // The first lesson line with a hint (the editor open on it), its popup opened with the hint button.
                var hinted = Enumerable.Range(1, 5).Select(w => (w, s: DevTest.Sequence(1, w))).Where(x => x.s)
                    .Select(x => (x.w, i: System.Array.FindIndex(x.s.steps, s => !string.IsNullOrWhiteSpace(s.hintCode)))).FirstOrDefault(x => x.i >= 0);
                Debug.Log($"[ScreenTour] first hint: 1-{hinted.w} step {hinted.i}");
                if (hinted.w > 0)
                {
                    DevTest.PlayDefense(1, hinted.w, true, new DefenseTestOptions { tutorial = true, tutorialInput = true });
                    yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                    yield return Seconds(1);
                    DevTest.JumpTutorial(1, hinted.w, hinted.i);
                    yield return Seconds(3);
                    if (!DevTest.Battle.CodeEditor.IsOpen && DevTest.Sim.Robots.Count > 0) { DevTest.Battle.CodeEditor.Open(DevTest.Sim.Robots[0].Id); yield return Seconds(1.5); }
                    EditorHintButton().onClick.Invoke();
                    yield return Seconds(.6);
                    Debug.Log($"[ScreenTour] hint 1-{hinted.w} step {hinted.i}: editor open {DevTest.Battle.CodeEditor.IsOpen}, hint open {DevTest.Battle.CodeEditor.HintOpen}");
                    yield return Pair($"editor_hint_1-{hinted.w}");
                    // The same hint open while the tab changes: its 자연어 picture, then its coloured Python text.
                    foreach (var (mode, tab) in new[] { (CodingMode.Natural, "natural"), (CodingMode.Python, "python") })
                    {
                        DevTest.Battle.CodeEditor.Panel.SetMode(mode);
                        yield return Seconds(.6);
                        yield return Pair($"editor_hint_{tab}_1-{hinted.w}");
                    }
                    DevTest.Battle.CodeEditor.Panel.SetMode(CodingMode.Block);
                }
            }
            finally { restore?.Invoke(); }
        }
    }
}
