using UnityEngine;

namespace CodingGame.StageMap
{
    // The "컴파일 성공" seal's view (UI/Modules/StageMap/StageSealsUI.prefab): the seal where the prefab puts it. When shown it
    // fades in over fadeSeconds with a small springy bounce, at spotlightScale (it only shows in the unlock cinematic).
    public sealed class StageSealsView : MonoBehaviour
    {
        [SerializeField] RectTransform seal;
        [SerializeField] CanvasGroup group;
        [SerializeField] float fadeSeconds = .3f, spotlightScale = 1.25f;

        float shownAt; Vector3 scale; bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready || !seal) return;
            ready = true; scale = seal.localScale;
        }

        public void Show(bool shown)
        {
            Ready();
            if (!seal) return;
            if (shown && !seal.gameObject.activeSelf) shownAt = GameClock.Now;
            seal.gameObject.SetActive(shown);
            if (!shown) return;
            float age = Mathf.Max(0, GameClock.Now - shownAt);
            if (group) group.alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / fadeSeconds));
            seal.localScale = scale * (spotlightScale * (1 + .13f * Mathf.Exp(-age * 7) * Mathf.Sin(age * 15)));
        }
    }
}
