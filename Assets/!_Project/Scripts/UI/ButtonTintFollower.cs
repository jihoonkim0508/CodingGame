using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.UI
{
    // A button's other picture (an arrow, an icon) dims and brightens with it: a ColorTint transition fades only the button's
    // target graphic, so 전투 시작's arrow stayed bright on the pressed or switched-off button (2026-12-02, '버튼 누를때 화살표
    // 색이 같이 안 변하는 거 같은데 비슷하게 어둡게 해서 눌리는 느낌을 살려줘'). It copies the target's faded tint every frame.
    [RequireComponent(typeof(Graphic))]
    public sealed class ButtonTintFollower : MonoBehaviour
    {
        Selectable source;
        Graphic self;
        public static void Follow(Graphic graphic, Selectable button)
        {
            if (!graphic || !button) return;
            var follower = graphic.GetComponent<ButtonTintFollower>();
            if (!follower) follower = graphic.gameObject.AddComponent<ButtonTintFollower>();
            follower.source = button; follower.self = graphic;
        }
        void LateUpdate()
        {
            if (source && self && source.targetGraphic && source.targetGraphic != self)
                self.canvasRenderer.SetColor(source.targetGraphic.canvasRenderer.GetColor());
        }
    }
}
