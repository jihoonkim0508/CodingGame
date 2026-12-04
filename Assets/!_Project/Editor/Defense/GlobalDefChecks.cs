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
    // Def cards shared by every robot (2026-12-04), in the real editor: robot B calls robot A's def with no error, another
    // robot's own function and a taken name are refused (the robot keeps its code), and renaming A's def in its header takes
    // B's call along. Pictures go to Report/.
    // Batchmode: -executeMethod CodingGame.Defense.Editor.GlobalDefChecks.Run (no -quit).
    [InitializeOnLoad]
    public static class GlobalDefChecks
    {
        const string Running = "CodingGame.GlobalDefs.Check", LogPath = "TestResults/Editor/global-defs.log";
        static readonly System.Collections.Generic.Stack<IEnumerator> run = new System.Collections.Generic.Stack<IEnumerator>();
        static GlobalDefChecks() { EditorApplication.update += Tick; }
        [MenuItem("Tools/Develop/Verify Global Functions (def 공유)")]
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
                else { run.Pop(); if (run.Count == 0) End("PASS global defs: call across robots, own functions private, taken names refused, rename follows"); }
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
            string A = "robot_" + a, B = "robot_" + b, calls = "def " + B + "():\n    while True:\n        helper()\n";

            yield return Open(a);
            yield return Type("def " + A + "():\n    wait(1)\n\ndef helper():\n    e = get_nearest_enemy()\n    shoot(e)\n");
            Require(sim.FindRobot(a).Program?.Functions.ContainsKey("helper") == true, "A has the helper def: " + Status + " | " + panel.PythonText);

            // B calls A's helper: no error, applied.
            yield return Open(b);
            yield return Type(calls);
            Require(panel.IsApplied && panel.SyntaxError == null && panel.Squiggles.Count == 0 && Code(b) == calls, "B's call to A's helper is no error and is applied: " + Status);
            yield return Shot("def 공유 - 다른 로봇 함수 부르기");

            // A robot's own function is its own: B calling A's is an error.
            yield return Type("def " + B + "():\n    " + A + "()\n");
            Require(!panel.IsApplied && Status.Contains("다른 로봇의 함수"), "calling another robot's own function is an error: " + Status);
            yield return Type(calls);
            Require(panel.IsApplied && Code(b) == calls, "B back to its call");

            // A taken name (a second helper, or A's own function's name) is not saved: B keeps its code.
            yield return Type("def " + B + "():\n    helper()\n\ndef helper():\n    wait(1)\n");
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 4 && panel.SyntaxError.Message.Contains("이미 있어요") && Code(b) == calls, "a second helper is refused: " + panel.SyntaxError?.Text);
            yield return Type("def " + A + "():\n    while True:\n        helper()\n");
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 1 && panel.SyntaxError.Message.Contains("이미 있어요") && sim.FindRobot(b).Program.Name == B, "A's own name is refused for B: " + panel.SyntaxError?.Text);
            yield return Type(calls);
            Require(panel.SyntaxError == null && panel.IsApplied, "B back to its call");

            // A's own function's name put into B (not typed as a rename): refused all the same, B keeps its code.
            panel.LoadProgram(A, PythonTreeParser.Parse("while True:\n    helper()\n"));
            yield return Wait(.4);
            Require(!panel.IsApplied && Status.Contains("이미 있어요") && sim.FindRobot(b).Program.Name == B && Code(b) == calls, "A's own name loaded into B is refused: " + Status);
            yield return Shot("파이썬 이름 겹침 - 다른 로봇 본함수 이름");
            panel.LoadProgram(B, sim.FindRobot(b).Program.CopyBlocks()); panel.SetMode(CodingMode.Python);
            yield return Wait(.4);
            Require(panel.IsApplied && Code(b) == calls, "B back on its own code: " + Status);
            // A def named like a command: refused, B keeps its code.
            yield return Type(calls + "\ndef shoot():\n    wait(1)\n");
            Require(!panel.IsApplied && Status.Contains("'shoot'은 이미 있는 명령 이름이라 함수 이름으로 쓸 수 없어요") && Code(b) == calls, "a def named shoot is refused: " + Status);
            yield return Shot("파이썬 이름 겹침 - 명령 이름");
            yield return Type(calls);
            Require(panel.SyntaxError == null && panel.IsApplied, "B back to its call");

            // Renaming A's helper in its header: B's call follows, in B's code and in B's editor.
            yield return Open(a);
            yield return Type("def " + A + "():\n    wait(1)\n\ndef fire():\n    e = get_nearest_enemy()\n    shoot(e)\n");
            Require(panel.IsApplied && sim.FindRobot(a).Program.Functions.ContainsKey("fire"), "A's helper renamed fire");
            string renamed = calls.Replace("helper()", "fire()");
            Require(Code(b) == renamed, "B's applied code calls fire():\n" + Code(b));
            yield return Open(b);
            Require(panel.PythonText == renamed && panel.IsApplied && panel.Squiggles.Count == 0, "B's editor shows fire() with no error:\n" + panel.PythonText);
            yield return Shot("def 공유 - 이름 바꾸면 다른 로봇 호출도 바뀜");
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
