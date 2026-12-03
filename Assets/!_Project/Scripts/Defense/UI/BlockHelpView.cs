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
        [SerializeField, Tooltip("사용 예제: it and the example's box follow right under the description")] RectTransform exampleTitle;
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
            FollowDescription();
        }
        // 사용 예제 and its box right under the description's last line: anchored at the area's bottom they left a large gap
        // under a short description (2026-12-03). The box keeps the prefab's gap under the title.
        const float ExampleGap = 16;
        float boxGap = float.NaN;
        void FollowDescription()
        {
            if (!description || !example || !exampleTitle) return;
            var box = (RectTransform)example.transform.parent; var area = (RectTransform)exampleTitle.parent;
            if (float.IsNaN(boxGap)) boxGap = exampleTitle.offsetMin.y + exampleTitle.anchorMin.y * area.rect.height - box.offsetMax.y - box.anchorMax.y * area.rect.height;
            description.ForceMeshUpdate(true);
            float top = area.InverseTransformPoint(description.rectTransform.TransformPoint(new Vector3(0, description.textBounds.min.y))).y - area.rect.yMax - ExampleGap;
            float titleHeight = exampleTitle.rect.height, boxTop = top - titleHeight - boxGap;
            // The box fits its code with the same room on all four sides (2026-12-03, '4방면 똑같이'), at most down to the area's bottom.
            var code = example.rectTransform; float pad = code.offsetMin.x; // the prefab's room left of the code, used on every side
            float fit = example.GetPreferredValues(example.text, box.rect.width - 2 * pad, 0).y + 2 * pad;
            TopAt(exampleTitle, top, titleHeight); TopAt(box, boxTop, Mathf.Min(Mathf.Ceil(fit), area.rect.height + boxTop - ExampleGap));
        }
        static void TopAt(RectTransform r, float top, float height)
        {
            r.anchorMin = new Vector2(r.anchorMin.x, 1); r.anchorMax = new Vector2(r.anchorMax.x, 1); r.pivot = new Vector2(r.pivot.x, 1);
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, top); r.sizeDelta = new Vector2(r.sizeDelta.x, height);
        }
        public void Mark(Button button, Color category, bool chosen) { if (button && button.targetGraphic) button.targetGraphic.color = chosen ? category : Color.Lerp(category, dark, darken); }
        // The list back at its top (after the window opens with its buttons for the blocks the player has).
        public void ToTop() { if (!list) return; Canvas.ForceUpdateCanvases(); list.verticalNormalizedPosition = 1; }
    }
}
