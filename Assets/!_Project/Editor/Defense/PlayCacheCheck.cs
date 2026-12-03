using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Which play caches are out of date (DefenseBattle.CacheStale: another fingerprint, or a mark whose headless replay no
    // longer ends on its recorded digest, which is how a change in code shows). Lists each stage and the first thing that
    // differs; a batchmode run exits 1 when any is stale. Re-make them with Tools/record-play-caches.sh or the 캐시 제작 window.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.PlayCacheCheck.Run -logFile check.log
    [InitializeOnLoad]
    public static class PlayCacheCheck
    {
        const string Running = "CodingGame.PlayCacheCheck", LogPath = "TestResults/Editor/play-cache-check.log";
        static bool stale;

        static PlayCacheCheck()
        {
            EditorApplication.update += Tick;
            // Quitting from inside Play mode crashed the Editor on the way out: quit once it is back in Edit mode (ScreenTour.Tick).
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Running + ".done", false)) return;
                SessionState.EraseBool(Running + ".done");
                if (Application.isBatchMode) { FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes"); EditorApplication.delayCall += () => EditorApplication.Exit(stale ? 1 : 0); }
            };
        }

        [MenuItem("Tools/Develop/캐시 오래됨 검사")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START play cache check\n");
            SessionState.SetBool(Running, true);
            DevTest.PlayDefense(1, 1, false);
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready || GameFlow.Loading) return;
            SessionState.SetBool(Running, false);
            var battle = DevTest.Battle;
            var late = Enumerable.Range(1, DefenseBattle.PrototypeLastStage).Where(stage =>
            {
                string why;
                try { why = battle.CacheStale(stage); } catch (System.Exception error) { why = "검사 실패: " + error; }
                Log($"[PlayCache] 스테이지 {stage}: " + (why == null ? "최신" : "오래됨 · " + why));
                return why != null;
            }).ToArray();
            stale = late.Length > 0;
            Log(stale ? $"STALE 스테이지 {string.Join(", ", late)}: Tools/record-play-caches.sh로 다시 제작하세요" : "FRESH every stage's cache replays to its recorded play");
            SessionState.SetBool(Running + ".done", true);
            EditorApplication.isPlaying = false;
        }

        static void Log(string line)
        {
            File.AppendAllText(LogPath, line + "\n");
            if (line.StartsWith("STALE")) Debug.LogError(line); else Debug.Log(line);
        }
    }
}
