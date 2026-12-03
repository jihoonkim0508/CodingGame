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
            view.Chosen += (level, blockCoding) =>
            {
                StageProgress.SetExperience(level, blockCoding);
                view.Show(false);
                var next = then; then = null; next?.Invoke();
            };
        }

        public void Ask(Action next) { then = next; view.Show(true); }
    }
}
