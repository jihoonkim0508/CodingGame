using System.Linq;
using UnityEngine;

namespace CodingGame.StageMap
{
    // The island cards' controller (StageCardsUI): each card hangs under its island and shows its state and best stars; the
    // cards step aside while the map is busy (Quiet), and a click on one enters its island. After the camera has moved (order 100).
    [DefaultExecutionOrder(100)]
    public sealed class StageCardsController : MonoBehaviour
    {
        [SerializeField] StageCardsView view;
        [SerializeField, Tooltip("Where under its island a card hangs (from the island, in the world)")] Vector3 islandOffset = new Vector3(0, -.8f, -3.1f);
        [SerializeField, Tooltip("Then this far on the screen")] Vector2 screenOffset = new Vector2(0, 18);

        int shown = -1, shownStars = -1;
        void Awake() { if (view) view.Chosen += Choose; }
        static void Choose(int stage)
        {
            var map = StageMapController.Current;
            var node = map ? map.Nodes.FirstOrDefault(n => n.Number == stage) : null;
            if (node) map.Enter(node);
        }

        void LateUpdate()
        {
            var map = StageMapController.Current;
            if (!map || !view) return;
            // Each card's best stars too (2026-12-03, '스테이지 선택에서 별 몇 개 획득했는지 뜨면 좋을 거 같아'): a clear comes back
            // with the map's scene, which refreshes it anyway, but a better record (StageProgress.RecordStars) or a reset shows
            // whenever it happens. Two bits a stage, one number for all.
            int stars = 0;
            foreach (var node in map.Nodes) stars = stars << 2 | StageProgress.BestStars(node.Number);
            bool refresh = shown != map.Version || shownStars != stars; shown = map.Version; shownStars = stars;
            var area = (RectTransform)view.transform;
            // The cards stand on one line: each under its island across, all as low as the lowest one's spot (2026-12-03).
            float line = float.MaxValue;
            foreach (var node in map.Nodes) line = Mathf.Min(line, map.OnCanvas(area, node.transform.position + islandOffset).y);
            foreach (var node in map.Nodes)
            {
                if (refresh) view.Show(node.Number, node.State, node.Number - 1, StageProgress.BestStars(node.Number));
                view.Place(node.Number, new Vector2(map.OnCanvas(area, node.transform.position + islandOffset).x, line) + screenOffset, !map.Quiet);
            }
        }
    }
}
