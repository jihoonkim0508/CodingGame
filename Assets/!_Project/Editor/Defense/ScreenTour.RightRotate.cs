using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The right-button turn (2026-12-03) on 2-1, driven by a fake mouse: a drag from a map object turns the view round it
    // (the yaw before and after, and the pointed point's screen spot, which should not move), a drag from the void does
    // nothing, and a plain right click while placing still cancels. Logged as "[RightRotate]"; the run fails on any of the
    // three. TestResults/Editor/right-rotate/rotate.mp4 (1920x1080) for the GIF. Batchmode without -nographics:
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
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 540) });

            yield return Ready(2, 1);
            Deploy();
            yield return Seconds(.5);
            var battle = DevTest.Battle;
            var pick = typeof(DefenseBattle).GetMethod("PivotUnder", BindingFlags.NonPublic | BindingFlags.Instance);
            Vector3? PivotAt(Vector2 at) => (Vector3?)pick.Invoke(battle, new object[] { at });
            bool OnUI(Vector2 at)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
                return hits.Count > 0;
            }
            float Yaw() => View.transform.eulerAngles.y;

            // 1. From a map object: the core's model, a little off the screen's middle.
            var core = battle.CoreModel.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Vector2 on = ScreenOf(core.center);
            var pivot = PivotAt(on);
            float before = Yaw();
            Begin("rotate");
            yield return Seconds(.6);
            yield return RightDrag(on, new Vector2(420, 0), 2.4);
            yield return Seconds(.4);
            yield return RightDrag(on, new Vector2(-260, 0), 1.6);
            yield return Seconds(.6);
            End();
            float after = Yaw();
            Vector2 spotAfter = pivot is Vector3 p ? ScreenOf(p) : Vector2.zero;
            float turned = Mathf.DeltaAngle(before, after), drift = Vector2.Distance(on, spotAfter);
            bool turnOk = pivot != null && Mathf.Abs(turned) > 20 && drift < 3;
            Debug.Log($"[RightRotate] object: pressed at {on} on {(pivot?.ToString() ?? "nothing")}, yaw {before:0.0} -> {after:0.0} ({turned:0.0}), " +
                $"pivot on screen {on} -> {spotAfter} (drift {drift:0.0} px) {(turnOk ? "OK" : "FAIL")}");
            yield return Shot("turned");

            // 2. From the void: a screen point with nothing under it and no UI.
            Vector2? empty = null;
            for (int y = 1060; y > 0 && empty == null; y -= 40)
                for (int x = 20; x < 1920 && empty == null; x += 40)
                    if (PivotAt(new Vector2(x, y)) == null && !OnUI(new Vector2(x, y))) empty = new Vector2(x, y);
            before = Yaw();
            if (empty is Vector2 v) yield return RightDrag(v, new Vector2(400, 0), 1);
            after = Yaw();
            bool voidOk = empty != null && Mathf.Abs(Mathf.DeltaAngle(before, after)) < .01f;
            Debug.Log($"[RightRotate] void: pressed at {(empty?.ToString() ?? "no empty spot found")}, yaw {before:0.0} -> {after:0.0} {(voidOk ? "OK" : "FAIL")}");

            // 3. A plain right click while placing a robot cancels it and turns nothing.
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            if (battle.Simulation.RobotAvailable(RobotRole.Melee) < 1) battle.Simulation.GrantRobot(RobotRole.Melee, 1);
            battle.ChooseRobot(melee);
            yield return Seconds(.3);
            bool placing = (bool)typeof(DefenseBattle).GetProperty("Placing", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(battle);
            before = Yaw();
            yield return RightDrag(on, Vector2.zero, .15);
            after = Yaw();
            bool stillPlacing = (bool)typeof(DefenseBattle).GetProperty("Placing", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(battle);
            bool clickOk = placing && !stillPlacing && Mathf.Abs(Mathf.DeltaAngle(before, after)) < .01f;
            Debug.Log($"[RightRotate] click while placing: placing {placing} -> {stillPlacing}, yaw {before:0.0} -> {after:0.0}, status \"{battle.StatusMessage}\" {(clickOk ? "OK" : "FAIL")}");

            if (!turnOk || !voidOk || !clickOk) failed = true;
            ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }

        // The right button pressed at `from`, moved by `by` over `seconds`, released.
        static IEnumerator RightDrag(Vector2 from, Vector2 by, double seconds)
        {
            MouseState State(Vector2 at, bool down) => new MouseState { position = at }.WithButton(MouseButton.Right, down);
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
            yield return Seconds(.1);
        }
    }
}
