using System;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.TitleScreen
{
    // The coding-experience question's view (UI/Modules/Title/TitleExperienceUI.prefab): 디버's card (the hint gate's look)
    // with the four levels and the 블록코딩 해봤어요 toggle. A level's button raises Chosen with the toggle as it is.
    public sealed class TitleExperienceView : MonoBehaviour
    {
        [SerializeField, Tooltip("The backdrop and the card, shown while asking")] GameObject panel;
        [SerializeField, Tooltip("0단계 to 3단계, in order")] Button[] levels = Array.Empty<Button>();
        [SerializeField] Toggle blockCoding;
        public event Action<int, bool> Chosen;
        public bool IsShowing => panel && panel.activeSelf;
        public Button Level(int level) => levels[level];
        public Toggle BlockCoding => blockCoding;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                levels[i].onClick.AddListener(() => Chosen?.Invoke(level, blockCoding && blockCoding.isOn));
            }
        }
        public void Show(bool shown)
        {
            Ready();
            if (shown && blockCoding) blockCoding.isOn = false;
            if (panel) panel.SetActive(shown);
        }
    }
}
