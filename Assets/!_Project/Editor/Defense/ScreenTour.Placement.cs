using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // 2026-11-28: the battle screen without the spawn rift and the road's packets (2-2 fighting), the i beside the goal bar
    // at 1-1's home view (next to the core's world bar) and under 4-1's long goal, and each robot's placement marker against
    // the robot once placed (3-1, the four robots, placed by the road and then picked up with 이동 so the marker shows in
    // front of it); the marker's diameter, the placed model's ground footprint and the distances the rules hold logged as
    // "[ScreenTour] pad ...", and the F1 jump's recorded plays replayed under the rules ("[ScreenTour] cache ...").
    // TestResults/Editor/placement/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunPlacement -logFile placement.log
    public static partial class ScreenTour
    {
        public static void RunPlacement() => Start("TestResults/Editor/placement", PlacementTour());

        static IEnumerator PlacementTour()
        {
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 300) });

            // The road while a wave runs: no rift at the gate, no dots along the road.
            DevTest.PlayDefense(2, 2, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            Deploy(); DevTest.Battle.StartBattle();
            yield return Until(() => DevTest.Sim.Enemies.Count(e => e.Active) >= 3, 30);
            yield return Seconds(.8);
            yield return Shot("battle_no_rift");

            // The i beside the goal bar at the home view: 1-1 (the core's world bar high on the screen; with the lesson on, its goal
            // shows too), 4-1's long goal. Logged: the i, the goal bar and the core bar on the screen, and whether the i overlaps it.
            foreach (var (stage, wave, lesson) in new[] { (1, 1, false), (1, 1, true), (4, 1, false) })
            {
                DevTest.PlayDefense(stage, wave, true, lesson ? new DefenseTestOptions { tutorial = true, tutorialInput = true } : Sandbox);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(lesson ? 4 : 1.5);
                var hud = Object.FindFirstObjectByType<DefensePlayerHUD>();
                var canvas = Private<GameObject>(hud, "canvasRoot").transform;
                string Box(string path) => canvas.Find(path) is RectTransform r && r.gameObject.activeInHierarchy ? R(r) : "-";
                // The header is the HeaderUI module now (2026-11-29), not the canvas's old Header.
                var info = (RectTransform)(canvas.Find("Header/Info") ?? canvas.GetComponentsInChildren<RectTransform>(true)
                    .First(t => t.name == "Info" && t.GetComponentsInParent<Transform>(true).Any(p => p.name.StartsWith("Header"))));
                var c = new Vector3[4]; info.GetWorldCorners(c);
                var mark = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
                var core = Object.FindFirstObjectByType<DefenseCoreHealthBar>();
                var b = core.Shown.bounds; var seen = Enumerable.Range(0, 8).Select(k => (Vector2)View.WorldToScreenPoint(b.center + Vector3.Scale(b.extents, new Vector3(k & 1, (k >> 1) & 1, (k >> 2) & 1) * 2 - Vector3.one))).ToArray();
                var bar = Rect.MinMaxRect(seen.Min(p => p.x), seen.Min(p => p.y), seen.Max(p => p.x), seen.Max(p => p.y));
                Debug.Log($"[ScreenTour] i {stage}-{wave}{(lesson ? " lesson" : "")}: goal \"{DevTest.Sim.Lesson?.goal}\" shown {(Object.FindFirstObjectByType<TargetView>() is TargetView goal && goal.Shown ? R(goal.Bar) : "-")}, " +
                    $"Info {Box("Header/Info")}, core bar x {bar.xMin:0}-{bar.xMax:0} y {bar.yMin:0}-{bar.yMax:0} (shown {core.Shown.enabled}), " +
                    $"{(mark.Overlaps(bar) ? $"the i overlaps the core bar by {Mathf.Min(mark.xMax, bar.xMax) - Mathf.Max(mark.xMin, bar.xMin):0} x {Mathf.Min(mark.yMax, bar.yMax) - Mathf.Max(mark.yMin, bar.yMin):0} px" : $"the i is clear of the core bar ({Mathf.Max(Mathf.Max(bar.xMin - mark.xMax, mark.xMin - bar.xMax), Mathf.Max(bar.yMin - mark.yMax, mark.yMin - bar.yMax)):0} px)")}");
                yield return Shot($"info_{stage}-{wave}{(lesson ? "_lesson" : "")}");
            }

            // Each robot: the marker under the cursor, then the robot placed there.
            DevTest.PlayDefense(3, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.GrantAll();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            var marker = Private<Transform>(battle, "placementMarker");
            var views = Private<Dictionary<int, DefenseActorView>>(battle, "robotViews");
            var road = sim.Setup.Routes[0];
            foreach (RobotRole role in new[] { RobotRole.Melee, RobotRole.Ranged, RobotRole.Tank, RobotRole.Utility })
            {
                int index = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == role);
                var stats = battle.RobotDefinition(index).stats;
                // A free spot by the road in the open middle of the screen.
                string error = null;
                var spots = from along in new[] { .3f, .55f, .8f, .42f, .65f } from side in Enumerable.Range(8, 16) from sign in new[] { -1, 1 }
                    select Beside(road, along, side * .25f * sign);
                var spot = spots.FirstOrDefault(s => (error = sim.PlacementError(stats, s)) == null);
                if (error != null) { Debug.LogWarning($"[ScreenTour] pad: no spot for {role} ({error})"); continue; }
                var world = new Vector3(spot.X, 0, spot.Y);
                battle.ChooseRobot(index);
                InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = ScreenOf(world) });
                yield return Seconds(.5);
                float pad = marker.GetComponentsInChildren<Renderer>().Select(r => r.bounds.size.x).DefaultIfEmpty(0).Max();
                Debug.Log($"[ScreenTour] pad {role}: {(ScreenOf(world + View.transform.right * .5f) - ScreenOf(world - View.transform.right * .5f)).magnitude:0.0} px a unit across at {ScreenOf(world)}");
                yield return Shot($"pad_{role}_placing");
                battle.PlaceRobot(index, world);
                yield return Seconds(.6);
                var bot = sim.Robots.Last();
                var (box, local, circle, low) = Footprint(views[bot.Id].transform);
                // What the rules hold, tried in the simulation: the first step out where `message` gives way to a free spot, on
                // probes another rule does not cut into; how near a second robot of the kind may stand, and how near the road.
                float Enforced(System.Func<float, System.Numerics.Vector2> at, string message)
                {
                    for (float d = 0; d < 6; d += .01f)
                    {
                        string e = sim.PlacementError(stats, at(d));
                        if (e != message) return e == null ? d : float.NaN;
                    }
                    return float.NaN;
                }
                bool limits = sim.Options.deploymentLimit; sim.Options.deploymentLimit = false; // a second of a one-a-stage kind
                var right = new System.Numerics.Vector2(View.transform.right.x, View.transform.right.z);
                float spacing = new[] { right, -right }.Select(dir => Enforced(d => bot.Position + dir * d, "다른 로봇과 겹칩니다.")).Where(d => !float.IsNaN(d)).DefaultIfEmpty(float.NaN).Min();
                float roadBody = (from along in new[] { .5f, .2f, .7f, .35f } from sign in new[] { 1, -1 }
                    let d = Enforced(x => Beside(road, along, x * sign), "적 경로에는 로봇을 설치할 수 없습니다.")
                    where !float.IsNaN(d) select road.Distance(Beside(road, along, d * sign)) - road.HalfWidth).DefaultIfEmpty(float.NaN).Min();
                sim.Options.deploymentLimit = limits;
                Debug.Log($"[ScreenTour] pad {role}: marker {pad:0.00} (scale {marker.localScale.x:0.00}); model world box {box.x:0.00} x {box.y:0.00}, " +
                    $"own width {local.x:0.00} depth {local.y:0.00}, round it {circle:0.00}, lowest third {low.x:0.00} x {low.y:0.00}; rules: radius {stats.radius:0.00}, " +
                    $"a second {role} from {spacing:0.00} apart, the road's edge from {roadBody:0.00} off (a body of {2 * roadBody:0.00})");
                // 이동 picks it up again: its marker right in front of it (one marker's width nearer the camera, clear of the
                // sword, the shield and the arms), the two side by side.
                battle.SelectRobot(bot.Id); battle.MoveSelected();
                var beside = world - Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized * (2 * stats.radius);
                InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = ScreenOf(beside) });
                yield return Seconds(.5);
                Debug.Log($"[ScreenTour] pad {role}: robot at {ScreenOf(world)}, marker in front at {ScreenOf(beside)} (screen, y up)");
                yield return Shot($"pad_{role}_beside");
                battle.ChooseRobot(index); InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });
                yield return Seconds(.3);
            }
            // The F1 jump's recorded plays (Resources/Dev/PlayCache_<stage>.json), each run replayed headless to its last mark as
            // DefenseBattle.ReplayTo does: every recorded placement and move must still take under the rules.
            var make = typeof(DefenseBattle).GetMethod("MakeSetup", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (int stage in new[] { 1, 2, 3, 4 })
            {
                var text = Resources.Load<TextAsset>(DefenseBattle.PlayCachePath(stage));
                if (!text) continue;
                var cache = JsonUtility.FromJson<PlayCacheFile>(text.text);
                foreach (var marks in cache.steps.Where(m => m.replay != null).GroupBy(m => m.replay.run))
                {
                    var mark = marks.OrderBy(m => m.replay.input).ThenBy(m => m.replay.tick).Last(); var run = cache.runs[marks.Key];
                    var setup = (BattleSetup)make.Invoke(battle, new object[] { Private<DefenseCampaignDefinition>(battle, "campaign"), run.stage });
                    setup.InitialWave = run.wave; setup.PreviousStageRewards = run.previous; setup.TestOptions = run.options ?? new DefenseTestOptions();
                    var replay = new DefenseSimulation(setup); string diverged = null;
                    if (run.retry) try { replay.Restore(PlayLog.Load(run.restore, replay.Setup)); } catch (System.ArgumentException e) { diverged = e.Message; }
                    diverged ??= PlayLog.Replay(replay, run.inputs ?? new PlayInput[0], mark.replay.input, mark.replay.tick);
                    if (diverged == null && PlayLog.Digest(replay) != mark.replay.digest) diverged = "state differs from the recording";
                    if (replay.Events.LastOrDefault(e => e.Kind == "placement-failed") is CombatEvent failed) diverged += $" ({failed.Reason} at {failed.Position.X:0.00},{failed.Position.Y:0.00})";
                    Debug.Log($"[ScreenTour] cache {stage} run {marks.Key} to {mark.id} ({mark.replay.input} inputs): {diverged ?? "replays"}");
                }
                yield return null;
            }
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }
        static T Private<T>(object owner, string name) =>
            (T)owner.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(owner);
        static string R(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return $"x {c[0].x:0}-{c[2].x:0} y {c[0].y:0}-{c[2].y:0}"; }
        // The placed model's ground footprint from its shown meshes' vertices (skinned ones as posed; the tank's hold zone is
        // its reach on the road, not its body): the world x/z box, the width and depth in the robot's own axes, the circle round
        // its spot that holds it all, and the width and depth of its lowest third (legs, tracks, base) alone.
        static (Vector2 box, Vector2 local, float circle, Vector2 low) Footprint(Transform view)
        {
            var points = new List<Vector3>();
            foreach (var r in view.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Canvas>()) continue;
                if (!r.enabled || r.name == "Hold zone") { Debug.Log($"[ScreenTour] pad: {view.name}/{r.name} left out (enabled {r.enabled})"); continue; }
                Mesh mesh = null;
                // useScale: the bake in the renderer's own space (without it the 1.15 scale came in twice).
                if (r is SkinnedMeshRenderer skinned) { mesh = new Mesh(); skinned.BakeMesh(mesh, true); }
                else if (r.GetComponent<MeshFilter>() is MeshFilter filter) mesh = filter.sharedMesh;
                // An unreadable mesh counts by its renderer's box corners.
                var b = r.bounds;
                var own = mesh && mesh.isReadable ? mesh.vertices.Select(v => r.transform.TransformPoint(v)).ToList() :
                    Enumerable.Range(0, 8).Select(i => b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one)).ToList();
                var (lmin, lmax) = Extent(view, own);
                Debug.Log($"[ScreenTour] pad: {view.name}/{r.name}{(mesh && mesh.isReadable ? "" : " (box)")} own x {lmin.x:0.00}..{lmax.x:0.00} z {lmin.y:0.00}..{lmax.y:0.00}, " +
                    $"renderer bounds {b.size.x:0.00} x {b.size.z:0.00} (y {b.min.y:0.00}..{b.max.y:0.00}), scale {r.transform.lossyScale.x:0.00}");
                points.AddRange(own);
            }
            if (points.Count == 0) return default;
            var (min, max) = Extent(view, points);
            float top = points.Max(p => p.y), bottom = points.Min(p => p.y);
            var (lowMin, lowMax) = Extent(view, points.Where(p => p.y < bottom + (top - bottom) / 3));
            var box = new Vector2(points.Max(p => p.x) - points.Min(p => p.x), points.Max(p => p.z) - points.Min(p => p.z));
            float reach = points.Max(p => new Vector2(p.x - view.position.x, p.z - view.position.z).magnitude);
            return (box, max - min, 2 * reach, lowMax - lowMin);
        }
        // Points' x/z extent in the view's own axes, in world units.
        static (Vector2 min, Vector2 max) Extent(Transform view, IEnumerable<Vector3> points)
        {
            Vector2 min = Vector2.one * 1e4f, max = -min;
            foreach (var w in points)
            {
                var p = Quaternion.Inverse(view.rotation) * (w - view.position);
                min = Vector2.Min(min, new Vector2(p.x, p.z)); max = Vector2.Max(max, new Vector2(p.x, p.z));
            }
            return (min, max);
        }
    }
}
