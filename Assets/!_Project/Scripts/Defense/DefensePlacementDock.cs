using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    [DefaultExecutionOrder(200)]
    public sealed class DefensePlacementDock : MonoBehaviour
    {
        const float PreferredCardWidth = 152;
        const float CardGap = 12;

        [SerializeField] RectTransform roster, action, divider;
        [SerializeField] Button[] robots;
        int previousMask = -1;
        float previousWidth = -1, width, widthSpeed;
        TMPro.TMP_Text placed; // the header's 설치 n / 6대 label
        string headerText; float headerWidth;
        float textLeft, textWidth, textMiddle; // its drawn letters, from its pivot (CentreHeader)

        public void Configure(RectTransform list, RectTransform start, RectTransform rule, Button[] buttons)
        {
            roster = list; action = start; divider = rule; robots = buttons;
            previousMask = -1;
        }
        void OnEnable() { previousMask = -1; }
        void Start() // play only: the scene keeps no handle
        {
            placed = transform.Find("DeploymentCount")?.GetComponent<TMPro.TMP_Text>();
            if (action) MakeHandle((RectTransform)transform);
        }
        // The editor lays the dock out once (13차) so the scene shows it as the battle does; at run time it follows which robots
        // are on the deck.
        // Lifted off the screen's bottom by the next-wave tab's gap from the left edge (UpcomingTab x 24); the map's backdrop
        // shows under it (play feedback 2026-11-12).
        const float BottomGap = 24;
        // 2026-12-02 ('여백이 너무 많아'): the title is off and the message line is gone, so the dock is the header strip (the placed
        // count and robot limit stay in it, '설치제한은 표시되야해') over one row of cards, 12 under the strip, in every state (it was
        // 164 tall with 72 empty over the cards).
        const float Height = 128;
        // The whole dock drawn 1.3 times its laid-out size (2026-12-02 mockup: '창 자체를 조금 더 크게', its texts with it); the
        // layout below stays in its own units, the slide and the screen's width are measured in the parent's.
        const float Scale = 1.3f;
        // While a wave runs (or is paused) the dock slides down till only its header strip shows (Peek), and the strip opens and
        // closes it (DeckController closes it when a wave starts and opens it when the wave ends).
        // 2026-12-03 ('전투시작 전에 하단 바가 내려가지 않게 수정해줘'): outside a running wave (preparing before 전투 시작, the
        // result window, a wave retried or restarted) it stays up with its cards and 전투 시작: not Collapsible, the strip takes
        // no click and hides its arrow (the placed count stays), and Open(false) and Toggle leave it open. DeckController sets
        // Collapsible every frame; until it does (and in UI.unity, with no battle) the dock is held up.
        const float Peek = 32, SlideSeconds = .25f; // the strip with its placed count whole
        bool open = true, collapsible;
        float shown = 1; // 1 open, 0 closed
        public bool IsOpen => open;
        public bool Collapsible
        {
            get => collapsible;
            set { if (collapsible == value) return; collapsible = value; if (!value) open = true; ShowHandle(); }
        }
        public void Open(bool value) => open = value || !collapsible;
        public void Toggle() { if (collapsible) open = !open; }
        Button handle;
        Image strip;
        RectTransform arrow;
        // The arrow and the click only while the strip can lower the dock. Held up, the strip is the dock's plain background (a
        // press there passes to the dock's own image, as anywhere else on it), and the switched-off Button drops the keyboard's
        // focus, so Enter cannot press it either.
        void ShowHandle()
        {
            if (arrow) arrow.gameObject.SetActive(collapsible);
            if (strip) strip.raycastTarget = collapsible;
            if (handle) handle.interactable = collapsible;
            CentreHeader(); // the group with or without the arrow
        }
        // The header's arrow (while it shows) and placed count as one group, "▲ 설치 n / 6대", in the middle of the strip's
        // light band both ways (2026-12-04, '이거 가운데 정렬'). Was: the arrow in the middle, the count against the right end
        // (24 in) and its letters' middle 21.5 under the top. The band is RobotFormationDockPlain's sprite px 19..88 under its
        // top at 3 px a unit: 6.3..29.3 under the dock's top, middle 18 (where the arrow was); across, the sprite is even.
        // The arrow counts by its triangle (Kenney right.png: 64 of its 100 px, across the 20-wide arrow turned a quarter).
        const float BandMiddle = 18, ArrowSize = 20, ArrowFace = ArrowSize * .64f, ArrowGap = 6, HeaderInset = 24;
        // The count's letters are measured once per new text (as TargetView.CentreFolded does); the group is moved then and
        // when the arrow shows or hides. Both sit on the dock's middle, so its width easing moves neither.
        void CentreHeader()
        {
            if (placed && placed.isActiveAndEnabled && !ReferenceEquals(placed.text, headerText))
            {
                headerText = placed.text;
                placed.ForceMeshUpdate();
                var info = placed.textInfo;
                float xMin = float.MaxValue, xMax = float.MinValue;
                for (int i = 0; i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i];
                    if (!c.isVisible) continue;
                    xMin = Mathf.Min(xMin, c.bottomLeft.x); xMax = Mathf.Max(xMax, c.topRight.x);
                }
                // Up and down by the letters' top and baseline (2026-12-05, '상하 간격은 맞도록 전부 수정해'; was their glyph boxes).
                if (xMin > xMax || !CodingGame.UI.LabelCentre.Letters(placed, out float top, out float bottom)) xMin = xMax = top = bottom = 0;
                textLeft = xMin; textWidth = xMax - xMin; textMiddle = (top + bottom) / 2;
                headerWidth = textWidth + ArrowFace + ArrowGap + 2 * HeaderInset; // the group with the arrow, 24 to spare a side
            }
            float room = arrow && arrow.gameObject.activeSelf ? ArrowFace + ArrowGap : 0, left = -(room + textWidth) / 2;
            if (arrow) arrow.anchoredPosition = new Vector2(left + ArrowFace / 2, Peek / 2 - BandMiddle); // from the strip's middle
            if (!placed) return;
            var r = placed.rectTransform; // from the dock's top middle
            r.anchorMin = r.anchorMax = new Vector2(.5f, 1);
            r.anchoredPosition = new Vector2(left + room - textLeft, -BandMiddle - textMiddle);
        }
        public void Layout() { previousMask = -1; LateUpdate(); }
        void LateUpdate()
        {
            if (!roster || !action || robots == null || !(transform.parent is RectTransform parent)) return;
            var root = (RectTransform)transform;
            // Moved only while it slides (and once laid out): a settled dock leaves the canvas alone.
            float target = open ? 1 : 0;
            if (shown != target || previousMask < 0)
            {
                shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / SlideSeconds);
                root.anchoredPosition = new Vector2(0, Mathf.Lerp((Peek - Height) * Scale, BottomGap, Mathf.SmoothStep(0, 1, shown)));
                if (arrow) arrow.localEulerAngles = new Vector3(0, 0, open ? -90 : 90); // the Start icon points right: down to close, up to open
            }
            int mask = 0, count = 0;
            for (int i = 0; i < robots.Length; i++) if (robots[i] && robots[i].gameObject.activeSelf) { mask |= 1 << i; count++; }
            float available = Mathf.Max(360, parent.rect.width - 48);
            float gapWidth = Mathf.Max(0, count - 1) * CardGap, actionWidth = Mathf.Min(220, available / Scale * .29f);
            // 2026-12-03 ('좌우동적으로'): as wide as its cards and 전투 시작, and the header's arrow and count (CentreHeader).
            if (!placed) placed = transform.Find("DeploymentCount")?.GetComponent<TMPro.TMP_Text>();
            if (placed && placed.isActiveAndEnabled && !ReferenceEquals(placed.text, headerText)) CentreHeader(); // once per new text
            float goal = Mathf.Min(available / Scale, Mathf.Max(count * PreferredCardWidth + gapWidth + actionWidth + 72, headerWidth));
            bool snap = previousMask < 0 || !Mathf.Approximately(previousWidth, available);
            if (!snap && previousMask == mask && width == goal) return;
            previousMask = mask; previousWidth = available;
            // A new robot kind widens it in a short ease (centred, the pivot is the bottom middle).
            width = snap ? goal : Mathf.SmoothDamp(width, goal, ref widthSpeed, .08f, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(width - goal) < .5f) width = goal;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 0);
            root.sizeDelta = new Vector2(width, Height); root.localScale = Vector3.one * Scale;
            float rosterWidth = width - actionWidth - 72;
            Place(roster, 24, 14, rosterWidth, 78);
            Place(action, width - 24 - actionWidth, 14, actionWidth, 78);
            Place(divider, width - 37 - actionWidth, 20, 1, 66);
            float cardWidth = count > 0 ? Mathf.Min(PreferredCardWidth, (rosterWidth - gapWidth) / count) : PreferredCardWidth;
            float x = Mathf.Max(0, (rosterWidth - (count * cardWidth + gapWidth)) / 2);
            // 근접, 원거리, 탱커 left to right, in the campaign's robot order.
            foreach (var button in robots)
            {
                if (!button || !button.gameObject.activeSelf) continue;
                Place((RectTransform)button.transform, x, 0, cardWidth, 78);
                x += cardWidth + CardGap;
            }
        }
        // The whole header strip is the handle (made at run time, so the scene keeps none), with the Start button's arrow turned
        // up or down left of the placed count, the two centred (CentreHeader); both only while a wave runs (ShowHandle).
        void MakeHandle(RectTransform root)
        {
            var go = new GameObject("Dock handle", typeof(RectTransform), typeof(Image), typeof(Button));
            var r = (RectTransform)go.transform; r.SetParent(root, false);
            r.anchorMin = new Vector2(0, 1); r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, 1);
            r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(0, Peek);
            strip = go.GetComponent<Image>(); strip.color = Color.clear; // takes the click over the strip, draws nothing
            handle = go.GetComponent<Button>();
            handle.onClick.AddListener(Toggle);
            var icon = action.Find("Icon") ? action.Find("Icon").GetComponent<Image>() : null;
            if (!icon || !icon.sprite) { handle.transition = Selectable.Transition.None; ShowHandle(); return; }
            var a = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrow = (RectTransform)a.transform; arrow.SetParent(r, false);
            arrow.anchorMin = arrow.anchorMax = arrow.pivot = new Vector2(.5f, .5f);
            arrow.anchoredPosition = new Vector2(0, Peek / 2 - BandMiddle); arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);
            var shape = a.GetComponent<Image>(); shape.sprite = icon.sprite; shape.color = icon.color; shape.raycastTarget = false;
            handle.targetGraphic = shape; // brightens on hover, as the other buttons do
            ShowHandle();
        }
        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
        }
    }
}
