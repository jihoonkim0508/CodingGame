using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The battle camera's input (DefenseSelectionCamera, 2026-11-28) with injected mouse and keyboard events in 2-1's ready
    // phase and its wave: WASD, the edge, the wheel, and the drag pan (left from empty ground only, middle off UI), next to the
    // left clicks it must leave alone (placing, a deck card dragged out, a robot pressed, a click on the ground). Batchmode
    // without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunBattleCamera -logFile camera.log
    // One PASS/FAIL/INFO line per check in TestResults/Editor/battle_camera/result.log.
    public static partial class ScreenTour
    {
        public static void RunBattleCamera() => Start("TestResults/Editor/battle_camera", CameraInputChecks());
        static string CameraLog => Path.Combine(folder, "result.log");
        static int cameraFailures;
        static void Expect(bool pass, string what)
        {
            if (!pass) cameraFailures++;
            string line = (pass ? "PASS " : "FAIL ") + what;
            File.AppendAllText(CameraLog, line + "\n"); Debug.Log("[ScreenTour] camera " + line);
        }
        static void Note(string what) { File.AppendAllText(CameraLog, "INFO " + what + "\n"); Debug.Log("[ScreenTour] camera INFO " + what); }

        static Vector3 Eye => View.transform.position;
        static Vector3 GroundUnder(Vector2 screen)
        {
            var ray = View.ScreenPointToRay(screen);
            return ray.GetPoint(-ray.origin.y / ray.direction.y);
        }
        static bool OverUI(Vector2 screen)
        {
            var events = EventSystem.current; var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = screen }, hits);
            return hits.Count > 0;
        }
        static Vector2 RobotScreen(RobotState bot, float height = 1f) => View.WorldToScreenPoint(new Vector3(bot.Position.X, height, bot.Position.Y));
        // A screen point over the ground with no UI and no robot near it (nor near the drag's end); placeable: a robot of that
        // definition may stand there.
        static Vector2 EmptyGround(Vector2 dragBy, int placeable = -1)
        {
            for (float y = .5f; y > .2f; y -= .05f)
            for (float x = .5f; x < .8f; x += .05f)
            foreach (float side in new[] { 1f, -1f })
            {
                var p = new Vector2(Screen.width * (.5f + (x - .5f) * side), Screen.height * y);
                var g = GroundUnder(p);
                if (placeable >= 0 && DevTest.Sim.PlacementError(DevTest.Sim.Setup.ActionProfiles[placeable], new System.Numerics.Vector2(g.x, g.z)) != null) continue;
                if (new[] { p, p + dragBy }.All(q => q.x > 60 && q.y > 60 && q.x < Screen.width - 60 && q.y < Screen.height - 60 && !OverUI(q) &&
                    DevTest.Sim.Robots.All(r => Vector2.Distance(q, RobotScreen(r, 0)) > 150 && Vector2.Distance(q, RobotScreen(r, 2.7f)) > 150))) return p;
            }
            throw new System.Exception("no empty ground on screen");
        }
        static void MouseAt(Vector2 at, MouseButton? button = null)
        {
            var state = new MouseState { position = at };
            InputSystem.QueueStateEvent(FakeMouse, button is MouseButton b ? state.WithButton(b) : state);
        }
        // Press at from, move in steps to to (step called after each, the camera at that point), release there; then whatever
        // smoothing there is settles (after: called once the release is in).
        static IEnumerator Drag(Vector2 from, Vector2 to, MouseButton button, int steps = 8, System.Action<Vector2> step = null, System.Action after = null)
        {
            MouseAt(from); yield return Seconds(.05);
            MouseAt(from, button); yield return Seconds(.05);
            for (int i = 1; i <= steps; i++) { var at = Vector2.Lerp(from, to, i / (float)steps); MouseAt(at, button); yield return Seconds(.03); step?.Invoke(at); }
            MouseAt(to); yield return null; yield return null; after?.Invoke(); yield return Seconds(.6);
        }
        // The ground under the press stays under the cursor at every step, unsmoothed (2026-11-28: '러프 없애봐'), and the camera
        // stops dead on release (the camera's pan clamp allowing).
        static IEnumerator GroundDrag(string what, Vector2 from, Vector2 to, MouseButton button)
        {
            var grabbed = GroundUnder(from); var eye = Eye; float slip = 0; Vector3 released = default;
            yield return Drag(from, to, button, step: at => slip = Mathf.Max(slip, Vector3.Distance(grabbed, GroundUnder(at))), after: () => released = Eye);
            float moved = Vector3.Distance(eye, Eye), glide = Vector3.Distance(released, Eye);
            Expect(moved > .5f && slip < .05f && glide < .01f, $"{what}: camera moved {moved:0.00}, ground under the cursor slipped at most {slip:0.000} during the drag, glided {glide:0.000} after release (want > .5, < .05, < .01)");
        }
        static IEnumerator StillDrag(string what, Vector2 from, Vector2 to, MouseButton button)
        {
            var eye = Eye;
            yield return Drag(from, to, button);
            float moved = Vector3.Distance(eye, Eye);
            Expect(moved < .01f, $"{what}: camera moved {moved:0.000} (want 0)");
        }
        static IEnumerator KeyPan(string what, Key key, float want)
        {
            var eye = Eye;
            yield return Hold(key, .6);
            float moved = Vector3.Distance(eye, Eye);
            Expect(moved > want, $"{what}: {key} 0.6 s moved the camera {moved:0.00} (want > {want})");
        }

        static IEnumerator CameraInputChecks()
        {
            File.WriteAllText(CameraLog, ""); cameraFailures = 0;
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            MouseAt(new Vector2(960, 540));
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1.5);
            var battle = DevTest.Battle; var sim = DevTest.Sim; var camera = PlayerCamera;
            DefenseSelectionCamera.InputLocked = false;
            Note($"screen {Screen.width}x{Screen.height}, focused {Application.isFocused}, phase {sim.Phase}");

            // Ready phase, home view: the keys and a drag move it as far as the clamp's HomePan of the map; photographed at the
            // right and the bottom end (how much void past the map shows).
            var home = Eye;
            yield return KeyPan($"ready, home view (HomePan {DefenseSelectionCamera.HomePan})", Key.D, 1.5f);
            yield return Hold(Key.D, 1.5);
            Note($"home view at the right end: {Eye - home}");
            yield return Shot("home_right_end");
            void Recentre() => typeof(DefenseSelectionCamera).GetField("panTarget", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(camera, Vector3.zero);
            Recentre(); yield return Seconds(.6);
            yield return Hold(Key.S, 2);
            Note($"home view at the bottom end: {Eye - home}");
            yield return Shot("home_bottom_end");
            Recentre(); yield return Seconds(.6);
            var at0 = EmptyGround(new Vector2(-120, 0));
            yield return GroundDrag("ready, home view: left drag on empty ground", at0, at0 + new Vector2(-120, 0), MouseButton.Left);
            Recentre(); yield return Seconds(.6);
            var eye = Eye;
            yield return Wheel(new Vector2(960, 540), 5);
            yield return Seconds(.6);
            Expect(camera.Zoom < .7f, $"ready: wheel in x5 at the centre, zoom {camera.Zoom:0.00} (want < .7)");
            yield return KeyPan("ready, zoomed", Key.D, .5f);
            yield return KeyPan("ready, zoomed", Key.A, .5f);
            if (Application.isFocused)
            {
                eye = Eye; MouseAt(new Vector2(Screen.width - 4, Screen.height * .5f)); yield return Seconds(.6);
                MouseAt(new Vector2(960, 540)); yield return Seconds(.4);
                Expect(Vector3.Distance(eye, Eye) > .5f, $"ready, zoomed: the right edge 0.6 s moved the camera {Vector3.Distance(eye, Eye):0.00}");
            }
            else Note("edge pan not checked: the batchmode player has no focus (Application.isFocused false)");

            // Placing: the press places the robot, the drag after it does not pan.
            var dragBy = new Vector2(-160, 70);
            int index = Enumerable.Range(0, 4).FirstOrDefault(i => { battle.ChooseRobot(i); return battle.IsPlacing; });
            Expect(battle.IsPlacing, $"ready: robot {index} chosen for placing");
            var at = EmptyGround(dragBy, index); int count = sim.Robots.Count;
            yield return StillDrag("ready: left drag while placing", at, at + dragBy, MouseButton.Left);
            Expect(sim.Robots.Count == count + 1, $"ready: that press placed the robot (robots {count} -> {sim.Robots.Count}, {battle.StatusMessage})");
            if (battle.IsPlacing) { MouseAt(at, MouseButton.Right); yield return Seconds(.05); MouseAt(at); yield return Seconds(.1); }

            // A deck card dragged onto the ground places its robot; the camera stays.
            int Definition(DefenseRobotDrag d) => (int)typeof(DefenseRobotDrag).GetField("definitionIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(d);
            var card = Object.FindObjectsByType<DefenseRobotDrag>(FindObjectsSortMode.None)
                .FirstOrDefault(d => d.isActiveAndEnabled && sim.DeploymentError(battle.DefinitionRole(Definition(d))) == null);
            if (card)
            {
                Vector2 cardAt = RectTransformUtility.WorldToScreenPoint(null, card.transform.position);
                at = EmptyGround(Vector2.zero, Definition(card)); count = sim.Robots.Count;
                yield return StillDrag("ready: a deck card dragged to the ground", cardAt, at, MouseButton.Left);
                Expect(sim.Robots.Count == count + 1, $"ready: that drag placed the card's robot (robots {count} -> {sim.Robots.Count}, {battle.StatusMessage})");
                if (battle.IsPlacing) { MouseAt(at, MouseButton.Right); yield return Seconds(.05); MouseAt(at); yield return Seconds(.1); }
                // The middle button pressed on UI does not pan.
                yield return StillDrag("ready: middle drag from a deck card", cardAt, cardAt + new Vector2(0, 300), MouseButton.Middle);
            }
            else Note("no deck card on screen: deck drag not checked");

            Deploy();
            yield return Seconds(.5);
            var bot = sim.Robots[0];
            // A click on the ground with a robot selected clears the selection as before and leaves the camera.
            battle.SelectRobot(bot.Id);
            at = EmptyGround(dragBy);
            yield return StillDrag("ready: left click on the ground with a robot selected", at, at, MouseButton.Left);
            Expect(battle.SelectedId == 0, $"ready: that click cleared the selection (selected {battle.SelectedId})");
            yield return StillDrag("ready: left press on the ground moved 4 px", at, at + new Vector2(4, 0), MouseButton.Left);
            // Pressing a robot selects it; dragging from it does not pan.
            yield return StillDrag("ready: left drag from a robot", RobotScreen(bot), RobotScreen(bot) + new Vector2(150, 0), MouseButton.Left);
            Expect(battle.SelectedId == bot.Id, $"ready: the press selected the robot (selected {battle.SelectedId}, robot {bot.Id})");
            at = EmptyGround(dragBy);
            yield return GroundDrag("ready: left drag on empty ground", at, at + dragBy, MouseButton.Left);
            at = EmptyGround(-dragBy);
            yield return GroundDrag("ready: middle drag on empty ground", at, at - dragBy, MouseButton.Middle);

            // The wave.
            battle.StartBattle();
            yield return Seconds(1.5);
            Note($"phase {sim.Phase}");
            // Each key there and back, so the drags below have the pan clamp's room.
            yield return KeyPan("wave, zoomed", Key.D, .5f);
            yield return KeyPan("wave, zoomed", Key.A, .5f);
            yield return KeyPan("wave, zoomed", Key.W, .3f);
            yield return KeyPan("wave, zoomed", Key.S, .3f);
            at = EmptyGround(dragBy);
            yield return GroundDrag("wave: left drag on empty ground", at, at + dragBy, MouseButton.Left);
            at = EmptyGround(-dragBy);
            yield return GroundDrag("wave: middle drag on empty ground", at, at - dragBy, MouseButton.Middle);
            bot = sim.Robots[0];
            yield return StillDrag("wave: left drag from a robot", RobotScreen(bot), RobotScreen(bot) + new Vector2(150, 0), MouseButton.Left);
            yield return Wheel(new Vector2(960, 540), -8, .08);
            yield return Seconds(.8);
            Expect(camera.Zoom > .99f, $"wave: wheel out x8, zoom {camera.Zoom:0.00} (want 1)");

            DefenseSelectionCamera.InputLocked = true;
            if (settings) InputSystem.settings = settings;
            File.AppendAllText(CameraLog, cameraFailures == 0 ? "PASS all\n" : $"FAIL {cameraFailures}\n");
            Debug.Log($"[ScreenTour] camera checks: {(cameraFailures == 0 ? "PASS all" : "FAIL " + cameraFailures)}");
        }
    }
}
