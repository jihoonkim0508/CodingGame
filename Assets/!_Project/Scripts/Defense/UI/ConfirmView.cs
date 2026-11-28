using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The start check's view (UI/Modules/ConfirmUI.prefab): a shade over the battle (its own canvas, sorting order 90, so it
    // catches every click) with a paper card: a title, what is left over, the question and 예 / 아니요. It shows the lines it
    // is given and raises the two buttons' clicks; layout, colours, fonts and sprites are the prefab's.
    public sealed class ConfirmView : MonoBehaviour
    {
        [SerializeField, Tooltip("The shade and card, shown while asking")] GameObject dialog;
        [SerializeField] TMP_Text body;
        [SerializeField] Button yes, no;

        public event Action YesClicked, NoClicked;
        public bool IsOpen => dialog && dialog.activeSelf;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (yes) yes.onClick.AddListener(() => YesClicked?.Invoke());
            if (no) no.onClick.AddListener(() => NoClicked?.Invoke());
        }
        public void Show(string lines)
        {
            Ready();
            if (body) body.text = lines;
            if (dialog) dialog.SetActive(true);
        }
        public void Hide() { if (dialog) dialog.SetActive(false); }
    }
}
