using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The start check's view (UI/Modules/ConfirmUI.prefab): a shade over the battle (its own canvas, sorting order 90, so it
    // catches every click) with a paper card: a title, what is left over, the question and 예 / 아니요. It shows the lines it
    // is given and raises the two buttons' clicks; layout, colours, fonts and sprites are the prefab's. 웨이브 재시작's check
    // uses the same card with its own title, question and button words (2026-12-05, '웨이브 재시작 누르면 팝업으로 공격 준비
    // 상태부터 다시 됩니다는 느낌으로 작성해줘'); the start check keeps the prefab's.
    public sealed class ConfirmView : MonoBehaviour
    {
        [SerializeField, Tooltip("The shade and card, shown while asking")] GameObject dialog;
        [SerializeField] TMP_Text body;
        [SerializeField] Button yes, no;
        [SerializeField, Tooltip("The words a check may change: the title, the question and the two buttons' labels")] TMP_Text title, question, yesLabel, noLabel;

        public event Action YesClicked, NoClicked;
        public bool IsOpen => dialog && dialog.activeSelf;

        string[] prefabWords; // title, question, 예, 아니요 as the prefab has them: the start check's
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            prefabWords = new[] { title, question, yesLabel, noLabel }.Select(t => t ? t.text : null).ToArray();
            if (yes) yes.onClick.AddListener(() => YesClicked?.Invoke());
            if (no) no.onClick.AddListener(() => NoClicked?.Invoke());
        }
        public void Show(string lines) => Show(null, lines, null, null, null);
        // A null word keeps the prefab's.
        public void Show(string heading, string lines, string ask, string yesText, string noText)
        {
            Ready();
            Say(title, heading, 0); Say(question, ask, 1); Say(yesLabel, yesText, 2); Say(noLabel, noText, 3);
            if (body) body.text = lines;
            if (dialog) dialog.SetActive(true);
        }
        void Say(TMP_Text label, string text, int word) { if (label) label.text = text ?? prefabWords[word]; }
        public void Hide() { if (dialog) dialog.SetActive(false); }
    }
}
