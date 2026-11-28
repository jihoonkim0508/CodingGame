using UnityEngine;

namespace CodingGame.TitleScreen
{
    // The skip hint's view (UI/Modules/Title/TitleSkipUI.prefab): its line at the opacity it is given.
    public sealed class TitleSkipView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        public CanvasGroup Group => group;
        public void Show(float alpha) { if (group) group.alpha = alpha; }
    }
}
