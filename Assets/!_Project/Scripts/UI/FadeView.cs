using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.UI
{
    // The scene change's fade (UI/Modules/Common/Resources/FadeUI.prefab): a full-screen cover in the prefab's colour. GameFlow
    // makes it before the first scene loads, on its own top canvas, and fades its alpha over Seconds between Title, Stage and
    // Defense. Switched off in the prefab, scenes change without it.
    public sealed class FadeView : MonoBehaviour
    {
        [SerializeField] Image cover;
        [SerializeField, Tooltip("Seconds a fade to or from the cover takes")] float seconds = .35f;

        public float Seconds => seconds;
        public float Alpha => cover && cover.gameObject.activeSelf ? cover.color.a : 0;

        // alpha: of the prefab's colour, 0..1; block: the cover takes clicks.
        public void Show(float alpha, bool block)
        {
            if (!cover) return;
            if (!cover.gameObject.activeSelf) cover.gameObject.SetActive(true);
            var colour = cover.color; colour.a = alpha; cover.color = colour;
            cover.raycastTarget = block;
        }
        public void Hide() { if (cover) cover.gameObject.SetActive(false); }
    }
}
