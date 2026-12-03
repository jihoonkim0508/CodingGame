using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // The tank back on the road (2026-12-03): 2-6 with the tank standing on the road holding a line (the others hold their
    // fire), a close look at its feet, and 2-1's laptop on the desk. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunTankRoad -logFile tank.log
    // TestResults/Editor/tank-road/NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunTankRoad() => Start("TestResults/Editor/tank-road", TankRoad());

        static IEnumerator TankRoad()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });

            yield return Ready(2, 1);
            var map = DevTest.Battle.CoreModel.GetComponentInParent<ModularMapRoot>().transform;
            var laptop = map.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == WorkshopProps.Laptop);
            Debug.Log($"[TankRoad] laptop {(laptop ? $"local {map.InverseTransformPoint(laptop.position)}, yaw {laptop.localEulerAngles.y:0.###}" : "not on the map")}");
            yield return Shot("home");
            if (laptop) { yield return Frame(WorkshopProps.Box(laptop.GetComponentsInChildren<Renderer>()).center, .5f); yield return Shot("laptop"); }

            yield return Ready(2, 6);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            if (!sim.Robots.Any(r => r.Spec.role == RobotRole.Tank)) DevTest.PlaceTeachingRobot(battle, RobotRole.Tank); // no block() yet: AutoDeploy skips it
            var tank = sim.Robots.Single(r => r.Spec.role == RobotRole.Tank);
            MoveNear(sim, tank, Beside(road, .45f, 0));
            foreach (var bot in sim.Robots.Where(r => r != tank))
                MoveNear(sim, bot, tank.Position + (bot.Spec.role == RobotRole.Melee ? new Point(-2.2f, -2.6f) : new Point(-3.5f, 2.6f)));
            Debug.Log($"[TankRoad] tank at {tank.Position}, road {sim.Setup.Routes.Min(r => r.Distance(tank.Position)):0.00} off the middle (half-width {road.HalfWidth:0.00})");
            yield return Seconds(.5);
            var others = sim.Robots.Where(r => r != tank).ToArray();
            battle.StartBattle(); foreach (var bot in others) bot.NextAction = sim.Time + 999; DevTest.Speed(2);
            yield return Until(() => Held(sim, tank) >= 3 || sim.Phase != BattlePhase.Running, 60);
            DevTest.Speed(1);
            yield return Seconds(.6);
            GameClock.Pause(true);
            var views = Private<Dictionary<int, DefenseActorView>>(battle, "robotViews");
            var tankView = views[tank.Id];
            Debug.Log($"[TankRoad] holds {Held(sim, tank)}, guard {tank.Guard:0.0}; under the tank: " +
                string.Join(", ", tankView.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && r.bounds.center.y < .5f)
                    .Select(r => $"{r.name} ({r.sharedMaterial?.name})")));
            var body = Private<Renderer>(tankView, "body").bounds;
            var spine = tankView.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "spine");
            var bubble = tankView.transform.Find("Guard shield");
            Debug.Log($"[TankRoad] rule spot {tank.Position}, view {tankView.transform.position}, spine {(spine ? spine.position.ToString() : "none")}, " +
                $"model box centre {body.center}, guard shield {(bubble ? bubble.position.ToString() : "none")}");
            yield return Frame(body.center, .75f);
            yield return Shot("tank_holding");
            yield return Frame(body.center, .4f);
            yield return Shot("tank_close");
            GameClock.Pause(false);
            foreach (var bot in others) bot.NextAction = sim.Time;

            ShaderUtil.allowAsyncCompilation = async;
            DefenseSelectionCamera.InputLocked = false;
        }
    }
}
