using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Screenshots of the first session the way a player meets it, for reviewing layout and text by eye: the title, the stage
    // map, every Stage 1-1 tutorial step, then a 2-1 robot's code editor, its battle and the wave result. Needs the Game view,
    // so it runs in the windowed Editor, not batchmode; started from the command line it quits by itself when done:
    //   Unity.exe -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.Run -logFile tour.log
    // Writes TestResults/Editor/tour/NN_name.png at 1920x1080.
    public static partial class ScreenTour
    {
        const string Folder = "TestResults/Editor/tour";
        static readonly DefenseTestOptions Sandbox = new DefenseTestOptions { tutorial = false, tutorialInput = false };
        // Steps yield nested waits; the top of the stack is the one running.
        static readonly System.Collections.Generic.Stack<IEnumerator> tour = new System.Collections.Generic.Stack<IEnumerator>();
        static int shot;
        static bool failed; // an exception or a picture not taken: a command-line run exits 1

        static string folder = Folder;

        [MenuItem("Tools/Develop/화면 캡처 투어")]
        public static void Run() => Start(Folder, Steps());

        // Raw footage for the demo video: real play recorded clip by clip (TestResults/Demo/footage/cNN_name.mp4, 1920x1080,
        // 30 fps), cut, titled and scored afterwards. Batchmode like the tour:
        //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunDemo -logFile demo.log
        [MenuItem("Tools/Develop/시연 영상 촬영")]
        public static void RunDemo() { only = null; fps = 30; Start("TestResults/Demo/footage", Demo()); }

        // The booth trailer's clips (My/부스영상/footage/<name>.mp4, 60 fps): the demo's scenario, recorded only where the
        // trailer cuts in. Re-run after a model or UI change; the edit picks the clips up by name. Batchmode, with no health bars
        // (D3D12 crashed there):
        //   Unity.exe -batchmode -force-d3d11 -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunBooth -logFile booth.log
        static readonly string[] BoothClips = { "n01_horde", "c03_alert", "c09_code", "n02_python", "c12_battle_big", "c12b_stage3",
            "c13_leak", "c14_defeat", "n03_fix", "c16_boss", "c17_boss_fight", "c18_clear" };
        [MenuItem("Tools/Develop/부스 영상 촬영")]
        public static void RunBooth() { only = BoothClips; fps = 60; DefenseSelectionCamera.InputLocked = true; Start("My/부스영상/footage", Demo()); }
        static string[] only; // the clips Begin records; null: every clip
        static int fps = 30;
        static bool skipping;

        static void Start(string into, IEnumerator steps)
        {
            folder = into;
            if (Directory.Exists(folder)) foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
            Directory.CreateDirectory(folder);
            if (!Application.isBatchMode) PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "ScreenTour"); // no Game view in batchmode
            shot = 0; failed = false; tour.Clear(); tour.Push(steps);
            clock = 0; lastReal = EditorApplication.timeSinceStartup; clockFrame = -1;
            EditorApplication.update += Tick;
        }

        // The tour's clock. Batchmode records on game frames (PlayRecorder), so there the game runs on Time.captureFramerate the
        // whole tour and the clock counts its frames (the wall clock only before Play): the waits and the clips keep their
        // game-time length however fast or slow it draws. Each game frame is also held to 1/fps of real time, since the UI, the
        // camera and GameClock run on unscaled time, which captureFramerate does not set.
        static double clock, lastReal;
        static int clockFrame;
        static double Now => Application.isBatchMode ? clock : EditorApplication.timeSinceStartup;
        static void StepClock()
        {
            if (!Application.isBatchMode) return;
            if (!EditorApplication.isPlaying) { clock += EditorApplication.timeSinceStartup - lastReal; clockFrame = -1; }
            else
            {
                Time.captureFramerate = fps;
                if (Time.frameCount == clockFrame) return;
                if (clockFrame >= 0)
                {
                    clock += System.Math.Max(0, Time.frameCount - clockFrame) / (double)fps;
                    for (double due = lastReal + 1.0 / fps, left; (left = due - EditorApplication.timeSinceStartup) > 0;)
                        if (left > .002) System.Threading.Thread.Sleep(1); else System.Threading.Thread.Yield();
                }
                clockFrame = Time.frameCount;
            }
            lastReal = EditorApplication.timeSinceStartup;
        }

        static void Tick()
        {
            StepClock();
            try
            {
                if (tour.Peek().MoveNext()) { if (tour.Peek().Current is IEnumerator inner) tour.Push(inner); }
                else tour.Pop();
            }
            catch (System.Exception error) { Debug.LogError("[ScreenTour] " + error); tour.Clear(); failed = true; }
            if (tour.Count > 0) return;
            EditorApplication.update -= Tick;
            if (PlayRecorder.Recording) Debug.Log("[ScreenTour] " + PlayRecorder.Stop()); // a clip cut short by an error still gets its file
            if (Application.isBatchMode) Time.captureFramerate = 0;
            DefenseSelectionCamera.InputLocked = false; // the player's camera answers the mouse again in the next Play
            Debug.Log($"[ScreenTour] {shot} shots → {folder}");
            // Quitting from inside Play Mode crashed the Editor on the way out: quit once it is back in Edit Mode. The play-mode
            // scene backup goes first, or a crash on exit leaves it and the next Editor launch stops on "Recovering Scene Backups".
            if (System.Environment.GetCommandLineArgs().Contains("-executeMethod"))
            {
                void Exit() { FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes"); EditorApplication.delayCall += () => EditorApplication.Exit(failed ? 1 : 0); }
                if (!EditorApplication.isPlaying) Exit(); // ended before Play started: no state change will come
                else EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.EnteredEditMode) Exit(); };
            }
            EditorApplication.isPlaying = false;
        }

        // Real seconds (game seconds in batchmode, see Now): the Editor runs at a few hundred frames a second, so frame counts
        // end animations early.
        static IEnumerator Seconds(double count) { for (double end = Now + count; Now < end;) yield return null; }
        static IEnumerator Until(System.Func<bool> done, double seconds = 60)
        {
            for (double end = Now + seconds; !done() && Now < end;) yield return null;
        }
        static IEnumerator Shot(string name)
        {
            bool saved = false;
            string path = Path.Combine(folder, $"{++shot:00}_{name}.png");
            var host = EditorCapture.Screen(path, () => saved = true);
            yield return Until(() => saved, 10);
            if (!saved) { Debug.LogWarning("[ScreenTour] no frame captured for " + path); failed = true; } // the game view did not render (screen off?)
            if (host) Object.DestroyImmediate(host);
        }

        static void Begin(string name)
        {
            skipping = only != null && !only.Contains(name); // the scene still plays, unrecorded
            if (!skipping) PlayRecorder.Start(Path.Combine(folder, name + ".mp4"), 1920, fps, 14, hideHealthBars: only == BoothClips);
            // GameFlow's developer mark ("Dev", bottom left) stays out of the booth clips: GameFlow toggles its object only, so the text stays off.
            if (!skipping && only == BoothClips)
                foreach (var mark in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None)) if (mark.name == "Dev") mark.enabled = false;
        }
        static void End() { if (!skipping) Debug.Log("[ScreenTour] " + PlayRecorder.Stop()); }
        static IEnumerator Record(string name, double seconds) { Begin(name); yield return Seconds(seconds); End(); }
        // A cut inside the clip being recorded: nothing is written while it is on.
        static void Cut(bool on) => PlayRecorder.Paused = on && !skipping;
        // The player's camera zoomed in on a point (its zoom at CloseZoom, the point in the middle), as the wheel and a drag would.
        const float CloseZoom = .5f;
        static Vector3 Ground(System.Numerics.Vector2 p) => new Vector3(p.X, 0, p.Y);
        static void CloseOn(Vector3 at)
        {
            var camera = PlayerCamera; var view = View;
            var middle = new Vector2(view.pixelWidth * .5f, view.pixelHeight * .5f);
            var ray = view.ScreenPointToRay(middle);
            var ground = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
            camera.ZoomAt(middle, CloseZoom / camera.Zoom); // the ground at the middle stays there
            camera.Pan(at - ground);
        }

        // Shared by the tours in the other ScreenTour files.
        static DefenseSelectionCamera PlayerCamera => Object.FindFirstObjectByType<DefenseSelectionCamera>();
        static Camera View => DevTest.Battle.BattleCamera;
        static Vector2 ScreenOf(Vector3 world) => View.WorldToScreenPoint(world);
        // Input events as the device would send them; every device input reaches the game view meanwhile (batchmode has no focus).
        static UnityEngine.InputSystem.Mouse FakeMouse => UnityEngine.InputSystem.Mouse.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
        static T Private<T>(object owner, string name) =>
            (T)owner.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(owner);
        static string R(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return $"x {c[0].x:0}-{c[2].x:0} y {c[0].y:0}-{c[2].y:0}"; }
        static int Held(DefenseSimulation sim, RobotState tank) => sim.Enemies.Count(e => e.Active && e.BlockedBy == tank.Id);
        // A point `side` units left of the road (of its walking direction), `along` of the way along it.
        static System.Numerics.Vector2 Beside(Route road, float along, float side)
        {
            var p = road.Points; float total = 0;
            for (int i = 1; i < p.Length; i++) total += System.Numerics.Vector2.Distance(p[i - 1], p[i]);
            float left = total * along;
            for (int i = 1; i < p.Length; i++)
            {
                float length = System.Numerics.Vector2.Distance(p[i - 1], p[i]);
                if (left > length && i < p.Length - 1) { left -= length; continue; }
                var dir = System.Numerics.Vector2.Normalize(p[i] - p[i - 1]);
                return p[i - 1] + dir * System.Math.Min(left, length) + new System.Numerics.Vector2(-dir.Y, dir.X) * side;
            }
            return p[0];
        }
        // The robot moved to the free spot nearest to `want` (a quarter-unit search).
        static void MoveNear(DefenseSimulation sim, RobotState bot, System.Numerics.Vector2 want)
        {
            for (float r = 0; r < 4; r += .25f)
                for (int k = 0; k < 16; k++)
                {
                    var at = want + r * new System.Numerics.Vector2(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8));
                    if (sim.MoveRobot(bot.Id, at, out _)) return;
                    if (r == 0) break;
                }
            Debug.LogWarning("[ScreenTour] no spot for " + bot.Spec.role + " near " + want);
        }

        // The demo video's scenario, one clip per shot. Every battle clip has each robot on a loop (Loop below) and
        // logs which robots are still running their code when it ends, since a robot that ran out of code stands still.
        // Whether any of these clips is recorded this run: a segment none of them is in is not played at all.
        static bool Wanted(params string[] clips) => only == null || clips.Any(only.Contains);

        static IEnumerator Demo()
        {
            if (Wanted("c01_title", "c02_map"))
            {
                DevTest.PlayTitle();
                yield return Until(() => EditorApplication.isPlaying);
                yield return Record("c01_title", 9); // the intro, then the menu
                DevTest.PlayStageMap();
                yield return Seconds(.6);
                yield return Record("c02_map", 4);
            }

            // 1-1 as a new player meets it: the system alert and 디버; the road, the range, slash() going into the slot.
            DevTest.PlayDefense(1, 1, true);
            yield return Until(() => DevTest.Ready);
            yield return Record("c03_alert", 8);
            if (Wanted("c04_road", "c05_range", "c06_slash", "c07_loop", "c08_first_battle"))
            {
                var steps = DevTest.TutorialSections(1);
                int Step(string[] list, string id) => System.Array.FindIndex(list, s => s.Split(' ')[0] == id);
                foreach (var (id, clip) in new[] { ("A04a", "c04_road"), ("B04", "c05_range") })
                {
                    DevTest.JumpTutorial(1, Step(steps, id));
                    yield return Seconds(.3);
                    yield return Record(clip, 4);
                }
                // The editor opens first: C05 points at the slash() block in its palette.
                LessonEditor("C05");
                yield return Seconds(.3);
                DevTest.JumpTutorial(1, Step(steps, "C05"));
                yield return Seconds(.3);
                Begin("c06_slash");
                yield return Seconds(2);
                Program(new CodeBlock(BlockKind.Slash)); // where the drag would put it; 디버 moves on to C09
                yield return Seconds(3.5);
                End();

                // 1-3, the loop lesson: while True goes in, then slash() inside it; then that wave with every robot looping.
                var loopSteps = DevTest.TutorialSections(3);
                // 1-3 is loaded on its 개발 line (A04), so its editor can be open before the jump to C05.
                DevTest.JumpTutorial(3, Step(loopSteps, "A04"));
                yield return Until(() => DevTest.Ready && DevTest.Sim.WaveIndex == 2, 30);
                yield return Seconds(.5);
                LessonEditor("C05");
                yield return Seconds(.3);
                DevTest.JumpTutorial(3, Step(loopSteps, "C05"));
                yield return Seconds(.3);
                Begin("c07_loop");
                yield return Seconds(1.8);
                Program(new CodeBlock(BlockKind.While));
                yield return Seconds(2.2);
                DevTest.JumpTutorial(3, Step(loopSteps, "C08"));
                yield return Seconds(.3);
                LessonEditor("C08");
                yield return Seconds(1.2);
                var loop = new CodeBlock(BlockKind.While); loop.Body.Add(new CodeBlock(BlockKind.Slash));
                Program(loop);
                yield return Seconds(3.5);
                End();
                // Its wave without the tutorial, whose last line holds 전투 시작 until it is clicked through.
                DevTest.PlayDefense(1, 3, true, Sandbox);
                yield return Until(() => DevTest.Ready);
                yield return Seconds(.5);
                Deploy();
                DevTest.Battle.StartBattle();
                yield return Engage(1); // of the two warriors only one stands where the enemies pass
                yield return Battle("c08_first_battle", 8);
            }

            // 2-1: a shooter's program built block by block (the preview runs it), the block help, then the wave.
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy();
            var battle = DevTest.Battle;
            var shooter = battle.Simulation.Robots.FirstOrDefault(r => r.Spec.NativeAction == RobotAction.Attack) ?? battle.Simulation.Robots[0];
            battle.SelectRobot(shooter.Id); battle.DevelopSelected();
            yield return Seconds(.6);
            Begin("c09_code");
            yield return Seconds(1);
            // One block per beat; the if goes in with its attack, since an empty if does not compile.
            string[] lines = { "while True:", "    enemy = get_nearest_enemy()", "    d = enemy.distance(get_my_pos())",
                "    r = my_attack_range()", "    if d <= r:\n        shoot(enemy)" };
            for (int n = 1; n <= lines.Length; n++)
            {
                Program(PythonTreeParser.Parse(string.Join("\n", lines.Take(n)) + "\n    pass").ToArray()); // pass: the while's body still being built
                yield return Seconds(1);
            }
            yield return Seconds(2.5);
            End();
            // The same program, whole (no pass), turned into Python by the tab.
            Program(PythonTreeParser.Parse(string.Join("\n", lines)).ToArray());
            Begin("n02_python");
            yield return Seconds(1.5);
            Relaxed(() => battle.CodeEditor.Panel.SetMode(CodingMode.Python)); // the tab reads its text back: the unlocks too
            yield return Seconds(3);
            End();
            Relaxed(() => battle.CodeEditor.Panel.SetMode(CodingMode.Block));
            var help = Object.FindFirstObjectByType<DefenseBlockHelp>(FindObjectsInactive.Include);
            Begin("c10_help");
            yield return Seconds(.5);
            if (help) help.Open();
            yield return Seconds(3.5);
            if (help) help.Close();
            End();
            battle.CodeEditor.Close();
            yield return Seconds(.3);
            Begin("c11_start"); // the WAVE 1 banner
            battle.StartBattle();
            yield return Seconds(3);
            End();
            yield return Engage(2);
            yield return Battle("c11_battle", 10);

            // 3-5 with no robot and a denser wave: the column of enemies coming down the road's longest straight (the last one,
            // into the core, left out) toward a low camera past its end, which closes in slowly. The HUD is hidden for the shot.
            DevTest.PlayDefense(3, 5, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            var horde = DevTest.Sim;
            foreach (var bot in horde.Robots.ToArray()) horde.RemoveRobot(bot.Id);
            var kinds = horde.Setup.CampaignWaves.SelectMany(s => s).SelectMany(w => w).Where(g => !g.Boss).ToArray();
            horde.SetWaveGroups(horde.Setup.Stage, horde.WaveIndex, new[] { (EnemyType.Normal, 18, 0f, .35f), (EnemyType.Fast, 8, 1f, .5f), (EnemyType.Tank, 3, 2f, 1.6f) }
                .Select(k => { var like = kinds.First(g => g.Enemy.type == k.Item1);
                    return new SpawnGroup { Enemy = like.Enemy.Copy(), DefinitionIndex = like.DefinitionIndex, Count = k.Item2, Delay = k.Item3, Interval = k.Item4 }; }).ToArray());
            var road = horde.Setup.Routes[0].Points;
            int straight = Enumerable.Range(1, road.Length - 2).OrderByDescending(i => System.Numerics.Vector2.Distance(road[i - 1], road[i])).First();
            Vector3 entry = new Vector3(road[straight - 1].X, 0, road[straight - 1].Y), exit = new Vector3(road[straight].X, 0, road[straight].Y);
            var along = (exit - entry).normalized;
            var eye = exit + along * 3 + Vector3.Cross(along, Vector3.up) * 1.2f + Vector3.up * 1.6f;
            var look = Quaternion.LookRotation(Vector3.Lerp(exit, entry, .7f) + Vector3.up * .3f - eye);
            DevTest.Battle.StartBattle(); DevTest.Speed(3);
            yield return Until(() => horde.Enemies.Any(e => e.Active && e.NextPoint >= straight), 60);
            DevTest.Speed(1);
            var hud = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled).ToArray();
            foreach (var canvas in hud) canvas.enabled = false;
            // The desk props between the low camera and the straight stay hidden for the shot (12/4: a potted plant in the
            // way): each prop group as DefenseSeeBehind takes them, hidden when a ray from the eye to the road meets its box first.
            var hidden = new System.Collections.Generic.List<Renderer>();
            var map = Object.FindFirstObjectByType<CodingGame.Art.MapPainter.ModularMapRoot>();
            if (map)
                foreach (Transform group in map.transform)
                {
                    if (group == map.floorGroup || group == map.roadGroup || group.GetComponent<CodingGame.Art.MapPainter.BlueprintBackdrop>()) continue;
                    foreach (Transform prop in group)
                    {
                        if (prop.name == "ErrorGate" || prop.name == "CodeBase") continue;
                        var parts = prop.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                        if (parts.Length == 0) continue;
                        var box = parts[0].bounds; foreach (var r in parts) box.Encapsulate(r.bounds);
                        bool inWay = Enumerable.Range(0, 11).Any(k =>
                        {
                            var to = Vector3.Lerp(exit, entry, k / 10f) + Vector3.up * .5f;
                            return box.IntersectRay(new Ray(eye, to - eye), out float at) && at < (to - eye).magnitude;
                        });
                        if (!inWay) continue;
                        foreach (var r in parts) r.enabled = false;
                        hidden.AddRange(parts);
                        Debug.Log("[ScreenTour] n01_horde: hid " + prop.name);
                    }
                }
            Begin("n01_horde");
            for (double t0 = Now, t = 0; t < 1; t = (Now - t0) / 6)
            { PlayerCamera.SetHome(eye + look * Vector3.forward * (1.5f * (float)t), look); yield return null; }
            End();
            foreach (var r in hidden) if (r) r.enabled = true;
            foreach (var canvas in hud) canvas.enabled = true;

            // 3-5 with every robot out: six roles, spiders, flying runners and tanks.
            DevTest.PlayDefense(3, 5, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy(); DevTest.Battle.StartBattle();
            yield return Engage(4);
            yield return Battle("c12_battle_big", 12);

            // 3-2: the bombers and tanks Stage 3 brings in.
            DevTest.PlayDefense(3, 2, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy(); DevTest.Battle.StartBattle();
            yield return Engage(3);
            yield return Battle("c12b_stage3", 10);

            // 3-5 with one robot: enemies reach the core, then the defeat panel.
            DevTest.PlayDefense(3, 5, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy();
            var sim = DevTest.Sim;
            var lone = sim.Robots.FirstOrDefault(r => r.Spec.NativeAction == RobotAction.Attack) ?? sim.Robots[0]; // one that fights back
            foreach (var extra in sim.Robots.Where(r => r != lone).ToArray()) sim.RemoveRobot(extra.Id);
            DevTest.Battle.StartBattle(); DevTest.Speed(4);
            int full = sim.BaseHealth;
            yield return Until(() => sim.BaseHealth < full, 60);
            DevTest.Speed(1);
            yield return Battle("c13_leak", 5);
            DevTest.RunWave();
            yield return Record("c14_defeat", 6);
            // 2-1 with the shooter alone and its check the wrong way round (if d > r), close on it: an enemy walks into its range
            // and it never fires; the wave over, the debrief's tip points at the if; in the editor the comparison picked again
            // (<=), and the next go (the wave again after a defeat, else the next one): it shoots and the enemy falls. The waits
            // between are cut. (3-5's enemies after c14 took a dozen shots each, and its first were reflectors.)
            if (Wanted("n03_fix"))
            {
                string Gunner(string test) => "while True:\n    enemy = get_nearest_enemy()\n    d = enemy.distance(get_my_pos())\n" +
                    $"    r = my_attack_range()\n    if d {test} r:\n        shoot(enemy)";
                RobotState Shooter() => DevTest.Sim.Robots.FirstOrDefault(r => r.Spec.NativeAction == RobotAction.Attack);
                bool Near(RobotState bot, float margin) =>
                    DevTest.Sim.Enemies.Any(e => e.Active && System.Numerics.Vector2.Distance(e.Position, bot.Position) <= bot.Range + margin);
                // Every block open: the line uses get_my_pos(), which 2-1 has not handed out yet (the editor said so in red).
                var open = Sandbox.Copy(); open.unlockAll = true;
                DevTest.PlayDefense(2, 1, true, open);
                yield return Until(() => DevTest.Ready);
                yield return Seconds(.5);
                Deploy();
                var gunner = Shooter();
                // The middle of the shot: between the shooter and the enemy nearest it.
                Vector3 Between(RobotState bot) => (Ground(bot.Position) + Ground(DevTest.Sim.Enemies.Where(e => e.Active)
                    .OrderBy(e => System.Numerics.Vector2.Distance(e.Position, bot.Position)).First().Position)) * .5f;
                if (gunner == null) Debug.LogWarning("[ScreenTour] n03_fix: no shooter in 2-1");
                else
                {
                    var first = DevTest.Sim;
                    foreach (var extra in first.Robots.Where(r => r != gunner).ToArray()) first.RemoveRobot(extra.Id);
                    first.ApplyProgram(gunner.Id, "robot_" + gunner.Id, PythonTreeParser.Parse(Gunner(">")));
                    CloseOn(Ground(gunner.Position));
                    DevTest.Battle.StartBattle(); DevTest.Speed(4);
                    yield return Until(() => Near(gunner, .3f), 60);
                    DevTest.Speed(1);
                    DevTest.Battle.SelectRobot(gunner.Id); // its range ring
                    CloseOn(Between(gunner));
                    yield return Seconds(.25);
                    Begin("n03_fix");
                    yield return Seconds(2.3); // in its range, not a shot
                    Cut(true);
                    DevTest.RunWave();
                    Debug.Log($"[ScreenTour] n03_fix wave over: {DevTest.Sim.Phase}, {DefenseDebrief.Diagnose(DevTest.Sim, gunner)}");
                    yield return Seconds(1);
                    Cut(false);
                    yield return Seconds(1.8); // the tip: the if
                    Cut(true);
                    DevTest.Battle.ContinueCampaign(); // 다시 도전, or on to the next wave
                    yield return Until(() => DevTest.Ready && DevTest.Sim.Phase == BattlePhase.Ready, 10);
                    yield return Seconds(.5);
                    gunner = Shooter();
                    DevTest.Battle.CodeEditor.Panel.SetMode(CodingMode.Block);
                    DevTest.Battle.SelectRobot(gunner.Id); DevTest.Battle.DevelopSelected();
                    yield return Seconds(.6);
                    Cut(false);
                    yield return Seconds(1.1); // the wrong line
                    var sign = DevTest.Battle.CodeEditor.Panel.GetComponentsInChildren<CommandBlockView>()
                        .FirstOrDefault(v => !v.IsPalette && v.BaseKind == BlockKind.Comparison);
                    var picker = sign ? Private<TMPro.TMP_Dropdown>(sign, "dropdown") : null;
                    if (picker) picker.Show(); else Debug.LogWarning("[ScreenTour] n03_fix: no comparison in the editor");
                    yield return Seconds(.8);
                    if (picker) { sign.SelectOption(System.Array.IndexOf(PythonTreeCompiler.Comparisons, "<=")); picker.Hide(); }
                    yield return Seconds(1.1);
                    DevTest.Battle.CodeEditor.Close();
                    Debug.Log("[ScreenTour] n03_fix retry: " + gunner.Program?.Source?.Replace("\n", " / "));
                    Cut(true);
                    DevTest.Battle.StartBattle(); DevTest.Speed(4);
                    yield return Until(() => Near(gunner, .3f), 60);
                    DevTest.Speed(1);
                    CloseOn(Between(gunner));
                    yield return Seconds(.25);
                    Cut(false);
                    yield return Until(() => gunner.KillsThisWave > 0, 4);
                    yield return Seconds(.6);
                }
                End();
            }

            // 2-1 won: the clear banner and 디버's debrief, scrolled down to its cards.
            if (Wanted("c15_result"))
            {
                DevTest.PlayDefense(2, 1, true, Sandbox);
                yield return Until(() => DevTest.Ready);
                yield return Seconds(.5);
                Deploy(); DevTest.Battle.StartBattle(); DevTest.RunWave();
                Begin("c15_result");
                yield return Seconds(5);
                var scroll = GameObject.Find("Debrief") ? GameObject.Find("Debrief").GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
                for (double t0 = Now, t = 0; scroll && t < 1; t = (Now - t0) / 1.5)
                { scroll.verticalNormalizedPosition = 1 - (float)t; yield return null; }
                if (scroll) scroll.verticalNormalizedPosition = 0;
                yield return Seconds(2);
                End();
            }

            // 1-5: the boss's entrance with the game's warning, then the fight to the wave's end.
            DevTest.PlayDefense(1, 5, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy(); DevTest.Battle.StartBattle(); DevTest.Speed(4);
            yield return Until(() => DevTest.Battle.EditorBossEntered, 120);
            DevTest.Speed(1);
            yield return Seconds(DefenseBossWarning.Seconds + .5);
            Begin("c16_boss");
            DevTest.Battle.EditorReplayBossEntrance();
            yield return Seconds(DefenseBossWarning.Seconds + 2.5);
            End();
            yield return Battle("c17_boss_fight", 12);

            // Stage 2's last wave won: its reward, then the stage clear with all three stars (the core whole and unhurt in the
            // unseen battle).
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            var unhurt = Sandbox.Copy(); unhurt.baseDamage = false;
            DevTest.PlayDefense(2, DevTest.Sim.Setup.Waves.Length, true, unhurt); // the stage grew past 5 waves
            yield return Until(() => DevTest.Ready);
            // ponytail: the play cache starts this wave at 9/12 (two stars); its setter is private, so reflection mends it for the clip.
            typeof(DefenseSimulation).GetProperty(nameof(DefenseSimulation.BaseHealth)).SetValue(DevTest.Sim, DevTest.Sim.Setup.BaseHealth);
            yield return Seconds(.5);
            Deploy(); DevTest.Battle.StartBattle(); DevTest.RunWave();
            Begin("c18_clear");
            yield return Seconds(3); // the clear banner, then the reward card (still) until it is taken
            DevTest.Battle.ContinueCampaign();
            yield return Seconds(5.5);
            End();
        }

        // Code put in the open editor the way a drag would leave it (applied to the robot, checked by the tutorial).
        static void Program(params CodeBlock[] blocks)
        {
            var editor = DevTest.Battle.CodeEditor;
            Relaxed(() => editor.Panel.LoadProgram(editor.Panel.FunctionName, blocks));
        }
        // Block counts and unlocks off for a moment: the footage's code may use blocks the stage has not handed out yet.
        static void Relaxed(System.Action action)
        {
            var setup = DevTest.Sim.Setup; var options = setup.TestOptions;
            setup.TestOptions = options.Copy(); setup.TestOptions.unlockAll = true; setup.TestOptions.inventoryLimit = false;
            try { action(); } finally { setup.TestOptions = options; }
        }
        // Every robot on a loop. AutoDeploy gives Stage 1 robots one command (no loop blocks there yet), and a robot that has
        // run its code once stands still for the rest of the clip; tutorial code (slash() alone) the same.
        static void Loop()
        {
            var sim = DevTest.Sim;
            Relaxed(() =>
            {
                foreach (var bot in sim.Robots.Where(r => r.Program != null && !r.Program.IsEmpty &&
                    r.Program.BlockCount(BlockKind.While) + r.Program.BlockCount(BlockKind.For) == 0).ToArray())
                {
                    var loop = new CodeBlock(BlockKind.While); loop.Body.AddRange(bot.Program.CopyBlocks());
                    sim.ApplyProgram(bot.Id, bot.Program.Name, new[] { loop });
                }
            });
            foreach (var bot in sim.Robots) Debug.Log($"[ScreenTour] {bot.Spec.role}: {bot.Program?.Source?.Replace("\n", " / ")}");
        }
        // Enemies walk a while before they reach the robots: the wave runs at three times speed until that many robots have
        // acted (hit or slowed something), so the clip opens on the fight instead of robots waiting.
        static IEnumerator Engage(int robots, double seconds = 40)
        {
            var sim = DevTest.Sim;
            DevTest.Speed(3);
            yield return Until(() => sim.Robots.Count(r => r.ActionsThisWave > 0) >= Mathf.Min(robots, sim.Robots.Count), seconds);
            DevTest.Speed(1);
        }
        // A battle clip, then which robots still run their code and what each did during it: an idle robot shows in the log.
        static IEnumerator Battle(string name, double seconds)
        {
            var sim = DevTest.Sim;
            if (only == BoothClips) // the booth edit's crops were set on the 12/3 clips, a quarter closer than the battle opens now
            {
                var view = View;
                PlayerCamera.ZoomAt(new Vector2(view.pixelWidth * .5f, view.pixelHeight * .5f), .75f);
                yield return Seconds(.5); // the zoom eases in
            }
            var before = sim.Robots.ToDictionary(r => r.Id, r => r.ActionsThisWave);
            yield return Record(name, seconds);
            Debug.Log($"[ScreenTour] {name}: " + string.Join(", ", sim.Robots.Select(r => $"{r.Spec.role} " +
                $"{(r.Program != null && r.Program.Running ? "running" : "IDLE")} {r.ActionsThisWave - (before.TryGetValue(r.Id, out int n) ? n : 0)} actions")));
        }

        // The coding lessons (C02 to D09) happen in the code editor, which a tutorial jump does not open. Opened and closed
        // directly, the way Playtest does, since the tutorial locks the 개발 button while a line is showing.
        static void LessonEditor(string id)
        {
            var lesson = DevTest.Battle;
            bool coding = id.StartsWith("C") && id != "C01" || id.StartsWith("D") && id != "D10";
            if (coding && !lesson.CodeEditor.IsOpen && lesson.Simulation.Robots.Count > 0)
                lesson.CodeEditor.Open(lesson.Simulation.Robots.OrderBy(r => r.Id).First().Id);
            else if (!coding && lesson.CodeEditor.IsOpen) lesson.CodeEditor.Close(false);
        }

        // DevTest.AutoDeploy gives a shooter shoot() with no target, which the compiler now rejects; the tour fills in
        // shoot(enemy) for any robot left without a program.
        static void Deploy()
        {
            // AutoDeploy places every robot first, then runs out of blocks part-way through the programs (a later robot was
            // left with none, or with a stand-in slash() it cannot use): each robot gets its own ability in a loop instead.
            try { DevTest.AutoDeploy(); } catch (System.FormatException) { }
            var sim = DevTest.Sim;
            Relaxed(() =>
            {
                foreach (var bot in sim.Robots)
                {
                    if (bot.Spec.NativeAction == RobotAction.Slash) // only with an enemy in reach, or it swings at nothing
                    {
                        sim.ApplyProgram(bot.Id, "robot_" + bot.Id, PythonTreeParser.Parse("while True:\n    enemy = get_nearest_enemy()\n" +
                            "    d = enemy.distance(get_my_pos())\n    r = my_attack_range()\n    if d <= r:\n        slash()"));
                        continue;
                    }
                    var kind = DefenseProgression.ActionBlock(bot.Spec.NativeAction);
                    var loop = new CodeBlock(BlockKind.While);
                    loop.Body.Add(PythonTreeCompiler.HasEnemyArgument(kind) ? new CodeBlock(kind, "0", new CodeBlock(BlockKind.NearestEnemy)) : new CodeBlock(kind));
                    sim.ApplyProgram(bot.Id, "robot_" + bot.Id, new[] { loop });
                }
            });
            Loop();
        }

        static IEnumerator Steps()
        {
            // -tourBattleOnly skips the title, the map and the 1-1 steps.
            if (!System.Environment.GetCommandLineArgs().Contains("-tourBattleOnly"))
            {
                DevTest.PlayTitle();
                yield return Until(() => EditorApplication.isPlaying);
                yield return Seconds(9); yield return Shot("title"); // after the intro, with the menu
                DevTest.PlayStageMap();
                yield return Seconds(2.5); yield return Shot("map");

                DevTest.PlayDefense(1, 1, true);
                yield return Until(() => DevTest.Ready);
                yield return Seconds(1.5);
                var steps = DevTest.TutorialSections(1);
                for (int i = 0; i < steps.Length; i++)
                {
                    try { DevTest.JumpTutorial(1, i); }
                    catch (System.InvalidOperationException error) { Debug.LogWarning($"[ScreenTour] 1-1 {steps[i]}: {error.Message}"); continue; }
                    yield return Seconds(.3); // the jump applies on the director's next update
                    LessonEditor(steps[i].Split(' ')[0]);
                    yield return Seconds(1.7);
                    // The letters keep pace with 디버's voice, so a long line is still typing: show it whole.
                    var talk = Object.FindFirstObjectByType<TutorialDialogueView>(); if (talk) talk.FinishTyping();
                    yield return Seconds(.1);
                    yield return Shot("1-1_" + steps[i].Split(' ')[0]);
                }
            }

            // Stage 2's opening with the tutorial on: the system banner, then 디버's first line.
            DevTest.PlayDefense(2, 1, true, new DefenseTestOptions { tutorial = true });
            yield return Until(() => DevTest.Ready);
            yield return Seconds(2); yield return Shot("2-1_intro_banner");
            yield return Seconds(4);
            var intro = Object.FindFirstObjectByType<TutorialDialogueView>(); if (intro) intro.FinishTyping();
            yield return Seconds(.1); yield return Shot("2-1_intro");

            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy();
            yield return Seconds(.5); yield return Shot("2-1_ready");
            var battle = DevTest.Battle;
            battle.SelectRobot(battle.Simulation.Robots[0].Id); battle.DevelopSelected();
            yield return Seconds(1); yield return Shot("2-1_code");
            var palette = Object.FindFirstObjectByType<CodingGame.BlockCoding.CommandCodingPanel>();
            if (palette) { palette.ShowCategory(0); yield return Seconds(.4); yield return Shot("2-1_code_control"); }
            var help = Object.FindFirstObjectByType<DefenseBlockHelp>(FindObjectsInactive.Include);
            if (help) { help.Open(); yield return Seconds(.4); yield return Shot("2-1_block_help"); help.Close(); }
            battle.CodeEditor.Close();
            battle.StartBattle();
            yield return Seconds(.4); yield return Shot("2-1_start"); // the moment the wave begins
            var hud = Object.FindFirstObjectByType<DefensePlayerHUD>();
            hud.ToggleMenu(); yield return Seconds(.4); yield return Shot("2-1_menu"); hud.ToggleMenu();
            // Just after the first hit, with its damage number up.
            yield return Until(() => battle.Simulation.Robots.Any(bot => bot.DamageThisWave > 0), 30);
            yield return Seconds(.15); yield return Shot("2-1_battle");
            DevTest.RunWave();
            yield return Seconds(.5); yield return Shot("2-1_banner"); // the clear banner over the map
            yield return Seconds(3.5); yield return Shot("2-1_result"); // past the banner, on the reward panel
            var scroll = GameObject.Find("Debrief") ? GameObject.Find("Debrief").GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
            if (scroll) { scroll.verticalNormalizedPosition = 0; yield return Seconds(.3); yield return Shot("2-1_result_cards"); }

            // 3-5 with one robot, sped up: the moment an enemy reaches the core.
            DevTest.PlayDefense(3, 5, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy();
            var sim = DevTest.Sim;
            foreach (var extra in sim.Robots.Skip(1).ToArray()) sim.RemoveRobot(extra.Id);
            DevTest.Battle.StartBattle(); DevTest.Speed(4);
            int full = sim.BaseHealth;
            yield return Until(() => sim.BaseHealth < full, 60);
            yield return Seconds(.12); yield return Shot("3-5_leak");
            DevTest.Speed(1);
            DevTest.RunWave();
            yield return Seconds(4); yield return Shot("3-5_defeat");

            // 2-5 won: the last wave's reward, then the stage clear.
            DevTest.PlayDefense(2, 5, true, Sandbox);
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy(); DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Seconds(4); yield return Shot("2-5_reward");
            DevTest.Battle.ContinueCampaign();
            yield return Seconds(4); yield return Shot("2-5_victory");
        }
    }
}
