using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The tank's model A in the game (2026-12-03): 2-6, the tank on a stretch of road the battle camera sees side-on, block() once
    // (its function ends: the run button and 함수 끝 stand by it), the others holding their fire. One clip (tank_a2.mp4): Idle before the wave, then Block turned to the enemies
    // it holds with the lens up, the guard draining, the lens breaking and the Fall, the Rise when the guard is full; the
    // upright guard bar on its right all along. Stills: the gauge by the run button, the lens close up. Batchmode without
    // -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunTankShieldA -logFile a.log
    // TestResults/Editor/tank-a2/NN_*.png and tank_a2.mp4, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunTankShieldA() => Start("TestResults/Editor/tank-a2", TankShieldA());

        static IEnumerator TankShieldA()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });
            yield return Ready(2, 6);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            if (!sim.Robots.Any(r => r.Spec.role == RobotRole.Tank)) DevTest.PlaceTeachingRobot(battle, RobotRole.Tank);
            var tank = sim.Robots.Single(r => r.Spec.role == RobotRole.Tank);
            // The middle of the longest stretch the camera sees side-on: the tank and the line it holds both in view.
            var look = View.transform.forward; look.y = 0; look.Normalize();
            var side = Enumerable.Range(20, 66).Select(k => k / 100f).Where(a =>
            {
                var d = Beside(road, a + .01f, 0) - Beside(road, a, 0);
                return Mathf.Abs(Vector3.Dot(new Vector3(d.X, 0, d.Y).normalized, look)) < .25f;
            }).ToArray();
            int runStart = 0, bestStart = 0, bestLength = 0;
            for (int i = 0; i < side.Length; i++)
            {
                if (i > 0 && side[i] - side[i - 1] > .015f) runStart = i;
                if (i - runStart + 1 > bestLength) { bestLength = i - runStart + 1; bestStart = runStart; }
            }
            MoveNear(sim, tank, Beside(road, side.Length > 0 ? side[bestStart + bestLength / 2] : .45f, 0));
            foreach (var bot in sim.Robots.Where(r => r != tank))
                MoveNear(sim, bot, tank.Position + (bot.Spec.role == RobotRole.Melee ? new System.Numerics.Vector2(-5.5f, -3.5f) : new System.Numerics.Vector2(-5.5f, 3.5f)));
            // block() once, no loop: the function ends early, so its "▶ 실행" button and "함수 끝" tag stand by it all wave (the
            // tank holds the road whether its function runs or not).
            Relaxed(() => sim.ApplyProgram(tank.Id, "robot_" + tank.Id, new[] { new CodeBlock(DefenseProgression.ActionBlock(tank.Spec.NativeAction), "0", new CodeBlock(BlockKind.NearestEnemy)) }));
            yield return Seconds(.5);
            var view = Private<Dictionary<int, DefenseActorView>>(battle, "robotViews")[tank.Id];
            var body = Private<Renderer>(view, "body"); var lens = Private<Renderer>(view, "lens");
            var bones = view.GetComponentsInChildren<Transform>();
            var fx = bones.First(t => t.name == "fx"); var basePart = bones.First(t => t.name == "base");
            var head = Private<Transform>(view, "head");
            var spine = bones.First(t => t.name == "body"); var spineUp = Quaternion.Inverse(spine.rotation) * Vector3.up; // its axis upright at rest
            System.Func<float> axis = () => { var a = fx.position - basePart.position; a.y = 0; return Vector3.Angle(a, Vector3.ProjectOnPlane(head.forward, Vector3.up)); };
            Debug.Log($"[TankA2] model {body.name}, lens {(lens ? lens.name : "none")}, shield-to-facing {axis():0.0} deg");

            DeselectAll(battle);
            // The lens close up before the wave, nothing in front of it: the tank faces the camera (as placed), the lens kept on
            // for the still (the view shows it only while it holds).
            System.Action<UnityEngine.Rendering.ScriptableRenderContext, Camera> lensOn = (_, _) => lens.enabled = true;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += lensOn;
            lens.enabled = true; var lensAt = lens.bounds.center;
            yield return Frame(lensAt, .24f);
            yield return Shot("lens_close");
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= lensOn;
            yield return Frame(body.bounds.center, .32f);
            Begin("tank_a2");
            yield return Seconds(3.8); // Idle before the wave
            var others = sim.Robots.Where(r => r != tank).ToArray();
            battle.StartBattle(); foreach (var bot in others) bot.NextAction = sim.Time + 999; DevTest.Speed(2);
            yield return Until(() => Held(sim, tank) >= 1 || sim.Phase != BattlePhase.Running, 40);
            DevTest.Speed(1);
            yield return Seconds(4);
            // the shield's facing against the enemies it holds
            var held = sim.Enemies.Where(e => e.Active && e.BlockedBy == tank.Id && !e.Queued).ToArray();
            var heldAt = held.Aggregate(Vector3.zero, (s, e) => s + new Vector3(e.Position.X, 0, e.Position.Y)) / Mathf.Max(1, held.Length);
            var shieldWay = fx.position - basePart.position; shieldWay.y = 0; var toEnemy = heldAt - basePart.position; toEnemy.y = 0;
            Debug.Log($"[TankA2] holds {Held(sim, tank)}, lens on {lens && lens.enabled}, shield to held enemies {Vector3.Angle(shieldWay, toEnemy):0.0} deg, guard {tank.Guard:0.0}/{tank.MaxGuard:0}");
            DevTest.Speed(2);
            yield return Until(() => !tank.Holding(sim.Time) || sim.Phase != BattlePhase.Running, 60);
            DevTest.Speed(1);
            bool fell = !tank.Holding(sim.Time); float slump = 0; bool lensDown = false;
            for (double end = EditorApplication.timeSinceStartup + 30; fell && !tank.Holding(sim.Time) && EditorApplication.timeSinceStartup < end;)
            {
                slump = Mathf.Max(slump, Vector3.Angle(spine.rotation * spineUp, Vector3.up)); lensDown |= lens && lens.enabled;
                yield return null;
            }
            Debug.Log($"[TankA2] fell {fell}, deepest slump {slump:0.0} deg, lens shown while down {lensDown}, knocked {tank.KnockedThisWave}");
            yield return Seconds(2.2); // Rise
            End();

            // The lens close up while it holds again.
            DevTest.Speed(2);
            yield return Until(() => Held(sim, tank) >= 1 && lens && lens.enabled || sim.Phase != BattlePhase.Running, 30);
            DevTest.Speed(1); yield return Seconds(.4);
            GameClock.Pause(true);
            Debug.Log($"[TankA2] function running {tank.Program.Running}");
            yield return Frame(body.bounds.center, .3f);
            yield return Shot("gauge_by_run_button");
            GameClock.Pause(false);
            ShaderUtil.allowAsyncCompilation = async;
            DefenseSelectionCamera.InputLocked = false;
        }

        // No robot selected: its menu and range ring off (placing the tank selected it).
        static void DeselectAll(DefenseBattle battle)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            var type = battle.GetType();
            type.GetField("selected", any).SetValue(battle, 0);
            var ring = type.GetField("rangeRing", any)?.GetValue(battle);
            ring?.GetType().GetMethod("Hide", any, null, System.Type.EmptyTypes, null)?.Invoke(ring, null);
            type.GetMethod("RefreshHUD", any, null, System.Type.EmptyTypes, null)?.Invoke(battle, null);
        }
    }
}
