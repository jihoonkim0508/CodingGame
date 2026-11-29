using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The code editor's inner parts that CommandCodingPanel built in code at run time (2026-11-29), made once in
    // CodeEditorUI.prefab as the panel made them, so they can be edited there; the panel's references are wired. Rerunnable: a
    // part the prefab has already is kept. BuildCodeEditor runs it; on its own, batchmode:
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIModules.BuildCodeEditorParts -quit
    public static partial class UIModules
    {
        public static void BuildCodeEditorParts()
        {
            var root = PrefabUtility.LoadPrefabContents(CodeEditorPrefab);
            try
            {
                var panel = root.GetComponentInChildren<CommandCodingPanel>(true);
                Check(panel, "CodeEditorUI's CommandCodingPanel");
                var so = new SerializedObject(panel);
                T Field<T>(string name) where T : Object => so.FindProperty(name).objectReferenceValue as T;
                bool Has(string name) => so.FindProperty(name).objectReferenceValue;
                void Set(string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
                var program = Field<CommandDropZone>("program");
                var functionName = Field<TMP_InputField>("functionName");
                Check(program && functionName, "the panel's program and name field");

                if (!Has("defBlock")) Set("defBlock", DefBlock(program.Rect, functionName));

                so.ApplyModifiedPropertiesWithoutUndo();
                foreach (var field in new[] { "defBlock" })
                    Check(so.FindProperty(field).objectReferenceValue is Component c && c.transform.IsChildOf(root.transform), "CommandCodingPanel." + field + " inside the module");
                PrefabUtility.SaveAsPrefabAsset(root, CodeEditorPrefab, out bool saved);
                Check(saved, CodeEditorPrefab + " not saved");
                Debug.Log("[UIModules] code editor parts in " + CodeEditorPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // The def robot_N(): block, the program's first child (drawn under the code), the colour of while's and if's; the name
        // row that sat over the code area is its header, and the code area grows up into the row's old place.
        static CommandBlockShape DefBlock(RectTransform program, TMP_InputField functionName)
        {
            var def = new GameObject("DefBlock", typeof(RectTransform), typeof(CanvasRenderer), typeof(CommandBlockShape)).GetComponent<CommandBlockShape>();
            var rect = def.rectTransform;
            rect.SetParent(program, false); rect.SetAsFirstSibling();
            def.Configure(BlockSlotKind.Statement, true, true);
            def.color = UITheme.BlockCategories[0];
            var titleBar = (RectTransform)functionName.transform.parent;
            var divider = titleBar.parent ? titleBar.parent.Find("HeaderDivider") as RectTransform : null;
            var area = program.GetComponentInParent<ScrollRect>(true);
            if (divider && area && divider.parent == titleBar.parent && area.transform.parent == titleBar.parent)
            {
                float freed = titleBar.anchoredPosition.y + titleBar.rect.height * (1 - titleBar.pivot.y) - divider.anchoredPosition.y - 4;
                divider.anchoredPosition += new Vector2(0, freed);
                ((RectTransform)area.transform).offsetMax += new Vector2(0, freed);
            }
            titleBar.SetParent(rect, false);
            // Wide enough for any name (the panel fits the field to it); the block is as wide as what is shown.
            CommandBlockView.Place(titleBar, 14, 6, 600, CommandCodingPanel.DefHeader - 12);
            // Where the panel puts it round an empty program; it follows the code from then on.
            var origin = CommandCodingPanel.DefOrigin;
            float width = Mathf.Max(LayoutUtility.GetPreferredWidth(titleBar) + 28, CommandBlockShape.ControlSpineWidth + 160);
            CommandBlockView.Place(rect, origin.x, -origin.y, width, CommandCodingPanel.DefHeader + CommandCodingPanel.DefEmptyMouth + CommandBlockShape.ControlFooterHeight);
            return def;
        }
    }
}
