using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 적 아트 적용 (2026-12-03, EnemyArtModels): the teammate's robots in a real 4-1 battle with its HUD, one wave cut to them in
    // turn (기본형, 방패 탱커, 속도형, 큐 열차, then a boss): each one walking, filmed at 20 fps on the game's own step with the
    // camera riding along (NN_name/NNN.png, a GIF's frames), a still before each. The robots hold their fire until a film starts
    // (they then shoot as they would); the queue's robots keep holding and its front car is hit as a robot's shot would land
    // (the simulation's own Hit) before it turns a corner, so it dequeues on camera. TestResults/Editor/enemyart, 1920x1080.
    // Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunEnemyArt -logFile art.log
    public static partial class ScreenTour
    {
        public static void RunEnemyArt() => Start("TestResults/Editor/enemyart", EnemyArt(false));
        // The boss alone in its own wave (a boss after leaked minions loses the stage): the ordinary model with DefenseBossAura.
        public static void RunEnemyArtBoss() => Start("TestResults/Editor/enemyart_boss", EnemyArt(true));

        static IEnumerator EnemyArt(bool bossOnly)
        {
            ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            DevTest.PlayDefense(4, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation; var selection = PlayerCamera; var view = View;
            var all = sim.Setup.CampaignWaves.SelectMany(s => s).SelectMany(w => w).ToArray();
            Debug.Log("[ScreenTour] 4-1 wave: " + string.Join(", ", sim.Setup.Waves[sim.WaveIndex].Select(g => $"{g.Enemy.type} x{g.Count}{(g.Boss ? " boss" : "")}")));
            var kinds = new[] { (EnemyType.Normal, "basic", 3, 0f), (EnemyType.Tank, "tank", 2, 16f), (EnemyType.Fast, "fast", 3, 32f), (EnemyType.Queue, "queue", 4, 48f) };
            var groups = kinds.Select(k =>
            {
                var like = all.First(g => g.Enemy.type == k.Item1 && !g.Boss);
                return new SpawnGroup { Enemy = like.Enemy.Copy(), DefinitionIndex = like.DefinitionIndex, RouteIndex = 0, Count = k.Item3, Delay = k.Item4,
                                        Interval = k.Item1 == EnemyType.Queue ? like.Interval : 1.6f };
            }).ToList();
            var boss = bossOnly ? all.First(g => g.Boss) : null;
            if (bossOnly) { kinds = new (EnemyType, string, int, float)[0]; groups = new() { new SpawnGroup { Enemy = boss.Enemy.Copy(), DefinitionIndex = boss.DefinitionIndex, RouteIndex = 0, Count = 1, Interval = 1, Boss = true } }; }
            sim.SetWaveGroups(sim.Setup.Stage, sim.WaveIndex, groups.ToArray());
            battle.StartBattle(); DevTest.Speed(1);
            void Hold() { foreach (var bot in sim.Robots) bot.NextAction = sim.Time + 999; }
            void Release() { foreach (var bot in sim.Robots) bot.NextAction = sim.Time; }
            Hold();
            var road = sim.Setup.Routes[0].Points;
            foreach (var (type, name, count, _) in kinds)
            {
                EnemyState one = null;
                yield return Until(() => (one = sim.Enemies.FirstOrDefault(e => e.Active && e.Spec.type == type && sim.Time > e.SpawnedAt + 2.5)) != null, 90);
                if (one == null) { Debug.LogWarning("[ScreenTour] no " + name); continue; }
                Hold();
                var follow = battle.EnemyView(one.Id).transform;
                if (type == EnemyType.Queue)
                {
                    // The whole train on the road, its front about four seconds before a corner.
                    var chain = one.Chain;
                    yield return Until(() => chain.Segments.Count == count && chain.Segments.All(s => sim.Time > s.SpawnedAt + .5) &&
                        chain.Front.NextPoint < road.Length - 1 && System.Numerics.Vector2.Distance(chain.Front.Position, road[chain.Front.NextPoint]) < chain.Front.Spec.speed * 4f, 60);
                    follow = battle.EnemyView(chain.Segments[1].Id).transform;
                    var front = chain.Front; double hitAt = sim.Time + 1.8; // on camera while it crosses the screen, before the corner (its face slides back to the next car)
                    Debug.Log($"[ScreenTour] queue: {chain.Segments.Count} cars, front {front.Id} at corner {front.NextPoint}");
                    EditorApplication.CallbackFunction dequeue = null;
                    dequeue = () =>
                    {
                        if (!EditorApplication.isPlaying) { EditorApplication.update -= dequeue; return; }
                        if (sim.Time < hitAt) return;
                        EditorApplication.update -= dequeue;
                        typeof(DefenseSimulation).GetMethod("Hit", BindingFlags.NonPublic | BindingFlags.Instance)
                            .Invoke(sim, new object[] { front, 9999f, sim.Robots[0].Id, false, null, null });
                        Debug.Log($"[ScreenTour] dequeue at {sim.Time:0.0}: front alive {front.Active}, {chain.Segments.Count} cars left");
                    };
                    EditorApplication.update += dequeue;
                }
                var centre = follow.position + Vector3.up * .8f;
                selection.FocusBoss(centre);
                yield return Seconds(.9);
                yield return Shot(name);
                if (type != EnemyType.Queue) Release();
                yield return Film(name, 140, follow, view);
                Hold(); selection.Restore();
                var shown = battle.EnemyView(one.Id);
                Debug.Log($"[ScreenTour] {name}: speed {one.Spec.speed:0.00}, view {(shown ? shown.name : "gone")}");
            }
            if (boss != null)
            {
                EnemyState big = null;
                yield return Until(() => (big = sim.Enemies.FirstOrDefault(e => e.Active && e.Boss && sim.Time > e.SpawnedAt + 4)) != null, 90);
                if (big != null)
                {
                    selection.FocusBoss(battle.EnemyView(big.Id).transform.position + Vector3.up * 1.2f);
                    yield return Seconds(1);
                    Debug.Log($"[ScreenTour] boss: {big.Spec.type}");
                    yield return Shot("boss");
                }
            }
            Debug.Log($"[ScreenTour] enemy art done: {sim.Phase}, {sim.Time:0.0} s");
        }
    }
}
