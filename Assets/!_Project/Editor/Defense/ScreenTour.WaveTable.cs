using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Developer jumps built from the wave table (WaveSetupTable): 1-1's line in mid-battle (the jump that failed on 1-1's lit
    // cell), and 캐싱 불러오기 at 2-4, 3-5 and 4-5 (the team board). Report/2026-12-03_캐시 표 - *.png, 1920x1080. Batchmode
    // without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunWaveTable -logFile wavetable.log
    public static partial class ScreenTour
    {
        public static void RunWaveTable() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/wavetable", WaveTable()); }

        static IEnumerator WaveTable()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DevTest.PlayDefense(1, 1, true, new DefenseTestOptions { tutorial = true, tutorialInput = true });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            var steps = DevTest.Sequence(1, 1).steps;
            var line = steps.First(s => s.trigger == TutorialSignals.EnemyInRange);
            DevTest.JumpTutorial(1, 1, System.Array.IndexOf(steps, line));
            yield return Seconds(2);
            DevTest.Battle.Tutorial.EditorFinishTyping();
            yield return Seconds(.5);
            Debug.Log($"[WaveTable] 1-1.{line.stepId}: {DevTest.LastJump}, {DevTest.Sim.Phase}, enemies {DevTest.Sim.Enemies.Count(e => e.Active)}, line {DevTest.Battle.Tutorial.EditorStep?.stepId}");
            yield return Report($"캐시 표 - 1-1 전투 중 대사({line.stepId})로 이동");

            foreach (var (stage, wave, title) in new[] { (2, 4, "2-4 캐싱 불러오기"), (3, 5, "3-5 캐싱 불러오기"), (4, 5, "4-5 캐싱 불러오기 (팀 보드)") })
            {
                DevTest.PlayDefense(stage, wave, false);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                string note = DevTest.Battle.DeveloperLoadCache();
                yield return Seconds(2);
                Debug.Log($"[WaveTable] {stage}-{wave}: {note}, robots {string.Join(" / ", DevTest.Sim.Robots.Select(r => r.Spec.role + " L" + r.Level))}, board '{DevTest.Sim.Board.Source.Trim()}'");
                yield return Report("캐시 표 - " + title);
            }
            ShaderUtil.allowAsyncCompilation = async;
        }
    }
}
