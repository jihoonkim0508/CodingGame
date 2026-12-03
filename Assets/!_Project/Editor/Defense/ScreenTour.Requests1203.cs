using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-03 UI requests: 디버's tutorial line beside what it points at (1-1's editor lines, 2-1 A03, the hint's gate), the
    // result window (reward, stage clear, defeat with its retry), the editor's top buttons and the Esc menu's buttons. Every
    // 1-1 and 2-1 line logs how far it still covers what it points at ("[Req1203] cover"). TestResults/Editor/requests1203/NN_*.png.
    // Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunRequests1203 -logFile req.log
    public static partial class ScreenTour
    {
        public static void RunRequests1203() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/requests1203", Requests1203()); }

        static IEnumerator Requests1203()
        {
            // 1. Every 1-1 and 2-1 line: where the dialogue sits and how much of its target it covers; shots of the asked ones.
            foreach (var (stage, wave, shots) in new[] { (1, 1, new[] { "C02", "C05", "C08" }), (2, 1, new[] { "A03", "A05" }) })
            {
                DevTest.PlayDefense(stage, wave, true);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1.5);
                var steps = DevTest.TutorialSections(stage, wave);
                for (int i = 0; i < steps.Length; i++)
                {
                    string id = steps[i].Split(' ')[0];
                    // A jump that cannot rebuild the lesson's robots on top of the last one's starts the wave over.
                    bool jumped = Jump1203(stage, wave, i);
                    if (!jumped)
                    {
                        var before = DevTest.Battle ? DevTest.Battle.Simulation : null;
                        DevTest.PlayDefense(stage, wave, true);
                        yield return Until(() => DevTest.Ready && !GameFlow.Loading && DevTest.Battle.Simulation != before, 120);
                        yield return Seconds(1.5);
                        if (!Jump1203(stage, wave, i)) { Debug.Log($"[Req1203] cover {stage}-{wave}.{id}: jump failed"); continue; }
                    }
                    yield return Seconds(stage == 1 ? .3 : 1.5);
                    if (stage == 1) LessonEditor(id);
                    yield return Seconds(1.2);
                    var director = DevTest.Battle.Tutorial; var talk = director ? director.DialogueView : null;
                    if (talk) talk.FinishTyping();
                    yield return Seconds(.5);
                    if (!talk || !talk.IsVisible) { Debug.Log($"[Req1203] cover {stage}-{wave}.{id}: no line"); continue; }
                    var step = DevTest.Sequence(stage, wave).steps[i];
                    float covered = (float)typeof(TutorialDirector).GetMethod("Covered", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(director, new object[] { step });
                    Debug.Log($"[Req1203] cover {stage}-{wave}.{id}: {covered:0} editor {DevTest.Battle.CodeEditor.IsOpen} top {talk.AtTop} centred {talk.IsCentered} panel {R(talk.Panel)}");
                    if (shots.Contains(id)) yield return Shot($"{stage}-{wave}_{id}");
                }
            }

            // 2. The hint's gate and the editor's top buttons: 2-1's shooter, no lesson.
            yield return Ready(2, 1);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            battle.PlaceLessonRobot(RobotRole.Ranged, false, 1);
            battle.CodeEditor.Open(sim.Robots.First(r => r.Spec.role == RobotRole.Ranged).Id);
            yield return Seconds(1.2);
            yield return Shot("editor_buttons");
            EditorHintButton().onClick.Invoke();
            yield return Seconds(.6);
            yield return Shot("hint_gate");
            battle.CodeEditor.Close();

            // 3. Esc menu.
            yield return PressEsc();
            yield return Seconds(.6);
            yield return Shot("esc_menu");
            yield return PressEsc();

            // 4. Results: 1-1's reward (a robot card), 1-5's reward and stage clear, 3-7 lost with its retry.
            foreach (var (stage, wave, name) in new[] { (1, 1, "reward_1-1"), (1, 5, "reward_1-5") })
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                DevTest.AutoDeploy();
                DevTest.Battle.StartBattle(); DevTest.RunWave();
                yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
                yield return Seconds(4);
                LogResult(name);
                yield return Shot(name);
            }
            DevTest.Battle.ContinueCampaign();
            yield return Seconds(4.5);
            LogResult("victory_1-5");
            yield return Shot("victory_1-5");

            DevTest.PlayDefense(3, 7, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            foreach (var extra in DevTest.Sim.Robots.Skip(1).ToArray()) DevTest.Sim.RemoveRobot(extra.Id);
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(4);
            LogResult("defeat_3-7");
            yield return Shot("defeat_3-7");
        }

        // The second round (A–E): the code preview as it opens and after dragging and zooming out as far as it goes, the editor's
        // footer, the top bar without its i, the block guide, the stage map's cards. TestResults/Editor/requests1203ae/*.png.
        public static void RunRequests1203AE() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/requests1203ae", Requests1203AE()); }
        static IEnumerator Requests1203AE()
        {
            yield return Ready(2, 1);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            battle.PlaceLessonRobot(RobotRole.Ranged, false, 1);
            yield return Seconds(.8);
            yield return Shot("hud");
            battle.CodeEditor.Open(sim.Robots.First(r => r.Spec.role == RobotRole.Ranged).Id);
            yield return Seconds(1.5);
            yield return Shot("preview_open");
            var control = Object.FindFirstObjectByType<DefensePreviewCameraControl>();
            var cam = Private<Camera>(control, "previewCamera"); var viewport = Private<RectTransform>(control, "viewport");
            var centre = RectTransformUtility.WorldToScreenPoint(null, viewport.TransformPoint(viewport.rect.center));
            foreach (var step in new[] { new Vector2(-300, 0), new Vector2(0, 300) })
                for (int i = 0; i < 40; i++)
                    control.OnDrag(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, position = centre + step, delta = step });
            for (int i = 0; i < 30; i++) control.OnScroll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { scrollDelta = new Vector2(0, -2) });
            Debug.Log($"[Req1203] preview dragged: cam {cam.transform.position} size {cam.orthographicSize}");
            yield return Seconds(.5);
            yield return Shot("preview_dragged");
            battle.CodeEditor.Close();
            yield return Seconds(.5);
            Object.FindFirstObjectByType<DefenseBlockHelp>().Open();
            yield return Seconds(.8);
            yield return Shot("block_guide");
            Object.FindFirstObjectByType<DefenseBlockHelp>().Close();

            DevTest.PlayStageMap();
            yield return Until(() => !GameFlow.Loading && Object.FindFirstObjectByType<StageMap.StageMapController>(), 120);
            yield return Seconds(3);
            yield return Shot("stage_map");
        }

        // Fix 2: the result's inner window as tall as its list (3-7's tip alone, 1-1, 1-5) and the block guide's example right
        // under the description (the owned block with the shortest and the longest one). TestResults/Editor/requests1203fix/*.png.
        public static void RunRequests1203Fix() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/requests1203fix", Requests1203Fix()); }
        static IEnumerator Requests1203Fix()
        {
            yield return Ready(2, 1);
            var help = Object.FindFirstObjectByType<DefenseBlockHelp>();
            help.Open();
            var owned = Private<DefenseBlockHelp.Entry[]>(help, "entries").Where(e => e.button.gameObject.activeSelf).OrderBy(e => e.description.Length).ToArray();
            foreach (var (entry, name) in new[] { (owned.First(), "block_guide_short"), (owned.Last(), "block_guide_long") })
            {
                entry.button.onClick.Invoke();
                yield return Seconds(.6);
                Debug.Log($"[Req1203] {name}: {entry.title}");
                yield return Shot(name);
            }
            help.Close();

            foreach (var (stage, wave, name) in new[] { (1, 1, "reward_1-1"), (1, 5, "reward_1-5") })
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                DevTest.AutoDeploy();
                DevTest.Battle.StartBattle(); DevTest.RunWave();
                yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
                yield return Seconds(4);
                LogResult(name);
                yield return Shot(name);
            }
            DevTest.PlayDefense(3, 7, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            foreach (var extra in DevTest.Sim.Robots.Skip(1).ToArray()) DevTest.Sim.RemoveRobot(extra.Id);
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(4);
            LogResult("defeat_3-7");
            yield return Shot("defeat_3-7");
        }

        static bool Jump1203(int stage, int wave, int step)
        {
            try { if (stage == 1) DevTest.JumpTutorial(1, step); else DevTest.JumpTutorial(stage, wave, step); return true; }
            catch (System.Exception error) { Debug.Log($"[Req1203] jump {stage}-{wave} #{step}: {error.Message}"); return false; }
        }

        static void LogResult(string name)
        {
            var scroll = Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(s => s.name == "RewardScroll");
            Debug.Log($"[Req1203] {name}: phase {DevTest.Sim.Phase}, scroll {(scroll ? $"content {scroll.content.rect.height:0} viewport {scroll.viewport.rect.height:0} bar {(scroll.verticalScrollbar ? scroll.verticalScrollbar.gameObject.activeInHierarchy.ToString() : "none")}" : "none")}");
        }
    }
}
