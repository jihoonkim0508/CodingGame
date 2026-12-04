using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // No way to turn the battle view (2026-12-03: '우클릭 길게 누르면 맵 회전이 가능한데 이 기능 없애'; the same day's orbit
    // turned it round the map's centre on a right drag) on 2-1, driven by a fake mouse and keyboard: right drags across, up and
    // down leave the view's heading, pitch and place as they were; a middle drag, Alt held or not, still pans and turns
    // nothing; a plain right click while placing still cancels; on stages 1, 2 and 4 the pan area is still the map model's own
    // box and a long right drag moves nothing. Logged as "[NoRotate]"; the run fails on any of them.
    // TestResults/Editor/no-rotate/right-drag.mp4 (1920x1080). Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunNoRotate -logFile norotate.log
    public static partial class ScreenTour
    {
        public static void RunNoRotate() => Start("TestResults/Editor/no-rotate", NoRotate());

        static IEnumerator NoRotate()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = false; // the fake mouse is the input under test
            if (tourKeyboard == null) tourKeyboard = InputSystem.AddDevice<Keyboard>("TourKeyboard");
            tourKeyboard.MakeCurrent();
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 540) });

            yield return Ready(2, 1);
            Deploy();
            yield return Seconds(.5);
            var battle = DevTest.Battle;
            var mid = new Vector2(1500, 300); // off the HUD and off the selected robot's buttons (the screen's middle has them)
            bool ok = true;
            void Check(string what, bool pass, string detail) { ok &= pass; Debug.Log($"[NoRotate] {what}: {detail} {(pass ? "OK" : "FAIL")}"); }
            // The view as it stands: its heading, its pitch and its place.
            (float yaw, float pitch, Vector3 at) Look() => (View.transform.eulerAngles.y, Mathf.Asin(-View.transform.forward.y) * Mathf.Rad2Deg, View.transform.position);
            bool Turned((float yaw, float pitch, Vector3 at) a, (float yaw, float pitch, Vector3 at) b) =>
                Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) > .01f || Mathf.Abs(a.pitch - b.pitch) > .01f;
            float Moved((float yaw, float pitch, Vector3 at) a, (float yaw, float pitch, Vector3 at) b) => Vector3.Distance(a.at, b.at);
            string Detail((float yaw, float pitch, Vector3 at) a, (float yaw, float pitch, Vector3 at) b) =>
                $"yaw {a.yaw:0.00} -> {b.yaw:0.00}, pitch {a.pitch:0.00} -> {b.pitch:0.00}, moved {Moved(a, b):0.000}";
            var start = Look();
            Debug.Log($"[NoRotate] 2-1 pan area {Area()}, yaw {start.yaw:0.0}, pitch {start.pitch:0.0}");

            Begin("right-drag");
            yield return Seconds(.6);
            // 1. Right drags across, up, far up, far down and aslant (the orbit's yaw, pitch and its limits): nothing turns or moves.
            foreach (var (from, by, seconds) in new[] {
                (mid, new Vector2(420, 0), 2.2), (mid, new Vector2(0, 90), 1.2), (new Vector2(1500, 200), new Vector2(0, 700), 1.2),
                (new Vector2(1500, 900), new Vector2(0, -700), 1.6), (mid, new Vector2(-300, -60), 1.8) })
            {
                var before = Look();
                yield return Drag(MouseButton.Right, false, from, by, seconds);
                yield return Seconds(.4);
                var after = Look();
                Check($"right drag by {by}", !Turned(before, after) && Moved(before, after) < .01f, Detail(before, after));
            }
            // 2. Middle drag, Alt up and then held (back the other way, clear of the pan's limits): pans, turns nothing.
            foreach (var (alt, by) in new[] { (false, new Vector2(-200, 80)), (true, new Vector2(200, -80)) })
            {
                var before = Look();
                yield return Drag(MouseButton.Middle, alt, mid, by, 1.2);
                yield return Seconds(.4);
                var after = Look();
                Check(alt ? "alt+middle pans" : "middle pans", !Turned(before, after) && Moved(before, after) > .5f, Detail(before, after));
            }
            End();
            yield return Shot("still");

            // 3. A plain right click while placing a robot cancels it and turns nothing.
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            if (battle.Simulation.RobotAvailable(RobotRole.Melee) < 1) battle.Simulation.GrantRobot(RobotRole.Melee, 1);
            battle.ChooseRobot(melee);
            yield return Seconds(.3);
            var placingProp = typeof(DefenseBattle).GetProperty("Placing", BindingFlags.NonPublic | BindingFlags.Instance);
            bool placing = (bool)placingProp.GetValue(battle);
            var held = Look();
            yield return Drag(MouseButton.Right, false, mid, Vector2.zero, .15);
            bool still = (bool)placingProp.GetValue(battle);
            Check("right click while placing", placing && !still && !Turned(held, Look()) && Moved(held, Look()) < .01f,
                $"placing {placing} -> {still}, status \"{battle.StatusMessage}\", {Detail(held, Look())}");

            // 4. Every map (stage 1's, the workshop of 2, 3 and 5, stage 4's): the pan area is still its own DeploymentArea, on
            // its tile models, and a long right drag across it turns and moves nothing.
            foreach (int stage in new[] { 1, 2, 4 })
            {
                yield return Ready(stage, 1);
                var map = Object.FindObjectsByType<CodingGame.Art.MapPainter.ModularMapRoot>(FindObjectsSortMode.None).First(m => m.isActiveAndEnabled);
                var tiles = new[] { map.floorGroup, map.roadGroup }.Where(g => g).SelectMany(g => g.GetComponentsInChildren<MeshRenderer>()).Select(r => r.bounds).ToArray();
                var model = tiles[0]; foreach (var b in tiles) model.Encapsulate(b);
                var area = Area();
                Check($"stage {stage} area", Mathf.Abs(area.center.x - model.center.x) < .05f && Mathf.Abs(area.center.z - model.center.z) < .05f &&
                    Mathf.Abs(area.size.x - model.size.x) < .05f && Mathf.Abs(area.size.z - model.size.z) < .05f,
                    $"DeploymentArea centre ({area.center.x:0.00}, {area.center.z:0.00}) size ({area.size.x:0.0}, {area.size.z:0.0}), the map model ({model.center.x:0.00}, {model.center.z:0.00}) size ({model.size.x:0.0}, {model.size.z:0.0})");
                yield return Seconds(.4);
                var before = Look();
                yield return Drag(MouseButton.Right, false, mid, new Vector2(-900, 0), 4);
                yield return Seconds(.4);
                var after = Look();
                Check($"stage {stage} right drag", !Turned(before, after) && Moved(before, after) < .01f, Detail(before, after));
            }

            if (!ok) failed = true;
            ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }

        static Bounds Area() => (Bounds)typeof(DefenseSelectionCamera).GetField("area", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(PlayerCamera);

        // A button pressed at `from` (Alt held throughout if alt), moved by `by` over `seconds`, released.
        static IEnumerator Drag(MouseButton button, bool alt, Vector2 from, Vector2 by, double seconds)
        {
            MouseState State(Vector2 at, bool down) => new MouseState { position = at }.WithButton(button, down);
            InputSystem.QueueStateEvent(tourKeyboard, alt ? new KeyboardState(Key.LeftAlt) : new KeyboardState());
            InputSystem.QueueStateEvent(FakeMouse, State(from, false));
            yield return Seconds(.05);
            InputSystem.QueueStateEvent(FakeMouse, State(from, true));
            yield return Seconds(.05);
            for (double t0 = EditorApplication.timeSinceStartup, t = 0; t < 1; t = (EditorApplication.timeSinceStartup - t0) / seconds)
            {
                InputSystem.QueueStateEvent(FakeMouse, State(from + by * (float)t, true));
                yield return null;
            }
            InputSystem.QueueStateEvent(FakeMouse, State(from + by, true));
            yield return Seconds(.05);
            InputSystem.QueueStateEvent(FakeMouse, State(from + by, false));
            InputSystem.QueueStateEvent(tourKeyboard, new KeyboardState());
            yield return Seconds(.1);
        }
    }
}
