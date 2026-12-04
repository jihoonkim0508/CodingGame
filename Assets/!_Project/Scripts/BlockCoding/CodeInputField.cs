using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CodingGame.BlockCoding
{
    /// <summary>The Python tab's page: a field of many lines where Enter is a new line and nothing else.</summary>
    // TMP's field ends its editing on the UI's Submit action (Enter too), and that action can come a frame before the key's
    // own '\n' reaches the field: the focus went and the line break with it ("enter가 안먹어", 2026-12-02).
    // It also edits like VS Code: a click only places the caret, a double click is two clicks close in time and place, and a
    // 4-space indent is one unit (CodeTyping.Snap, IndentDelete) for the caret, the mouse, Backspace and Delete.
    // Ctrl+V held pastes once (PasteOnceInputField, "ctrl V 꾹 누르면 계속 붙여넣기가 돼 이거 빼라고 했어", 2026-12-05).
    public sealed class CodeInputField : PasteOnceInputField
    {
        public override void OnSubmit(BaseEventData eventData) { }

        // Left Ctrl+Backspace is also the URP Rendering Debugger's toggle (its first panel: Display Stats), live in the Editor
        // and in Development builds (2026-12-05: '에디터에서 하면 display stats라는게 뜨네'): off, so the key is the page's word delete.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void NoRenderingDebugger() => UnityEngine.Rendering.DebugManager.instance.enableRuntimeUI = false;

        // The field's own last click time: TMP times a double click from it alone.
        static readonly FieldInfo TmpClickTime = typeof(TMP_InputField).GetField("m_PointerDownClickStartTime", BindingFlags.NonPublic | BindingFlags.Instance);
        const float DoubleClickTime = .5f, DoubleClickPixels = 6;
        float clickTime = float.NegativeInfinity; Vector2 clickAt;

        // What the field held when the frame began: its text and ends of the selection, to tell a step of the caret from a jump and
        // which key an edit was.
        string known; int knownAnchor, knownFocus; bool settle;

        protected override void OnEnable()
        {
            base.OnEnable();
            onFocusSelectAll = false; // a click (or the tab opening) leaves the caret where it is, as in an editor
            // No hover/press/select tint: pressed, the dark page went darker still ('파이썬모드에서 첫클릭에 검게 변하는데 이거 뺴', 2026-12-05).
            transition = Transition.None;
            onValueChanged.RemoveListener(Edited); onValueChanged.AddListener(Edited); // before the panel's own listener (added later)
            Remember();
        }

        // The robot's def header on the first line (CodeTyping.Header): the caret and the selection stay off "def" and "():", and a
        // key's edit that would change more than the name is taken back, so select all, cut, paste and Backspace never take or
        // replace it. NameLocked: the library, whose text has no header (CodeTyping.Header).
        public bool NameLocked;
        // True while a paste (or an IME's last syllable on leaving) goes in, letter by letter through onValidateInput.
        public bool Pasting { get; private set; }
        public override void OnUpdateSelected(BaseEventData eventData) => Keyed(() => base.OnUpdateSelected(eventData));
        // Runs the field's own key handling (public for the checks, which hand it one key event).
        public void Keyed(System.Action keys)
        {
            string before = text; int anchor = selectionAnchorPosition, focus = selectionFocusPosition;
            keys();
            if (text != before && !CodeTyping.HeaderKept(before, text, NameLocked))
            {
                text = before;
                selectionAnchorPosition = selectionStringAnchorPosition = anchor; selectionFocusPosition = selectionStringFocusPosition = focus;
            }
            KeepHeader();
        }
        protected override void Append(string input)
        {
            // Keep a whole code paste out of the header's single-line name field.
            int at = System.Math.Min(stringPositionInternal, stringSelectPositionInternal) - Composition.Length;
            if (CodeTyping.Header(text, NameLocked, out _, out _, out int body) && at < body && !System.Linq.Enumerable.All(input, CodeTyping.IsHeaderNameCharacter)) return;
            Pasting = true;
            try { base.Append(input); }
            finally { Pasting = false; }
        }
        // The IME's syllable being put together (한글 조합 중), where TMP reads it: outside text until it is committed, while the
        // caret TMP reports already counts it.
        public string Composition => EventSystem.current && EventSystem.current.currentInputModule && EventSystem.current.currentInputModule.input ?
            EventSystem.current.currentInputModule.input.compositionString ?? "" : "";
        // Where that syllable sits in text (TMP's string position without it).
        public int CompositionStart => stringPositionInternal - Composition.Length;
        void KeepHeader()
        {
            if (Composition.Length > 0) return;
            // Ctrl+A sets only the string ends (the caret ends follow when drawn): read them so.
            bool all = text.Length > 0 && selectionStringAnchorPosition == text.Length && selectionStringFocusPosition == 0;
            int a = all ? text.Length : selectionAnchorPosition, f = all ? 0 : selectionFocusPosition, was = a, wasFocus = f;
            CodeTyping.KeepOffHeader(text, NameLocked, ref a, ref f);
            if (a == was && f == wasFocus) return;
            selectionAnchorPosition = selectionStringAnchorPosition = a; selectionFocusPosition = selectionStringFocusPosition = f;
            ForceLabelUpdate();
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            // TMP counts any two clicks within its delay: one before the focus went elsewhere, or far from this one, was one too.
            bool again = isFocused && Time.unscaledTime - clickTime < DoubleClickTime && (eventData.position - clickAt).sqrMagnitude <= DoubleClickPixels * DoubleClickPixels;
            TmpClickTime?.SetValue(this, again ? Time.unscaledTime : float.NegativeInfinity);
            clickTime = Time.unscaledTime; clickAt = eventData.position;
            // A click while a syllable is being put together commits it where it is, once: put in, then the IME's own copy
            // dropped (its mode reset, as TMP does on leaving the field), or the syllable went along to the clicked place.
            if (Composition.Length > 0)
            {
                var ime = EventSystem.current.currentInputModule.input; string syllable = Composition;
                ime.imeCompositionMode = IMECompositionMode.Off; ime.imeCompositionMode = IMECompositionMode.On;
                Commit(syllable);
            }
            base.OnPointerDown(eventData);
            SnapTo(0, 0);
        }
        public override void OnDeselect(BaseEventData eventData) { clickTime = float.NegativeInfinity; base.OnDeselect(eventData); }
        public override void OnDrag(PointerEventData eventData) { base.OnDrag(eventData); SnapTo(0, 0); }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            // A syllable being put together moves the caret TMP reports, not the text: no snap, the snapshot waits for its commit.
            if (Composition.Length > 0) return;
            // The keys moved the caret: a step of one lands on the next stop that way, a longer jump (up, down, Home, Ctrl+A) on the nearest.
            if (text == known && !settle && (selectionAnchorPosition != knownAnchor || selectionFocusPosition != knownFocus))
                SnapTo(Step(selectionAnchorPosition - knownAnchor), Step(selectionFocusPosition - knownFocus));
            KeepHeader(); Remember();
        }
        static int Step(int moved) => moved == 1 || moved == -1 ? moved : 0;

        void SnapTo(int anchorDir, int focusDir)
        {
            int a = CodeTyping.Snap(text, selectionAnchorPosition, anchorDir), f = CodeTyping.Snap(text, selectionFocusPosition, focusDir);
            if (a != selectionAnchorPosition || f != selectionFocusPosition)
            {
                selectionAnchorPosition = a; selectionFocusPosition = f;
                ForceLabelUpdate();
            }
            KeepHeader(); Remember();
        }

        // Backspace or Delete that took one blank inside the leading blanks takes the whole indent; with Ctrl held, the word
        // (TMP has no Ctrl+Backspace or Ctrl+Delete of its own: it took one character).
        void Edited(string now)
        {
            if (editing) return;
            int at = knownFocus, caret = selectionFocusPosition;
            if (known != null && knownAnchor == knownFocus && now.Length == known.Length - 1)
            {
                bool backspace = at > 0 && caret == at - 1 && known.Remove(at - 1, 1) == now, delete = at < known.Length && caret == at && known.Remove(at, 1) == now;
                var keys = UnityEngine.InputSystem.Keyboard.current;
                bool word = keys != null && keys.ctrlKey.isPressed && !keys.altKey.isPressed;
                if ((backspace || delete) && (word ? CodeTyping.WordDelete(known, at, backspace, out string result, out int to) : CodeTyping.IndentDelete(known, at, backspace, out result, out to)))
                {
                    editing = true;
                    text = result;
                    selectionAnchorPosition = selectionFocusPosition = to;
                    editing = false;
                }
            }
            Remember(); settle = true; // the key's own caret move with an edit is no step for the next frame's snap
        }
        bool editing;

        void Remember() { known = text; knownAnchor = selectionAnchorPosition; knownFocus = selectionFocusPosition; settle = false; }
    }
}
