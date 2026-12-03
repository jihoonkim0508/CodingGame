using System.Collections;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 보스 적용 (2026-12-03, EnemyArtModels.FitBoss): each stage's boss wave (1-5, 2-7, 3-7, 4-10) cut to its boss alone, the
    // robots holding their fire: a shot at its entrance close-up (landed and roared), one walking down its road at
    // the game camera, and for 1-5 a 60-frame walk film riding along (NN_name/NNN.png, a GIF's frames). Logs its size, walk
    // pace and how far its feet are off the ground. TestResults/Editor/bossart, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunBossArt -logFile boss.log
    public static partial class ScreenTour
    {
        public static void RunBossArt() => Start("TestResults/Editor/bossart", BossArt());

        static IEnumerator BossArt()
        {
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
            foreach (var (stage, wave) in new[] { (1, 5), (2, 7), (3, 7), (4, 10) })
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 300);
                yield return Seconds(1);
                Deploy();
                var battle = DevTest.Battle; var sim = battle.Simulation;
                var boss = sim.Setup.Waves[sim.WaveIndex].First(g => g.Boss);
                sim.SetWaveGroups(sim.Setup.Stage, sim.WaveIndex, new[] { new SpawnGroup { Enemy = boss.Enemy.Copy(), DefinitionIndex = boss.DefinitionIndex, RouteIndex = boss.RouteIndex, Count = 1, Interval = 1, Boss = true } });
                battle.StartBattle(); DevTest.Speed(1);
                void Hold() { foreach (var bot in sim.Robots) bot.NextAction = sim.Time + 999; }
                Hold();
                EnemyState big = null;
                yield return Until(() => (big = sim.Enemies.FirstOrDefault(e => e.Active && e.Boss)) != null && battle.EnemyView(big.Id), 60);
                if (big == null) { Debug.LogWarning($"[ScreenTour] {stage}-{wave}: no boss"); continue; }
                string name = $"{stage}-{wave}";
                var view = battle.EnemyView(big.Id);
                yield return Seconds(2.5); // landed and roared (DefenseBossAura.RoarAt 1.8 + .6), before the camera goes back (2.75)
                yield return Shot(name + "_entrance");
                yield return Until(() => !battle.BossEntering, 10);
                yield return Seconds(4.5);
                Hold();
                var feet = view.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.bounds.min.y).Min() - view.transform.position.y;
                var animator = view.GetComponentInChildren<Animator>();
                Debug.Log($"[ScreenTour] {name} boss: {battle.EnemyAt(big.DefinitionIndex).name} as {view.name}, speed {big.Speed(sim.Time):0.00}, scale {view.transform.lossyScale.x:0.00}, " +
                    $"height {view.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.bounds.max.y).Max() - view.transform.position.y:0.00}, feet {feet:0.000}, " +
                    $"Walking {animator.GetBool("Walking")} WalkSpeed {animator.GetFloat("WalkSpeed"):0.00}, walkSpeed {view.WalkSpeed:0.000}, reflecting {big.Reflecting}");
                yield return Shot(name + "_walking");
                if (stage == 1)
                {
                    PlayerCamera.FocusBoss(view.transform.position + Vector3.up * 1.6f);
                    yield return Seconds(1);
                    yield return Film(name + "_walk", 60, view.transform, View);
                    PlayerCamera.Restore();
                }
                if (big.Spec.type == EnemyType.Reflector)
                {
                    yield return Until(() => big.Reflecting, 20); yield return Seconds(.5);
                    yield return Shot(name + "_reflecting");
                }
            }
        }
    }
}
