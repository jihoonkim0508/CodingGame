using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The orbit round the map's centre (2026-12-03, as 3ds Max's orbit, on the right button only) on 2-1, driven by a fake mouse and
    // keyboard: a right drag across turns the yaw, up and down the pitch (kept in 15..85), and the map's centre keeps its screen
    // spot; a middle drag, Alt held or not, pans and turns nothing; a plain right click while
    // placing still cancels; on stages 1, 2 and 4 the pivot is the map model's x-z centre. Logged as "[Orbit]"; the run fails on
    // any of them. TestResults/Editor/right-rotate/rotate.mp4 and stage<N>.mp4 (1920x1080) for the GIFs. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunRightRotate -logFile rotate.log
    public static partial class ScreenTour
    {
        public static void RunRightRotate() => Start("TestResults/Editor/right-rotate", RightRotate());

        static IEnumerator RightRotate()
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
            float Yaw() => View.transform.eulerAngles.y;
            float Pitch() => Mathf.Asin(-View.transform.forward.y) * Mathf.Rad2Deg;
            var area = (Bounds)typeof(DefenseSelectionCamera).GetField("area", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Object.FindAnyObjectByType<DefenseSelectionCamera>());
            Vector2 Origin() => ScreenOf(Pivot()); // the pivot: the map's centre
            var mid = new Vector2(1500, 300); // off the HUD and off the selected robot's buttons (the screen's middle has them)
            bool ok = true;
            void Check(string what, bool pass, string detail) { ok &= pass; Debug.Log($"[Orbit] {what}: {detail} {(pass ? "OK" : "FAIL")}"); }
            Debug.Log($"[Orbit] 2-1 pan area {area}, origin on screen {Origin()}, yaw {Yaw():0.0}, pitch {Pitch():0.0}");

            Begin("rotate");
            yield return Seconds(.6);
            // 1. Right drag across: yaw (the right button only turns the view).
            float y0 = Yaw(), p0 = Pitch(); var o0 = Origin();
            yield return Drag(MouseButton.Right, false, mid, new Vector2(420, 0), 2.2);
            yield return Seconds(.4);
            Check("right across", Mathf.Abs(Mathf.DeltaAngle(y0, Yaw())) > 20 && Mathf.Abs(Pitch() - p0) < .5f && Vector2.Distance(o0, Origin()) < 3,
                $"yaw {y0:0.0} -> {Yaw():0.0}, pitch {p0:0.0} -> {Pitch():0.0}, origin {o0} -> {Origin()}");
            // 2. Right drag up and down: pitch, clamped.
            p0 = Pitch(); o0 = Origin();
            yield return Drag(MouseButton.Right, false, mid, new Vector2(0, 90), 1.2);
            yield return Seconds(.3);
            Check("right up", Pitch() < p0 - 10 && Vector2.Distance(o0, Origin()) < 3, $"pitch {p0:0.0} -> {Pitch():0.0}, origin {o0} -> {Origin()}");
            yield return Drag(MouseButton.Right, false, new Vector2(1500, 200), new Vector2(0, 700), 1.2);
            yield return Seconds(.3);
            Check("right far up", Mathf.Abs(Pitch() - 15) < .5f && View.transform.position.y > 0, $"pitch {Pitch():0.0}, camera height {View.transform.position.y:0.0}");
            yield return Drag(MouseButton.Right, false, new Vector2(1500, 900), new Vector2(0, -700), 1.6);
            yield return Seconds(.3);
            Check("right far down", Mathf.Abs(Pitch() - 85) < .5f, $"pitch {Pitch():0.0}");
            yield return Drag(MouseButton.Right, false, mid, new Vector2(-120, 110), 1.4);
            yield return Seconds(.4);
            // 3. Middle drag, Alt held: pans, turns nothing (no orbit on the middle button).
            y0 = Yaw(); p0 = Pitch(); var at0 = View.transform.position;
            yield return Drag(MouseButton.Middle, true, mid, new Vector2(-200, 80), 1.2);
            yield return Seconds(.4);
            Check("alt+middle pans", Mathf.Abs(Mathf.DeltaAngle(y0, Yaw())) < .01f && Mathf.Abs(Pitch() - p0) < .01f && Vector3.Distance(at0, View.transform.position) > .5f,
                $"yaw {y0:0.0} -> {Yaw():0.0}, pitch {p0:0.0} -> {Pitch():0.0}, moved {Vector3.Distance(at0, View.transform.position):0.00}");
            // 4. Right drag: the same orbit.
            y0 = Yaw(); p0 = Pitch(); o0 = Origin();
            yield return Drag(MouseButton.Right, false, mid, new Vector2(-300, -60), 1.8);
            yield return Seconds(.6);
            Check("right drag", Mathf.Abs(Mathf.DeltaAngle(y0, Yaw())) > 20 && Pitch() > p0 + 5 && Vector2.Distance(o0, Origin()) < 3,
                $"yaw {y0:0.0} -> {Yaw():0.0}, pitch {p0:0.0} -> {Pitch():0.0}, origin {o0} -> {Origin()}");
            End();
            yield return Shot("turned");

            // 5. A plain right click while placing a robot cancels it and turns nothing.
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            if (battle.Simulation.RobotAvailable(RobotRole.Melee) < 1) battle.Simulation.GrantRobot(RobotRole.Melee, 1);
            battle.ChooseRobot(melee);
            yield return Seconds(.3);
            var placingProp = typeof(DefenseBattle).GetProperty("Placing", BindingFlags.NonPublic | BindingFlags.Instance);
            bool placing = (bool)placingProp.GetValue(battle);
            y0 = Yaw(); p0 = Pitch();
            yield return Drag(MouseButton.Right, false, mid, Vector2.zero, .15);
            bool still = (bool)placingProp.GetValue(battle);
            Check("right click while placing", placing && !still && Mathf.Abs(Mathf.DeltaAngle(y0, Yaw())) < .01f && Mathf.Abs(Pitch() - p0) < .01f,
                $"placing {placing} -> {still}, status \"{battle.StatusMessage}\"");

            // 6. Every map (stage 1's, the workshop of 2, 3 and 5, stage 4's): its own DeploymentArea lies on its tile models (the
            // scene's one shared box was the workshop's, off stage 1's and 4's), and its centre keeps its screen spot through a turn.
            foreach (int stage in new[] { 1, 2, 4 })
            {
                yield return Ready(stage, 1);
                var map = Object.FindObjectsByType<CodingGame.Art.MapPainter.ModularMapRoot>(FindObjectsSortMode.None).First(m => m.isActiveAndEnabled);
                var tiles = new[] { map.floorGroup, map.roadGroup }.Where(g => g).SelectMany(g => g.GetComponentsInChildren<MeshRenderer>()).Select(r => r.bounds).ToArray();
                var model = tiles[0]; foreach (var b in tiles) model.Encapsulate(b);
                Check($"stage {stage} area", Mathf.Abs(Pivot().x - model.center.x) < .05f && Mathf.Abs(Pivot().z - model.center.z) < .05f &&
                    Mathf.Abs(Area().size.x - model.size.x) < .05f && Mathf.Abs(Area().size.z - model.size.z) < .05f,
                    $"DeploymentArea centre ({Pivot().x:0.00}, {Pivot().z:0.00}) size ({Area().size.x:0.0}, {Area().size.z:0.0}), the map model ({model.center.x:0.00}, {model.center.z:0.00}) size ({model.size.x:0.0}, {model.size.z:0.0})");
                Begin($"stage{stage}");
                yield return Seconds(.4);
                o0 = Origin(); y0 = Yaw();
                yield return Drag(MouseButton.Right, false, mid, new Vector2(-900, 0), 4);
                yield return Seconds(.4);
                End();
                Check($"stage {stage} turn", Mathf.Abs(Mathf.DeltaAngle(y0, Yaw())) > 20 && Vector2.Distance(o0, Origin()) < 3, $"yaw {y0:0.0} -> {Yaw():0.0}, centre on screen {o0} -> {Origin()}");
            }

            if (!ok) failed = true;
            ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }

        static Bounds Area() => (Bounds)typeof(DefenseSelectionCamera).GetField("area", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(PlayerCamera);
        static Vector3 Pivot() => new Vector3(Area().center.x, 0, Area().center.z);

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
