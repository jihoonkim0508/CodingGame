using UnityEngine;

namespace CodingGame.TitleScreen
{
    // The battlefield illustration's view (UI/Modules/Title/TitleBattlefieldUI.prefab): the city, the two armies in depth
    // layers, smoke, embers and shots. It fades in, plays the armies' entrance at the time it is given (each layer's own
    // timing, TitleEntranceLayer), sways them gently afterwards, and covers the screen whatever its shape.
    public sealed class TitleBattlefieldView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField, Tooltip("The 1920x1080 illustration, scaled to cover the screen")] RectTransform area;
        [SerializeField, Tooltip("Without entrance layers: the two armies slide in from the sides")] RectTransform friendly, enemy;
        [SerializeField, Tooltip("Rear, middle and front layers enter in overlapping beats")] TitleEntranceLayer[] layers = new TitleEntranceLayer[0];
        [SerializeField] TitleAtmosphere embers;
        public CanvasGroup Group => group;
        public RectTransform Area => area;
        public TitleEntranceLayer[] Layers => layers;

        // When the last layer is in place (at least the given seconds).
        public float EntranceEnd(float atLeast)
        {
            foreach (var layer in layers) if (layer) atLeast = Mathf.Max(atLeast, layer.EndTime);
            return atLeast;
        }
        public void Show(float alpha) { if (group) group.alpha = alpha; }

        // seconds: since the first army began entering (negative before); progress: the plain slide's share, without layers.
        public void Enter(float seconds, float progress)
        {
            if (layers.Length > 0)
            {
                if (friendly) friendly.anchoredPosition = Vector2.zero;
                if (enemy) enemy.anchoredPosition = Vector2.zero;
                foreach (var layer in layers) if (layer) layer.Evaluate(seconds);
            }
            else
            {
                if (friendly) friendly.anchoredPosition = new Vector2(Mathf.Lerp(-1000, 0, progress), 0);
                if (enemy) enemy.anchoredPosition = new Vector2(Mathf.Lerp(1000, 0, progress), 0);
            }
            if (embers) embers.MotionTime = Mathf.Max(0, seconds);
        }

        // After the entrance: each layer bobs by up to pixels (its own weight and phase).
        public void Idle(float entranceEnd, float seconds, float pixels)
        {
            if (layers.Length > 0) { foreach (var layer in layers) if (layer) layer.Evaluate(entranceEnd, seconds, pixels); }
            else
            {
                if (friendly) friendly.anchoredPosition = new Vector2(0, Mathf.Sin(seconds * .62f) * pixels);
                if (enemy) enemy.anchoredPosition = new Vector2(0, Mathf.Sin(seconds * .57f + 1.2f) * pixels);
            }
        }

        // Scaled to cover a screen of this size (in canvas units) with a hair to spare.
        public void Fit(Vector2 size)
        {
            if (!area || size == fitted) return;
            fitted = size;
            area.localScale = Vector3.one * (Mathf.Max(size.x / 1920f, size.y / 1080f) * 1.012f);
        }
        Vector2 fitted;
    }
}
