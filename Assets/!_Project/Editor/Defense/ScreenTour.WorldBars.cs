using System.Collections;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The world bars (2026-11-28, DefenseCoreHealthBar and DefenseWorldBar): 2-1 with a hurt core and two robots without code,
    // at the home view, zoomed in on the core, panned, and zoomed in on a robot; the code preview's enemy and the wave's enemies
    // with their bars (world objects too since 2026-11-28) at the home view and zoomed in; then 1-1's lesson focus on the core bar (A04b)
    // and on the first robot with its '코드 없음' tag (B03). Batchmode without -nographics, like RunBattleFx:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunWorldBars -logFile bars.log
    // Writes TestResults/Editor/worldbars/NN_name.png.
    public static partial class ScreenTour
    {
        public static void RunWorldBars() => Start("TestResults/Editor/worldbars", WorldBars());
        static IEnumerator WorldBars()
        {
            DefenseSelectionCamera.InputLocked = true;
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1.5);
            var battle = DevTest.Battle; var sim = DevTest.Sim;
            DevTest.PlaceTeachingRobot(battle, RobotRole.Melee); DevTest.PlaceTeachingRobot(battle, RobotRole.Ranged);
            sim.Robots[0].Health = sim.Robots[0].MaxHealth * .6f;
            typeof(DefenseSimulation).GetProperty(nameof(DefenseSimulation.BaseHealth)).SetValue(sim, sim.Setup.BaseHealth - 4);
            // Nothing selected: the action menu would hide the newest robot's tag.
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(DefenseBattle).GetField("selected", flags).SetValue(battle, 0);
            ((DefenseRangeRing)typeof(DefenseBattle).GetField("rangeRing", flags).GetValue(battle)).Hide();
            yield return Seconds(1.2);
            var bar = Object.FindFirstObjectByType<DefenseCoreHealthBar>();
            var home = (View.transform.position, View.transform.rotation);
            string Seen(Renderer r) { var b = r.bounds; Vector2 lo = View.WorldToScreenPoint(b.min), hi = View.WorldToScreenPoint(b.max); return $"{Mathf.Abs(hi.x - lo.x):0} px wide at ({(lo.x + hi.x) / 2:0},{(lo.y + hi.y) / 2:0})"; }
            Debug.Log($"[ScreenTour] home: core bar {Seen(bar.Shown)}, {Pose()}");
            yield return Shot("home");

            // The wheel's zoom at the ground under the core (the home view cannot pan), then a pan.
            Vector3 Foot(Vector3 at) => new Vector3(at.x, 0, at.z);
            PlayerCamera.ZoomAt(ScreenOf(Foot(bar.Shown.bounds.center)), .5f);
            yield return Seconds(1);
            PlayerCamera.Pan(new Vector3(2.5f, 0, 0));
            yield return Seconds(1);
            Debug.Log($"[ScreenTour] zoomed on the core: core bar {Seen(bar.Shown)}, {Pose()}");
            yield return Shot("core_zoomed");
            PlayerCamera.Pan(new Vector3(1, 0, 1.5f));
            yield return Seconds(1);
            Debug.Log($"[ScreenTour] panned: core bar {Seen(bar.Shown)}, {Pose()}");
            yield return Shot("core_panned");

            var robot = battle.RobotView(sim.Robots[0].Id);
            PlayerCamera.ZoomAt(new Vector2(View.pixelWidth / 2f, View.pixelHeight / 2f), 2);
            yield return Seconds(1);
            PlayerCamera.ZoomAt(ScreenOf(Foot(robot.HealthAnchor)), .42f);
            yield return Seconds(1);
            PlayerCamera.Pan(new Vector3(0, 0, 2.5f)); // the tag down from under the goal bar
            yield return Seconds(1);
            var tag = robot.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Status tag");
            var health = robot.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Health bar");
            Debug.Log($"[ScreenTour] zoomed on a robot: tag {Seen(tag)} bottom {tag.bounds.min.y:0.00}, bar top {health.bounds.max.y:0.00}, {Pose()}");
            yield return Shot("robot_zoomed");

            // The enemies' bars (world objects too since 2026-11-28): the wave at the home view, then zoomed in on the enemy
            // nearest the screen's middle and panned, each bar still on its enemy. Its size on screen at the home view is logged
            // (the UI bars were at least 6 px tall).
            PlayerCamera.SetHome(home.position, home.rotation);
            // The code preview's enemy has its bar in the preview's picture.
            var shooter = sim.Robots.First(r => r.Spec.role == RobotRole.Ranged);
            battle.SelectRobot(shooter.Id); battle.DevelopSelected();
            yield return Seconds(2);
            var preview = Object.FindFirstObjectByType<DefenseAttackPreview>();
            Debug.Log($"[ScreenTour] code preview: showing {preview && preview.IsShowing}, its enemies {preview?.PreviewSimulation?.Enemies.Count(e => e.Active)}");
            yield return Shot("preview_enemy_bar");
            battle.CodeEditor.Close();
            yield return Seconds(.5);
            battle.StartBattle(); DevTest.Speed(1);
            yield return Until(() => sim.Enemies.Count(e => e.Active) >= 5, 60);
            yield return Seconds(1.5);
            string Bars() => string.Join(", ", sim.Enemies.Where(e => e.Active).Select(e => (e, bar: battle.EnemyView(e.Id)?.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name == "Health bar")))
                .Where(x => x.bar).Select(x => { var b = x.bar.bounds; Vector2 lo = View.WorldToScreenPoint(b.min), hi = View.WorldToScreenPoint(b.max);
                    return $"{x.e.Spec.type}{(x.e.Boss ? " boss" : "")} {Mathf.Abs(hi.x - lo.x):0}x{Mathf.Abs(hi.y - lo.y):0} px"; }));
            Debug.Log($"[ScreenTour] enemy bars at the home view: {Bars()}, {Pose()}");
            DevTest.Speed(0);
            yield return Seconds(.3);
            yield return Shot("enemies_home");
            var near = sim.Enemies.Where(e => e.Active).OrderBy(e => Vector2.Distance(ScreenOf(new Vector3(e.Position.X, 0, e.Position.Y)), new Vector2(View.pixelWidth / 2f, View.pixelHeight / 2f))).First();
            PlayerCamera.ZoomAt(ScreenOf(new Vector3(near.Position.X, 0, near.Position.Y)), .42f);
            yield return Seconds(1);
            PlayerCamera.Pan(new Vector3(-1, 0, .5f));
            yield return Seconds(1);
            Debug.Log($"[ScreenTour] enemy bars zoomed in: {Bars()}, {Pose()}");
            yield return Shot("enemies_zoomed");
            DevTest.Speed(1);

            // 1-1's lesson focus on the core bar and on the robot with its tag.
            DevTest.PlayDefense(1, 1, true);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1.5);
            var steps = DevTest.TutorialSections(1);
            foreach (var id in new[] { "A04b", "B03" })
            {
                int at = System.Array.FindIndex(steps, s => s.Split(' ')[0] == id);
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try { DevTest.JumpTutorial(1, at); break; }
                    catch (System.InvalidOperationException error) { Debug.Log($"[ScreenTour] jump {id}: {error.Message}"); }
                    yield return Seconds(.3);
                }
                yield return Seconds(3); // the map's build-in, the dialogue typing
                var talk = Object.FindFirstObjectByType<TutorialDialogueView>(); if (talk) talk.FinishTyping();
                yield return Seconds(.3);
                yield return Shot("lesson_" + id);
            }
            DefenseSelectionCamera.InputLocked = false;
        }
    }
}
