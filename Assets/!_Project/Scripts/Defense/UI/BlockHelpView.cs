using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The block guide's view (UI/Modules/BlockHelpUI.prefab, under the scene's BlockHelpCanvas): a window with the list of
    // blocks on the left and the chosen block's name, description and example on the right. It shows what its controller
    // (DefenseBlockHelp) gives it, a list button in its block's category colour when chosen and darker otherwise, and raises
    // 닫기's click; layout, colours, fonts and sprites are the prefab's.
    public sealed class BlockHelpView : MonoBehaviour
    {
        [SerializeField, Tooltip("The window, shown while open")] GameObject window;
        [SerializeField] Button close;
        [SerializeField] TMP_Text title, description, example;
        [SerializeField] ScrollRect list;
        [SerializeField, Tooltip("A list button not chosen: its category colour this far toward the dark")] Color dark = new Color(.1f, .14f, .2f);
        [SerializeField, Range(0, 1)] float darken = .6f;

        public event Action CloseClicked;
        public bool IsOpen => window && window.activeSelf;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (example) example.richText = false;
        }
        public void Show(bool shown) { Ready(); if (window) window.SetActive(shown); }
        public void Describe(string name, string text, string code)
        {
            if (title) title.text = name;
            if (description) description.text = text;
            if (example) example.text = code;
        }
        public void Mark(Button button, Color category, bool chosen) { if (button && button.targetGraphic) button.targetGraphic.color = chosen ? category : Color.Lerp(category, dark, darken); }
        // The list back at its top (after the window opens with its buttons for the blocks the player has).
        public void ToTop() { if (!list) return; Canvas.ForceUpdateCanvases(); list.verticalNormalizedPosition = 1; }
    }
}
