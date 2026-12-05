using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    public sealed class CommandDropZone : MonoBehaviour, IDropHandler, IPointerClickHandler, IPointerDownHandler, ILayoutElement, ILayoutGroup
    {
        [SerializeField] RectTransform rect;
        [SerializeField] BlockSlotKind slot;
        [SerializeField] TMP_Text hint;
        [SerializeField] Graphic background;
        [SerializeField] float minimumWidth = 64;
        [SerializeField] float minimumHeight = 32;
        [SerializeField] bool freePlacement;
        [SerializeField] List<CommandBlockView> blocks = new List<CommandBlockView>();
        // Only the workspace has free roots; nested bodies and argument slots keep their layout.
        readonly Dictionary<CommandBlockView, CommandBlockView> next = new Dictionary<CommandBlockView, CommandBlockView>();
        internal static readonly Vector2 FirstPosition = new Vector2(24, -24);
        const float SnapDistance = 30;
        static readonly Color EmptyHint = new Color(1f, .45f, .4f, .9f);
        // A loop's or if's body keeps its lines this far in from the C's arm, header and foot (play feedback 3: with 4 px their
        // outlines touched and the blocks read as overlapping). An empty body is one line high.
        public static readonly Vector2 Inset = Vector2.zero;
        public bool FreePlacement => freePlacement;
        public RectTransform Rect => rect;
        public BlockSlotKind Slot => slot;
        public CommandCodingPanel Panel { get; private set; }
        public CommandBlockView ParentBlock { get; private set; }
        public IReadOnlyList<CommandBlockView> Blocks => blocks;
        public float minWidth => preferredWidth;
        public float preferredWidth
        {
            get
            {
                if (blocks.Count == 0) return slot == BlockSlotKind.Statement ? minimumWidth : Mathf.Max(EmptyWidth, socketRoom.x);
                if (!freePlacement) return blocks.Max(block => block.preferredWidth);
                return Mathf.Max(minimumWidth, blocks.Max(block => block.preferredWidth + block.Rect.anchoredPosition.x) + 8);
            }
        }
        float EmptyWidth => Mathf.Max(40, hint ? hint.GetPreferredValues(hint.text).x + 20 : minimumWidth);
        public float flexibleWidth => 0;
        public float minHeight => preferredHeight;
        public float preferredHeight
        {
            get
            {
                if (slot != BlockSlotKind.Statement) return blocks.Count == 0 ? Mathf.Max(CommandBlockView.ExpressionHeight, socketRoom.y) : blocks[0].preferredHeight;
                if (freePlacement) return Mathf.Max(minimumHeight, blocks.Count == 0 ? 0 : blocks.Max(b => -b.Rect.anchoredPosition.y + b.preferredHeight) + 32);
                if (blocks.Count == 0) return Mathf.Max(minimumHeight, gapHeight);
                float height = gapHeight;
                for (int i = 0; i < blocks.Count; i++) height += blocks[i].preferredHeight - (i > 0 ? Overlap(i) : 0);
                return height;
            }
        }
        public float flexibleHeight => 0;
        public int layoutPriority => 1;
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }
        static bool IsBranch(CommandBlockView block) => PythonTreeCompiler.IsBranch(block.Kind);
        static float BranchOverlap(CommandBlockView before,CommandBlockView after)=>IsBranch(after)?before.FooterOverlap:0;
        float Overlap(int index) => slot == BlockSlotKind.Statement ? BranchOverlap(blocks[index-1],blocks[index]) : 0;
        // A palette source moves alone; a placed block brings its chain (and if/elif/else group).
        internal static List<CommandBlockView> Moving(CommandBlockView source) => source.IsPalette ? new List<CommandBlockView> { source } : source.Owner.Group(source);
        // Widest member of the if/elif/else group that contains list[i], so the group renders as one column.
        static float BranchWidth(IReadOnlyList<CommandBlockView> list, int i)
        {
            float width = list[i].preferredWidth;
            if (list[i].Kind != BlockKind.If && !IsBranch(list[i])) return width;
            int start = i;
            while (start > 0 && IsBranch(list[start])) start--;
            for (int j = start; j < list.Count && (j == start || IsBranch(list[j])); j++) width = Mathf.Max(width, list[j].preferredWidth);
            return width;
        }

        public void Bind(CommandCodingPanel panel, CommandBlockView parent)
        {
            if (!rect || !hint || !background) throw new InvalidOperationException(name + ": DropZone 참조를 연결해 주세요.");
            Panel = panel;
            panel.RegisterZone(this);
            ParentBlock = parent;
            if (!freePlacement && slot != BlockSlotKind.Statement)
            {
                hint.alignment = TextAlignmentOptions.Center;
                // The word in the pill's middle (the prefabs' hint sat 2 right of it: 적 read off-centre).
                var box = hint.rectTransform;
                if (box.anchorMin.x == 0 && box.anchorMax.x == 1) { box.offsetMin = new Vector2(10, box.offsetMin.y); box.offsetMax = new Vector2(-10, box.offsetMax.y); }
            }
            // A palette if's body takes clicks: OnPointerClick hands them to the block. A placed one's does not: its empty space is
            // not the block's (CommandBlockView.IsRaycastLocationValid, 2026-12-05). Set both ways: a placed block is a copy of the
            // palette's, and its body kept taking the pointer inside an inner C's hollow (2026-12-05, 'collider를 블록 ㄷ자기준으로 따').
            if (parent && parent.Body == this) background.raycastTarget = parent.IsPalette;
            // A placed block's empty value slot shows its hint as a warning, so "slash(enemy)" is not read as already connected.
            if (parent && !parent.IsPalette && slot != BlockSlotKind.Statement) { hint.fontStyle = FontStyles.Italic; hint.color = EmptyHint; if (!hint.text.StartsWith("+ ")) hint.text = "+ " + hint.text; }
            foreach (var block in blocks) block.Bind(panel, this);
            Refresh();
        }
        public List<CodeBlock> Read()
        {
            if (!freePlacement) return blocks.Select(b => b.Read()).ToList();
            // The program is the chain in the def block (on the start anchor); chains parked anywhere else wait there without
            // running and without stopping it (2026-11-25: loose blocks allowed). The player's def cards follow it, each with
            // its place (2026-12-02).
            return ProgramViews().Select(b => b.Kind != BlockKind.Def ? b.Read() : Placed(b.Read(), b.Rect.anchoredPosition)).ToList();
        }
        static CodeBlock Placed(CodeBlock def, Vector2 at)
        {
            def.Arguments.Add(new CodeBlock(BlockKind.Number, Mathf.RoundToInt(at.x).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            def.Arguments.Add(new CodeBlock(BlockKind.Number, Mathf.RoundToInt(at.y).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return def;
        }
        internal void Load(IReadOnlyList<CodeBlock> source)
        {
            foreach (var old in blocks) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            blocks.Clear(); next.Clear();
            var cards = new List<CodeBlock>();
            foreach (var data in source)
            {
                if (freePlacement && data.Kind == BlockKind.Def) { cards.Add(data); continue; }
                var view = Panel.CreateBlock(data, rect); view.Bind(Panel, this);
                if (freePlacement && blocks.Count > 0) next[blocks[blocks.Count - 1]] = view;
                blocks.Add(view);
            }
            if (freePlacement && blocks.Count > 0) blocks[0].Rect.anchoredPosition = FirstPosition;
            // Each def card at its own place; one without a place yet (typed in the Python tab) under everything laid out so far.
            foreach (var data in cards)
            {
                var view = Panel.CreateBlock(data, rect); view.Bind(Panel, this);
                float x = 0, y = 0;
                bool placed = data.Arguments.Count == 2 && float.TryParse(data.Arguments[0]?.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x) &&
                    float.TryParse(data.Arguments[1]?.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y);
                view.Rect.anchoredPosition = placed ? new Vector2(x, y) : FreeCardPosition();
                blocks.Add(view);
            }
            Refresh(); SetLayoutHorizontal();
        }
        // Under the lowest block, in line with the robot's own card; the library's first where that card is (it has none).
        Vector2 FreeCardPosition()
        {
            if (Panel.BoardMode && blocks.Count == 0) return CommandCodingPanel.DefOrigin;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect); SetLayoutHorizontal(); // the lines' places (also while the code area is hidden)
            float bottom = blocks.Count == 0 ? FirstPosition.y - CommandCodingPanel.DefEmptyMouth : blocks.Min(b => b.Rect.anchoredPosition.y - b.preferredHeight);
            return new Vector2(CommandCodingPanel.DefOrigin.x, Mathf.Round(bottom - CommandBlockShape.ControlFooterHeight - 40));
        }
        IEnumerable<CommandBlockView> Roots() => blocks.Where(b => !next.ContainsValue(b));
        bool AtStart(CommandBlockView root) => root.Kind != BlockKind.Def && Stored(root) == FirstPosition;
        // Where a line lies, the room opened above the start chain (gapBefore) taken out: snaps read the same while it is open.
        Vector2 Stored(CommandBlockView block) =>
            shiftedRoot && InChain(shiftedRoot, block) ? block.Rect.anchoredPosition + new Vector2(0, shiftedBy) : block.Rect.anchoredPosition;
        CommandBlockView shiftedRoot; float shiftedBy;
        // Group(root).Contains(block) on the free canvas, without the list (read every frame).
        bool InChain(CommandBlockView root, CommandBlockView block)
        {
            for (var b = root; b; next.TryGetValue(b, out b)) if (b == block) return true;
            return false;
        }
        // The first root on the start anchor (Roots().FirstOrDefault(AtStart) without the allocations; read every frame).
        CommandBlockView StartRoot()
        {
            if (!freePlacement) return null;
            foreach (var b in blocks) if (AtStart(b) && !next.ContainsValue(b)) return b;
            return null;
        }
        // The chain that runs: the one snapped to the top-left start anchor (empty when none is there).
        public List<CommandBlockView> StartChain()
        {
            var root = StartRoot();
            return root ? Group(root) : new List<CommandBlockView>();
        }
        // The player's function cards, in the order they were set down (a card moved is the last).
        public IEnumerable<CommandBlockView> Functions() => freePlacement ? blocks.Where(b => b.Kind == BlockKind.Def) : Enumerable.Empty<CommandBlockView>();
        // The views of what Read() gives, in its order: the chain that runs, then the function cards.
        public List<CommandBlockView> ProgramViews() => StartChain().Concat(Functions()).ToList();
        // Chains placed away from the start anchor; they do not run. A function card is not one: it is part of the program.
        public IEnumerable<CommandBlockView> LooseRoots() => freePlacement ? Roots().Where(root => !AtStart(root) && root.Kind != BlockKind.Def) : Enumerable.Empty<CommandBlockView>();
        // Width and height of the chain that runs, from the start anchor, with any room opened under its last line (zero when empty).
        internal Vector2 StartChainSize()
        {
            var root = StartRoot();
            if (!root) return Vector2.zero;
            float bottom = float.MaxValue, right = float.MinValue;
            for (var b = root; b; next.TryGetValue(b, out b))
            {
                bottom = Mathf.Min(bottom, b.Rect.anchoredPosition.y - b.Rect.rect.height - (b == gapAfter ? gapHeight : 0));
                right = Mathf.Max(right, b.Rect.anchoredPosition.x + b.Rect.rect.width);
            }
            return new Vector2(right - FirstPosition.x, FirstPosition.y - bottom);
        }
        // Local rect where the first block snaps, sized to the empty body of the function card.
        public Rect StartArea => new Rect(rect.rect.xMin + FirstPosition.x, rect.rect.yMax + FirstPosition.y - CommandCodingPanel.DefEmptyMouth,
            CommandCodingPanel.DefMinBodyWidth, CommandCodingPanel.DefEmptyMouth);
        internal void BringToFront(CommandBlockView block)
        {
            if (!freePlacement) return;
            var root = Roots().FirstOrDefault(candidate => Group(candidate).Contains(block));
            if (!root) return;
            // Sibling order controls drawing only. Keep the execution list and links intact.
            foreach (var member in Group(root)) member.transform.SetAsLastSibling();
        }
        [Serializable]
        public sealed class DraftGroup
        {
            public Vector2 position;
            public List<CodeBlock> blocks = new List<CodeBlock>();
        }
        // Read() deliberately rejects disconnected roots. Drafts must retain them.
        public List<DraftGroup> CaptureDraft() => Roots().Select(root => new DraftGroup {
            position = root.Rect.anchoredPosition,
            blocks = Group(root).Select(block => block.Read()).ToList()
        }).ToList();
        public void RestoreDraft(IReadOnlyList<DraftGroup> groups)
        {
            Load(Array.Empty<CodeBlock>());
            foreach (var group in groups)
            {
                CommandBlockView previous = null;
                foreach (var data in group.blocks)
                {
                    var view = Panel.CreateBlock(data, rect);
                    view.Bind(Panel, this);
                    blocks.Add(view);
                    if (previous) next[previous] = view;
                    else view.Rect.anchoredPosition = group.position;
                    previous = view;
                }
            }
            Refresh();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
        // 자연어 tab: an empty slot's hint in Korean (적, 초, 조건), set by its block (CommandBlockView.BuildNatural).
        [SerializeField, HideInInspector] string naturalHint, pythonHint;
        internal void SetNaturalHint(string text) { naturalHint = text; pythonHint = hint.text.StartsWith("+ ") ? hint.text.Substring(2) : hint.text; }
        internal void ShowNatural(bool natural)
        {
            if (string.IsNullOrEmpty(naturalHint)) return;
            string prefix = hint.text.StartsWith("+ ") ? "+ " : "";
            hint.text = prefix + (natural ? naturalHint : pythonHint);
        }
        public CodeBlock ReadArgument() => blocks.Count == 1 ? blocks[0].Read() : null;
        public IEnumerable<CommandBlockView> AllBlocks() => (freePlacement ? Roots().SelectMany(Group) : blocks).SelectMany(b => b.Descendants());
        public List<CommandBlockView> Group(CommandBlockView first)
        {
            int index = blocks.IndexOf(first);
            var group = new List<CommandBlockView> { first };
            if (freePlacement)
            {
                while (next.TryGetValue(group[group.Count - 1], out var following)) group.Add(following);
                return group;
            }
            if (slot == BlockSlotKind.Statement && (first.Kind == BlockKind.If || first.Kind == BlockKind.Elif))
                for (int i = index + 1; i < blocks.Count && IsBranch(blocks[i]); i++) group.Add(blocks[i]);
            return group;
        }
        bool InLoop()
        {
            for (var ancestor = ParentBlock; ancestor; ancestor = ancestor.Owner?.ParentBlock)
                if (PythonTreeCompiler.IsLoop(ancestor.Kind)) return true;
            return false;
        }
        // A plain variable goes in a condition slot too (PythonTreeCompiler.Accepts): a flag (`if safe:`), or to become
        // `enemy.is_dead()` there (2-5 C02 then C03).
        bool Takes(CommandBlockView source) => PythonTreeCompiler.Accepts(slot, source.Kind);
        public bool Insert(CommandBlockView source, int index)
        {
            if (!source || source.Panel != Panel || index < 0 || index > blocks.Count) return false;
            if (!Panel.CanTake(source)) return false;
            if (freePlacement)
            {
                // A clicked block goes to the end of the program, or starts it: the list's last block is the one placed last,
                // which may sit mid-chain or lie loose elsewhere.
                var last = StartChain().LastOrDefault();
                // A clicked def is a new card; in the library (no start to run) a clicked line lies under its cards too.
                if (source.Kind == BlockKind.Def || Panel.BoardMode) return PlaceFree(source, FreeCardPosition());
                return PlaceFree(source, last ? last.Rect.anchoredPosition + new Vector2(0, -last.preferredHeight) : FirstPosition);
            }
            if (ParentBlock && ParentBlock.IsPalette) return false;
            if (!Takes(source)) return false;
            if (!source.IsPalette && (transform.IsChildOf(source.transform) || source.Owner == this && slot != BlockSlotKind.Statement)) return false;
            var moved = Moving(source);
            if (moved.Any(b => transform.IsChildOf(b.transform))) return false;
            if (slot == BlockSlotKind.Statement)
            {
                if (!FitsStatements(source, moved, index, out index)) return false;
            }
            else if (blocks.Count != 0) return false; // Never destroy a filled input by dropping over it.
            foreach (var item in moved) blocks.Insert(index++, Adopt(item, source.IsPalette));
            Refresh();
            blocks[index - 1].BringToFront();
            Panel.Changed();
            return true;
        }
        // Checks break/continue placement and the whole sibling chain after inserting moved at index.
        bool FitsStatements(CommandBlockView source, List<CommandBlockView> moved, int index, out int adjusted)
        {
            adjusted = index - blocks.Take(index).Count(moved.Contains);
            if ((source.Kind == BlockKind.Break || source.Kind == BlockKind.Continue) && !InLoop()) return false;
            if (moved.Any(b => b.Kind == BlockKind.Def)) return false; // a def card lies on the code area, never inside a block
            var siblings = blocks.Where(b => !moved.Contains(b)).Select(b => new CodeBlock(b.Kind)).ToList();
            for (int i = 0; i < moved.Count; i++)
            {
                var candidate = new CodeBlock(moved[i].Kind);
                if (!PythonTreeCompiler.CanInsert(siblings, adjusted + i, candidate)) return false;
                siblings.Insert(adjusted + i, candidate);
            }
            return true;
        }
        // Copies a palette block or moves a placed one into this zone.
        CommandBlockView Adopt(CommandBlockView item, bool fromPalette)
        {
            var block = fromPalette ? item.Copy(rect) : item;
            if (!fromPalette) item.Owner.Detach(item);
            block.transform.SetParent(rect, false);
            block.Bind(Panel, this);
            if (fromPalette) Panel.FillNewLoop(block);
            return block;
        }
        public void Detach(CommandBlockView block, bool reconnect = false)
        {
            next.TryGetValue(block, out var following);
            // Deleting a chain's first block keeps the rest on that start line.
            if (reconnect && following && !next.ContainsValue(block)) following.Rect.anchoredPosition = block.Rect.anchoredPosition;
            foreach (var previous in next.Where(pair => pair.Value == block).Select(pair => pair.Key).ToArray())
                if (reconnect && following) next[previous] = following; else next.Remove(previous);
            next.Remove(block);
            blocks.Remove(block);
            Refresh();
        }
        public bool PlaceFree(CommandBlockView source, Vector2 position)
        {
            if (!freePlacement || !source || source.Panel != Panel) return false;
            if (!Panel.CanTake(source)) return false;
            return PlaceChain(Moving(source).Select(item => Adopt(item, source.IsPalette)).ToList(), position);
        }
        // Blocks made outside any zone (a right-click paste), set down as one chain at position like a drop.
        internal bool PlaceNew(List<CommandBlockView> views, Vector2 position)
        {
            if (!freePlacement || views.Count == 0) return false;
            BindNew(views);
            return PlaceChain(views, position);
        }
        // Paste into the selected body. The robot's own body is the start chain on the free canvas.
        internal bool InsertNewStatements(List<CommandBlockView> views, int index)
        {
            if (slot != BlockSlotKind.Statement || views.Count == 0 || views.Any(view => view.Kind == BlockKind.Def)) return false;
            var chain = freePlacement ? StartChain() : blocks;
            if (index < 0 || index > chain.Count || !ValidChain(chain.Take(index).Concat(views).Concat(chain.Skip(index)))) return false;
            if (views.Any(view => view.Kind is BlockKind.Break or BlockKind.Continue) && !InLoop()) return false;

            BindNew(views);
            if (freePlacement)
            {
                var first = views[0];
                if (index == 0) CommandBlockView.Place(first.Rect, FirstPosition.x, -FirstPosition.y, first.preferredWidth, first.preferredHeight);
                else next[chain[index - 1]] = views[0];
                for (int i = 1; i < views.Count; i++) next[views[i - 1]] = views[i];
                if (index < chain.Count) next[views[views.Count - 1]] = chain[index];
                blocks.AddRange(views);
            }
            else blocks.InsertRange(index, views);
            FinishPlacement(views[0]);
            return true;
        }
        void BindNew(List<CommandBlockView> views)
        {
            foreach (var view in views) { view.transform.SetParent(rect, false); view.Bind(Panel, this); }
        }
        bool PlaceChain(List<CommandBlockView> placed, Vector2 position)
        {
            blocks.AddRange(placed);
            for (int i = 1; i < placed.Count; i++) next[placed[i - 1]] = placed[i];
            var first = placed[0];
            var last = placed[placed.Count - 1];
            bool start = SnapsToFirstPosition(placed, position);
            if (start) position = FirstPosition;
            CommandBlockView.Place(first.Rect, position.x, -position.y, first.preferredWidth, first.preferredHeight);

            FindSnap(placed, position, out var attachAfter, out var attachBefore);
            if (attachAfter)
            {
                if (next.TryGetValue(attachAfter, out var following) && !placed.Contains(following)) next[last] = following;
                next[attachAfter] = first;
            }
            else if (attachBefore)
            {
                // Insert at the visible first row and move its chain down instead of clipping above the workspace. A block
                // snapped to the start stays there: the loose chain lying under the anchor comes up to it.
                if (!start) first.Rect.anchoredPosition = attachBefore.Rect.anchoredPosition;
                next[last] = attachBefore;
            }
            FinishPlacement(first);
            return true;
        }
        void FinishPlacement(CommandBlockView first)
        {
            Refresh();
            SetLayoutHorizontal();
            first.BringToFront();
            Panel.Changed();
        }
        // The start anchor takes a first line while no other chain sits on it. Loose blocks elsewhere do not count: any of
        // them used to switch the snap off, and a line could then not be put on the start at all (AtStart is exact).
        // The library has no start: its code is its def cards.
        bool SnapsToFirstPosition(List<CommandBlockView> moved, Vector2 position) => !Panel.BoardMode &&
            moved.All(block => PythonTreeCompiler.OutputSlot(block.Kind) == BlockSlotKind.Statement && block.Kind != BlockKind.Def) &&
            !Roots().Any(root => AtStart(root) && !moved.Contains(root)) && (Gap(position, FirstPosition, moved[0].preferredWidth) < SnapDistance || OnDefHead(position));
        // Over the def block's header (drawn 52 high above the start anchor by CommandCodingPanel) or just under it: a first line
        // let go there goes into the def's mouth (the clamp that used to pull such drops onto the anchor went with free panning).
        static bool OnDefHead(Vector2 p) => p.x > FirstPosition.x - 40 && p.x < FirstPosition.x + 200 && p.y > FirstPosition.y - 10 && p.y < FirstPosition.y + 60;
        // Distance from a dropped block's top-left to a snap edge; anywhere along the edge's row (left edge to
        // the right end of the row) counts as on it, so a block let go to the right of the slot still snaps.
        static float Gap(Vector2 position, Vector2 edge, float width)
        {
            float dx = position.x < edge.x ? edge.x - position.x : Mathf.Max(0, position.x - (edge.x + width));
            return new Vector2(dx, position.y - edge.y).magnitude;
        }

        void FindSnap(List<CommandBlockView> placed, Vector2 position, out CommandBlockView attachAfter, out CommandBlockView attachBefore)
        {
            var first = placed[0];
            float nearest = SnapDistance;
            attachAfter = null; attachBefore = null;
            // A def card joins no chain: it lies on its own.
            if (placed.All(b => PythonTreeCompiler.OutputSlot(b.Kind) == BlockSlotKind.Statement && b.Kind != BlockKind.Def))
                foreach (var target in blocks.Where(b => !placed.Contains(b) && PythonTreeCompiler.OutputSlot(b.Kind) == BlockSlotKind.Statement && b.Kind != BlockKind.Def))
                {
                    // Under target, also between target and the line that follows it (1-4 C04 adds attack_range above the if).
                    {
                        var root = Roots().First(r => Group(r).Contains(target));
                        var rest = Group(root).Where(b => !placed.Contains(b)).ToList();
                        int at = rest.IndexOf(target) + 1;
                        var chain = rest.Take(at).Concat(placed).Concat(rest.Skip(at)).ToList();
                        var edge = Stored(target) + new Vector2(0, -target.preferredHeight + BranchOverlap(target,first));
                        float distance = Gap(position, edge, Mathf.Max(target.preferredWidth, first.preferredWidth));
                        if (distance < nearest && ValidChain(chain)) { nearest = distance; attachAfter = target; attachBefore = null; }
                    }
                    if (!next.Any(pair => pair.Value == target && !placed.Contains(pair.Key)))
                    {
                        float height = placed.Sum(b => b.preferredHeight);
                        for(int i=1;i<placed.Count;i++)height-=BranchOverlap(placed[i-1],placed[i]);
                        var edge = position + new Vector2(0, -height + BranchOverlap(placed.Last(),target));
                        float width = Mathf.Max(target.preferredWidth, first.preferredWidth);
                        float distance = Mathf.Min(Gap(edge, Stored(target), width), Gap(position, Stored(target), width));
                        if (distance < nearest && ValidChain(placed.Concat(Group(target)).ToList())) { nearest = distance; attachBefore = target; attachAfter = null; }
                    }
                }
            // Over the def's header with code under it: the first line, as on an empty def (OnDefHead).
            if (!attachAfter && !attachBefore && OnDefHead(position) && placed.All(b => PythonTreeCompiler.OutputSlot(b.Kind) == BlockSlotKind.Statement && b.Kind != BlockKind.Def) &&
                Roots().FirstOrDefault(r => AtStart(r) && !placed.Contains(r)) is CommandBlockView start && ValidChain(placed.Concat(Group(start)).ToList()))
                attachBefore = start;
        }
        // Snap preview (draft 1, the ghost block): while a block is dragged over this zone, room as tall as it opens where it
        // will land, under gapAfter (a free chain) or before line gapIndex (a body); the panel draws a see-through copy there.
        int gapIndex = -1; float gapHeight; CommandBlockView gapAfter, gapBefore;
        // An empty value or condition slot opens to the dragged block's size instead.
        Vector2 socketRoom;
        internal CommandBlockView GapAfter => gapAfter;
        // Opens the room for source and returns where its top-left goes (zone-local, as an anchoredPosition); changed: the room
        // moved (it opens at the next layout pass).
        internal Vector2 OpenGap(CommandBlockView source, PointerEventData e, float height, out bool changed)
        {
            if (slot != BlockSlotKind.Statement && !freePlacement)
            {
                var room = new Vector2(source.preferredWidth, source.preferredHeight);
                changed = room != socketRoom;
                if (changed) { socketRoom = room; LayoutRebuilder.MarkLayoutForRebuild(rect); }
                return Vector2.zero;
            }
            var moved = Moving(source);
            int index = -1; CommandBlockView after = null, before = null; Vector2 at;
            if (freePlacement)
            {
                var position = Panel.DropPosition(e);
                if (SnapsToFirstPosition(moved, position)) at = FirstPosition;
                else
                {
                    FindSnap(moved, position, out after, out before);
                    // On top of a chain the copy shows on the chain's first row, where the drop sets the block (one block
                    // higher, as it used to, it was off the code area for the program). The start chain moves down to make
                    // room (its stored place kept: Stored); another chain stays put till the drop.
                    // ponytail: a loose chain opens no room, the copy lies over its first line (tried: the loop a player aims
                    // at moves away from the pointer).
                    at = after ? Stored(after) + new Vector2(0, -after.preferredHeight + BranchOverlap(after, source))
                        : before ? Stored(before) : position;
                    if (before && !AtStart(before)) before = null;
                }
            }
            else
            {
                index = blocks.Count == 0 ? 0 : PointerIndex(e);
                float y = 0;
                for (int i = 0; i < index; i++) { if (i > 0) y -= Overlap(i); y += blocks[i].preferredHeight; }
                at = new Vector2(0, -y);
            }
            changed = index != gapIndex || after != gapAfter || before != gapBefore || !Mathf.Approximately(height, gapHeight);
            if (changed)
            {
                gapIndex = index; gapAfter = after; gapBefore = before; gapHeight = height; LayoutRebuilder.MarkLayoutForRebuild(rect);
                if (freePlacement) SetLayoutHorizontal(); // the start chain's shift at once, so Stored reads it from now on
            }
            return at;
        }
        // The room closes at the next layout pass; till then the lines keep their places, so a drop reads them as previewed.
        // False when there was none.
        internal bool CloseGap()
        {
            if (gapIndex < 0 && !gapAfter && !gapBefore && gapHeight == 0 && socketRoom == Vector2.zero) return false;
            bool shifted = gapBefore;
            gapIndex = -1; gapAfter = null; gapBefore = null; gapHeight = 0; socketRoom = Vector2.zero; LayoutRebuilder.MarkLayoutForRebuild(rect);
            if (shifted) SetLayoutHorizontal(); // the start chain back on its place before a drop reads it
            return true;
        }
        // Whether source dropped here now would land (the snap preview's test).
        public bool Preview(CommandBlockView source, PointerEventData e)
        {
            if (!source || !Panel.CanTake(source) || !Takes(source)) return false;
            var moved = Moving(source);
            if (moved.Any(b => transform.IsChildOf(b.transform))) return false;
            if (freePlacement)
            {
                var position = Panel.DropPosition(e);
                // Share the drop rule: the first-line anchor is a snap target only nearby.
                if (SnapsToFirstPosition(moved, position)) return true;
                FindSnap(moved, position, out var after, out var before);
                return after || before;
            }
            if (slot != BlockSlotKind.Statement) return blocks.Count == 0;
            return FitsStatements(source, moved, PointerIndex(e), out _);
        }
        int PointerIndex(PointerEventData e)
        {
            Vector2 draggedCenter = Panel.DraggedBlockCenter(e.pressEventCamera, out var center) ? center : e.position;
            return IndexAt(blocks, draggedCenter, e.pressEventCamera);
        }
        internal int PasteIndex(PointerEventData e) => IndexAt(freePlacement ? StartChain() : blocks, e.position, e.pressEventCamera);

        static int IndexAt(IReadOnlyList<CommandBlockView> chain, Vector2 pointer, Camera camera)
        {
            for (int i = 0; i < chain.Count; i++)
            {
                var blockCenter = RectTransformUtility.WorldToScreenPoint(camera, chain[i].Rect.TransformPoint(chain[i].Rect.rect.center));
                if (pointer.y > blockCenter.y) return i;
            }
            return chain.Count;
        }
        static bool ValidChain(IEnumerable<CommandBlockView> chain)
        {
            var siblings = new List<CodeBlock>();
            foreach (var view in chain)
            {
                var block = new CodeBlock(view.Kind);
                if (!PythonTreeCompiler.CanInsert(siblings, siblings.Count, block)) return false;
                siblings.Add(block);
            }
            return true;
        }
        // Bumped on every change of the lines or their links (each ends in Refresh): the panel's Chains() follows it.
        internal int Version { get; private set; }
        public void Refresh()
        {
            Version++;
            if (hint) hint.gameObject.SetActive(blocks.Count == 0);
            // A filled hole is the block in it: the hole's own outline round it read as a double border.
            if (slot != BlockSlotKind.Statement && background) background.enabled = blocks.Count == 0;
            for (int i = 0; i < blocks.Count; i++) blocks[i].JoinNext(freePlacement ?
                next.TryGetValue(blocks[i], out var following) && IsBranch(following) : i + 1 < blocks.Count && IsBranch(blocks[i + 1]));
            LayoutRebuilder.MarkLayoutForRebuild(rect);
        }
        public void SetLayoutHorizontal()
        {
            if (freePlacement)
            {
                var starts = Roots().Select(root => (root, at: Stored(root))).ToList();
                shiftedRoot = gapBefore; shiftedBy = gapBefore ? gapHeight : 0;
                foreach (var (root, at) in starts)
                {
                    var position = at;
                    // A line dragged onto the very top: the start chain moves down to give it room (it showed no preview there).
                    if (root == gapBefore) position.y -= gapHeight;
                    var chain = Group(root);
                    for (int i = 0; i < chain.Count; i++)
                    {
                        var block = chain[i];
                        if (i > 0) position.y += BranchOverlap(chain[i-1],block);
                        CommandBlockView.Place(block.Rect, position.x, -position.y, BranchWidth(chain, i), block.preferredHeight);
                        position.y -= block.preferredHeight;
                        if (block == gapAfter) position.y -= gapHeight;
                    }
                }
                return;
            }
            float y = 0;
            for (int i = 0; i < blocks.Count; i++)
            {
                if (i > 0) y -= Overlap(i);
                if (i == gapIndex) y += gapHeight;
                var block = blocks[i];
                CommandBlockView.Place(block.Rect, 0, y, BranchWidth(blocks, i), block.preferredHeight);
                y += block.preferredHeight;
            }
        }
        public void SetLayoutVertical() => SetLayoutHorizontal();
        public void TryDrop(PointerEventData e)
        {
            if (!Panel || !Panel.Dragged) return;
            var dragged = Panel.Dragged;
            var source = dragged.Owner ? dragged.Owner.Rect : dragged.Rect;
            if (freePlacement ? PlaceFree(dragged, Panel.DropPosition(e)) : Insert(dragged, PointerIndex(e))) Panel.CommitDrop(dragged, source, rect);
            else Panel.ShowMessage("이 위치에는 연결할 수 없습니다. 슬롯 모양과 분기 순서를 확인하세요.");
        }
        public void OnDrop(PointerEventData e)
        {
            // OnEndDrag commits the panel's block-based target. The pointer may be over another slot.
            e.Use();
        }
        public void OnPointerDown(PointerEventData e) { if (ParentBlock) ParentBlock.BringToFront(); }
        public void OnPointerClick(PointerEventData e)
        {
            if (Panel && e.button == PointerEventData.InputButton.Right && ParentBlock && !ParentBlock.IsPalette)
                Panel.RightClick(ParentBlock, e, ParentBlock.Body == this ? this : null);
            else if (Panel && e.button == PointerEventData.InputButton.Right && !ParentBlock) Panel.RightClickEmpty(e);
            else if (Panel && !(ParentBlock && ParentBlock.IsPalette)) Panel.Select(this);
            // A slot drawn inside a palette block is part of that block: clicking it adds the block, like clicking its name.
            else if (ParentBlock && ParentBlock.IsPalette) { ParentBlock.OnPointerClick(e); return; }
            e.Use();
        }
    }
}
