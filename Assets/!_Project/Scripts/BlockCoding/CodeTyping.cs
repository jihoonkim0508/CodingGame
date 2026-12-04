using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CodingGame.BlockCoding
{
    /// <summary>The Python tab's typing rules: brackets and quotes that close themselves, stepping over a closer, Tab out of a pair.</summary>
    // Ported from VS Code (MIT, (c) Microsoft): src/vs/editor/common/cursor/cursorTypeEditOperations.ts (getAutoClosingPair, isAutoClosingOvertype), cursorDeleteOperations.ts (isAutoClosingPairDelete), extensions/python/language-configuration.json; Tab out from the TabOut extension (MIT, (c) Albert Romkes): github.com/albertromkes/tabout src/extension.ts.
    public static class CodeTyping
    {
        // Python's autoClosingPairs (the backtick pair left out: no Python here uses it).
        const string Open = "([{\"'", Close = ")]}\"'";
        // The characters a pair may close in front of (CharacterPairSupport's defaults: Python sets no autoCloseBefore).
        const string CloseBeforeBracket = "'\"`;:.,=}])> \n\t", CloseBeforeQuote = ";:.,=}])> \n\t";
        const string WordSeparators = "`~!@#$%^&*()-=+[{]}\\|;:'\",.<>/?";
        const string StringPrefix = "rRuUfFbB"; // r" f' ...: pairs of their own, so the letter before does not stop the quote

        public static bool IsQuote(char c) => c == '"' || c == '\'';
        public static bool IsCloser(char c) => Close.IndexOf(c) >= 0;

        // The closer that typing c at caret brings with it; '\0' when c goes in alone.
        // ponytail: VS Code also leaves a bracket alone when an unmatched closer follows (hasUnmatchedClosingBracketAfter); add a bracket count here if that is missed.
        public static char AutoClose(string text, int caret, char c)
        {
            int pair = Open.IndexOf(c);
            if (pair < 0) return '\0';
            bool quote = IsQuote(c);
            if (caret < text.Length && (quote ? CloseBeforeQuote : CloseBeforeBracket).IndexOf(text[caret]) < 0) return '\0';
            if (quote)
            {
                bool prefixed = caret > 0 && StringPrefix.IndexOf(text[caret - 1]) >= 0;
                // No quote pair after a word character (it's, the end of a string typed by hand).
                if (!prefixed && caret > 0 && !char.IsWhiteSpace(text[caret - 1]) && WordSeparators.IndexOf(text[caret - 1]) < 0) return '\0';
                // notIn: no quote pair in a string (the quote ends it), ' and the prefixed ones not in a comment either.
                int scope = Scope(text, caret);
                if (scope == 1 || scope == 2 && (c == '\'' || prefixed)) return '\0';
            }
            return Close[pair];
        }
        // Typing the closer c in front of the same closer steps over it (the caller knows whether the editor put that one there).
        public static bool TypesOver(string text, int caret, char c) =>
            IsCloser(c) && caret < text.Length && text[caret] == c && !(IsQuote(c) && caret > 0 && text[caret - 1] == '\\');
        // The caret sits in an empty pair: Backspace takes both (again only a closer the editor put there).
        public static bool InEmptyPair(string text, int caret) =>
            caret > 0 && caret < text.Length && Open.IndexOf(text[caret - 1]) >= 0 && text[caret] == Close[Open.IndexOf(text[caret - 1])];
        // Tab in front of a closing bracket or quote steps over it; with only blanks before the caret it indents as ever.
        public static bool TabsOut(string text, int caret) =>
            caret < text.Length && IsCloser(text[caret]) && text.Substring(LineStart(text, caret), caret - LineStart(text, caret)).Trim().Length > 0;

        // ---- The indent as one unit (VS Code's sticky tab stops): in a line's leading blanks the caret stops every Indent columns and at the end of the blanks ----
        public const int Indent = 4;
        static int Blanks(string text, int lineStart) { int n = 0; while (lineStart + n < text.Length && text[lineStart + n] == ' ') n++; return n; }
        // pos moved to a stop: dir -1 the one before, +1 the one after (a step of an arrow key), 0 the nearest (a click, a drag; the one before on a tie).
        public static int Snap(string text, int pos, int dir)
        {
            pos = Math.Max(0, Math.Min(pos, text.Length));
            int start = LineStart(text, pos), col = pos - start, blanks = Blanks(text, start);
            if (col >= blanks || col % Indent == 0) return pos;
            int down = col / Indent * Indent, up = Math.Min(down + Indent, blanks);
            return start + (dir < 0 ? down : dir > 0 ? up : col - down <= up - col ? down : up);
        }
        // Backspace (or Delete) with the caret in the leading blanks takes a whole indent: back to the stop before (or on to the one after).
        // False when the key is the ordinary one-character edit.
        public static bool IndentDelete(string text, int caret, bool backspace, out string result, out int newCaret)
        {
            result = text; newCaret = caret;
            int start = LineStart(text, caret), col = caret - start;
            if (col > Blanks(text, start)) return false;
            int n;
            if (backspace) { if (col == 0) return false; n = Math.Min(col, col % Indent == 0 ? Indent : col % Indent); caret -= n; }
            else { n = Math.Min(Indent - col % Indent, Blanks(text, caret)); if (n == 0) return false; }
            result = text.Remove(caret, n); newCaret = caret;
            return true;
        }
        // Ctrl+Backspace (or Ctrl+Delete) from caret: the blanks next to it and then one word, or one run of signs (VS Code's
        // deleteWordLeft / deleteWordRight); a line break alone, and blanks alone before one. False when nothing goes.
        public static bool WordDelete(string text, int caret, bool backspace, out string result, out int newCaret)
        {
            int dir = backspace ? -1 : 1, i = caret;
            bool End(int k) => backspace ? k <= 0 : k >= text.Length;
            char At(int k) => backspace ? text[k - 1] : text[k];
            if (!End(i) && At(i) == '\n') i += dir;
            else
            {
                while (!End(i) && (At(i) == ' ' || At(i) == '\t')) i += dir;
                if (!End(i) && At(i) != '\n')
                    for (bool name = IsNameChar(At(i)); !End(i) && !char.IsWhiteSpace(At(i)) && IsNameChar(At(i)) == name;) i += dir;
            }
            int from = Math.Min(i, caret), n = Math.Abs(i - caret);
            result = text.Remove(from, n); newCaret = from;
            return n > 0;
        }
        // Shift+Tab: every line the selection touches (the caret's line without one) loses one indent. The selection's ends follow their characters.
        public static string Outdent(string text, ref int anchor, ref int focus)
        {
            int lo = Math.Min(anchor, focus), hi = Math.Max(anchor, focus);
            int last = hi > lo && LineStart(text, hi) == hi ? hi - 1 : hi; // a selection ending at a line's start leaves that line out
            var cuts = new List<(int at, int n)>();
            for (int s = LineStart(text, lo); s <= last;)
            {
                int blanks = Blanks(text, s);
                if (blanks > 0) cuts.Add((s, blanks % Indent == 0 ? Indent : Math.Min(blanks, blanks % Indent)));
                int next = text.IndexOf('\n', s);
                if (next < 0) break;
                s = next + 1;
            }
            int Moved(int p) { int was = p; foreach (var (at, n) in cuts) p -= Math.Min(n, Math.Max(0, was - at)); return p; }
            anchor = Moved(anchor); focus = Moved(focus);
            for (int i = cuts.Count - 1; i >= 0; i--) text = text.Remove(cuts[i].at, cuts[i].n);
            return text;
        }

        // ---- The robot's def header, the page's first line as the panel prints it ("def name():"): the keys may type the name, never "def" or "():" ----
        static readonly Regex HeaderLine = new Regex(@"^def ([^()\r\n]*)\(\):\n");
        public static bool IsHeaderNameCharacter(char c) => c != '(' && c != ')' && !char.IsControl(c);
        public static bool IsNameChar(char c) => c == '_' || char.IsLetterOrDigit(c);
        // The name's span and where the body starts; false when the text has no header (a lesson's code a check typed in whole).
        // nameLocked (the library): its text has no header at all, only its def functions (PythonTreeCompiler.PrintLibrary).
        public static bool Header(string text, bool nameLocked, out int nameStart, out int nameEnd, out int bodyStart)
        {
            var match = nameLocked ? Match.Empty : HeaderLine.Match(text ?? "");
            bodyStart = match.Length;
            nameStart = 4; nameEnd = 4 + match.Groups[1].Length;
            return match.Success;
        }
        // Keep the header punctuation intact while the parser checks the name the player types.
        public static bool HeaderAccepts(string text, bool nameLocked, int index, char c) =>
            !Header(text, nameLocked, out int start, out int end, out int body) || index >= body || index >= start && index <= end && IsHeaderNameCharacter(c);
        // An edit (before → now) changed only the body or the editable name.
        public static bool HeaderKept(string before, string now, bool nameLocked)
        {
            if (!Header(before, nameLocked, out int start, out int end, out int body)) return true;
            int same = 0, tail = 0;
            while (same < before.Length && same < now.Length && before[same] == now[same]) same++;
            while (tail < before.Length - same && tail < now.Length - same && before[before.Length - 1 - tail] == now[now.Length - 1 - tail]) tail++;
            if (same >= body) return true;
            for (int i = same; i < now.Length - tail; i++) if (!IsHeaderNameCharacter(now[i])) return false;
            return same >= start && before.Length - tail <= end;
        }
        // The selection off the header: an end in "def" or "():" goes to the name, and one spanning name and body keeps the body.
        public static void KeepOffHeader(string text, bool nameLocked, ref int anchor, ref int focus)
        {
            if (!Header(text, nameLocked, out int start, out int end, out int body)) return;
            int Keep(int p) => p < start ? start : p > end && p < body ? end : p;
            anchor = Keep(anchor); focus = Keep(focus);
            if (anchor <= end != focus <= end) { if (anchor <= end) anchor = body; else focus = body; }
        }

        static int LineStart(string text, int caret) => caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        // 0 code, 1 inside a string, 2 inside a comment, at caret.
        // ponytail: read one line at a time, so the inner lines of a """ block count as code; scan from the text's start if those are used.
        static int Scope(string text, int caret)
        {
            char quote = '\0';
            for (int i = LineStart(text, caret); i < caret; i++)
            {
                char c = text[i];
                if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; }
                else if (c == '#') return 2;
                else if (IsQuote(c)) quote = c;
            }
            return quote != '\0' ? 1 : 0;
        }
    }
}
