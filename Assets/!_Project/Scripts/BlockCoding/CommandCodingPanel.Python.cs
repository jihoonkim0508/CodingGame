using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    public sealed partial class CommandCodingPanel
    {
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
            string text = BoardMode ? PythonTreeCompiler.PrintLibrary(History.commit, lines) : PythonTreeCompiler.PrintProgram(functionName.text, History.commit, lines);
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
            History.pythonRecordName = functionName.text;
        }
        void PythonEdited() => PythonEdited(null);
        void PythonEdited(bool? asTyped)
        {
            // Typed (the text grew): the list may open. A deletion only narrows a list already open (2026-12-05: Backspace on an
            // indent opened it at the start of slash(), the field's caret not yet moved back over the indent it took).
            bool typed = asTyped ?? pythonInput.text.Length > (History.pythonRecord ?? "").Length;
            TrackClosers(History.pythonRecord ?? "", pythonInput.text); RecordUndo();
            pythonDirty = true; pythonEdited = Time.unscaledTime;
            RecordPython();
            RefreshCompletion(false, typed); PaintPython();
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
        // Function names in the text: none the library or another robot's function has (a taken one is not saved, as a def without a
        // name); a def renamed here (the same card, by order) takes its calls along, in this text and in the other robots' code.
        void FollowNames(List<CodeBlock> parsed, string function, Dictionary<CodeBlock, int> lines)
        {
            var defs = parsed.Where(b => b.Kind == BlockKind.Def).ToList();
            if (function != null && function != functionName.text && Taken(function)) throw new PythonSyntaxError(1, TakenMessage(function));
            var seen = new HashSet<string> { function ?? functionName.text };
            foreach (var def in defs)
                if (!seen.Add(def.Value) || Taken(def.Value)) throw new PythonSyntaxError(lines.TryGetValue(def, out int line) ? line : 1, Taken(def.Value) ? TakenMessage(def.Value) : PythonTreeCompiler.TakenName(def.Value));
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
                string function = null;
                var parsed = BoardMode ? PythonTreeParser.ParseLibrary(pythonInput.text, kind => IsAvailable?.Invoke(kind) ?? true, lines)
                    : PythonTreeParser.Parse(pythonInput.text, out function, kind => IsAvailable?.Invoke(kind) ?? true, lines);
                FollowNames(parsed, function, lines); // the library's too: a def renamed there takes every robot's calls along
                SyntaxError = null; pythonLines = lines;
                // The def line renames the def block (not the library's fixed library); a text without it keeps the name.
                if (function != null && function != functionName.text && functionName.interactable)
                {
                    functionName.SetTextWithoutNotify(function); ownName = function; RefreshFunctionNameSize();
                }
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
            PythonEdited(true); // as typed: the list may open where the caret ends
        }

        // Enter keeps the line's indent (one more after a colon), Tab puts four spaces (or steps over the closer after the caret),
        // both take the completion when it is up; Ctrl+Space opens it. A typed bracket or quote brings its closer, and typing that
        // closer steps over it (CodeTyping). The field hands every character here, a paste's too (Ctrl+V, one by one; once a press,
        // PasteOnceInputField), so a command is a key being pressed, not a character: pasted spaces, tabs and new lines go in as they are.
        char ValidatePython(string text, int index, char c)
        {
            // The header keeps its punctuation and lets the parser report errors in its name.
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
            if (keys.ctrlKey.isPressed && !keys.altKey.isPressed && (Down(keys.zKey) || Down(keys.yKey))) return '\0'; // undo and redo are the host's keys, never a character
            if (code && CodeTyping.Header(text, code.NameLocked, out _, out _, out int body) && index < body) return c;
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
        void RefreshCompletion(bool forced, bool typed = true)
        {
            if (!pythonInput) return;
            string text = pythonInput.text; int caret = pythonInput.caretPosition;
            var items = CodeCompletion.Candidates(text, caret, IsAvailable, out completionStart);
            bool member = completionStart > 0 && text[completionStart - 1] == '.';
            // From the first letter typed, as VS Code lists them (it was two: "s" alone showed nothing, 2026-12-02).
            // None in the def header: a name taken from the list would bring its brackets into it.
            bool header = pythonInput is CodeInputField code && CodeTyping.Header(text, code.NameLocked, out _, out _, out int body) && caret < body;
            // Only with the caret right after a name being typed (or a member's dot): never at a word's start or inside one.
            bool afterName = caret > completionStart && (caret >= text.Length || !CodeTyping.IsNameChar(text[caret])); // >=: text set shorter, caret not yet moved
            completion = !header && (forced || (typed || completion.Count > 0) && (member || afterName)) ? items.Take(8).ToList() : new List<CodeCompletion.Item>();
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
        // The rows made so far, shown and filled again on each draw; one is made only when more are needed than ever before.
        readonly List<(Image row, string text, string label)> completionRows = new List<(Image, string, string)>();
        void DrawCompletion()
        {
            if (!pythonInput || !completionBox || !completionItem || !hintBox || !hintLabel) return;
            for (int i = completion.Count; i < completionRows.Count; i++) completionRows[i].row.gameObject.SetActive(false);
            completionBox.gameObject.SetActive(completion.Count > 0);
            hintBox.gameObject.SetActive(completion.Count == 0 && HintText != null);
            // The list starts under the word being completed; the hint under the caret.
            Vector2 at = CaretPoint(completion.Count > 0 ? completionStart : pythonInput.caretPosition);
            var ink = completionItem.GetComponentInChildren<TMP_Text>(true).color;
            for (int i = 0; i < completion.Count; i++)
            {
                var item = completion[i];
                if (i == completionRows.Count) { var made = Instantiate(completionItem, completionBox); made.name = completionItem.name; completionRows.Add((made, null, null)); }
                var (row, text, labelText) = completionRows[i];
                row.gameObject.SetActive(true);
                // The chosen row in the template's colour, the others clear (they still take the click off the page).
                row.color = i == completionIndex ? completionItem.color : Color.clear;
                var label = row.GetComponentInChildren<TMP_Text>(true);
                if (text != item.Text || labelText != item.Label)
                {
                    FitRow(label, item.Text + "   <size=80%><color=#9D9D9D>" + item.Label + "</color></size>");
                    completionRows[i] = (row, item.Text, item.Label);
                }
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

        TMP_SelectionCaret pythonCaret;
        void Update()
        {
            CompletionWasOpen = false;
            HoverBlock();
            HoverName();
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
                for (int k = autoClosed.Count - 1; k >= 0; k--)
                    if (autoClosed[k] is int i && (i < caret || i >= text.Length || text.IndexOf('\n', caret, i - caret) >= 0)) autoClosed.RemoveAt(k);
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
    }
}
