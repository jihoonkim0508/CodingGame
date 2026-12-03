using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // A robot knocked down by a reflected hit (2026-12-03): 3-4, the first reflectors, every robot shooting the nearest enemy.
    // Stills of the first robot knocked down, paused: just down (tilted, head drooped, grey, the wrench over it and 4.x s), mid
    // repair, and standing back up. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunKnockdown -logFile k.log
    // TestResults/Editor/knockdown/NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunKnockdown() => Start("TestResults/Editor/knockdown", Knockdown());

        static IEnumerator Knockdown()
        {
            ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = true;
            yield return Ready(3, 4);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            DeselectAll(battle);
            battle.StartBattle();
            yield return Until(() => sim.Robots.Any(r => r.Down(sim.Time)) || sim.Phase != BattlePhase.Running, 90);
            var bot = sim.Robots.FirstOrDefault(r => r.Down(sim.Time));
            if (bot == null) throw new System.Exception("no robot was knocked down");
            double fell = bot.DownUntil - DefenseSimulation.KnockdownSeconds;
            HoldBattle(sim, true);
            var view = battle.RobotView(bot.Id);
            yield return Frame(view.transform.position + Vector3.up, .35f);
            // Just down: the pose finished (0.3 s), the timer near 4.5 s.
            yield return RunUntil(sim, () => sim.Time >= fell + .5);
            yield return Seconds(.4); Debug.Log($"[Knockdown] #{bot.Id} {bot.Spec.role} down, {bot.DownUntil - sim.Time:0.0}s left");
            yield return Shot("down");
            yield return RunUntil(sim, () => sim.Time >= bot.DownUntil - 2.4);
            yield return Seconds(.4); Debug.Log($"[Knockdown] #{bot.Id} mid repair, {bot.DownUntil - sim.Time:0.0}s left");
            yield return Shot("repair");
            // Halfway up (the stand takes 0.4 s); a robot knocked down again meanwhile is still down, so wait for one that is up.
            yield return RunUntil(sim, () => !bot.Down(sim.Time) && sim.Time >= bot.DownUntil + .2);
            yield return Seconds(.4); Debug.Log($"[Knockdown] #{bot.Id} standing up, down {bot.Down(sim.Time)}");
            yield return Shot("standing");
        }
        static void HoldBattle(DefenseSimulation sim, bool paused) { if ((sim.Phase == BattlePhase.Paused) != paused) sim.TogglePause(); }
        // The battle runs until `done`, then pauses (the views hold their pose).
        static IEnumerator RunUntil(DefenseSimulation sim, System.Func<bool> done)
        {
            HoldBattle(sim, false);
            yield return Until(() => done() || sim.Phase != BattlePhase.Running, 30);
            HoldBattle(sim, true);
        }
    }
}
