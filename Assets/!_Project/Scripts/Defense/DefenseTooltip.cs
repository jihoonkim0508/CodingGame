using UnityEngine;

namespace CodingGame.Defense
{
    // The hover card's controller, on the TooltipUI module in Defense.unity (UI.unity holds one, for editing). DefenseHoverInfo
    // (the deck's, the next-wave panel's and the inventory's cards) shows it above the card the pointer rests on, or to its
    // right, kept on screen. Switched off, nothing shows.
    public sealed class DefenseTooltip : MonoBehaviour
    {
        [SerializeField] TooltipView view;
        void Awake() { if (view) view.Hide(); }
        public void Show(string heading, string detail, RectTransform anchor, bool rightOfAnchor)
        {
            if (!view || !view.Panel || !anchor || !isActiveAndEnabled) return;
            var panel = view.Panel; var area = (RectTransform)panel.parent;
            view.Show(heading, detail);
            var edge = anchor.TransformPoint(new Vector3(rightOfAnchor ? anchor.rect.xMax : anchor.rect.center.x, anchor.rect.yMax, 0));
            Vector2 point = area.InverseTransformPoint(edge);
            var bounds = area.rect; float gap = view.Gap;
            point += rightOfAnchor ? new Vector2(gap, -panel.rect.height) : new Vector2(-panel.rect.width * .5f, gap);
            point.x = Mathf.Clamp(point.x, bounds.xMin + gap, bounds.xMax - panel.rect.width - gap);
            point.y = Mathf.Clamp(point.y, bounds.yMin + gap, bounds.yMax - panel.rect.height - gap);
            panel.anchoredPosition = point;
        }
        public void Hide() { if (view) view.Hide(); }
    }
}
