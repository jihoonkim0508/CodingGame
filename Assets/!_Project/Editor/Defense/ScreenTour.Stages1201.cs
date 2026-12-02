using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The 2026-12-01 stage rework as a first-time player meets it: the first screen of each new or changed lesson (3-6 without
    // the utility robot, stage 4's 4-1 ... 4-10) and the step where its new piece is built, jumped to through the play cache
    // (DevTest.JumpTutorial; a jump does not reopen the team board's editor, so 4-5 is shot at B01, its 편집), and a reward
    // screen with nothing handed out (2-1, its robots looping their own action). TestResults/Editor/stages1201/NN_*.png,
    // 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunStages1201 -logFile stages.log
    public static partial class ScreenTour
    {
        public static void RunStages1201() => Start("TestResults/Editor/stages1201", Stages1201());

        // 2026-12-02: the lessons whose lines or steps changed since 0bd0ab2c (근접/원거리 로봇 names, 2-4 and 2-6 swapped,
        // 2-5's copy line, 3-3 to 4-9's short programs): the first screen and the step of the new piece.
        static readonly (int stage, int wave, string step)[] StageShots = {
            (1, 1, "B01"), (1, 1, "E09"), (1, 2, "A00b"), (2, 1, "A03"), (2, 3, "A01"), (2, 4, "A02"), (2, 5, "A02"),
            (2, 5, "C04"), (2, 5, "E01"), (2, 6, "A02"), (3, 3, "A02"), (3, 3, "C05"), (3, 4, "A02"), (3, 5, "A02"),
            (3, 5, "C01"), (4, 1, "A02"), (4, 1, "C02a"), (4, 3, "A02"), (4, 3, "C06a"), (4, 5, "A02"), (4, 5, "B01"),
            (4, 5, "C05"), (4, 5, "D07"), (4, 7, "A02"), (4, 7, "C05"), (4, 9, "A02"), (4, 9, "C05") };

        static IEnumerator Stages1201()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            foreach (var (stage, wave, step) in StageShots)
            {
                var steps = DevTest.Sequence(stage, wave).steps;
                int index = System.Array.FindIndex(steps, s => s.stepId == step);
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = true, tutorialInput = true });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                DevTest.JumpTutorial(stage, wave, index);
                yield return Seconds(5);
                DevTest.Battle.Tutorial.EditorFinishTyping();
                yield return Seconds(.5);
                Debug.Log($"[Stages1201] {stage}-{wave} {step}: {DevTest.LastJump}, editor {(DevTest.Battle.CodeEditor.IsOpen ? "open" : "shut")}, robots {DevTest.Sim.Robots.Count}");
                yield return Shot($"{stage}-{wave}_{step}");
            }
            // The F1 jump with no recording of the line (DevTest.RestoreTutorialWork): 4-5 D07 with the board, the tank and B.
            DevTest.CacheFolder = "TestResults/Editor/NoPlayCache";
            DevTest.PlayDefense(4, 5, true, new DefenseTestOptions { tutorial = true, tutorialInput = true });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.JumpTutorial(4, 5, System.Array.FindIndex(DevTest.Sequence(4, 5).steps, s => s.stepId == "D07"));
            yield return Seconds(5);
            DevTest.Battle.Tutorial.EditorFinishTyping();
            yield return Seconds(.5);
            Debug.Log($"[Stages1201] 4-5 D07 no cache: {DevTest.LastJump}, board '{DevTest.Sim.Board.Source.Trim().Replace("\n", "; ")}', robots " +
                string.Join(",", TutorialWatcher.OrderedRobots(DevTest.Sim).Select(r => r.Spec.role)) + $", status '{DevTest.Battle.StatusMessage}'");
            yield return Shot("4-5_D07_nocache");
            DevTest.CacheFolder = null;
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy(); BeginnerLessonChecks.Loops(DevTest.Sim);
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(4);
            Debug.Log($"[Stages1201] 2-1 ended: {DevTest.Sim.Phase}, rewards {DevTest.Sim.PendingDrops.Count}+{DevTest.Sim.PendingRobots.Count}");
            yield return Shot("2-1_reward");
            ShaderUtil.allowAsyncCompilation = async;
        }
    }
}
