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

                var window = (RectTransform)panel.transform;
                var workspace = (RectTransform)program.GetComponentInParent<ScrollRect>(true).transform;

                if (!Has("defBlock")) Set("defBlock", DefBlock(program.Rect, functionName));
                if (so.FindProperty("modeTabs").arraySize == 0)
                {
                    var tabs = ModeTabs(workspace, window.Find("Automatic").GetComponent<Button>());
                    var p = so.FindProperty("modeTabs"); p.arraySize = tabs.Length;
                    for (int i = 0; i < tabs.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i];
                }
                if (!Has("library"))
                {
                    var first = (CommandBlockView)so.FindProperty("palette").GetArrayElementAtIndex(0).FindPropertyRelative("view").objectReferenceValue;
                    var list = first.transform.parent.GetComponentInParent<ScrollRect>(true);
                    Set("library", list.TryGetComponent<CanvasGroup>(out var group) ? group : list.gameObject.AddComponent<CanvasGroup>());
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                Check(so.FindProperty("modeTabs").arraySize == 3, "CommandCodingPanel's three mode tabs");
                foreach (var field in new[] { "defBlock", "library" })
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

        // 자연어, 블록, 파이썬 at the right end of the 코딩 작업 공간 header in the look of the header's buttons (look: 비우기), their
        // icons hidden, in the colours of a tab not chosen (the panel colours the chosen one).
        static Button[] ModeTabs(RectTransform workspace, Button look)
        {
            string[] names = { "자연어", "블록", "파이썬" };
            var row = new GameObject("ModeTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            row.SetParent(workspace.parent, false); // Editor, the card whose header holds WorkspaceLabel
            row.anchorMin = row.anchorMax = row.pivot = Vector2.one;
            row.sizeDelta = new Vector2(3 * 78 + 2 * 6, 34);
            row.anchoredPosition = new Vector2(-22, -8);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6; layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var tabs = new Button[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var tab = Object.Instantiate(look, row);
                tab.name = "Tab" + (CodingMode)i;
                tab.onClick.RemoveAllListeners();
                foreach (Transform child in tab.transform) if (!child.GetComponent<TMP_Text>()) child.gameObject.SetActive(false);
                var size = tab.GetComponent<LayoutElement>();
                if (!size) size = tab.gameObject.AddComponent<LayoutElement>();
                ((RectTransform)tab.transform).sizeDelta = new Vector2(78, 34);
                size.minWidth = size.preferredWidth = 78; size.minHeight = size.preferredHeight = 34; size.flexibleWidth = 0;
                var label = tab.GetComponentInChildren<TMP_Text>(true);
                label.text = names[i];
                label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one; label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.alignment = TextAlignmentOptions.Center;
                if (tab.targetGraphic) tab.targetGraphic.color = new Color(.08f, .15f, .21f);
                label.color = new Color(.85f, .94f, 1);
                tabs[i] = tab;
            }
            return tabs;
        }
    }
}
