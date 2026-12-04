using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.BlockCoding
{
    /// <summary>A text field whose Ctrl+V pastes once a press: the code editor's name fields, the blocks' value fields, the Python page.</summary>
    // TMP pastes on its own Ctrl+V key event, and the system sends that event again and again while the keys are held; a slow
    // frame hands the field those repeats even after the keys went up. A paste goes in only when a key went down since the last
    // one, so Ctrl+V held pastes once, as it is ("ctrl V 꾹 누르면 계속 붙여넣기가 돼 이거 빼라고 했어", 2026-12-05).
    public class PasteOnceInputField : TMP_InputField
    {
        protected override void OnEnable() { base.OnEnable(); Listen(); }

        // TMP's Append(string) is its paste, or the IME's syllable committed (on leaving the field, or CodeInputField's click):
        // that one always goes in.
        protected override void Append(string input)
        {
            if (!committing && !TakePress()) return;
            base.Append(input);
        }
        public override void OnDeselect(BaseEventData eventData)
        {
            committing = true;
            try { base.OnDeselect(eventData); }
            finally { committing = false; }
        }
        // Puts in the IME's syllable, no paste.
        protected void Commit(string syllable)
        {
            committing = true;
            try { Append(syllable); }
            finally { committing = false; }
        }
        bool committing;

        // Keys gone down on any keyboard, counted as the Input System takes them: before the frame's key events reach the field, and
        // a press let go within the frame too. pasted: the count at the last paste. Any key rather than V: the Input System names a
        // key by its place, the field's Ctrl+V by the layout's letter; and a held key's repeats stop once another key goes down.
        static int presses, pasted;
        static void Listen() { InputSystem.onEvent -= Count; InputSystem.onEvent += Count; }
        static void Count(InputEventPtr e, InputDevice device) { if (device is Keyboard && e.GetFirstButtonPressOrNull(.5f) != null) presses++; }
        static bool TakePress()
        {
            if (Keyboard.current == null) return true; // no keyboard the Input System sees: as TMP pastes
            if (pasted == presses) return false;
            pasted = presses;
            return true;
        }
    }
}
