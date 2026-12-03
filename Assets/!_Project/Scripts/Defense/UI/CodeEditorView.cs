using System;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The code editor's view (UI/Modules/CodeEditorUI.prefab, under the scene's CodeEditorCanvas, scaled from 1600×900): the
    // editor window (RobotCodeEditor) with the block coding panel, its title, 닫기, 비우기, the
    // tutorial's hint button and popup (a picture of its blocks, or its code as coloured Python text, under a title) and the
    // robot stats card. It shows what its controller (DefenseCodeEditor) gives it and raises the buttons' clicks; layout,
    // colours, fonts and sprites are the prefab's (the hint popup takes its picture's or its text's size), except the hint's
    // window, drawn here at run time (BuildHintWindow): a window of its own that is dragged by its title bar and closes on a
    // press off it.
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
            // Where the player dragged the hint lasts while the editor stays open (2026-12-03); closed, it goes back to its place.
            if (!shown && popupRect) popupRect.anchoredPosition = hintHome;
            if (window) window.SetActive(shown);
        }
        public void SetTitle(string text) { if (title) title.text = text; }
        public void ShowStats(bool shown) { if (statsCard) statsCard.gameObject.SetActive(shown); }
        public void ShowHintButton(bool shown) { if (hint) hint.gameObject.SetActive(shown); }
        // Opened, the popup shows 디버's gate first (play feedback: the hint at once skipped the thinking); 보기 shows the hint.
        // withGate false: the hint itself, the gate once passed (2026-12-03, StageProgress.HintGatePassed).
        public void ShowHintPopup(bool shown, bool withGate = true)
        {
            Ready();
            if (!hintPopup) return;
            if (shown && !hintPopup.activeSelf) revealed = !hintGate || !withGate;
            hintPopup.SetActive(shown);
            if (hintDim) hintDim.gameObject.SetActive(shown);
            if (shown) Layout();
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
            if (gate)
            {
                if (hintText) hintText.gameObject.SetActive(false);
                if (hintPicture) hintPicture.gameObject.SetActive(false);
                if (popupRect) { popupRect.sizeDelta = ((RectTransform)hintGate.transform).sizeDelta; KeepOnScreen(); }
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
            KeepOnScreen(); // a bigger hint (another tab, another robot) may reach past the screen where the player left it
        }
        static Vector2 Ceil(Vector2 v) => new Vector2(Mathf.Ceil(v.x), Mathf.Ceil(v.y)); // the text's box never a hair short of it

        // The hint window (2026-12-03, '힌트 창이랑 블럭코딩창의 구분이 잘 안 가. 대비를 높인다는 쪽으로 구분이 조금 더 가게 해줘'): the
        // popup wore the code area's own art (CodeWorkspace: dark navy, the dot grid) round a picture of that same area, under a
        // sky title, so it read as one more part of the code area. Now it is a window over it: a soft drop shadow, a Sunny frame
        // whose top is the title bar (the title in Ink, grip dots, ✕), a slate body clearly lighter than the code area, and in it
        // a dark well, the pictures' own backdrop, that the blocks' picture (or the Python text in its dark-tab colours) sits in as
        // before; the editor behind it dims a little while it is open. The prefab's frame and its sky Outline are switched off.
        const float Border = 3, Corner = 12, WellPad = 6, WellCorner = 8, ShadowSoft = 18, ShadowDrop = 8;
        // The title's room on the bar: the grip dots on the left, ✕ on the right.
        const float TitleLeft = 34, TitleRight = 40, GripDot = 4, GripStep = 7, CloseSize = 26, CloseStroke = 14;
        // The body, #34486C, against the code area's #18232E; the well, #070E17, the hint pictures' own backdrop. In the linear
        // colour space a black at α .45 darkens the editor by about a quarter on screen (the spotlight needed .92 for 70%).
        static readonly Color FrameColor = UITheme.Sunny, BodyColor = UITheme.Hex(0x34486C), WellColor = UITheme.Hex(0x070E17),
            ShadowColor = new Color(0, 0, 0, .7f), DimColor = new Color(0, 0, 0, .45f),
            GripColor = new Color(UITheme.Ink.r, UITheme.Ink.g, UITheme.Ink.b, .55f), CloseChipColor = new Color(UITheme.Ink.r, UITheme.Ink.g, UITheme.Ink.b, .14f);
        // Window edge to the picture or text: the frame, the body's room, the well's margin.
        float ContentInset => Border + hintPad + WellPad;
        RectTransform popupRect, hintChrome;
        Image hintDim;
        Vector2 hintHome;
        void BuildHintWindow()
        {
            popupRect = (RectTransform)hintPopup.transform;
            hintHome = popupRect.anchoredPosition;
            if (hintPopup.TryGetComponent<Image>(out var frame)) frame.enabled = false;
            if (hintPopup.TryGetComponent<Outline>(out var outline)) outline.enabled = false;

            // The dim: right under the popup, over the rest of the editor; only seen, never in the way of a click.
            hintDim = Picture("HintDim", popupRect.parent, null, DimColor);
            Stretch(hintDim.rectTransform, Vector2.zero, Vector2.zero);
            hintDim.transform.SetSiblingIndex(popupRect.GetSiblingIndex());
            hintDim.gameObject.SetActive(hintPopup.activeSelf);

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
            // ✕ on its right, closing the hint as a press off it does.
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
            popupRect.anchoredPosition = at + grab;
            KeepOnScreen();
        }
        bool InWindowSpace(Vector2 screen, Camera camera, out Vector2 local)
        {
            local = default;
            return popupRect.parent is RectTransform parent && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, camera, out local);
        }
        // At least the title bar stays on the screen, all of it (the body may hang off the bottom); 디버's gate, all of it.
        void KeepOnScreen()
        {
            if (!popupRect || !(popupRect.parent is RectTransform parent)) return;
            var canvas = popupRect.GetComponentInParent<Canvas>(true);
            if (!canvas) return;
            var corners = new Vector3[4];
            ((RectTransform)canvas.rootCanvas.transform).GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]), max = parent.InverseTransformPoint(corners[2]);
            var r = popupRect.rect; Vector2 at = popupRect.localPosition;
            float left = at.x + r.xMin, right = at.x + r.xMax, top = at.y + r.yMax;
            float kept = hintGate && !revealed ? r.height : Border + hintTitleHeight;
            var shift = Vector2.zero;
            if (right - left > max.x - min.x || left < min.x) shift.x = min.x - left;
            else if (right > max.x) shift.x = max.x - right;
            if (top > max.y) shift.y = max.y - top;
            else if (top - kept < min.y) shift.y = min.y - (top - kept);
            if (shift != Vector2.zero) popupRect.anchoredPosition += shift;
        }

        // A press anywhere off the open hint closes it (2026-12-03, '힌트창 밖을 클릭하면 그 힌트 안 보이게 해줘'), 디버's gate too.
        // Read from the pointer itself, not from the UI's raycasts: in a lesson the tutorial's spotlight (TutorialOverlay, over
        // this canvas) takes the clicks off its targets, and a press there is off the hint as well. A press on the window
        // (its title bar's drag, 보기, ✕, the picture; the wheel is no press) keeps it, and so does one on 힌트, whose click then
        // toggles it shut (closed here on the press, its release would open it again). The press still goes on to what it
        // landed on (a block, a tab, a button), as it did; TutorialDialogueInput, earlier in the frame, saw the hint open and
        // does not count it as a click for 디버's next line.
        const float OutsideSlack = 4; // the frame's soft edge
        void Update()
        {
            if (!hintPopup || !hintPopup.activeInHierarchy) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            var at = pointer.position.ReadValue();
            if (Over(popupRect, at, OutsideSlack) || hint && hint.gameObject.activeInHierarchy && Over((RectTransform)hint.transform, at, 0)) return;
            ShowHintPopup(false);
        }
        static bool Over(RectTransform rect, Vector2 screen, float slack)
        {
            if (!rect) return false;
            var canvas = rect.GetComponentInParent<Canvas>(true);
            var root = canvas ? canvas.rootCanvas : null;
            var camera = root && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, camera, out var local)) return false;
            var r = rect.rect;
            return local.x >= r.xMin - slack && local.x <= r.xMax + slack && local.y >= r.yMin - slack && local.y <= r.yMax + slack;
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
}
