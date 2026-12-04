using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CodingGame.Defense
{
    // The code preview's camera: left drag pans, the wheel zooms. Frame (on opening) centres the robot, close enough that it, the
    // enemies near it and its attack read clearly (the user, 2026-12-03: "미리보기는 전체를 담을 필요는 없어. 로봇, 몬스터,
    // 공격장면 이런게 정확하게 다 보이는 정도면 되는거야": the whole range ring need not fit), at the zoom the user wheeled the
    // warrior's preview out to (2026-12-04: "미리보기 디폴트 이정도 크기로 해줘", its range ring about 83% of the picture's width):
    // camera size 4.8 for every robot, so robots read the same size as in that picture; panning and zooming stop where the
    // picture would show past the floor's edge.
    public sealed class DefensePreviewCameraControl : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        [SerializeField] Camera previewCamera;
        [SerializeField] RectTransform viewport;
        [SerializeField, Tooltip("Share of the range shown each side of the robot when the preview opens")] float rangeShown = .4f;
        [SerializeField, Tooltip("Room added each side of that, in world units")] float ringMargin = 1;
        [SerializeField, Tooltip("Size the preview opens at (camera size), unless a long range needs more")] float closestSize = 4.8f;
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
        // The robot (centre on the floor) in the middle, at closestSize (4.8, the user's zoom of 2026-12-04, was 3): the warrior
        // (range 3.6), the shooter (7) and the tank (2.6) all open there. Only a range past about 8.3 opens wider, with rangeShown
        // of it (radius) and ringMargin each side of it across the picture, up to the scene's own view; ground: the floor's
        // renderer bounds, which the picture keeps inside.
        public void Frame(Vector3 centre, float radius, Bounds ground)
        {
            Initialize();
            floor = ground;
            var cam = previewCamera.transform;
            // The camera kept at its distance along its view, moved so the ring's centre is the picture's middle.
            float along = Vector3.Dot(homePosition - centre, -cam.forward);
            previewCamera.transform.position = centre - cam.forward * along;
            float aspect = Mathf.Max(.1f, previewCamera.aspect);
            float size = Mathf.Clamp((radius * rangeShown + ringMargin) / aspect, closestSize, Mathf.Max(closestSize, sceneSize));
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
