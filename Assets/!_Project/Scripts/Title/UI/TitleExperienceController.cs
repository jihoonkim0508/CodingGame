using System;
using CodingGame.StageMap;
using UnityEngine;

namespace CodingGame.TitleScreen
{
    // The coding-experience question's controller (TitleExperienceUI): after 게임 시작, while no answer is kept (a new launch,
    // or the progress reset), 디버 asks; the answer goes with the progress (StageProgress.SetExperience) and the game goes on.
    public sealed class TitleExperienceController : MonoBehaviour
    {
        [SerializeField] TitleExperienceView view;
        Action then;
        public bool Needed => view && StageProgress.Experience < 0;

        void Awake()
        {
            if (!view) return;
            view.Show(false);
            view.Chosen += level =>
            {
                StageProgress.SetExperience(level);
                view.Show(false);
                var next = then; then = null; next?.Invoke();
            };
        }

        // current: the card picked as it opens (the Esc menu's 레벨 재선택 shows the level in use); -1 none.
        public void Ask(Action next, int current = -1) { then = next; view.Show(true, current); }
        public void Cancel() { then = null; if (view) view.Show(false); }
    }
}
