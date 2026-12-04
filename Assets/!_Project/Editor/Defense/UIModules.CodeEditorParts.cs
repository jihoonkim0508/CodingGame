using System.Linq;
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

                if (!Has("pythonInput"))
                {
                    var input = PythonInput(workspace, UITheme.Code);
                    var text = input.textComponent.transform;
                    Set("pythonInput", input);
                    Set("currentLine", text.Find("CurrentLine").GetComponent<Image>());
                    Set("coloured", text.Find("Coloured").GetComponent<TMP_Text>());
                    Set("lineNumbers", text.Find("LineNumbers").GetComponent<TMP_Text>());
                    Set("squiggles", text.Find("Squiggles").GetComponent<CodeSquiggles>());
                }
                var page = Field<TMP_InputField>("pythonInput");
                var codeFont = UITheme.Code; // D2Coding, the code blocks' font: the page, its layers and its pop-ups (2026-12-02)
                if (!Has("completionBox"))
                {
                    var list = Popup("Completion", page.transform);
                    Set("completionBox", list); Set("completionItem", CompletionRow(list, codeFont));
                    var hint = Popup("ParameterHint", page.transform);
                    var line = new GameObject("Hint", typeof(RectTransform), typeof(LayoutElement));
                    line.transform.SetParent(hint, false); line.GetComponent<LayoutElement>().preferredHeight = 32;
                    Set("hintBox", hint); Set("hintLabel", PopupText(line.transform, "wait(초)  <color=#9D9D9D>〔초〕 초 기다리기</color>", codeFont));
                }

                if (!Has("gutterMark")) Set("gutterMark", GutterMark(page.textComponent.rectTransform));
                if (!Has("tip")) { var tip = Tip(window); Set("tip", tip); Set("tipLabel", tip.GetComponentInChildren<TMP_Text>(true)); }
                if (!Has("menu"))
                {
                    var (menu, box, item, note) = Menu(window);
                    Set("menu", menu); Set("menuBox", box); Set("menuItem", item); Set("menuNote", note);
                }
                if (so.FindProperty("tabDots").arraySize == 0)
                {
                    var buttons = so.FindProperty("categoryButtons");
                    var tabs = Enumerable.Range(0, buttons.arraySize).Select(i => (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                    var first = (CommandBlockView)so.FindProperty("palette").GetArrayElementAtIndex(0).FindPropertyRelative("view").objectReferenceValue;
                    var dots = Palette(tabs, (RectTransform)first.transform.parent);
                    var p = so.FindProperty("tabDots"); p.arraySize = dots.Length;
                    for (int i = 0; i < dots.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = dots[i];
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                Check(so.FindProperty("modeTabs").arraySize == 3, "CommandCodingPanel's three mode tabs");
                foreach (var field in new[] { "defBlock", "library", "pythonInput", "currentLine", "coloured", "lineNumbers", "squiggles", "completionBox", "completionItem", "hintBox", "hintLabel", "gutterMark", "tip", "tipLabel", "menu", "menuBox", "menuItem", "menuNote" })
                    Check(so.FindProperty(field).objectReferenceValue is Object o && (o is Component c ? c.transform : ((GameObject)o).transform).IsChildOf(root.transform), "CommandCodingPanel." + field + " inside the module");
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
            // The name reads as part of the header, on the block's own colour (2026-12-01: no box or dark pill of its own).
            foreach (var shape in functionName.GetComponentsInChildren<CommandBlockShape>(true)) shape.color = Color.clear;
            functionName.GetComponent<CanvasRenderer>().cullTransparentMesh = false; // a culled clear box takes no clicks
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

        // The Python tab's page over the code area (hidden), in VS Code Dark+: a #1E1E1E page, #D4D4D4 text, a #858585 line-number
        // gutter, a white caret. The field's own glyphs are clear (it still places the caret and the selection by them); the
        // current line's band, the coloured copy, the line numbers and the underlines are layers on its text, so they scroll
        // with it.
        const float Gutter = 58; // room left of the text for the line numbers and the ! marks
        static TMP_InputField PythonInput(RectTransform workspace, TMP_FontAsset font)
        {
            var root = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            root.name = "PythonInput";
            var box = (RectTransform)root.transform;
            box.SetParent(workspace.parent, false);
            box.SetSiblingIndex(workspace.GetSiblingIndex() + 1);
            box.anchorMin = workspace.anchorMin; box.anchorMax = workspace.anchorMax; box.pivot = workspace.pivot;
            box.anchoredPosition = workspace.anchoredPosition; box.sizeDelta = workspace.sizeDelta;
            var back = root.GetComponent<Image>();
            back.sprite = UITheme.Card; back.type = Image.Type.Sliced; back.color = UITheme.Hex(0x1E1E1E);
            // As a CodeInputField (Enter is only a new line): the field's own data under the other script.
            var made = new SerializedObject(root.GetComponent<TMP_InputField>());
            made.FindProperty("m_Script").objectReferenceValue = MonoImporter.GetAllRuntimeMonoScripts().First(s => s.GetClass() == typeof(CodeInputField));
            made.ApplyModifiedPropertiesWithoutUndo();
            var input = root.GetComponent<TMP_InputField>();
            input.fontAsset = font;
            input.lineType = TMP_InputField.LineType.MultiLineNewline;
            input.richText = false;
            input.restoreOriginalTextOnEscape = false;
            input.resetOnDeActivation = false;
            input.caretWidth = 2; input.customCaretColor = true; input.caretColor = Color.white;
            // Drawn over the coloured text (the panel puts the caret's mesh last, over the current line's band): 60% shows #264F78 on the page.
            input.selectionColor = new Color(0.16993465f, 0.4379085f, 0.70588237f, .6f);
            var area = input.textViewport;
            area.offsetMin = new Vector2(8, 16); area.offsetMax = new Vector2(-22, -16);
            foreach (var text in new[] { input.textComponent, input.placeholder as TMP_Text })
            {
                if (!text) continue;
                text.fontFeatures.Clear(); // no kerning (D2Coding has pairs): every letter as wide
                text.font = font; text.fontSize = 21; text.alignment = TextAlignmentOptions.TopLeft;
                text.textWrappingMode = TextWrappingModes.NoWrap; text.lineSpacing = 18; text.color = UITheme.Hex(0xD4D4D4);
                text.margin = new Vector4(Gutter, 0, 0, 0);
            }
            if (input.placeholder is TMP_Text hint) { hint.text = "여기에 파이썬 코드를 입력하세요. 글자를 치거나 Ctrl+Space를 누르면 자동 완성이 떠요."; hint.color = UITheme.Hex(0x6A6A6A); hint.fontStyle = FontStyles.Normal; }
            var field = input.textComponent;
            field.color = Color.clear;
            RectTransform Layer(GameObject layer)
            {
                var r = (RectTransform)layer.transform; r.SetParent(field.rectTransform, false);
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.pivot = field.rectTransform.pivot;
                return r;
            }
            var currentLine = new GameObject("CurrentLine", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Layer(currentLine.gameObject); currentLine.color = UITheme.Hex(0x2A2D2E); currentLine.raycastTarget = false;
            TMP_Text Copy(string name, TextAlignmentOptions alignment)
            {
                var copy = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                Layer(copy.gameObject);
                copy.fontFeatures.Clear(); copy.font = field.font; copy.fontSize = field.fontSize; copy.lineSpacing = field.lineSpacing; copy.alignment = alignment;
                copy.textWrappingMode = TextWrappingModes.NoWrap; copy.richText = true; copy.raycastTarget = false; copy.margin = field.margin;
                return copy;
            }
            Copy("Coloured", TextAlignmentOptions.TopLeft).color = UITheme.Hex(0xD4D4D4);
            var lineNumbers = Copy("LineNumbers", TextAlignmentOptions.TopRight); lineNumbers.color = UITheme.Hex(0x858585);
            lineNumbers.margin = Vector4.zero; lineNumbers.rectTransform.anchorMax = new Vector2(0, 1); lineNumbers.rectTransform.sizeDelta = new Vector2(Gutter - 14, 0); lineNumbers.rectTransform.pivot = new Vector2(0, lineNumbers.rectTransform.pivot.y);
            var squiggles = new GameObject("Squiggles", typeof(RectTransform), typeof(CodeSquiggles)).GetComponent<CodeSquiggles>();
            Layer(squiggles.gameObject);
            squiggles.raycastTarget = false;
            root.SetActive(false);
            return input;
        }

        // A box under the caret on the Python page (hidden), VS Code's suggest widget: rounded, #252526 with a #454545 edge, its
        // rows stacked as wide as the widest.
        static RectTransform Popup(string name, Transform page)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(CommandProblemFrame), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            box.SetParent(page, false);
            box.anchorMin = box.anchorMax = new Vector2(0, 1); box.pivot = new Vector2(0, 1);
            var frame = box.GetComponent<CommandProblemFrame>(); frame.Width = 1; frame.Radius = 8; frame.color = UITheme.Hex(0x454545); frame.Fill = UITheme.Hex(0x252526); frame.raycastTarget = false;
            var layout = box.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(8, 8, 6, 6); layout.spacing = 2;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            var fit = box.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            box.gameObject.SetActive(false);
            return box;
        }
        // The completion row (the hidden template the panel clones per item): its colour is the chosen row's, its text's an item
        // that works.
        static Image CompletionRow(RectTransform list, TMP_FontAsset font)
        {
            var row = new GameObject("Item", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(list, false);
            var image = row.GetComponent<Image>(); image.color = UITheme.Hex(0x04395E);
            row.GetComponent<LayoutElement>().preferredHeight = 34;
            PopupText(row.transform, "get_nearest_enemy()   <size=80%><color=#9D9D9D>가장 가까운 적</color></size>", font);
            row.SetActive(false);
            return image;
        }
        static TMP_Text PopupText(Transform row, string text, TMP_FontAsset font)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(row, false);
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(10, 0); label.rectTransform.offsetMax = new Vector2(-10, 0);
            label.GetComponent<LayoutElement>().ignoreLayout = true;
            label.fontFeatures.Clear(); label.font = font; label.fontSize = 19; label.richText = true; label.raycastTarget = false; label.color = UITheme.Hex(0xD4D4D4);
            label.textWrappingMode = TextWrappingModes.NoWrap; label.alignment = TextAlignmentOptions.MidlineLeft; label.text = text;
            row.GetComponent<LayoutElement>().preferredWidth = Mathf.Ceil(label.GetPreferredValues(text).x + 24);
            return label;
        }

        // The ! in the gutter (the hidden template the panel copies onto each line with a problem, at its x), as an 오류's: a red
        // circle with a white mark.
        static Button GutterMark(RectTransform text)
        {
            var mark = new GameObject("GutterMark", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            var box = (RectTransform)mark.transform; box.SetParent(text, false);
            box.anchorMin = box.anchorMax = new Vector2(0, 1); box.pivot = new Vector2(.5f, .5f); box.sizeDelta = new Vector2(20, 20);
            box.anchoredPosition = new Vector2(12, -14);
            mark.targetGraphic = mark.GetComponent<Image>(); ((Image)mark.targetGraphic).sprite = UITheme.Circle;
            mark.targetGraphic.color = CommandBlockView.ErrorColor;
            var label = new GameObject("Mark", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(box, false); label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            if (UITheme.Bold) label.font = UITheme.Bold;
            label.text = "!"; label.fontSize = 15; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.color = Color.white;
            mark.gameObject.SetActive(false);
            return mark;
        }

        // The message beside a line with a problem, over the whole editor (hidden), as an 오류's: a red card, white text centred on
        // its glyphs (the line box put Korean text low), room round it (+7 at the bottom: ui_card ends in a 7 px shadow below its
        // fill). The panel sets its text, width and place, and colours an 에러's.
        static RectTransform Tip(RectTransform window)
        {
            var tip = new GameObject("ProblemTip", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            tip.SetParent(window, false);
            tip.pivot = new Vector2(0, .5f);
            var image = tip.GetComponent<Image>(); image.sprite = UITheme.Card; image.type = Image.Type.Sliced; image.raycastTarget = false; image.color = CommandBlockView.ErrorColor;
            var layout = tip.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(14, 14, 8, 15);
            layout.childControlWidth = layout.childControlHeight = true; layout.childAlignment = TextAnchor.MiddleCenter;
            var fit = tip.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(tip, false);
            if (UITheme.Bold) label.font = UITheme.Bold;
            label.fontSize = 18; label.raycastTarget = false; label.color = Color.white; label.textWrappingMode = TextWrappingModes.Normal;
            label.alignment = TextAlignmentOptions.CenterGeoAligned;
            label.text = "공격 대상을 넣어 주세요";
            tip.gameObject.SetActive(false);
            return tip;
        }

        // The right-click menu over the whole editor (hidden, the window's last child): a clear sheet that shuts it on a click
        // anywhere else (the panel turns it off for the red note), the paper box the panel moves to the pointer, a sky button
        // (the hidden template the panel copies per item; 삭제 takes its coral) and the hidden red note for a paste that cannot go.
        static (GameObject menu, RectTransform box, Button item, RectTransform note) Menu(RectTransform window)
        {
            var menu = new GameObject("Block menu", typeof(RectTransform), typeof(Image), typeof(UnityEngine.EventSystems.EventTrigger));
            var root = (RectTransform)menu.transform; root.SetParent(window, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            menu.GetComponent<Image>().color = Color.clear;
            var box = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            box.SetParent(root, false); box.anchorMin = box.anchorMax = new Vector2(.5f, .5f); box.pivot = new Vector2(0, 1);
            var image = box.GetComponent<Image>(); image.sprite = UITheme.Card; image.type = Image.Type.Sliced; image.color = UITheme.Paper;
            var layout = box.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = box.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var item = new GameObject("Item", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            item.transform.SetParent(box, false);
            var size = item.GetComponent<LayoutElement>(); size.preferredWidth = 150; size.preferredHeight = 46;
            var button = item.GetComponent<Button>(); button.targetGraphic = UITheme.Style(item.GetComponent<Image>(), UITheme.Button, UITheme.Sky);
            // 복사 on the button's light face (2026-12-05, '상하 간격은 맞도록 전부 수정해'): ui_button's face is 4 px under its top and
            // 17 over its bottom, its 56 px of borders shrunk to the 46-high item (UITheme.FaceInsets).
            MenuText(item.transform, "복사", 22, Color.white, new Vector2(17, 4) * (46f / 56));
            item.SetActive(false);

            var note = new GameObject("Note", typeof(RectTransform), typeof(LayoutElement));
            note.transform.SetParent(box, false);
            var noteSize = note.GetComponent<LayoutElement>(); noteSize.preferredWidth = 330; noteSize.preferredHeight = 44;
            MenuText(note.transform, "블록이 없어서 배치할 수 없어요.", 20, UITheme.Hex(0xE03131));
            note.SetActive(false);
            menu.SetActive(false);
            return (menu, box, button, (RectTransform)note.transform);
        }
        // The block list as the panel once set it on start (play feedback: no padding looked cramped; the list's edge clipped the
        // blocks' outlines, drawn 3 px outside them): tab names in Jalnan with a dot of their blocks' colour (비주얼_레퍼런스.md 3),
        // the tabs squarer than pills and a little apart, the list inset 12 px from its card with room round its blocks in one
        // column the card's width. Returns the dots.
        static Image[] Palette(Button[] tabs, RectTransform content)
        {
            const float Inset = 12;
            var dots = new Image[tabs.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                var label = tabs[i].GetComponentInChildren<TMP_Text>(true);
                if (label && UITheme.Display) { label.font = UITheme.Display; label.fontStyle &= ~FontStyles.Bold; label.fontSize = 16; label.margin = new Vector4(14, 0, 0, 0); }
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                dot.rectTransform.SetParent(tabs[i].transform, false);
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0, .5f);
                dot.rectTransform.sizeDelta = new Vector2(9, 9); dot.rectTransform.anchoredPosition = new Vector2(14, 0);
                dot.sprite = UITheme.Circle; dot.color = UITheme.BlockCategories[Mathf.Min(i, UITheme.BlockCategories.Length - 1)]; dot.raycastTarget = false;
                dots[i] = dot;
            }
            if (tabs.Length > 0 && tabs[0].transform.parent is RectTransform row)
            {
                row.sizeDelta = new Vector2(-2 * Inset, row.sizeDelta.y);
                if (row.TryGetComponent<HorizontalLayoutGroup>(out var layout)) layout.spacing = 6;
            }
            if (content.parent is RectTransform viewport)
            {
                viewport.sizeDelta = new Vector2(-2 * Inset, viewport.sizeDelta.y);
                content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
                content.sizeDelta = new Vector2(0, content.sizeDelta.y);
                // Left and top room for the outlines and shadows; the counts take the right edge (CommandBlockView.LateUpdate).
                if (content.TryGetComponent<VerticalLayoutGroup>(out var column)) { column.padding = new RectOffset(8, 0, 10, 24); column.spacing = 14; }
            }
            return dots;
        }
        // face: the room left under (x) and over (y) the label, as a sticker's face leaves it.
        static void MenuText(Transform parent, string text, float size, Color color, Vector2 face = default)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(0, face.x); label.rectTransform.offsetMax = new Vector2(0, -face.y);
            if (UITheme.Bold) label.font = UITheme.Bold;
            label.text = text; label.fontSize = size; label.color = color; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        }
    }
}
