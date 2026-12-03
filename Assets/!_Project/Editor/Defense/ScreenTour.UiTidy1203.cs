using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 2026-12-03 UI tidy-up: the editor's icon buttons in boxes their size, the tutorial lines that point at X (1-1 D09b, 1-3
    // D01a, 2-1 C02a) with how much the line covers it ("[Tidy1203] cover"), the block guide's example box, the result card
    // with its tip on its own line and the record window beside it (1-1 reward, 1-5 clear, 3-7 defeat), and the editor's
    // footer under an emptied robot. TestResults/Editor/uitidy1203/NN_*.png. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunUiTidy1203 -logFile tidy.log
    public static partial class ScreenTour
    {
        public static void RunUiTidy1203() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/uitidy1203", UiTidy1203()); }

        static IEnumerator UiTidy1203()
        {
            // 1. Every step that points at X, with shots of three.
            foreach (var (stage, wave, ids) in new[] { (1, 1, new[] { "D09b" }), (1, 3, new[] { "D01a" }), (2, 1, new[] { "C02a" }) })
            {
                DevTest.PlayDefense(stage, wave, true);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1.5);
                var steps = DevTest.TutorialSections(stage, wave);
                foreach (var id in ids)
                {
                    int i = System.Array.FindIndex(steps, s => s.Split(' ')[0] == id);
                    if (i < 0) { Debug.Log($"[Tidy1203] cover {stage}-{wave}.{id}: no step"); continue; }
                    // The F1 jump (the wave restarted with the lesson's robots and code before the step).
                    string failed = null;
                    try { DevTest.JumpTutorial(stage, wave, i); }
                    catch (System.Exception error) { failed = error.Message; }
                    if (failed != null) { Debug.Log($"[Tidy1203] cover {stage}-{wave}.{id}: jump {failed}"); continue; }
                    yield return Seconds(3);
                    var battle = DevTest.Battle;
                    if (!battle.CodeEditor.IsOpen && battle.Simulation.Robots.Count > 0) battle.CodeEditor.Open(battle.Simulation.Robots.OrderBy(r => r.Id).First().Id);
                    yield return Seconds(1.2);
                    var director = battle.Tutorial; var talk = director ? director.DialogueView : null;
                    if (talk) talk.FinishTyping();
                    yield return Seconds(.6);
                    var step = DevTest.Sequence(stage, wave).steps[i];
                    float covered = (float)typeof(TutorialDirector).GetMethod("Covered", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(director, new object[] { step });
                    Debug.Log($"[Tidy1203] cover {stage}-{wave}.{id}: {covered:0} targets {string.Join(",", step.targetKeys)} pointer {step.pointerKey} editor {battle.CodeEditor.IsOpen} line {(talk && talk.IsVisible ? R(talk.Panel) : "none")} text {(step.texts != null && step.texts.Length > 0 ? step.texts[0].text : "")}");
                    yield return Shot($"close_{stage}-{wave}_{id}");
                }
            }

            // 2. The editor's top buttons, then its footer once the robot is emptied (비우기).
            yield return Ready(2, 1);
            var b = DevTest.Battle; var sim = b.Simulation;
            b.PlaceLessonRobot(RobotRole.Ranged, false, 1);
            b.CodeEditor.Open(sim.Robots.First(r => r.Spec.role == RobotRole.Ranged).Id);
            yield return Seconds(1.2);
            foreach (var name in new[] { "Info", "Hint", "Automatic", "CloseEditor" })
            {
                var button = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == name && r.parent && r.parent.name == "RobotCodeEditor");
                Debug.Log($"[Tidy1203] button {name}: {(button ? $"{button.rect.size} active {button.gameObject.activeInHierarchy} {R(button)}" : "missing")}");
            }
            yield return Shot("editor_buttons");
            b.CodeEditor.RestoreAutomatic();
            yield return Seconds(.8);
            Debug.Log($"[Tidy1203] emptied robot: blocks {b.CodeEditor.Panel.Program.Blocks.Count}, status \"{b.CodeEditor.Panel.StatusLine.GetComponent<TMPro.TMP_Text>().text}\"");
            yield return Shot("editor_empty_footer");
            b.CodeEditor.Close();

            // 3. The block guide's example on the shortest and the longest owned description.
            var help = Object.FindFirstObjectByType<DefenseBlockHelp>();
            help.Open();
            var owned = Private<DefenseBlockHelp.Entry[]>(help, "entries").Where(e => e.button.gameObject.activeSelf).OrderBy(e => e.description.Length).ToArray();
            foreach (var (entry, name) in new[] { (owned.First(), "block_guide_short"), (owned.Last(), "block_guide_long") })
            {
                entry.button.onClick.Invoke();
                yield return Seconds(.6);
                Debug.Log($"[Tidy1203] {name}: {entry.title}");
                yield return Shot(name);
            }
            help.Close();

            // 4. Results: 1-1's reward, 1-5's stage clear, 3-7 lost.
            DevTest.PlayDefense(1, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(4);
            yield return Shot("reward_1-1");

            DevTest.PlayDefense(1, 5, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(4);
            DevTest.Battle.ContinueCampaign();
            yield return Seconds(4.5);
            yield return Shot("victory_1-5");

            DevTest.PlayDefense(3, 7, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            foreach (var extra in DevTest.Sim.Robots.Skip(1).ToArray()) DevTest.Sim.RemoveRobot(extra.Id);
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(4);
            yield return Shot("defeat_3-7");
        }
    }
}
