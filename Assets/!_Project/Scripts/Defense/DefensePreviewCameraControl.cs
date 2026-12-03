using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CodingGame.Defense
{
    // The code preview's camera: left drag pans, the wheel zooms. Frame (on opening) centres the robot's range ring with all of
    // it in the picture; panning and zooming stop where the picture would show past the floor's edge.
    public sealed class DefensePreviewCameraControl : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        [SerializeField] Camera previewCamera;
        [SerializeField] RectTransform viewport;
        [SerializeField, Tooltip("Room left round the range ring when the preview opens, in world units")] float ringMargin = .8f;
        [SerializeField, Tooltip("Smallest and largest camera size (half the picture's height)")] float minSize = 2, maxSize = 16;
        Vector3 homePosition;
        float homeSize, sceneSize;
        Bounds floor;
        bool initialized;
        void Initialize()
        {
            if (initialized) return;
            if (!previewCamera || !viewport || !previewCamera.orthographic) throw new InvalidOperationException("미리보기 직교 카메라·영역 참조를 연결하세요.");
            homePosition = previewCamera.transform.position;
            homeSize = sceneSize = previewCamera.orthographicSize;
            initialized = true;
        }
        public void ResetView()
        {
            Initialize(); previewCamera.transform.position = homePosition;
            previewCamera.orthographicSize = homeSize;
        }
        // The ring (centre on the floor, radius) whole in the picture, at least as large as the scene's own view; ground: the
        // floor's renderer bounds, which the picture keeps inside.
        public void Frame(Vector3 centre, float radius, Bounds ground)
        {
            Initialize();
            floor = ground;
            var cam = previewCamera.transform;
            // The camera kept at its distance along its view, moved so the ring's centre is the picture's middle.
            float along = Vector3.Dot(homePosition - centre, -cam.forward);
            previewCamera.transform.position = centre - cam.forward * along;
            // Seen from above at an angle the ring is as wide as it is, and shorter by the view's tilt.
            float aspect = Mathf.Max(.1f, previewCamera.aspect), tilt = Mathf.Abs(Vector3.Dot(cam.forward, Vector3.down));
            float size = Mathf.Max(sceneSize, (radius + ringMargin) / aspect, radius * tilt + ringMargin);
            previewCamera.orthographicSize = Mathf.Clamp(size, minSize, maxSize);
            homePosition = previewCamera.transform.position; homeSize = previewCamera.orthographicSize;
        }
        public void OnBeginDrag(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) data.eligibleForClick = false; }
        public void OnDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            Initialize();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position, data.pressEventCamera, out var current) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position - data.delta, data.pressEventCamera, out var previous)) return;
            float height = previewCamera.orthographicSize * 2;
            var delta = (current - previous) * (height / Mathf.Max(1, viewport.rect.height));
            var cam = previewCamera.transform;
            // Each direction on its own, so a drag along the floor's edge still slides the other way.
            foreach (var move in new[] { cam.right * delta.x, cam.up * delta.y })
            {
                var was = cam.position;
                cam.position -= move;
                if (!OnFloor()) cam.position = was;
            }
        }
        public void OnScroll(PointerEventData data)
        {
            Initialize();
            float was = previewCamera.orthographicSize, scale = Mathf.Pow(.85f, data.scrollDelta.y * .5f);
            previewCamera.orthographicSize = Mathf.Clamp(was * scale, minSize, maxSize);
            if (!OnFloor()) previewCamera.orthographicSize = was;
        }
        // Whether the picture's four corners land on the floor (no floor given: anywhere).
        bool OnFloor()
        {
            if (floor.size == Vector3.zero) return true;
            var cam = previewCamera.transform;
            float h = previewCamera.orthographicSize, w = h * previewCamera.aspect, top = floor.max.y;
            if (cam.forward.y > -.01f) return true;
            foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
            {
                var from = cam.position + cam.right * (x * w) + cam.up * (y * h);
                var hit = from + cam.forward * ((top - from.y) / cam.forward.y);
                if (hit.x < floor.min.x || hit.x > floor.max.x || hit.z < floor.min.z || hit.z > floor.max.z) return false;
            }
            return true;
        }
    }
}
