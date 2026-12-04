using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // A bobbing arrow above a tutorial target, and a drag demo: a see-through copy of a palette block gliding to its slot.
    // The arrow is a sticker (ui_pointer, Editor/UI~/pointer_sticker.py: a chunky arrow with an ink outline) tinted the road
    // chevrons' sky blue on its own ink shadow, popping in when it appears; the arrow object's old yellow ▼ glyph is switched
    // off (play feedback: the small triangle did not read, and on the yellow tabs not at all).
    // Areas come from TutorialInputBridge.TryGetArea (spotlight-local rects), so this object must fill the spotlight's
    // RectTransform with a centred pivot.
    public sealed class TutorialPointer : MonoBehaviour
    {
        [SerializeField] RectTransform arrow;
        [SerializeField, Min(0)] float gap = 12, bob = 10, bobSpeed = 4;
        const float DragSeconds = 1f, HoldSeconds = .5f, RestSeconds = .5f, GhostAlpha = .65f, Lift = 14, GhostScale = 1.05f;
        const float PointerSize = 72, PointerShadow = 6, PointerPop = .3f, FlySeconds = .4f;
        Image pointerShadow;
        float shownAt;
        Vector2? flyFrom;
        Rect target;
        bool fromBelow, beside;
        RectTransform ghostSource, ghost;
        CanvasGroup ghostGroup;
        Rect dragFrom, dragTo;
        float dragStarted;
        void Awake()
        {
            if (!arrow) throw new System.InvalidOperationException(name + ": 화살표 RectTransform 참조 누락");
            if (!baked) Bake();
            pointerShadow = arrow.Find("Shadow").GetComponent<Image>();
            Hide();
        }
        // Built once in the editor and saved with the scene or prefab (13차: the editor showed the old look until Play); at run
        // time only in one that was never baked.
        [SerializeField, HideInInspector] bool baked;
        public bool Baked => baked;
        public void Bake()
        {
            while (chevrons.Count < PathPack) MakeChevron(); // the path arrows too (13차; rerunnable)
            if (baked) return;
            if (arrow.TryGetComponent<Graphic>(out var glyph)) glyph.enabled = false;
            arrow.sizeDelta = new Vector2(PointerSize, PointerSize);
            Sticker("Shadow", new Color(UITheme.Ink.r, UITheme.Ink.g, UITheme.Ink.b, .3f));
            Sticker("Face", PathColor);
            baked = true;
        }
        Image Sticker(string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(arrow, false);
            image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one; image.rectTransform.sizeDelta = Vector2.zero;
            image.sprite = Resources.Load<Sprite>("UI/ui_pointer"); image.color = color; image.raycastTarget = false;
            return image;
        }
        public bool IsVisible => arrow.gameObject.activeSelf;
        public bool IsDragVisible => ghost && ghost.gameObject.activeInHierarchy;
        // from: 디버's face, if on screen; a newly shown arrow flies out of it to the target (the guide points at what it means:
        // Docs/References/튜토리얼_포커스_조사.md 3-4).
        public void Show(RectTransform from, Rect area, bool below = false, bool right = false)
        {
            if (!IsVisible)
            {
                shownAt = GameClock.Now;
                flyFrom = from ? (Vector2)((RectTransform)transform).InverseTransformPoint(from.TransformPoint(from.rect.center)) : (Vector2?)null;
            }
            target = area; fromBelow = below; beside = right; arrow.gameObject.SetActive(true); Place();
        }
        public void Show(Rect area, bool below = false) => Show(null, area, below);
        public void Hide() { HideArrow(); HideDrag(); HidePath(); }
        public void HideArrow() => arrow.gameObject.SetActive(false);

        public void ShowDrag(RectTransform source, Rect from, Rect to)
        {
            if (source != ghostSource) { HideDrag(); ghost = Ghost(source); ghostSource = source; dragStarted = GameClock.Now; }
            dragFrom = from; dragTo = to;
            Drag();
        }
        public void HideDrag()
        {
            if (ghost) Destroy(ghost.gameObject);
            ghost = null; ghostSource = null;
        }

        // Path arrows: a pack of ten chevron stickers (ui_chevron: open ›, ink outline, shadow, tinted sky blue) running fast along
        // a polyline (spotlight-local points) from its start to its end, then setting off again (play feedback: faster, and a
        // look of its own rather than copies of the yellow pointer). They grow in at the start and shrink out before the core,
        // and turn smoothly at corners (heading from a little behind to a little ahead).
        const int PathPack = 10;
        const float PathSpacing = 70, PathSpeed = 800, PathSize = 56, PathIn = 70, PathOut = 90, PathRest = .2f, PathTurn = 20;
        static readonly Color PathColor = new Color(.34f, .72f, 1); // sky #56B8FF; the outline carries the contrast on the cream road
        [SerializeField, HideInInspector] List<RectTransform> chevrons = new List<RectTransform>();
        Sprite chevronSprite;
        // The run starts when the path appears (the line that shows the road), not on the game's clock, so the pack always
        // sets off from the entrance.
        bool pathShowing; float pathShownAt;
        public void ShowPath(IReadOnlyList<Vector2> points)
        {
            if (!pathShowing) { pathShowing = true; pathShownAt = GameClock.Now; }
            float total = 0;
            for (int i = 1; i < points.Count; i++) total += Vector2.Distance(points[i - 1], points[i]);
            while (chevrons.Count < PathPack) MakeChevron();
            float lead = PathLead(GameClock.Now - pathShownAt, total);
            for (int k = 0; k < chevrons.Count; k++)
            {
                var chevron = chevrons[k];
                float s = lead - k * PathSpacing;
                if (s < 0 || s > total) { chevron.gameObject.SetActive(false); continue; }
                var dir = (At(points, Mathf.Min(total, s + PathTurn)) - At(points, Mathf.Max(0, s - PathTurn))).normalized;
                chevron.gameObject.SetActive(true);
                chevron.anchoredPosition = At(points, s);
                // The chevron sprite points right (0°); turn it to the travel direction.
                chevron.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                float grow = Mathf.SmoothStep(0, 1, s / PathIn), shrink = Mathf.SmoothStep(0, 1, (total - s) / PathOut);
                chevron.localScale = Vector3.one * Mathf.Lerp(.6f, 1, grow) * Mathf.Lerp(.85f, 1, shrink);
                var graphic = chevron.GetComponent<Graphic>();
                if (graphic) graphic.color = new Color(PathColor.r, PathColor.g, PathColor.b, Mathf.Min(grow, shrink));
            }
        }
        void MakeChevron()
        {
            if (!chevronSprite) chevronSprite = Resources.Load<Sprite>("UI/ui_chevron");
            var image = new GameObject("Path arrow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(transform, false);
            image.sprite = chevronSprite; image.preserveAspect = true; image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(PathSize, PathSize * 102 / 96f);
            image.gameObject.SetActive(false);
            chevrons.Add(image.rectTransform);
        }
        // The lead arrow's distance along a path of length total at time t: it runs past the end until the whole pack is off,
        // rests, and restarts. Each run eases in and out (play feedback 3: slow off the start, fast in the middle, slowing into
        // the core), PathSpeed on average.
        public static float PathRunSeconds(float total) => (total + (PathPack - 1) * PathSpacing) / PathSpeed;
        public static float PathLead(float t, float total)
        {
            float run = PathRunSeconds(total), u = t % (run + PathRest) / run;
            return u >= 1 ? float.MaxValue : Mathf.SmoothStep(0, 1, u) * (total + (PathPack - 1) * PathSpacing);
        }
        // The point at distance s along the polyline.
        static Vector2 At(IReadOnlyList<Vector2> points, float s)
        {
            for (int i = 1; i < points.Count; i++)
            {
                float length = Vector2.Distance(points[i - 1], points[i]);
                if (s <= length || i == points.Count - 1) return Vector2.Lerp(points[i - 1], points[i], length > 0 ? Mathf.Clamp01(s / length) : 0);
                s -= length;
            }
            return points[0];
        }
        public void HidePath() { pathShowing = false; foreach (var chevron in chevrons) if (chevron) chevron.gameObject.SetActive(false); }

        void LateUpdate() { if (IsVisible) Place(); if (ghost) Drag(); }
        // The arrow's spot over its target with the whole bob, spotlight-local like the areas (the dialogue keeps clear of it).
        Vector2 rest;
        public Rect ArrowArea { get { float half = arrow.rect.height * .5f; return beside ? new Rect(rest.x - half - bob, rest.y - half, 2 * half + 2 * bob, 2 * half) :
            new Rect(rest.x - half, rest.y - half - bob, 2 * half, 2 * half + 2 * bob); } }
        void Place()
        {
            float half = arrow.rect.height * .5f, bounce = Mathf.Abs(Mathf.Sin(GameClock.Now * bobSpeed)) * bob;
            // Targets on the top edge (e.g. the editor's hint button) get the arrow underneath, pointing up; beside: on the
            // target's right, pointing left (the sprite points down).
            bool above = !beside && !fromBelow && target.yMax + gap + half * 2 + bob <= ((RectTransform)transform).rect.yMax;
            arrow.localEulerAngles = new Vector3(0, 0, beside ? -90 : above ? 0 : 180);
            rest = beside ? new Vector2(target.xMax + gap + half, target.center.y) : new Vector2(target.center.x, above ? target.yMax + gap + half : target.yMin - gap - half);
            var goal = rest + (beside ? new Vector2(bounce, 0) : new Vector2(0, above ? bounce : -bounce));
            float fly = Mathf.Clamp01((GameClock.Now - shownAt) / FlySeconds);
            arrow.anchoredPosition = flyFrom.HasValue && fly < 1 ? Vector2.Lerp(flyFrom.Value, goal, 1 - (1 - fly) * (1 - fly) * (1 - fly)) : goal;
            // The shadow falls down the screen whichever way the arrow points (it turns with the arrow).
            pointerShadow.rectTransform.anchoredPosition = beside ? new Vector2(PointerShadow, 0) : new Vector2(0, above ? -PointerShadow : PointerShadow);
            // Pops in with a small overshoot (ease-out-back), so the eye catches it starting.
            float t = Mathf.Clamp01((GameClock.Now - shownAt) / PointerPop) - 1;
            arrow.localScale = Vector3.one * (1 + 2.70158f * t * t * t + 1.70158f * t * t);
        }

        // Glide from the palette item to the slot (the block's left edge to the slot's left edge), hold, fade, rest, repeat.
        void Drag()
        {
            float t = (GameClock.Now - dragStarted) % (DragSeconds + HoldSeconds + RestSeconds);
            float move = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / DragSeconds));
            float fade = t < DragSeconds ? 1 : 1 - Mathf.Clamp01((t - DragSeconds) / HoldSeconds);
            // The palette lays its items out a frame after a tab switch, so the size is followed rather than copied once.
            ghost.sizeDelta = ghostSource.rect.size;
            var size = ghost.rect.size * ghost.localScale.x;
            // Lifted off the palette block, so the copy reads as picked up rather than as the block's text printed twice.
            Vector2 start = new Vector2(dragFrom.xMin + size.x * .5f + Lift, dragFrom.center.y + Lift), end = new Vector2(dragTo.xMin + size.x * .5f, dragTo.center.y);
            ghost.anchoredPosition = Vector2.Lerp(start, end, move);
            // Fades in as it leaves: at the start it sat over the palette block and read as the block's text printed twice.
            ghostGroup.alpha = GhostAlpha * fade * Mathf.Clamp01(move * 4);
        }

        // A look-alike of the palette block: copied while inactive so none of its scripts run, then stripped to graphics and layout.
        RectTransform Ghost(RectTransform source)
        {
            var rect = DefenseViews.GraphicCopy(source, transform);
            rect.name = "Drag demo";
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.localScale = Vector3.one * (GhostScale * source.lossyScale.x / transform.lossyScale.x);
            ghostGroup = rect.GetComponent<CanvasGroup>();
            rect.gameObject.SetActive(true);
            return rect;
        }
    }
}
