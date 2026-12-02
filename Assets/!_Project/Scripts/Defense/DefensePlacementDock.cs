using TMPro;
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
        [SerializeField] TMP_Text notice;
        int previousMask = -1;
        float previousWidth = -1;

        public void Configure(RectTransform list, RectTransform start, RectTransform rule, Button[] buttons, TMP_Text message)
        {
            roster = list; action = start; divider = rule; robots = buttons; notice = message;
            previousMask = -1;
        }
        void OnEnable() { previousMask = -1; }
        // The editor lays the dock out once (13차) so the scene shows it as the battle does; at run time it follows which robots
        // are on the deck.
        // Lifted off the screen's bottom by the next-wave tab's gap from the left edge (UpcomingTab x 24); the map's backdrop
        // shows under it (play feedback 2026-11-12).
        const float BottomGap = 24;
        // 2026-12-02 ('여백이 너무 많아'): the title, status line and placed count are off, so the dock is the header strip over
        // one row of cards, 12 under the strip (it was 164 tall with 72 empty over the cards).
        const float Height = 128;
        // While a wave runs the dock slides down till only its header strip shows (Peek); the strip opens and closes it at any
        // time (DeckController closes it when a wave starts and opens it for the next preparation).
        const float Peek = 26, SlideSeconds = .25f;
        bool open = true;
        float shown = 1; // 1 open, 0 closed
        public bool IsOpen => open;
        public void Open(bool value) => open = value;
        public void Toggle() => open = !open;
        Button handle;
        RectTransform arrow;
        public void Layout() { previousMask = -1; LateUpdate(); }
        void LateUpdate()
        {
            if (!roster || !action || robots == null || !(transform.parent is RectTransform parent)) return;
            var root = (RectTransform)transform;
            if (Application.isPlaying && !handle) MakeHandle(root);
            shown = Mathf.MoveTowards(shown, open ? 1 : 0, Time.unscaledDeltaTime / SlideSeconds);
            root.anchoredPosition = new Vector2(0, Mathf.Lerp(Peek - Height, BottomGap, Mathf.SmoothStep(0, 1, shown)));
            if (arrow) arrow.localEulerAngles = new Vector3(0, 0, open ? -90 : 90); // the Start icon points right: down to close, up to open
            int mask = 0, count = 0;
            for (int i = 0; i < robots.Length; i++) if (robots[i] && robots[i].gameObject.activeSelf) { mask |= 1 << i; count++; }
            float available = Mathf.Max(360, parent.rect.width - 48);
            if (previousMask == mask && Mathf.Approximately(previousWidth, available)) return;
            previousMask = mask; previousWidth = available;
            float gapWidth = Mathf.Max(0, count - 1) * CardGap;
            float width = Mathf.Min(available, Mathf.Max(760, count * PreferredCardWidth + gapWidth + 292));
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 0);
            root.sizeDelta = new Vector2(width, Height);
            float actionWidth = Mathf.Min(220, width * .29f), rosterWidth = width - actionWidth - 72;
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
            if (notice) { notice.enableAutoSizing = true; notice.fontSizeMin = 12; notice.fontSizeMax = 15; }
        }
        // The whole header strip is the handle (made at run time, so the scene keeps none), with the Start button's arrow turned
        // up or down in its middle.
        void MakeHandle(RectTransform root)
        {
            var go = new GameObject("Dock handle", typeof(RectTransform), typeof(Image), typeof(Button));
            var r = (RectTransform)go.transform; r.SetParent(root, false);
            r.anchorMin = new Vector2(0, 1); r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, 1);
            r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(0, Peek);
            go.GetComponent<Image>().color = Color.clear; // takes the click over the strip, draws nothing
            handle = go.GetComponent<Button>();
            handle.onClick.AddListener(Toggle);
            var icon = action.Find("Icon") ? action.Find("Icon").GetComponent<Image>() : null;
            if (!icon || !icon.sprite) { handle.transition = Selectable.Transition.None; return; }
            var a = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrow = (RectTransform)a.transform; arrow.SetParent(r, false);
            arrow.anchorMin = arrow.anchorMax = arrow.pivot = new Vector2(.5f, .5f);
            arrow.anchoredPosition = new Vector2(0, -2); arrow.sizeDelta = new Vector2(20, 20);
            var shape = a.GetComponent<Image>(); shape.sprite = icon.sprite; shape.color = icon.color; shape.raycastTarget = false;
            handle.targetGraphic = shape; // brightens on hover, as the other buttons do
        }
        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
        }
    }
}
