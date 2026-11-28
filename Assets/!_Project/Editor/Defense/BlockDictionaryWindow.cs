using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Edits the in-game block dictionary (DefenseBlockHelp on the BlockHelpUI module's prefab, so Defense.unity and UI.unity
    // both get it): drag rows to change the list order, edit title/description/example in place. Entry order and the
    // buttons' sibling order are kept in sync. 저장 writes the prefab.
    public sealed class BlockDictionaryWindow : EditorWindow
    {
        GameObject root;
        DefenseBlockHelp help;
        SerializedObject data;
        ReorderableList list;
        Vector2 scroll;
        bool dirty;

        [MenuItem("Tools/Develop/blockDict")]
        static void Open() => GetWindow<BlockDictionaryWindow>("블록 도감");

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorGUILayout.HelpBox("Play 중에는 편집할 수 없습니다. Play를 종료하세요.", MessageType.Info); return; }
            if (!help) Bind();
            if (!help) { EditorGUILayout.HelpBox(UIModules.BlockHelpPrefab + "가 없습니다.", MessageType.Info); return; }
            data.Update();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();
            list.DoLayoutList();
            dirty |= EditorGUI.EndChangeCheck();
            EditorGUILayout.EndScrollView();
            data.ApplyModifiedProperties();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!dirty))
                    if (GUILayout.Button("저장", GUILayout.Width(100))) { PrefabUtility.SaveAsPrefabAsset(root, UIModules.BlockHelpPrefab); dirty = false; }
            }
        }

        void Bind()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(UIModules.BlockHelpPrefab)) return;
            root = PrefabUtility.LoadPrefabContents(UIModules.BlockHelpPrefab);
            help = root.GetComponent<DefenseBlockHelp>();
            data = new SerializedObject(help);
            var entries = data.FindProperty("entries");
            list = new ReorderableList(data, entries, true, true, false, false)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "순서 = 게임 도감 목록 순서 (드래그로 변경)"),
                elementHeightCallback = i => Height(entries.GetArrayElementAtIndex(i)),
                drawElementCallback = (rect, i, active, focused) => Draw(rect, i, entries.GetArrayElementAtIndex(i)),
                onReorderCallback = _ => SyncSiblings(entries),
            };
        }
        void OnDisable() { if (root) PrefabUtility.UnloadPrefabContents(root); root = null; help = null; }

        static float Line => EditorGUIUtility.singleLineHeight + 2;
        static float Area(SerializedProperty p) => EditorGUI.GetPropertyHeight(p, true) + 2;
        float Height(SerializedProperty e) =>
            e.isExpanded ? Line + Area(e.FindPropertyRelative("description")) + Area(e.FindPropertyRelative("example")) + 6 : Line + 2;

        void Draw(Rect rect, int index, SerializedProperty e)
        {
            var title = e.FindPropertyRelative("title");
            var row = new Rect(rect.x + 10, rect.y + 1, rect.width - 10, EditorGUIUtility.singleLineHeight);
            var kind = e.FindPropertyRelative("kind");
            e.isExpanded = EditorGUI.Foldout(new Rect(row.x, row.y, 150, row.height), e.isExpanded, $"{index + 1}. {kind.enumDisplayNames[kind.enumValueIndex]}", true);
            EditorGUI.PropertyField(new Rect(row.x + 155, row.y, row.width - 155, row.height), title, GUIContent.none);
            if (!e.isExpanded) return;
            foreach (var name in new[] { "description", "example" })
            {
                var p = e.FindPropertyRelative(name); row.y += Line;
                row.height = EditorGUI.GetPropertyHeight(p, true);
                EditorGUI.PropertyField(row, p, new GUIContent(name == "description" ? "설명" : "예시"), true);
                row.y += row.height - EditorGUIUtility.singleLineHeight;
                row.height = EditorGUIUtility.singleLineHeight;
            }
        }

        // The list UI follows the buttons' sibling order, so move the buttons into the slots the entries now occupy.
        void SyncSiblings(SerializedProperty entries)
        {
            data.ApplyModifiedProperties();
            var buttons = Enumerable.Range(0, entries.arraySize)
                .Select(i => ((UnityEngine.UI.Button)entries.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue).transform).ToArray();
            var slots = buttons.Select(b => b.GetSiblingIndex()).OrderBy(s => s).ToArray();
            for (int i = 0; i < buttons.Length; i++) buttons[i].SetSiblingIndex(slots[i]);
            dirty = true;
        }
    }
}
