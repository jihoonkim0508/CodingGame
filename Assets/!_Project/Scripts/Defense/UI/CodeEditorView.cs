using System;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The code editor's view (UI/Modules/CodeEditorUI.prefab, under the scene's CodeEditorCanvas, scaled from 1600×900): the
    // editor window (RobotCodeEditor) with the block coding panel, its title, 닫기, 비우기, the
    // tutorial's hint button and popup (a picture of its blocks, or its code as coloured Python text, under a title) and the
    // robot stats card. It shows what its controller (DefenseCodeEditor) gives it and raises the buttons' clicks; layout,
    // colours, fonts and sprites are the prefab's (the hint popup takes its picture's or its text's size), except the hint's
    // window, drawn here at run time (BuildHintWindow): a window of its own that is dragged by its title bar, scaled by the
    // grip in its bottom-right corner (or Ctrl + the wheel over it), and closes only by its ✕ or 힌트 again (or with the
    // editor), not on a press off it, and leaves the editor behind it undimmed.
    public sealed class CodeEditorView : MonoBehaviour
    {
        [SerializeField, Tooltip("The editor window, shown while a robot's code (or the team board) is open")] GameObject window;
        [SerializeField] CommandCodingPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField, Tooltip("닫기, 비우기 and the tutorial's hint")] Button close, clear, hint;
        [SerializeField] GameObject hintPopup;
        [SerializeField, Tooltip("The hint's code as coloured Python text (rich text on)")] TMP_Text hintText;
        [SerializeField, Tooltip("Shown instead of the text when the hint's code has a picture for the tab (TutorialHintPictures)")] Image hintPicture;
        [SerializeField] TMP_Text hintTitle;
        [SerializeField, Tooltip("Shown first when the hint opens (HintPopup/Gate: 디버 asks to think first); its 보기 shows the hint")] GameObject hintGate;
        [SerializeField] Button hintReveal;
        [SerializeField, Tooltip("The gate's 닫기: closes the popup")] Button hintClose;
        [SerializeField, Tooltip("Room round the hint's dark well inside the window's body, and the height of the window's title bar")] float hintPad = 12, hintTitleHeight = 38;
        [SerializeField, Tooltip("The largest the picture (captured at 1080p) or text is drawn")] Vector2 hintMax = new Vector2(760, 640);
        [SerializeField] DefenseRobotStatsCard statsCard;

        public event Action CloseClicked, ClearClicked, HintClicked;
        // 보기 on 디버's gate (DefenseCodeEditor keeps it: StageProgress.HintGatePassed).
        public event Action RevealClicked;
        public CommandCodingPanel Panel => panel;
        public bool IsOpen => window && window.activeSelf;
        public bool HintOpen => hintPopup && hintPopup.activeSelf;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (clear) clear.onClick.AddListener(() => ClearClicked?.Invoke());
            if (hint) hint.onClick.AddListener(() => HintClicked?.Invoke());
            if (hintReveal) hintReveal.onClick.AddListener(RevealHint);
            if (hintClose) hintClose.onClick.AddListener(() => ShowHintPopup(false));
            if (hintPopup) BuildHintWindow();
        }
        public void Show(bool shown)
        {
            Ready();
            if (!shown) EndHintResize();
            // Where the player dragged the hint lasts while the editor stays open (2026-12-03); closed, it goes back to its place
            // (the code area's corner as it next opens: DockHint). Its size, the player's scale, stays (KeptHintScale).
            if (!shown && popupRect) { popupRect.anchoredPosition = hintHome; hintMoved = false; }
            if (window) window.SetActive(shown);
        }
        public void SetTitle(string text) { if (title) title.text = text; }
        // Without the stats (the library: no robot either, so no preview over them) the block list and the code area take
        // that column (2026-12-05, '왼쪽에 빈공간 없애'): their room is from the stats card's left edge to the list's, as authored.
        public void ShowStats(bool shown)
        {
            if (!statsCard) return;
            statsCard.gameObject.SetActive(shown);
            if (!panel || !panel.BlockList) return;
            float Left(RectTransform part) { part.GetWorldCorners(corners); return panel.transform.InverseTransformPoint(corners[0]).x; }
            statsRoom ??= Left(panel.BlockList) - Left((RectTransform)statsCard.transform); // first asked before any LeftRoom
            panel.LeftRoom = shown ? 0 : statsRoom.Value;
        }
        float? statsRoom;
        readonly Vector3[] corners = new Vector3[4];
        public void ShowHintButton(bool shown) { if (hint) hint.gameObject.SetActive(shown); }
        // Opened, the popup shows 디버's gate first (play feedback: the hint at once skipped the thinking); 보기 shows the hint.
        // withGate false: the hint itself, the gate once passed (2026-12-03, StageProgress.HintGatePassed).
        public void ShowHintPopup(bool shown, bool withGate = true)
        {
            Ready();
            if (!hintPopup) return;
            // Opened, at the player's scale (the last one kept, whichever hint it was set on).
            bool opening = shown && !hintPopup.activeSelf;
            if (opening) { revealed = !hintGate || !withGate; hintScale = KeptHintScale; }
            if (!shown) EndHintResize();
            hintPopup.SetActive(shown);
            if (shown) Layout();
            if (opening && !hintMoved) DockHint();
        }
        // Opened snug in the code area's top-right corner (2026-12-04, '힌트 키면 저 사진 처럼 끝 부분 맞춰서 나타나게 해줘'): the
        // window's top-right corner on the code area's (the blocks' or the Python text's, CommandCodingPanel.CodeArea), under the
        // editor's top bar and its 파이썬 tab, at any canvas size and window scale (the corner found in the popup's parent's
        // space, the window's corner as scaled). It opened at a fixed place off the canvas's corner (hintHome), 10 units past the
        // editor's right edge. Dragged by its title bar, it stays where the player left it while the editor is open (hintMoved).
        bool hintMoved;
        readonly Vector3[] areaCorners = new Vector3[4];
        void DockHint()
        {
            var area = panel ? panel.CodeArea : null;
            if (!popupRect || !area || !(popupRect.parent is RectTransform parent)) return;
            area.GetWorldCorners(areaCorners);
            Vector2 corner = parent.InverseTransformPoint(areaCorners[2]);
            var r = popupRect.rect;
            popupRect.anchoredPosition += corner - ((Vector2)popupRect.localPosition + new Vector2(r.xMax, r.yMax) * popupRect.localScale.x);
            KeepOnScreen(true);
        }
        public bool HintRevealed => HintOpen && revealed;
        public void RevealHint() { revealed = true; Layout(); RevealClicked?.Invoke(); }
        bool revealed;
        string hintCode = "", hintHeading = ""; Sprite hintSprite;
        // The hint's picture (when it has one), or its code as Python text in the Python tab's colours, under the title; the
        // popup takes the picture's or the text's size.
        public void SetHint(string code, Sprite picture, string title)
        {
            Ready();
            hintCode = code ?? ""; hintSprite = picture; hintHeading = title ?? "";
            Layout();
        }
        void Layout()
        {
            string code = hintCode, title = hintHeading; var picture = hintSprite;
            bool gate = hintGate && !revealed;
            if (hintGate) hintGate.SetActive(gate);
            if (hintTitle) hintTitle.gameObject.SetActive(!gate);
            // The gate is its own dialogue box (디버's card): the window's frame, title bar and shadow show only round the hint.
            if (hintChrome) hintChrome.gameObject.SetActive(!gate);
            if (resizeGrip) resizeGrip.gameObject.SetActive(!gate);
            if (gate)
            {
                if (hintText) hintText.gameObject.SetActive(false);
                if (hintPicture) hintPicture.gameObject.SetActive(false);
                if (popupRect) { popupRect.sizeDelta = ((RectTransform)hintGate.transform).sizeDelta; ApplyScale(); KeepOnScreen(true); }
                return;
            }
            if (hintText) { hintText.text = picture ? "" : PythonTreeParser.Colorize(code); hintText.gameObject.SetActive(!picture); }
            if (hintPicture) { hintPicture.sprite = picture; hintPicture.gameObject.SetActive(picture); }
            if (hintTitle) hintTitle.text = title;
            if (!popupRect) return;
            var size = picture ? picture.rect.size : hintText ? Vector2.Max(Vector2.one, hintText.GetPreferredValues(hintText.text)) : Vector2.one;
            size = Ceil(size * Mathf.Min(1, hintMax.x / size.x, hintMax.y / size.y));
            // The window round it: the well's margin, the body's room and the frame on every side, the title bar on top.
            float side = ContentInset;
            var windowSize = size + new Vector2(2 * side, 2 * side + hintTitleHeight);
            // At least as wide as the title on one line between the grip and ✕ (a slash() hint wrapped it over the code).
            if (hintTitle) windowSize.x = Mathf.Max(windowSize.x, Mathf.Ceil(hintTitle.GetPreferredValues(title).x) + 4 + 2 * Border + TitleLeft + TitleRight);
            popupRect.sizeDelta = windowSize;
            // At the player's scale (round the popup's pivot, its top-right corner, where it opens), as much of it as fits; and
            // all of it on the screen, so its grip stays in reach: a bigger hint (another tab, another robot) or a bigger scale
            // may reach past the screen where the player left it.
            ApplyScale();
            KeepOnScreen(true);
        }
        static Vector2 Ceil(Vector2 v) => new Vector2(Mathf.Ceil(v.x), Mathf.Ceil(v.y)); // the text's box never a hair short of it

        // The hint window (2026-12-03, '힌트 창이랑 블럭코딩창의 구분이 잘 안 가. 대비를 높인다는 쪽으로 구분이 조금 더 가게 해줘'): the
        // popup wore the code area's own art (CodeWorkspace: dark navy, the dot grid) round a picture of that same area, under a
        // sky title, so it read as one more part of the code area. Now it is a window over it: a soft drop shadow, a Sunny frame
        // whose top is the title bar (the title in Ink, grip dots, ✕), a slate body clearly lighter than the code area, and in it
        // a dark well, the pictures' own backdrop, that the blocks' picture (or the Python text in its dark-tab colours) sits in as
        // before. The prefab's frame and its sky Outline are switched off. The editor behind it no longer dims while it is open
        // (2026-12-04, '힌트가 뜨면 뒤에 어두워지는데 그것도 없애줘'): the window's own frame and drop shadow set it apart.
        const float Border = 3, Corner = 12, WellPad = 6, WellCorner = 8, ShadowSoft = 18, ShadowDrop = 8;
        // The title's room on the bar: the grip dots on the left, ✕ on the right.
        const float TitleLeft = 34, TitleRight = 40, GripDot = 4, GripStep = 7, CloseSize = 26, CloseStroke = 14;
        // The body, #34486C, against the code area's #18232E; the well, #070E17, the hint pictures' own backdrop.
        static readonly Color FrameColor = UITheme.Sunny, BodyColor = UITheme.Hex(0x34486C), WellColor = UITheme.Hex(0x070E17),
            ShadowColor = new Color(0, 0, 0, .7f),
            GripColor = new Color(UITheme.Ink.r, UITheme.Ink.g, UITheme.Ink.b, .55f), CloseChipColor = new Color(UITheme.Ink.r, UITheme.Ink.g, UITheme.Ink.b, .14f);
        // Window edge to the picture or text: the frame, the body's room, the well's margin.
        float ContentInset => Border + hintPad + WellPad;
        RectTransform popupRect, hintChrome;
        Vector2 hintHome;
        void BuildHintWindow()
        {
            popupRect = (RectTransform)hintPopup.transform;
            hintHome = popupRect.anchoredPosition;
            if (hintPopup.TryGetComponent<Image>(out var frame)) frame.enabled = false;
            if (hintPopup.TryGetComponent<Outline>(out var outline)) outline.enabled = false;

            // Behind the prefab's text, picture, title and gate.
            hintChrome = Node("Window", popupRect); hintChrome.SetSiblingIndex(0); Stretch(hintChrome, Vector2.zero, Vector2.zero);
            Stretch(Picture("Shadow", hintChrome, ShadowSprite, ShadowColor).rectTransform,
                new Vector2(-ShadowSoft, -ShadowSoft - ShadowDrop), new Vector2(ShadowSoft, ShadowSoft - ShadowDrop));
            // The frame takes the clicks on the window, so none falls through to the blocks under it.
            var frameImage = Picture("Frame", hintChrome, RoundSprite(Corner), FrameColor);
            frameImage.raycastTarget = true; Stretch(frameImage.rectTransform, Vector2.zero, Vector2.zero);
            Stretch(Picture("Body", hintChrome, RoundSprite(Corner - Border), BodyColor).rectTransform,
                new Vector2(Border, Border), new Vector2(-Border, -Border - hintTitleHeight));
            float well = Border + hintPad;
            Stretch(Picture("Well", hintChrome, RoundSprite(WellCorner), WellColor).rectTransform,
                new Vector2(well, well), new Vector2(-well, -well - hintTitleHeight));

            // The title bar: the frame's Sunny top, a clear strip over it that takes the drags (HintWindowHandle).
            var bar = Picture("TitleBar", hintChrome, null, Color.clear); bar.raycastTarget = true;
            var barRect = bar.rectTransform; barRect.anchorMin = new Vector2(0, 1); barRect.anchorMax = Vector2.one;
            barRect.offsetMin = new Vector2(0, -Border - hintTitleHeight); barRect.offsetMax = Vector2.zero;
            bar.gameObject.AddComponent<HintWindowHandle>().view = this;
            // Six grip dots on its left: something to hold.
            for (int i = 0; i < 6; i++)
            {
                var dot = Picture("Grip", barRect, RoundSprite(GripDot / 2), GripColor).rectTransform;
                dot.anchorMin = dot.anchorMax = new Vector2(0, .5f); dot.sizeDelta = new Vector2(GripDot, GripDot);
                dot.anchoredPosition = new Vector2(Border + 13 + i % 2 * GripStep, (i / 2 - 1) * GripStep);
            }
            // ✕ on its right: what closes the hint, as 힌트 again does (2026-12-04, '엑스를 눌러야만 없어지게 바꿔줘').
            var chip = Picture("Close", barRect, RoundSprite(CloseSize / 2), CloseChipColor); chip.raycastTarget = true;
            var chipRect = chip.rectTransform; chipRect.anchorMin = chipRect.anchorMax = new Vector2(1, .5f);
            chipRect.sizeDelta = new Vector2(CloseSize, CloseSize); chipRect.anchoredPosition = new Vector2(-Border - TitleRight / 2, 0);
            foreach (float angle in new[] { 45f, -45f })
            {
                var stroke = Picture("X", chipRect, null, UITheme.Ink).rectTransform;
                stroke.sizeDelta = new Vector2(CloseStroke, 3); stroke.localRotation = Quaternion.Euler(0, 0, angle);
            }
            var closeButton = chip.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = chip; closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            closeButton.onClick.AddListener(() => ShowHintPopup(false));

            // The title between the grip and ✕, in Ink on the Sunny bar (it was sky blue on the navy).
            if (hintTitle)
            {
                var t = hintTitle.rectTransform;
                t.anchorMin = new Vector2(0, 1); t.anchorMax = Vector2.one; t.pivot = new Vector2(.5f, .5f);
                t.offsetMin = new Vector2(Border + TitleLeft, -Border - hintTitleHeight); t.offsetMax = new Vector2(-Border - TitleRight, 0);
                hintTitle.color = UITheme.Ink; hintTitle.raycastTarget = false;
                hintTitle.horizontalAlignment = HorizontalAlignmentOptions.Left; hintTitle.verticalAlignment = VerticalAlignmentOptions.Middle;
                hintTitle.textWrappingMode = TextWrappingModes.NoWrap;
            }
            // The code or its picture in the well, WellPad in from its edge.
            float side = ContentInset;
            if (hintText) Stretch(hintText.rectTransform, new Vector2(side, side), new Vector2(-side, -side - hintTitleHeight));
            if (hintPicture) Stretch(hintPicture.rectTransform, new Vector2(side, side), new Vector2(-side, -side - hintTitleHeight));

            // The resize grip in the bottom-right corner (2026-12-04): three Sunny strokes, the frame's colour, across the body's
            // corner outside the well, shorter towards the corner, under a clear square that takes the drags (HintWindowGrip).
            // Inside the window's rect and under the popup, so a lesson lets it through and 디버 leaves a drag on it alone
            // (HintWindowContains, InHintWindow); the popup's last child, over the picture or text and 디버's gate (hidden with it).
            var grip = Picture("ResizeGrip", popupRect, null, Color.clear); grip.raycastTarget = true;
            resizeGrip = grip.rectTransform;
            resizeGrip.anchorMin = resizeGrip.anchorMax = resizeGrip.pivot = new Vector2(1, 0);
            resizeGrip.sizeDelta = new Vector2(GripHit, GripHit); resizeGrip.anchoredPosition = Vector2.zero;
            foreach (float reach in new[] { 4f, 9f, 14f })
            {
                var stroke = Picture("Stroke", resizeGrip, RoundSprite(GripStroke / 2), FrameColor).rectTransform;
                stroke.anchorMin = stroke.anchorMax = new Vector2(1, 0);
                stroke.sizeDelta = new Vector2(reach * Mathf.Sqrt(2), GripStroke); stroke.localRotation = Quaternion.Euler(0, 0, 45);
                stroke.anchoredPosition = new Vector2(-GripInset - reach / 2, GripInset + reach / 2); // from (-inset - reach, inset) to (-inset, inset + reach)
            }
            grip.gameObject.AddComponent<HintWindowGrip>().view = this;
            // Ctrl + the wheel anywhere over the window scales it too (nothing over the popup took the wheel before; the code
            // area's own wheel zoom is on its Viewport, under the window, and the map's is off while the editor is open).
            hintPopup.AddComponent<HintWindowWheel>().view = this;
        }

        // Dragging the title bar carries the window (2026-12-03, '힌트창의 경우 그냥 띄워져 있는데 창 형식으로 이동할 수 있게 만들어줘
        // (예시: 퓨어래프)'), as PureRef's floating windows go: it follows the pointer from where the bar was taken, and stays
        // there while the editor is open (Show(false) puts it back).
        Vector2 grab; bool dragging;
        internal void BeginHintDrag(PointerEventData data)
        {
            dragging = false;
            if (!popupRect || data.button != PointerEventData.InputButton.Left || !InWindowSpace(data.pressPosition, data.pressEventCamera, out var at)) return;
            grab = popupRect.anchoredPosition - at; dragging = true;
        }
        internal void DragHint(PointerEventData data)
        {
            if (!dragging || !InWindowSpace(data.position, data.pressEventCamera, out var at)) return;
            popupRect.anchoredPosition = at + grab; hintMoved = true;
            KeepOnScreen();
        }
        bool InWindowSpace(Vector2 screen, Camera camera, out Vector2 local)
        {
            local = default;
            return popupRect.parent is RectTransform parent && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, camera, out local);
        }
        // At least the title bar stays on the screen, all of it (the body may hang off the bottom, dragged there by the title
        // bar); 디버's gate, and the window laid out again or scaled (whole: its grip in reach), all of it. As scaled.
        void KeepOnScreen(bool whole = false)
        {
            if (!CanvasBox(out var min, out var max)) return;
            float s = popupRect.localScale.x;
            var r = popupRect.rect; Vector2 at = popupRect.localPosition;
            float left = at.x + r.xMin * s, right = at.x + r.xMax * s, top = at.y + r.yMax * s;
            float kept = (whole || hintGate && !revealed ? r.height : Border + hintTitleHeight) * s;
            var shift = Vector2.zero;
            if (right - left > max.x - min.x || left < min.x) shift.x = min.x - left;
            else if (right > max.x) shift.x = max.x - right;
            if (top > max.y) shift.y = max.y - top;
            else if (top - kept < min.y) shift.y = min.y - (top - kept);
            if (shift != Vector2.zero) popupRect.anchoredPosition += shift;
        }
        // The root canvas's corners in the popup's parent's space.
        readonly Vector3[] canvasCorners = new Vector3[4];
        bool CanvasBox(out Vector2 min, out Vector2 max)
        {
            min = max = default;
            if (!popupRect || !(popupRect.parent is RectTransform parent)) return false;
            var canvas = popupRect.GetComponentInParent<Canvas>(true);
            if (!canvas) return false;
            ((RectTransform)canvas.rootCanvas.transform).GetWorldCorners(canvasCorners);
            min = parent.InverseTransformPoint(canvasCorners[0]); max = parent.InverseTransformPoint(canvasCorners[2]);
            return true;
        }

        // Resizing (2026-12-04, '이 창 크기 조정 가능하게 해줘 전체 사이즈가 크고 작게 최소 크기 최대 크기 정해주고'): the grip in the
        // bottom-right corner, or Ctrl + the wheel over the window, scales the whole window, frame, title bar, picture or text
        // together. It is the popup's localScale over the size its content gives it (Layout), so the layout stays as it is and
        // TMP's text stays sharp; the picture is as sharp as at its own size. A drag keeps the window's top-left corner where it
        // was and brings its bottom-right corner as near the pointer as a uniform scale can (along the window's diagonal);
        // reaching the canvas's edge the window slides back instead (KeepOnScreen, whole). The scale is the player's for every
        // hint after, another tab or robot, closed and opened, the next launch too (PlayerPrefs, as the sound settings and the
        // gate's 보기 are: KeptHintScale), and what is kept is what was seen.
        // The bounds, times the size the content gives: HintScaleMin keeps the title (22) 13.2 high, the Python text (18) 10.8,
        // and the smallest picture (149×92) in a window of about 190×105; HintScaleMax gives the Python text 29, and a picture
        // 1.6 times its size. And never more than fits the canvas, ScreenMargin round it: the tallest picture (772 px, drawn 640
        // high in a 720-high window) fits a 1600×900 canvas only to about 1.23, the widest (923×752) to about 1.26 (HintScaleFit).
        public const float HintScaleMin = .6f, HintScaleMax = 1.6f;
        const float ScreenMargin = 8, WheelStep = 1.1f;
        // The grip: its square (inside the frame's corner), its strokes' inset from the window's edge (clear of the body's rounded
        // corner) and their thickness.
        const float GripHit = 26, GripInset = 6, GripStroke = 2;
        const string HintScaleKey = "CodingGame.Hint.WindowScale";
        public static float KeptHintScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(HintScaleKey, 1), HintScaleMin, HintScaleMax);
            set { PlayerPrefs.SetFloat(HintScaleKey, Mathf.Clamp(value, HintScaleMin, HintScaleMax)); PlayerPrefs.Save(); }
        }
        float hintScale = 1; // the player's, from KeptHintScale as the hint opens; HintWindowScale is what is shown of it
        RectTransform resizeGrip;
        // The open window's scale as shown: the player's, no more than HintScaleFit; 1 for 디버's gate (not the hint's window).
        public float HintWindowScale => popupRect ? popupRect.localScale.x : 1;
        // The largest scale at which the hint's window, at its present size, fits the canvas.
        public float HintScaleFit
        {
            get
            {
                if (!popupRect || !CanvasBox(out var min, out var max)) return HintScaleMax;
                var size = popupRect.rect.size;
                return Mathf.Min((max.x - min.x - 2 * ScreenMargin) / Mathf.Max(1, size.x), (max.y - min.y - 2 * ScreenMargin) / Mathf.Max(1, size.y));
            }
        }
        void ApplyScale()
        {
            if (!popupRect) return;
            float s = hintGate && !revealed ? 1 : Mathf.Min(hintScale, HintScaleFit);
            popupRect.localScale = new Vector3(s, s, 1);
        }
        // Scales the open hint (Ctrl + the wheel, and the Editor check) with its top-left corner where it is, and keeps the scale.
        public void ScaleHint(float scale)
        {
            if (!popupRect || !HintRevealed) return;
            ScaleHint(scale, TopLeft());
            KeepHintScale();
        }
        // The one way the scale changes: kept within HintScaleMin and HintScaleMax (and shown no bigger than fits), with the
        // window's top-left corner at topLeft (in the parent's space), all of it on the screen.
        void ScaleHint(float scale, Vector2 topLeft)
        {
            hintScale = Mathf.Clamp(scale, HintScaleMin, HintScaleMax);
            ApplyScale();
            popupRect.anchoredPosition += topLeft - TopLeft();
            KeepOnScreen(true);
        }
        // What is kept is the scale shown (a drag past the fit keeps the fit), for the next hint and the next launch.
        void KeepHintScale()
        {
            hintScale = Mathf.Clamp(HintWindowScale, HintScaleMin, HintScaleMax);
            KeptHintScale = hintScale;
        }
        Vector2 TopLeft()
        {
            var r = popupRect.rect;
            return (Vector2)popupRect.localPosition + new Vector2(r.xMin, r.yMax) * popupRect.localScale.x;
        }
        // A drag on the grip: from the window's top-left corner as it was taken, the scale at which its bottom-right corner is
        // nearest the pointer (the pointer's place along the unscaled diagonal), less the grip's own offset from the corner
        // where it was taken, so the window does not jump.
        Vector2 resizeFrom; float resizeGrab; bool resizing;
        internal void BeginHintResize(PointerEventData data)
        {
            resizing = false;
            if (!popupRect || !HintRevealed || data.button != PointerEventData.InputButton.Left || !InWindowSpace(data.pressPosition, data.pressEventCamera, out var at)) return;
            resizeFrom = TopLeft();
            resizeGrab = HintWindowScale - Along(at);
            resizing = true;
        }
        internal void ResizeHint(PointerEventData data)
        {
            if (!resizing || !HintRevealed || !InWindowSpace(data.position, data.pressEventCamera, out var at)) return;
            ScaleHint(Along(at) + resizeGrab, resizeFrom);
        }
        // Let go (or the hint or the editor closed under the drag): the scale shown is kept.
        internal void EndHintResize()
        {
            if (!resizing) return;
            resizing = false;
            if (HintRevealed) KeepHintScale();
        }
        float Along(Vector2 at)
        {
            var r = popupRect.rect; var diagonal = new Vector2(r.width, -r.height);
            return Vector2.Dot(at - resizeFrom, diagonal) / Mathf.Max(1, diagonal.sqrMagnitude);
        }
        // Ctrl + the wheel over the window: a notch a step of WheelStep, as the code area's wheel zoom (CommandWorkspace).
        // Without Ctrl the wheel over the window does nothing, as before.
        internal void WheelHint(PointerEventData data)
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (resizing || keys == null || !keys.ctrlKey.isPressed || Mathf.Abs(data.scrollDelta.y) < .01f) return;
            ScaleHint(HintWindowScale * Mathf.Pow(WheelStep, Mathf.Sign(data.scrollDelta.y)));
        }

        // A press off the open hint no longer closes it (2026-12-04, '이 힌트 지금은 밖에 눌러도 없어지는데 엑스를 눌러야만 없어지게
        // 바꿔줘'; 2026-12-03 had it close on one): only its ✕, 힌트 again (a plain click: DefenseCodeEditor.ToggleHint) and the
        // editor closing (닫기, Esc, another robot: Show, Open) shut it, 디버's gate by its own 닫기 as well. It is the player's
        // own window, so in a lesson it stays usable: the tutorial's spotlight (TutorialOverlay, over this canvas) lets presses
        // over it through, and 디버's click-to-go-on leaves presses on it to it (TutorialDirector.OverHintWindow, InHintWindow).
        public bool HintWindowContains(Vector2 screen) => hintPopup && hintPopup.activeInHierarchy && Over(popupRect, screen);
        public bool InHintWindow(GameObject part) => part && hintPopup && hintPopup.activeInHierarchy && part.transform.IsChildOf(hintPopup.transform);
        static bool Over(RectTransform rect, Vector2 screen)
        {
            if (!rect) return false;
            var canvas = rect.GetComponentInParent<Canvas>(true);
            var root = canvas ? canvas.rootCanvas : null;
            var camera = root && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(rect, screen, camera);
        }

        static RectTransform Node(string name, Transform parent)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            return r;
        }
        static void Stretch(RectTransform r, Vector2 offsetMin, Vector2 offsetMax)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = offsetMin; r.offsetMax = offsetMax;
        }
        static Image Picture(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.sprite = sprite; image.type = sprite && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color; image.raycastTarget = false;
            return image;
        }

        // The window's shapes, made once, white (Image.color colours them), Texels a canvas unit so they stay sharp at 2560x1440:
        // a rounded rectangle sliced at its corners (radius in canvas units), and its shadow, soft for ShadowSoft round it.
        const int Texels = 2;
        static readonly System.Collections.Generic.Dictionary<float, Sprite> rounds = new System.Collections.Generic.Dictionary<float, Sprite>();
        static Sprite shadowSprite;
        static Sprite RoundSprite(float radius) => rounds.TryGetValue(radius, out var made) && made ? made : rounds[radius] = Rounded("Hint window round " + radius, radius, 0);
        static Sprite ShadowSprite => shadowSprite ? shadowSprite : shadowSprite = Rounded("Hint window shadow", Corner, ShadowSoft);
        static Sprite Rounded(string name, float radius, float soft)
        {
            float size = 2 * (radius + soft) + 2; // 2: a flat middle to stretch
            int n = Mathf.CeilToInt(size * Texels);
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            float inner = size * .5f - soft - radius; // the straight part's half length
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = Mathf.Abs((x + .5f) / Texels - size * .5f) - inner, py = Mathf.Abs((y + .5f) / Texels - size * .5f) - inner;
                    float d = new Vector2(Mathf.Max(px, 0), Mathf.Max(py, 0)).magnitude + Mathf.Min(Mathf.Max(px, py), 0) - radius; // < 0 inside
                    float a = soft > 0 ? (d <= 0 ? 1 : Mathf.Pow(1 - Mathf.Clamp01(d / soft), 2)) : Mathf.Clamp01(.5f - d * Texels);
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * a));
                }
            texture.SetPixels32(pixels); texture.Apply(false, true);
            float b = (radius + soft) * Texels;
            return Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100 * Texels, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
    }

    // The hint window's title bar (CodeEditorView.BuildHintWindow): a drag on it moves the window (CodeEditorView.DragHint).
    sealed class HintWindowHandle : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public CodeEditorView view;
        public void OnBeginDrag(PointerEventData data) { if (view) view.BeginHintDrag(data); }
        public void OnDrag(PointerEventData data) { if (view) view.DragHint(data); }
    }

    // The hint window's resize grip (bottom-right, CodeEditorView.BuildHintWindow): a drag on it scales the window
    // (CodeEditorView.ResizeHint), and letting go keeps the scale.
    sealed class HintWindowGrip : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public CodeEditorView view;
        public void OnBeginDrag(PointerEventData data) { if (view) view.BeginHintResize(data); }
        public void OnDrag(PointerEventData data) { if (view) view.ResizeHint(data); }
        public void OnEndDrag(PointerEventData data) { if (view) view.EndHintResize(); }
    }

    // On the hint popup: Ctrl + the wheel anywhere over the window scales it as its grip does (CodeEditorView.WheelHint).
    sealed class HintWindowWheel : MonoBehaviour, IScrollHandler
    {
        public CodeEditorView view;
        public void OnScroll(PointerEventData data) { if (view) view.WheelHint(data); }
    }
}
