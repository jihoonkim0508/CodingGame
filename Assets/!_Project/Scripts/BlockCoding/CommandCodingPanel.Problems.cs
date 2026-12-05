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
                    // The robot's own function name: its ! is the def card's (blocks only; Python reads it as line 1's syntax).
                    if (problem.statement == null && problem.error && !python) { current.Add(("name " + problem.message, true, () => NameBadge)); continue; }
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
            // A new 오류 (not a warning) is heard too, in blocks only: in the Python tab every keystroke and the switch to it made a
            // new one (2026-12-05, '타이핑 소리랑, 파이썬 모드로 넘어갈때 띠링 소리 나는데 이거 삭제해'). Never while a field is being
            // typed in: a variable's name in the blocks made a new 오류 at every key as well ('블록탭에서 변수이름 입력할때 나는소리도 없애').
            var selected = UnityEngine.EventSystems.EventSystem.current ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            bool typing = selected && selected.GetComponentInParent<TMP_InputField>() is TMP_InputField field && field.isFocused;
            if (fresh.error && !python && !typing) Feedback?.Invoke("code-error");
        }
        // ---- The robot's own function name (2026-12-05, '함수이름오류는 하단상태줄이 아니라 !가 떠야하는거야. def자체에 붙이면 돼'):
        // its 오류 has no line block, so the def card carries the ! at its header's left edge as a line block does. It blinks when
        // new; a click on it, or a rest of HoverDelay on it or the name row, shows the message right of the row ----
        Image nameBadge; string nameProblem, nameHoverText;
        public Graphic NameBadge => nameBadge && nameBadge.gameObject.activeInHierarchy ? nameBadge : null;
        void MarkName(string message)
        {
            nameProblem = message;
            if (message == null || !defBlock) { if (nameBadge) nameBadge.gameObject.SetActive(false); return; }
            if (!nameBadge)
            {
                nameBadge = CommandBlockView.NewBadge(defBlock.rectTransform);
                nameBadge.color = CommandBlockView.ErrorColor; nameBadge.GetComponentInChildren<TMP_Text>().color = Color.white;
                var badge = nameBadge.rectTransform;
                badge.anchorMin = badge.anchorMax = new Vector2(0, 1); badge.pivot = new Vector2(.5f, .5f);
                badge.sizeDelta = new Vector2(22, 22); badge.anchoredPosition = new Vector2(-4, -DefHeader * .5f);
                nameBadge.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (nameProblem != null) Bubble(nameProblem, BesideName(), true); });
            }
            nameBadge.gameObject.SetActive(true); nameBadge.transform.SetAsLastSibling();
        }
        // Right of the name row's words (def name():), at its middle.
        Vector3 BesideName() => titleBar.TransformPoint(new Vector3(titleBar.rect.xMin + LayoutUtility.GetPreferredWidth(titleBar) + 12, titleBar.rect.center.y));
        float nameHoverSince = -1;
        void HoverName()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool over = false;
            if (nameProblem != null && NameBadge && mouse != null)
            {
                var root = nameBadge.canvas.rootCanvas;
                var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                var at = mouse.position.ReadValue();
                over = RectTransformUtility.RectangleContainsScreenPoint(nameBadge.rectTransform, at, camera) || RectTransformUtility.RectangleContainsScreenPoint(titleBar, at, camera);
            }
            if (!over)
            {
                if (nameHoverText != null && bubble == null && tipText == nameHoverText) ShowTip(null, default);
                nameHoverSince = -1; nameHoverText = null;
                return;
            }
            if (nameHoverSince < 0) nameHoverSince = Time.unscaledTime;
            if (nameHoverText != null || Time.unscaledTime - nameHoverSince < HoverDelay || TipText != null) return;
            nameHoverText = nameProblem;
            ShowTip(nameProblem, BesideName(), true);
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
