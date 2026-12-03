using UnityEditor;
using UnityEngine;

namespace CodingGame.Art.EnemyRobots
{
    [CustomEditor(typeof(QueueTurnPreview))]
    public sealed class QueueTurnPreviewEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var preview=(QueueTurnPreview)target;
            EditorGUILayout.HelpBox("Play 모드 없이 Game 뷰에서 각 칸의 코너 회전을 볼 수 있습니다. 실제 전투 경로와의 연결은 별도입니다.",MessageType.Info);
            if(GUILayout.Button("회전 테스트 보기",GUILayout.Height(28))){preview.ShowTestView(true);EditorUtility.SetDirty(preview);}
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button(preview.running?"일시정지":"재생")){preview.running=!preview.running;EditorUtility.SetDirty(preview);}
                if(GUILayout.Button("처음부터")){preview.Restart();EditorUtility.SetDirty(preview);}
                if(GUILayout.Button("비교 화면으로 복귀")){preview.ShowTestView(false);preview.running=false;EditorUtility.SetDirty(preview);}
            }
            EditorGUI.BeginChangeCheck();DrawDefaultInspector();if(EditorGUI.EndChangeCheck())preview.Evaluate();
            if(preview.follower&&preview.follower.Length>0)
            {
                EditorGUI.BeginChangeCheck();float value=EditorGUILayout.Slider("경로 위치",Mathf.Repeat(preview.distance,preview.follower.Length),0,preview.follower.Length);
                if(EditorGUI.EndChangeCheck()){preview.running=false;preview.distance=value;preview.Evaluate();EditorUtility.SetDirty(preview);}
            }
        }
    }
}
