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
    // patch.gg picks adopted (2026-11-30): the placement hologram (DefensePlacementHologram), the tank's guard shield
    // (DefenseActorView.ShowShield, removed 2026-12-03), and the workshop's laptop and pencil (WorkshopProps). Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunPatchggPicks -logFile picks.log
    // TestResults/Editor/patchgg-picks/NN_*.png, 1920x1080: 2-1 the laptop's spot and the lower-right memo, 2-4 the tank holding
    // a line, 3-1 a shooter being placed on a free spot and on the road's edge. The same tour on the code before and after.
    // RunLaptopSpots logs where the laptop costs the fewest placement cells ("[LaptopSpots]").
    public static partial class ScreenTour
    {
        public static void RunPatchggPicks() => Start("TestResults/Editor/patchgg-picks", PatchggPicks());
        public static void RunLaptopSpots() => Start("TestResults/Editor/laptop-spots", LaptopSpots());

        // The subject at the screen's centre (a point on its body, along the view to the ground) at `zoom` of the home distance.
        static IEnumerator Frame(Vector3 subject, float zoom)
        {
            var cam = View; var forward = cam.transform.forward;
            PlayerCamera.ZoomAt(new Vector2(Screen.width / 2f, Screen.height / 2f), zoom / Mathf.Max(.01f, PlayerCamera.Zoom));
            var ground = subject + forward * (-subject.y / forward.y);
            var centre = cam.ScreenPointToRay(new Vector2(Screen.width / 2f, Screen.height / 2f));
            var now = centre.origin + centre.direction * (-centre.origin.y / centre.direction.y);
            PlayerCamera.Pan(ground - now);
            yield return Seconds(1.3);
        }
        static IEnumerator Ready(int stage, int wave)
        {
            DevTest.PlayDefense(stage, wave, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            var build = DevTest.Battle.CoreModel ? DevTest.Battle.CoreModel.GetComponentInParent<MapBuildSequence>() : null;
            yield return Until(() => !build || !build.IsAnimating, 30);
            yield return Seconds(1);
        }

        static IEnumerator PatchggPicks()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });

            // 2-1 first (the battle's shaders compile on first use): the laptop's spot on the desk, then the lower-right memo and
            // its pencil.
            yield return Ready(2, 1);
            var map = DevTest.Battle.CoreModel.GetComponentInParent<ModularMapRoot>().transform;
            var laptop = map.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == WorkshopProps.Laptop);
            Debug.Log($"[Picks] laptop {(laptop ? $"on the map, box {WorkshopProps.Box(laptop.GetComponentsInChildren<Renderer>()).size}" : "not on the map")}");
            yield return Frame(map.TransformPoint(WorkshopProps.LaptopSpot) + Vector3.up * .5f, .5f);
            yield return Shot("laptop");
            var memo = WorkshopProps.Find(map, "Notes", WorkshopProps.Memo);
            yield return Frame(WorkshopProps.Box(memo.GetComponentsInChildren<Renderer>()).center, .35f);
            yield return Shot("pencil");

            // 2-4: the tank holds the road with three in its line (the others hold their fire), its guard up.
            yield return Ready(2, 4);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            var views = Private<Dictionary<int, DefenseActorView>>(battle, "robotViews");
            var tank = sim.Robots.Single(r => r.Spec.role == RobotRole.Tank);
            MoveNear(sim, tank, Beside(road, .45f, 1.6f));
            foreach (var bot in sim.Robots.Where(r => r != tank))
                MoveNear(sim, bot, tank.Position + (bot.Spec.role == RobotRole.Melee ? new Point(-2.2f, -1.6f) : new Point(-3.5f, 1.2f)));
            yield return Seconds(.5);
            var others = sim.Robots.Where(r => r != tank).ToArray();
            battle.StartBattle(); foreach (var bot in others) bot.NextAction = sim.Time + 999; DevTest.Speed(2);
            yield return Until(() => Held(sim, tank) >= 3 || sim.Phase != BattlePhase.Running, 60);
            DevTest.Speed(1);
            yield return Seconds(.6); // the shield faded in
            GameClock.Pause(true);
            var tankView = views[tank.Id];
            var body = Private<Renderer>(tankView, "body").bounds;
            var shield = tankView.transform.Find("Guard shield");
            Debug.Log($"[Picks] guard: holds {Held(sim, tank)}, guard {tank.Guard:0.0}/{tank.MaxGuard:0}, model {body.size}, shield " +
                (shield && shield.gameObject.activeInHierarchy ? $"shown, {shield.GetComponent<Renderer>().bounds.size}" : "none"));
            yield return Frame(body.center, .5f);
            yield return Shot("guard");
            GameClock.Pause(false);
            foreach (var bot in others) bot.NextAction = sim.Time;

            // 3-1: a shooter under the cursor on a free spot by the road, then on the road's edge (refused).
            yield return Ready(3, 1);
            DevTest.GrantAll();
            battle = DevTest.Battle; sim = battle.Simulation; road = sim.Setup.Routes[0];
            int index = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Ranged);
            var stats = battle.RobotDefinition(index).stats;
            var spot = (from along in new[] { .3f, .55f, .8f, .42f, .65f } from side in Enumerable.Range(8, 16) from sign in new[] { -1, 1 }
                        select Beside(road, along, side * .25f * sign)).First(s => sim.PlacementError(stats, s) == null);
            // Toward the road until the rules refuse it, a quarter unit past that.
            var toRoad = Point.Normalize(Nearest(road, spot) - spot); var refused = spot;
            for (float step = .05f; step < 6; step += .05f) if (sim.PlacementError(stats, spot + toRoad * step) != null) { refused = spot + toRoad * (step + .25f); break; }
            var world = new Vector3(spot.X, 0, spot.Y);
            yield return Frame(world + Vector3.up * 1.2f, .42f);
            battle.ChooseRobot(index);
            foreach (var (at, name) in new[] { (spot, "hologram_valid"), (refused, "hologram_invalid") })
            {
                InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = ScreenOf(new Vector3(at.X, 0, at.Y)) });
                yield return Seconds(.6);
                yield return Until(() => !ShaderUtil.anythingCompiling, 30); // the hologram's first frames are the editor's stand-in
                yield return Seconds(.3);
                var holo =GameObject.Find("Placement hologram (" + battle.RobotDefinition(index).prefab.name + ")");
                Debug.Log($"[Picks] {name}: cursor at {at.X:0.00},{at.Y:0.00}, rule \"{sim.PlacementError(stats, at) ?? "ok"}\", hologram " +
                    (holo && holo.activeInHierarchy ? $"shown, {holo.GetComponentsInChildren<Renderer>().Count(r => r.enabled)} parts, colour {holo.GetComponentsInChildren<Renderer>().First(r => r.enabled).sharedMaterial.GetColor("_BaseColor")}" : "none"));
                yield return Shot(name);
            }
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });

            ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }
        static Point Nearest(Route road, Point p)
        {
            Point best = road.Points[0]; float bestDistance = float.MaxValue;
            for (int i = 1; i < road.Points.Length; i++)
            {
                var a = road.Points[i - 1]; var ab = road.Points[i] - a;
                float t = Mathf.Clamp01(Point.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.LengthSquared()));
                var q = a + ab * t; float d = Point.Distance(p, q);
                if (d < bestDistance) { bestDistance = d; best = q; }
            }
            return best;
        }

        // Where on the workshop desk the laptop (as WorkshopProps.Build stands it) costs the fewest placement cells: the 1-unit
        // grid BeginnerLessonChecks.PlaceBest picks robots from, each cell counted when a robot could stand there before and
        // the laptop's box refuses it. The laptop must lie on the desk off the road, clear of every prop, in the home view
        // above the deck, and away from where lessons and checks stand robots: the cached plays' placements
        // (Resources/Dev/PlayCache_N), the lessons' robot by the road (DefenseBattle.PlaceLessonRobot: 8 to 20 along, 2 to
        // 2.8 off) and each robot's five best cells by PlaceBest's score on an empty field.
        static IEnumerator LaptopSpots()
        {
            yield return Ready(2, 1);
            DevTest.GrantAll();
            var battle = DevTest.Battle; var sim = battle.Simulation; var setup = sim.Setup;
            var mapRoot = battle.CoreModel.GetComponentInParent<ModularMapRoot>(); var map = mapRoot.transform;
            var probe = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopProps.Folder + "PG_Laptop.fbx"), map, false);
            probe.transform.SetLocalPositionAndRotation(Vector3.up * WorkshopProps.LaptopSpot.y, Quaternion.Euler(0, WorkshopProps.LaptopYaw, 0));
            probe.transform.localScale = Vector3.one * WorkshopProps.LaptopScale;
            yield return null;
            var shape = WorkshopProps.Box(probe.GetComponentsInChildren<Renderer>());
            var offset = shape.center - probe.transform.position; var half = new Point(shape.extents.x, shape.extents.z);
            Object.Destroy(probe);
            Debug.Log($"[LaptopSpots] laptop box {shape.size} (world), map scale {map.lossyScale.x}");

            var specs = setup.ActionProfiles.GroupBy(s => s.radius).Select(g => g.First()).ToArray();
            float body = setup.ActionProfiles.Max(s => s.radius);
            var cells = new List<Point>(); var fine = new List<Point>();
            for (float x = setup.Min.X + .5f; x < setup.Max.X; x += 1) for (float z = setup.Min.Y + .5f; z < setup.Max.Y; z += 1) cells.Add(new Point(x, z));
            for (float x = setup.Min.X; x < setup.Max.X; x += .25f) for (float z = setup.Min.Y; z < setup.Max.Y; z += .25f) fine.Add(new Point(x, z));
            var open = specs.ToDictionary(s => s, s => cells.Where(p => sim.PlacementError(s, p) == null).ToArray());
            var openFine = fine.Where(p => sim.PlacementError(specs[0], p) == null).ToArray();

            // Where robots stand in lessons and checks.
            var kept = new List<Point>();
            foreach (int stage in new[] { 2, 3, 4 })
                if (Resources.Load<TextAsset>(DefenseBattle.PlayCachePath(stage)) is TextAsset text)
                    foreach (var run in JsonUtility.FromJson<PlayCacheFile>(text.text).runs)
                        foreach (var input in run.inputs ?? new PlayInput[0])
                            if (input.kind == "place" || input.kind == "move") kept.Add(new Point(input.x, input.y));
            int cached = kept.Count;
            var along = typeof(DefenseBattle).GetMethod("Along", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            foreach (var road in setup.Routes)
                for (float s = 8; s < 20; s += .5f)
                    for (float o = 2; o <= 2.81f; o += .2f)
                        foreach (float side in new[] { 1f, -1f })
                        {
                            var (point, normal) = ((Point, Point))along.Invoke(null, new object[] { road.Points, s });
                            kept.Add(point + normal * o * side);
                        }
            int lessons = kept.Count - cached;
            var samples = setup.Routes.SelectMany(r => r.Points.Zip(r.Points.Skip(1), (a, b) => (a, b)))
                .SelectMany(sg => Enumerable.Range(0, Mathf.CeilToInt(Point.Distance(sg.a, sg.b) * 2) + 1)
                    .Select(i => Point.Lerp(sg.a, sg.b, Mathf.Clamp01(i / Mathf.Max(1, Point.Distance(sg.a, sg.b) * 2))))).ToArray();
            foreach (var spec in setup.ActionProfiles.Where(s => s.role != RobotRole.Tank))
                kept.AddRange(open[specs.First(s => s.radius == spec.radius)].OrderByDescending(p => samples.Count(q => Point.Distance(p, q) <= spec.range)).Take(5));
            Debug.Log($"[LaptopSpots] {cells.Count} cells, open {string.Join(", ", open.Select(o => $"{o.Key.role} r{o.Key.radius:0.00}: {o.Value.Length}"))}; " +
                $"kept {kept.Count} robot spots ({cached} cached, {lessons} lesson, {kept.Count - cached - lessons} best cells)");

            int Lost(PlacementObstacle box, out float area)
            {
                area = openFine.Count(p => box.Overlaps(p, specs[0].radius)) * .0625f;
                return open.Max(o => o.Value.Count(p => box.Overlaps(p, o.Key.radius)));
            }
            PlacementObstacle At(Vector3 local)
            {
                var c = map.TransformPoint(local) + offset;
                return new PlacementObstacle { Min = new Point(c.x - half.X, c.z - half.Y), Max = new Point(c.x + half.X, c.z + half.Y) };
            }
            string Refusal(Vector3 local)
            {
                var box = At(local);
                for (int i = 0; i <= 4; i++)
                    for (int j = 0; j <= 4; j++)
                    {
                        var p = new Point(Mathf.Lerp(box.Min.X, box.Max.X, i / 4f), Mathf.Lerp(box.Min.Y, box.Max.Y, j / 4f));
                        if (!setup.Floor.Any(t => t.Contains(p))) return "off the desk";
                        if (setup.Routes.Any(r => r.Distance(p) < r.HalfWidth + .25f)) return "on the road";
                    }
                if (setup.Obstacles.Any(o => o.Min.X < box.Max.X + .1f && o.Max.X > box.Min.X - .1f && o.Min.Y < box.Max.Y + .1f && o.Max.Y > box.Min.Y - .1f)) return "on a prop";
                if (kept.Any(p => box.Overlaps(p, body + .05f))) return "where robots stand";
                Vector2 screen = ScreenOf(map.TransformPoint(local) + offset);
                if (screen.x < 120 || screen.x > 1800 || screen.y < 200 || screen.y > 960) return "out of the home view";
                return null;
            }
            var tried = new List<(Vector3 local, int cells, float area)>();
            float cell = mapRoot.cellSize;
            var floor = mapRoot.floorCells;
            for (float x = floor.Min(c => c.x) * cell; x <= floor.Max(c => c.x) * cell; x += .5f)
                for (float z = floor.Min(c => c.z) * cell; z <= floor.Max(c => c.z) * cell; z += .5f)
                {
                    var local = new Vector3(x, WorkshopProps.LaptopSpot.y, z);
                    if (Refusal(local) != null) continue;
                    tried.Add((local, Lost(At(local), out float area), area));
                }
            foreach (var (local, n, area) in tried.OrderBy(t => t.cells).ThenBy(t => t.area).Take(12))
                Debug.Log($"[LaptopSpots] map {local.x:0.0},{local.z:0.0}: {n} cells, {area:0.00} units² of placement ground");
            foreach (var (what, at) in new[] { ("WorkshopProps.LaptopSpot", WorkshopProps.LaptopSpot), ("the trial's spot", new Vector3(15.4f, WorkshopProps.LaptopSpot.y, -6)) })
                Debug.Log($"[LaptopSpots] {what} {at.x:0.0},{at.z:0.0}: {Lost(At(at), out float atArea)} cells, {atArea:0.00} units², {Refusal(at) ?? "allowed"}");
            Debug.Log($"[LaptopSpots] {tried.Count} spots allowed");
        }
    }
}
