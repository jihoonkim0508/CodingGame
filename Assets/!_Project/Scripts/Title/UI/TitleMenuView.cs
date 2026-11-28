using System;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.TitleScreen
{
    // The title menu's view (UI/Modules/Title/TitleMenuUI.prefab): 게임 시작 and 게임 종료 at the opacity it is given, taking
    // clicks or not; a click raises Started or QuitChosen. Buttons, sprites, hover marks and places are the prefab's.
    public sealed class TitleMenuView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] Button start, quit;
        public CanvasGroup Group => group;
        public Button StartButton => start;
        public Button QuitButton => quit;
        public event Action Started, QuitChosen;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (start) start.onClick.AddListener(() => Started?.Invoke());
            if (quit) quit.onClick.AddListener(() => QuitChosen?.Invoke());
        }
        public void Show(float alpha) { if (group) group.alpha = alpha; }
        public void SetInteractable(bool on)
        {
            Ready();
            if (group) { group.interactable = on; group.blocksRaycasts = on; }
            if (start) start.interactable = on;
            if (quit) quit.interactable = on;
        }
    }
}
