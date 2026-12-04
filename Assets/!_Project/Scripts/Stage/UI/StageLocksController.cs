using UnityEngine;

namespace CodingGame.StageMap
{
    // The lock badges' controller (StageLocksUI): a badge over each locked island (and one opening), centred across on what
    // the player sees locked, the island and its barrier; none once a stage is chosen, and in the unlock cinematic only on the
    // island it shows. After the camera has moved (order 100).
    [DefaultExecutionOrder(100)]
    public sealed class StageLocksController : MonoBehaviour
    {
        [SerializeField] StageLocksView view;
        [SerializeField, Tooltip("Height on the island, from its middle, as a share of its half height")] float height = .3f;

        void LateUpdate()
        {
            var map = StageMapController.Current;
            if (!map || !view) return;
            var area = (RectTransform)view.transform;
            foreach (var node in map.Nodes)
            {
                var lockVisual = node.LockVisual;
                bool shown = !map.Entering && (node.State == StageState.Locked || lockVisual.IsLocked || lockVisual.IsReleasing)
                    && (!map.IsUnlocking || node == map.Spotlight);
                Vector2 at = default; // a hidden badge is not placed
                if (shown)
                {
                    var bounds = node.VisualBounds;
                    at = map.OnCanvas(area, bounds.center + Vector3.up * bounds.extents.y * height);
                    // In perspective the barrier shows more on the side away from the camera: across, the middle of both as drawn.
                    if (lockVisual.WallBounds is Bounds wall) { var both = bounds; both.Encapsulate(wall); at.x = MiddleX(map, area, both); }
                }
                view.Show(node.Number, shown, at, lockVisual.ReleaseProgress, lockVisual.Rejection, lockVisual.IsReleasing, map.IsUnlocking && node == map.Spotlight);
            }
        }

        static float MiddleX(StageMapController map, RectTransform area, Bounds b)
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                float x = map.OnCanvas(area, b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))).x;
                min = Mathf.Min(min, x); max = Mathf.Max(max, x);
            }
            return (min + max) / 2;
        }
    }
}
