using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    public sealed partial class CommandCodingPanel : MonoBehaviour
    {
        [Serializable]
        public struct PaletteItem { public CommandBlockView view; public int category; }
        [SerializeField] TMP_InputField functionName;
        [SerializeField] TMP_Text pythonPreview;
        [SerializeField] TMP_Text status;
        [SerializeField] CommandDropZone program;
        [SerializeField] RectTransform definitionPanel;
        [SerializeField] RectTransform dragLayer;
        [SerializeField] PaletteItem[] palette = Array.Empty<PaletteItem>();
        [SerializeField] Button[] categoryButtons = Array.Empty<Button>();
        [SerializeField] RectTransform variablePalette;
        [SerializeField] CommandBlockView variablePrefab;
        [SerializeField] GameObject variableEmptyHint;
        [SerializeField, Tooltip("Optional hint shown while the program has no blocks.")] GameObject programEmptyHint;
        // The editor's own parts, in CodeEditorUI.prefab (UIModules.BuildCodeEditorParts made them as this once built them at
        // run time): the code fills in their text, colour state and place; their size, font, colours and sprites are the prefab's.
        [Header("Parts")]
        [SerializeField, Tooltip("On each block tab (Library/Categories/CategoryN/Dot) a dot of its blocks' colour, hidden while the tab is chosen")] Image[] tabDots = Array.Empty<Image>();
        [SerializeField, Tooltip("The def robot_N(): block round the start anchor (Program/DefBlock), its header the name row (TitleBar); it follows the code's size")] CommandBlockShape defBlock;
        [SerializeField, Tooltip("자연어, 블록, 파이썬 (Editor/ModeTabs), in that order; a tab not chosen keeps the prefab's colours")] Button[] modeTabs = Array.Empty<Button>();
        [SerializeField, Tooltip("The chosen tab's fill and text")] Color tabChosen = UITheme.Sky, tabChosenText = UITheme.Ink;
        [SerializeField, Tooltip("The block list, hidden while the Python tab is up (the code area takes its room)")] CanvasGroup library;
        [SerializeField, Tooltip("The Python tab's page over the code area (Editor/PythonInput). Its own text is clear (it places the caret and the selection); the layers on it are the current line's band, the coloured copy, the line numbers and the underlines")] TMP_InputField pythonInput;
        [SerializeField] Image currentLine;
        [SerializeField] TMP_Text coloured, lineNumbers;
        [SerializeField] CodeSquiggles squiggles;
        [SerializeField, Tooltip("The completion list under the word being typed (PythonInput/Completion) and its row, cloned per item: the template's colour is the chosen row's, its text's an item that works")] RectTransform completionBox;
        [SerializeField] Image completionItem;
        [SerializeField, Tooltip("The call's parameter hint under the caret (PythonInput/ParameterHint) and its text")] RectTransform hintBox;
        [SerializeField] TMP_Text hintLabel;
        [SerializeField, Tooltip("The ! on a Python line with a problem (PythonInput/Text Area/Text/GutterMark), cloned per line at its x: it looks like an 오류's")] Button gutterMark;
        [SerializeField, Tooltip("An 에러's fill and text, on the gutter's ! and the problem tip (an 오류's are the parts' own)")] Color warningFill = CommandBlockView.WarningColor, warningText = UITheme.Ink;
        [SerializeField, Tooltip("The message beside a line with a problem (ProblemTip), in an 오류's look; it takes its text's width up to the room in the code area")] RectTransform tip;
        [SerializeField] TMP_Text tipLabel;
        [SerializeField, Tooltip("The right-click menu over the editor (Block menu): its clear sheet shuts it on a click elsewhere, its box goes to the pointer, its button is cloned per item and its red note shows when a paste cannot go")] GameObject menu;
        [SerializeField] RectTransform menuBox;
        [SerializeField] Button menuItem;
        [SerializeField] RectTransform menuNote;
        [SerializeField, Tooltip("삭제's fill (the other items keep the button's own)")] Color menuDanger = UITheme.Coral;
        Dictionary<string, PythonTreeCompiler.Sort> sorts = new Dictionary<string, PythonTreeCompiler.Sort>();
        // The team board's names, so a robot's code may use them (DefenseCodeEditor gives the battle's); null outside a battle.
        public Func<PythonTreeCompiler.Shared> Shared { get; set; }
        // A def card renamed (old, new), its calls here already following: the battle's editor takes the other robots' along.
        public Action<string, string> FunctionRenamed { get; set; }
        // 에러 for an action block that runs on the robot being edited but weakly (another robot's attack); null: none.
        public Func<BlockKind, string> ActionWarning { get; set; }
        // 오류 for an action block this robot cannot do at all (block() off the tank); null: none.
        public Func<BlockKind, string> ActionError { get; set; }
        // A name this code's functions may not take: in a robot's code the library's and the other robots' functions; in the
        // library (BoardMode, whose Shared lists every robot's) any robot's function.
        bool Taken(string name) => Shared?.Invoke() is PythonTreeCompiler.Shared shared && (BoardMode ? shared.Robots(name) : shared.Taken(name));
        internal string TakenMessage(string name) => PythonTreeCompiler.TakenBy(name, Shared?.Invoke(), BoardMode);
        // The library's (the team board's) def cards are edited here too: then the code compiles as the library, its Python
        // text has no header, and no def card of its own stands round a start (2026-12-05, '라이브러리 블록 삭제해').
        public bool BoardMode
        {
            get => boardMode;
            set
            {
                boardMode = value; chainsVersion = -1;
                if (defBlock) defBlock.gameObject.SetActive(!value);
                if (pythonInput is CodeInputField code) code.NameLocked = value;
            }
        }
        bool boardMode;
        // The room left of the block list that it and the code area take (the library: no robot preview or stats there,
        // 2026-12-05 '왼쪽에 빈공간 없애'); set before the code loads. Its 블록 인벤토리 title, over the window's title then, hides.
        public float LeftRoom { get; set; }
        public RectTransform BlockList => library ? (RectTransform)library.transform : null;
        List<CommandBlockView> dragging = new List<CommandBlockView>();
        readonly List<CommandBlockView> ghosts = new List<CommandBlockView>();
        // See-through copies of the dragged lines where they will land (snap preview draft 1), and the zone opened for them.
        readonly List<CommandBlockView> landing = new List<CommandBlockView>();
        CommandDropZone gapZone;
        // Where the landing copies go once the layout pass has opened the room (PlaceLanding): zone-local, or from anchor's
        // top-left when the room opens under a line of a free chain (that line moves when a room above it closes).
        CommandDropZone landingZone; CommandBlockView landingAnchor; Vector2 landingAt;
        // What the snap preview was last worked out from: the pointer and where the code sits (a pan or zoom under a still
        // pointer moves it). A pass that moved the lines is followed by one more on the lines where the layout put them.
        Vector2 previewPointer; Matrix4x4 previewView; bool previewStale; int previewFrame = -1;
        readonly List<Vector2> ghostOffsets = new List<Vector2>();
        readonly Vector3[] dragCorners = new Vector3[4];
        CommandDropZone selected;
        int selectedIndex = -1;
        CommandDropZone snapTarget;
        CommandBlockView openingBody;
        PointerEventData dragEvent;
        Vector2 programGrabOffset, dragGrabOffset;
        bool updating;
        bool initialized;
        bool loading;
        bool restoringHistory;
        string sizedFunctionName;
        float sizedTitleWidth = -1;
        // The def robot_N(): block round the start anchor (2026-11-25 request; a function card since 2026-12-02), its body
        // holding the chain that runs; drawn only (no CommandBlockView), so it cannot be dragged off or deleted, and the Python
        // text is as before. Its header is the name row that sat over the code area.
        RectTransform titleBar;
        TMP_Text defWord;
        float defMouth;
        // DefGap and DefInset: the card's room between its header band and the code, and left and right of the code; small, so
        // the code starts at the card's top-left (2026-12-02).
        public const float DefHeader = 52, DefEmptyMouth = 52, DefGap = 8, DefInset = 8;
        internal const float DefMinBodyWidth = 160;
        // The def block's top-left in the program's units: its side margin and header round the start anchor.
        public static Vector2 DefOrigin => CommandDropZone.FirstPosition + new Vector2(-DefInset, DefHeader + DefGap);
        public CommandWorkspace Workspace { get; private set; }
        public RectTransform DefBlock => defBlock ? defBlock.rectTransform : null;
        internal sealed class Draft
        {
            public string name, retainedName;
            public List<CommandDropZone.DraftGroup> groups;
        }
        public sealed class EditHistory
        {
            internal readonly List<Draft> states = new List<Draft>();
            internal int index = -1;
            // The three tabs (Docs/코딩_모드_3탭.md): the commit is the last code that became a block tree (the start chain),
            // numbered; each tab keeps a record of how it was left, tagged with the commit number then.
            internal List<CodeBlock> commit = new List<CodeBlock>();
            public int CommitNumber { get; internal set; }
            internal List<CommandDropZone.DraftGroup> blockRecord; internal int blockRecordCommit = -1;
            internal string pythonRecord, pythonRecordName; internal int pythonCaret, pythonRecordCommit = -1;
            public IReadOnlyList<CodeBlock> Commit => commit;
        }
        public EditHistory History { get; private set; } = new EditHistory();
        public bool CanUndo => History.index > 0;
        public bool CanRedo => History.index + 1 < History.states.Count;
        // Any field taking typed text, the Python tab's among them: its keys (Ctrl+Z) are the field's, not the block editor's.
        // A focused block input is the selected object under the program: the walk over every block only then (it ran every frame).
        public bool TextInputFocused => functionName.isFocused || PythonFocused ||
            EventSystem.current && EventSystem.current.currentSelectedGameObject && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(program.transform) &&
            program.AllBlocks().Any(b => b.TextInputFocused);
        public Func<string, IReadOnlyList<CodeBlock>, string> ApplyToTarget { get; set; }
        public Func<BlockKind, bool> IsAvailable { get; set; }
        public Func<BlockKind, int> Remaining { get; set; }
        public event Action<BlockKind, RectTransform, RectTransform> BlockDropped;
        // A palette block clicked, before it is added: the host may choose where it goes (a tutorial step's demo place).
        public Action<CommandBlockView> PaletteClicking { get; set; }
        internal Func<CommandBlockView, PointerEventData, CommandDropZone> GuidedDropZone { get; set; }
        // "block-pick" when a drag takes a block, "block-delete" when blocks leave the program; the host plays a sound.
        public event Action<string> Feedback;
        // A placed block copied with the right-click menu (a tutorial step waits on it, 2-5).
        public event Action Copied;
        readonly HashSet<CommandDropZone> zones = new HashSet<CommandDropZone>();
        internal void RegisterZone(CommandDropZone zone) => zones.Add(zone);
        internal bool CanTake(CommandBlockView source) => !source.IsPalette || (Remaining?.Invoke(source.Kind) ?? int.MaxValue) > 0;
        int currentCategory;
        public void RefreshPalette() => ShowCategory(currentCategory);
        // The player clicked a palette tab (not raised when code switches the tab).
        public event Action<int> CategoryChosen;
        public RectTransform CategoryTab(int category) =>
            category >= 0 && category < categoryButtons.Length && categoryButtons[category] ? (RectTransform)categoryButtons[category].transform : null;
        bool dropAccepted;
        static int nextName;
        public CommandDropZone Program => program;
        // The code area shown: the blocks' (Editor/Workspace) or, in the Python tab, the text's (Editor/PythonInput); the hint
        // window opens in its top-right corner (CodeEditorView.DockHint).
        public RectTransform CodeArea => Mode == CodingMode.Python && pythonInput ? (RectTransform)pythonInput.transform :
            program && program.GetComponentInParent<ScrollRect>(true) is ScrollRect scroll ? (RectTransform)scroll.transform : null;
        // The line under the code that reports what is wrong with it (the tutorial calls it the debugging line).
        public RectTransform StatusLine => status.rectTransform;
        public RectTransform ModeTabs => modeTabs.Length > 0 ? (RectTransform)modeTabs[0].transform.parent : null;
        public CommandDropZone SelectedZone => selected;
#if UNITY_EDITOR
        public CommandDropZone EditorSnapTarget => snapTarget;
        // A snap preview is up: the landing copies where the dragged blocks will go.
        public bool SnapPreviewShown => landing.Any(mark => mark && mark.gameObject.activeSelf);
        // How many times the snap preview was worked out (CodeEditorFrameProbe checks it is at most once a frame).
        public int EditorPreviewCount { get; private set; }
#endif
        public IReadOnlyList<PaletteItem> Palette => palette;
        public CommandBlockView VariableTemplate => variablePrefab;
        public CommandBlockView Dragged { get; private set; }
        public bool IsApplied { get; private set; }
        public string AppliedSource { get; private set; }
        public string FunctionName { get => functionName.text; set => functionName.text = value; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNames() => nextName = 0;
        void Start() => Initialize();
        void Initialize()
        {
            if (initialized) return;
            if (!functionName || !pythonPreview || !status || !program || !definitionPanel ||
                !dragLayer || !variablePalette || !variablePrefab || !variableEmptyHint)
                throw new InvalidOperationException(name + ": CommandCodingPanel의 Inspector 참조가 누락되었습니다.");
            initialized = true;
            if (string.IsNullOrWhiteSpace(functionName.text)) functionName.SetTextWithoutNotify("f" + nextName++);
            ownName = functionName.text;
            pythonPreview.richText = false;
            // The def name's box follows what is typed, like the blocks' fields.
            functionName.onValueChanged.AddListener(value =>
            {
                if (RenameFunction(null, ownName, value)) ownName = value;
                Changed();
            });
            RefreshFunctionNameSize();
            program.Bind(this, null);
            SetUpDef();
            var scroll = program.GetComponentInParent<ScrollRect>(true);
            if (scroll)
            {
                var view = scroll.viewport ? scroll.viewport : (RectTransform)program.transform.parent;
                Workspace = view.gameObject.AddComponent<CommandWorkspace>();
                Workspace.Bind(this, scroll);
                ShowDefAtTopLeft();
            }
            foreach (var item in palette) item.view.Bind(this, null, true);
            var list = palette.Length > 0 && palette[0].view ? palette[0].view.GetComponentInParent<ScrollRect>(true) : null;
            if (list) list.inertia = false; // the block list stops where the pointer lets go, like the code area
            paletteList = list;
            variablePrefab.Bind(this, null, true);
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                int category = i;
                categoryButtons[i].onClick.AddListener(() => { ShowCategory(category); CategoryChosen?.Invoke(category); });
            }
            // The shortcut line sits on the blue backdrop: bold, outlined and 18 px at least (3.7:1 bare white).
            if (UITheme.Bold && UITheme.Caption) { status.font = UITheme.Bold; status.fontSharedMaterial = UITheme.Caption; status.fontSize = Mathf.Max(18, status.fontSize); }
            selected = program;
            ShowCategory(0);
            Changed();
        }
        // The block list scrolls up and down only (play feedback: it scrolled sideways): a block wider than the list is drawn
        // smaller to fit its width (the list's layout groups count the children's scale).
        ScrollRect paletteList;
        // Fitted again only for a few frames after the list was shown or its blocks changed (their widths come with the next
        // layout pass), or when the list's width changed.
        int paletteFitUntil; float paletteFitWidth = -1; bool paletteShown;
        readonly List<CommandBlockView> paletteViews = new List<CommandBlockView>();
        void FitPalette()
        {
            bool shown = paletteList && paletteList.content && paletteList.gameObject.activeInHierarchy;
            if (shown && !paletteShown) paletteFitUntil = Time.frameCount + 2;
            paletteShown = shown;
            if (!shown) return;
            var content = paletteList.content;
            if (Time.frameCount > paletteFitUntil && content.rect.width == paletteFitWidth) return;
            paletteFitWidth = content.rect.width;
            var group = content.GetComponent<LayoutGroup>();
            float room = content.rect.width - (group ? group.padding.horizontal : 0) - 4;
            if (room <= 0) return;
            content.GetComponentsInChildren(paletteViews);
            foreach (var view in paletteViews)
            {
                if (view.transform.parent.GetComponentInParent<CommandBlockView>()) continue; // a block inside a palette block
                float scale = Mathf.Min(1, room / Mathf.Max(1, view.preferredWidth));
                if (!Mathf.Approximately(view.Rect.localScale.x, scale)) { view.Rect.localScale = new Vector3(scale, scale, 1); LayoutRebuilder.MarkLayoutForRebuild(content); }
            }
        }
        public void ShowCategory(int category)
        {
            currentCategory = category; paletteFitUntil = Time.frameCount + 2;
            foreach (var item in palette)
            {
                item.view.gameObject.SetActive(item.category == category && (IsAvailable?.Invoke(item.view.Kind) ?? true));
                item.view.SetStock(Remaining?.Invoke(item.view.Kind) ?? 0);
            }
            variablePrefab.SetStock(Remaining?.Invoke(BlockKind.Variable) ?? 0);
            variablePrefab.gameObject.SetActive(IsAvailable?.Invoke(BlockKind.Variable) ?? true);
            variablePalette.gameObject.SetActive(category == 2);
            // The chosen tab is filled with its blocks' colour, ink text and a little larger; the others are dark with muted
            // text and a dot of their blocks' colour (play feedback: a beige tab on the beige panel did not read as chosen).
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                bool chosen = i == category;
                categoryButtons[i].targetGraphic.color = chosen ? UITheme.BlockCategories[Mathf.Min(i, UITheme.BlockCategories.Length - 1)] : new Color(0.13f, 0.17f, 0.24f);
                var label = categoryButtons[i].GetComponentInChildren<TMP_Text>(true);
                // The dot's room on the left goes with the dot, so the chosen tab's name sits in its middle.
                if (label) { label.color = chosen ? UITheme.Ink : new Color(.72f, .8f, .86f); label.margin = new Vector4(chosen ? 0 : 14, 0, 0, 0); }
                if (i < tabDots.Length && tabDots[i]) tabDots[i].enabled = !chosen;
                categoryButtons[i].transform.localScale = Vector3.one * (chosen ? 1.06f : 1);
            }
        }
        // index: where a clicked block goes in the zone (a tutorial step's place mid-body); -1 at its end.
        internal void Select(CommandDropZone zone, int index = -1)
        {
            selected = zone; selectedIndex = index;
            // Selecting the command area says nothing: the message line keeps showing the last syntax error.
            if (zone.Slot != BlockSlotKind.Statement)
                ShowMessage(zone.Slot == BlockSlotKind.Condition ? "조건 슬롯 선택됨 · 논리 블록을 선택하세요." : "값 슬롯 선택됨 · 값 블록을 선택하세요.");
        }
        public void AddFromPalette(CommandBlockView source)
        {
            if (!CanTake(source)) { ShowMessage("보유 수량을 모두 사용했습니다."); return; }
            PaletteClicking?.Invoke(source);
            var target = selected ? selected : program;
            if (PythonTreeCompiler.OutputSlot(source.Kind) == BlockSlotKind.Statement && target.Slot != BlockSlotKind.Statement) target = program;
            if (target == program && program.FreePlacement)
            {
                if (PythonTreeCompiler.OutputSlot(source.Kind) != BlockSlotKind.Statement && source.BaseKind != BlockKind.Variable)
                { ShowMessage("값을 넣을 빈 슬롯을 선택하세요."); return; }
                if (program.Insert(source, program.Blocks.Count)) RevealProgramEnd();
                return;
            }
            int at = target == selected && selectedIndex >= 0 ? Mathf.Min(selectedIndex, target.Blocks.Count) : target.Blocks.Count;
            selectedIndex = -1;
            if (!target.Insert(source, at)) ShowMessage("먼저 맞는 모양의 빈 슬롯을 선택하거나, 블록을 원하는 위치로 드래그하세요.");
            else if (target == program && at == program.Blocks.Count - 1) RevealProgramEnd();
        }
        // A click-add at the program's end lands below a long program: pan the workspace up to it.
        // ponytail: only top-level appends; a block added inside a nested block at the bottom does not scroll.
        void RevealProgramEnd()
        {
            var last = program.StartChain().LastOrDefault();
            if (!Workspace || !last) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(program.Rect);
            Workspace.KeepInView(last.Rect);
        }
        // The prefab's def block (its colour, the name row in it) drawn as a function card with a header as tall as the code expects.
        void SetUpDef()
        {
            if (!defBlock) return;
            defBlock.Configure(BlockSlotKind.Statement, true, true);
            defBlock.Card = true;
            defBlock.color = UITheme.MainDef; // placed def cards (CommandBlockView) keep the prefab's green
            defBlock.HeaderHeight = DefHeader;
            titleBar = (RectTransform)functionName.transform.parent;
            defWord = titleBar.Find("Def")?.GetComponent<TMP_Text>();
            foreach (var word in titleBar.GetComponentsInChildren<TMP_Text>(true)) word.color = UITheme.Ink; // dark words on the light card
            defMouth = DefEmptyMouth;
            LayoutDef();
        }
        // The def card's body follows the chain that runs (one line high when empty), easing like a C block's body, with the
        // same margin left and right of the code.
        void LayoutDef()
        {
            var chain = program.StartChainSize();
            float mouth = Mathf.Max(DefEmptyMouth, chain.y);
            defMouth = Mathf.Abs(defMouth - mouth) < .5f ? mouth : Mathf.Lerp(defMouth, mouth, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 25));
            float width = Mathf.Max(LayoutUtility.GetPreferredWidth(titleBar) + 28, 2 * DefInset + Mathf.Max(DefMinBodyWidth, chain.x));
            var size = new Vector2(width, DefHeader + DefGap + defMouth + CommandBlockShape.ControlFooterHeight);
            if (defBlock.rectTransform.sizeDelta == size) return;
            CommandBlockView.Place(defBlock.rectTransform, DefOrigin.x, -DefOrigin.y, size.x, size.y);
            defBlock.SetVerticesDirty();
        }
        // Pans the code so the def block sits at the code area's top-left; zoom and blocks stay as they are. Done when the editor
        // shows another robot's code (the editor has no block/text modes: its Python view and preview toggles are switched off).
        public void ShowDefAtTopLeft() { if (Workspace) Workspace.ShowAtTopLeft(DefOrigin); }
        // The def card dragged (CommandWorkspace): everything else moves back by as much, so it stays put on screen.
        internal void ShiftAllButDef(Vector2 by)
        {
            foreach (var chain in Chains())
                if (chain[0] != DefBlock) foreach (var block in chain) block.anchoredPosition += by;
        }
        // The function card on top under a screen point (CommandWorkspace: a press inside one drags it).
        internal CommandBlockView CardAt(Vector2 screen, Camera camera) => program.Functions()
            .Where(card => RectTransformUtility.RectangleContainsScreenPoint(card.Rect, screen, camera)).OrderByDescending(card => card.Rect.GetSiblingIndex()).FirstOrDefault();
        // The function cards keep their places in the code (Read): committed once the drag ends.
        internal void CommitCardPlaces() { if (program.Functions().Any()) Changed(); }
        // What the off-screen note looks for: the def block (with the program in it), each function card and each loose chain.
        // Read every frame, so made again only when the program's lines or links changed.
        readonly List<IReadOnlyList<RectTransform>> chains = new List<IReadOnlyList<RectTransform>>();
        int chainsVersion = -1;
        internal IReadOnlyList<IReadOnlyList<RectTransform>> Chains()
        {
            if (chainsVersion == program.Version) return chains;
            chainsVersion = program.Version; chains.Clear();
            if (defBlock && defBlock.gameObject.activeSelf) chains.Add(new[] { defBlock.rectTransform });
            foreach (var card in program.Functions()) chains.Add(new[] { card.Rect });
            foreach (var root in program.LooseRoots()) chains.Add(program.Group(root).Select(b => b.Rect).ToList());
            return chains;
        }
        public void ShowMessage(string text) => status.text = text;
        internal void FillNewLoop(CommandBlockView block)
        {
            if (block.Kind == BlockKind.Def) block.SetName(NextFunctionName());
            // range(10): the loop comes with the one value it is made for. A for-each's list stays empty for the player to fill
            // (2026-12-05, 'for e in list 했을때 getenemies() 들어있으면 안돼').
            if (block.Kind != BlockKind.For || block.Arguments[0].Blocks.Count != 0) return;
            var value = palette.FirstOrDefault(item => item.view.BaseKind == BlockKind.Number).view;
            if (value && (IsAvailable?.Invoke(BlockKind.Number) ?? true) && CanTake(value))
                block.Arguments[0].Load(new[] { new CodeBlock(BlockKind.Number, "10") });
        }
        internal PythonTreeCompiler.Sort SortOf(string name) => sorts.TryGetValue(name ?? "", out var sort) ? sort : PythonTreeCompiler.Sort.None;
        // A function's new name goes to its calls (def: the card renamed, null for the robot's own function). False when
        // another function already has the new name: the calls wait under the old one, as a variable's uses do.
        string ownName;
        internal bool RenameFunction(CommandBlockView def, string previous, string current)
        {
            try { current = PythonTreeCompiler.NormalizeFunctionName(current); }
            catch (InvalidFunctionNameError) { return false; }
            var others = program.Functions().Where(card => card != def).Select(card => card.VariableName).ToList();
            if (def) others.Add(functionName.text);
            if (PythonTreeParser.Known(current) || others.Contains(current) || Taken(current)) return false;
            if (string.IsNullOrEmpty(previous) || string.IsNullOrEmpty(current) || others.Contains(previous)) return true;
            foreach (var block in program.AllBlocks())
                if (block.BaseKind == BlockKind.Call && block.VariableName == previous) block.SetName(current);
            if (def && previous != current) FunctionRenamed?.Invoke(previous, current);
            return true;
        }
        string NextFunctionName()
        {
            var taken = new HashSet<string>();
            foreach (string name in program.Functions().Select(card => card.VariableName).Append(functionName.text))
            {
                try { taken.Add(PythonTreeCompiler.NormalizeFunctionName(name)); }
                catch (InvalidFunctionNameError) { }
            }
            int number = 1;
            string candidate = "func_1";
            while (taken.Contains(candidate) || Taken(candidate)) candidate = "func_" + ++number;
            return candidate;
        }
        string callName;
        void SyncVariables()
        {
            // The palette's call block calls the newest function, so a copy of it works as it lands; with no def card left it
            // goes back to its own name (2026-12-05, 'func_ 숫자가 높아지는데 삭제했을때 내려가게도').
            var newest = program.Functions().LastOrDefault();
            var call = palette.FirstOrDefault(item => item.view && item.view.BaseKind == BlockKind.Call).view;
            if (call)
            {
                callName ??= call.VariableName;
                string want = newest ? newest.VariableName : callName;
                if (call.VariableName != want) call.SetName(want);
            }
            // What each name holds as the code assigns it (an enemy, a robot, a list, a list's item), the board's names first:
            // the members offered after `name.` follow it. A for-each's name is an enemy until its list says otherwise.
            var assigned = new List<CodeBlock>();
            foreach (var block in program.AllBlocks())
            {
                if (block.BaseKind != BlockKind.DeclareVariable && block.BaseKind != BlockKind.ForEach) continue;
                string name;
                try { name = PythonTreeCompiler.NormalizeIdentifier(block.VariableName); }
                catch (FormatException) { name = block.RetainedName; }
                if (string.IsNullOrEmpty(name)) continue;
                var line = new CodeBlock(block.BaseKind, name, block.Arguments.Count > 0 ? block.Arguments[0].ReadArgument() : null);
                assigned.Add(line);
            }
            sorts = PythonTreeCompiler.Sorts(assigned, BoardMode ? null : Shared?.Invoke());
            foreach (var block in program.AllBlocks()) if (block.BaseKind == BlockKind.Variable) block.RefreshVariableOptions();
            variableEmptyHint.SetActive(false);
        }
        internal void Changed()
        {
            RefreshFunctionNameSize();
            if (updating) return;
            updating = true;
            IsApplied = false;
            try
            {
                SyncVariables();
                UpdateCommit();
                Diagnose();
                var blocks = CompilePreview(out string source);
                if (!loading) Publish(blocks, source);
            }
            catch (CodeError error) when (error is NameTakenError || error is InvalidFunctionNameError)
            {
                // An invalid or taken name leaves the last working program on the robot.
                pythonPreview.text = "# 미완성: 블록 연결과 입력을 완성해 주세요.";
                ShowMessage("코드가 바뀌지 않음 · 로봇은 마지막 정상 코드로 움직여요 · " + Counts(Math.Max(1, ErrorCount), WarningCount) + ProblemText(error));
            }
            catch (FormatException error)
            {
                pythonPreview.text = "# 미완성: 블록 연결과 입력을 완성해 주세요.";
                if (!loading) ClearTarget();
                ShowMessage("미완성 · 로봇이 행동하지 않음 · " + Counts(Math.Max(1, ErrorCount), WarningCount) + ProblemText(error));
            }
            finally
            {
                updating = false;
                if (programEmptyHint) programEmptyHint.SetActive(program.Blocks.Count == 0);
                RefreshPalette();
                LayoutRebuilder.MarkLayoutForRebuild(program.Rect);
                if (!loading && !restoringHistory) RecordHistory();
            }
        }
        void RecordHistory()
        {
            var state = new Draft { name = functionName.text, retainedName = ownName, groups = program.CaptureDraft() };
            if (History.index >= 0 && SameDraft(History.states[History.index], state)) return;
            History.states.RemoveRange(History.index + 1, History.states.Count - History.index - 1);
            History.states.Add(state);
            if (History.states.Count > 100) History.states.RemoveAt(0);
            History.index = History.states.Count - 1;
        }
        static bool SameDraft(Draft left, Draft right) => left.name == right.name && left.retainedName == right.retainedName && left.groups.Count == right.groups.Count &&
            left.groups.Zip(right.groups, (a, b) => a.position == b.position && SameBlocks(a.blocks, b.blocks)).All(equal => equal);
        static bool SameBlocks(IReadOnlyList<CodeBlock> left, IReadOnlyList<CodeBlock> right) =>
            left.Count == right.Count && left.Zip(right, SameBlock).All(equal => equal);
        static bool SameBlock(CodeBlock left, CodeBlock right) => left == null || right == null ? left == right :
            left.Kind == right.Kind && left.Value == right.Value && SameBlocks(left.Arguments, right.Arguments) && SameBlocks(left.Body, right.Body);
        // While the Python page is typed in, undo and redo step through its text (the field has no undo of its own).
        public void Undo() { if (PythonFocused) StepPython(-1); else if (CanUndo && !Dragged) { History.index--; RestoreHistory(); } }
        public void Redo() { if (PythonFocused) StepPython(1); else if (CanRedo && !Dragged) { History.index++; RestoreHistory(); } }
        public void LoadHistory(EditHistory history)
        {
            if (history == null || history.index < 0) throw new ArgumentException("편집 기록이 비어 있습니다.");
            Initialize(); History = history; quietProblems = true; HideTip();
            try { RestoreHistory(false); if (tabsOn) Enter(false); }
            finally { quietProblems = false; }
            ShowDefAtTopLeft();
        }
        // refreshText: an undo in the Python tab shows the restored code (LoadHistory leaves that to Enter and the record).
        void RestoreHistory(bool refreshText = true)
        {
            EndDrag(); restoringHistory = true; updating = true;
            try
            {
                var draft = History.states[History.index];
                functionName.SetTextWithoutNotify(draft.name); ownName = draft.retainedName; RefreshFunctionNameSize();
                selected = program;
                program.RestoreDraft(draft.groups);
                updating = false;
                Changed(); // Revalidate syntax and current inventory before applying.
                // In the Python tab an undo shows the restored commit as text (undo goes commit by commit).
                if (refreshText && Mode == CodingMode.Python && pythonInput)
                {
                    if (program.LooseRoots().Any()) LoadSilently(History.commit);
                    ShowCommitText(); ReadPython();
                }
            }
            finally { updating = false; restoringHistory = false; }
        }
        public void ClearProgram()
        {
            EndDrag(); updating = true;
            try { selected = program; program.Load(Array.Empty<CodeBlock>()); }
            finally { updating = false; }
            Changed();
        }
        // A draft with a syntax error is still saved: the robot gets no code (it stops) instead of keeping the last working one.
        void ClearTarget()
        {
            try { ApplyToTarget?.Invoke(functionName.text, Array.Empty<CodeBlock>()); }
            catch (FormatException) { } // no robot to apply to (editor closing); the draft stays in the editor
            AppliedSource = null;
        }
        List<CodeBlock> CompilePreview(out string source)
        {
            var blocks = program.Read();
            source = BoardMode ? PythonTreeCompiler.CompileBoard(blocks, out _, Shared?.Invoke()) : PythonTreeCompiler.Compile(functionName.text, blocks, Shared?.Invoke());
            pythonPreview.text = source;
            return blocks;
        }
        void Publish(IReadOnlyList<CodeBlock> blocks, string source)
        {
            string appliedMessage = ApplyToTarget?.Invoke(functionName.text, blocks);
            AppliedSource = source; IsApplied = true;
            // 에러 (CodeLint, the stale enemy loop among them) runs the robot all the same; the line says so.
            var warning = problems.FirstOrDefault(p => !p.error);
            // No "자동 적용됨" line (2026-12-03): the line shows only what the target says (an empty robot) and warnings.
            string warningText = warning.statement != null ? Counts(0, WarningCount) + LineOf(warning.statement) + warning.message : "";
            ShowMessage(string.Join(" · ", new[] { appliedMessage, warningText }.Where(part => !string.IsNullOrEmpty(part))));
        }
        public void LoadProgram(string name, IReadOnlyList<CodeBlock> blocks)
        {
            loading = true;
            History = new EditHistory();
            try
            {
                Initialize(); EndDrag(); updating = true;
                functionName.SetTextWithoutNotify(name); ownName = name; RefreshFunctionNameSize(); selected = program; program.Load(blocks);
            }
            finally { updating = false; loading = false; }
            quietProblems = true; HideTip(); // a message of the code that was there goes with it
            try { Changed(); if (tabsOn) Enter(false); }
            finally { quietProblems = false; }
            ShowDefAtTopLeft();
        }
        internal CommandBlockView CreateBlock(CodeBlock data, Transform parent)
        {
            if (data.Kind == BlockKind.Attack) data = new CodeBlock(BlockKind.Shot, data.Value, data.Arguments.ToArray());
            // is_dead() and type are a variable's members only (typed after `enemy.`), like distance( and hp.
            bool member = data.Kind is BlockKind.IsDead or BlockKind.EnemyTypeOf or BlockKind.Front or BlockKind.Top or BlockKind.Size or BlockKind.Reflecting or BlockKind.Left or BlockKind.Right or
                BlockKind.WeakPoint or BlockKind.Role;
            if (member && data.Arguments.FirstOrDefault()?.Kind != BlockKind.Variable)
                throw new FormatException(PythonTreeCompiler.Label(data.Kind) + "는 변수 뒤에 점을 찍어 씁니다. 예: enemy." + PythonTreeCompiler.Label(data.Kind));
            bool variable = member || data.Kind == BlockKind.Variable || data.Kind == BlockKind.Distance || data.Kind == BlockKind.Hp;
            var template = variable ? variablePrefab : palette.FirstOrDefault(item => item.view.BaseKind == data.Kind).view;
            if (!template) throw new FormatException("블록 프리팹이 연결되지 않았습니다: " + data.Kind);
            var view = Instantiate(template, parent);
            view.transform.localScale = Vector3.one; // the template may be drawn smaller in the list (FitPalette)
            view.Bind(this, null); view.gameObject.SetActive(true); view.LoadData(data);
            return view;
        }
        public void BeginDrag(CommandBlockView source, PointerEventData e)
        {
            if (Dragged || !CanTake(source)) return;
            Dragged = source; Feedback?.Invoke("block-pick");
            dropAccepted = false;
            dragging = CommandDropZone.Moving(source);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(program.Rect, e.pressPosition, e.pressEventCamera, out var programPress);
            programGrabOffset = programPress - TopLeft(program.Rect, source.Rect);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, e.pressPosition, e.pressEventCamera, out var dragPress);
            var sourceDragTopLeft = TopLeft(dragLayer, source.Rect);
            dragGrabOffset = dragPress - sourceDragTopLeft;
            ghosts.Clear(); ghostOffsets.Clear(); landing.Clear();
            foreach (var block in dragging)
            {
                ghostOffsets.Add(TopLeft(dragLayer, block.Rect) - sourceDragTopLeft);
                var copy = block.Copy(dragLayer);
                copy.SetGhostAppearance();
                // As large as the block it lifts (the code area may be zoomed); a palette block's copy stays the palette's size.
                copy.Rect.localScale *= block.Rect.lossyScale.x / dragLayer.lossyScale.x;
                copy.Rect.anchorMin = copy.Rect.anchorMax = copy.Rect.pivot = new Vector2(0, 1);
                copy.Rect.sizeDelta = new Vector2(copy.preferredWidth, copy.preferredHeight);
                LayoutRebuilder.ForceRebuildLayoutImmediate(copy.Rect);
                ghosts.Add(copy);
                var mark = block.Copy(dragLayer);
                mark.SetLandingAppearance();
                mark.Rect.anchorMin = mark.Rect.anchorMax = mark.Rect.pivot = new Vector2(0, 1);
                mark.Rect.sizeDelta = new Vector2(mark.preferredWidth, mark.preferredHeight);
                LayoutRebuilder.ForceRebuildLayoutImmediate(mark.Rect);
                mark.gameObject.SetActive(false);
                landing.Add(mark);
            }
            foreach (var block in dragging) block.SetDragAppearance(true);
            previewStale = true;
            Canvas.willRenderCanvases -= PlaceLanding; Canvas.willRenderCanvases += PlaceLanding;
            MoveDrag(e);
        }
        // Top-left corner of block, in space's local coordinates.
        static Vector2 TopLeft(RectTransform space, RectTransform block) =>
            space.InverseTransformPoint(block.TransformPoint(new Vector3(block.rect.xMin, block.rect.yMax, 0)));
        public void MoveDrag(PointerEventData e)
        {
            if (ghosts.Count == 0) return;
            dragEvent=e;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, e.position, e.pressEventCamera, out var point))
                for (int i = 0; i < ghosts.Count; i++) ghosts[i].Rect.localPosition = point - dragGrabOffset + ghostOffsets[i];
            RefreshPreview(e);
        }
        // The snap preview is worked out again only when what it reads has changed, once a frame from LateUpdate (play
        // feedback: dragging stuttered; it ran twice every frame, each time laying out the whole program twice).
        void RefreshPreview(PointerEventData e)
        {
            var view = program.Rect.localToWorldMatrix;
            if (!previewStale && e.position == previewPointer && view == previewView) return;
            previewPointer = e.position; previewView = view; previewFrame = Time.frameCount;
            previewStale = UpdateSnapPreview(e);
        }
        public void RefreshFunctionNameSize()
        {
            if (!functionName || !functionName.textComponent) return;
            var title = functionName.transform.parent as RectTransform;
            var layout = functionName.GetComponent<LayoutElement>();
            if (!title || !layout) return;
            float reserved = 0;
            var group = title.GetComponent<HorizontalLayoutGroup>();
            int siblings = 0;
            foreach (RectTransform child in title)
            {
                if (child == functionName.transform || !child.gameObject.activeSelf) continue;
                var siblingLayout = child.GetComponent<LayoutElement>();
                if (siblingLayout && siblingLayout.ignoreLayout) continue;
                reserved += LayoutUtility.GetPreferredWidth(child);
                siblings++;
            }
            if (group) reserved += group.padding.horizontal + siblings * group.spacing;
            float available = Mathf.Max(64, title.rect.width - reserved);
            // As wide as the name, its text area's insets and the caret: `():` follows the name as in Python (2026-12-02).
            float inset = functionName.textViewport ? -functionName.textViewport.sizeDelta.x : 0;
            float width = Mathf.Min(Mathf.Ceil(functionName.textComponent.GetPreferredValues(functionName.text).x + inset + 1), available);
            layout.minWidth = width;
            layout.preferredWidth = width;
            layout.flexibleWidth = 0;
            sizedFunctionName = functionName.text;
            sizedTitleWidth = title.rect.width;
            LayoutRebuilder.MarkLayoutForRebuild(title);
        }
        void LateUpdate()
        {
            if (functionName && (sizedFunctionName != functionName.text ||
                ((RectTransform)functionName.transform.parent).rect.width != sizedTitleWidth)) RefreshFunctionNameSize();
            if (Dragged && dragEvent != null && previewFrame != Time.frameCount) RefreshPreview(dragEvent);
            if (defBlock && titleBar) LayoutDef();
        }
        // Whether t is in a dragged block or in a copy of one (the copies' slots are registered zones too).
        bool Lifted(Transform t)
        {
            foreach (var ghost in ghosts) if (t.IsChildOf(ghost.transform)) return true;
            foreach (var mark in landing) if (mark && t.IsChildOf(mark.transform)) return true;
            foreach (var block in dragging) if (t.IsChildOf(block.transform)) return true;
            return false;
        }
        // True when the body opened for the dragged blocks changed (laid out at the next layout pass).
        bool UpdateBodyPreview(PointerEventData e)
        {
            CommandBlockView candidate=null;
            if(Dragged && PythonTreeCompiler.OutputSlot(Dragged.Kind)==BlockSlotKind.Statement)
            foreach(var zone in zones){
                var block=zone?zone.ParentBlock:null;
                if(!block || block.Body!=zone || block.IsPalette || !block.gameObject.activeInHierarchy || Lifted(block.transform))continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(block.Rect,e.position,e.pressEventCamera,out var point);
                float down=block.Rect.rect.yMax-point.y,left=point.x-block.Rect.rect.xMin;
                var draggedBounds=DraggedBounds(block.Rect);
                float draggedLeft=draggedBounds.xMin-block.Rect.rect.xMin;
                // Enter through the lower half of the header; retain the opening while inside its cavity.
                float bottom=block==openingBody?Mathf.Max(block.Rect.rect.height,block.HeaderHeight+zone.preferredHeight+CommandBlockShape.ControlFooterHeight):block.HeaderHeight+Dragged.HeaderHeight*.5f+18;
                if(left<24 || left>block.Rect.rect.width+18 || down<block.HeaderHeight*.5f || down>bottom ||
                    block!=openingBody && down>block.HeaderHeight && draggedLeft<12 || !zone.Preview(Dragged,e))continue;
                if(!candidate || block.transform.IsChildOf(candidate.transform))candidate=block;
            }
            if(openingBody==candidate)return false;
            if(openingBody)openingBody.PreviewBody(false);openingBody=candidate;if(openingBody)openingBody.PreviewBody(true);
            return true;
        }
        // Works out where the dragged blocks would land and opens the room there; true when it moved the lines. The layout
        // pass lays them out (no rebuild here) and PlaceLanding then sets the landing copies in the room.
        bool UpdateSnapPreview(PointerEventData e)
        {
#if UNITY_EDITOR
            EditorPreviewCount++;
#endif
            bool moved = UpdateBodyPreview(e);
            snapTarget = null;
            zones.RemoveWhere(zone => !zone);
            var guided = GuidedDropZone?.Invoke(Dragged, e);
            CommandDropZone target = null;
            bool targetIsSocket = false;
            float targetOverlap = -1;
            float targetDistance = float.MaxValue;
            foreach (var zone in zones)
            {
                if (!zone.gameObject.activeInHierarchy || (zone.ParentBlock && zone.ParentBlock.IsPalette) || Lifted(zone.Rect)) continue;
                if(zone.ParentBlock && zone.ParentBlock.Body==zone && !zone.ParentBlock.BodyExpanded)continue;
                if (zone == guided && zone.Preview(Dragged, e)) { target = zone; break; }
                bool socket = !zone.FreePlacement && zone.Slot != BlockSlotKind.Statement;
                var bounds = DraggedBounds(zone.Rect);
                var area = zone.Rect.rect;
                bool pointerOver = (openingBody && zone==openingBody.Body) || RectTransformUtility.RectangleContainsScreenPoint(zone.Rect, e.position, e.pressEventCamera);
                // Keep the original pointer hit area and also accept overlap anywhere on the block.
                if ((!pointerOver && !bounds.Overlaps(area)) || !zone.Preview(Dragged, e)) continue;
                float overlap = Mathf.Max(0, Mathf.Min(bounds.xMax, area.xMax) - Mathf.Max(bounds.xMin, area.xMin)) *
                    Mathf.Max(0, Mathf.Min(bounds.yMax, area.yMax) - Mathf.Max(bounds.yMin, area.yMin));
                overlap /= Mathf.Max(1, Mathf.Min(bounds.width * bounds.height, area.width * area.height));
                float distance = (bounds.center - area.center).sqrMagnitude;
                if (!target || socket && !targetIsSocket || socket == targetIsSocket &&
                    (socket ? overlap > targetOverlap || Mathf.Approximately(overlap, targetOverlap) && distance < targetDistance :
                        zone.Rect.IsChildOf(target.Rect)))
                { target = zone; targetIsSocket = socket; targetOverlap = overlap; targetDistance = distance; }
            }
            if (!target)
            {
                if (gapZone) { moved |= gapZone.CloseGap(); gapZone = null; }
                ShowLanding(null, default);
                return moved;
            }
            snapTarget = target;
            // Room opens where it will land and a see-through copy sits in it: between lines for a line, the empty slot grown to
            // the block's size for a value or condition (play feedback: round blocks showed no snap preview). The dragged blocks
            // stay under the hand.
            var at = target.OpenGap(Dragged, e, LandingHeight(), out bool opened);
            if (gapZone && gapZone != target) moved |= gapZone.CloseGap();
            gapZone = target;
            landingAnchor = target.FreePlacement ? target.GapAfter : null;
            ShowLanding(target, landingAnchor ? at - landingAnchor.Rect.anchoredPosition : at);
            return moved | opened;
        }
        float LandingHeight()
        {
            float height = 0;
            // The landing copies, placed blocks: a palette C block is one line, its copy an open C.
            for (int i = 0; i < landing.Count; i++)
            {
                height += landing[i].preferredHeight;
                if (i > 0 && PythonTreeCompiler.IsBranch(landing[i].Kind)) height -= landing[i - 1].FooterOverlap;
            }
            return height;
        }
        // Shows the landing copies for zone-local top-left at (from landingAnchor's when set; none when zone is null); they are
        // placed once the layout pass has opened the room.
        void ShowLanding(CommandDropZone zone, Vector2 at)
        {
            landingZone = zone; landingAt = at;
            for (int i = 0; i < landing.Count; i++)
            {
                if (!landing[i]) continue;
                landing[i].gameObject.SetActive(zone);
                if (zone) landing[i].Rect.SetAsFirstSibling(); // under the hand's copies
            }
        }
        // Canvas.willRenderCanvases while dragging: after the layout pass, before the canvases are drawn.
        void PlaceLanding()
        {
            var zone = landingZone;
            if (!zone) return;
            var at = landingAnchor ? landingAt + landingAnchor.Rect.anchoredPosition : landingAt;
            Vector2 top = dragLayer.InverseTransformPoint(zone.Rect.TransformPoint(new Vector3(zone.Rect.rect.xMin + at.x, zone.Rect.rect.yMax + at.y, 0)));
            float scale = zone.Rect.lossyScale.x / dragLayer.lossyScale.x;
            for (int i = 0; i < landing.Count; i++)
            {
                if (!landing[i]) continue;
                landing[i].Rect.localScale = Vector3.one * scale;
                landing[i].Rect.localPosition = top + ghostOffsets[i];
            }
        }
        Rect DraggedBounds(RectTransform target)
        {
            ghosts[0].Rect.GetWorldCorners(dragCorners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var corner in dragCorners)
            {
                Vector2 point = target.InverseTransformPoint(corner);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        internal Vector2 DropPosition(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(program.Rect, e.position, e.pressEventCamera, out var point);
            return point - new Vector2(program.Rect.rect.xMin, program.Rect.rect.yMax) - programGrabOffset;
        }
        internal bool DraggedBlockCenter(Camera camera, out Vector2 center)
        {
            if (ghosts.Count == 0) { center = default; return false; }
            var rect = ghosts[0].Rect;
            center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            return true;
        }
        internal void CommitDrop(CommandBlockView block, RectTransform source, RectTransform destination)
        {
            dropAccepted = true;
            BlockDropped?.Invoke(block.Kind, source, destination);
        }

        public void FinishDrag(PointerEventData e)
        {
            var source = Dragged;
            if (!source) return;
            MoveDrag(e);
            bool inside = RectTransformUtility.RectangleContainsScreenPoint(definitionPanel, e.position, e.pressEventCamera);
            // The drop reads the lines where the preview showed them (the room closes at the next layout pass): a room this
            // last pass moved is laid out first.
            if (previewStale) LayoutRebuilder.ForceRebuildLayoutImmediate(program.Rect);
            if (gapZone) { gapZone.CloseGap(); gapZone = null; }
            if (!dropAccepted && snapTarget) snapTarget.TryDrop(e);
            if (!dropAccepted && inside && program.FreePlacement) program.TryDrop(e);
            bool discard = !source.IsPalette && !dropAccepted && !inside;
            EndDrag();
            if (discard) Delete(source);
        }

        public void EndDrag()
        {
            if(openingBody)openingBody.PreviewBody(false);
            openingBody=null;dragEvent=null;
            foreach (var block in dragging) if (block) block.SetDragAppearance(false);
            dragging.Clear();
            Dragged = null;
            foreach (var ghost in ghosts) if (ghost) { ghost.gameObject.SetActive(false); Destroy(ghost.gameObject); }
            foreach (var mark in landing) if (mark) { mark.gameObject.SetActive(false); Destroy(mark.gameObject); }
            if (gapZone) { gapZone.CloseGap(); gapZone = null; }
            ghosts.Clear(); ghostOffsets.Clear(); landing.Clear();
            snapTarget = null; landingZone = null; landingAnchor = null; previewStale = false;
            Canvas.willRenderCanvases -= PlaceLanding;
        }
        void Delete(CommandBlockView block)
        {
            if (!block || block.IsPalette || block.Owner == null) return;
            EndDrag();
            foreach (var member in block.Owner.Group(block)) RemoveSingle(member);
            Changed(); Feedback?.Invoke("block-delete");
        }
        // The context menu copies blocks with their children and pastes into the clicked body or onto the free canvas.
        public Func<bool> CanCopy { get; set; }
        List<CodeBlock> clipboard;
        public bool MenuOpen => menu && menu.activeSelf;
        internal void RightClick(CommandBlockView block, PointerEventData e, CommandDropZone body = null)
        {
            if (!block || block.IsPalette || block.Owner == null) return;
            EndDrag();
            var items = new List<(string, Action)>();
            if (CanCopy?.Invoke() == true && block.Owner.Slot == BlockSlotKind.Statement)
            {
                items.Add(("복사", () => Copy(block)));
                if (body) items.Add(("붙여넣기", PasteInto(body, body.PasteIndex(e))));
                else if (block.Kind == BlockKind.Def && block.Body) items.Add(("붙여넣기", PasteInto(block.Body, block.Body.Blocks.Count)));
                else if (!block.Owner.FreePlacement || program.StartChain().Contains(block))
                    items.Add(("붙여넣기", PasteInto(block.Owner, block.Owner.PasteIndex(e))));
            }
            items.Add(("삭제", () => DeleteUnit(block)));
            OpenMenu(e.position, e.pressEventCamera, items);
        }
        internal void RightClickEmpty(PointerEventData e)
        {
            if (CanCopy?.Invoke() != true || !program.FreePlacement) return;
            EndDrag();
            if (defBlock && defBlock.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(defBlock.rectTransform, e.position, e.pressEventCamera))
            {
                OpenMenu(e.position, e.pressEventCamera, new List<(string, Action)> { ("붙여넣기", PasteInto(program, program.PasteIndex(e))) });
                return;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(program.Rect, e.position, e.pressEventCamera, out var point);
            var at = point - new Vector2(program.Rect.rect.xMin, program.Rect.rect.yMax);
            OpenMenu(e.position, e.pressEventCamera, new List<(string, Action)> { ("붙여넣기", () => Paste(at)) });
        }
        static List<CommandBlockView> Unit(CommandBlockView block)
        {
            var group = block.Owner.Group(block); // on the free canvas: the block and every line under it
            int count = 1;
            if (block.Kind == BlockKind.If || block.Kind == BlockKind.Elif)
                while (count < group.Count && (group[count].Kind == BlockKind.Elif || group[count].Kind == BlockKind.Else))
                    if (group[count++].Kind == BlockKind.Else) break;
            return group.GetRange(0, count);
        }
        public void Copy(CommandBlockView block)
        {
            if (!block || block.IsPalette || block.Owner == null) return;
            clipboard = Unit(block).Select(b => b.Read()).ToList();
            ShowMessage(block.Kind == BlockKind.Def ? "함수와 내부 블록을 복사했어요. 코드 칸의 빈 곳을 우클릭해 붙여넣으세요." :
                "복사했어요. 함수 안이나 코드 칸의 빈 곳을 우클릭해 붙여넣으세요.");
            Copied?.Invoke();
        }
        public void DeleteUnit(CommandBlockView block)
        {
            if (!block || block.IsPalette || block.Owner == null) return;
            EndDrag();
            foreach (var member in Unit(block)) RemoveSingle(member, true);
            Changed(); Feedback?.Invoke("block-delete");
        }
        // at: from the code area's top-left, y down negative (as DropPosition).
        public bool Paste(Vector2 at) => Paste(views => program.PlaceNew(views, at));

        Action PasteInto(CommandDropZone body, int index) => () => Paste(views => body && body.InsertNewStatements(views, index), intoBody: true);

        bool Paste(Func<List<CommandBlockView>, bool> place, bool intoBody = false)
        {
            if (clipboard == null) { Warn("복사를 먼저 해주세요."); return false; }
            if (intoBody && clipboard[0].Kind == BlockKind.Def) { Warn("함수 카드는 코드 칸의 빈 곳에 붙여넣으세요."); return false; }
            var views = clipboard.Select(data => CreateBlock(data, dragLayer)).ToList();
            var card = views[0];
            if (card.Kind == BlockKind.Def)
            {
                string previous = card.VariableName;
                string name = NextFunctionName();
                card.SetName(name);
                foreach (var call in card.Descendants().Where(view => view.Kind == BlockKind.Call && view.VariableName == previous))
                    call.SetName(name);
            }
            bool enough = views.SelectMany(v => v.Descendants()).GroupBy(b => b.BaseKind)
                .All(need => (Remaining?.Invoke(need.Key) ?? int.MaxValue) >= need.Count());
            if (!enough || !place(views))
            {
                foreach (var view in views) { view.gameObject.SetActive(false); Destroy(view.gameObject); }
                Warn(enough ? "여기에는 붙여넣을 수 없어요." : "블록이 없어서 배치할 수 없어요.");
                return false;
            }
            Feedback?.Invoke("block-drop");
            return true;
        }
        Vector2 menuScreen; Camera menuCamera;
        int menuShown; bool menuWired;
        void OpenMenu(Vector2 screen, Camera camera, List<(string label, Action act)> items)
        {
            CloseMenu();
            menuScreen = screen; menuCamera = camera;
            var box = MenuBox();
            if (!box || !menuItem) return;
            foreach (var (label, act) in items)
            {
                var button = Instantiate(menuItem, box);
                button.name = label; button.gameObject.SetActive(true);
                if (label == "삭제" && button.targetGraphic) button.targetGraphic.color = menuDanger;
                button.onClick.AddListener(() => { CloseMenu(); act(); });
                if (button.GetComponentInChildren<TMP_Text>(true) is TMP_Text text) text.text = label;
            }
        }
        // A red note where the menu was, for two seconds (the status line under the code is easy to miss).
        void Warn(string text)
        {
            ShowMessage(text); CloseMenu();
            var box = MenuBox(false);
            if (!box || !menuNote) return;
            var note = Instantiate(menuNote, box);
            note.name = menuNote.name; note.gameObject.SetActive(true);
            if (note.GetComponentInChildren<TMP_Text>(true) is TMP_Text label) label.text = text;
            StartCoroutine(CloseLater(menuShown));
        }
        System.Collections.IEnumerator CloseLater(int shown)
        {
            yield return new WaitForSecondsRealtime(2);
            if (shown == menuShown) CloseMenu();
        }
        // The prefab's menu over the editor, its box at the pointer; modal, its clear sheet shuts it on a click anywhere else.
        RectTransform MenuBox(bool modal = true)
        {
            if (!menu || !menuBox) return null;
            if (!menuWired && menu.TryGetComponent<EventTrigger>(out var trigger))
            {
                var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                click.callback.AddListener(_ => CloseMenu()); trigger.triggers.Add(click);
            }
            menuWired = true; menuShown++;
            if (menu.TryGetComponent<Image>(out var sheet)) sheet.enabled = modal;
            if (menu.TryGetComponent<EventTrigger>(out var shut)) shut.enabled = modal;
            menu.SetActive(true);
            var root = (RectTransform)menu.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, menuScreen, menuCamera, out var point);
            menuBox.anchoredPosition = point + new Vector2(4, -4) - root.rect.center;
            return menuBox;
        }
        public void CloseMenu()
        {
            if (!MenuOpen) return;
            foreach (Transform child in menuBox)
                if (!(menuItem && child == menuItem.transform) && child != menuNote) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            menu.SetActive(false);
        }
        public void DeleteOne(CommandBlockView block)
        {
            if (!block || block.IsPalette || block.Owner == null) return;
            EndDrag(); RemoveSingle(block, true); Changed(); Feedback?.Invoke("block-delete");
        }
        void RemoveSingle(CommandBlockView block, bool reconnect = false)
        {
            if (selected && selected.transform.IsChildOf(block.transform)) selected = program;
            block.Owner?.Detach(block, reconnect);
            block.gameObject.SetActive(false);
            Destroy(block.gameObject);
        }
        void OnDisable() { EndDrag(); CloseMenu(); CloseCompletion(); HideTip(); }

        // ---- The three tabs (Docs/코딩_모드_3탭.md) ----
        // The tab last chosen, kept while the editor closes and opens on another robot; a stage starts on 블록 (DefenseBattle.MakeSetup).
        static CodingMode chosenMode = CodingMode.Block;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetMode() => chosenMode = CodingMode.Block;
        public CodingMode Mode { get; private set; } = CodingMode.Block;
        public event Action ModeChanged; // after SetMode or UseMode (the host's hint follows the tab)
        readonly List<(CodeBlock statement, string message, bool error)> problems = new List<(CodeBlock, string, bool)>();
        public IReadOnlyList<(CodeBlock statement, string message, bool error)> Problems => problems;
        int ErrorCount => problems.Count(p => p.error) + (Mode == CodingMode.Python && SyntaxError != null ? 1 : 0);
        int WarningCount => problems.Count(p => !p.error);
        static string Counts(int errors, int warnings) => "오류 " + errors + " · 에러 " + warnings + " · ";
        string LineOf(CodeBlock statement) => Mode == CodingMode.Python && statement != null && pythonLines.TryGetValue(statement, out int line) ? line + "번째 줄: " : "";
        string ProblemText(FormatException error)
        {
            var first = problems.FirstOrDefault(p => p.error);
            return first.statement != null ? LineOf(first.statement) + first.message : error.Message;
        }

        // Every edit in a block tab commits the start chain and the function cards (errors in meaning included); an edit that
        // leaves them as they were (a loose block moved) does not.
        void UpdateCommit()
        {
            var tree = program.Read();
            if (SameBlocks(tree, History.commit)) return;
            History.commit = tree;
            if (!loading) History.CommitNumber++;
        }
        // 오류 (the first compile error, on its line) or 에러 (CodeLint) for the commit, shown on the blocks and the Python lines.
        void Diagnose()
        {
            problems.Clear();
            // With the library's names, as the code is applied: jobs in a robot's code was marked as never declared.
            try { if (BoardMode) PythonTreeCompiler.CompileBoard(History.commit, out _, Shared?.Invoke()); else PythonTreeCompiler.Compile(functionName.text, History.commit, Shared?.Invoke()); }
            catch (CodeError error) { problems.Add((error.Statement, error.Message, true)); }
            catch (FormatException) { } // neither a line's nor the name's: the status line says it
            if (!BoardMode) foreach (var (statement, message) in CodeLint.Actions(History.commit, ActionError)) problems.Add((statement, message, true));
            // 에러 shows beside an 오류 on another line (it reads the lines, not the compiled code); on the same line red wins.
            foreach (var (statement, message) in CodeLint.Check(History.commit, BoardMode ? null : ActionWarning)) problems.Add((statement, message, false));
            foreach (var block in program.AllBlocks()) block.SetProblem(null, false);
            MarkBlocks(History.commit, program.ProgramViews());
            MarkName(BoardMode ? null : problems.FirstOrDefault(p => p.statement == null && p.error).message);
            ShowSquiggles();
            PopNewProblem();
        }
        void MarkBlocks(IReadOnlyList<CodeBlock> data, IReadOnlyList<CommandBlockView> views)
        {
            for (int i = 0; i < Math.Min(data.Count, views.Count); i++)
            {
                if (data[i] == null) continue;
                var found = problems.Where(p => p.statement == data[i]).OrderByDescending(p => p.error).ToList();
                if (found.Count > 0) views[i].SetProblem(found[0].message, found[0].error); // red wins
                if (views[i].Body) MarkBlocks(data[i].Body, views[i].Body.Blocks);
            }
        }

        RectTransform workspace;
        float? codeLeft, listLeft; // as the prefab has them
        bool tabsOn;
        Color[] tabIdle, tabIdleText;
        // The tabs at the right end of the 코딩 작업 공간 header (the prefab's Editor/ModeTabs, in the order of CodingMode) start
        // working: the host's editor has the three tabs (without this call the panel stays on blocks).
        public void UseModeTabs()
        {
            Initialize();
            if (tabsOn || modeTabs.Length == 0) return;
            tabsOn = true;
            workspace = (RectTransform)program.GetComponentInParent<ScrollRect>(true).transform;
            // A tab not chosen looks as the prefab has it.
            tabIdle = modeTabs.Select(tab => tab.targetGraphic ? tab.targetGraphic.color : Color.white).ToArray();
            tabIdleText = modeTabs.Select(tab => tab.GetComponentInChildren<TMP_Text>(true) is TMP_Text label ? label.color : Color.white).ToArray();
            for (int i = 0; i < modeTabs.Length; i++)
            {
                var mode = (CodingMode)i;
                modeTabs[i].onClick.AddListener(() => SetMode(mode));
            }
            if (pythonInput)
            {
                pythonInput.onValueChanged.AddListener(_ => PythonEdited());
                pythonInput.onValidateInput = ValidatePython;
            }
            Mode = chosenMode;
            ShowTabs();
            Enter(false);
        }
        public void SetMode(CodingMode mode)
        {
            if (mode == Mode) return;
            Initialize();
            EndDrag(); CloseMenu(); CloseCompletion(); HideTip();
            // Leaving: a block tab keeps its layout (loose chains too); the Python tab keeps its text as typed (RecordPython).
            if (Mode == CodingMode.Python) { if (pythonDirty) ReadPython(); RecordPython(); }
            else { History.blockRecord = program.CaptureDraft(); History.blockRecordCommit = History.CommitNumber; }
            bool fromPython = Mode == CodingMode.Python;
            Mode = chosenMode = mode;
            ShowTabs();
            Enter(fromPython);
            ModeChanged?.Invoke();
        }
        // The tab the next LoadProgram/LoadHistory opens on, without leaving the current one (the editor is switching robots).
        public void UseMode(CodingMode mode) { CloseCompletion(); Mode = chosenMode = mode; ShowTabs(); ModeChanged?.Invoke(); }
        public void FlushPython() { if (Mode == CodingMode.Python && pythonDirty) ReadPython(); CloseCompletion(); HideTip(); }
        void ShowTabs()
        {
            if (!tabsOn) return;
            for (int i = 0; i < modeTabs.Length; i++)
            {
                bool chosen = (int)Mode == i;
                if (modeTabs[i].targetGraphic) modeTabs[i].targetGraphic.color = chosen ? tabChosen : tabIdle[i];
                var label = modeTabs[i].GetComponentInChildren<TMP_Text>(true);
                if (label) label.color = chosen ? tabChosenText : tabIdleText[i];
            }
        }
        // Entering a tab: its record as left when the commit is still the one it was left at, else rebuilt from the commit
        // (a syntax error or a loose block never travels to another tab).
        void Enter(bool fromPython)
        {
            bool python = Mode == CodingMode.Python;
            if (workspace) workspace.gameObject.SetActive(!python);
            if (pythonInput) pythonInput.gameObject.SetActive(python);
            // No block list in the Python tab: the code area takes its room (both are anchored at the same x). LeftRoom moves both
            // left (the status line stays, clear of the Dev mark in that corner).
            if (library)
            {
                var list = BlockList;
                codeLeft ??= definitionPanel.offsetMin.x; listLeft ??= list.offsetMin.x;
                library.gameObject.SetActive(!python);
                if (list.parent.Find("Subtitle") is Transform heading) heading.gameObject.SetActive(!python && LeftRoom == 0); // its 블록 인벤토리 title
                var shift = new Vector2(listLeft.Value - LeftRoom - list.offsetMin.x, 0); list.offsetMin += shift; list.offsetMax += shift;
                definitionPanel.offsetMin = new Vector2((python ? listLeft.Value : codeLeft.Value) - LeftRoom, definitionPanel.offsetMin.y);
            }
            if (python)
            {
                bool kept = History.pythonRecord != null && History.pythonRecordCommit == History.CommitNumber;
                // The hidden blocks hold the commit, so the robot and the stock follow the code being typed.
                if (program.LooseRoots().Any()) LoadSilently(History.commit);
                // A rename in a block tab leaves the commit as it was: the kept text's def line takes the new name.
                if (kept && BoardMode) ShowPython(History.pythonRecord, History.pythonCaret);
                else if (kept)
                {
                    string record = History.pythonRecord;
                    if (History.pythonRecordName != functionName.text && CodeTyping.Header(record, false, out int start, out int end, out _))
                        record = record.Remove(start, end - start).Insert(start, functionName.text);
                    ShowPython(record, History.pythonCaret);
                }
                else ShowCommitText();
                Changed();
                ReadPython(); // its underline and status line
                return;
            }
            if (fromPython && History.blockRecord != null && History.blockRecordCommit == History.CommitNumber)
            {
                updating = true;
                try { program.RestoreDraft(History.blockRecord); }
                finally { updating = false; }
            }
            foreach (var block in program.AllBlocks().Concat(palette.Select(p => p.view)).Append(variablePrefab)) block.ShowNatural(Mode == CodingMode.Natural);
            if (defWord) defWord.text = Mode == CodingMode.Natural ? "함수" : "def"; // the def row's keyword in the tab's words, like the blocks'
            // And in the tab's font, like the blocks' (CommandBlockView.ShowNatural): 자연어 UITheme.Natural, 블록 D2Coding.
            var font = Mode == CodingMode.Natural ? UITheme.Natural : UITheme.Code;
            if (font && titleBar)
            {
                foreach (var text in titleBar.GetComponentsInChildren<TMP_Text>(true)) if (text.font == UITheme.Code || text.font == UITheme.Natural) text.font = font;
                RefreshFunctionNameSize();
            }
            LayoutRebuilder.MarkLayoutForRebuild(program.Rect);
            Changed();
            if (fromPython && SyntaxError != null)
                ShowMessage("파이썬 탭에 문법 오류가 있어 마지막 정상 코드로 열었어요 (" + SyntaxError.Text + ")");
        }
        void LoadSilently(IReadOnlyList<CodeBlock> blocks)
        {
            updating = true;
            try { selected = program; program.Load(blocks); }
            finally { updating = false; }
        }
    }

    public enum CodingMode { Natural, Block, Python }
}
