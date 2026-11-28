using TMPro;
using UnityEngine;

namespace CodingGame.StageMap
{
    // 디버's box's view (UI/Modules/StageMap/StageGuideUI.prefab, the battle's dialogue box on its own canvas): the line it is
    // given at the opacity it is given. Speech bubble, picture, name, fonts and place are the prefab's.
    public sealed class StageGuideView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text line;

        public void Show(string text, float alpha)
        {
            if (group) group.alpha = alpha;
            if (line && line.text != text) line.text = text;
        }
    }
}
