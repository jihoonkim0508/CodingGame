using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    public sealed class CommandBlockView : MonoBehaviour, ILayoutElement, ILayoutGroup,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler,
        ICanvasRaycastFilter
    {
        [SerializeField] BlockKind kind;
        [SerializeField] RectTransform rect;
        [SerializeField] RectTransform header;
        [SerializeField] CanvasGroup canvasGroup;
        [SerializeField] CommandBlockShape shape;
        [SerializeField] TMP_InputField input;
        [SerializeField] TMP_Dropdown dropdown;
        [SerializeField] GameObject methodArguments;
        [SerializeField] CommandDropZone[] arguments = Array.Empty<CommandDropZone>();
        [SerializeField] CommandDropZone body;
        [SerializeField] TMP_Text stockLabel;
        [SerializeField] RectTransform stockColumn;
        [SerializeField] string variableName = "variable";
        public CommandCodingPanel Panel { get; private set; }
        public CommandDropZone Owner { get; private set; }
        public bool IsPalette { get; private set; }
        static readonly string[] Methods = { "distance(", "hp", "is_dead()", "type", "front()", "top()", "size", "reflecting", "left", "right", "weak_point()", "role" }; // pop(0) left with the list blocks (2026-12-05)
        static readonly BlockKind[] MemberKinds = { BlockKind.Distance, BlockKind.Hp, BlockKind.IsDead, BlockKind.EnemyTypeOf, BlockKind.Front, BlockKind.Top, BlockKind.Size, BlockKind.Reflecting, BlockKind.Left, BlockKind.Right,
            BlockKind.WeakPoint, BlockKind.Role };
        // Which members a name's sort offers (PythonTreeCompiler.Sorts): an enemy's, a robot's hp and role.
        static bool Fits(BlockKind member, PythonTreeCompiler.Sort sort) => sort == PythonTreeCompiler.Sort.Any ||
            (member == BlockKind.Hp ? sort == PythonTreeCompiler.Sort.Enemy || sort == PythonTreeCompiler.Sort.Robot :
             member == BlockKind.Role ? sort == PythonTreeCompiler.Sort.Robot : sort == PythonTreeCompiler.Sort.Enemy);
        // A picker's choices by kind: the comparison's and calculation's signs, the kinds after `Enemy.` and `Robot.`, in / not in.
        static string[] Choices(BlockKind kind) => kind == BlockKind.Arithmetic ? PythonTreeCompiler.Operators : kind == BlockKind.Comparison ? PythonTreeCompiler.Comparisons :
            kind == BlockKind.EnemyTypeName ? PythonTreeCompiler.EnemyTypes : kind == BlockKind.RobotRoleName ? PythonTreeCompiler.RobotRoles :
            kind == BlockKind.In ? PythonTreeCompiler.Membership : null;
        bool HasDot => kind == BlockKind.Variable && input && input.text.EndsWith(".", StringComparison.Ordinal);
        // Dropdown after `name.`: distance(position), the read-only hp and type properties, is_dead() (a condition: the block
        // turns into a logic block; there is no is_dead() block of its own in the palette). Read by the shown name, since the
        // members not handed out yet are left out of the list; in the 자연어 tab the name is its words (ShownMethod).
        string Member => HasDot && dropdown.value > 0 && dropdown.value < dropdown.options.Count ? MethodOf(dropdown.options[dropdown.value].text) : null;
        static string MethodOf(string shown) { int i = Array.FindIndex(MemberKinds, k => NaturalMember(k) == shown); return i >= 0 ? Methods[i] : shown; }
        string ShownMethod(string method) => naturalShown ? NaturalMember(MemberKinds[Array.IndexOf(Methods, method)]) : method;
        // The member's words between the variable and its argument: "의 체력", "와(과)".
        static string NaturalMember(BlockKind member) => NaturalParts(PythonTreeCompiler.Natural(member))[1];
        static string[] NaturalParts(string template) => template == null ? new string[0] :
            System.Text.RegularExpressions.Regex.Split(template, @"\{[^}]*\}").Select(part => part.Trim()).ToArray();
        // The member chosen after `name.` (its index in Methods, -1: none), resolved from the picker's shown name when the picker,
        // the name or the tab changes (RefreshVariableOptions), not on every read: Kind is read many times a frame while dragging.
        int member = -1;
        public BlockKind Kind => member < 0 ? kind : MemberKinds[member];
        public BlockKind BaseKind => kind;
        public CommandDropZone Body => body;
        public IReadOnlyList<CommandDropZone> Arguments => arguments;
        public RectTransform Rect => rect;
        // Tutorial targets: the name field and the comparison picker.
        public RectTransform InputRect => input ? input.transform as RectTransform : null;
        public RectTransform OptionRect => dropdown ? dropdown.transform as RectTransform : null;
        // A for-each names its variable in its own field, like `name =` does (for [e] in get_enemies():).
        // Renaming it, like renaming a `name =`, leaves its `e.` uses as they are.
        // A def card and a call hold their function's name in the same kind of field.
        bool Names => kind == BlockKind.DeclareVariable || kind == BlockKind.ForEach || kind == BlockKind.Def || kind == BlockKind.Call;
        public string VariableName => Names ? input.text :
            kind == BlockKind.Variable ? (HasDot ? input.text.Substring(0, input.text.Length - 1) : input.text) : variableName;
        public string RetainedName { get; private set; }
        public bool TextInputFocused => input && input.isFocused;
        bool initialized;
        bool readOnlyPreview;
        bool previewBody;
        float bodyReveal;
        CanvasGroup bodyVisibility;
        // A placed C block shows its open mouth even when empty (as before the 1차 UI change; 2026-11-25 request); the palette's
        // and the previews' stay one line. bodyReveal still eases a preview body open.
        public bool BodyExpanded => body && !IsPalette && (!readOnlyPreview || previewBody || body.Blocks.Count > 0);
        public float HeaderHeight => headHeight;
        internal float FooterOverlap => CommandBlockShape.ControlFooterHeight * BodyReveal;
        float BodyReveal => !body || IsPalette ? 0 : body.Blocks.Count > 0 ? 1 : bodyReveal;
        // Value and condition blocks are as tall as what they hold plus a margin, at least ExpressionHeight (PR #19's 38), and as
        // wide as their contents (play feedback 3); a line is 52 high (PR #19) unless it holds a taller one. A value block holding
        // another keeps NestPad above and below it, so the two do not run together (play feedback 4).
        public const float ExpressionHeight = 38, ExpressionPad = 6, NestPad = 7, FieldHeight = ExpressionHeight - 2 * ExpressionPad;
        bool IsStatement => PythonTreeCompiler.OutputSlot(Kind) == BlockSlotKind.Statement;
        float headHeight => IsStatement ? Mathf.Max(52, LayoutUtility.GetPreferredHeight(header) + 12) : ExpressionHead(LayoutUtility.GetPreferredHeight(header));
        static float ExpressionHead(float content) => Mathf.Max(ExpressionHeight, content + 2 * (content > FieldHeight + .5f ? NestPad : ExpressionPad));
        // Room left and right of the header: a number's digits sit close in their pill; a condition clears its pointed ends.
        float Margin => IsStatement ? 14 : kind == BlockKind.Number ? 8 : PythonTreeCompiler.OutputSlot(Kind) == BlockSlotKind.Condition ? 14 : 10;
        public float minWidth => preferredWidth;
        // A placed def is a function card like the robot's own (CommandCodingPanel.LayoutDef): a gap under its band and the
        // same margin right of its code as left.
        bool Card => kind == BlockKind.Def && BodyReveal > 0;
        float CardGap => Card ? CommandCodingPanel.DefGap : 0;
        // 자연어 blocks are as wide as their words (play feedback: a short word sat centred in a code-sized block).
        public float preferredWidth => Mathf.Max(IsStatement && !naturalShown ? 100 : 36, Mathf.Max(LayoutUtility.GetPreferredWidth(header) + 2 * Margin, BodyReveal > 0 ? body.preferredWidth + (Card ? 2 * CommandCodingPanel.DefInset : CommandBlockShape.ControlSpineWidth) : 0));
        public float flexibleWidth => 0;
        public float minHeight => preferredHeight;
        public float preferredHeight => headHeight + CardGap + (body ? body.preferredHeight * BodyReveal + FooterOverlap : 0);
        public float flexibleHeight => 0;
        public int layoutPriority => 1;
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }

        public void Bind(CommandCodingPanel panel, CommandDropZone owner, bool palette = false)
        {
            if (!rect || !header || !canvasGroup || !shape ||
                ((kind == BlockKind.Number || Names || kind == BlockKind.Variable) && !input) ||
                ((kind == BlockKind.Variable || Choices(kind) != null) && !dropdown) ||
                (PythonTreeCompiler.HasBody(kind) && !body) || (stockLabel && !stockColumn))
                throw new InvalidOperationException(name + ": Inspector 참조가 누락되었습니다.");
            Panel = panel;
            Owner = owner;
            IsPalette = palette;
            previewBody = false; bodyReveal = palette ? 0 : 1; // placed: open at once, no opening animation on a drop
            EnsureBodyVisibility();
            if (stockLabel) stockLabel.gameObject.SetActive(palette && panel.Remaining != null);
            // Disable the handlers too so palette inputs forward drag/click events to the block.
            if (input) { input.interactable = !palette; input.enabled = !palette; }
            if (dropdown) { dropdown.interactable = !palette; dropdown.enabled = !palette; }
            if (!initialized)
            {
                initialized = true;
                PrepareHeader();
                if (input) input.onValueChanged.AddListener(InputChanged);
                // Function names keep the typed or pasted text so the compiler can flag the exact invalid character.
                if (input && (kind == BlockKind.DeclareVariable || kind == BlockKind.ForEach))
                    input.onValidateInput = (text, index, c) => c == '_' || char.IsLetter(c) || (char.IsDigit(c) && index > 0) ? c : '\0';
                // After `enemy.` the picker chooses the member: typing on (".distance") made a name no variable has and skipped
                // the lesson's step (the user, 2026-11-19). The name before the dot can still be edited, and backspace takes the dot.
                if (input && kind == BlockKind.Variable) input.onValidateInput = (text, index, c) => text.IndexOf('.') is int dot && dot >= 0 && (c == '.' || index > dot) ? '\0' : c;
                if (input && !IsStatement && input.TryGetComponent<LayoutElement>(out var field))
                {
                    // A field in a value block fits its 28 px pill; its text area has no vertical inset, so 17 px text is not clipped.
                    field.minHeight = field.preferredHeight = FieldHeight;
                    if (input.textViewport) input.textViewport.sizeDelta = new Vector2(kind == BlockKind.Number ? -4 : -12, 0);
                }
                if (dropdown) dropdown.onValueChanged.AddListener(SelectionChanged);
                // The calculation block is a copy of the comparison's (two holes and a picker) with the operators in its picker;
                // both pickers list the compiler's own signs, so a sign added there shows up in every block.
                // `Enemy.` picks a kind the same way, Tank first chosen (the kind a ranged robot hunts).
                if (Choices(kind) is string[] choices)
                {
                    // A copy is bound as a new block: it keeps the sign it was copied with (the copy under the hand showed == or +).
                    int sign = dropdown.value;
                    dropdown.ClearOptions(); dropdown.AddOptions(new List<string>(choices));
                    dropdown.SetValueWithoutNotify(kind == BlockKind.EnemyTypeName && palette ? Array.IndexOf(PythonTreeCompiler.EnemyTypes, "Tank") :
                        kind == BlockKind.RobotRoleName && palette ? Array.IndexOf(PythonTreeCompiler.RobotRoles, "Melee") : Mathf.Clamp(sign, 0, choices.Length - 1));
                    dropdown.RefreshShownValue();
                }
                // Pieces of a value block (enemy., distance(, a held block) 8 apart, not touching (play feedback 4).
                if (!IsStatement && header.TryGetComponent<HorizontalLayoutGroup>(out var row)) row.spacing = 8;
            }
            foreach (var argument in arguments) argument.Bind(panel, this);
            if (body) body.Bind(panel, this);
            if (kind == BlockKind.DeclareVariable || kind == BlockKind.Def)
            {
                try { RetainedName = PythonTreeCompiler.NormalizeIdentifier(input.text); }
                catch (FormatException) { }
            }
            if (kind == BlockKind.Variable) RefreshVariableOptions(); else RefreshShape();
            SetDragAppearance(false);
            ShowNatural(panel.Mode == CodingMode.Natural);
        }

        // 자연어 tab (Docs/코딩_모드_3탭.md): the same block in Korean words. The Python labels and bracket glyphs of the header
        // hide and word labels show between the slots and fields (PythonTreeCompiler.Natural); pickers show their words. Kept
        // in serialized fields so a copy (Instantiate) keeps them.
        [SerializeField, HideInInspector] bool naturalShown, naturalBuilt;
        [SerializeField, HideInInspector] List<GameObject> pythonLabels = new List<GameObject>(), naturalLabels = new List<GameObject>();
        public void ShowNatural(bool natural)
        {
            if (natural && !naturalBuilt) BuildNatural();
            bool changed = natural != naturalShown;
            naturalShown = natural;
            foreach (var label in pythonLabels) if (label) label.SetActive(!natural);
            foreach (var label in naturalLabels) if (label) label.SetActive(natural);
            if (dropdown && kind != BlockKind.Variable && (kind == BlockKind.Comparison || kind == BlockKind.EnemyTypeName))
            {
                int value = dropdown.value;
                dropdown.ClearOptions();
                dropdown.AddOptions(new List<string>(kind == BlockKind.Comparison ? natural ? PythonTreeCompiler.NaturalComparisons : PythonTreeCompiler.Comparisons
                    : natural ? PythonTreeCompiler.NaturalEnemyTypes : PythonTreeCompiler.EnemyTypes));
                dropdown.SetValueWithoutNotify(value); dropdown.RefreshShownValue(); FitDropdown(dropdown);
            }
            if (kind == BlockKind.Variable && changed) RefreshVariableOptions();
            // 자연어: the words start at the block's left, like a sentence.
            if (header && header.TryGetComponent<HorizontalLayoutGroup>(out var words)) words.childAlignment = natural || HeaderAtLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            // 자연어 in UITheme.Natural (Pretendard Bold with D2Coding for Latin), 블록 in D2Coding (2026-12-02): this block's own words, not those of the blocks in its slots.
            var font = natural ? UITheme.Natural : UITheme.Code;
            if (changed && font)
            {
                foreach (var text in GetComponentsInChildren<TMP_Text>(true))
                    if ((text.font == UITheme.Code || text.font == UITheme.Natural) && text.GetComponentInParent<CommandBlockView>(true) == this) text.font = font;
                FitInput(input, MinField, Caret); FitDropdown(dropdown);
            }
            foreach (var zone in arguments) if (zone) zone.ShowNatural(natural);
            if (changed) LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        void BuildNatural()
        {
            naturalBuilt = true;
            var template = PythonTreeCompiler.Natural(kind == BlockKind.Attack ? BlockKind.Shot : kind);
            if (template != null) Words(header, NaturalParts(template), SlotNames(template));
            // enemy.distance(pos): "와(과)" is the picker's; the words after the position go in the argument row.
            var distance = PythonTreeCompiler.Natural(BlockKind.Distance);
            if (methodArguments) Words((RectTransform)methodArguments.transform, new[] { "", NaturalParts(distance)[2] }, new[] { SlotNames(distance)[1] });
        }
        static string[] SlotNames(string template) => System.Text.RegularExpressions.Regex.Matches(template, @"\{([^}]*)\}")
            .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToArray();
        // parts[i] goes before the i-th slot or field of row, the last part after the last one; an empty slot shows names[i].
        void Words(RectTransform row, string[] parts, string[] names)
        {
            var style = row.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.transform.parent == row);
            var fields = new List<Transform>();
            foreach (Transform child in row)
            {
                if (child.GetComponent<CommandDropZone>() || child.GetComponent<TMP_InputField>() || child.GetComponent<TMP_Dropdown>() || child.gameObject == methodArguments) fields.Add(child);
                else if (child.gameObject.activeSelf && (child.GetComponent<TMP_Text>() || child.GetComponent<CommandParenthesis>())) pythonLabels.Add(child.gameObject);
            }
            for (int i = 0; i < Math.Min(fields.Count, names.Length); i++)
                if (fields[i].TryGetComponent<CommandDropZone>(out var slot)) slot.SetNaturalHint(names[i]);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                var label = style ? Instantiate(style, row) : new GameObject("Word", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                label.name = "Natural"; label.transform.SetParent(row, false);
                // A copied bracket label keeps its fixed width: the words would run over the next piece.
                if (label.TryGetComponent<LayoutElement>(out var fixedWidth)) fixedWidth.enabled = false;
                label.text = parts[i]; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
                if (!style && UITheme.Code) { label.font = UITheme.Code; label.fontSize = 17; label.color = UITheme.Ink; }
                label.transform.SetSiblingIndex(i < fields.Count ? fields[i].GetSiblingIndex() : row.childCount - 1);
                naturalLabels.Add(label.gameObject);
            }
        }

        // 오류 (red) or 에러 (yellow) on this line: a thick frame round its header and a ! badge at its left edge. Neither takes
        // pointer hits, so dragging and slots work as before; the panel shows the message on hover.
        [SerializeField, HideInInspector] CommandProblemFrame problemFrame;
        [SerializeField, HideInInspector] Image problemBadge;
        public Graphic ProblemBadge => problemBadge && problemBadge.gameObject.activeSelf ? problemBadge : null;
        public string Problem { get; private set; }
        public bool ProblemIsError { get; private set; }
        public void SetProblem(string message, bool error)
        {
            Problem = message; ProblemIsError = error;
            if (message == null) { if (problemFrame) { problemFrame.gameObject.SetActive(false); problemBadge.gameObject.SetActive(false); } return; }
            if (!problemFrame)
            {
                problemFrame = new GameObject("Problem", typeof(RectTransform), typeof(CommandProblemFrame), typeof(LayoutElement)).GetComponent<CommandProblemFrame>();
                problemFrame.GetComponent<LayoutElement>().ignoreLayout = true;
                problemFrame.rectTransform.SetParent(rect, false);
                problemFrame.raycastTarget = false;
                problemBadge = NewBadge(rect);
            }
            var color = error ? ErrorColor : WarningColor;
            problemFrame.color = color; problemBadge.color = color;
            problemBadge.GetComponentInChildren<TMP_Text>().color = error ? Color.white : UITheme.Ink;
            problemFrame.gameObject.SetActive(true); problemBadge.gameObject.SetActive(true);
            // A copy (Instantiate) keeps the badge but not its listener.
            if (!problemBadge.TryGetComponent<Button>(out var again)) again = problemBadge.gameObject.AddComponent<Button>();
            again.onClick.RemoveAllListeners(); again.onClick.AddListener(() => { if (Panel) Panel.ReshowProblem(this); });
            problemFrame.transform.SetAsLastSibling(); problemBadge.transform.SetAsLastSibling();
            PlaceProblem();
        }
        public static readonly Color ErrorColor = new Color(.93f, .2f, .22f), WarningColor = new Color(1f, .78f, .1f);
        // The round ! (its colour the caller's): a line block's, and the def card's for its function name (CommandCodingPanel).
        internal static Image NewBadge(Transform parent)
        {
            var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
            badge.GetComponent<LayoutElement>().ignoreLayout = true;
            badge.rectTransform.SetParent(parent, false);
            badge.sprite = UITheme.Circle; badge.raycastTarget = true; // clicked, it shows the message again
            var mark = new GameObject("Mark", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            mark.rectTransform.SetParent(badge.rectTransform, false);
            mark.rectTransform.anchorMin = Vector2.zero; mark.rectTransform.anchorMax = Vector2.one; mark.rectTransform.offsetMin = mark.rectTransform.offsetMax = Vector2.zero;
            if (UITheme.Bold) mark.font = UITheme.Bold;
            mark.text = "!"; mark.fontSize = 17; mark.alignment = TextAlignmentOptions.Center; mark.raycastTarget = false;
            return badge;
        }
        void PlaceProblem()
        {
            if (!problemFrame || !problemFrame.gameObject.activeSelf) return;
            const float Out = 4;
            var frame = problemFrame.rectTransform;
            // An open if/while/for is ringed whole along its ㄷ, a def card round its whole card; a line round its header.
            bool whole = BodyReveal > 0;
            frame.anchorMin = whole ? Vector2.zero : new Vector2(0, 1); frame.anchorMax = Vector2.one; frame.pivot = new Vector2(.5f, 1);
            frame.offsetMin = new Vector2(-Out, whole ? -Out : -headHeight - Out); frame.offsetMax = new Vector2(Out, Out);
            problemFrame.Shape(whole && !Card ? headHeight : 0, CommandBlockShape.ControlSpineWidth, shape.JoinNext ? 0 : CommandBlockShape.ControlFooterHeight, Out);
            var badge = problemBadge.rectTransform;
            badge.anchorMin = badge.anchorMax = new Vector2(0, 1); badge.pivot = new Vector2(.5f, .5f);
            badge.sizeDelta = new Vector2(22, 22); badge.anchoredPosition = new Vector2(-Out, -headHeight * .5f);
        }
        // A placed if/while/for/def is ㄷ-shaped to the pointer (2026-12-05, 'ㄷ자 안의 빈공간은 ㄷ자 블록의 선택범위가 아니여야해'): over
        // its body's empty space nothing of it takes a click, drag or hover; what lies behind does. Unity asks this of every
        // graphic under the block, so a block in the body still takes the pointer. A palette block stays whole: a click anywhere adds it.
        public bool IsRaycastLocationValid(Vector2 point, Camera eventCamera)
        {
            if (IsPalette || !body || !RectTransformUtility.RectangleContainsScreenPoint(body.Rect, point, eventCamera)) return true;
            foreach (var inner in body.Blocks)
                if (inner && RectTransformUtility.RectangleContainsScreenPoint(inner.Rect, point, eventCamera)) return true;
            return false;
        }
        public void OnPointerEnter(PointerEventData e) { if (Panel && !IsPalette && !readOnlyPreview) Panel.HoverProblem(this, true); }
        public void OnPointerExit(PointerEventData e) { if (Panel && !IsPalette && !readOnlyPreview) Panel.HoverProblem(this, false); }

        void InputChanged(string value)
        {
            FitInput(input, MinField, Caret);
            if (kind == BlockKind.Variable) RefreshVariableOptions();
            if (kind == BlockKind.DeclareVariable || kind == BlockKind.Def)
            {
                try
                {
                    string current = PythonTreeCompiler.NormalizeIdentifier(value);
                    // A declaration's new name is its own: the variable blocks keep theirs (2026-12-05, '선언에서 이름을 변경해도 다른
                    // 블록에서 이름이 변경되면 안돼'). A def's calls follow it; while the name is another function's they keep the last one.
                    if (IsPalette || current == RetainedName || kind == BlockKind.DeclareVariable || Panel.RenameFunction(this, RetainedName, current)) RetainedName = current;
                }
                catch (FormatException) { }
            }
            if (!IsPalette) Panel.Changed();
        }
        void SelectionChanged(int value)
        {
            if (kind == BlockKind.Variable) RefreshVariableOptions();
            FitDropdown(dropdown);
            if (!IsPalette) Panel.Changed();
            LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        // A def's or a call's name set by the panel (a new card's free name, a call following its function's new name).
        internal void SetName(string value)
        {
            input.SetTextWithoutNotify(value); FitInput(input, MinField, Caret);
            if (kind == BlockKind.Def) RetainedName = value;
        }
        public void SetVariable(string value)
        {
            variableName = value;
            if (kind == BlockKind.Variable)
            {
                input.SetTextWithoutNotify(value + (HasDot ? "." : "")); FitInput(input, MinField, Caret);
                RefreshVariableOptions();
            }
        }
        public void RefreshVariableOptions()
        {
            string chosen = Member;
            var options = new List<string> { "메서드 선택" };
            // is_dead() once it is handed out (an item, like the other blocks), type once Enemy.Tank is (nothing to compare it
            // with before), or when this block already is one.
            // front() and top() once they are handed out (3-3's reward), size with front().
            var sort = Panel ? Panel.SortOf(VariableName) : PythonTreeCompiler.Sort.None;
            bool Offered(int i) => Methods[i] == chosen || Fits(MemberKinds[i], sort) && (MemberKinds[i] == BlockKind.Distance || MemberKinds[i] == BlockKind.Hp ||
                (Panel?.IsAvailable?.Invoke(MemberKinds[i] == BlockKind.EnemyTypeOf ? BlockKind.EnemyTypeName : MemberKinds[i] == BlockKind.Size ? BlockKind.Front : MemberKinds[i]) ?? true));
            if (chosen != null || sort != PythonTreeCompiler.Sort.None)
                options.AddRange(Methods.Where((_, i) => Offered(i)).Select(ShownMethod));
            else options[0] = "사용 가능한 메서드 없음";
            dropdown.ClearOptions();
            dropdown.AddOptions(options);
            dropdown.SetValueWithoutNotify(HasDot && chosen != null ? Mathf.Max(0, options.IndexOf(ShownMethod(chosen))) : 0);
            dropdown.RefreshShownValue();
            member = Array.IndexOf(Methods, Member);
            dropdown.gameObject.SetActive(HasDot);
            // 자연어: "enemy 의 체력", the dot of `enemy.` not drawn.
            input.textComponent.maxVisibleCharacters = naturalShown && HasDot ? input.text.Length - 1 : 99999;
            RefreshShape();
            LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        // A def's name ends where its `():` starts, as in Python (2026-12-02): little room past the text for the caret.
        // A variable's name too (2026-12-05, 'e크기보다 블록크기가 큼'): a one-letter e is as wide as its letter.
        float MinField => kind == BlockKind.Number || kind == BlockKind.Variable || kind == BlockKind.DeclareVariable || kind == BlockKind.ForEach ? 16 : kind == BlockKind.Def ? 8 : 40;
        float Caret => kind == BlockKind.Def ? 1 : 4;
        // A typed field as wide as its text (or its placeholder) plus its text area's insets and the caret, at least min (play
        // feedback 3: fields kept their authored widths, a lone 0 in a 94 px box and long names cut off).
        public static void FitInput(TMP_InputField field, float min, float caret = 4)
        {
            if (!field || !field.textComponent || !field.TryGetComponent<LayoutElement>(out var layout)) return;
            string shown = field.text.Length > 0 ? field.text : field.placeholder is TMP_Text hint ? hint.text : "";
            float inset = field.textViewport ? -field.textViewport.sizeDelta.x : 0;
            float width = Mathf.Ceil(Mathf.Max(min, field.textComponent.GetPreferredValues(shown).x + inset + caret));
            if (Mathf.Approximately(layout.preferredWidth, width)) return;
            layout.minWidth = layout.preferredWidth = width;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)field.transform);
        }
        // A picker (<=, distance() as wide as its choice, like the typed fields; no arrow since 2026-12-05 (a click opens it).
        static void FitDropdown(TMP_Dropdown list)
        {
            if (!list || !list.captionText || !list.TryGetComponent<LayoutElement>(out var layout)) return;
            float width = Mathf.Ceil(list.captionText.GetPreferredValues(list.captionText.text).x - list.captionText.rectTransform.sizeDelta.x + 4);
            if (Mathf.Approximately(layout.preferredWidth, width)) return;
            layout.minWidth = layout.preferredWidth = width;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)list.transform);
        }
        void RefreshShape()
        {
            FitInput(input, MinField, Caret); FitDropdown(dropdown);
            if (methodArguments) methodArguments.SetActive(Kind == BlockKind.Distance);
            shape.Configure(PythonTreeCompiler.OutputSlot(Kind), body);
            var slot=PythonTreeCompiler.OutputSlot(Kind);
            // A def keeps the prefab's colour (the robot's own card's green) and its card look.
            if (kind == BlockKind.Def) { shape.Card = true; return; }
            shape.color=FaceColor(body,slot);
        }
        // A block's face by its shape: 제어 blue with a body, else by what it gives, 논리 purple (a condition), 값 yellow (a value)
        // or 명령 red (a command). The block guide's list buttons take it too (DefenseBlockHelp, 2026-12-04).
        public static Color FaceColor(bool body, BlockSlotKind slot) => UITheme.BlockCategories[body ? 0 : slot == BlockSlotKind.Condition ? 3 : slot == BlockSlotKind.Value ? 2 : 1];
        public void SetText(string value) { input.text = value; }

        bool HeaderAtLeft => kind is BlockKind.For or BlockKind.ForEach or BlockKind.While or BlockKind.WhileCondition or BlockKind.If or BlockKind.Elif or BlockKind.Else or BlockKind.Def;
        void PrepareHeader()
        {
            // Blocks with a body widen with what is inside: their header stays at the left, by the body's spine.
            header.GetComponent<HorizontalLayoutGroup>().childAlignment = HeaderAtLeft || naturalShown ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            foreach (var label in header.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.transform.parent != header || !label.gameObject.activeSelf) continue;
                label.alignment = TextAlignmentOptions.Center;
                CommandParenthesis.ReplaceIn(label);
            }
            if (!input) return;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            input.textComponent.margin = Vector4.zero;
            if (input.placeholder is TMP_Text placeholder)
            {
                placeholder.alignment = TextAlignmentOptions.Center;
                placeholder.margin = Vector4.zero;
            }
            FitInput(input, MinField, Caret);
        }

        // Reward/tutorial previews share the editor's geometry and layout, without editing callbacks.
        public void PreparePreview()
        {
            readOnlyPreview=true; IsPalette=false; Panel=null; Owner=null;
            if (kind == BlockKind.Variable) member = Array.IndexOf(Methods, Member); // a copy (Instantiate) shows its picker's member
            PrepareHeader();
            if(stockLabel)stockLabel.gameObject.SetActive(false);
            if(input){input.interactable=false;input.enabled=false;}
            if(dropdown){dropdown.interactable=false;dropdown.enabled=false;}
            canvasGroup.alpha=1;canvasGroup.interactable=false;canvasGroup.blocksRaycasts=false;
            previewBody=false;bodyReveal=0;
            EnsureBodyVisibility();
            RefreshShape();shape.HeaderHeight=headHeight;
        }
        internal void PreviewBody(bool value)
        {
            if (!body || IsPalette || readOnlyPreview || previewBody == value) return;
            previewBody = value;
            // Make the target available on the first drag event, before its opening animation finishes.
            if(value)bodyReveal=Mathf.Max(.01f,bodyReveal);
            LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        void EnsureBodyVisibility()
        {
            if(!body || bodyVisibility)return;
            bodyVisibility=body.GetComponent<CanvasGroup>();
            if(!bodyVisibility)bodyVisibility=body.gameObject.AddComponent<CanvasGroup>();
        }
        public void SetStock(int count)
        {
            if (!stockLabel) return;
            bool counted = IsPalette && Panel.Remaining != null;
            stockLabel.text = count >= int.MaxValue / 2 ? "∞" : "×" + count; // unlimited stock minus blocks in use is still unlimited
            stockLabel.gameObject.SetActive(counted);
            // Out-of-stock palette blocks stay visible (so players learn they exist) but read as unavailable.
            outOfStock = counted && count <= 0;
            SetFaded(outOfStock || dragged);
        }
        // Faded while either holds: a drag's end must not brighten a palette block its own drop just used up.
        bool outOfStock, dragged;
        void LateUpdate()
        {
            // Past `enemy.` nothing is typed (onValidateInput), but the IME draws the syllable it is putting together (한글 조합 중)
            // before any check, so Hangul still showed there (2026-12-05, '한글도 안되도록 막아'): no IME while the caret is past the dot.
            if (kind == BlockKind.Variable && input && input.isFocused && EventSystem.current && EventSystem.current.currentInputModule &&
                EventSystem.current.currentInputModule.input is BaseInput ime)
            {
                int dot = input.text.IndexOf('.'), caret = Mathf.Min(input.selectionStringAnchorPosition, input.selectionStringFocusPosition) - (ime.compositionString ?? "").Length;
                var mode = dot >= 0 && caret > dot ? IMECompositionMode.Off : IMECompositionMode.On;
                if (ime.imeCompositionMode != mode) ime.imeCompositionMode = mode;
            }
            if(body){
                float target=BodyExpanded?1:0;
                float reveal=Mathf.MoveTowards(bodyReveal,target,Time.unscaledDeltaTime/ .13f);
                if(!Mathf.Approximately(reveal,bodyReveal)){bodyReveal=reveal;LayoutRebuilder.MarkLayoutForRebuild(rect);}
            }
            if (!IsPalette || !stockLabel || !stockLabel.gameObject.activeSelf) return;
            // One count column at the palette's right edge for every block, each count centred in it and on its block's first line.
            var edge = rect.InverseTransformPoint(stockColumn.TransformPoint(new Vector3(stockColumn.rect.xMax - 8, 0, 0)));
            var label = stockLabel.rectTransform;
            var at = new Vector2(edge.x - rect.rect.xMax - label.rect.width * .5f, -Mathf.Min(rect.rect.height, headHeight) * .5f);
            if (label.anchoredPosition != at) label.anchoredPosition = at;
        }
        public void SelectOption(int value) { dropdown.value = value; }
        internal void LoadData(CodeBlock data)
        {
            if (kind == BlockKind.Number || Names) { input.SetTextWithoutNotify(data.Value); FitInput(input, MinField, Caret); }
            if (kind == BlockKind.DeclareVariable || kind == BlockKind.Def) RetainedName = data.Value;
            if (Choices(kind) is string[] choices) { dropdown.SetValueWithoutNotify(Array.IndexOf(choices, data.Value)); FitDropdown(dropdown); }
            int skip = kind == BlockKind.Def ? data.Arguments.Count : 0; // a def's Arguments are its card's place (the zone's to read)
            if (kind == BlockKind.Variable)
            {
                bool member = Array.IndexOf(MemberKinds, data.Kind) >= 0;
                variableName = member ? data.Arguments[0].Value : data.Value;
                input.SetTextWithoutNotify(variableName + (member ? "." : "")); FitInput(input, MinField, Caret);
                dropdown.ClearOptions(); dropdown.AddOptions(new List<string> { "메서드 선택" }); dropdown.AddOptions(new List<string>(Methods));
                dropdown.SetValueWithoutNotify(Array.IndexOf(MemberKinds, data.Kind) + 1);
                RefreshVariableOptions();
                if (data.Kind == BlockKind.Variable) return;
                skip = 1;
            }
            for (int i = 0; i < data.Arguments.Count - skip; i++)
                arguments[i].Load(data.Arguments[i + skip] == null ? Array.Empty<CodeBlock>() : new[] { data.Arguments[i + skip] });
            if (body) body.Load(data.Body);
        }

        public CodeBlock Read()
        {
            var block = new CodeBlock(Kind);
            if (kind == BlockKind.Number || Names) block.Value = input.text;
            if (Choices(kind) is string[] choices) block.Value = choices[dropdown.value];
            if (kind == BlockKind.Variable)
            {
                if (Kind == BlockKind.Variable) { block.Value = input.text; return block; }
                block.Arguments.Add(new CodeBlock(BlockKind.Variable, VariableName));
                if (Kind != BlockKind.Distance) return block; // the other members take only their receiver
            }
            foreach (var argument in arguments) block.Arguments.Add(argument.ReadArgument());
            if (body) block.Body.AddRange(body.Read());
            return block;
        }
        public IEnumerable<CommandBlockView> Descendants()
        {
            yield return this;
            if (kind == BlockKind.Variable && Kind != BlockKind.Distance) yield break;
            foreach (var zone in arguments)
                foreach (var child in zone.AllBlocks()) yield return child;
            if (body) foreach (var child in body.AllBlocks()) yield return child;
        }
        public CommandBlockView Copy(Transform parent)
        {
            var copy = Instantiate(this, parent);
            copy.transform.localScale = Vector3.one; // a palette block may be drawn smaller to fit the list (CommandCodingPanel.FitPalette)
            copy.Bind(Panel, null);
            copy.gameObject.SetActive(true);
            // LayoutGroup measurements are not copied by Instantiate. Measure the
            // header and nested slots before placement or the drag ghost reads them.
            LayoutRebuilder.ForceRebuildLayoutImmediate(copy.Rect);
            return copy;
        }
        // The block left behind while dragged fades; the copy under the cursor is the block lifted, a little larger on a
        // deeper shadow (비주얼_레퍼런스.md 4).
        public void SetDragAppearance(bool dragged)
        {
            this.dragged = dragged;
            SetFaded(dragged || outOfStock);
            canvasGroup.blocksRaycasts = !dragged;
        }
        // Shapes mix towards the paper (CommandBlockShape.Fade, opaque); texts and fields dim through their renderers.
        void SetFaded(bool faded)
        {
            foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            {
                if (graphic.GetComponentInParent<CommandBlockView>(true) != this) continue;
                if (graphic is CommandBlockShape part) { part.Fade = faded ? .65f : 0; part.SetVerticesDirty(); }
                else graphic.canvasRenderer.SetAlpha(faded ? .45f : 1);
            }
        }
        public void SetGhostAppearance()
        {
            canvasGroup.alpha = 1; canvasGroup.blocksRaycasts = false;
            rect.localScale = Vector3.one * 1.05f;
            shape.Lifted = true; shape.SetVerticesDirty();
        }
        // The snap preview's copy where a dragged block will land: see-through and flat (draft 1, the ghost block).
        public void SetLandingAppearance() { canvasGroup.alpha = .4f; canvasGroup.blocksRaycasts = false; }
        public void JoinNext(bool joined) { shape.JoinNext = joined; shape.SetVerticesDirty(); }
        public void SetLayoutHorizontal()
        {
            float inset = IsStatement ? 6 : ExpressionPad;
            Place(header, Margin, inset, rect.rect.width - 2 * Margin, headHeight - 2 * inset);
            if (body) {
                float reveal=BodyReveal;
                // The collapsed strip remains a tutorial/click target at the bottom of the header.
                float bodyInset = reveal > 0 ? Card ? CommandCodingPanel.DefInset : CommandBlockShape.ControlSpineWidth : 24;
                Place(body.Rect, bodyInset, reveal > 0 ? headHeight + CardGap : headHeight - 8,
                    rect.rect.width - bodyInset - (reveal > 0 ? Card ? bodyInset : 0 : 8), reveal > 0 ? body.preferredHeight * reveal : 8);
                if(bodyVisibility){bodyVisibility.alpha=reveal;bodyVisibility.blocksRaycasts=!IsPalette&&!readOnlyPreview;}
                shape.Configure(PythonTreeCompiler.OutputSlot(Kind),reveal>0,true);
            }
        }
        public void SetLayoutVertical()
        {
            SetLayoutHorizontal();
            shape.HeaderHeight = headHeight;
            shape.SetVerticesDirty();
            PlaceProblem();
        }
        public static void Place(RectTransform child, float x, float y, float width, float height)
        {
            child.anchorMin = child.anchorMax = child.pivot = new Vector2(0, 1);
            child.anchoredPosition = new Vector2(x, -y);
            child.sizeDelta = new Vector2(width, height);
        }
        public void BringToFront()
        {
            if (IsPalette) return;
            var outer = this;
            while (outer.Owner && outer.Owner.ParentBlock) outer = outer.Owner.ParentBlock;
            outer.Owner?.BringToFront(outer);
        }
        public void OnPointerDown(PointerEventData e) => BringToFront();
        public void OnBeginDrag(PointerEventData e) { if (!readOnlyPreview && e.button == PointerEventData.InputButton.Left) { BringToFront(); Panel.BeginDrag(this, e); } }
        public void OnDrag(PointerEventData e) { if(!readOnlyPreview)Panel.MoveDrag(e); }
        public void OnEndDrag(PointerEventData e)
        {
            if (!readOnlyPreview && Panel.Dragged == this) Panel.FinishDrag(e);
        }
        public void OnPointerClick(PointerEventData e)
        {
            if(readOnlyPreview)return;
            if (e.button == PointerEventData.InputButton.Left && IsPalette) Panel.AddFromPalette(this);
            else if (e.button == PointerEventData.InputButton.Right && !IsPalette) Panel.RightClick(this, e);
            e.Use();
        }
    }
}
