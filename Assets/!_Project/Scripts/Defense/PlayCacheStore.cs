using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // Writes a play recording as one Resources/Dev/PlayCache_<stage>.json per stage, merged with the file already there.
    // Shared by Tools/Develop/캐시 제작 (PlayCacheWindow) and the F1 panel's 캐싱 불러오기 (DefenseBattle.DeveloperLoadCache).
    public static class PlayCacheStore
    {
        public const string Folder = "Assets/!_Project/Resources/Dev";

        // What was written, for the window.
        public static string Write(PlayRecording recording, string folder = Folder) => recording == null || recording.Steps.Count == 0 ? "저장할 대사가 없습니다." :
            Write(recording.Files(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")), folder);
        public static string Write(PlayCacheFile[] files, string folder = Folder)
        {
            Directory.CreateDirectory(folder);
            var lines = files.Select(file =>
            {
                string path = $"{folder}/PlayCache_{file.stage}.json";
                var old = File.Exists(path) ? JsonUtility.FromJson<PlayCacheFile>(File.ReadAllText(path)) : null;
                var merged = PlayLog.Merge(old, file);
                File.WriteAllText(path, JsonUtility.ToJson(merged, true));
                return $"PlayCache_{file.stage}.json: 이번 {file.steps.Length}개, 전체 {merged.steps.Length}개";
            }).ToArray();
#if UNITY_EDITOR
            if (folder.StartsWith("Assets/")) UnityEditor.AssetDatabase.Refresh();
#endif
            string summary = string.Join("\n", lines);
            Debug.Log("[캐시 제작] 저장\n" + summary);
            return summary;
        }
    }
}
