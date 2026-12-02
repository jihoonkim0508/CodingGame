using System;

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
