using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // The code workspace's def row (2026-12-01 requests): the def block in the 블록 and 자연어 tabs and the Python tab, the name
    // chip in the block's colour, 블록 도감 beside 닫기; then 1-2's warrior whose 실행 calls its function again. Batchmode
    // without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunFunctionCall -logFile call.log
    // TestResults/Editor/function-call/NN_*.png.
    public static partial class ScreenTour
    {
        public static void RunFunctionCall() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/function-call", FunctionCall()); }

        static IEnumerator FunctionCall()
        {
            DevTest.PlayDefense(1, 2, true, new DefenseTestOptions { tutorial = false, tutorialInput = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            int warrior = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            var spec = battle.RobotDefinition(warrior).stats;
            // Beside the road, where the enemies pass in reach of the sword.
            var spots = new List<Point>();
            for (float x = sim.Setup.Min.X + .5f; x < sim.Setup.Max.X; x += .5f)
                for (float y = sim.Setup.Min.Y + .5f; y < sim.Setup.Max.Y; y += .5f)
                    if (sim.PlacementError(spec, new Point(x, y)) == null) spots.Add(new Point(x, y));
            var spot = spots.OrderBy(p => sim.Setup.Routes.Min(r => r.Distance(p))).First();
            if (sim.Robots.Count == 0) battle.PlaceRobot(warrior, new Vector3(spot.X, 0, spot.Y));
            var bot = sim.Robots.Last();
            var editor = battle.CodeEditor; var panel = editor.Panel;
            battle.SelectRobot(bot.Id); editor.Open(bot.Id);
            panel.SetMode(CodingMode.Block);
            panel.LoadProgram("robot_" + bot.Id, PythonTreeParser.Parse("slash()").ToArray());
            yield return Seconds(1.2);
            var word = panel.DefBlock.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t => t.name == "Def");
            var name = panel.DefBlock.GetComponentsInChildren<TMPro.TMP_InputField>(true).First();
            var nameRect = (RectTransform)name.transform;
            var nameAt = RectTransformUtility.WorldToScreenPoint(null, nameRect.TransformPoint(nameRect.rect.center));
            var nameHits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = nameAt }, nameHits);
            Debug.Log($"[ScreenTour] call: 블록 tab word \"{word.text}\", name field at {nameAt} hits: {string.Join(", ", nameHits.Select(h => h.gameObject.name))}");
            yield return Shot("def_block_tab");
            panel.SetMode(CodingMode.Natural);
            yield return Seconds(1);
            Debug.Log($"[ScreenTour] call: 자연어 tab word \"{word.text}\"");
            yield return Shot("def_natural_tab");
            panel.SetMode(CodingMode.Python);
            yield return Seconds(1);
            yield return Shot("def_python_tab");
            panel.SetMode(CodingMode.Block);
            yield return Seconds(.5);
            Debug.Log($"[ScreenTour] call: back on 블록, word \"{word.text}\"");
            Debug.Log($"[ScreenTour] call: applied {panel.IsApplied}, program {bot.Program?.Name} \"{bot.Program?.Source}\"");
            editor.Close();
            yield return Seconds(.5);

            battle.StartBattle();
            Debug.Log($"[ScreenTour] call: started, running {bot.Program.Running}");
            yield return Until(() => !bot.Program.Running, 20);
            Debug.Log($"[ScreenTour] call: first call ended, runs {bot.Program.CompletedRuns}, actions {bot.ActionsThisWave}");
            yield return Seconds(4); // past the wave's banner
            yield return Until(() => sim.Enemies.Any(e => e.Active && Point.Distance(e.Position, bot.Position) <= bot.Range), 60);
            yield return Seconds(.3);
            var deck = Object.FindFirstObjectByType<DeckView>();
            var play = deck.Plays.FirstOrDefault(b => b && b.gameObject.activeInHierarchy);
            Debug.Log($"[ScreenTour] call: play button {(play ? play.name + " interactable " + play.interactable : "none")}, phase {sim.Phase}");
            yield return Shot("function_ended");
            if (!play) yield break;
            // The press as the pointer makes it: what the UI raycast finds on the button, and a click there.
            void Press()
            {
                var at = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)play.transform).TransformPoint(((RectTransform)play.transform).rect.center));
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left };
                EventSystem.current.RaycastAll(data, hits);
                var target = hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
                data.pointerCurrentRaycast = data.pointerPressRaycast = hits.FirstOrDefault();
                data.pointerPress = data.rawPointerPress = target; data.eligibleForClick = true;
                if (target) { ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler); }
                Debug.Log($"[ScreenTour] call: hits at {at}: {string.Join(", ", hits.Select(h => h.gameObject.name))}; clicked {(target ? target.name : "nothing")}, running {bot.Program.Running}");
            }
            int actions = bot.ActionsThisWave, runs = bot.Program.CompletedRuns;
            Press();
            yield return Until(() => !bot.Program.Running, 10);
            // Again at once: the sword is still cooling down, so the call waits on slash() (the ··· pill, the code over the robot).
            Press();
            yield return Seconds(.4);
            yield return Shot("play_pressed");
            yield return Until(() => !bot.Program.Running, 10);
            Debug.Log($"[ScreenTour] call: after two 실행 runs {runs} → {bot.Program.CompletedRuns}, actions {actions} → {bot.ActionsThisWave}");
        }
    }
}
