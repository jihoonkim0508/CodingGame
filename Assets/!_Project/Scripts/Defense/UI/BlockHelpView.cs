using System;
using System.Collections.Generic;
using System.Text;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The block guide's view (UI/Modules/BlockHelpUI.prefab, under the scene's BlockHelpCanvas): a window with the list of
    // blocks on the left and the chosen block's name, description and example on the right. It shows what its controller
    // (DefenseBlockHelp) gives it, a list button in its block's face colour when chosen and dark with a dot of that colour
    // otherwise, and raises 닫기's click; layout, fonts and texts are the prefab's, except the window's look, drawn here at run
    // time (BuildWindow): its dark panes under header bars, the list buttons' states, 사용 예제's toggle and the example's
    // box in the code editor's Python colours.
    public sealed class BlockHelpView : MonoBehaviour
    {
        [SerializeField, Tooltip("The window, shown while open")] GameObject window;
        [SerializeField] Button close;
        [SerializeField] TMP_Text title, description, example;
        [SerializeField, Tooltip("사용 예제: the label of the toggle that shows the example's box; both follow right under the description")] RectTransform exampleTitle;
        [SerializeField] ScrollRect list;

        public event Action CloseClicked;
        public bool IsOpen => window && window.activeSelf;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => CloseClicked?.Invoke());
            BuildWindow();
        }
        public void Show(bool shown) { Ready(); if (window) window.SetActive(shown); }
        string exampleCode = "";
        public void Describe(string name, string text, string code)
        {
            Ready();
            if (title) title.text = CodeTitle(name);
            if (description) description.text = text;
            exampleCode = (code ?? "").Replace("\r", "");
            if (example) example.text = PythonTreeParser.Colorize(exampleCode);
            if (lineNumbers) lineNumbers.text = LineNumbers(exampleCode);
            exampleShown = false; // every block chosen starts with its example folded
            FollowDescription();
        }

        // The name's code part in the code editor's Python colours (2026-12-04, '코드 색 코드 창 참고해서 다 적용시켜'): the part
        // before " · " when it is code (a Latin letter, digit or mark in it; 변수 선언, 숫자 and 비교 are not), its plain marks in
        // the Python text's own #D4D4D4, then a muted " · " and the Korean name in the title's colour.
        const string Separator = " · ";
        static string CodeTitle(string name)
        {
            name ??= "";
            int at = name.IndexOf(Separator, StringComparison.Ordinal);
            string code = at < 0 ? name : name.Substring(0, at);
            bool isCode = false;
            foreach (char c in code) if (c < 128 && !char.IsWhiteSpace(c)) { isCode = true; break; }
            var text = new StringBuilder(isCode ? "<color=#D4D4D4>" + PythonTreeParser.Colorize(code) + "</color>" : Plain(code));
            if (at >= 0) text.Append("<color=#8FA3BF>").Append(Separator).Append("</color>").Append(Plain(name.Substring(at + Separator.Length)));
            return text.ToString();
        }
        static string Plain(string text) => text.Replace("<", "<noparse><</noparse>");
        static string LineNumbers(string code)
        {
            int lines = 1;
            foreach (char c in code.TrimEnd('\n')) if (c == '\n') lines++;
            var text = new StringBuilder("1");
            for (int i = 2; i <= lines; i++) text.Append('\n').Append(i);
            return text.ToString();
        }

        // The toggle right under the description's last line (2026-12-03: 사용 예제 anchored at the area's bottom left a large gap
        // under a short description) and, while open, the box under it, fitting its code with CodePad round it (2026-12-03,
        // '4방면 똑같이') down to ExampleGap above the area's bottom at most: code wider or taller than that room is drawn smaller,
        // its numbers with it, no smaller than CodeSizeMin.
        const float ExampleGap = 16, BoxGap = 8;
        void FollowDescription()
        {
            if (!description || !example || !toggle) return;
            var box = (RectTransform)example.transform.parent; var area = (RectTransform)toggle.parent;
            description.ForceMeshUpdate(true);
            float top = area.InverseTransformPoint(description.rectTransform.TransformPoint(new Vector3(0, description.textBounds.min.y))).y - area.rect.yMax - ExampleGap;
            bool any = exampleCode.Length > 0, open = any && exampleShown;
            toggle.gameObject.SetActive(any);
            TopAt(toggle, top, ToggleHeight);
            toggleFill.color = open ? ToggleOpenColor : ToggleColor;
            chevron.localRotation = Quaternion.Euler(0, 0, open ? -90 : 0);
            if (toggleState) toggleState.text = open ? "접기" : "펼치기";
            box.gameObject.SetActive(open);
            if (!open) return;
            float boxTop = top - ToggleHeight - BoxGap, room = Mathf.Max(0, area.rect.height + boxTop - ExampleGap);
            example.fontSize = CodeSize;
            var want = example.GetPreferredValues(example.text);
            float fit = Mathf.Min(1, (box.rect.width - Gutter - 2 * CodePad) / Mathf.Max(1, want.x), (room - 2 * CodePad) / Mathf.Max(1, want.y));
            float size = Mathf.Max(CodeSizeMin, CodeSize * fit);
            example.fontSize = size;
            if (lineNumbers) lineNumbers.fontSize = size;
            TopAt(box, boxTop, Mathf.Min(Mathf.Ceil(want.y * size / CodeSize + 2 * CodePad), room));
        }
        static void TopAt(RectTransform r, float top, float height)
        {
            r.anchorMin = new Vector2(r.anchorMin.x, 1); r.anchorMax = new Vector2(r.anchorMax.x, 1); r.pivot = new Vector2(r.pivot.x, 1);
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, top); r.sizeDelta = new Vector2(r.sizeDelta.x, height);
        }

        // A list button (2026-12-04, '코드 색 코드 창 참고해서 다 적용시켜'): chosen, its block's face colour as on the code editor's
        // blocks (CommandBlockView.FaceColor) with Ink text and a white edge; not chosen, dark (#1C2B44) with light text and a dot
        // of that colour on its left, as the code editor's palette tabs are. Its edge brighter and a touch wider (2026-12-05, '블럭
        // 도감 테두리에 대비 조금 더 있으면 좋을 거 같아'): #36557A 1 → #46668F 1.5, 2.4:1 on its fill (was 1.9:1).
        static readonly Color IdleColor = UITheme.Hex(0x1C2B44), IdleEdge = UITheme.Hex(0x46668F), IdleText = UITheme.Hex(0xDCE8F4),
            ChosenEdge = new Color(1, 1, 1, .85f);
        const float ItemCorner = 8, DotSize = 10, DotX = 16, DotRoom = 18, IdleEdgeWidth = 1.5f;
        readonly Dictionary<Button, (TMP_Text label, Image dot, LearningCardShape shape)> items = new Dictionary<Button, (TMP_Text, Image, LearningCardShape)>();
        public void Mark(Button button, Color category, bool chosen)
        {
            if (!button || !button.targetGraphic) return;
            if (!items.TryGetValue(button, out var item)) items[button] = item = ListItem(button);
            button.targetGraphic.color = chosen ? category : IdleColor;
            if (item.shape) item.shape.Configure(ItemCorner, chosen ? 2 : IdleEdgeWidth, chosen ? ChosenEdge : IdleEdge, false);
            if (item.label) item.label.color = chosen ? UITheme.Ink : IdleText;
            item.dot.color = category; item.dot.enabled = !chosen;
        }
        static (TMP_Text, Image, LearningCardShape) ListItem(Button button)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label) label.margin = new Vector4(DotRoom, label.margin.y, label.margin.z, label.margin.w); // the dot's room
            var dot = Picture("Dot", button.transform, Color.white); dot.sprite = UITheme.Circle;
            var r = dot.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, .5f);
            r.sizeDelta = new Vector2(DotSize, DotSize); r.anchoredPosition = new Vector2(DotX, 0);
            button.TryGetComponent<LearningCardShape>(out var shape);
            return (label, dot, shape);
        }
        // The list back at its top (after the window opens with its buttons for the blocks the player has).
        public void ToTop() { if (!list) return; Canvas.ForceUpdateCanvases(); list.verticalNormalizedPosition = 1; }

        // The window's look (2026-12-04, '이 창 전체적으로 대비감을 주면 좋을 거 같아'): the card wore the code area's navy art and
        // the two panes light sprites close to it, so nothing stood apart. Now, in UITheme's navy as the hint window is: a near-black
        // card (#0B1322) with a blue-grey edge, the list (#111E32) and the detail (#15243B) as panes of their own with an edge
        // (#28415F), each under a header bar (#2A4468) with a Sky line at its foot, and brighter text (the prefab's).
        // The edges stand out more on the dark fills (2026-12-05, '블럭 도감 테두리에 대비 조금 더 있으면 좋을 거 같아'), the card's
        // the strongest: card #2C4A70 2 → #5F87BA 3 (2.1:1 → 5.0:1 on #0B1322), panes #28415F → #4A6D99 at 2 (1.5-1.6:1 → 2.9-3.1:1
        // on #111E32 and #15243B).
        static readonly Color CardColor = UITheme.Hex(0x0B1322), CardEdge = UITheme.Hex(0x5F87BA), ListColor = UITheme.Hex(0x111E32),
            DetailColor = UITheme.Hex(0x15243B), PaneEdge = UITheme.Hex(0x4A6D99), BarColor = UITheme.Hex(0x2A4468);
        const float CardCorner = 14, PaneCorner = 12, EdgeWidth = 2, CardEdgeWidth = 3, BarHeight = 52, BarLine = 2, FootHeight = 16;
        void BuildWindow()
        {
            var pane = list ? (RectTransform)list.transform : null;
            var detail = description ? description.rectTransform.parent as RectTransform : null;
            if (pane && pane.parent && pane.parent.TryGetComponent<Image>(out var card)) Flat(card, CardColor, CardCorner, CardEdgeWidth, CardEdge);
            if (pane) Pane(pane, ListColor);
            if (detail) Pane(detail, DetailColor);
            BuildToggle();
            BuildCodeBox();
        }
        static void Pane(RectTransform pane, Color fill)
        {
            if (pane.TryGetComponent<Image>(out var back)) Flat(back, fill, PaneCorner, EdgeWidth, PaneEdge);
            // The header bar inside the edge, BarHeight from the pane's top, behind its caption (보유 블록, the block's name): its
            // top corners round as the pane's, its foot square (a square over its rounded foot corners), a Sky line along the foot.
            // The bar ends on the line, not under it, so its rect is what shows: 2..50 under the pane's top, the captions' middle 26
            // on its middle (2026-12-05, '상하 간격은 맞도록 전부 수정해'; it ran to 52 under the line, its foot square from 26).
            var bar = Picture("HeaderBar", pane, BarColor); Top(bar.rectTransform, -EdgeWidth, BarHeight - EdgeWidth - BarLine);
            Shape(bar, PaneCorner - EdgeWidth, 0, Color.clear);
            var foot = Picture("HeaderFoot", pane, BarColor); Top(foot.rectTransform, -(BarHeight - BarLine - FootHeight), FootHeight);
            var line = Picture("HeaderLine", pane, UITheme.Sky); Top(line.rectTransform, -(BarHeight - BarLine), BarLine);
            bar.transform.SetSiblingIndex(0); foot.transform.SetSiblingIndex(1); line.transform.SetSiblingIndex(2);
        }
        // Across its parent inside the pane's edge, its top at top (from the parent's top), height high.
        static void Top(RectTransform r, float top, float height)
        {
            r.anchorMin = new Vector2(0, 1); r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, 1);
            r.offsetMin = new Vector2(EdgeWidth, top - height); r.offsetMax = new Vector2(-EdgeWidth, top);
        }

        // 사용 예제 as a button (2026-12-04, '사용 예제 버튼 형식으로 만들어서 눌러야 아래 코드가 보이게 해줘', '사용 예제 디자인 바꿔줘'):
        // a bar as wide as the example's box, #203759 (#28456F while open) with a #4A78AD edge, a Sky chevron on its left (▶
        // folded, ▼ open), the prefab's 사용 예제 after it in white and 펼치기 / 접기 on its right. A press shows or hides the box
        // under it; every block chosen starts folded (Describe).
        static readonly Color ToggleColor = UITheme.Hex(0x203759), ToggleOpenColor = UITheme.Hex(0x28456F), ToggleEdge = UITheme.Hex(0x4A78AD),
            ToggleStateColor = UITheme.Hex(0xA9BED6);
        const float ToggleHeight = 44, ToggleCorner = 10, ToggleEdgeWidth = 1.5f, ChevronX = 24, LabelX = 44, StateWidth = 90, StateRight = 16, StateSize = 17;
        RectTransform toggle, chevron; Image toggleFill; TMP_Text toggleState;
        bool exampleShown;
        void BuildToggle()
        {
            if (!exampleTitle || !example || !(exampleTitle.parent is RectTransform area)) return;
            var box = (RectTransform)example.transform.parent;
            toggleFill = Picture("ExampleToggle", area, ToggleColor); toggleFill.raycastTarget = true;
            toggle = toggleFill.rectTransform; toggle.SetSiblingIndex(exampleTitle.GetSiblingIndex());
            toggle.anchorMin = new Vector2(0, 1); toggle.anchorMax = Vector2.one; toggle.pivot = new Vector2(.5f, 1);
            toggle.offsetMin = new Vector2(box.offsetMin.x, -ToggleHeight); toggle.offsetMax = new Vector2(box.offsetMax.x, 0);
            Shape(toggleFill, ToggleCorner, ToggleEdgeWidth, ToggleEdge);
            var button = toggleFill.gameObject.AddComponent<Button>();
            button.targetGraphic = toggleFill; button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (close) button.colors = close.colors;
            button.onClick.AddListener(() => { exampleShown = !exampleShown; FollowDescription(); });
            // Two rounded Sky strokes meeting at the right (▶), turned a quarter down while open (▼).
            chevron = (RectTransform)new GameObject("Chevron", typeof(RectTransform)).transform;
            chevron.SetParent(toggle, false); chevron.gameObject.layer = toggle.gameObject.layer;
            chevron.anchorMin = chevron.anchorMax = new Vector2(0, .5f); chevron.sizeDelta = new Vector2(16, 16); chevron.anchoredPosition = new Vector2(ChevronX, 0);
            foreach (float side in new[] { 1f, -1f })
            {
                var stroke = Picture("Stroke", chevron, UITheme.Sky); Shape(stroke, 1.5f, 0, Color.clear);
                var r = stroke.rectTransform; r.sizeDelta = new Vector2(9, 3); r.anchoredPosition = new Vector2(0, 2.5f * side);
                r.localRotation = Quaternion.Euler(0, 0, -45 * side);
            }
            // The prefab's 사용 예제 is the button's label (its font, size and colour the prefab's), 펼치기 / 접기 a smaller copy.
            exampleTitle.SetParent(toggle, false);
            exampleTitle.anchorMin = Vector2.zero; exampleTitle.anchorMax = Vector2.one; exampleTitle.pivot = new Vector2(.5f, .5f);
            exampleTitle.offsetMin = new Vector2(LabelX, 0); exampleTitle.offsetMax = new Vector2(-StateRight - StateWidth, 0);
            if (!exampleTitle.TryGetComponent<TMP_Text>(out var label)) return;
            label.raycastTarget = false;
            var state = new GameObject("State", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var s = state.rectTransform; s.SetParent(toggle, false); state.gameObject.layer = toggle.gameObject.layer;
            s.anchorMin = new Vector2(1, 0); s.anchorMax = Vector2.one; s.pivot = new Vector2(1, .5f);
            s.sizeDelta = new Vector2(StateWidth, 0); s.anchoredPosition = new Vector2(-StateRight, 0);
            state.font = label.font; state.fontSize = StateSize; state.color = ToggleStateColor; state.richText = false; state.raycastTarget = false;
            state.horizontalAlignment = HorizontalAlignmentOptions.Right; state.verticalAlignment = VerticalAlignmentOptions.Geometry;
            state.textWrappingMode = TextWrappingModes.NoWrap;
            toggleState = state;
        }

        // The example's box as the code editor's Python tab (2026-12-04, '사용 예제 디자인 바꿔줘'): its dark background (#1E1E1E)
        // with a thin edge, the code in its font (D2Coding Bold 21, the prefab's) and colours (PythonTreeParser.Colorize), and its
        // line numbers (#858585) right-aligned in a gutter on the left.
        static readonly Color CodeColor = UITheme.Hex(0x1E1E1E), CodeEdge = UITheme.Hex(0x3A3F47), LineNumberColor = UITheme.Hex(0x858585);
        const float CodeCorner = 8, CodePad = 14, Gutter = 36, NumberWidth = 22, CodeSize = 21, CodeSizeMin = 14;
        TMP_Text lineNumbers;
        void BuildCodeBox()
        {
            if (!example) return;
            var box = (RectTransform)example.transform.parent;
            if (box.TryGetComponent<Image>(out var back)) Flat(back, CodeColor, CodeCorner, 1, CodeEdge);
            example.richText = true; example.enableAutoSizing = false; example.textWrappingMode = TextWrappingModes.NoWrap;
            var code = example.rectTransform; code.anchorMin = Vector2.zero; code.anchorMax = Vector2.one;
            code.offsetMin = new Vector2(CodePad + Gutter, CodePad); code.offsetMax = new Vector2(-CodePad, -CodePad);
            var numbers = new GameObject("LineNumbers", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var r = numbers.rectTransform; r.SetParent(box, false); numbers.gameObject.layer = box.gameObject.layer;
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0, 1);
            r.offsetMin = new Vector2(CodePad, CodePad); r.offsetMax = new Vector2(CodePad + NumberWidth, -CodePad);
            numbers.font = example.font; numbers.fontSize = CodeSize; numbers.lineSpacing = example.lineSpacing; numbers.color = LineNumberColor;
            numbers.richText = false; numbers.raycastTarget = false; numbers.textWrappingMode = TextWrappingModes.NoWrap;
            numbers.horizontalAlignment = HorizontalAlignmentOptions.Right; numbers.verticalAlignment = example.verticalAlignment;
            lineNumbers = numbers;
        }

        // A flat rounded shape (LearningCardShape) in place of an Image's sprite.
        static void Flat(Image image, Color fill, float corner, float edge, Color edgeColor)
        {
            image.sprite = null; image.type = Image.Type.Simple; image.color = fill;
            Shape(image, corner, edge, edgeColor);
        }
        static void Shape(Image image, float corner, float edge, Color edgeColor)
        {
            if (!image.TryGetComponent<LearningCardShape>(out var shape)) shape = image.gameObject.AddComponent<LearningCardShape>();
            shape.Configure(corner, edge, edgeColor, false);
        }
        static Image Picture(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false); image.gameObject.layer = parent.gameObject.layer;
            image.color = color; image.raycastTarget = false;
            return image;
        }
    }
}
