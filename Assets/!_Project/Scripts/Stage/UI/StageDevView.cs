using UnityEngine;

namespace CodingGame.StageMap
{
    // The developer keys line's view (UI/Modules/StageMap/StageDevUI.prefab): "DEV Z: 임시 클리어 Q: 초기화" by the corner's
    // Dev mark, shown or not; its words, place and look are the prefab's.
    public sealed class StageDevView : MonoBehaviour
    {
        [SerializeField] GameObject line;
        public void Show(bool shown) { if (line) line.SetActive(shown); }
    }
}
