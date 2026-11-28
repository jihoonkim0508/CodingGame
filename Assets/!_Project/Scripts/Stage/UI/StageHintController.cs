using UnityEngine;

namespace CodingGame.StageMap
{
    // The pointer's controller (StageHintUI): over the top of the recommended island while the map is free (not Quiet) and the
    // island is in front of the camera. After the camera has moved (order 100).
    [DefaultExecutionOrder(100)]
    public sealed class StageHintController : MonoBehaviour
    {
        [SerializeField] StageHintView view;

        // The pointer is meant to show (now, not as of the last frame): an island to recommend and nothing going on.
        public bool Pointing { get { var map = StageMapController.Current; return map && map.RecommendedStage && !map.Quiet; } }

        void LateUpdate()
        {
            var map = StageMapController.Current;
            if (!map || !view) return;
            var next = map.RecommendedStage;
            var top = next ? next.VisualBounds.center + Vector3.up * next.VisualBounds.extents.y : Vector3.zero;
            if (Pointing && map.ToScreen(top).z > 0) view.Show(StageProgress.Title(next.Number), map.OnCanvas((RectTransform)view.transform, top));
            else view.Hide();
        }
    }
}
