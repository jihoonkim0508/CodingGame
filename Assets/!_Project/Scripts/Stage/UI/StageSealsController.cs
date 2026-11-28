using UnityEngine;

namespace CodingGame.StageMap
{
    // The seal's controller (StageSealsUI): in the unlock cinematic, while it shows the island just cleared and that island is
    // nearly purified (its art past purifiedAt), the "컴파일 성공" seal; never once a stage is chosen.
    [DefaultExecutionOrder(100)]
    public sealed class StageSealsController : MonoBehaviour
    {
        [SerializeField] StageSealsView view;
        [SerializeField, Range(0, 1)] float purifiedAt = .88f;

        void LateUpdate()
        {
            var map = StageMapController.Current;
            if (!map || !view) return;
            bool shown = false;
            for (int i = 0; i < map.Nodes.Length; i++)
            {
                var node = map.Nodes[i]; var island = map.Islands[i];
                shown |= node == map.Spotlight && node.State == StageState.Cleared && (!island || island.Purification > purifiedAt);
            }
            view.Show(shown && map.IsUnlocking && !map.Entering);
        }
    }
}
