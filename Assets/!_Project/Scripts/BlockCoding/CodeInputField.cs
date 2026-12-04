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
    public sealed class CodeInputField : TMP_InputField
    {
        public override void OnSubmit(BaseEventData eventData) { }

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
            onValueChanged.RemoveListener(Edited); onValueChanged.AddListener(Edited); // before the panel's own listener (added later)
            Remember();
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            // TMP counts any two clicks within its delay: one before the focus went elsewhere, or far from this one, was one too.
            bool again = isFocused && Time.unscaledTime - clickTime < DoubleClickTime && (eventData.position - clickAt).sqrMagnitude <= DoubleClickPixels * DoubleClickPixels;
            TmpClickTime?.SetValue(this, again ? Time.unscaledTime : float.NegativeInfinity);
            clickTime = Time.unscaledTime; clickAt = eventData.position;
            base.OnPointerDown(eventData);
            SnapTo(0, 0);
        }
        public override void OnDeselect(BaseEventData eventData) { clickTime = float.NegativeInfinity; base.OnDeselect(eventData); }
        public override void OnDrag(PointerEventData eventData) { base.OnDrag(eventData); SnapTo(0, 0); }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            // The keys moved the caret: a step of one lands on the next stop that way, a longer jump (up, down, Home, Ctrl+A) on the nearest.
            if (text == known && !settle && (selectionAnchorPosition != knownAnchor || selectionFocusPosition != knownFocus))
                SnapTo(Step(selectionAnchorPosition - knownAnchor), Step(selectionFocusPosition - knownFocus));
            Remember();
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
            Remember();
        }

        // Backspace or Delete that took one blank inside the leading blanks takes the whole indent.
        void Edited(string now)
        {
            if (editing) return;
            int at = knownFocus, caret = selectionFocusPosition;
            if (known != null && knownAnchor == knownFocus && now.Length == known.Length - 1)
            {
                bool backspace = at > 0 && caret == at - 1 && known.Remove(at - 1, 1) == now, delete = at < known.Length && caret == at && known.Remove(at, 1) == now;
                if ((backspace || delete) && CodeTyping.IndentDelete(known, at, backspace, out string result, out int to))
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

        // A paste going in: TMP hands the clipboard to the panel's check one character at a time, and the panel puts those in as
        // they are. The field's own Ctrl+V event says it is a paste, not the keyboard now: a repeat of Ctrl+V held that the field
        // takes once the keys are up is still a paste ("ctrl V 꾹 눌렀다가 땐 순간 ... 줄이 이상하게 바뀌어", 2026-12-04).
        public bool Pasting { get; private set; }
        protected override void Append(string input)
        {
            Pasting = true;
            try { base.Append(input); }
            finally { Pasting = false; }
        }
    }
}
