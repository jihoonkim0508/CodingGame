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

        // ---- Message bubbles: a new 오류 or 에러 shows its message beside its line for 1.5 s, then it fades, and blinks its !
        // (block badge or Python gutter mark); a click on a ! shows it again (2026-12-05, '에러나면 에러창이 떠야하는데'; from
        // 12-02 only the ! blinked) ----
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
        // After each read of the code: the first problem not on screen before shows its message and blinks its ! (오류 first).
        void PopNewProblem()
        {
            var places = Places();
            var current = new List<(string key, bool error, Func<Graphic> mark, Func<(string, Vector3)> message)>();
            bool python = Mode == CodingMode.Python && pythonInput;
            if (python && SyntaxError != null)
            {
                var syntax = SyntaxError;
                current.Add(("syntax " + syntax.Line + " " + syntax.Message, true, () => GutterMark(syntax.Line), () => (LineProblem(syntax.Line) ?? syntax.Message, BesideLine(syntax.Line))));
            }
            else foreach (var problem in problems.OrderByDescending(p => p.error))
                {
                    var (statement, text) = (problem.statement, problem.message);
                    // The robot's own function name has no line of its own: its name in the def header (or the def line).
                    if (statement == null && problem.error)
                        current.Add(("name " + text, true, () => python ? GutterMark(1) : null, () => (text, python ? BesideLine(1) : BesideName())));
                    if (statement == null || !places.TryGetValue(statement, out var place)) continue;
                    current.Add((place + " " + text, problem.error,
                        () => python ? (pythonLines.TryGetValue(statement, out int line) ? GutterMark(line) : null) : ViewAt(place)?.ProblemBadge,
                        () => python ? (pythonLines.TryGetValue(statement, out int line) ? (LineProblem(line) ?? text, BesideLine(line)) : (text, BesideName()))
                            : (text, ViewAt(place) is CommandBlockView view ? BesideLine(view) : BesideName())));
                }
            var fresh = current.FirstOrDefault(c => !seenProblems.Contains(c.key));
            seenProblems = new HashSet<string>(current.Select(c => c.key));
            if (fresh.key == null || quietProblems || loading || restoringHistory) return;
            Canvas.ForceUpdateCanvases();
            var (message, world) = fresh.message();
            Bubble(message, world, fresh.error);
            BlinkMark(fresh.mark());
            if (fresh.error) Feedback?.Invoke("code-error"); // a new 오류 (not a warning) is heard too
        }
        // Level with the robot's function name, right of the def block (over its header it covered the "():").
        Vector3 BesideName()
        {
            var name = (RectTransform)functionName.transform;
            var at = name.TransformPoint(name.rect.center);
            if (defBlock) { var box = defBlock.rectTransform; at.x = box.TransformPoint(new Vector3(box.rect.xMax + 12, 0)).x; }
            return at;
        }
        // An 오류 in the robot's own name (InvalidFunctionNameError, or a name another function has) underlines it in red; it has
        // no block to frame.
        Color nameInk; bool nameInkKept;
        public bool NameMarked { get; private set; }
        void MarkName(bool bad)
        {
            var text = functionName ? functionName.textComponent : null;
            if (!text || bad == NameMarked) return;
            if (!nameInkKept) { nameInkKept = true; nameInk = text.color; }
            NameMarked = bad;
            text.color = bad ? CommandBlockView.ErrorColor : nameInk;
            text.fontStyle = bad ? text.fontStyle | FontStyles.Underline : text.fontStyle & ~FontStyles.Underline;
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
        // The message for the underlined characters under the pointer once it has rested on them HoverDelay; it goes when the
        // pointer leaves them (play feedback: the whole line's width, at once, was too wide).
        public const float HoverDelay = .5f;
        int hoverLine; float hoverSince;
        Canvas pythonRoot;
        void HoverPython(Vector2 pointer)
        {
            var root = pythonRoot ? pythonRoot : pythonRoot = pythonInput.GetComponentInParent<Canvas>().rootCanvas;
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
}
