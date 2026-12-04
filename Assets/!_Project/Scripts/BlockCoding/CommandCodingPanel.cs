using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    public sealed class CommandCodingPanel : MonoBehaviour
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
        // Another robot's function has the name (every function name is one robot's only).
        bool Taken(string name) => !BoardMode && Shared?.Invoke()?.Taken(name) == true;
        string savedName; // the robot's function name as loaded or last applied: only a new name is checked against the others'
        // The team board's own lines are edited here too: then the code compiles as the board (`name = value` only).
        public bool BoardMode { get; set; }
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
        // The def block's top-left in the program's units: its side margin and header round the start anchor.
        public static Vector2 DefOrigin => CommandDropZone.FirstPosition + new Vector2(-DefInset, DefHeader + DefGap);
        public CommandWorkspace Workspace { get; private set; }
        public RectTransform DefBlock => defBlock ? defBlock.rectTransform : null;
        internal sealed class Draft
        {
            public string name;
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
            internal string pythonRecord; internal int pythonCaret, pythonRecordCommit = -1;
            public IReadOnlyList<CodeBlock> Commit => commit;
        }
        public EditHistory History { get; private set; } = new EditHistory();
        public bool CanUndo => History.index > 0;
        public bool CanRedo => History.index + 1 < History.states.Count;
        // Any field taking typed text, the Python tab's among them: its keys (Ctrl+Z) are the field's, not the block editor's.
        public bool TextInputFocused => functionName.isFocused || PythonFocused || program.AllBlocks().Any(b => b.TextInputFocused);
        public Func<string, IReadOnlyList<CodeBlock>, string> ApplyToTarget { get; set; }
        public Func<BlockKind, bool> IsAvailable { get; set; }
        public Func<BlockKind, int> Remaining { get; set; }
        public event Action<BlockKind, RectTransform, RectTransform> BlockDropped;
        // A palette block clicked, before it is added: the host may choose where it goes (a tutorial step's demo place).
        public Action<CommandBlockView> PaletteClicking { get; set; }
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
            pythonPreview.richText = false;
            // The def name's box follows what is typed, like the blocks' fields.
            functionName.onValueChanged.AddListener(_ => { RenameFunction(null, ownName, functionName.text); RefreshFunctionNameSize(); Changed(); });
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
        void FitPalette()
        {
            if (!paletteList || !paletteList.content || !paletteList.gameObject.activeInHierarchy) return;
            var content = paletteList.content;
            var group = content.GetComponent<LayoutGroup>();
            float room = content.rect.width - (group ? group.padding.horizontal : 0) - 4;
            if (room <= 0) return;
            foreach (var view in content.GetComponentsInChildren<CommandBlockView>())
            {
                if (view.transform.parent.GetComponentInParent<CommandBlockView>()) continue; // a block inside a palette block
                float scale = Mathf.Min(1, room / Mathf.Max(1, view.preferredWidth));
                if (!Mathf.Approximately(view.Rect.localScale.x, scale)) { view.Rect.localScale = new Vector3(scale, scale, 1); LayoutRebuilder.MarkLayoutForRebuild(content); }
            }
        }
        public void ShowCategory(int category)
        {
            currentCategory = category;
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
            float width = Mathf.Max(LayoutUtility.GetPreferredWidth(titleBar) + 28, 2 * DefInset + Mathf.Max(160, chain.x));
            var size = new Vector2(width, DefHeader + DefGap + defMouth + CommandBlockShape.ControlFooterHeight);
            if (defBlock.rectTransform.sizeDelta == size) return;
            CommandBlockView.Place(defBlock.rectTransform, DefOrigin.x, -DefOrigin.y, size.x, size.y);
            defBlock.SetVerticesDirty();
        }
        // Pans the code so the def block sits at the code area's top-left; zoom and blocks stay as they are. Done when the editor
        // shows another robot's code (the editor has no block/text modes: its Python view and preview toggles are switched off).
        public void ShowDefAtTopLeft() { if (Workspace) Workspace.ShowAtTopLeft(DefOrigin); }
        // What the off-screen note looks for: the def block (with the program in it), each function card and each loose chain.
        internal IEnumerable<IReadOnlyList<RectTransform>> Chains()
        {
            if (defBlock) yield return new[] { defBlock.rectTransform };
            foreach (var card in program.Functions()) yield return new[] { card.Rect };
            foreach (var root in program.LooseRoots()) yield return program.Group(root).Select(b => b.Rect).ToList();
        }
        public void ShowMessage(string text) => status.text = text;
        // The team board's def row reads team_board and cannot be renamed.
        public void SetNameEditable(bool editable) { Initialize(); functionName.interactable = editable; if (pythonInput is CodeInputField code) code.NameLocked = !editable; }
        internal void FillNewLoop(CommandBlockView block)
        {
            // A new function card takes the first free name: func_1, func_2 ... (free across every robot's functions too)
            if (block.Kind == BlockKind.Def)
            {
                var taken = program.Functions().Select(card => card.VariableName).Append(functionName.text)
                    .Concat(Shared?.Invoke()?.FunctionNames ?? Enumerable.Empty<string>()).ToList();
                int number = 1; while (taken.Contains("func_" + number)) number++;
                block.SetName("func_" + number);
            }
            // range(10), or a for-each's get_enemies(): the loop comes with the one value it is made for.
            if (block.Kind != BlockKind.For && block.Kind != BlockKind.ForEach || block.Arguments[0].Blocks.Count != 0) return;
            var fill = block.Kind == BlockKind.For ? BlockKind.Number : BlockKind.GetEnemies;
            var value = palette.FirstOrDefault(item => item.view.BaseKind == fill).view;
            if (value && (IsAvailable?.Invoke(fill) ?? true) && CanTake(value))
                block.Arguments[0].Load(new[] { new CodeBlock(fill, fill == BlockKind.Number ? "10" : "0") });
        }
        internal PythonTreeCompiler.Sort SortOf(string name) => sorts.TryGetValue(name ?? "", out var sort) ? sort : PythonTreeCompiler.Sort.None;
        // False when another declaration already has the new name: the uses wait under the old one. Renamed into it they
        // became that variable's too (enemy_distance backspaced past enemy) and no longer followed their own declaration.
        // ponytail: a name finished on another variable's leaves its uses one edit short; they are retyped by hand.
        internal bool RenameVariable(CommandBlockView declaration, string previous, string current)
        {
            var others = program.AllBlocks().Where(b => b.BaseKind == BlockKind.DeclareVariable && b != declaration).Select(b => b.VariableName).ToList();
            if (others.Contains(current)) return false;
            if (string.IsNullOrEmpty(previous) || others.Contains(previous)) return true;
            foreach (var block in program.AllBlocks())
                if (block.BaseKind == BlockKind.Variable && block.VariableName == previous) block.SetVariable(current);
            return true;
        }
        // A function's new name goes to its calls (def: the card renamed, null for the robot's own function). False when
        // another function already has the new name: the calls wait under the old one, as a variable's uses do.
        string ownName;
        internal bool RenameFunction(CommandBlockView def, string previous, string current)
        {
            var others = program.Functions().Where(card => card != def).Select(card => card.VariableName).ToList();
            if (def) others.Add(functionName.text);
            if (others.Contains(current) || Taken(current)) return false;
            if (string.IsNullOrEmpty(previous) || string.IsNullOrEmpty(current) || others.Contains(previous)) return true;
            foreach (var block in program.AllBlocks())
                if (block.BaseKind == BlockKind.Call && block.VariableName == previous) block.SetName(current);
            if (def && previous != current) FunctionRenamed?.Invoke(previous, current);
            return true;
        }
        void SyncVariables()
        {
            // The palette's call block calls the newest function, so a copy of it works as it lands.
            if (functionName.text.Length > 0) ownName = functionName.text;
            var newest = program.Functions().LastOrDefault();
            var call = palette.FirstOrDefault(item => item.view && item.view.BaseKind == BlockKind.Call).view;
            if (call && newest && call.VariableName != newest.VariableName) call.SetName(newest.VariableName);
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
                if (functionName.text != savedName && Taken(functionName.text)) throw new NameTakenError(functionName.text, null);
                var blocks = CompilePreview(out string source);
                if (!loading) Publish(blocks, source);
            }
            catch (NameTakenError error)
            {
                // A name another function has is not saved: the robot keeps its last code, as with a def without a name.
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
            var state = new Draft { name = functionName.text, groups = program.CaptureDraft() };
            if (History.index >= 0 && SameDraft(History.states[History.index], state)) return;
            History.states.RemoveRange(History.index + 1, History.states.Count - History.index - 1);
            History.states.Add(state);
            if (History.states.Count > 100) History.states.RemoveAt(0);
            History.index = History.states.Count - 1;
        }
        static bool SameDraft(Draft left, Draft right) => left.name == right.name && left.groups.Count == right.groups.Count &&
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
            Initialize(); History = history; quietProblems = true; HideTip(); savedName = history.states[history.index].name;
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
                functionName.SetTextWithoutNotify(draft.name); RefreshFunctionNameSize();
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
            source = BoardMode ? PythonTreeCompiler.CompileBoard(blocks, out _) : PythonTreeCompiler.Compile(functionName.text, blocks, Shared?.Invoke());
            pythonPreview.text = source;
            return blocks;
        }
        void Publish(IReadOnlyList<CodeBlock> blocks, string source)
        {
            string appliedMessage = ApplyToTarget?.Invoke(functionName.text, blocks);
            AppliedSource = source; IsApplied = true; savedName = functionName.text;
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
                functionName.SetTextWithoutNotify(name); RefreshFunctionNameSize(); selected = program; program.Load(blocks); savedName = name;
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
            bool member = data.Kind is BlockKind.IsDead or BlockKind.EnemyTypeOf or BlockKind.Shield or BlockKind.Front or BlockKind.Top or BlockKind.Size or BlockKind.Reflecting or BlockKind.Left or BlockKind.Right or
                BlockKind.WeakPoint or BlockKind.Role or BlockKind.Pop;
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
            CommandDropZone target = null;
            bool targetIsSocket = false;
            float targetOverlap = -1;
            float targetDistance = float.MaxValue;
            foreach (var zone in zones)
            {
                if (!zone.gameObject.activeInHierarchy || (zone.ParentBlock && zone.ParentBlock.IsPalette) || Lifted(zone.Rect)) continue;
                if(zone.ParentBlock && zone.ParentBlock.Body==zone && !zone.ParentBlock.BodyExpanded)continue;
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
        // Right-click menu (play feedback 2026-11-12): on a placed block 복사 (Stage 2 on, CanCopy) and 삭제, each for the block
        // with what is inside it (an if with its elif/else); on the empty code area 붙여넣기, which sets the copied lines down where
        // it was clicked if the inventory still holds every block in them, and warns when it does not.
        public Func<bool> CanCopy { get; set; }
        List<CodeBlock> clipboard;
        public bool MenuOpen => menu && menu.activeSelf;
        internal void RightClick(CommandBlockView block, PointerEventData e)
        {
            if (!block || block.IsPalette || block.Owner == null) return;
            EndDrag();
            var items = new List<(string, Action)>();
            if (CanCopy?.Invoke() == true && block.Owner.Slot == BlockSlotKind.Statement) items.Add(("복사", () => Copy(block)));
            items.Add(("삭제", () => DeleteUnit(block)));
            OpenMenu(e.position, e.pressEventCamera, items);
        }
        internal void RightClickEmpty(PointerEventData e)
        {
            if (CanCopy?.Invoke() != true || !program.FreePlacement) return;
            EndDrag();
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
            ShowMessage("복사했어요. 코드 칸의 빈 곳을 우클릭해 붙여넣으세요.");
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
        public bool Paste(Vector2 at)
        {
            if (clipboard == null) { Warn("먼저 블록을 우클릭해 복사하세요."); return false; }
            var views = clipboard.Select(data => CreateBlock(data, dragLayer)).ToList();
            bool enough = views.SelectMany(v => v.Descendants()).GroupBy(b => b.BaseKind)
                .All(need => (Remaining?.Invoke(need.Key) ?? int.MaxValue) >= need.Count());
            if (!enough || !program.PlaceNew(views, at))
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
        // The tab last chosen, kept while the editor closes and opens on another robot.
        static CodingMode chosenMode = CodingMode.Block;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMode() => chosenMode = CodingMode.Block;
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
            // With the team board's names, as the code is applied: jobs in a robot's code was marked as never declared.
            try { PythonTreeCompiler.Compile(functionName.text, History.commit, BoardMode ? null : Shared?.Invoke()); }
            catch (CodeError error) { problems.Add((error.Statement, error.Message, true)); }
            catch (FormatException) { } // the function name: the status line says it
            // 에러 shows beside an 오류 on another line (it reads the lines, not the compiled code); on the same line red wins.
            foreach (var (statement, message) in CodeLint.Check(History.commit)) problems.Add((statement, message, false));
            foreach (var block in program.AllBlocks()) block.SetProblem(null, false);
            MarkBlocks(History.commit, program.ProgramViews());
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
        float? codeLeft;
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
            // No block list in the Python tab: the code area takes its room (both are anchored at the same x).
            if (library)
            {
                codeLeft ??= definitionPanel.offsetMin.x;
                library.gameObject.SetActive(!python);
                if (library.transform.parent.Find("Subtitle") is Transform heading) heading.gameObject.SetActive(!python); // its 블록 인벤토리 title
                definitionPanel.offsetMin = new Vector2(python ? ((RectTransform)library.transform).offsetMin.x : codeLeft.Value, definitionPanel.offsetMin.y);
            }
            if (python)
            {
                bool kept = History.pythonRecord != null && History.pythonRecordCommit == History.CommitNumber;
                // The hidden blocks hold the commit, so the robot and the stock follow the code being typed.
                if (program.LooseRoots().Any()) LoadSilently(History.commit);
                // A rename in a block tab leaves the commit as it was: the kept text's def line takes the new name.
                if (kept) ShowPython(System.Text.RegularExpressions.Regex.Replace(History.pythonRecord, @"^def\s+\w+", _ => "def " + functionName.text), History.pythonCaret);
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

        // ---- The Python tab ----
        Dictionary<CodeBlock, int> pythonLines = new Dictionary<CodeBlock, int>();
        public PythonSyntaxError SyntaxError { get; private set; }
        public string PythonText => pythonInput ? pythonInput.text : null;
        public bool PythonFocused => pythonInput && pythonInput.isFocused;
        bool pythonDirty; float pythonEdited;
        const float ReadDelay = .5f;
        readonly List<Button> gutterMarks = new List<Button>();
        // The coloured copy, line numbers, current line band and gutter ! marks for the text as it is now.
        void PaintPython()
        {
            if (!pythonInput) return;
            string text = pythonInput.text;
            // The IME's syllable being put together (한글 조합 중) is outside text, drawn only on the field's own clear letters: the
            // copy shows it where the field does, or it stayed unseen until committed.
            paintedComposition = pythonInput is CodeInputField code ? code.Composition : "";
            coloured.text = PythonTreeParser.Colorize(paintedComposition.Length > 0 ? text.Insert(Mathf.Clamp(((CodeInputField)pythonInput).CompositionStart, 0, text.Length), paintedComposition) : text);
            int count = text.Count(c => c == '\n') + 1;
            lineNumbers.text = string.Join("\n", Enumerable.Range(1, count));
            PlaceCurrentLine();
            PlaceGutterMarks();
        }
        int paintedCaret = -1; string paintedComposition = "";
        void PlaceCurrentLine()
        {
            var field = pythonInput.textComponent;
            field.ForceMeshUpdate();
            var info = field.textInfo;
            int line = pythonInput.text.Substring(0, Mathf.Clamp(pythonInput.caretPosition, 0, pythonInput.text.Length)).Count(c => c == '\n');
            paintedCaret = pythonInput.caretPosition;
            currentLine.enabled = pythonInput.isFocused && line < info.lineCount;
            if (!currentLine.enabled) return;
            var row = info.lineInfo[line]; var r = field.rectTransform.rect;
            var band = currentLine.rectTransform; band.anchorMin = new Vector2(0, 1); band.anchorMax = Vector2.one;
            band.offsetMin = new Vector2(0, row.descender - r.yMax); band.offsetMax = new Vector2(0, row.ascender - r.yMax);
        }
        // A ! in the gutter on each line with a problem (a copy of the template, at its x, on the line's middle); clicked, it
        // shows the message again. An 오류's looks like the template, an 에러's takes the warning colours.
        void PlaceGutterMarks()
        {
            if (!gutterMark) return;
            var lines = Squiggles.Select(s => s.line).Distinct().ToList();
            var field = pythonInput.textComponent; var info = field.textInfo; var r = field.rectTransform.rect;
            var mark = (RectTransform)gutterMark.transform;
            for (int i = 0; i < Math.Max(lines.Count, gutterMarks.Count); i++)
            {
                if (i >= gutterMarks.Count) { var copy = Instantiate(gutterMark, mark.parent); copy.name = gutterMark.name; gutterMarks.Add(copy); }
                var button = gutterMarks[i];
                bool shown = i < lines.Count && lines[i] - 1 < info.lineCount;
                button.gameObject.SetActive(shown);
                if (!shown) continue;
                int line = lines[i];
                var row = info.lineInfo[line - 1];
                bool error = Squiggles.Any(s => s.line == line && s.color == CommandBlockView.ErrorColor);
                if (button.targetGraphic) button.targetGraphic.color = error ? gutterMark.targetGraphic.color : warningFill;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                if (label) label.color = error ? gutterMark.GetComponentInChildren<TMP_Text>(true).color : warningText;
                ((RectTransform)button.transform).anchoredPosition = new Vector2(mark.anchoredPosition.x, (row.ascender + row.descender) * .5f - r.yMax);
                button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => ReshowLine(line));
            }
        }
        public IReadOnlyList<Button> GutterMarks => gutterMarks.Where(b => b.gameObject.activeSelf).ToList();
        // The gutter's ! on a line (they go in the order of the lines with a problem, as PlaceGutterMarks lays them).
        Graphic GutterMark(int line)
        {
            int i = Squiggles.Select(s => s.line).Distinct().ToList().IndexOf(line);
            return i >= 0 && i < gutterMarks.Count && gutterMarks[i].gameObject.activeSelf ? gutterMarks[i].targetGraphic : null;
        }
        // The commit under the def block's header line, one indent in (ReadPython takes the name back from it).
        void ShowCommitText()
        {
            var lines = new Dictionary<CodeBlock, int>();
            string text = PythonTreeCompiler.PrintProgram(functionName.text, History.commit, lines);
            pythonLines = lines;
            ShowPython(text, 0);
            SyntaxError = null;
        }
        void ShowPython(string text, int caret)
        {
            pythonInput.SetTextWithoutNotify(text);
            pythonInput.caretPosition = pythonInput.selectionAnchorPosition = Mathf.Clamp(caret, 0, text.Length);
            pythonDirty = false; PaintPython();
            RecordPython();
            // ponytail: the text's undo steps live for one stay in the tab (a text shown from the blocks starts them again); keep them in EditHistory if they should outlive a tab or robot switch.
            pythonUndo.Clear(); pythonUndo.Add((text, pythonInput.caretPosition)); pythonUndoIndex = 0; autoClosed.Clear();
        }
        void RecordPython()
        {
            if (!pythonInput) return;
            History.pythonRecord = pythonInput.text; History.pythonCaret = pythonInput.caretPosition; History.pythonRecordCommit = History.CommitNumber;
        }
        void PythonEdited()
        {
            TrackClosers(History.pythonRecord ?? "", pythonInput.text); RecordUndo();
            pythonDirty = true; pythonEdited = Time.unscaledTime;
            RecordPython();
            RefreshCompletion(false); PaintPython();
        }
        // ---- The Python page's own undo: its text after each run of typing ----
        readonly List<(string text, int caret)> pythonUndo = new List<(string text, int caret)>();
        int pythonUndoIndex;
        // One step per run of typing: keys less than UndoPause apart, on one line.
        public const float UndoPause = .5f;
        float undoTyped = float.NegativeInfinity;
        void RecordUndo()
        {
            string text = pythonInput.text;
            if (pythonUndo.Count > 0 && pythonUndo[pythonUndoIndex].text == text) return;
            bool run = pythonUndoIndex > 0 && pythonUndoIndex == pythonUndo.Count - 1 && Time.unscaledTime - undoTyped < UndoPause &&
                text.Count(c => c == '\n') == pythonUndo[pythonUndoIndex].text.Count(c => c == '\n');
            undoTyped = Time.unscaledTime;
            if (pythonUndo.Count > 0) pythonUndo.RemoveRange(pythonUndoIndex + 1, pythonUndo.Count - pythonUndoIndex - 1);
            if (run) { pythonUndo[pythonUndoIndex] = (text, pythonInput.caretPosition); return; }
            pythonUndo.Add((text, pythonInput.caretPosition));
            if (pythonUndo.Count > 100) pythonUndo.RemoveAt(0);
            pythonUndoIndex = pythonUndo.Count - 1;
        }
        void StepPython(int step)
        {
            int to = pythonUndoIndex + step;
            if (to < 0 || to >= pythonUndo.Count) return;
            pythonUndoIndex = to; undoTyped = float.NegativeInfinity; // the next key starts a step of its own
            var (text, caret) = pythonUndo[to];
            pythonInput.SetTextWithoutNotify(text);
            pythonInput.caretPosition = pythonInput.selectionAnchorPosition = savedCaret = Mathf.Clamp(caret, 0, text.Length);
            autoClosed.Clear(); pending = null; CloseCompletion();
            pythonDirty = true; pythonEdited = Time.unscaledTime;
            RecordPython(); PaintPython();
        }
        // ---- Closers the editor typed (CodeTyping: only those are stepped over, or go with their opener on Backspace) ----
        readonly List<int> autoClosed = new List<int>();
        void TrackClosers(string before, string now)
        {
            int caret = pythonInput.caretPosition, at = 0, grown = now.Length - before.Length;
            // Backspace in an empty pair the editor closed: the closer goes too.
            if (grown == -1 && caret == savedCaret - 1 && autoClosed.Contains(savedCaret) && CodeTyping.InEmptyPair(before, savedCaret) && before.Remove(caret, 1) == now)
                pending = (1, "", 0);
            while (at < before.Length && at < now.Length && before[at] == now[at]) at++;
            for (int i = 0; i < autoClosed.Count; i++) if (autoClosed[i] >= at) autoClosed[i] += grown;
            autoClosed.RemoveAll(i => i < 0 || i >= now.Length || !CodeTyping.IsCloser(now[i]));
        }
        // Reads the text into blocks: committed when it parses (and differs), else the red underline on the bad line.
        // Function names in the text: one function per name across every robot (a taken one is not saved, as a def without a
        // name); a def renamed here (the same card, by order) takes its calls along, in this text and in the other robots' code.
        void FollowNames(List<CodeBlock> parsed, string function, Dictionary<CodeBlock, int> lines)
        {
            var defs = parsed.Where(b => b.Kind == BlockKind.Def).ToList();
            if (function != null && function != functionName.text && Taken(function)) throw new PythonSyntaxError(1, PythonTreeCompiler.TakenName(function));
            var seen = new HashSet<string> { function ?? functionName.text };
            foreach (var def in defs)
                if (!seen.Add(def.Value) || Taken(def.Value)) throw new PythonSyntaxError(lines.TryGetValue(def, out int line) ? line : 1, PythonTreeCompiler.TakenName(def.Value));
            var before = History.commit.Where(b => b.Kind == BlockKind.Def).ToList();
            var renames = new List<(string previous, string current, bool def)>();
            if (function != null && function != functionName.text && functionName.text.Length > 0) renames.Add((functionName.text, function, false));
            if (before.Count == defs.Count)
                for (int i = 0; i < defs.Count; i++)
                    if (before[i].Value != defs[i].Value && !seen.Contains(before[i].Value) && !before.Any(b => b.Value == defs[i].Value))
                    {
                        renames.Add((before[i].Value, defs[i].Value, true));
                        if (defs[i].Arguments.Count == 0) defs[i].Arguments.AddRange(before[i].Arguments.Select(a => new CodeBlock(a.Kind, a.Value)));
                    }
            if (renames.Count == 0) return;
            void Follow(IEnumerable<CodeBlock> blocks, string previous, string current)
            {
                foreach (var b in blocks.Where(b => b != null))
                { if (b.Kind == BlockKind.Call && b.Value == previous) b.Value = current; Follow(b.Arguments, previous, current); Follow(b.Body, previous, current); }
            }
            string text = pythonInput.text; int caret = pythonInput.caretPosition;
            foreach (var (previous, current, def) in renames)
            {
                Follow(parsed, previous, current);
                text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<![\w.])" + System.Text.RegularExpressions.Regex.Escape(previous) + @"(?=\(\))",
                    m => { if (m.Index < caret) caret += current.Length - previous.Length; return current; });
                if (def) FunctionRenamed?.Invoke(previous, current);
            }
            if (text == pythonInput.text) return;
            pythonInput.SetTextWithoutNotify(text);
            pythonInput.caretPosition = pythonInput.selectionAnchorPosition = savedCaret = Mathf.Clamp(caret, 0, text.Length);
            PaintPython();
        }
        public void ReadPython()
        {
            if (!pythonInput) return;
            pythonDirty = false;
            var lines = new Dictionary<CodeBlock, int>();
            try
            {
                var parsed = PythonTreeParser.Parse(pythonInput.text, out string function, kind => IsAvailable?.Invoke(kind) ?? true, lines);
                if (!BoardMode) FollowNames(parsed, function, lines);
                SyntaxError = null; pythonLines = lines;
                // The def line renames the def block (not the team board's fixed team_board); a text without it keeps the name.
                if (function != null && function != functionName.text && functionName.interactable) { functionName.SetTextWithoutNotify(function); RefreshFunctionNameSize(); }
                // A function typed here has no card place of its own: it keeps the one its card had in the block tabs.
                foreach (var def in parsed.Where(b => b.Kind == BlockKind.Def))
                    if (History.commit.FirstOrDefault(b => b.Kind == BlockKind.Def && b.Value == def.Value) is CodeBlock card) def.Arguments.AddRange(card.Arguments.Select(a => new CodeBlock(a.Kind, a.Value)));
                if (SameBlocks(parsed, History.commit)) { History.commit = parsed; Changed(); }
                else
                {
                    try { LoadSilently(parsed); }
                    catch (FormatException error) { throw new PythonSyntaxError(1, error.Message); }
                    // A new function's card was given a free place: the text's blocks take it, so they stay the commit.
                    var loaded = program.Read();
                    for (int i = 0; i < parsed.Count; i++) if (parsed[i].Kind == BlockKind.Def && parsed[i].Arguments.Count == 0) parsed[i].Arguments.AddRange(loaded[i].Arguments);
                    History.commit = parsed; History.CommitNumber++;
                    Changed();
                }
            }
            catch (PythonSyntaxError error)
            {
                SyntaxError = error;
                ShowSquiggles(); PopNewProblem();
                ShowMessage("코드가 바뀌지 않음 · 로봇은 마지막 정상 코드로 움직여요 · " + Counts(1, 0) + error.Text);
                // A syntax error says nothing of meaning: the other underlines wait for the text to read again.
            }
            RecordPython();
        }
        void ShowSquiggles()
        {
            if (!squiggles) return;
            var marks = new List<(int line, Color color)>();
            if (SyntaxError != null) marks.Add((SyntaxError.Line, CommandBlockView.ErrorColor));
            else foreach (var problem in problems.OrderBy(p => p.error))
                    // 에러 in a bright yellow on the dark page.
                    if (problem.statement != null && pythonLines.TryGetValue(problem.statement, out int line)) marks.Add((line, problem.error ? CommandBlockView.ErrorColor : WarningLine));
            squiggles.Show(pythonInput.textComponent, marks); PlaceGutterMarks();
        }
        public static readonly Color WarningLine = new Color(1f, .8f, .15f);
        public IReadOnlyList<(int line, Color color)> Squiggles => squiggles ? squiggles.Marks : Array.Empty<(int, Color)>();
        // The message for a Python line (for the hover tip); null when the line is fine.
        public string LineProblem(int line)
        {
            if (SyntaxError != null) return SyntaxError.Line == line ? SyntaxError.Text : null;
            var found = problems.Where(p => p.statement != null && pythonLines.TryGetValue(p.statement, out int at) && at == line).OrderByDescending(p => p.error).ToList();
            return found.Count > 0 ? line + "번째 줄: " + found[0].message : null;
        }
        // For the checks: type text as a player would, and read it now instead of after the pause.
        public void TypePython(string text, int caret = -1)
        {
            pythonInput.text = text;
            pythonInput.caretPosition = pythonInput.selectionAnchorPosition = caret < 0 ? text.Length : caret;
            PythonEdited();
        }

        // Enter keeps the line's indent (one more after a colon), Tab puts four spaces (or steps over the closer after the caret),
        // both take the completion when it is up; Ctrl+Space opens it. A typed bracket or quote brings its closer, and typing that
        // closer steps over it (CodeTyping). The field hands every character here, a paste's too (Ctrl+V, one by one with Ctrl
        // still down), so a command is a key being pressed, not a character: pasted spaces, tabs and new lines go in as they are.
        char ValidatePython(string text, int index, char c)
        {
            // The def header's "def" and "():" take no key, its name only a name's letters (CodeInputField keeps the rest).
            var code = pythonInput as CodeInputField;
            // TMP counts a syllable already being put together (the next one, as the IME commits this one) in the index: off it.
            if (code) index = Math.Max(0, index - code.Composition.Length);
            if (code && !CodeTyping.HeaderAccepts(text, code.NameLocked, index, c)) return '\0';
            var keys = UnityEngine.InputSystem.Keyboard.current;
            // A paste goes in as it is, whatever the keyboard says by then (Ctrl let go in the frame of the V, a slow frame:
            // the typing rules took its brackets, and a ) went missing).
            if (keys == null || code && code.Pasting) return c;
            bool tab = c == '\t' && Down(keys.tabKey), enter = c == '\n' && (Down(keys.enterKey) || Down(keys.numpadEnterKey));
            if (c == '\t' && Down(keys.tabKey) && keys.shiftKey.isPressed) { outdentAsked |= Time.frameCount - outdentFrame > 1; return '\0'; } // Shift+Tab (done in Update)
            if (c == ' ' && keys.ctrlKey.isPressed && Down(keys.spaceKey)) { RefreshCompletion(true); return '\0'; }
            if ((enter || tab) && completion.Count > 0) { AcceptCompletion(); return '\0'; }
            if (tab) { pending = CodeTyping.TabsOut(text, index) ? (0, "", 1) : (0, "    ", 4); return '\0'; }
            if (enter)
            {
                int start = text.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
                if (index == 0) start = 0;
                string line = text.Substring(start, Math.Max(0, index - start));
                string indent = new string(' ', line.Length - line.TrimStart(' ').Length);
                if (line.TrimEnd().EndsWith(":")) indent += "    ";
                pending = (0, indent, indent.Length);
                return c;
            }
            if (keys.ctrlKey.isPressed && !keys.altKey.isPressed)
            {
                if (Down(keys.zKey) || Down(keys.yKey)) return '\0'; // undo and redo are the host's keys, never a character
                if (Down(keys.vKey)) return c;
            }
            if (pythonInput.selectionAnchorPosition != pythonInput.selectionFocusPosition) return c;
            // The closer typed in the frame its opener was: it is the one still waiting to go in.
            if (pending is (0, string waiting, 0) && waiting == c.ToString()) { pending = (0, waiting, 1); return '\0'; }
            if (autoClosed.Contains(index) && CodeTyping.TypesOver(text, index, c)) { pending = (0, "", 1); return '\0'; }
            char close = CodeTyping.AutoClose(text, index, c);
            if (close != '\0') pending = (0, close.ToString(), 0);
            return c;
        }
        // What the key just typed still does at the caret, on the panel's next frame (the field puts its own character in first):
        // characters to take out after it, text to put in, and how far the caret goes on.
        (int delete, string insert, int advance)? pending;
        // Shift+Tab takes one indent off the caret's line (every selected line). The field may hand the key over as a '\t' (asked) or
        // not at all (the keyboard says it was pressed); either way once, outdentFrame keeping the second report of one press out.
        bool outdentAsked; int outdentFrame = -10;
        void Outdent()
        {
            int anchor = pythonInput.selectionAnchorPosition, focus = pythonInput.selectionFocusPosition;
            string text = CodeTyping.Outdent(pythonInput.text, ref anchor, ref focus);
            if (text == pythonInput.text) return;
            pythonInput.text = text;
            pythonInput.selectionAnchorPosition = anchor; pythonInput.selectionFocusPosition = focus;
            pythonInput.ForceLabelUpdate();
        }
        // Held, or pressed and let go within this frame.
        static bool Down(UnityEngine.InputSystem.Controls.KeyControl key) => key.isPressed || key.wasPressedThisFrame;

        // ---- Completion list and parameter hint ----
        List<CodeCompletion.Item> completion = new List<CodeCompletion.Item>();
        int completionStart, completionIndex;
        int savedCaret = -1;
        public IReadOnlyList<CodeCompletion.Item> CompletionItems => completion;
        public bool CompletionOpen => completion.Count > 0;
        // True on the frame Esc closed the list (the host's Esc then does not close the editor).
        public bool CompletionWasOpen { get; private set; }
        public string HintText { get; private set; }
        void RefreshCompletion(bool forced)
        {
            if (!pythonInput) return;
            string text = pythonInput.text; int caret = pythonInput.caretPosition;
            var items = CodeCompletion.Candidates(text, caret, IsAvailable, out completionStart);
            bool member = completionStart > 0 && text[completionStart - 1] == '.';
            // From the first letter typed, as VS Code lists them (it was two: "s" alone showed nothing, 2026-12-02).
            // None in the def header: a name taken from the list would bring its brackets into it.
            bool header = pythonInput is CodeInputField code && CodeTyping.Header(text, code.NameLocked, out _, out _, out int body) && caret < body;
            completion = !header && (forced || member || caret > completionStart) ? items.Take(8).ToList() : new List<CodeCompletion.Item>();
            completionIndex = 0;
            HintText = CodeCompletion.Hint(text, caret);
            DrawCompletion();
        }
        public void CloseCompletion() { completion.Clear(); HintText = null; DrawCompletion(); }
        public void AcceptCompletion()
        {
            if (completion.Count == 0) return;
            var item = completion[completionIndex];
            string text = pythonInput.text; int caret = pythonInput.caretPosition;
            string next = text.Substring(0, completionStart) + item.Text + text.Substring(caret);
            completion.Clear();
            pythonInput.text = next;
            pythonInput.caretPosition = pythonInput.selectionAnchorPosition = completionStart + item.Text.Length;
            savedCaret = pythonInput.caretPosition;
            PythonEdited();
            RefreshCompletion(false);
            if (item.Text.EndsWith(".")) RefreshCompletion(true);
        }
        public void MoveCompletion(int step) { if (completion.Count > 0) { completionIndex = (completionIndex + step + completion.Count) % completion.Count; DrawCompletion(); } }
        void DrawCompletion()
        {
            if (!pythonInput || !completionBox || !completionItem || !hintBox || !hintLabel) return;
            foreach (Transform row in completionBox) if (row != completionItem.transform) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
            completionBox.gameObject.SetActive(completion.Count > 0);
            hintBox.gameObject.SetActive(completion.Count == 0 && HintText != null);
            // The list starts under the word being completed; the hint under the caret.
            Vector2 at = CaretPoint(completion.Count > 0 ? completionStart : pythonInput.caretPosition);
            var ink = completionItem.GetComponentInChildren<TMP_Text>(true).color;
            for (int i = 0; i < completion.Count; i++)
            {
                var item = completion[i];
                var row = Instantiate(completionItem, completionBox);
                row.name = completionItem.name; row.gameObject.SetActive(true);
                // The chosen row in the template's colour, the others clear (they still take the click off the page).
                row.color = i == completionIndex ? completionItem.color : Color.clear;
                var label = row.GetComponentInChildren<TMP_Text>(true);
                FitRow(label, item.Text + "   <size=80%><color=#9D9D9D>" + item.Label + "</color></size>");
                label.color = ink;
            }
            completionBox.anchoredPosition = at;
            if (hintBox.gameObject.activeSelf)
            {
                int words = HintText.IndexOf("  ", StringComparison.Ordinal);
                FitRow(hintLabel, words < 0 ? HintText : HintText.Substring(0, words) + "<color=#9D9D9D>" + HintText.Substring(words) + "</color>");
                hintBox.anchoredPosition = at;
            }
        }
        // A popup row's text, the row as wide as it (the box takes its widest row).
        static void FitRow(TMP_Text label, string text)
        {
            label.text = text;
            if (label.transform.parent.TryGetComponent<LayoutElement>(out var row)) row.preferredWidth = Mathf.Ceil(label.GetPreferredValues(text).x + 24);
        }
        // Just under the caret, in the input's top-left space.
        Vector2 CaretPoint(int index)
        {
            var text = pythonInput.textComponent;
            text.ForceMeshUpdate();
            var info = text.textInfo;
            int caret = Mathf.Clamp(index, 0, Math.Max(0, info.characterCount));
            Vector3 local;
            if (info.characterCount == 0) local = new Vector3(text.rectTransform.rect.xMin, text.rectTransform.rect.yMax - text.fontSize * 1.3f);
            else if (caret > 0) { var ch = info.characterInfo[caret - 1]; local = ch.character == '\n' ? new Vector3(text.rectTransform.rect.xMin, ch.descender - info.lineInfo[0].lineHeight) : new Vector3(ch.xAdvance, ch.descender); }
            else { var ch = info.characterInfo[0]; local = new Vector3(ch.origin, ch.descender); }
            var box = (RectTransform)pythonInput.transform;
            Vector2 point = box.InverseTransformPoint(text.rectTransform.TransformPoint(local));
            return point - new Vector2(box.rect.xMin, box.rect.yMax) + new Vector2(-6, -4);
        }

        // ---- Hover messages (blocks and Python lines) ----
        readonly HashSet<CommandBlockView> hovered = new HashSet<CommandBlockView>();
        internal void HoverProblem(CommandBlockView view, bool enter)
        {
            if (enter) hovered.Add(view); else hovered.Remove(view);
            hovered.RemoveWhere(v => !v);
            // The innermost line with a problem under the pointer.
            var line = hovered.Where(v => v.Problem != null).OrderByDescending(v => v.transform.GetComponentsInParent<CommandBlockView>().Length).FirstOrDefault();
            if (line == hoverBlock) return;
            // The message waits till the pointer has rested HoverDelay on the line (play feedback: popping at once got in the
            // way while coding); it goes when the pointer leaves.
            hoverBlock = line; hoverBlockSince = Time.unscaledTime; hoverBlockShown = false;
            HideTip();
        }
        CommandBlockView hoverBlock; float hoverBlockSince; bool hoverBlockShown;
        void HoverBlock()
        {
            if (!hoverBlock || hoverBlockShown || hoverBlock.Problem == null || Time.unscaledTime - hoverBlockSince < HoverDelay) return;
            hoverBlockShown = true;
            if (TipText == null) ShowTip(hoverBlock.Problem, BesideLine(hoverBlock), hoverBlock.ProblemIsError);
        }
        // Right of the line's header, at its middle height, so a taller bubble spreads evenly instead of over the next line.
        static Vector3 BesideLine(CommandBlockView line) => line.Rect.TransformPoint(new Vector3(line.Rect.rect.xMin + LineWidth(line) + 12, line.Rect.rect.yMax - line.HeaderHeight / 2));
        static float LineWidth(CommandBlockView line) => line.Body ? LayoutUtility.GetPreferredWidth((RectTransform)line.Rect.GetChild(0)) + 28 : line.Rect.rect.width;
        // Right of a Python line's last character.
        Vector3 BesideLine(int line)
        {
            var field = pythonInput.textComponent; field.ForceMeshUpdate();
            var info = field.textInfo;
            if (line < 1 || line > info.lineCount) return field.rectTransform.TransformPoint(field.rectTransform.rect.center);
            var row = info.lineInfo[line - 1];
            float x = row.lastVisibleCharacterIndex >= row.firstCharacterIndex && row.lastVisibleCharacterIndex < info.characterCount
                ? info.characterInfo[row.lastVisibleCharacterIndex].xAdvance : field.rectTransform.rect.xMin + field.margin.x;
            return field.rectTransform.TransformPoint(new Vector3(x + 18, (row.ascender + row.descender) / 2));
        }

        // ---- Message bubbles: a click on a ! shows its message for 1.5 s, then it fades; a new 오류 or 에러 blinks its ! (block
        // badge or Python gutter mark) and shows no message (play feedback: the message popping up got in the way) ----
        Coroutine bubble, markBlink;
        public string BubbleText { get; private set; }
        public int BubbleBlinks { get; private set; }
        public Graphic BlinkingMark { get; private set; }
        void BlinkMark(Graphic mark)
        {
            if (markBlink != null) StopCoroutine(markBlink);
            if (BlinkingMark && BlinkingMark.TryGetComponent<CanvasGroup>(out var last)) last.alpha = 1;
            BlinkingMark = mark; BubbleBlinks = 0; markBlink = null;
            if (mark && isActiveAndEnabled) markBlink = StartCoroutine(BlinkMarkRoutine(mark));
        }
        System.Collections.IEnumerator BlinkMarkRoutine(Graphic mark)
        {
            if (!mark.TryGetComponent<CanvasGroup>(out var group)) group = mark.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < 3 && group; i++)
            {
                group.alpha = .1f; yield return new WaitForSecondsRealtime(.15f);
                if (!group) break;
                group.alpha = 1; BubbleBlinks++; yield return new WaitForSecondsRealtime(.2f);
            }
            if (group) group.alpha = 1;
            markBlink = null; BlinkingMark = null;
        }
        HashSet<string> seenProblems = new HashSet<string>();
        bool quietProblems; // a robot's code just opened: its problems are not new
        void StopBubble()
        {
            if (bubble != null) StopCoroutine(bubble);
            bubble = null; BubbleText = null;
            if (tip && tip.TryGetComponent<CanvasGroup>(out var group)) group.alpha = 1;
        }
        void HideTip() { StopBubble(); ShowTip(null, default); }
        void Bubble(string text, Vector3 world, bool error)
        {
            StopBubble();
            ShowTip(text, world, error);
            if (!isActiveAndEnabled) return;
            BubbleText = text;
            bubble = StartCoroutine(Hold());
        }
        public const float BubbleHold = 1.5f, BubbleFade = .4f;
        System.Collections.IEnumerator Hold()
        {
            if (!tip.TryGetComponent<CanvasGroup>(out var group)) group = tip.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            yield return new WaitForSecondsRealtime(BubbleHold);
            for (float start = Time.unscaledTime; Time.unscaledTime - start < BubbleFade;) { group.alpha = 1 - (Time.unscaledTime - start) / BubbleFade; yield return null; }
            group.alpha = 1; bubble = null; BubbleText = null;
            ShowTip(null, default);
        }
        // Lines by their place in the commit ("0", "2/1"): the same in every tab, so a tab switch shows nothing new.
        Dictionary<CodeBlock, string> Places()
        {
            var places = new Dictionary<CodeBlock, string>();
            void Walk(IReadOnlyList<CodeBlock> list, string prefix)
            {
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null) { places[list[i]] = prefix + i; Walk(list[i].Body, prefix + i + "/"); }
            }
            Walk(History.commit, "");
            return places;
        }
        CommandBlockView ViewAt(string place)
        {
            IReadOnlyList<CommandBlockView> list = program.ProgramViews();
            CommandBlockView view = null;
            foreach (var step in place.Split('/'))
            {
                int i = int.Parse(step);
                if (list == null || i >= list.Count) return null;
                view = list[i]; list = view.Body ? view.Body.Blocks : null;
            }
            return view;
        }
        // After each read of the code: the first problem not on screen before blinks its ! (오류 first).
        void PopNewProblem()
        {
            var places = Places();
            var current = new List<(string key, bool error, Func<Graphic> mark)>();
            bool python = Mode == CodingMode.Python && pythonInput;
            if (python && SyntaxError != null)
            {
                var syntax = SyntaxError;
                current.Add(("syntax " + syntax.Line + " " + syntax.Message, true, () => GutterMark(syntax.Line)));
            }
            else foreach (var problem in problems.OrderByDescending(p => p.error))
                {
                    if (problem.statement == null || !places.TryGetValue(problem.statement, out var place)) continue;
                    var statement = problem.statement;
                    current.Add((place + " " + problem.message, problem.error,
                        () => python ? (pythonLines.TryGetValue(statement, out int line) ? GutterMark(line) : null) : ViewAt(place)?.ProblemBadge));
                }
            var fresh = current.FirstOrDefault(c => !seenProblems.Contains(c.key));
            seenProblems = new HashSet<string>(current.Select(c => c.key));
            if (fresh.key == null || quietProblems || loading || restoringHistory) return;
            Canvas.ForceUpdateCanvases();
            BlinkMark(fresh.mark());
            if (fresh.error) Feedback?.Invoke("code-error"); // a new 오류 (not a warning) is heard too
        }
        // The line block's ! clicked.
        public void ReshowProblem(CommandBlockView view) { if (view && view.Problem != null) Bubble(view.Problem, BesideLine(view), view.ProblemIsError); }
        // The Python gutter's ! clicked.
        public void ReshowLine(int line)
        {
            string message = LineProblem(line);
            if (message != null) Bubble(message, BesideLine(line), SyntaxError != null || problems.Any(p => p.error && message.EndsWith(p.message)));
        }
        string tipText;
        Color tipFill, tipInk; bool tipLook;
        void ShowTip(string text, Vector3 world, bool error = true)
        {
            tipText = text;
            if (text == null) { if (tip) tip.gameObject.SetActive(false); return; }
            if (!tip || !tipLabel) return;
            var image = tip.GetComponent<Image>();
            // An 오류 in the tip's own colours, an 에러 in the warning ones.
            if (!tipLook) { tipLook = true; tipFill = image ? image.color : Color.white; tipInk = tipLabel.color; }
            if (image) image.color = error ? tipFill : warningFill;
            tipLabel.text = text; tipLabel.color = error ? tipInk : warningText;
            // As wide as its text up to the room left in the workspace (560 at most, 260 at least), then it wraps and grows taller.
            var canvasRect = (RectTransform)tip.parent;
            var corners = new Vector3[4]; (workspace ? workspace : definitionPanel).GetWorldCorners(corners);
            float right = canvasRect.InverseTransformPoint(corners[2]).x - 8;
            var at = canvasRect.InverseTransformPoint(world);
            var element = tipLabel.GetComponent<LayoutElement>();
            element.preferredWidth = Mathf.Min(Mathf.Clamp(right - at.x - 28, 260, 560), tipLabel.GetPreferredValues(text).x + 2); element.preferredHeight = -1;
            tip.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(tip);
            // Hug the drawn lines: wrapped lines are narrower than the cap, and TMP's line box pads one line but not several.
            tipLabel.ForceMeshUpdate();
            var drawn = tipLabel.GetRenderedValues(true);
            element.preferredWidth = Mathf.Min(element.preferredWidth, drawn.x + 4); element.preferredHeight = drawn.y + 12;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tip);
            tip.localPosition = new Vector3(Mathf.Min(at.x, right - tip.rect.width), at.y, at.z);
        }
        public string TipText => tip && tip.gameObject.activeSelf ? tipText : null;

        string hoverMessage;
        TMP_SelectionCaret pythonCaret;
        void Update()
        {
            CompletionWasOpen = false;
            HoverBlock();
            FitPalette();
            if (Mode != CodingMode.Python || !pythonInput || !pythonInput.gameObject.activeInHierarchy) return;
            // TMP makes its caret (selection too) the text area's first child, under the text's opaque current-line band: last, it shows.
            if (!pythonCaret && (pythonCaret = pythonInput.textViewport.GetComponentInChildren<TMP_SelectionCaret>(true))) pythonCaret.transform.SetAsLastSibling();
            if (pythonInput is CodeInputField ime && ime.Composition != paintedComposition) PaintPython();
            if (pending is (int delete, string insert, int advance))
            {
                pending = null;
                int caret = pythonInput.caretPosition - (pythonInput is CodeInputField composing ? composing.Composition.Length : 0); // the caret before a syllable being put together
                pythonInput.text = pythonInput.text.Remove(caret, Mathf.Min(delete, pythonInput.text.Length - caret)).Insert(caret, insert);
                pythonInput.caretPosition = pythonInput.selectionAnchorPosition = caret + advance;
                if (insert.Length == 1 && advance == 0) autoClosed.Add(caret); // a closer put in after the caret
            }
            // A closer the caret has passed, or left on another line, is the player's own from then on.
            if (autoClosed.Count > 0)
            {
                string text = pythonInput.text; int caret = pythonInput.caretPosition;
                autoClosed.RemoveAll(i => i < caret || i >= text.Length || text.IndexOf('\n', caret, i - caret) >= 0);
            }
            // An undo goes back to where the caret was left in that text.
            if (pythonUndo.Count > 0 && pythonUndo[pythonUndoIndex].text == pythonInput.text) pythonUndo[pythonUndoIndex] = (pythonInput.text, pythonInput.caretPosition);
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (outdentAsked || keyboard != null && keyboard.tabKey.wasPressedThisFrame && keyboard.shiftKey.isPressed && Time.frameCount - outdentFrame > 1)
            { outdentAsked = false; outdentFrame = Time.frameCount; Outdent(); }
            if (keyboard != null && completion.Count > 0)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { CloseCompletion(); CompletionWasOpen = true; }
                else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
                {
                    MoveCompletion(keyboard.upArrowKey.wasPressedThisFrame ? -1 : 1);
                    // The field moved its caret a line up or down on the same key: put it back.
                    if (savedCaret >= 0) pythonInput.caretPosition = pythonInput.selectionAnchorPosition = savedCaret;
                }
            }
            if (pythonInput.isFocused && pythonInput.caretPosition != savedCaret && completion.Count == 0 && HintText != (CodeCompletion.Hint(pythonInput.text, pythonInput.caretPosition)))
            { HintText = CodeCompletion.Hint(pythonInput.text, pythonInput.caretPosition); DrawCompletion(); }
            savedCaret = pythonInput.caretPosition;
            if (paintedCaret != pythonInput.caretPosition || currentLine.enabled != pythonInput.isFocused) PlaceCurrentLine();
            if (pythonDirty && Time.unscaledTime - pythonEdited >= ReadDelay) ReadPython();
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null) HoverPython(mouse.position.ReadValue());
        }
        // The message for the underlined characters under the pointer once it has rested on them HoverDelay; it goes when the
        // pointer leaves them (play feedback: the whole line's width, at once, was too wide).
        public const float HoverDelay = .5f;
        int hoverLine; float hoverSince;
        void HoverPython(Vector2 pointer)
        {
            var root = pythonInput.GetComponentInParent<Canvas>().rootCanvas;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            int line = 0;
            if (squiggles && RectTransformUtility.RectangleContainsScreenPoint(pythonInput.textViewport, pointer, camera) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(squiggles.rectTransform, pointer, camera, out var local)) line = squiggles.LineAt(local);
            if (line != hoverLine) { hoverLine = line; hoverSince = Time.unscaledTime; }
            string message = line > 0 && Time.unscaledTime - hoverSince >= HoverDelay ? LineProblem(line) : null;
            if (message == hoverMessage) return;
            hoverMessage = message;
            // Beside the line, as its ! shows it: under the pointer it would cover the characters pointed at.
            if (message != null) { StopBubble(); ShowTip(message, BesideLine(line), SyntaxError != null || problems.Any(p => p.error && message.EndsWith(p.message))); }
            else if (bubble == null) ShowTip(null, default);
        }
    }

    public enum CodingMode { Natural, Block, Python }
}
