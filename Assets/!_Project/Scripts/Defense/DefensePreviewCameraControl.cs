using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CodingGame.Defense
{
    public sealed class DefensePreviewCameraControl : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        [SerializeField] Camera previewCamera;
        [SerializeField] RectTransform viewport;
        // The view the preview opens on (the user, 2026-12-03: "미리보기 화면의 디폴트로 보이는 거 너무 좁아서 잘 안 보여 다음과
        // 같은 크기 정도로 줄여"). It was the scene camera as placed, size 4 on the road's start: a shooter's range ring ran
        // to twice the picture's width and the robot stood up in a corner. It now opens on the robot, its whole range ring
        // RangeShare of the picture's width (the user's picture: the ring from just inside the left edge to the right one),
        // worked out from the range so each robot's ring fits. A short range (the warrior's, the tank's) is framed no
        // tighter than the old view: at least ShortRangeMargin times the scene camera's size, a little more round it.
        const float RangeShare = .95f, ShortRangeMargin = 1.15f;
        // The wheel zooms in to ZoomInLimit and out to ZoomOutLimit, or ZoomOutPastDefault times the default when that is
        // further (a long range in a narrow panel), so the player can always see a little more than the default.
        const float ZoomInLimit = 2, ZoomOutLimit = 16, ZoomOutPastDefault = 1.5f;
        Vector3 scenePosition, homePosition;
        float sceneSize, range;
        bool initialized, zoomed;
        void Initialize()
        {
            if (initialized) return;
            if (!previewCamera || !viewport || !previewCamera.orthographic) throw new InvalidOperationException("미리보기 직교 카메라·영역 참조를 연결하세요.");
            scenePosition = homePosition = previewCamera.transform.position;
            sceneSize = previewCamera.orthographicSize;
            initialized = true;
        }
        // focus: the demo robot's feet in the preview world; range: its attack range (the ring drawn round it).
        public void ResetView(Vector3 focus, float range)
        {
            Initialize(); this.range = range; zoomed = false;
            // Slid in the camera's own plane, its angle and depth kept, until the robot is in the middle of the picture: the
            // ring is centred, not cut at the right edge as it was from the road's start.
            var view = previewCamera.transform; var offset = focus - scenePosition;
            homePosition = scenePosition + view.right * Vector3.Dot(offset, view.right) + view.up * Vector3.Dot(offset, view.up);
            view.position = homePosition;
            previewCamera.orthographicSize = HomeSize();
        }
        // An orthographic camera draws a ground circle as an ellipse as wide as the circle times its right axis's length along
        // the ground (1 for this unrolled camera), whatever its pitch; the picture is 2 * size * aspect wide.
        float HomeSize()
        {
            var rect = viewport.rect;
            float aspect = rect.width > 0 && rect.height > 0 ? rect.width / rect.height : previewCamera.aspect;
            var right = previewCamera.transform.right;
            float ring = 2 * range * new Vector2(right.x, right.z).magnitude;
            return Mathf.Max(sceneSize * ShortRangeMargin, ring / RangeShare / (2 * aspect));
        }
        // Until the player zooms, the default follows the picture's shape (DefenseAttackPreview sets the camera's aspect from it
        // each frame: the panel settles after it opens and changes with the window), so the ring stays RangeShare of the width.
        void LateUpdate() { if (initialized && !zoomed) previewCamera.orthographicSize = HomeSize(); }
        public void OnBeginDrag(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) data.eligibleForClick = false; }
        public void OnDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            Initialize();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position, data.pressEventCamera, out var current) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position - data.delta, data.pressEventCamera, out var previous)) return;
            float height = previewCamera.orthographicSize * 2;
            var delta = (current - previous) * (height / Mathf.Max(1, viewport.rect.height));
            var move = previewCamera.transform.right * delta.x + previewCamera.transform.up * delta.y;
            previewCamera.transform.position = homePosition + Vector3.ClampMagnitude(previewCamera.transform.position - move - homePosition, 20);
        }
        public void OnScroll(PointerEventData data)
        {
            Initialize(); zoomed = true;
            float scale = Mathf.Pow(.85f, data.scrollDelta.y * .5f);
            previewCamera.orthographicSize = Mathf.Clamp(previewCamera.orthographicSize * scale, ZoomInLimit, Mathf.Max(ZoomOutLimit, HomeSize() * ZoomOutPastDefault));
        }
    }
}
