using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Pictures of the library (2026-12-04) into Report/2026-12-04/: 4-3's lesson as it opens, the library panel with
    // shoot_centipede() (4-4's wave table row), and that battle with the ranged robots calling it.
    // Batchmode: -executeMethod CodingGame.Defense.Editor.LibraryShots.Run (no -quit; log TestResults/Editor/library-shots.log).
    [InitializeOnLoad]
    public static class LibraryShots
    {
        const string Running = "CodingGame.LibraryShots", LogPath = "TestResults/Editor/library-shots.log", Folder = "Report/2026-12-04";
        static readonly System.Collections.Generic.Stack<IEnumerator> run = new System.Collections.Generic.Stack<IEnumerator>();
        static LibraryShots() { EditorApplication.update += Tick; }
        [MenuItem("Tools/Develop/Library Pictures (라이브러리 사진)")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START library shots\n");
            SessionState.SetBool(Running, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "LibraryShots");
            DevTest.JumpTutorial(4, 3, 0);
        }
        static void Log(string line) { File.AppendAllText(LogPath, line + "\n"); Debug.Log("[LibraryShots] " + line); }
        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            try
            {
                if (run.Count == 0) run.Push(Steps());
                var top = run.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) run.Push(inner); }
                else { run.Pop(); if (run.Count == 0) End("PASS library shots"); }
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
        static IEnumerator Wait(double seconds) { for (double end = EditorApplication.timeSinceStartup + seconds; EditorApplication.timeSinceStartup < end;) yield return null; }
        static IEnumerator Until(Func<bool> done, double seconds, string what)
        {
            for (double end = EditorApplication.timeSinceStartup + seconds; !done();) { if (EditorApplication.timeSinceStartup > end) throw new Exception("timed out: " + what); yield return null; }
        }

        static IEnumerator Steps()
        {
            // 4-3's lesson, its first line on screen.
            yield return Until(() => DevTest.Battle.Simulation.Setup.Stage == 4 && DevTest.Sim.WaveIndex == 2 && DevTest.Battle.Tutorial.EditorSynced, 60, "4-3's lesson");
            yield return Wait(2.5);
            yield return Shot("2026-12-04_라이브러리 수업 첫 화면");

            // 4-4 from the wave table, the lessons off: the library holds shoot_centipede() and shoot_leaf().
            DevTest.PlayDefense(4, 4, false);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading && DevTest.Sim.WaveIndex == 3, 120, "4-4");
            yield return Wait(1);
            var battle = DevTest.Battle;
            Log("cache: " + battle.DeveloperLoadCache());
            yield return Wait(1.5);
            if (!battle.Simulation.Board.Functions.ContainsKey("shoot_centipede")) throw new Exception("4-4's library has no shoot_centipede: " + battle.Simulation.Board.Source);
            yield return Shot("2026-12-04_라이브러리 패널 shoot_centipede");

            // The battle: the ranged robots call it.
            DevTest.StartWave();
            yield return Wait(9);
            yield return Shot("2026-12-04_원거리 로봇이 라이브러리 함수로 지네 공격");
        }

        static IEnumerator Shot(string name)
        {
            bool saved = false;
            Directory.CreateDirectory(Folder);
            var host = EditorCapture.Screen(Path.Combine(Folder, name + ".png"), () => saved = true);
            for (double end = EditorApplication.timeSinceStartup + 30; !saved && EditorApplication.timeSinceStartup < end;) yield return null;
            if (host) UnityEngine.Object.DestroyImmediate(host);
            if (!saved) throw new Exception("no frame captured for " + name);
            Log("shot " + Folder + "/" + name + ".png at " + Screen.width + "x" + Screen.height);
        }
    }
}
