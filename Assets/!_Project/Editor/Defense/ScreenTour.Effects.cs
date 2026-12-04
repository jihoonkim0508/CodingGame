using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The battle effects in play (2026-12-04): 2-6 with the tank on the road, a shooter and a warrior beside it, the battle camera
    // zoomed in on them. Stills, each taken with the game paused the moment it shows: the shooter's muzzle and shot, the shot's
    // impact, the warrior's hit on an enemy, an enemy held by the tank's block() (the taunt), an enemy falling in three frames.
    // Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunEffects -logFile fx.log
    // TestResults/Editor/effects/NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunEffects() => Start("TestResults/Editor/effects", Effects());
        const float CloseUp = .32f; // the player's zoom for the stills

        static IEnumerator Effects()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });
            yield return Ready(2, 6);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            if (!sim.Robots.Any(r => r.Spec.role == RobotRole.Tank)) DevTest.PlaceTeachingRobot(battle, RobotRole.Tank);
            var tank = sim.Robots.First(r => r.Spec.role == RobotRole.Tank);
            var gunner = sim.Robots.FirstOrDefault(r => r.Spec.NativeAction == RobotAction.Attack);
            var warrior = sim.Robots.FirstOrDefault(r => r.Spec.role == RobotRole.Melee);
            foreach (var extra in sim.Robots.Where(r => r != tank && r != gunner && r != warrior).ToArray()) sim.RemoveRobot(extra.Id);
            MoveNear(sim, tank, Beside(road, .3f, 0));
            // The shooter a few steps off the tank towards the camera, wherever there is room: its shots cross open floor up the
            // picture to the enemies the tank holds.
            var near = View.transform.forward; var toCamera = new System.Numerics.Vector2(-near.x, -near.z); toCamera = System.Numerics.Vector2.Normalize(toCamera);
            var right = View.transform.right; var lowerRight = System.Numerics.Vector2.Normalize(toCamera + new System.Numerics.Vector2(right.x, right.z));
            if (gunner != null)
                foreach (var spot in Enumerable.Range(0, 60).Select(k => tank.Position + (4.5f + k / 12 * .5f) *
                    System.Numerics.Vector2.Transform(lowerRight, System.Numerics.Matrix3x2.CreateRotation(((k % 12) - 5.5f) * .12f))))
                    if (sim.MoveRobot(gunner.Id, spot, out _)) break;
            // The warrior beside the tank across the picture, out of the shots' way.
            if (warrior != null) MoveNear(sim, warrior, tank.Position - 1.8f * toCamera);
            Debug.Log($"[Effects] shooter {System.Numerics.Vector2.Distance(gunner?.Position ?? tank.Position, tank.Position):0.0} from the tank, range {gunner?.Range:0.0}");
            // block() on a loop: it taunts the enemies that reach it.
            var bash = new BlockCoding.CodeBlock(BlockCoding.BlockKind.While);
            bash.Body.Add(new BlockCoding.CodeBlock(DefenseProgression.ActionBlock(tank.Spec.NativeAction), "0", new BlockCoding.CodeBlock(BlockCoding.BlockKind.NearestEnemy)));
            Relaxed(() => sim.ApplyProgram(tank.Id, "robot_" + tank.Id, new[] { bash }));
            Debug.Log($"[Effects] tank {tank.Id}, shooter {gunner?.Id}, warrior {warrior?.Id}");
            yield return Seconds(.5);
            DeselectAll(battle);
            var centre = Ground(tank.Position);
            if (gunner != null) centre = (centre * 2 + Ground(gunner.Position)) / 3;
            yield return Frame(centre, .42f);

            var hits = Private<object>(battle, "hitEffects");
            var active = (IList<(ParticleSystem effect, float remaining)>)hits.GetType().GetField("active", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hits);
            var shots = (IList)hits.GetType().GetField("shots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hits);
            // An effect of this name started within the last `seconds` (it is listed with its lifetime, 1.5 s, counting down).
            bool Fresh(string name, float seconds) => active.Any(a => a.effect && a.effect.gameObject.activeSelf && a.effect.name.StartsWith(name) && a.remaining > 1.5f - seconds);
            // The battle camera drawn into a picture (batchmode has no Game view for ScreenCapture), the game paused meanwhile; with
            // a focus, the player's camera first zooms in on it (the effects stand still while it does).
            IEnumerator Still(string name, Vector3? focus = null)
            {
                GameClock.Pause(true);
                if (focus != null) yield return Frame(focus.Value, CloseUp);
                yield return null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"{++shot:00}_{name}.png"), EditorCapture.Render(View, 1920, 1080, antiAliasing: 4));
                GameClock.Pause(false);
            }
            Vector3? Newest(string name) => active.Where(a => a.effect && a.effect.gameObject.activeSelf && a.effect.name.StartsWith(name))
                .OrderByDescending(a => a.remaining).Select(a => (Vector3?)new Vector3(a.effect.transform.position.x, 0, a.effect.transform.position.z)).FirstOrDefault();
            // Where each enemy was last seen: a killed one's view is gone with it.
            var seen = new Dictionary<int, Vector3>();
            int Kills() { foreach (var e in sim.Enemies) if (e.Active) seen[e.Id] = Ground(e.Position); return sim.Robots.Sum(r => r.KillsThisWave); }

            string impact = Private<ParticleSystem>(hits, "shotImpactPrefab").name, hit = Private<ParticleSystem>(hits, "prefab").name;
            battle.StartBattle(); DevTest.Speed(2);
            // The taunt first: from then on the enemies stand at the tank, in the picture, where the shots land.
            yield return Until(() => sim.Enemies.Any(e => e.Active && e.Stunned(sim.Time)), 60);
            DevTest.Speed(1);
            yield return Seconds(.3);
            var tankAt = Ground(tank.Position); var gunAt = gunner != null ? Ground(gunner.Position) : tankAt;
            yield return Still("taunt", tankAt);
            // A shot just out of the muzzle at an enemy by the tank (not one at an enemy still up the road, out of the picture).
            bool Leaving() => shots.Cast<(ParticleSystem shot, Vector3 target, float speed, Quaternion rotation)>().Any(f => f.shot &&
                Vector3.Distance(f.target, tankAt) < 4 && Vector3.Distance(f.shot.transform.position, gunAt) < .3f * Vector3.Distance(f.target, gunAt) + .8f);
            yield return Until(Leaving, 20);
            Debug.Log($"[Effects] shot by the tank: {Leaving()}");
            yield return Still("ranged_muzzle_shot", (gunAt * 2 + tankAt) / 3);
            yield return Until(() => Fresh(impact, .05f), 10);
            Debug.Log($"[Effects] impact: {Fresh(impact, .1f)}");
            yield return Seconds(.05);
            yield return Still("ranged_impact", Newest(impact));
            yield return Until(() => Fresh(hit, .05f), 20);
            Debug.Log($"[Effects] hit: {Fresh(hit, .05f)}");
            yield return Seconds(.06);
            yield return Still("enemy_hit", Newest(hit));
            var before = new HashSet<int>(sim.Enemies.Where(e => e.Active).Select(e => e.Id));
            int kills = Kills();
            yield return Until(() => Kills() > kills, 30);
            var fell = seen.Where(p => before.Contains(p.Key) && !sim.Enemies.Any(e => e.Active && e.Id == p.Key)).Select(p => (Vector3?)p.Value).FirstOrDefault();
            var falling = Private<List<DefenseActorView>>(battle, "falling");
            Debug.Log($"[Effects] fell at {fell}, falling views {falling.Count}");
            // About 0.1, 0.25 and 0.45 s into the fall, the camera centred on it from the first.
            if (falling.Count > 0) { var p = falling[0].transform.position; fell = new Vector3(p.x, 0, p.z); }
            var dying = falling.FirstOrDefault();
            void Where(string when) { if (dying) Debug.Log($"[Effects] {when}: falling {falling.Contains(dying)}, on screen {View.WorldToScreenPoint(dying.transform.position)}, tilt {Vector3.Angle(dying.transform.up, Vector3.up):0}, scale {dying.transform.localScale.x:0.00}, active {dying.gameObject.activeInHierarchy}"); }
            // Timed by the fall's own clock (battle time; the tour's clock runs on frames).
            float Fallen() => dying && falling.Contains(dying) ? Private<float>(dying, "fallen") : 9;
            yield return Until(() => Fallen() >= .1f, 2); Where("death_1"); yield return Still("death_1", fell);
            yield return Until(() => Fallen() >= .25f, 2); Where("death_2"); yield return Still("death_2");
            yield return Until(() => Fallen() >= .35f, 2); Where("death_3"); yield return Still("death_3");
            Debug.Log($"[Effects] done at {sim.Time:0.0}s, phase {sim.Phase}");
            ShaderUtil.allowAsyncCompilation = async;
            DefenseSelectionCamera.InputLocked = false;
        }
    }
}
