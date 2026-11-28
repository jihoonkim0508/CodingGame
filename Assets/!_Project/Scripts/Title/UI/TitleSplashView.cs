using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.TitleScreen
{
    // The team logo splash's view (UI/Modules/Title/TitleSplashUI.prefab): the DF logo at the opacity it is given.
    public sealed class TitleSplashView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] Image logo;
        public CanvasGroup Group => group;
        public Image Logo => logo;
        public void Show(float alpha) { if (group) group.alpha = alpha; }
    }
}
