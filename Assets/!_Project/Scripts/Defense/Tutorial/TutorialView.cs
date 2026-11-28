using UnityEngine;

namespace CodingGame.Defense
{
    // The tutorial's view (UI/Modules/TutorialUI.prefab, under the scene's TutorialOverlay canvas, order 80): 디버's dialogue
    // box, the spotlight that greys the screen around what a line points at (its arrow and drag-path pointer inside; the
    // input bridge draws the spotlight) and the system alert (the opening warning banner and cards). Each part shows
    // itself; the screen's controller, TutorialDirector, drives them through this. Layout, colours, fonts and sprites are
    // the prefab's.
    public sealed class TutorialView : MonoBehaviour
    {
        [SerializeField] TutorialDialogueView dialogue;
        [SerializeField] TutorialPointer pointer;
        [SerializeField] TutorialSystemAlert alert;
        public TutorialDialogueView Dialogue => dialogue;
        public TutorialPointer Pointer => pointer;
        public TutorialSystemAlert Alert => alert;
    }
}
