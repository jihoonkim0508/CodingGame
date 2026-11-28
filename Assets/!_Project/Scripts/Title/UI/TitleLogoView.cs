using UnityEngine;

namespace CodingGame.TitleScreen
{
    // The game logo's view (UI/Modules/Title/TitleLogoUI.prefab): it fades in rising rise px into the place the prefab gives it
    // and growing from fromScale to its own size.
    public sealed class TitleLogoView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform logo;
        [SerializeField] float rise = 20, fromScale = .975f;
        public CanvasGroup Group => group;
        public RectTransform Logo => logo;

        Vector2 home; Vector3 scale; bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready || !logo) return;
            ready = true; home = logo.anchoredPosition; scale = logo.localScale;
        }
        public void Show(float alpha)
        {
            Ready();
            if (group) group.alpha = alpha;
            if (!logo) return;
            logo.anchoredPosition = home + new Vector2(0, (alpha - 1) * rise);
            logo.localScale = scale * Mathf.Lerp(fromScale, 1, alpha);
        }
    }
}
