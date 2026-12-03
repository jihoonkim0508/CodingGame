using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Tools/Develop/캐시 제작: the play cache is made from the ideal play alone, never from a person's play. A button runs
    // that stage's level-0 lesson run (BeginnerLessonChecks.RecordStage*Cache) in this editor: it goes into Play mode, plays
    // the lessons as they should go and, once the run passes, writes Resources/Dev/PlayCache_<stage>.json over the old file.
    // Redo it whenever work changes the play (the F1 panel and Defense/PlayCacheCheck say which caches are out of date).
    public sealed class PlayCacheWindow : EditorWindow
    {
        [MenuItem("Tools/Develop/캐시 제작")]
        static void Open() => GetWindow<PlayCacheWindow>("캐시 제작");

        void OnGUI()
        {
            EditorGUILayout.HelpBox("이상적인 플레이(레벨 0 수업 러너)를 자동으로 돌려 캐시를 만듭니다. 통과한 실행만 " +
                "Assets/!_Project/Resources/Dev/PlayCache_<스테이지>.json을 새로 씁니다. 전투·수업·데이터·코드를 고친 뒤에는 다시 제작하세요.", MessageType.None);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using (new EditorGUILayout.HorizontalScope())
                    for (int stage = 1; stage <= 4; stage++)
                        if (GUILayout.Button($"{stage}스테이지 제작", GUILayout.Height(32))) BeginnerLessonChecks.RecordFrom(stage.ToString());
                if (GUILayout.Button("전체 제작 (1 → 4스테이지)", GUILayout.Height(32))) BeginnerLessonChecks.RecordAllCaches();
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorGUILayout.LabelField("제작 중 · Play를 끄면 중단됩니다 (결과: TestResults/Editor/beginner-lessons.log)");
        }
    }
}
