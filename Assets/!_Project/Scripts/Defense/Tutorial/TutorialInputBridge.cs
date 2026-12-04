using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    [Serializable]
    public sealed class TutorialTargetBinding
    {
        public string key;
        public RectTransform uiTarget;
        public Collider worldTarget;
        public bool allowRuntimeTarget;
    }

    public sealed class TutorialInputBridge : MonoBehaviour
    {
        sealed class RuntimeTarget
        {
            public GameObject owner;
            // Several parts (e.g. each road segment) cut several holes; round parts are ground circles (attack range);
            // box parts are drawn as the one screen box around them (the floor cells).
            public Bounds[] parts;
            public bool round, box;
        }

        [SerializeField] Canvas canvas;
        [SerializeField] Camera worldCamera;
        [SerializeField] TutorialSpotlight spotlight;
        [SerializeField] TutorialTargetBinding[] targets = Array.Empty<TutorialTargetBinding>();
        readonly List<Rect> screenAreas = new List<Rect>();
        // Only targets take the pointer: a highlighted-only area (1-1's slash() line) stays lit, but its block could be dragged
        // out and deleted, and the lesson then waited forever for a preview hit.
        readonly List<Rect> clickAreas = new List<Rect>();
        readonly List<Rect> visibleAreas = new List<Rect>();
        readonly List<Rect> roundAreas = new List<Rect>();
        // The road: lit boxes and the dim inside them off the road (see AddRoad).
        readonly List<Rect> roadBoxes = new List<Rect>();
        readonly List<Vector2[]> roadDim = new List<Vector2[]>();
        const float RoadCorner = .6f; // world units
        readonly List<Rect> outlinedAreas = new List<Rect>();
        // The round focus's shapes (see AddRounded); their corners are rounded by this share of the shorter side.
        readonly List<(Vector2[] shape, bool outlined)> roundedAreas = new List<(Vector2[], bool)>();
        const float RoundedCorner = .25f;
        readonly Dictionary<string, TutorialTargetBinding> byKey = new Dictionary<string, TutorialTargetBinding>();
        readonly Dictionary<string, RuntimeTarget> runtimeTargets = new Dictionary<string, RuntimeTarget>();
        // UI made at run time (a robot's Play button), by key.
        readonly Dictionary<string, RectTransform> runtimeUi = new Dictionary<string, RectTransform>();
        readonly Vector3[] corners = new Vector3[4];
        TutorialDirector director;
        TutorialStep currentStep;
        bool allowActions;
        string[] focus = Array.Empty<string>();
        // World corners of an Editor.Code.* / Editor.Palette.* key; the director points this at DefenseCodeEditor.
        Func<string, Vector3[], bool> editorArea;
        public event Action<TutorialStep> Completed;
        public bool IsGuiding => director && director.IsActive;
        public bool PauseBattle => IsGuiding && currentStep != null && currentStep.pauseBattle;
        public bool SlowBattle => IsGuiding && currentStep != null && currentStep.slowBattle;
        public bool AllowPreview => IsGuiding && currentStep != null && currentStep.allowPreview;
        Camera CanvasCamera => canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        bool Acting => allowActions && currentStep != null && currentStep.kind == TutorialStepKind.ActionGuide;
        public void SetInputLimited(bool value) { if (spotlight) spotlight.raycastTarget = currentStep != null && currentStep.blockInput && value; }

        public void Initialize(TutorialDirector owner)
        {
            director = owner;
            if (!canvas || !spotlight) throw new InvalidOperationException(name + ": Canvas/Spotlight 참조 누락");
            byKey.Clear(); runtimeTargets.Clear(); runtimeUi.Clear();
            foreach (var target in targets)
            {
                if (target == null || string.IsNullOrWhiteSpace(target.key) ||
                    (!target.allowRuntimeTarget && !target.uiTarget && !target.worldTarget) ||
                    target.uiTarget && target.worldTarget || byKey.ContainsKey(target.key))
                    throw new InvalidOperationException(name + ": TutorialTargetBinding key/참조가 잘못됐습니다.");
                byKey.Add(target.key, target);
            }
            if (!worldCamera) throw new InvalidOperationException(name + ": 월드 대상용 Camera 참조가 누락됐습니다.");
            SetStep(null);
        }

        public void SetStep(TutorialStep step, bool enableActions = false)
        {
            // Only new targets animate; the next line keeping the same targets (and focus, see SetFocus) just stays.
            if (spotlight && step != null && (currentStep == null || !step.targetKeys.SequenceEqual(currentStep.targetKeys))) spotlight.Pulse();
            if (step != currentStep) dismissed = false;
            currentStep = step;
            allowActions = enableActions;
            if (step == null) focus = Array.Empty<string>();
            if (!spotlight) return;
            spotlight.enabled = step != null;
            spotlight.raycastTarget = step != null && step.blockInput;
            RefreshAreas();
        }

        public void SetEditorAreas(Func<string, Vector3[], bool> resolver) => editorArea = resolver;
        // Presses over these screen points go through the spotlight in every step (the director: the code editor's open hint
        // window, so its ✕, title bar and 보기 work in a lesson too).
        public void SetPassThrough(Func<Vector2, bool> over) { if (spotlight) spotlight.PassThrough = over; }
        // Outlined, not clickable: the dialogue's focus targets. Clicks still pass the game's TutorialAllows checks.
        public void SetFocus(string[] keys)
        {
            keys = keys ?? Array.Empty<string>();
            if (spotlight && !focus.SequenceEqual(keys)) spotlight.Pulse();
            if (Array.IndexOf(keys, TutorialKeys.Route) >= 0 && Array.IndexOf(focus, TutorialKeys.Route) < 0) roadShown = GameClock.Now;
            focus = keys; RefreshAreas();
        }

        // The player read the line and pressed next on a step that still waits (1-2 C06): the highlight steps aside.
        public void Dismiss() { if (dismissed) return; dismissed = true; RefreshAreas(); }
        bool dismissed;
        float roadShown = -10;
        const float RoadRevealSeconds = 1.2f;
        public bool RoadDrawn => GameClock.Now - roadShown >= RoadRevealSeconds;
        // The road's parts cut to the length drawn so far (they run entrance to core, each from the side touching the one before).
        Bounds[] Reveal(Bounds[] parts)
        {
            float k = Mathf.Clamp01((GameClock.Now - roadShown) / RoadRevealSeconds);
            if (k >= 1) return parts;
            float total = 0; foreach (var b in parts) total += Mathf.Max(b.size.x, b.size.z);
            float left = Mathf.SmoothStep(0, 1, k) * total;
            var shown = new List<Bounds>();
            for (int i = 0; i < parts.Length && left > 0; i++)
            {
                var b = parts[i]; bool alongX = b.size.x >= b.size.z; float length = alongX ? b.size.x : b.size.z;
                if (left >= length) { shown.Add(b); left -= length; continue; }
                // Grow from the end nearest the previous part (or away from the next one for the first part).
                Vector3 toward = i > 0 ? parts[i - 1].center - b.center : b.center - parts[Mathf.Min(1, parts.Length - 1)].center;
                float sign = (alongX ? toward.x : toward.z) >= 0 ? 1 : -1;
                Vector3 min = b.min, max = b.max;
                if (alongX) { if (sign > 0) min.x = max.x - left; else max.x = min.x + left; }
                else { if (sign > 0) min.z = max.z - left; else max.z = min.z + left; }
                var cut = new Bounds(); cut.SetMinMax(min, max); shown.Add(cut); left = 0;
            }
            // Nothing drawn yet (the first frame) still needs a road of two parts for the caller.
            if (shown.Count == 0) shown.Add(new Bounds(parts[0].min, Vector3.zero));
            if (shown.Count == 1) { var only = shown[0]; var tiny = new Bounds(only.center, Vector3.zero); tiny.SetMinMax(only.min, only.min); shown.Add(tiny); }
            return shown.ToArray();
        }

        void LateUpdate() => RefreshIfActing();
        void RefreshIfActing() { if (currentStep != null && (allowActions || focus.Length > 0)) RefreshAreas(); }

        void RefreshAreas()
        {
            if (!spotlight) return;
            screenAreas.Clear(); outlinedAreas.Clear(); visibleAreas.Clear(); roundAreas.Clear(); roadBoxes.Clear(); roadDim.Clear(); roundedAreas.Clear();
            bool rounded = currentStep != null && currentStep.roundFocus;
            if (allowActions && currentStep != null)
                foreach (var key in currentStep.targetKeys)
                {
                    // With a focus on screen the focus carries the box; the action targets only stay lit.
                    bool outlined = currentStep.outline && focus.Length == 0 && !dismissed && !TutorialKeys.IsRange(key);
                    int start = screenAreas.Count;
                    if (rounded && key != TutorialKeys.Deployment && AddRounded(key, outlined)) continue;
                    // The placement area is the whole map: clickable (AddArea adds it to the clicks), but drawing it would hide the focus.
                    if (AddRoad(key) || AddArea(key) == 0 || key == TutorialKeys.Deployment) continue;
                    Show(start, outlined);
                }
            clickAreas.Clear(); clickAreas.AddRange(screenAreas);
            if (currentStep != null && !dismissed)
                foreach (var key in focus)
                    // "a|b": the first one on screen (e.g. the empty slot once the block is placed, else the place to drop it).
                    foreach (var target in Options(key))
                    {
                        int start = screenAreas.Count;
                        if (rounded && AddRounded(target, !TutorialKeys.IsRange(target)) || AddRoad(target)) break;
                        if (AddArea(target) > 0) { Show(start, !TutorialKeys.IsRange(target)); break; }
                    }
            // Once taught, speed remains clickable even while a later tutorial step limits other input.
            if (currentStep != null && director && director.SpeedControlAvailable &&
                Array.IndexOf(currentStep.targetKeys, TutorialKeys.Speed) < 0)
            {
                int start = screenAreas.Count;
                if (AddArea(TutorialKeys.Speed) > 0) { Show(start, false); for (int i = start; i < screenAreas.Count; i++) clickAreas.Add(screenAreas[i]); }
            }
            // Focus uses the same spotlight as action steps: dim everything but the holes.
            // A claim step leaves the result lit: its MVP and advice are read before claiming (the button keeps its outline and arrow).
            bool dim = currentStep == null || !currentStep.undimmed && !dismissed && !currentStep.targetKeys.Contains("Battle.ClaimRewards") &&
                (currentStep.dim || focus.Length > 0 || Acting);
            spotlight.SetRoad(roadBoxes, roadDim);
            spotlight.SetRounded(roundedAreas);
            spotlight.SetHoles(clickAreas, visibleAreas, outlinedAreas, roundAreas, currentStep?.highlightPadding ?? 0, dim);
        }

        // Areas added since start become visible holes; a single rect gets the outline.
        void Show(int start, bool outlined)
        {
            for (int i = start; i < screenAreas.Count; i++) visibleAreas.Add(screenAreas[i]);
            if (outlined && screenAreas.Count - start == 1) outlinedAreas.Add(screenAreas[start]);
        }

        // A multi-part ground target (the road) is shaped on the ground and then projected, so its edges follow the
        // perspective instead of stepping like screen rects: its screen box is lit, and the ground off the road inside
        // that box is dimmed again, with the road's outer corners rounded. False when key is not such a target.
        bool AddRoad(string key)
        {
            if (!TryGetParts(key, out var parts, out bool round) || round || parts.Length < 2 || IsBox(key)) return false;
            float k = key == TutorialKeys.Route ? Mathf.Clamp01((GameClock.Now - roadShown) / RoadRevealSeconds) : 1;
            var view = worldCamera.projectionMatrix * worldCamera.worldToCameraMatrix; var pixels = worldCamera.pixelRect;
            var canvasAt = spotlight.rectTransform.localToWorldMatrix;
            var canvasView = CanvasCamera ? CanvasCamera.projectionMatrix * CanvasCamera.worldToCameraMatrix : Matrix4x4.identity;
            // The same parts, length drawn and view as last time: the same shapes (the grid and corner cuts below allocate).
            if (parts == roadOf && k == roadK && view.Equals(roadView) && pixels.Equals(roadPixels) && canvasAt.Equals(roadCanvas) && canvasView.Equals(roadCanvasView))
            {
                if (!roadMade) return false;
                roadDim.AddRange(roadMadeDim); roadBoxes.Add(roadMadeBox); return true;
            }
            roadOf = parts; roadK = k; roadView = view; roadPixels = pixels; roadCanvas = canvasAt; roadCanvasView = canvasView;
            int dimFrom = roadDim.Count;
            roadMade = MakeRoad(key == TutorialKeys.Route ? Reveal(parts) : parts);
            roadMadeDim.Clear(); for (int i = dimFrom; i < roadDim.Count; i++) roadMadeDim.Add(roadDim[i]);
            if (roadMade) roadMadeBox = roadBoxes[roadBoxes.Count - 1];
            return roadMade;
        }
        Bounds[] roadOf; float roadK; Matrix4x4 roadView, roadCanvas, roadCanvasView; Rect roadPixels, roadMadeBox; bool roadMade;
        readonly List<Vector2[]> roadMadeDim = new List<Vector2[]>();
        bool MakeRoad(Bounds[] parts)
        {
            float y = parts[0].center.y;
            var box = Rect.zero;
            for (int i = 0; i < parts.Length * 4; i++)
            {
                var b = parts[i / 4];
                if (!ToLocal(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, y, i % 4 < 2 ? b.min.z : b.max.z), out var p)) return false;
                box = i == 0 ? new Rect(p, Vector2.zero) : Rect.MinMaxRect(Mathf.Min(box.xMin, p.x), Mathf.Min(box.yMin, p.y), Mathf.Max(box.xMax, p.x), Mathf.Max(box.yMax, p.y));
            }
            // The ground under the box, as a convex quad on the XZ plane.
            var ground = TutorialSpotlight.Corners(box);
            for (int i = 0; i < 4; i++) if (!ToGround(ground[i], y, out var g)) return false; else ground[i] = g;
            void Dim(List<Vector2> shape)
            {
                shape = TutorialSpotlight.ClipInside(shape, ground);
                if (shape.Count < 3) return;
                var local = new Vector2[shape.Count];
                for (int i = 0; i < shape.Count; i++) if (!ToLocal(new Vector3(shape[i].x, y, shape[i].y), out local[i])) return;
                roadDim.Add(local);
            }
            // Ground grid cells off the road.
            var xs = new List<float>(); var zs = new List<float>();
            foreach (var b in parts) { xs.Add(b.min.x); xs.Add(b.max.x); zs.Add(b.min.z); zs.Add(b.max.z); }
            foreach (var g in ground) { xs.Add(g.x); zs.Add(g.y); }
            xs.Sort(); zs.Sort();
            for (int x = 0; x < xs.Count - 1; x++)
            for (int z = 0; z < zs.Count - 1; z++)
            {
                float x0 = xs[x], x1 = xs[x + 1], z0 = zs[z], z1 = zs[z + 1];
                if (x1 <= x0 || z1 <= z0 || OnRoad(parts, new Vector2((x0 + x1) * .5f, (z0 + z1) * .5f))) continue;
                Dim(new List<Vector2> { new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1), new Vector2(x1, z0) });
            }
            // Outer corners of the whole road (nothing just beside, above or past them) get the gap outside a quarter circle dimmed.
            var done = new List<Vector2>();
            foreach (var b in parts)
                for (int q = 0; q < 4; q++)
                {
                    float sx = q == 0 || q == 3 ? 1 : -1, sz = q < 2 ? 1 : -1, step = RoadCorner * .5f;
                    var corner = new Vector2(sx > 0 ? b.max.x : b.min.x, sz > 0 ? b.max.z : b.min.z);
                    if (done.Exists(c => (c - corner).sqrMagnitude < RoadCorner * RoadCorner) || OnRoad(parts, corner + new Vector2(sx, -sz) * step) ||
                        OnRoad(parts, corner + new Vector2(-sx, sz) * step) || OnRoad(parts, corner + new Vector2(sx, sz) * step)) continue;
                    done.Add(corner);
                    var center = corner - new Vector2(sx, sz) * RoadCorner;
                    for (int i = 0; i < 8; i++)
                    {
                        float a0 = (q + i / 8f) * Mathf.PI * .5f, a1 = (q + (i + 1) / 8f) * Mathf.PI * .5f;
                        Dim(new List<Vector2> { corner, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * RoadCorner, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * RoadCorner });
                    }
                }
            roadBoxes.Add(box);
            return true;
        }
        // The round focus (TutorialStep.roundFocus): each of the key's areas becomes a rounded shape, and its
        // screen box stays clickable. A ground part is rounded on the ground and projected, so it follows the perspective;
        // a UI rect is padded and rounded on screen. False for a key not on screen and for round parts (attack ranges),
        // which keep their ellipse.
        bool AddRounded(string key, bool outlined)
        {
            int start = screenAreas.Count;
            if (TryGetParts(key, out var parts, out bool round))
            {
                if (round) return false;
                if (IsBox(key)) { var all = parts[0]; foreach (var b in parts) all.Encapsulate(b); parts = new[] { all }; }
                foreach (var b in parts)
                {
                    var ground = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
                    var shape = TutorialSpotlight.RoundedRect(ground, RoundedCorner * Mathf.Min(ground.width, ground.height));
                    for (int i = 0; i < shape.Length; i++) if (!ToLocal(new Vector3(shape[i].x, b.center.y, shape[i].y), out shape[i])) return false;
                    var box = new Rect(shape[0], Vector2.zero);
                    foreach (var p in shape) box = Rect.MinMaxRect(Mathf.Min(box.xMin, p.x), Mathf.Min(box.yMin, p.y), Mathf.Max(box.xMax, p.x), Mathf.Max(box.yMax, p.y));
                    screenAreas.Add(box); roundedAreas.Add((shape, false)); // on the ground, like the road: no frame
                }
                return screenAreas.Count > start;
            }
            if (AddArea(key) == 0) return false;
            float pad = currentStep.highlightPadding;
            for (int i = start; i < screenAreas.Count; i++)
            {
                var r = screenAreas[i]; r = Rect.MinMaxRect(r.xMin - pad, r.yMin - pad, r.xMax + pad, r.yMax + pad);
                roundedAreas.Add((TutorialSpotlight.RoundedRect(r, RoundedCorner * Mathf.Min(r.width, r.height)), outlined && screenAreas.Count - start == 1));
            }
            return true;
        }
        static bool OnRoad(Bounds[] parts, Vector2 ground) => Array.Exists(parts, b => ground.x >= b.min.x && ground.x <= b.max.x && ground.y >= b.min.z && ground.y <= b.max.z);
        // A world point in spotlight-local space (what TutorialPointer draws in); false when behind the camera.
        public bool ToLocal(Vector3 world, out Vector2 local)
        {
            var p = worldCamera.WorldToScreenPoint(world); local = default;
            return p.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight.rectTransform, p, CanvasCamera, out local);
        }
        // A UI rect (from any canvas) in spotlight-local space, to compare with TryGetArea.
        public Rect ToLocal(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            var own = Parents(rect).canvas; var camera = own && own.renderMode != RenderMode.ScreenSpaceOverlay ? own.worldCamera : null;
            Vector2 Local(Vector3 corner)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight.rectTransform, RectTransformUtility.WorldToScreenPoint(camera, corner), CanvasCamera, out var p);
                return p;
            }
            Vector2 a = Local(corners[0]), b = Local(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
        bool ToGround(Vector2 local, float y, out Vector2 ground)
        {
            var ray = worldCamera.ScreenPointToRay(RectTransformUtility.WorldToScreenPoint(CanvasCamera, spotlight.rectTransform.TransformPoint(local)));
            bool hit = new Plane(Vector3.up, new Vector3(0, y, 0)).Raycast(ray, out float d);
            var p = ray.GetPoint(d); ground = new Vector2(p.x, p.z);
            return hit;
        }

        // Adds the key's spotlight-local rects and returns how many; 0 when the key is unknown, hidden or off screen.
        int AddArea(string key)
        {
            if (TutorialKeys.IsEditorArea(key)) return editorArea != null && editorArea(key, corners) && AddCorners(CanvasCamera) ? 1 : 0;
            if (runtimeUi.TryGetValue(key, out var made))
            {
                if (!made || !made.gameObject.activeInHierarchy) return 0;
                made.GetWorldCorners(corners); return AddCorners(CanvasCamera) ? 1 : 0;
            }
            if (byKey.TryGetValue(key, out var binding) && binding.uiTarget)
            {
                if (!binding.uiTarget.gameObject.activeInHierarchy) return 0;
                // Scroll content (the code area) is drawn as the viewport the player sees, not its content size.
                var (scroll, owner, graphic) = Parents(binding.uiTarget);
                // World-space targets project through the battle camera.
                var camera = owner && owner.renderMode == RenderMode.WorldSpace ? worldCamera : CanvasCamera;
                // A bare holder of cards (no graphic of its own, e.g. the next-wave cards) is drawn around the children it shows.
                if (camera == CanvasCamera && !graphic && binding.uiTarget.childCount > 0 && !scroll)
                {
                    int start = screenAreas.Count;
                    foreach (RectTransform child in binding.uiTarget)
                        if (child.gameObject.activeSelf) { child.GetWorldCorners(corners); AddCorners(camera); }
                    if (screenAreas.Count == start) return 0;
                    var box = screenAreas[start];
                    for (int i = start + 1; i < screenAreas.Count; i++) box = Rect.MinMaxRect(Mathf.Min(box.xMin, screenAreas[i].xMin), Mathf.Min(box.yMin, screenAreas[i].yMin), Mathf.Max(box.xMax, screenAreas[i].xMax), Mathf.Max(box.yMax, screenAreas[i].yMax));
                    screenAreas.RemoveRange(start, screenAreas.Count - start); screenAreas.Add(box);
                    return 1;
                }
                (scroll && scroll.content == binding.uiTarget && scroll.viewport ? scroll.viewport : binding.uiTarget).GetWorldCorners(corners);
                return AddCorners(camera) ? 1 : 0;
            }
            if (!TryGetParts(key, out var parts, out bool round)) return 0;
            int added = 0;
            foreach (var bounds in parts)
            {
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                void Project(Vector3 world)
                {
                    var p = worldCamera.WorldToScreenPoint(world);
                    if (p.z <= 0) return;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight.rectTransform, p, CanvasCamera, out var local);
                    min = Vector2.Min(min, local); max = Vector2.Max(max, local);
                }
                if (round)
                    for (int i = 0; i < 32; i++)
                    {
                        float a = i * Mathf.PI / 16;
                        Project(bounds.center + new Vector3(Mathf.Cos(a) * bounds.extents.x, 0, Mathf.Sin(a) * bounds.extents.z));
                    }
                else
                    for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        Project(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                if (!(min.x <= max.x && min.y <= max.y)) continue;
                screenAreas.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y)); added++;
                if (round) roundAreas.Add(screenAreas[screenAreas.Count - 1]);
            }
            if (added > 1 && IsBox(key))
            {
                int first = screenAreas.Count - added; var box = screenAreas[first];
                for (int i = first + 1; i < screenAreas.Count; i++) box = Rect.MinMaxRect(Mathf.Min(box.xMin, screenAreas[i].xMin), Mathf.Min(box.yMin, screenAreas[i].yMin), Mathf.Max(box.xMax, screenAreas[i].xMax), Mathf.Max(box.yMax, screenAreas[i].yMax));
                screenAreas.RemoveRange(first, added); screenAreas.Add(box); added = 1;
            }
            return added;
        }

        // A UI target's scroll view, canvas and own graphic, looked up again only when it was moved under another parent (asked
        // every frame); kept only from an active target, as inactive parents are not searched.
        (ScrollRect scroll, Canvas canvas, Graphic graphic) Parents(RectTransform rect)
        {
            if (parentsOf.TryGetValue(rect, out var known) && known.parent == rect.parent) return (known.scroll, known.canvas, known.graphic);
            var found = (parent: rect.parent, scroll: rect.GetComponentInParent<ScrollRect>(), canvas: rect.GetComponentInParent<Canvas>(), graphic: rect.GetComponent<Graphic>());
            if (rect.gameObject.activeInHierarchy) parentsOf[rect] = found;
            return (found.scroll, found.canvas, found.graphic);
        }
        readonly Dictionary<RectTransform, (Transform parent, ScrollRect scroll, Canvas canvas, Graphic graphic)> parentsOf =
            new Dictionary<RectTransform, (Transform, ScrollRect, Canvas, Graphic)>();
        // "a|b" or "a>b" split and trimmed, once per text (keys are asked for every frame).
        internal static string[] Options(string text, char by = '|')
        {
            if (!split.TryGetValue((text, by), out var parts))
            {
                parts = text.Split(by);
                for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
                split[(text, by)] = parts;
            }
            return parts;
        }
        static readonly Dictionary<(string, char), string[]> split = new Dictionary<(string, char), string[]>();

        // UI world corners (in `corners`), seen through camera, to a spotlight-local rect.
        bool AddCorners(Camera camera)
        {
            var area = Rect.zero;
            for (int i = 0; i < corners.Length; i++)
            {
                var p = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(spotlight.rectTransform, p, CanvasCamera, out var local);
                area = i == 0 ? new Rect(local, Vector2.zero) : Rect.MinMaxRect(
                    Mathf.Min(area.xMin, local.x), Mathf.Min(area.yMin, local.y),
                    Mathf.Max(area.xMax, local.x), Mathf.Max(area.yMax, local.y));
            }
            screenAreas.Add(area);
            return true;
        }

        readonly Bounds[] single = new Bounds[1]; // a collider target's one part, read at once by every caller
        bool IsBox(string key) => runtimeTargets.TryGetValue(key, out var runtime) && runtime.box;
        bool TryGetParts(string key, out Bounds[] parts, out bool round)
        {
            round = false;
            if (runtimeTargets.TryGetValue(key, out var runtime) && runtime.owner && runtime.owner.activeInHierarchy)
            { parts = runtime.parts; round = runtime.round; return true; }
            if (byKey.TryGetValue(key, out var binding) && binding.worldTarget && binding.worldTarget.gameObject.activeInHierarchy)
            { single[0] = binding.worldTarget.bounds; parts = single; return true; }
            parts = null; return false;
        }

        public bool CanPerformAction(string key, GameObject target = null)
        {
            if (key == TutorialKeys.Speed && director && director.SpeedControlAvailable) return true;
            if (!IsGuiding) return true;
            if (!Acting || !ContainsKey(key)) return false;
            if (target && runtimeTargets.TryGetValue(key, out var runtime) && runtime.owner) return runtime.owner == target;
            if (target && runtimeUi.TryGetValue(key, out var made) && made) return made.gameObject == target;
            if (target && byKey.TryGetValue(key, out var binding))
            {
                var expected = binding.uiTarget ? binding.uiTarget.gameObject : binding.worldTarget ? binding.worldTarget.gameObject : null;
                if (expected) return expected == target;
                if (binding.allowRuntimeTarget) return false;
            }
            return currentStep.completionMode != TutorialCompletionMode.Unconfigured;
        }

        public bool AllowsWorldPoint(Vector3 point)
        {
            if (!IsGuiding) return true;
            if (!Acting) return false;
            foreach (var key in currentStep.targetKeys) if (Hits(key, point)) return true;
            return false;
        }

        public bool AllowsRobotChoice(string robotKey)
        {
            if (!IsGuiding) return true;
            if (!Acting) return false;
            bool hasRobotTarget = Array.Exists(currentStep.targetKeys, key =>
                !string.IsNullOrEmpty(key) && key.StartsWith(TutorialKeys.RobotButtonPrefix, StringComparison.Ordinal));
            return !hasRobotTarget || ContainsKey(robotKey);
        }

        public bool TargetsAvailable(TutorialStep step)
        {
            if (step == null || step.kind != TutorialStepKind.ActionGuide) return true;
            foreach (var key in step.targetKeys)
            {
                // Code positions move while blocks are dragged, so they never count as lost.
                if (TutorialKeys.IsEditorArea(key)) continue;
                if (runtimeUi.TryGetValue(key, out var made)) { if (!made || !made.gameObject.activeInHierarchy) return false; continue; }
                if (runtimeTargets.TryGetValue(key, out var runtime))
                { if (!runtime.owner || !runtime.owner.activeInHierarchy) return false; continue; }
                if (!byKey.TryGetValue(key, out var binding)) return false;
                if (binding.uiTarget && !binding.uiTarget.gameObject.activeInHierarchy) return false;
                if (binding.worldTarget && (!binding.worldTarget.enabled || !binding.worldTarget.gameObject.activeInHierarchy)) return false;
                if (!binding.uiTarget && !binding.worldTarget) return false;
            }
            return true;
        }

        public void RegisterWorldTarget(string key, GameObject owner, IReadOnlyList<Bounds> parts, bool round = false, bool box = false)
        {
            if (!owner || parts == null || parts.Count == 0 || !HasRuntimeTarget(key))
                throw new InvalidOperationException(name + ": 런타임 대상 키가 등록되지 않았습니다: " + key);
            // LateUpdate redraws; the game re-registers its targets every frame, kept as a copy and only when they changed.
            if (runtimeTargets.TryGetValue(key, out var had) && had.owner == owner && had.round == round && had.box == box && Same(had.parts, parts)) return;
            var copy = new Bounds[parts.Count]; for (int i = 0; i < copy.Length; i++) copy[i] = parts[i];
            runtimeTargets[key] = new RuntimeTarget { owner = owner, parts = copy, round = round, box = box };
        }
        static bool Same(Bounds[] had, IReadOnlyList<Bounds> parts)
        {
            if (had.Length != parts.Count) return false;
            for (int i = 0; i < had.Length; i++) if (!had[i].Equals(parts[i])) return false;
            return true;
        }

        public void UnregisterRuntimeTarget(string key, GameObject owner)
        {
            if (runtimeTargets.TryGetValue(key, out var target) && (!owner || target.owner == owner))
            { runtimeTargets.Remove(key); RefreshIfActing(); }
            if (runtimeUi.TryGetValue(key, out var made) && (!owner || !made || made.gameObject == owner))
            { runtimeUi.Remove(key); RefreshIfActing(); }
        }
        public void RegisterUITarget(string key, RectTransform target)
        {
            if (!target || !HasRuntimeTarget(key)) throw new InvalidOperationException(name + ": 런타임 UI 대상 키가 등록되지 않았습니다: " + key);
            runtimeUi[key] = target;
        }

        public void ReportWorldSuccess(Vector3 point, string signal)
        {
            if (!IsGuiding || !allowActions || currentStep == null) return;
            foreach (var key in currentStep.targetKeys) if (Hits(key, point)) ReportSuccess(key, signal);
        }

        public void ReportDrop(RectTransform source, RectTransform destination, string signal)
        {
            if (!IsGuiding || !allowActions || currentStep == null || !source || !destination) return;
            if (currentStep.completionMode == TutorialCompletionMode.DragDrop)
            {
                if (TargetContains(currentStep.sourceKey, source) && TargetMatches(currentStep.destinationKey, destination))
                    Completed?.Invoke(currentStep);
                return;
            }
            if (currentStep.completionMode != TutorialCompletionMode.ExternalSignal) return;
            foreach (var key in currentStep.targetKeys)
                if (TargetMatches(key, destination)) ReportSuccess(key, signal);
        }

        // The point lies over the key's world target footprint (height ignored).
        bool Hits(string key, Vector3 point)
        {
            if (!TryGetParts(key, out var parts, out _)) return false;
            foreach (var b in parts) if (b.Contains(new Vector3(point.x, b.center.y, point.z))) return true;
            return false;
        }
        bool TargetContains(string key, RectTransform actual)
        {
            if (!byKey.TryGetValue(key, out var binding) || !binding.uiTarget) return false;
            return actual == binding.uiTarget || actual.IsChildOf(binding.uiTarget);
        }

        bool TargetMatches(string key, RectTransform actual) =>
            byKey.TryGetValue(key, out var binding) && binding.uiTarget && actual == binding.uiTarget;

        public void ReportSuccess(string targetKey, string signal, GameObject target = null)
        {
            if (!IsGuiding || currentStep == null) return;
            if (!CanPerformAction(targetKey, target)) return;
            bool complete = currentStep.completionMode == TutorialCompletionMode.TargetClick && signal == TutorialSignals.TargetClicked ||
                currentStep.completionMode == TutorialCompletionMode.DragDrop && signal == "DropAccepted" ||
                currentStep.completionMode == TutorialCompletionMode.ExternalSignal && signal == currentStep.completionSignal;
            if (complete) Completed?.Invoke(currentStep);
        }

        // Spotlight-local rect for TutorialPointer. "a|b" tries each key in order; false when none is on screen.
        public bool TryGetArea(string key, out Rect area) => TryGetArea(key, out area, out _);
        public bool TryGetArea(string key, out Rect area, out string chosen)
        {
            area = default; chosen = null;
            if (string.IsNullOrWhiteSpace(key)) return false;
            foreach (var option in Options(key))
            {
                int before = screenAreas.Count, rounds = roundAreas.Count;
                if (AddArea(option) == 0) continue;
                area = screenAreas[before];
                for (int i = before + 1; i < screenAreas.Count; i++)
                    area = Rect.MinMaxRect(Mathf.Min(area.xMin, screenAreas[i].xMin), Mathf.Min(area.yMin, screenAreas[i].yMin),
                        Mathf.Max(area.xMax, screenAreas[i].xMax), Mathf.Max(area.yMax, screenAreas[i].yMax));
                // Only measured: the drawn areas come from RefreshAreas.
                screenAreas.RemoveRange(before, screenAreas.Count - before); roundAreas.RemoveRange(rounds, roundAreas.Count - rounds);
                chosen = option;
                return true;
            }
            return false;
        }

        public bool HasTarget(string key) => !string.IsNullOrWhiteSpace(key) && (TutorialKeys.IsRuntime(key) || TutorialKeys.IsEditorArea(key) ||
            Array.Exists(targets, binding => binding != null && binding.key == key && (binding.allowRuntimeTarget || binding.uiTarget || binding.worldTarget)));
        public bool HasRuntimeTarget(string key) => !string.IsNullOrWhiteSpace(key) &&
            (TutorialKeys.IsRuntime(key) || byKey.TryGetValue(key, out var binding) && binding.allowRuntimeTarget);

        bool ContainsKey(string key)
        {
            foreach (var k in currentStep.targetKeys) if (k == key || k == "*") return true;
            return false;
        }
    }
}
