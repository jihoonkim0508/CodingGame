using System;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The inventory's view (UI/Modules/InventoryUI.prefab): a window over the battle with a card per robot kind (in the battle's
    // robot order) and a label per block. It shows what its controller (DefenseInventoryUI) gives it, a block's label in one
    // colour while the player has the block and another while not, and raises the cards' and 닫기's clicks; layout, colours,
    // fonts and sprites are the prefab's.
    public sealed class InventoryView : MonoBehaviour
    {
        [Serializable] public struct BlockSlot { public BlockKind kind; public TMP_Text label; }
        [SerializeField, Tooltip("The window, shown while open")] GameObject window;
        [SerializeField] Button close;
        [SerializeField, Tooltip("A card per robot kind, in the battle's robot order")] Button[] robotButtons = Array.Empty<Button>();
        [SerializeField] TMP_Text[] robotLabels = Array.Empty<TMP_Text>();
        [SerializeField, Tooltip("A label per block the player can own")] BlockSlot[] blockSlots = Array.Empty<BlockSlot>();
        [SerializeField, Tooltip("A block's label while the player has it, and while not")] Color owned = new Color(.81f, .87f, .91f), missing = new Color(.49f, .58f, .64f);

        public event Action<int> RobotChosen; // a robot kind's index
        public event Action CloseClicked;
        public bool IsOpen => window && window.activeSelf;
        public Button[] RobotButtons => robotButtons;
        public TMP_Text[] RobotLabels => robotLabels;
        public BlockSlot[] BlockSlots => blockSlots;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => CloseClicked?.Invoke());
            for (int i = 0; i < robotButtons.Length; i++) { int index = i; if (robotButtons[i]) robotButtons[i].onClick.AddListener(() => RobotChosen?.Invoke(index)); }
        }
        public void Show(bool shown) { Ready(); if (window) window.SetActive(shown); }
        public void SetBlock(int slot, string text, bool has)
        {
            var label = blockSlots[slot].label;
            if (!label) return;
            label.text = text; label.color = has ? owned : missing;
        }
    }
}
