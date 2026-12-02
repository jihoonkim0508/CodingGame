using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The player's function blocks in CodeEditorUI.prefab's palette (2026-12-02), made from blocks already there, at the end of
    // 제어: `def [name] ( ):` from `while [ ]:` with the header row and colour of the robot's own card (placed, it is drawn as
    // that card), and `[name] ( )` from slash() with a for-each's name field. Rerunnable: a block the palette has is kept.
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIModules.BuildFunctionBlocks -quit
    public static partial class UIModules
    {
        public static void BuildFunctionBlocks()
        {
            var root = PrefabUtility.LoadPrefabContents(CodeEditorPrefab);
            try
            {
                var panel = root.GetComponentInChildren<CommandCodingPanel>(true);
                Check(panel, "CodeEditorUI's CommandCodingPanel");
                var so = new SerializedObject(panel);
                var palette = so.FindProperty("palette");
                CommandBlockView View(int i) => (CommandBlockView)palette.GetArrayElementAtIndex(i).FindPropertyRelative("view").objectReferenceValue;
                int CategoryAt(int i) => palette.GetArrayElementAtIndex(i).FindPropertyRelative("category").intValue;
                CommandBlockView Find(BlockKind kind) => Enumerable.Range(0, palette.arraySize).Select(View).FirstOrDefault(v => v && v.BaseKind == kind);
                int control = Enumerable.Range(0, palette.arraySize).Where(i => View(i).BaseKind == BlockKind.WhileCondition).Select(CategoryAt).First();
                CommandBlockView Add(BlockKind kind, BlockKind from)
                {
                    var source = Find(from); Check(source, "the palette's " + from + " block");
                    // Under the last block of 제어 (and under def, for the call).
                    var last = Enumerable.Range(0, palette.arraySize).Where(i => CategoryAt(i) == control).Select(View).OrderBy(v => v.transform.GetSiblingIndex()).Last();
                    var copy = Object.Instantiate(source.gameObject, last.transform.parent);
                    copy.name = kind.ToString();
                    copy.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);
                    var view = copy.GetComponent<CommandBlockView>();
                    palette.arraySize++;
                    var item = palette.GetArrayElementAtIndex(palette.arraySize - 1);
                    item.FindPropertyRelative("view").objectReferenceValue = view;
                    item.FindPropertyRelative("category").intValue = control;
                    return view;
                }
                // The block's name field, with the block's own right-click and drag forwarding.
                void Name(CommandBlockView view, BlockKind kind, TMP_InputField input)
                {
                    input.text = "func_1";
                    var click = input.GetComponent<CommandBlockContextClick>();
                    if (!click) click = input.gameObject.AddComponent<CommandBlockContextClick>();
                    var forward = new SerializedObject(click); forward.FindProperty("block").objectReferenceValue = view; forward.ApplyModifiedPropertiesWithoutUndo();
                    var fields = new SerializedObject(view);
                    fields.FindProperty("kind").intValue = (int)kind;
                    fields.FindProperty("input").objectReferenceValue = input;
                    fields.FindProperty("arguments").arraySize = 0;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!Find(BlockKind.Def))
                {
                    var card = so.FindProperty("defBlock").objectReferenceValue as CommandBlockShape;
                    var functionName = so.FindProperty("functionName").objectReferenceValue as TMP_InputField;
                    Check(card && functionName, "the robot's own def card and its name field");
                    var titleBar = functionName.transform.parent;
                    var view = Add(BlockKind.Def, BlockKind.WhileCondition);
                    var header = view.transform.Find("Header");
                    foreach (var old in header.Cast<Transform>().ToList()) Object.DestroyImmediate(old.gameObject);
                    foreach (var part in new[] { "Def", functionName.name, "Colon" })
                        Object.Instantiate(titleBar.Find(part).gameObject, header).name = part;
                    header.GetComponent<HorizontalLayoutGroup>().spacing = titleBar.GetComponent<HorizontalLayoutGroup>().spacing;
                    Name(view, BlockKind.Def, header.GetComponentInChildren<TMP_InputField>(true));
                    view.GetComponent<CommandBlockShape>().color = card.color;
                    // The card's dark panel is the body's ground, with the room the robot's own card keeps for an empty function.
                    view.Body.GetComponent<Image>().color = Color.clear;
                    var body = new SerializedObject(view.Body); body.FindProperty("minimumWidth").floatValue = 160; body.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!Find(BlockKind.Call))
                {
                    var view = Add(BlockKind.Call, BlockKind.Slash);
                    var header = view.transform.Find("Header");
                    header.GetComponentInChildren<TMP_Text>(true).text = "( )";
                    var field = Object.Instantiate(Find(BlockKind.ForEach).transform.Find("Header/VariableName").gameObject, header);
                    field.name = "FunctionName"; field.transform.SetSiblingIndex(0);
                    Name(view, BlockKind.Call, field.GetComponent<TMP_InputField>());
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, CodeEditorPrefab, out bool saved);
                Check(saved, CodeEditorPrefab + " not saved");
                Debug.Log("[UIModules] function blocks in " + CodeEditorPrefab + ": " + string.Join(", ", Enumerable.Range(0, palette.arraySize).Where(i => CategoryAt(i) == control).Select(i => View(i).name)));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
