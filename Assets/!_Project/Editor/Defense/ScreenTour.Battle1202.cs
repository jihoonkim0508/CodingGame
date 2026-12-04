using System.Collections;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-02 battle and camera: each map's home view with the goal bar up (1-5 on Stage 1's map, 2-1 on the workshop's),
    // with the camera spot that fits the map between the goal bar and the robot dock logged, and the 1-5 boss standing at its
    // gate through its entrance. TestResults/Editor/battle1202/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunBattle1202 -logFile battle.log
    public static partial class ScreenTour
    {
        public static void RunBattle1202() => Start("TestResults/Editor/battle1202", Battle1202());

        static IEnumerator Battle1202()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            foreach (var (stage, wave) in new[] { (1, 5), (2, 1) })
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 300);
                yield return Seconds(3);
                var target = Object.FindFirstObjectByType<TargetView>(FindObjectsInactive.Include);
                if (target && !target.Shown) target.Show("반복문으로 작은 적을 모두 막고 보스 쓰러뜨리기");
                yield return Seconds(1);
                var camera = DevTest.Battle.BattleCamera;
                var bar = new Vector3[4]; target.Bar.GetWorldCorners(bar);
                float barBottom = bar.Min(c => c.y), dockTop = 0;
                foreach (var g in Object.FindFirstObjectByType<DeckView>().GetComponentsInChildren<Graphic>())
                { var c = new Vector3[4]; g.rectTransform.GetWorldCorners(c); if (c.Min(p => p.y) < 200) dockTop = Mathf.Max(dockTop, c.Max(p => p.y)); }
                var map = Object.FindAnyObjectByType<ModularMapRoot>();
                var corners = map.GetComponentsInChildren<Renderer>()
                    .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) && !r.GetComponentInParent<BlueprintBackdrop>())
                    .SelectMany(r => Enumerable.Range(0, 8).Select(i => r.bounds.center + Vector3.Scale(r.bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))).ToArray();
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                foreach (var p in corners) { Vector2 v = camera.WorldToScreenPoint(p); min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
                var free = Rect.MinMaxRect(40, dockTop + 24, Screen.width - 40, barBottom - 24);
                Debug.Log($"[Battle1202] {stage}-{wave} map {map.name} camera {camera.transform.position.ToString("F4")} {camera.transform.rotation.ToString("F6")} fov {camera.fieldOfView} rect {camera.rect} screen {Screen.width}x{Screen.height}" +
                    $" bar bottom {barBottom} dock top {dockTop} map on screen {min}..{max} fitted {Fit(camera, corners, free).ToString("F4")}");
                yield return Shot($"{stage}-{wave}_home");
                if (stage != 1) continue;
                var sim = DevTest.Sim;
                Debug.Log("[Battle1202] route " + string.Join(" | ", sim.Setup.Routes.Select(r => string.Join(" ", r.Points.Select(p => $"({p.X:0.00},{p.Y:0.00})")) + $" hw {r.HalfWidth}")) +
                    " robots " + string.Join(" ", sim.Robots.Select(r => $"{r.Spec.role}({r.Position.X:0.00},{r.Position.Y:0.00}) range {r.Range}")));
                // The boss at its gate, through its entrance (the battle waits 2.9 s).
                DevTest.AutoDeploy(); DevTest.Battle.StartBattle();
                for (double t = 0; t < 120 && !sim.Enemies.Any(e => e.Boss); t += DefenseSimulation.TickDuration) sim.Advance(DefenseSimulation.TickDuration);
                yield return Seconds(1.2);
                yield return Shot("1-5_boss_enters");
            }
            ShaderUtil.allowAsyncCompilation = async;
        }

        // The user's 1-5 picture (2026-12-02): three warriors in a row inside the road's bend under its top, one where the lesson
        // left the first, all on `while True: slash()` at level 1. Logs how long the boss stood in each ring, the hits and
        // its health at the core; a shot as it reaches the core.
        public static void RunBoss1202() => Start("TestResults/Editor/boss1202", Boss1202());
        static IEnumerator Boss1202()
        {
            foreach (var lower in new[] { 0f, .6f })
            {
                DevTest.PlayDefense(1, 5, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 300);
                yield return Seconds(2);
                var battle = DevTest.Battle; var sim = battle.Simulation;
                int melee = Enumerable.Range(0, sim.Setup.ActionProfiles.Length).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
                var spec = battle.RobotDefinition(melee).stats;
                bool Free(float px, float pz) => sim.PlacementError(spec, new System.Numerics.Vector2(px, pz)) == null;
                // As close under the top road as placing allows (less `lower`), the outer two as close to the bend's sides.
                float z = 4; while (!Free(8.8f, z)) z -= .05f; z -= lower;
                float left = 4.8f, right = 12.8f; while (!Free(left, z)) left += .05f; while (!Free(right, z)) right -= .05f;
                foreach (var x in new[] { left, 8.8f, right })
                {
                    var p = new System.Numerics.Vector2(x, z);
                    Debug.Log($"[Boss1202] place ({x},{z}): {sim.PlacementError(battle.RobotDefinition(melee).stats, p) ?? "ok"} {battle.PlaceRobot(melee, new Vector3(x, 0, z))}");
                }
                var loop = new CodingGame.BlockCoding.CodeBlock(CodingGame.BlockCoding.BlockKind.While); loop.Body.Add(new CodingGame.BlockCoding.CodeBlock(CodingGame.BlockCoding.BlockKind.Slash));
                foreach (var r in sim.Robots) sim.ApplyProgram(r.Id, "loop_" + r.Id, new[] { loop });
                battle.StartBattle();
                EnemyState boss = null; double inRings = 0, bossAt = 0; var hits = sim.Robots.ToDictionary(r => r.Id, r => 0.0);
                for (double t = 0; t < 300 && sim.Phase == BattlePhase.Running; t += DefenseSimulation.TickDuration)
                {
                    sim.Advance(DefenseSimulation.TickDuration);
                    if (boss == null && (boss = sim.Enemies.FirstOrDefault(e => e.Boss)) != null) bossAt = sim.Time;
                    if (boss == null || !boss.Active) continue;
                    foreach (var r in sim.Robots) if (System.Numerics.Vector2.Distance(r.Position, boss.Position) <= r.Range) { hits[r.Id] += DefenseSimulation.TickDuration; inRings += DefenseSimulation.TickDuration; }
                }
                Debug.Log($"[Boss1202] z {z}: robots {string.Join(" ", sim.Robots.Select(r => $"({r.Position.X:0.0},{r.Position.Y:0.0}) lv dmg {r.Damage} every {r.Interval}s in ring {hits[r.Id]:0.0}s"))}" +
                    $" | boss hp {boss?.Spec.health} speed {boss?.Spec.speed} came at {bossAt:0.0}s, left {boss?.Health:0.0} ({(boss != null && boss.Health <= 0 ? "killed" : "reached the core")}), robot-seconds in ring {inRings:0.0} = {inRings / 1.6:0.0} swings, kills {sim.Kills} leaks {sim.Leaks}, phase {sim.Phase}");
                yield return Seconds(1);
                yield return Shot($"1-5_boss_{lower:0.0}");
            }
        }

        // The camera position, at its own angle and lens, that puts every point inside the free pixel rect (StageOneMap.Fit's way).
        static Vector3 Fit(Camera camera, Vector3[] corners, Rect free)
        {
            var rotation = camera.transform.rotation;
            Vector3 forward = rotation * Vector3.forward, right = rotation * Vector3.right, up = rotation * Vector3.up;
            var center = corners.Aggregate(Vector3.zero, (sum, p) => sum + p) / corners.Length;
            var pixels = camera.pixelRect;
            var want = Rect.MinMaxRect((free.xMin - pixels.x) / pixels.width, (free.yMin - pixels.y) / pixels.height, (free.xMax - pixels.x) / pixels.width, (free.yMax - pixels.y) / pixels.height);
            var saved = camera.transform.position;
            float tanY = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f), tanX = tanY * camera.aspect, distance = 30;
            Vector2 shift = Vector2.zero;
            for (int pass = 0; pass < 40; pass++)
            {
                camera.transform.position = center - forward * distance + right * shift.x + up * shift.y;
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                foreach (var corner in corners) { Vector2 v = camera.WorldToViewportPoint(corner); min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
                var offset = (min + max) * .5f - want.center;
                shift += new Vector2(offset.x * 2 * distance * tanX, offset.y * 2 * distance * tanY);
                distance *= Mathf.Max((max.x - min.x) / want.width, (max.y - min.y) / want.height);
            }
            var fitted = camera.transform.position;
            camera.transform.position = saved;
            return fitted;
        }
    }
}
