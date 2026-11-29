using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The code chips' view (UI/Modules/CodeChipUI.prefab): over each robot whose function runs, the line it stands at on a
    // dark glass chip with an edge, a ▶ and a tail pointing down at the robot. A chip is a copy of the prefab's Chip, so its
    // sprite, resting colours, font, size and padding are the prefab's; lit (1 right after the robot acts) blends its chip,
    // line and edge to the lit colours here and pops it, turned (a loop going round) lights and pops its ▶.
    public sealed class CodeChipView : MonoBehaviour
    {
        [SerializeField, Tooltip("The chips' layer (its own canvas: they move every frame)")] RectTransform layer;
        [SerializeField, Tooltip("Copied for each robot whose code runs; hidden itself")] RectTransform chip;
        [SerializeField, Tooltip("Right after the robot acts: the chip, the line and the edge")] Color litBack = new Color(.16f, .55f, .78f, .95f), litText = Color.white, litEdge = new Color(1, 1, 1, .95f);
        [SerializeField, Tooltip("The ▶ as a loop goes round or the robot acts")] Color markLit = new Color(1, .9f, .4f);
        [SerializeField, Tooltip("How much bigger a chip pops as its robot acts, and its ▶ as a loop goes round")] float pop = .16f, markPop = .5f;
        [SerializeField, Tooltip("Pixels above the robot's head, and how far the chip bobs")] float lift = 14, bob = 2;

        public sealed class Chip
        {
            internal RectTransform rect; internal Image back, mark; internal TMP_Text text; internal Outline edge; internal CanvasGroup fade;
            internal Color back0, text0, edge0, mark0; internal Vector3 scale, markScale;
            public float Width => rect.rect.width;
            public float Height => rect.rect.height;
        }

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (chip) chip.gameObject.SetActive(false);
        }

        // A new chip, hidden (null without a Chip or a layer in the prefab).
        public Chip Make()
        {
            Ready();
            if (!chip || !layer) return null;
            var rect = Instantiate(chip, layer);
            var c = new Chip
            {
                rect = rect, back = rect.GetComponent<Image>(), text = rect.GetComponentInChildren<TMP_Text>(true), edge = rect.GetComponent<Outline>(),
                fade = rect.GetComponent<CanvasGroup>(), mark = rect.Find("Run") ? rect.Find("Run").GetComponent<Image>() : null, scale = rect.localScale,
            };
            if (!c.fade) c.fade = rect.gameObject.AddComponent<CanvasGroup>();
            c.fade.blocksRaycasts = c.fade.interactable = false;
            if (c.back) c.back0 = c.back.color;
            if (c.text) c.text0 = c.text.color;
            if (c.edge) c.edge0 = c.edge.effectColor;
            if (c.mark) { c.mark0 = c.mark.color; c.markScale = c.mark.rectTransform.localScale; }
            return c;
        }
        public void ShowLine(Chip c, string line) { if (c.text) c.text.text = line; }
        // shown: its fade (0 hidden); lit and turned 0..1.
        public void Light(Chip c, float shown, float lit, float turned)
        {
            c.fade.alpha = shown;
            if (c.back) c.back.color = Color.Lerp(c.back0, litBack, lit);
            if (c.text) c.text.color = Color.Lerp(c.text0, litText, lit);
            if (c.edge) c.edge.effectColor = Color.Lerp(c.edge0, litEdge, lit);
            if (c.mark)
            {
                c.mark.color = Color.Lerp(c.mark0, markLit, Mathf.Max(turned, lit));
                c.mark.rectTransform.localScale = c.markScale * (1 + markPop * turned);
            }
            c.rect.localScale = c.scale * (1 + pop * lit * lit);
        }
        // Where a chip over a head at this screen point stands in the layer (bobbing with phase, in radians).
        public Vector2 Above(Vector2 screen, float phase)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out var head);
            return head + Vector2.up * (lift + bob * Mathf.Sin(phase));
        }
        public void Place(Chip c, Vector2 at)
        {
            c.rect.anchoredPosition = at;
            if (!c.rect.gameObject.activeSelf) c.rect.gameObject.SetActive(true);
        }
        public void Hide(Chip c) { if (c.rect.gameObject.activeSelf) c.rect.gameObject.SetActive(false); }

        // A right-pointing triangle, antialiased (saved as Resources/LearningSkins/PlayTriangle by the editor, Optimize13).
        public static Texture2D PlayTriangleTexture()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float u = (x + .5f) / 64, v = (y + .5f) / 64;
                float inside = Mathf.Min(u - .12f, (.5f - Mathf.Abs(v - .5f)) * 1.6f - (u - .12f) * .8f);
                pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(inside * 40)));
            }
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }
    }
}
