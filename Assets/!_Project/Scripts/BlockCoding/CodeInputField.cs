using TMPro;
using UnityEngine.EventSystems;

namespace CodingGame.BlockCoding
{
    /// <summary>The Python tab's page: a field of many lines where Enter is a new line and nothing else.</summary>
    // TMP's field ends its editing on the UI's Submit action (Enter too), and that action can come a frame before the key's
    // own '\n' reaches the field: the focus went and the line break with it ("enter가 안먹어", 2026-12-02).
    public sealed class CodeInputField : TMP_InputField
    {
        public override void OnSubmit(BaseEventData eventData) { }
    }
}
