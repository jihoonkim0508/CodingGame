using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // On a scroll list's bottom fade and down cue (the reward window): shown while the list reaches further down than the
    // viewport shows, gone once it is scrolled to the end or fits whole.
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ScrollMoreHint : MonoBehaviour
    {
        [SerializeField] ScrollRect scroll;
        [SerializeField, Tooltip("Pixels left to scroll under which the list counts as at its end")] float endSlack = 6;
        [SerializeField] float fadeSeconds = .15f;
        CanvasGroup group;

        void Awake() => group = GetComponent<CanvasGroup>();

        void Update()
        {
            if (!scroll || !scroll.content || !scroll.viewport) return;
            float hidden = scroll.content.rect.height - scroll.viewport.rect.height; // what the viewport does not show
            bool more = hidden > endSlack && scroll.verticalNormalizedPosition * hidden > endSlack;
            group.alpha = Mathf.MoveTowards(group.alpha, more ? 1 : 0, Time.unscaledDeltaTime / fadeSeconds);
        }
    }
}
