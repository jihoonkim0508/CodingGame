using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // Placing and moving a robot by the mouse on 2-1 (2026-12-04, '종종 갑자기 이 창이 뜰 때가 있는데 어떤 경우에서 이 창이 뜨는지
    // 확인하고 뜨면 안 되는 경우 없애줘'), driven by a fake mouse: while placing, a drag from the road pans the map with no
    // '설치 불가능!' toast and the placement stays on; a click on the road still shows it; a click on a free spot places there; a
    // click on a robot selects it. While moving, a click on the robot being moved leaves it where it stood, a drag from the road
    // pans, a click on the road shows the toast, a click on a free spot moves it. Logged as "[PlaceClick]"; the run fails on any.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunPlaceClick -logFile placeclick.log
    public static partial class ScreenTour
    {
        [MenuItem("Tools/Develop/배치 클릭 검사")]
        public static void RunPlaceClick() => Start("TestResults/Editor/placeclick", PlaceClick());

        static IEnumerator PlaceClick()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = false; // the fake mouse is the input under test
            if (tourKeyboard == null) tourKeyboard = InputSystem.AddDevice<Keyboard>("TourKeyboard");
            tourKeyboard.MakeCurrent();
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 540) });

            yield return Ready(2, 1);
            // Every device's input reaches the game view while the check runs (the Editor need not have focus), the one field
            // flipped on the live settings and put back at the end. Swapping in a copy, as the older tours do, left
            // InputSystem.settings a destroyed object after the run until the next domain reload.
            var settings = InputSystem.settings; var behaviour = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            var stats = battle.RobotDefinition(melee).stats;
            string name = battle.RobotDefinition(melee).displayName;
            sim.AddRobots(RobotRole.Melee, 3);
            bool ok = true;
            void Check(string what, bool pass, string detail) { ok &= pass; Debug.Log($"[PlaceClick] {what}: {detail} {(pass ? "OK" : "FAIL")}"); }
            var status = typeof(DefenseBattle).GetProperty("StatusMessage");
            var placingProp = typeof(DefenseBattle).GetProperty("Placing", BindingFlags.NonPublic | BindingFlags.Instance);
            bool Placing() => (bool)placingProp.GetValue(battle);
            int Moving() => Private<int>(battle, "moving");
            void Quiet() => status.SetValue(battle, "");
            // RejectPlacement's line: "<robot> · <error>" (the toast shows "설치 불가능!" over the same error).
            string Rejected() => (battle.StatusMessage ?? "").StartsWith(name + " · ") ? battle.StatusMessage.Substring(name.Length + 3) : null;
            string Said() => $"status \"{battle.StatusMessage}\"";
            Vector3 Eye() => View.transform.position;

            // The road's middle halfway along (refused: only the tank stands there) and the nearest free spots beside it.
            var onRoad = Beside(road, .5f, 0);
            var free = (from side in Enumerable.Range(8, 20) from sign in new[] { 1, -1 } from along in new[] { .5f, .46f, .54f }
                        select Beside(road, along, side * .25f * sign)).Where(s => sim.PlacementError(stats, s) == null).ToArray();
            var spot = free[0];
            var other = free.First(s => Point.Distance(s, spot) > 2.6f && Point.Distance(s, onRoad) < 7);
            Check("2-1 spots", (sim.PlacementError(stats, onRoad) ?? "").Contains("적 경로"),
                $"road {onRoad.X:0.00},{onRoad.Y:0.00} \"{sim.PlacementError(stats, onRoad)}\", free {spot.X:0.00},{spot.Y:0.00} and {other.X:0.00},{other.Y:0.00}");
            yield return Frame(Ground((onRoad + spot) * .5f), .6f);
            Vector2 At(Point p, float height = 0) => ScreenOf(new Vector3(p.X, height, p.Y));
            IEnumerator Click(Vector2 at) => Drag(MouseButton.Left, false, at, Vector2.zero, .15);
            // What a press at a screen point lands on: the top UI element and the robot whose body is there (DefenseBattle.RobotUnder).
            var robotUnder = typeof(DefenseBattle).GetMethod("RobotUnder", BindingFlags.NonPublic | BindingFlags.Instance);
            (string ui, RobotState robot) Under(Vector2 at)
            {
                var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                var events = UnityEngine.EventSystems.EventSystem.current;
                events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = at }, hits);
                return (hits.Count > 0 ? hits[0].gameObject.name : null, (RobotState)robotUnder.Invoke(battle, new object[] { at }));
            }
            string What(Vector2 at) { var (ui, robot) = Under(at); return $"pressed at {at.x:0},{at.y:0} (UI {ui ?? "none"}, robot {(robot != null ? robot.Id.ToString() : "none")})"; }
            // A point on the road's middle the rules refuse, on screen clear of the HUD, of every UI element and of every robot's body.
            Point RoadPoint()
            {
                for (float along = .5f, step = 0; step < .4f; step += .01f)
                    foreach (var a in new[] { along + step, along - step })
                    {
                        var p = Beside(road, a, 0); var at = At(p);
                        if (!(sim.PlacementError(stats, p) ?? "").Contains("적 경로") || at.x < 200 || at.x > 1720 || at.y < 260 || at.y > 820) continue;
                        var (ui, robot) = Under(at);
                        if (ui == null && robot == null) return p;
                    }
                throw new System.InvalidOperationException("no road point clear on screen");
            }

            // 1. Placing: a drag from the road pans, no toast, still placing.
            battle.ChooseRobot(melee); Quiet();
            int count = sim.Robots.Count; var before = Eye();
            var from = At(RoadPoint()); string pressed = What(from);
            yield return Drag(MouseButton.Left, false, from, new Vector2(240, 0), 1);
            yield return Seconds(.3);
            Check("placing, drag from the road", Rejected() == null && Placing() && sim.Robots.Count == count && Vector3.Distance(before, Eye()) > .3f,
                $"placing {Placing()}, robots {count} -> {sim.Robots.Count}, camera moved {Vector3.Distance(before, Eye()):0.00}, {pressed}, {Said()}");

            // 2. Placing: a click on the road still says why (intended).
            Quiet(); from = At(RoadPoint()); pressed = What(from);
            yield return Click(from);
            yield return Seconds(.2);
            Check("placing, click on the road", (Rejected() ?? "").Contains("적 경로") && Placing() && sim.Robots.Count == count,
                $"placing {Placing()}, robots {sim.Robots.Count}, {pressed}, {Said()}");

            // 3. Placing: a click on a free spot places there.
            Quiet(); from = At(spot); pressed = What(from);
            yield return Click(from);
            yield return Seconds(.3);
            var placed = sim.Robots.Count > count ? sim.Robots.Last() : null;
            Check("placing, click on a free spot", placed != null && Point.Distance(placed.Position, spot) < .2f && !Placing() && Rejected() == null,
                $"robots {count} -> {sim.Robots.Count}, at {(placed != null ? $"{placed.Position.X:0.00},{placed.Position.Y:0.00}" : "-")}, placing {Placing()}, {pressed}, {Said()}");
            if (placed == null) { FinishPlaceClick(async, settings, behaviour, false); yield break; }

            // 4. Placing: a click on a robot's body places nothing and keeps placing; the hologram under it shows red and the
            // toast says why (2026-12-05: no robot check while placing). Then the robot is selected for the move below.
            battle.ChooseRobot(melee); Quiet(); count = sim.Robots.Count;
            yield return Click(At(placed.Position));
            yield return Seconds(.3);
            Check("placing, click on a robot", Placing() && sim.Robots.Count == count && Rejected() != null,
                $"placing {Placing()}, robots {sim.Robots.Count}, {Said()}");
            battle.SelectRobot(placed.Id);

            // 5. Moving: a click on the robot itself leaves it where it stood, no toast.
            battle.MoveSelected(); bool moving = Moving() == placed.Id; Quiet();
            var stood = placed.Position;
            yield return Click(At(placed.Position, 1.3f));
            yield return Seconds(.3);
            Check("moving, click on the robot itself", moving && Moving() == 0 && placed.Position == stood && Rejected() == null,
                $"moving {moving} -> {Moving() != 0}, at {placed.Position.X:0.00},{placed.Position.Y:0.00}, {Said()}");

            // 6. Moving: a drag from the road pans, no toast; a click on the road says why; a click on a free spot moves it.
            battle.MoveSelected(); Quiet(); before = Eye();
            from = At(RoadPoint()); pressed = What(from);
            yield return Drag(MouseButton.Left, false, from, new Vector2(-240, 0), 1);
            yield return Seconds(.3);
            Check("moving, drag from the road", Rejected() == null && Moving() == placed.Id && placed.Position == stood && Vector3.Distance(before, Eye()) > .3f,
                $"moving {Moving() != 0}, camera moved {Vector3.Distance(before, Eye()):0.00}, {pressed}, {Said()}");
            Quiet(); from = At(RoadPoint()); pressed = What(from);
            yield return Click(from);
            yield return Seconds(.2);
            Check("moving, click on the road", (Rejected() ?? "").Contains("적 경로") && Moving() == placed.Id && placed.Position == stood,
                $"moving {Moving() != 0}, {pressed}, {Said()}");
            Quiet(); from = At(other); pressed = What(from);
            yield return Click(from);
            yield return Seconds(.3);
            Check("moving, click on a free spot", Moving() == 0 && Point.Distance(placed.Position, other) < .2f && Rejected() == null,
                $"moving {Moving() != 0}, at {placed.Position.X:0.00},{placed.Position.Y:0.00} (wanted {other.X:0.00},{other.Y:0.00}), {pressed}, {Said()}");

            FinishPlaceClick(async, settings, behaviour, ok);
        }
        static void FinishPlaceClick(bool async, InputSettings settings, InputSettings.EditorInputBehaviorInPlayMode behaviour, bool ok)
        {
            Debug.Log("[PlaceClick] " + (ok ? "all OK" : "FAILED"));
            if (!ok) failed = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });
            ShaderUtil.allowAsyncCompilation = async;
            settings.editorInputBehaviorInPlayMode = behaviour;
            DefenseSelectionCamera.InputLocked = false;
        }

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
