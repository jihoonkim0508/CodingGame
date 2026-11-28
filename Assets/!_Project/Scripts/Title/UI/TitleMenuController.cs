using UnityEngine;

namespace CodingGame.TitleScreen
{
    // The title menu's controller (TitleMenuUI): 게임 시작 goes to the stage map, 게임 종료 quits, and a click locks the menu so
    // nothing is pressed twice on the way out. The menu opens to clicks when the title's intro ends (TitlePresentation).
    public sealed class TitleMenuController : MonoBehaviour
    {
        [SerializeField] TitleMenuView view;
        void Awake()
        {
            if (!view) return;
            view.Started += () => { view.SetInteractable(false); GameFlow.LoadScene(GameFlow.StageScene); };
            view.QuitChosen += () => { view.SetInteractable(false); GameFlow.QuitGame(); };
        }
    }
}
