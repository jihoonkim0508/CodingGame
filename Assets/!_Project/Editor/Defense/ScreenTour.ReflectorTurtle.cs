using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The Reflector's 육각 거북봇 (ReflectorTurtleModel, 2026-12-03) in 3-3: the next-wave card before the battle, then a lone
    // reflector past the robots (holding their fire), paused at each step of its reflect cycle: walking near a robot, curling,
    // curled under the spiked shield, uncurling and walking again. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunReflectorTurtle -logFile t.log
    // TestResults/Editor/reflector_turtle/NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunReflectorTurtle() => Start("TestResults/Editor/reflector_turtle", ReflectorTurtle());

        static IEnumerator ReflectorTurtle()
        {
            ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = true;
            yield return Ready(3, 3);
            PlayRecorder.Start(System.IO.Path.Combine(folder, "turtle.mp4"), 1920, fps, 18); // batchmode has no Game view: stills from its frames
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            DeselectAll(battle);
            var like = sim.Setup.CampaignWaves.SelectMany(s => s).SelectMany(w => w).First(g => g.Enemy.type == EnemyType.Reflector && !g.Boss);
            sim.SetWaveGroups(sim.Setup.Stage, sim.WaveIndex, new[] { new SpawnGroup { Enemy = like.Enemy.Copy(), DefinitionIndex = like.DefinitionIndex, RouteIndex = 0, Count = 1, Interval = 1.6f } });
            yield return Seconds(.8);
            yield return Still("card"); // the next-wave card with its new icon
            battle.StartBattle(); DevTest.Speed(1);
            void Hold() { foreach (var bot in sim.Robots) bot.NextAction = sim.Time + 999; }
            Hold();
            float Near(EnemyState e) => sim.Robots.Min(r => System.Numerics.Vector2.Distance(r.Position, e.Position));
            EnemyState one = null;
            yield return Until(() => { Hold(); return (one = sim.Enemies.FirstOrDefault(e => e.Active && e.Spec.type == EnemyType.Reflector && !e.Reflecting && e.Position.X > -4 && Near(e) < 4f && e.PhaseEnds - sim.Time > .8f)) != null; }, 120);
            if (one == null) throw new System.Exception("no reflector walked near a robot");
            HoldBattle(sim, true);
            var view = battle.EnemyView(one.Id).transform;
            double on = one.PhaseEnds; // its next reflect phase starts here
            Debug.Log($"[Turtle] #{one.Id} walking, {Near(one):0.0} from a robot, reflects at {on:0.0} (now {sim.Time:0.0})");
            PlayerCamera.FocusBoss(view.position + Vector3.up * .5f); yield return Seconds(1);
            yield return Still("walk");
            yield return RunUntil(sim, () => { Hold(); return sim.Time >= on + .12; });
            PlayerCamera.FocusBoss(view.position + Vector3.up * .5f); yield return Seconds(1); Debug.Log($"[Turtle] curling, reflecting {one.Reflecting}, {Pose(view)}, t {sim.Time:0.00}");
            yield return Still("curl");
            yield return RunUntil(sim, () => { Hold(); return sim.Time >= on + 1; });
            yield return Seconds(.4); Debug.Log($"[Turtle] curled, reflecting {one.Reflecting}, {one.PhaseEnds - sim.Time:0.0}s left, {Pose(view)}");
            yield return Still("curled");
            double off = one.PhaseEnds;
            yield return RunUntil(sim, () => { Hold(); return sim.Time >= off + .1; });
            PlayerCamera.FocusBoss(view.position + Vector3.up * .5f); yield return Seconds(1); Debug.Log($"[Turtle] uncurling, reflecting {one.Reflecting}, {Pose(view)}, t {sim.Time:0.00}");
            yield return Still("uncurl");
            yield return RunUntil(sim, () => { Hold(); return sim.Time >= off + .9; });
            PlayerCamera.FocusBoss(view.position + Vector3.up * .5f); yield return Seconds(1); Debug.Log($"[Turtle] walking again, reflecting {one.Reflecting}, {Pose(view)}, t {sim.Time:0.00}");
            yield return Still("walk_again");
        }
        // The turtle's animator state, its time and the shield's scale, for the log.
        static string Pose(Transform view)
        {
            var animator = view.GetComponentInChildren<Animator>();
            var state = animator.GetCurrentAnimatorStateInfo(0);
            string name = new[] { "Walk", "Idle", "Curl", "Curled", "Uncurl" }.FirstOrDefault(n => state.IsName(n)) ?? "?";
            var shield = animator.GetComponentsInChildren<Transform>().First(t => t.name == "Shield");
            return $"{name} {state.normalizedTime:0.00}{(animator.IsInTransition(0) ? " (fading)" : "")}, speed {animator.speed:0.0}, shield {shield.localScale.x:0.00}";
        }
        // A still from the recorder's next frame (Shot needs the Game view, which batchmode has not).
        static IEnumerator Still(string name)
        {
            string path = System.IO.Path.Combine(folder, $"{++shot:00}_{name}.png");
            if (!PlayRecorder.Snapshot(path)) throw new System.Exception("not recording");
            yield return Until(() => System.IO.File.Exists(path), 10);
            if (!System.IO.File.Exists(path)) { Debug.LogWarning("[ScreenTour] no frame captured for " + path); failed = true; }
        }
    }
}
