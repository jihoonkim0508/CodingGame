using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The stage goal bar's view (UI/Modules/TargetUI.prefab): the bar at the top of the battle with the lesson's goal. It shows
    // the line it is given, as wide as the line (at least minWidth, at most the screen less sideMargin a side, past which
    // the line shrinks by its auto size), and bobs gently while shown. Position, height, colours, font and sprite are the
    // prefab's; the bob and glow are offsets from them, and hiding puts them back.
    public sealed class TargetView : MonoBehaviour
    {
        [SerializeField] RectTransform bar;
        [SerializeField] TMP_Text line;
        [SerializeField, Tooltip("Words in front of the goal")] string prefix = "목표 · ";
        [SerializeField, Tooltip("Narrowest the bar gets")] float minWidth = 360;
        [SerializeField, Tooltip("Room left at each side of the screen")] float sideMargin = 24;
        [SerializeField, Tooltip("Room added beside the line and its insets")] float padding = 32;
        [SerializeField, Tooltip("Pixels up and down, and seconds per bob")] float bobPixels = 2, bobSeconds = 3.6f;

        public RectTransform Bar => bar;
        public TMP_Text Line => line;
        public bool Shown => bar && bar.gameObject.activeSelf;
        // True in the frame the bar's width changed (a new line or another screen size).
        public bool Refitted { get; private set; }

        Image background; Vector2 home; Vector3 scale; Color colour;
        float since, fittedFor = -1; string shown;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready || !bar) return;
            ready = true;
            home = bar.anchoredPosition; scale = bar.localScale;
            background = bar.GetComponent<Image>();
            if (background) colour = background.color;
        }

        public void Show(string goal)
        {
            Ready();
            if (!bar) return;
            if (!bar.gameObject.activeSelf) { since = Time.unscaledTime; bar.gameObject.SetActive(true); }
            if (!ReferenceEquals(goal, shown)) { shown = goal; if (line) line.text = prefix + goal; fittedFor = -1; }
            Refitted = Fit();
            Animate();
        }
        public void Hide()
        {
            Ready();
            Refitted = false;
            if (!bar || !bar.gameObject.activeSelf) return;
            bar.gameObject.SetActive(false);
            bar.anchoredPosition = home; bar.localScale = scale;
            if (background) background.color = colour;
        }
        // The bar's corners in the world where it rests (its bob left out, so what is kept below it does not shake).
        public void RestingCorners(Vector3[] corners)
        {
            var at = bar.anchoredPosition; bar.anchoredPosition = home;
            bar.GetWorldCorners(corners); bar.anchoredPosition = at;
        }

        // Laid out at full width first and measured as drawn (GetPreferredValues came out a few % short of the drawn line).
        bool Fit()
        {
            float full = ((RectTransform)bar.parent).rect.width - 2 * sideMargin;
            if (full == fittedFor || !line) return false;
            fittedFor = full;
            bar.sizeDelta = new Vector2(full, bar.sizeDelta.y);
            line.ForceMeshUpdate();
            var text = line.rectTransform;
            float width = line.renderedWidth + text.offsetMin.x - text.offsetMax.x + padding;
            bar.sizeDelta = new Vector2(Mathf.Clamp(width, minWidth, full), bar.sizeDelta.y);
            return true;
        }
        // Unscaled time keeps the motion steady while the player pauses or changes the battle speed.
        void Animate()
        {
            float phase = (Time.unscaledTime - since) * (2 * Mathf.PI / bobSeconds);
            bar.anchoredPosition = home + Vector2.up * (bobPixels * Mathf.Sin(phase));
            bar.localScale = scale * (1f + .004f * (.5f + .5f * Mathf.Sin(phase + .5f)));
            if (!background) return;
            float glow = .5f + .5f * Mathf.Sin(phase - .7f);
            background.color = new Color(colour.r + .015f * glow, colour.g + .025f * glow, colour.b + .03f * glow, colour.a);
        }
    }
}
