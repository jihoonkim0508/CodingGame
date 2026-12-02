using System.Collections;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The reward window with a rewarded robot shown as its deck card: 1-1 (근접 로봇), 1-5 (two robot kinds and blocks).
    // TestResults/Editor/rewardrobots/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunRewardRobots -logFile reward.log
    public static partial class ScreenTour
    {
        public static void RunRewardRobots() => Start("TestResults/Editor/rewardrobots", RewardRobots());

        static IEnumerator RewardRobots()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            foreach (var (stage, wave) in new[] { (1, 1), (1, 5) })
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false }); // the core holds: the wave always ends in its reward
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                DevTest.AutoDeploy();
                DevTest.Battle.StartBattle(); DevTest.RunWave();
                yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
                yield return Seconds(4);
                Debug.Log($"[RewardRobots] {stage}-{wave} ended: {DevTest.Sim.Phase}, rewards {DevTest.Sim.PendingDrops.Count}+{DevTest.Sim.PendingRobots.Count}");
                yield return Shot($"{stage}-{wave}_reward");
            }
            ShaderUtil.allowAsyncCompilation = async;
        }
    }
}
