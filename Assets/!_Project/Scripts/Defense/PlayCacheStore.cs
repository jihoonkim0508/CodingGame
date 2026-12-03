using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // Writes the ideal play's recording as one Resources/Dev/PlayCache_<stage>.json per stage, each replacing the stage's file
    // (an old file's marks would belong to a play that no longer is). Only the lesson runners' passing recordings come here
    // (BeginnerLessonChecks.RecordStage*Cache); the F1 panel and the 캐시 제작 window only read and start those.
    public static class PlayCacheStore
    {
        public const string Folder = "Assets/!_Project/Resources/Dev";

        // What was written.
        public static string Write(PlayRecording recording, string folder = Folder) => recording == null || recording.Steps.Count == 0 ? "저장할 대사가 없습니다." :
            Write(recording.Files(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")), folder);
        public static string Write(PlayCacheFile[] files, string folder = Folder)
        {
            Directory.CreateDirectory(folder);
            var lines = files.Select(file =>
            {
                File.WriteAllText($"{folder}/PlayCache_{file.stage}.json", JsonUtility.ToJson(file, true));
                return $"PlayCache_{file.stage}.json: {file.steps.Length}개";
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
