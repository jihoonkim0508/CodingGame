using UnityEngine;

namespace CodingGame.TitleScreen
{
    // The title menu's controller (TitleMenuUI): 게임 시작 goes to the stage map (after 디버's coding-experience question when
    // no answer is kept yet, TitleExperienceUI), 게임 종료 quits, and a click locks the menu so nothing is pressed twice on the
    // way out. The menu opens to clicks when the title's intro ends (TitlePresentation).
    public sealed class TitleMenuController : MonoBehaviour
    {
        [SerializeField] TitleMenuView view;
        [SerializeField, Tooltip("The scene's TitleExperienceUI (optional: without it the game starts at once)")] TitleExperienceController experience;
        void Awake()
        {
            if (!view) return;
            view.Started += () =>
            {
                view.SetInteractable(false);
                if (experience && experience.Needed) { view.Show(0); experience.Ask(() => GameFlow.LoadScene(GameFlow.StageScene)); }
                else GameFlow.LoadScene(GameFlow.StageScene);
            };
            view.QuitChosen += () => { view.SetInteractable(false); GameFlow.QuitGame(); };
        }
    }
}
