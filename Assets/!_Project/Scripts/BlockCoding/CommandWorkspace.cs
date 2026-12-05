using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    // The code area's view (2026-11-25 request): a drag on empty space pans it (the ScrollRect above, unclamped), the wheel
    // zooms it round the pointer (no +/− buttons since 2026-12-02: the wheel does the same), and a note at the edge points to
    // blocks lying out of view. On the Viewport, so the wheel over the code reaches it before the ScrollRect; added by
    // CommandCodingPanel.
    public sealed class CommandWorkspace : MonoBehaviour, IScrollHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const float MinZoom = .5f, MaxZoom = 1.5f;
        const float Margin = 16;
        CommandCodingPanel panel;
        ScrollRect scroll;
        RectTransform view, content, note, arrow;
        Image noteImage;
        IReadOnlyList<RectTransform> target;
        Rect targetBounds;
        readonly Vector3[] corners = new Vector3[4];
        readonly List<RectTransform> rects = new List<RectTransform>();
        public float Zoom => content.localScale.x;
        // The out-of-view block the note points to (null while every block is in view).
        public RectTransform OffscreenTarget => note && note.gameObject.activeSelf ? target[0] : null;
        public RectTransform Note => note;

        internal void Bind(CommandCodingPanel owner, ScrollRect area)
        {
            panel = owner; scroll = area; content = area.content;
            view = (RectTransform)transform;
            area.movementType = ScrollRect.MovementType.Unrestricted;
            area.inertia = false; // a pan stops where the pointer lets go
            BuildNote();
        }
        public void OnScroll(PointerEventData e)
        {
            if (Mathf.Abs(e.scrollDelta.y) < .01f) return;
            ZoomAt(e.position, e.pressEventCamera ?? e.enterEventCamera, Zoom * Mathf.Pow(1.1f, Mathf.Sign(e.scrollDelta.y)));
        }
        // A drag on the robot's def card moves the card as a block (2026-12-05, 'main def를움직일때 그냥 화면자체이동기능으로
        // 작동하는데 블록자체로서 움직여야해'): on its header, and in its body where no line is, a C block's hollow included (a
        // block's shape takes only what it draws, so its empty inside reaches the code itself here: the background of what holds
        // it). The code pans under the pointer and every other card and chain is moved back as far, so only the def and the
        // chain in it move on screen; the def keeps its code-local place, which the start anchor's rules read. Inside a function
        // card the same press drags that card; anywhere else a drag pans, as before.
        bool movingDef; Vector2 lastPointer; CommandBlockView card;
        public void OnBeginDrag(PointerEventData e)
        {
            var pressed = e.pointerPressRaycast.gameObject; var def = panel.DefBlock;
            bool left = e.button == PointerEventData.InputButton.Left, inside = left && pressed && pressed.transform == content;
            card = inside ? panel.CardAt(e.pressPosition, e.pressEventCamera) : null;
            if (card) { card.OnBeginDrag(e); return; }
            movingDef = left && pressed && def && def.gameObject.activeInHierarchy && !pressed.GetComponentInParent<TMP_InputField>() &&
                (pressed.transform.IsChildOf(def) || inside && RectTransformUtility.RectangleContainsScreenPoint(def, e.pressPosition, e.pressEventCamera));
            if (!movingDef) { scroll.OnBeginDrag(e); return; }
            scroll.StopMovement();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(view, e.position, e.pressEventCamera, out lastPointer);
        }
        public void OnDrag(PointerEventData e)
        {
            if (card) { card.OnDrag(e); return; }
            if (!movingDef) { scroll.OnDrag(e); return; }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(view, e.position, e.pressEventCamera, out var pointer)) return;
            var step = pointer - lastPointer; lastPointer = pointer;
            content.anchoredPosition += step;
            panel.ShiftAllButDef(-step / Zoom);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if (card) { card.OnEndDrag(e); card = null; return; }
            if (!movingDef) { scroll.OnEndDrag(e); return; }
            movingDef = false; panel.CommitCardPlaces();
        }
        // Empty space beside the program's own rect: clicks go to the program as if on it (select, right-click 붙여넣기).
        public void OnPointerClick(PointerEventData e) { if (e.pointerPressRaycast.gameObject == gameObject) ExecuteEvents.Execute(content.gameObject, e, ExecuteEvents.pointerClickHandler); }
        // Scales the code round screen point (it stays over the same spot of code).
        public void ZoomAt(Vector2 screen, Camera camera, float zoom)
        {
            zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(view, screen, camera, out var pointer)) return;
            scroll.StopMovement();
            var origin = new Vector2(view.rect.xMin, view.rect.yMax);
            var spot = (pointer - origin - content.anchoredPosition) / Zoom;
            content.localScale = new Vector3(zoom, zoom, 1);
            content.anchoredPosition = pointer - origin - spot * zoom;
        }
        // Pans so that the code-local top-left point sits Margin in from the view's top-left (zoom unchanged).
        public void ShowAtTopLeft(Vector2 codePoint)
        {
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(Margin, -Margin) - codePoint * Zoom;
        }
        // Pans the block the note points to into the middle of the view.
        public void RevealTarget()
        {
            if (target == null) return;
            scroll.StopMovement();
            content.anchoredPosition += view.rect.center - targetBounds.center;
        }
        // Pans up just enough to bring block's bottom into the view (a line added under a long program).
        public void KeepInView(RectTransform block)
        {
            float below = view.rect.yMin + Margin - Bounds(new[] { block }).yMin;
            if (below <= 0) return;
            scroll.StopMovement();
            content.anchoredPosition += new Vector2(0, below);
        }
        // A chain's blocks together, in the view's units: RectTransformUtility.CalculateRelativeRectTransformBounds over each
        // block, without its array (read every frame); a block with nothing active counts as the view's origin, as there.
        Rect Bounds(IReadOnlyList<RectTransform> chain)
        {
            var toView = view.worldToLocalMatrix;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < chain.Count; i++)
            {
                chain[i].GetComponentsInChildren(false, rects);
                if (rects.Count == 0) { min = Vector2.Min(min, Vector2.zero); max = Vector2.Max(max, Vector2.zero); }
                foreach (var rect in rects)
                {
                    rect.GetWorldCorners(corners);
                    foreach (var corner in corners) { Vector2 point = toView.MultiplyPoint3x4(corner); min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
                }
            }
            rects.Clear();
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        void BuildNote()
        {
            note = new GameObject("OffscreenNote", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
            note.SetParent(view, false);
            note.anchorMin = note.anchorMax = note.pivot = new Vector2(.5f, .5f); note.sizeDelta = new Vector2(268, 44);
            noteImage = UITheme.Style(note.GetComponent<Image>(), UITheme.Pill, UITheme.Hex(0xFFD43B));
            var click = note.GetComponent<Button>(); click.targetGraphic = noteImage;
            click.onClick.AddListener(RevealTarget);
            arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            arrow.SetParent(note, false);
            // The arrow and the words on the pill's light face, not its rect: the shadow under the face put them 1.7 low (2026-12-05,
            // '상하 간격은 맞도록 전부 수정해').
            var face = UITheme.FaceInsets(noteImage);
            arrow.anchorMin = arrow.anchorMax = new Vector2(0, .5f); arrow.sizeDelta = new Vector2(28, 28); arrow.anchoredPosition = new Vector2(26, (face.y - face.x) / 2);
            var image = arrow.GetComponent<Image>(); image.sprite = Resources.Load<Sprite>("UI/ui_arrow"); image.preserveAspect = true; image.raycastTarget = false;
            var text = Label(note, "동떨어진 블록이 있어요", 19, UITheme.Ink);
            text.rectTransform.offsetMin = new Vector2(40, face.y); text.rectTransform.offsetMax = new Vector2(0, -face.x);
            note.gameObject.SetActive(false);
        }
        static TextMeshProUGUI Label(RectTransform parent, string text, float size, Color color)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            if (UITheme.Bold) label.font = UITheme.Bold;
            label.text = text; label.fontSize = size; label.color = color; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            return label;
        }

        // The note points to the nearest chain (or the def block) lying wholly outside the view, at the view's edge on its side.
        void LateUpdate()
        {
            if (!note) return;
            var area = view.rect;
            target = null; float nearest = float.MaxValue;
            var chains = panel.Chains();
            for (int i = 0; i < chains.Count; i++)
            {
                var chain = chains[i];
                var bounds = Bounds(chain);
                if (bounds.Overlaps(area)) continue;
                float distance = (bounds.center - area.center).sqrMagnitude;
                if (distance < nearest) { nearest = distance; target = chain; targetBounds = bounds; }
            }
            note.gameObject.SetActive(target != null && !panel.Dragged);
            if (!note.gameObject.activeSelf) return;
            var direction = (targetBounds.center - area.center).normalized;
            // On the edge the direction meets, kept whole inside the view.
            var half = note.sizeDelta * .5f + new Vector2(10, 10);
            var room = new Vector2(area.width * .5f - half.x, area.height * .5f - half.y);
            float reach = Mathf.Min(Mathf.Abs(direction.x) > .001f ? room.x / Mathf.Abs(direction.x) : float.MaxValue,
                Mathf.Abs(direction.y) > .001f ? room.y / Mathf.Abs(direction.y) : float.MaxValue);
            note.anchoredPosition = direction * reach;
            // ui_arrow points down.
            arrow.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90);
        }
    }
}
