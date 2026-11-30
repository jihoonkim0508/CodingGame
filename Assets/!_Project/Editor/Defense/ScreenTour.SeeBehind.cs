using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // 소품 뒤 로봇 위로 그리기 (2026-11-30, DefenseSeeBehind): each scene shot before (DefenseSeeBehind off, the hologram's and
    // the bars' depth test back on: develop's look) and after, and the frame time both ways at 2-1's home view and zoomed in.
    //  - hologram: 1-1, a melee robot being placed on the free spot the board hides most (the 소품 가림 probe: 66%), at .6;
    //  - board: 1-1, the melee robot placed there;
    //  - home: 2-1 (the workshop map) at the home view, robots on the spots the lamp, a plant and a mug hide most (books,
    //    speakers and the board leave no such spot);
    //  - lamp: zoomed to .5 on the robot behind the lamp;
    //  - bars_check: a check, not a scene: the board moved over that robot's '코드 없음' tag and bar.
    // TestResults/Editor/seebehind/NN_<scene>_<before|after>.png, 1920x1080, and "[SeeBehind] frames ..." in the log.
    // Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunSeeBehind -logFile seebehind.log
    public static partial class ScreenTour
    {
        public static void RunSeeBehind() => Start("TestResults/Editor/seebehind", SeeBehindTour());
        static readonly Vector2 BehindBoard = new Vector2(5.29f, 6.59f); // Docs/소품_가림_해결_방법.md: 1-1's worst spot

        static IEnumerator SeeBehindTour()
        {
            bool async = UnityEditor.ShaderUtil.allowAsyncCompilation; UnityEditor.ShaderUtil.allowAsyncCompilation = false; // no cyan stand-ins
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });

            yield return Ready(1, 1);
            var battle = DevTest.Battle;
            DevTest.GrantAll();
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            var spot = new Vector3(BehindBoard.x, 0, BehindBoard.y);
            yield return Frame(spot + Vector3.up * 1.2f, .6f); // the board stands on the map's far edge: closer, the pan stops with its tag under the top bar
            battle.ChooseRobot(melee);
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = ScreenOf(spot) });
            yield return Seconds(.6);
            yield return BeforeAfter("hologram");
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });
            if (!battle.PlaceRobot(melee, spot)) Debug.LogWarning($"[SeeBehind] no robot behind the board: {battle.StatusMessage}");
            Unselect(battle);
            yield return Seconds(.6);
            yield return BeforeAfter("board");

            yield return Ready(2, 1);
            battle = DevTest.Battle;
            DevTest.GrantAll();
            var sim = battle.Simulation;
            var map = battle.CoreModel.GetComponentInParent<CodingGame.Art.MapPainter.ModularMapRoot>();
            var props = map.GetComponentsInChildren<Transform>().Where(t => t.parent && t.parent.parent == map.transform && t.parent != map.floorGroup && t.parent != map.roadGroup).ToArray();
            // For each prop kind, the free spot (a quarter-unit grid round each prop of that name) a robot-sized box behind it is
            // hidden most at the home view: the share of 12 rays to the box that pass the prop's parts' boxes first.
            var eye = View.transform.position;
            float Hidden(Renderer[] prop, Vector3 at) => (from up in new[] { .3f, .9f, 1.5f, 2.1f } from s in new[] { -.3f, 0, .3f }
                let p = at + Vector3.up * up + View.transform.right * s let ray = new Ray(eye, p - eye)
                select prop.Any(r => r.bounds.IntersectRay(ray, out float d) && d < (p - eye).magnitude) ? 1f : 0f).Sum() / 12;
            var placed = new List<(string prop, RobotState bot)>();
            // The first prop kind in each list with a spot behind it.
            foreach (var (names, role) in new[] { ("Books Speaker Board", RobotRole.Ranged), ("Lamp", RobotRole.Melee), ("Plant", RobotRole.Tank), ("Mug", RobotRole.Utility) })
            {
                var index = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == role);
                var stats = battle.RobotDefinition(index).stats;
                (Vector3 at, float hidden, string name) best = default;
                foreach (var name in names.Split(' '))
                {
                    foreach (var prop in props.Where(p => p.name == name))
                    {
                        var parts = prop.GetComponentsInChildren<Renderer>(); var c = parts[0].bounds.center;
                        for (int i = -12; i <= 12; i++)
                            for (int j = -12; j <= 12; j++)
                            {
                                var at = new Vector3(c.x + i * .25f, 0, c.z + j * .25f);
                                if (sim.PlacementError(stats, new System.Numerics.Vector2(at.x, at.z)) != null) continue;
                                float hidden = Hidden(parts, at); if (hidden > best.hidden) best = (at, hidden, name);
                            }
                    }
                    if (best.hidden > 0) break;
                }
                if (best.hidden <= 0 || !battle.PlaceRobot(index, best.at)) { Debug.Log($"[SeeBehind] no spot behind {names}"); continue; }
                placed.Add((best.name, sim.Robots.Last()));
                Debug.Log($"[SeeBehind] {role} behind {best.name} at {best.at}: {best.hidden:P0} of its rays pass the prop at the home view");
            }
            Unselect(battle);
            yield return Seconds(.6);
            yield return BeforeAfter("home");
            yield return FrameTimes("2-1 home");
            var lamp = placed.FirstOrDefault(p => p.prop == "Lamp").bot;
            if (lamp != null)
            {
                yield return Frame(new Vector3(lamp.Position.X, 1.2f, lamp.Position.Y), .5f);
                yield return BeforeAfter("lamp");
                yield return FrameTimes("2-1 lamp zoomed");
                // A check, not a scene: the map's board moved between the camera and the robot's '코드 없음' tag, which no prop
                // where it stands is tall enough to hide.
                var tag = battle.RobotView(lamp.Id).GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Status tag").bounds.center;
                var board = props.First(p => p.name == "Board"); var boardBox = board.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                var was = board.position;
                board.position += tag - (tag - View.transform.position).normalized * 2.5f - boardBox.center;
                yield return Seconds(.3);
                yield return BeforeAfter("bars_check");
                board.position = was;
            }

            UnityEditor.ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }
        static void Unselect(DefenseBattle battle)
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(DefenseBattle).GetField("selected", flags).SetValue(battle, 0);
            ((DefenseRangeRing)typeof(DefenseBattle).GetField("rangeRing", flags).GetValue(battle)).Hide();
        }

        // The same frame without and with DefenseSeeBehind: off also gives the hologram back its depth test and the bars and
        // tags their old materials (Sprites/Default, the font's own), as develop draws them.
        static IEnumerator BeforeAfter(string scene)
        {
            SeeBehind(false);
            yield return Seconds(.5);
            yield return Shot(scene + "_before");
            SeeBehind(true);
            yield return Seconds(.1);
            Debug.Log($"[SeeBehind] {scene} 0.1 s after it is on: {Fades()}");
            yield return Seconds(.5);
            Debug.Log($"[SeeBehind] {scene}: {Fades()}");
            yield return Shot(scene + "_after");
        }
        // Each robot's fade (DefenseSeeBehind's private units) and the circles the props get.
        static string Fades()
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var see = Object.FindFirstObjectByType<DefenseSeeBehind>();
            var units = (IDictionary)typeof(DefenseSeeBehind).GetField("robots", flags).GetValue(see);
            var robots = string.Join(", ", units.Keys.Cast<DefenseActorView>().Select(v => $"{v.name} {units[v].GetType().GetField("fade").GetValue(units[v]):0.00} " +
                $"box {units[v].GetType().GetField("box").GetValue(units[v])}"));
            return $"{robots}; {Shader.GetGlobalFloat("_SeeCount")} circles";
        }
        static Material oldBars;
        static readonly Dictionary<Object, Material> onTop = new Dictionary<Object, Material>(); // a bar or tag text: its on-top material
        static void SeeBehind(bool on)
        {
            var battle = DevTest.Battle;
            Object.FindFirstObjectByType<DefenseSeeBehind>().enabled = on;
            var hologram = typeof(DefenseBattle).GetField("hologram", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(battle);
            if (hologram.GetType().GetProperty("Shown").GetValue(hologram) is Transform shown && shown)
                foreach (var m in shown.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)) m.SetFloat("_ZTest", on ? 8 : 4);
            if (!oldBars) oldBars = new Material(Shader.Find("Sprites/Default")) { name = "World bars (develop)", hideFlags = HideFlags.HideAndDontSave };
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name == "Health bar" || r.name == "Guard bar" || r.name == "Status tag"))
            {
                if (!on && !onTop.ContainsKey(r)) { onTop[r] = r.sharedMaterial; r.sharedMaterial = oldBars; }
                if (on && onTop.TryGetValue(r, out var bar)) { r.sharedMaterial = bar; onTop.Remove(r); }
                foreach (var text in r.GetComponentsInChildren<TMPro.TextMeshPro>())
                {
                    if (!on && !onTop.ContainsKey(text)) { onTop[text] = text.fontSharedMaterial; text.fontSharedMaterial = text.font.material; }
                    if (on && onTop.TryGetValue(text, out var was)) { text.fontSharedMaterial = was; onTop.Remove(text); }
                }
            }
        }

        // The frame time with DefenseSeeBehind off and on, three rounds of 240 frames each way (the median of each side).
        static IEnumerator FrameTimes(string scene)
        {
            var timings = new FrameTiming[1];
            var cpu = new[] { new List<double>(), new List<double>() }; var gpu = new[] { new List<double>(), new List<double>() };
            for (int round = 0; round < 6; round++)
            {
                bool on = round % 2 == 1; SeeBehind(on);
                for (int frame = 0; frame < 260; frame++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (frame >= 20 && FrameTimingManager.GetLatestTimings(1, timings) > 0)
                    { cpu[on ? 1 : 0].Add(timings[0].cpuFrameTime); gpu[on ? 1 : 0].Add(timings[0].gpuFrameTime); }
                    yield return null;
                }
            }
            SeeBehind(true);
            double Median(List<double> v) => v.Count == 0 ? double.NaN : v.OrderBy(x => x).ElementAt(v.Count / 2);
            Debug.Log($"[SeeBehind] frames {scene}: off cpu {Median(cpu[0]):0.000} ms gpu {Median(gpu[0]):0.000} ms ({cpu[0].Count} frames), " +
                $"on cpu {Median(cpu[1]):0.000} ms gpu {Median(gpu[1]):0.000} ms ({cpu[1].Count} frames), circles {Shader.GetGlobalFloat("_SeeCount")}");
        }
    }
}
