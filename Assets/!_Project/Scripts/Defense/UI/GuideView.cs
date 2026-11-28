using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // 디버's corner beside the result card (UI/Modules/GuideUI.prefab): his face over a speech card with one line. It shows
    // the line and face it is given, fades with the result card and moves with it (offsets from the prefab's place); layout,
    // colours, fonts and sprites are the prefab's.
    public sealed class GuideView : MonoBehaviour
    {
        [SerializeField] RectTransform corner;
        [SerializeField, Tooltip("On the corner: it fades in with the result card")] CanvasGroup fade;
        [SerializeField] Image face;
        [SerializeField] TMP_Text line;
        [SerializeField] Sprite art, artSurprised;

        Vector2 rest; bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (corner) rest = corner.anchoredPosition;
        }
        public void Show(bool shown) { if (corner) corner.gameObject.SetActive(shown); }
        public void Say(bool surprised, string text)
        {
            if (face) { face.sprite = surprised ? artSurprised : art; face.enabled = face.sprite; }
            if (line) line.text = text;
        }
        // Where the result card is now against where it rests, and how far it has faded in.
        public void Follow(Vector2 offset, float alpha)
        {
            Ready();
            if (corner) corner.anchoredPosition = rest + offset;
            if (fade) fade.alpha = alpha;
        }
    }
}
