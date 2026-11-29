using TMPro;
using UnityEngine;

namespace CodingGame.Defense
{
    // The hover card's view (UI/Modules/TooltipUI.prefab): a robot's or an enemy's name and description beside the card the
    // pointer rests on. Its width, colours, fonts and sprite are the prefab's; it grows taller for a longer description, and its
    // controller (DefenseTooltip) places it.
    public sealed class TooltipView : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [SerializeField] TMP_Text title, description;
        [SerializeField, Tooltip("Shortest the card gets")] float minHeight = 112;
        [SerializeField, Tooltip("Height beside the description's lines: the title and the margins")] float chrome = 82;
        [SerializeField, Tooltip("Gap from the hovered card, and from the screen's edges")] float gap = 12;

        public RectTransform Panel => panel;
        public float Gap => gap;

        public void Show(string heading, string detail)
        {
            if (!panel) return;
            if (title) title.text = heading;
            if (description) description.text = detail;
            panel.gameObject.SetActive(true);
            float lines = description ? description.GetPreferredValues(detail, description.rectTransform.rect.width, 0).y : 0;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(minHeight, lines + chrome));
        }
        public void Hide() { if (panel) panel.gameObject.SetActive(false); }
    }
}
