using System.Collections;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-01 battle requests: the placement hologram with no pad, the F1 panel's 블록 해금 (no hit-range toggle) and the
    // code palette before and after it, and the next-wave panel and pause/speed buttons under the header (2-1, and 4-1's long
    // goal). Rects and centres logged as "[Req1201]". TestResults/Editor/requests1201/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunRequests1201 -logFile req.log
    public static partial class ScreenTour
    {
        public static void RunRequests1201() => Start("TestResults/Editor/requests1201", Requests1201());

        static IEnumerator Requests1201()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });

            // 2-1 as the stages leave it: a warrior placed, its code palette, then F1, 블록 해금, the palette again.
            yield return Ready(2, 1);
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            var stats = battle.RobotDefinition(melee).stats;
            if (sim.RobotAvailable(RobotRole.Melee) < 1) sim.GrantRobot(RobotRole.Melee, 1);
            var spots = (from along in new[] { .3f, .55f, .8f, .42f, .65f } from side in Enumerable.Range(8, 16) from sign in new[] { -1, 1 }
                         select Beside(road, along, side * .25f * sign)).Where(s => sim.PlacementError(stats, s) == null).ToArray();
            var first = new Vector3(spots[0].X, 0, spots[0].Y);
            battle.ChooseRobot(melee); battle.PlaceRobot(melee, first);
            var placed = sim.Robots.Last();
            int Locked() => DefenseProgression.ItemKinds.Count(k => sim.Available(k) == 0);
            Debug.Log($"[Req1201] 2-1 before: {Locked()} of {DefenseProgression.ItemKinds.Length} blocks locked");
            battle.CodeEditor.Open(placed.Id);
            yield return Seconds(1.2);
            yield return Shot("palette_before");
            battle.CodeEditor.Close();
            yield return Seconds(.4);

            battle.ToggleDeveloper();
            yield return Seconds(.6);
            Debug.Log($"[Req1201] F1: hit-range toggle {(Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(r => r.name == "HitRangeToggle") ? "still there" : "gone")}, " +
                $"labels {string.Join(" | ", Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled && t.GetComponentInParent<Button>()).Select(t => t.text))}");
            yield return Shot("f1_panel");
            string note = battle.DeveloperUnlockBlocks();
            typeof(DefenseDevWindow).GetField("message", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(DefenseDevWindow.Instance, note);
            Debug.Log($"[Req1201] 블록 해금: \"{note}\", {Locked()} locked after; a second press: \"{battle.DeveloperUnlockBlocks()}\"");
            yield return Seconds(.4);
            yield return Shot("f1_unlocked");
            battle.ToggleDeveloper();
            yield return Seconds(.4);
            battle.CodeEditor.Open(placed.Id);
            yield return Seconds(1.2);
            yield return Shot("palette_after");
            battle.CodeEditor.Close();
            yield return Seconds(.4);

            // The warrior's hologram under the cursor at a free spot away from the first one, close up; then placed there.
            if (sim.RobotAvailable(RobotRole.Melee) < 1) sim.GrantRobot(RobotRole.Melee, 1);
            var spot = spots.First(s => System.Numerics.Vector2.Distance(s, spots[0]) > 4 && sim.PlacementError(stats, s) == null);
            var world = new Vector3(spot.X, 0, spot.Y);
            yield return Frame(world + Vector3.up * 1.2f, .42f);
            battle.ChooseRobot(melee);
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = ScreenOf(world) });
            yield return Seconds(.6);
            yield return Until(() => !ShaderUtil.anythingCompiling, 30);
            yield return Seconds(.3);
            var holo = GameObject.Find("Placement hologram (" + battle.RobotDefinition(melee).prefab.name + ")");
            var ring = Private<DefenseRangeRing>(battle, "rangeRing");
            var last = ring.GetType().GetField("last", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(ring);
            var ringAt = (Vector3)last.GetType().GetField("Item1").GetValue(last);
            var holoBox = ModelBox(holo); var feet = Feet(holo.transform);
            Debug.Log($"[Req1201] placing at {world.x:0.00},{world.z:0.00}: pad {(GameObject.Find("PlacementMarker") ? "shown" : "none")}, hologram root {holo.transform.position.x:0.00},{holo.transform.position.z:0.00}, " +
                $"its model's box centre {holoBox.center.x:0.00},{holoBox.center.z:0.00} (size {holoBox.size.x:0.00} x {holoBox.size.z:0.00}), range ring centre {ringAt.x:0.00},{ringAt.z:0.00}; " +
                $"the body's feet {feet.x:0.000} to its right, {feet.y:0.000} forward");
            yield return Shot("placement_hologram");
            var hit = battle.BattleCamera.ScreenPointToRay(ScreenOf(world)); var cursor = hit.GetPoint(-hit.origin.y / hit.direction.y);
            battle.PlaceRobot(melee, cursor);
            yield return Seconds(.6);
            var view = Private<System.Collections.Generic.Dictionary<int, DefenseActorView>>(battle, "robotViews")[sim.Robots.Last().Id];
            var viewBox = ModelBox(view.gameObject);
            Debug.Log($"[Req1201] placed at {sim.Robots.Last().Position.X:0.00},{sim.Robots.Last().Position.Y:0.00}: model box centre {viewBox.center.x:0.00},{viewBox.center.z:0.00}, " +
                $"off the hologram's by {Vector2.Distance(new Vector2(viewBox.center.x, viewBox.center.z), new Vector2(holoBox.center.x, holoBox.center.z)):0.000}");
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });

            // The pause/speed buttons while a wave is fought, paused (계속), at the home view; and under 4-1's long goal.
            foreach (var (stage, wave) in new[] { (2, 1), (4, 1) })
            {
                yield return Ready(stage, wave);
                Deploy(); DevTest.Battle.StartBattle();
                yield return Seconds(1.5);
                DevTest.Battle.TogglePause();
                yield return Seconds(.8);
                var waveView = Object.FindFirstObjectByType<WaveView>();
                var combat = Private<RectTransform>(waveView, "combat");
                var goal = Object.FindFirstObjectByType<TargetView>();
                var header = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).First(r => r.name == "Header" && r.GetComponentInParent<HeaderView>());
                var info = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Info" && r.GetComponentInParent<HeaderView>());
                var panel = waveView.NextWave.First(r => r.name == "UpcomingTab");
                Debug.Log($"[Req1201] {stage}-{wave} next-wave tab {R(panel)} (dropped {waveView.NextWaveDrop:0}), overlaps: goal {(goal && goal.Shown ? Overlap(panel, goal.Bar) : "-")}, header {Overlap(panel, header)}");
                Debug.Log($"[Req1201] {stage}-{wave} buttons {R(combat)} (dropped {waveView.CombatDrop:0}), header {R(header)}, i {(info ? R(info) : "-")}, goal \"{DevTest.Sim.Lesson?.goal}\" {(goal && goal.Shown ? R(goal.Bar) : "-")}; " +
                    $"overlaps: header {Overlap(combat, header)}, i {(info ? Overlap(combat, info) : "-")}, goal {(goal && goal.Shown ? Overlap(combat, goal.Bar) : "-")}");
                foreach (var g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None).Where(g => g.isActiveAndEnabled && g.GetComponentInParent<Canvas>() && ScreenRect(g.rectTransform).xMin > 1450 && ScreenRect(g.rectTransform).yMax > 780 && ScreenRect(g.rectTransform).yMin < 1080))
                    Debug.Log($"[Req1201] {stage}-{wave} top right: {UiPath(g.transform)} {R(g.rectTransform)}");
                yield return Shot($"wave_buttons_{stage}-{wave}");
            }

            ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }
        static Bounds ModelBox(GameObject root)
        {
            var parts = root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) && !r.GetComponentInParent<Canvas>() && r.name != "Hold zone").ToArray();
            var box = parts[0].bounds; foreach (var r in parts) box.Encapsulate(r.bounds);
            return box;
        }
        // The model's lowest third (the ground disc left out) as x/z in the root's own axes: its centre against the root.
        static Vector2 Feet(Transform root)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.name == "Base") continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skinned) { mesh = new Mesh(); skinned.BakeMesh(mesh, true); }
                else if (r.GetComponent<MeshFilter>() is MeshFilter filter) mesh = filter.sharedMesh;
                if (mesh && mesh.isReadable) points.AddRange(mesh.vertices.Select(v => r.transform.TransformPoint(v)));
            }
            if (points.Count == 0) return new Vector2(float.NaN, float.NaN);
            float bottom = points.Min(p => p.y), top = points.Max(p => p.y);
            var low = points.Where(p => p.y < bottom + (top - bottom) / 3).Select(p => Quaternion.Inverse(root.rotation) * (p - root.position)).ToArray();
            return new Vector2((low.Min(p => p.x) + low.Max(p => p.x)) / 2, (low.Min(p => p.z) + low.Max(p => p.z)) / 2);
        }
        static Rect ScreenRect(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
        static string Overlap(RectTransform a, RectTransform b) { var x = ScreenRect(a); var y = ScreenRect(b); return x.Overlaps(y) ? "OVERLAP" : "clear"; }
        static string UiPath(Transform t) => t.parent && !t.GetComponent<Canvas>() ? UiPath(t.parent) + "/" + t.name : t.name;
    }
}
