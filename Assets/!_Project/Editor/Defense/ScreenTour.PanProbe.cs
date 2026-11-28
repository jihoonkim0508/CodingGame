using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // Where the main thread's time goes while the battle camera pans (2026-11-28, '화면이동할 때 렉'): 2-1's wave zoomed in, the
    // camera still, then a middle-button drag swinging left and right, then D and A held in turn, then still again, each 4 s,
    // with the profiler on (play mode only). Every profiler frame's PlayerLoop is summed by sample name per phase, so the report
    // says per frame what each system costs while still and while panning, the samples that grew the most first; and per drawn
    // frame how far the dragged ground, the enemy bars and the HUD's Play buttons are from where they belong on screen.
    // Found 2026-11-28: panning costs the main thread nothing measurable (PlayerLoop 4.34 ms still, 4.44 dragging); the lag
    // was the drag's smoothing (ground up to 91 px behind the cursor) and screen UI placed before the camera moved.
    // Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunPanProbe -logFile pan.log
    // Writes TestResults/Editor/pan_probe/report.txt.
    public static partial class ScreenTour
    {
        public static void RunPanProbe() => Start("TestResults/Editor/pan_probe", PanProbe());

        sealed class Phase
        {
            public string name; public int frames; public float frameMs, loopMs, gcBytes;
            public readonly List<float> loops = new List<float>(), deltas = new List<float>(), slip = new List<float>(), barLag = new List<float>(), hudLag = new List<float>();
            public readonly Dictionary<string, (float total, float self, float calls, float gc)> samples = new Dictionary<string, (float, float, float, float)>();
        }
        static int probeNext;

        // Adds every finished profiler frame since the last call to phase (null: skipped).
        static void Collect(Phase phase)
        {
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            if (last < 0) return;
            if (probeNext < first) probeNext = first;
            for (; probeNext <= last; probeNext++)
            {
                if (phase == null) continue;
                using var h = ProfilerDriver.GetHierarchyFrameDataView(probeNext, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false);
                if (!h.valid) continue;
                var top = new List<int>(); h.GetItemChildren(h.GetRootItemID(), top);
                int loop = top.FirstOrDefault(k => h.GetItemName(k) == "PlayerLoop");
                if (loop == 0) continue;
                var frame = new Dictionary<string, (float total, float self, float calls, float gc)>();
                Sum(h, loop, frame);
                // Without the probe's own sampling (Sampler below).
                var own = frame.Where(x => x.Key.Contains("::Sampler.")).Select(x => x.Value).DefaultIfEmpty().Aggregate((a, b) => (a.total + b.total, 0, 0, a.gc + b.gc));
                float loopMs = h.GetItemColumnDataAsSingle(loop, HierarchyFrameDataView.columnTotalTime) - own.total;
                phase.frames++; phase.frameMs += h.frameTimeMs; phase.loopMs += loopMs; phase.loops.Add(loopMs);
                phase.gcBytes += h.GetItemColumnDataAsSingle(loop, HierarchyFrameDataView.columnGcMemory) - own.gc;
                foreach (var x in frame)
                {
                    phase.samples.TryGetValue(x.Key, out var v);
                    phase.samples[x.Key] = (v.total + x.Value.total, v.self + x.Value.self, v.calls + x.Value.calls, v.gc + x.Value.gc);
                }
            }
        }
        static void Sum(HierarchyFrameDataView h, int id, Dictionary<string, (float total, float self, float calls, float gc)> into)
        {
            var kids = new List<int>(); h.GetItemChildren(id, kids);
            foreach (var k in kids)
            {
                var name = h.GetItemName(k);
                into.TryGetValue(name, out var v);
                into[name] = (v.total + h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnTotalTime), v.self + h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnSelfTime),
                    v.calls + h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnCalls), v.gc + h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnGcMemory));
                Sum(h, k, into);
            }
        }
        // What the player sees at the end of each frame, as drawn: how far the ground grabbed by a drag is from the cursor, and how
        // far each enemy's health bar is from where its anchor is drawn (the UI bars, placed from the camera's pose before it
        // moved, trailed their enemies by that frame's pan: mean 4.7 px dragging, 9.9 px on the keys, up to 19 px).
        sealed class Sampler : MonoBehaviour
        {
            public Phase phase; public Vector3? grabbed;
            IEnumerator Start()
            {
                var end = new WaitForEndOfFrame();
                while (true)
                {
                    yield return end;
                    if (phase == null) continue;
                    if (!battle) battle = DevTest.Battle;
                    var view = battle.BattleCamera;
                    phase.deltas.Add(Time.unscaledDeltaTime * 1000);
                    if (grabbed is Vector3 g && Mouse.current != null)
                        phase.slip.Add(Vector2.Distance(view.WorldToScreenPoint(g), Mouse.current.position.ReadValue()));
                    // Each shown enemy bar's bottom middle against its enemy's bar anchor.
                    foreach (var enemy in battle.Simulation.Enemies)
                    {
                        var actor = battle.EnemyView(enemy.Id); var bar = actor && actor.ShowsHealth ? actor.transform.Find("Health bar") : null;
                        if (bar) phase.barLag.Add(Vector2.Distance(view.WorldToScreenPoint(bar.position), view.WorldToScreenPoint(actor.HealthAnchor)));
                    }
                    // The HUD's Play buttons under the robots (placed from the battle's Update): each one's offset from its
                    // robot's foot on screen, against the offset while the camera stood still.
                    hud ??= Object.FindFirstObjectByType<DefensePlayerHUD>();
                    var buttons = (System.Collections.IList)typeof(DefensePlayerHUD).GetField("playButtons", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hud);
                    var robots = TutorialWatcher.OrderedRobots(battle.Simulation).Where(r => r.Program != null && !r.Program.IsEmpty && r.Program.Fault == null).ToList();
                    for (int i = 0; i < buttons.Count && i < robots.Count; i++)
                    {
                        var rect = (RectTransform)((UnityEngine.UI.Button)buttons[i].GetType().GetField("Item1").GetValue(buttons[i])).transform;
                        if (!rect.gameObject.activeInHierarchy) continue;
                        var root = rect.GetComponentInParent<Canvas>().rootCanvas;
                        var offset = RectTransformUtility.WorldToScreenPoint(root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera, rect.position) -
                            (Vector2)view.WorldToScreenPoint(new Vector3(robots[i].Position.X, 0, robots[i].Position.Y));
                        if (phase.name.StartsWith("still")) still[i] = offset;
                        else if (still.TryGetValue(i, out var rest)) phase.hudLag.Add(Vector2.Distance(offset, rest));
                    }
                }
            }
            DefenseBattle battle; DefensePlayerHUD hud;
            readonly Dictionary<int, Vector2> still = new Dictionary<int, Vector2>();
        }
        static string Spread(List<float> values, string unit)
        {
            if (values.Count == 0) return "none";
            var sorted = values.OrderBy(x => x).ToList();
            return $"mean {values.Average():0.0} median {sorted[sorted.Count / 2]:0.0} p95 {sorted[(int)(sorted.Count * .95f)]:0.0} max {sorted[sorted.Count - 1]:0.0} {unit} (n {values.Count})";
        }

        static Sampler Sampling => Object.FindFirstObjectByType<Sampler>() ?? new GameObject("Pan probe").AddComponent<Sampler>();
        static IEnumerator Measure(Phase phase, double seconds, System.Action<float> drive = null)
        {
            var sampler = Sampling;
            sampler.phase = phase;
            Collect(null);
            for (double start = UnityEditor.EditorApplication.timeSinceStartup, t; (t = UnityEditor.EditorApplication.timeSinceStartup - start) < seconds;)
            {
                drive?.Invoke((float)t);
                yield return null;
                Collect(phase);
            }
            Collect(phase);
            sampler.phase = null;
        }

        static IEnumerator PanProbe()
        {
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            var centre = new Vector2(960, 540);
            MouseAt(centre);
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1.5);
            var sim = DevTest.Sim;
            Deploy(); DevTest.Battle.StartBattle();
            yield return Until(() => sim.Enemies.Count(e => e.Active) >= 6, 60);
            DefenseSelectionCamera.InputLocked = false;
            yield return Wheel(centre, 4);
            yield return Seconds(1);
            ProfilerDriver.ClearAllFrames(); ProfilerDriver.profileEditor = false; ProfilerDriver.enabled = true;
            yield return Seconds(.5);

            var phases = new[] { new Phase { name = "still" }, new Phase { name = "drag (middle)" }, new Phase { name = "keys (D/A)" }, new Phase { name = "still again" } };
            int enemiesBefore = sim.Enemies.Count(e => e.Active);
            yield return Measure(phases[0], 4);
            MouseAt(centre, MouseButton.Middle); yield return null; yield return null;
            Sampling.grabbed = GroundUnder(centre);
            yield return Measure(phases[1], 4, t => MouseAt(centre + new Vector2(260 * Mathf.Sin(t * 2 * Mathf.PI * .6f), 0), MouseButton.Middle));
            Sampling.grabbed = null;
            MouseAt(centre); yield return Seconds(.5);
            bool right = true; double flip = 0;
            yield return Measure(phases[2], 4, t =>
            {
                if (t < flip) return;
                flip = t + .8; right = !right;
                InputSystem.QueueStateEvent(FakeKeyboard, new KeyboardState(right ? Key.D : Key.A));
            });
            InputSystem.QueueStateEvent(FakeKeyboard, new KeyboardState()); yield return Seconds(.5);
            yield return Measure(phases[3], 4);
            ProfilerDriver.enabled = false;
            DefenseSelectionCamera.InputLocked = true;
            if (settings) InputSystem.settings = settings;

            var s = new StringBuilder();
            s.AppendLine($"2-1 wave, zoom {PlayerCamera.Zoom:0.00}, enemies {enemiesBefore} -> {sim.Enemies.Count(e => e.Active)}, robots {sim.Robots.Count}, screen {Screen.width}x{Screen.height}");
            foreach (var p in phases)
            {
                var sorted = p.loops.OrderBy(x => x).ToList();
                float n = Mathf.Max(1, p.frames);
                s.AppendLine($"{p.name}: {p.frames} frames, frame {p.frameMs / n:0.00} ms, PlayerLoop mean {p.loopMs / n:0.00} ms median {(sorted.Count > 0 ? sorted[sorted.Count / 2] : 0):0.00} p95 {(sorted.Count > 0 ? sorted[(int)(sorted.Count * .95f)] : 0):0.00}, GC {p.gcBytes / n / 1024:0.0} KB/frame");
                s.AppendLine($"  frame time (unscaled delta) {Spread(p.deltas, "ms")}, over 16.7 ms {p.deltas.Count(x => x > 16.7f)}, over 33 ms {p.deltas.Count(x => x > 33)}");
                s.AppendLine($"  grabbed ground from the cursor {Spread(p.slip, "px")}");
                s.AppendLine($"  enemy bar from its enemy {Spread(p.barLag, "px")}");
                s.AppendLine($"  Play button off its place under its robot {Spread(p.hudLag, "px")}");
            }
            var still = phases[0]; float ns = Mathf.Max(1, still.frames);
            foreach (var pan in new[] { phases[1], phases[2] })
            {
                float np = Mathf.Max(1, pan.frames);
                s.AppendLine().AppendLine($"--- {pan.name} vs still, per frame: total ms (self ms, calls, GC bytes), largest growth first");
                foreach (var name in pan.samples.Keys.Union(still.samples.Keys)
                    .Select(k => (k, grow: (pan.samples.TryGetValue(k, out var a) ? a.total / np : 0) - (still.samples.TryGetValue(k, out var b) ? b.total / ns : 0)))
                    .OrderByDescending(x => x.grow).Take(40).Select(x => x.k))
                {
                    pan.samples.TryGetValue(name, out var a); still.samples.TryGetValue(name, out var b);
                    s.AppendLine($"{name}: still {b.total / ns:0.000} ({b.self / ns:0.000}, x{b.calls / ns:0.0}, {b.gc / ns:0}B) -> pan {a.total / np:0.000} ({a.self / np:0.000}, x{a.calls / np:0.0}, {a.gc / np:0}B)");
                }
            }
            s.AppendLine().AppendLine("--- still, top self time per frame");
            foreach (var x in still.samples.OrderByDescending(x => x.Value.self).Take(30))
                s.AppendLine($"{x.Key}: self {x.Value.self / ns:0.000} total {x.Value.total / ns:0.000} x{x.Value.calls / ns:0.0} GC {x.Value.gc / ns:0}B");
            File.WriteAllText(Path.Combine(folder, "report.txt"), s.ToString());
            Debug.Log("[ScreenTour] pan probe:\n" + s);
        }
    }
}
