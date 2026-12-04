using System;
using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // The library (2026-12-04, the team board renamed), in the real editor: a def written there once is called by two robots
    // with no error, a robot's own def is not callable by another robot, taken names are refused (the code is kept), and
    // renaming the library's def takes the robots' calls along. Pictures go to Report/. (The class keeps its old name.)
    // Batchmode: -executeMethod CodingGame.Defense.Editor.GlobalDefChecks.Run (no -quit).
    [InitializeOnLoad]
    public static class GlobalDefChecks
    {
        const string Running = "CodingGame.GlobalDefs.Check", LogPath = "TestResults/Editor/global-defs.log";
        static readonly System.Collections.Generic.Stack<IEnumerator> run = new System.Collections.Generic.Stack<IEnumerator>();
        static GlobalDefChecks() { EditorApplication.update += Tick; }
        [MenuItem("Tools/Develop/Verify Library (라이브러리)")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START global defs check\n");
            SessionState.SetBool(Running, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "GlobalDefs");
            DevTest.PlayDefense(2, 1, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
        }
        static void Log(string line) { File.AppendAllText(LogPath, line + "\n"); Debug.Log("[GlobalDefs] " + line); }
        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            try
            {
                if (run.Count == 0) run.Push(Steps());
                var top = run.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) run.Push(inner); }
                else { run.Pop(); if (run.Count == 0) End("PASS library: two robots call its def, robot defs private, taken names refused, rename follows"); }
            }
            catch (Exception error) { End("FAIL " + error); }
        }
        static void End(string result)
        {
            Log(result); SessionState.SetBool(Running, false); run.Clear();
            if (!Application.isBatchMode) return;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes");
                EditorApplication.delayCall += () => EditorApplication.Exit(result.StartsWith("PASS") ? 0 : 1);
            };
            EditorApplication.isPlaying = false;
        }
        static void Require(bool value, string what) { if (!value) throw new Exception(what); Log("ok " + what); }
        static IEnumerator Wait(double seconds) { for (double end = EditorApplication.timeSinceStartup + seconds; EditorApplication.timeSinceStartup < end;) yield return null; }

        static DefenseBattle battle; static DefenseSimulation sim; static DefenseCodeEditor editor; static CommandCodingPanel panel;
        static int Place(RobotRole role, int skip)
        {
            int definition = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == role);
            var spec = battle.RobotDefinition(definition).stats;
            for (float x = sim.Setup.Min.X + 1; x < sim.Setup.Max.X - 1; x++)
                for (float y = sim.Setup.Min.Y + 1; y < sim.Setup.Max.Y - 1; y++)
                    if (sim.PlacementError(spec, new Point(x, y)) == null && skip-- <= 0 && battle.PlaceRobot(definition, new Vector3(x, 0, y))) return sim.Robots.Last().Id;
            throw new Exception("no legal placement for " + role);
        }
        static IEnumerator Open(int id)
        {
            editor.Close(false); editor.Open(id);
            if (!editor.IsOpen) throw new Exception("editor did not open");
            panel.SetMode(CodingMode.Python);
            yield return Wait(.4);
        }
        static IEnumerator Type(string text) { panel.TypePython(text); panel.ReadPython(); yield return Wait(.4); }
        static string Status => panel.StatusLine.GetComponent<TMP_Text>().text;
        static string Code(int id) => PythonTreeCompiler.PrintProgram(sim.FindRobot(id).Program.Name, sim.FindRobot(id).Program.CopyBlocks());

        static IEnumerator Steps()
        {
            battle = DevTest.Battle; sim = battle.Simulation; editor = battle.CodeEditor; panel = editor.Panel;
            battle.EditorGrantAll();
            int a = Place(RobotRole.Ranged, 0), b = Place(RobotRole.Ranged, 8);
            string A = "robot_" + a, B = "robot_" + b;
            string Calls(string own, string function = "helper") => "def " + own + "():\n    while True:\n        " + function + "()\n";
            const string Helper = "def library():\n    \n\ndef helper():\n    e = get_nearest_enemy()\n    shoot(e)\n";

            // The library: helper written once, under its fixed def row.
            yield return OpenLibrary();
            Require(panel.PythonText.StartsWith("def library():"), "the library opens under def library(): " + panel.PythonText);
            yield return Type(Helper);
            Require(panel.IsApplied && sim.Board.Functions.ContainsKey("helper"), "the library has helper: " + Status + " | " + panel.PythonText);
            yield return Shot("2026-12-04_라이브러리 편집 - helper 함수");

            // Both robots call it in one line: no error, applied.
            foreach (var (id, own) in new[] { (a, A), (b, B) })
            {
                yield return Open(id);
                yield return Type(Calls(own));
                Require(panel.IsApplied && panel.SyntaxError == null && panel.Squiggles.Count == 0 && Code(id) == Calls(own), own + "'s call to the library's helper is applied: " + Status);
            }
            yield return Shot("2026-12-04_라이브러리 - 로봇 코드에서 helper 부르기");

            // A robot's own def is its own: B calling A's is an error that points to the library.
            yield return Open(a);
            yield return Type("def " + A + "():\n    mine()\n\ndef mine():\n    wait(1)\n");
            Require(panel.IsApplied && sim.FindRobot(a).Program.Functions.ContainsKey("mine"), "A has its own mine");
            yield return Open(b);
            yield return Type("def " + B + "():\n    mine()\n");
            Require(!panel.IsApplied && Status.Contains("다른 로봇의 함수") && Status.Contains("라이브러리") && Code(b) == Calls(B), "calling A's def is an error: " + Status);
            yield return Shot("2026-12-04_라이브러리 - 다른 로봇 함수 부르기 오류");
            yield return Type(Calls(B));
            Require(panel.IsApplied && Code(b) == Calls(B), "B back to its call");

            // Taken names are not saved: a def named like the library's, A's own function's name, a command's.
            yield return Type("def " + B + "():\n    helper()\n\ndef helper():\n    wait(1)\n");
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 4 && panel.SyntaxError.Message.Contains("라이브러리에 있는 함수 이름") && Code(b) == Calls(B),
                "a def named like the library's is refused: " + panel.SyntaxError?.Text);
            yield return Shot("2026-12-04_라이브러리 - 이름 겹침 오류");
            yield return Type("def " + A + "():\n    while True:\n        helper()\n");
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 1 && panel.SyntaxError.Message.Contains("이미 있어요") && sim.FindRobot(b).Program.Name == B, "A's own name is refused for B: " + panel.SyntaxError?.Text);
            yield return Type(Calls(B) + "\ndef shoot():\n    wait(1)\n");
            Require(!panel.IsApplied && Status.Contains("'shoot'은 이미 있는 명령 이름이라 함수 이름으로 쓸 수 없어요") && Code(b) == Calls(B), "a def named shoot is refused: " + Status);
            yield return Type(Calls(B));
            Require(panel.SyntaxError == null && panel.IsApplied, "B back to its call");

            // The library may not take a robot's function name.
            yield return OpenLibrary();
            yield return Type(Helper + "\ndef mine():\n    wait(1)\n");
            Require(panel.SyntaxError != null && panel.SyntaxError.Message.Contains("로봇 코드에 있는 함수 이름") && !sim.Board.Functions.ContainsKey("mine"), "the library's mine is refused: " + panel.SyntaxError?.Text);
            yield return Type(Helper);
            Require(panel.SyntaxError == null && panel.IsApplied, "the library back to helper");

            // Renaming the library's helper: B's call follows, in B's code and in B's editor.
            yield return Type(Helper.Replace("def helper", "def fire"));
            Require(panel.IsApplied && sim.Board.Functions.ContainsKey("fire"), "the library's helper renamed fire: " + Status);
            Require(Code(b) == Calls(B, "fire"), "B's applied code calls fire():\n" + Code(b));
            yield return Open(b);
            Require(panel.PythonText == Calls(B, "fire") && panel.IsApplied && panel.Squiggles.Count == 0, "B's editor shows fire() with no error:\n" + panel.PythonText);

            // The library's panel on the battle screen: its function row.
            editor.Close(false);
            yield return Wait(.6);
            yield return Shot("2026-12-04_라이브러리 패널");
        }
        static IEnumerator OpenLibrary()
        {
            editor.Close(false); editor.OpenBoard();
            if (!editor.EditingBoard) throw new Exception("the library did not open");
            panel.SetMode(CodingMode.Python);
            yield return Wait(.4);
        }

        static IEnumerator Shot(string name)
        {
            bool saved = false;
            Directory.CreateDirectory("Report");
            var host = EditorCapture.Screen(Path.Combine("Report", name + ".png"), () => saved = true);
            for (double end = EditorApplication.timeSinceStartup + 30; !saved && EditorApplication.timeSinceStartup < end;) yield return null;
            if (host) UnityEngine.Object.DestroyImmediate(host);
            if (!saved) throw new Exception("no frame captured for " + name);
            Log("shot Report/" + name + ".png at " + Screen.width + "x" + Screen.height);
        }
    }
}
