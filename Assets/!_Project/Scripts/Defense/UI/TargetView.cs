using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The stage goal bar's view (UI/Modules/TargetUI.prefab): the bar at the top of the battle with the lesson's goal, bobbing
    // gently while shown. A goal that fits on one line within maxWidth shows on one line, the bar as wide as the line (at least
    // minWidth). A longer one (4-1's would run into the i) stretches the bar to the width it is given (the header bar's, else
    // the screen less sideMargin a side) and wraps onto as many lines as it needs, up to maxLines, the bar growing down from
    // its top. Position, height, colours, font and sprite are the prefab's; the stretch, the bob and the glow are offsets from
    // them, and hiding puts them back.
    // Folding (2026-12-04, '목표 접기기능이 안된다 ... 아이콘 가져와서 작업하고 오른쪽에 왼쪽화살표로 둬서 접히도록'): the bar's arrow
    // (foldArrow, at its right end) points left while it is open; a click on the bar folds it to its left end, ⊕ and 목표 with
    // the arrow pointing right, and a click opens it again. The bar has its own canvas, so the prefab gives it a raycaster.
    // Folded, 목표 and the arrow sit as one group in the middle of the cell right of the ⊕ cell's divider, then 목표 alone
    // foldedWordShift further left (CentreFolded).
    // Always stretched (2026-12-04, '목표의 크기가 1번째 그림 처럼 바뀔떄가 있는데 2번째로 고정시켜줘'): the prefab's maxWidth is
    // 0, so every goal, a short one too, gets the header bar's width; one that fits on one line keeps the prefab's height.
    public sealed class TargetView : MonoBehaviour
    {
        [SerializeField] RectTransform bar;
        [SerializeField] TMP_Text line;
        [SerializeField, Tooltip("The fold arrow at the bar's right end: points left while open, right while folded")] RectTransform foldArrow;
        [SerializeField, Tooltip("Words in front of the goal")] string prefix = "목표 · ";
        [SerializeField, Tooltip("Narrowest the bar gets")] float minWidth = 360;
        [SerializeField, Tooltip("Widest the bar gets for a goal on one line; a longer goal stretches the bar and wraps. 0: every goal stretches (the prefab's, 2026-12-04)")] float maxWidth = 0;
        [SerializeField, Tooltip("Most lines a stretched goal wraps onto (past them its text shrinks to its auto size's minimum)")] int maxLines = 4;
        [SerializeField, Tooltip("Room left at each side of the screen when there is no width to stretch to")] float sideMargin = 24;
        [SerializeField, Tooltip("Room added beside the line and its insets")] float padding = 32;
        [SerializeField, Tooltip("Room added above and below the lines of a wrapped goal")] float wrapPadding = 6;
        [SerializeField, Tooltip("Pixels up and down, and seconds per bob")] float bobPixels = 2, bobSeconds = 3.6f;
        // Folded (2026-12-04, '목표 가운데 정렬해줘', '가운데 정렬 아직 안 됐어'): 목표 and the arrow as one group in the middle of
        // the bar's cell right of its divider. The cell, from WebtoonGoalPanel at the prefab's 3.4 px a unit: the divider's
        // right side at sprite px 292 (85.9), the frame's inner right edge 44 px (12.9) in from the bar's right end.
        [SerializeField, Tooltip("Folded: where the cell right of the bar's divider starts, from the bar's left edge")] float cellLeft = 86;
        [SerializeField, Tooltip("Folded: where that cell ends, in from the bar's right edge (the frame's inner edge)")] float cellRight = 13;
        // Folded, 목표 alone a little further left of where the pair's centring puts it, the arrow staying there (2026-12-04,
        // '목표 조금 더 왼쪽으로 보내줘').
        [SerializeField, Tooltip("Folded: how far 목표 sits left of where centring it with the arrow puts it; the arrow stays")] float foldedWordShift = 12;

        public RectTransform Bar => bar;
        public TMP_Text Line => line;
        public bool Shown => bar && bar.gameObject.activeSelf;
        // True in the frame the bar's size changed (a new line, another screen size or another width to stretch to).
        public bool Refitted { get; private set; }
        // Whether the goal is too long for one line within maxWidth (the bar stretched; always, with maxWidth 0).
        public bool Stretched { get; private set; }

        Image background; Vector2 home, rest, size, lineMin, lineMax, arrowAt; Vector3 scale; Color colour;
        float since, openWidth; (float, float) fittedFor = (-1, -1); string shown;
        bool ready;
        // Folded by a click on the bar: only ⊕ 목표 and the arrow are left, a click opens it again. Kept for the battle.
        public bool Folded { get; private set; }
        void Awake() => Ready();
        void Ready()
        {
            if (ready || !bar) return;
            ready = true;
            home = rest = bar.anchoredPosition; size = bar.sizeDelta; scale = bar.localScale;
            if (line) { lineMin = line.rectTransform.offsetMin; lineMax = line.rectTransform.offsetMax; } // the prefab's, unmoved by a fold
            if (foldArrow) arrowAt = foldArrow.anchoredPosition;
            background = bar.GetComponent<Image>();
            if (background) { colour = background.color; background.raycastTarget = true; }
            if (!bar.TryGetComponent(out Button button)) button = bar.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Fold);
        }
        void Fold()
        {
            Folded = !Folded;
            Compose(); fittedFor = (-1, -1);
        }
        void Compose()
        {
            if (line) line.text = Folded ? prefix.TrimEnd(' ', '·') : prefix + shown;
            if (foldArrow) foldArrow.localEulerAngles = new Vector3(0, 0, Folded ? 90 : -90); // the sprite points down
        }

        // stretchTo: the width a long goal stretches to, in the bar's parent's units (0: the screen less sideMargin a side).
        public void Show(string goal, float stretchTo = 0)
        {
            Ready();
            if (!bar) return;
            if (!bar.gameObject.activeSelf) { since = Time.unscaledTime; bar.gameObject.SetActive(true); }
            if (!ReferenceEquals(goal, shown)) { shown = goal; Compose(); fittedFor = (-1, -1); }
            Refitted = Fit(stretchTo);
            Animate();
        }
        public void Hide()
        {
            Ready();
            Refitted = false;
            if (!bar || !bar.gameObject.activeSelf) return;
            bar.gameObject.SetActive(false);
            bar.anchoredPosition = home; bar.sizeDelta = size; bar.localScale = scale; rest = home;
            fittedFor = (-1, -1); Stretched = false;
            if (background) background.color = colour;
        }
        // The bar's corners in the world where it rests (its bob left out, so what is kept below it does not shake).
        public void RestingCorners(Vector3[] corners)
        {
            var at = bar.anchoredPosition; bar.anchoredPosition = rest;
            bar.GetWorldCorners(corners); bar.anchoredPosition = at;
        }

        // Laid out first and measured as drawn (GetPreferredValues came out a few % short of the drawn line).
        bool Fit(float stretchTo)
        {
            float screen = ((RectTransform)bar.parent).rect.width - 2 * sideMargin;
            float wide = stretchTo > 0 ? Mathf.Min(stretchTo, ((RectTransform)bar.parent).rect.width) : screen;
            if ((screen, wide) == fittedFor || !line) return false;
            fittedFor = (screen, wide);
            var text = line.rectTransform;
            text.offsetMin = lineMin; text.offsetMax = lineMax; // a fold's shift undone (CentreFolded moves them again)
            if (foldArrow) foldArrow.anchoredPosition = arrowAt;
            float sides = lineMin.x - lineMax.x, ends = lineMin.y - lineMax.y;
            // On one line, as wide as the screen allows: the line's own width.
            bar.sizeDelta = new Vector2(screen, size.y);
            var wrapping = line.textWrappingMode; line.textWrappingMode = TextWrappingModes.NoWrap;
            line.ForceMeshUpdate();
            float width = line.renderedWidth + sides + padding;
            line.textWrappingMode = wrapping;
            Stretched = !Folded && width > Mathf.Min(maxWidth, screen);
            float height = size.y;
            // Folded, room for the arrow left of the line's right inset (32), on both sides of 목표 in its rect (then the two are
            // moved together to the middle of the cell right of the divider: CentreFolded).
            float arrowRoom = foldArrow ? 2 * Mathf.Max(0, -arrowAt.x - 32) : 0;
            if (!Stretched) bar.sizeDelta = new Vector2(Folded ? width + arrowRoom : Mathf.Max(width, minWidth), size.y);
            else
            {
                // At the stretched width with room for every line, then as tall as its lines (one line keeps the prefab's height).
                bar.sizeDelta = new Vector2(wide, size.y * Mathf.Max(1, maxLines) * 2);
                line.ForceMeshUpdate();
                int lines = Mathf.Clamp(line.textInfo.lineCount, 1, Mathf.Max(1, maxLines));
                float lineHeight = line.textInfo.lineCount > 0 ? line.renderedHeight / line.textInfo.lineCount : 0;
                if (lines > 1) height = Mathf.Max(size.y, lines * lineHeight + ends + 2 * wrapPadding);
                bar.sizeDelta = new Vector2(wide, height);
            }
            // Grown down from the prefab's top edge; folded, kept to the open bar's left end.
            if (!Folded) openWidth = bar.sizeDelta.x;
            else if (maxWidth <= 0) openWidth = wide; // ponytail: with maxWidth > 0 a resize while folded keeps the last open width
            rest = home + Vector2.down * ((height - size.y) * (1 - bar.pivot.y)) + Vector2.left * (Folded ? (openWidth - bar.sizeDelta.x) * bar.pivot.x : 0);
            line.ForceMeshUpdate();
            if (Folded) CentreFolded();
            return true;
        }
        // Folded: 목표 and the arrow moved together so the pair's drawn middle is on the middle of the cell right of the
        // divider, and 목표's letters' middle on the arrow's (the bar's) up and down. Was: 목표 centred in its rect (108 to the
        // bar's right end less 32) and the arrow at 60 from that end, the pair 13 right of the cell's middle (the user's
        // screenshot, 2026-12-04). Then 목표 alone foldedWordShift further left, the arrow where the centred pair has it (2026-12-04,
        // '목표 조금 더 왼쪽으로 보내줘'). Open, both stay as the prefab has them.
        void CentreFolded()
        {
            var info = line.textInfo;
            float xMin = float.MaxValue, xMax = float.MinValue;
            for (int i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                xMin = Mathf.Min(xMin, c.bottomLeft.x); xMax = Mathf.Max(xMax, c.topRight.x);
            }
            // Up and down by the letters' top and baseline (2026-12-05, '상하 간격은 맞도록 전부 수정해'; was their glyph boxes).
            if (xMin > xMax || !CodingGame.UI.LabelCentre.Letters(line, out float top, out float bottom)) return;
            var text = line.rectTransform;
            Vector2 at = text.localPosition; // the letters are in the line's space, from its pivot; this puts them in the bar's
            xMin += at.x; xMax += at.x; float middle = (top + bottom) / 2 + at.y;
            float arrowX = foldArrow ? foldArrow.localPosition.x : xMax, arrowY = foldArrow ? foldArrow.localPosition.y : bar.rect.center.y, half = 0;
            if (foldArrow) // its width across the bar, turned a quarter (the sprite points down)
            {
                float turn = foldArrow.localEulerAngles.z * Mathf.Deg2Rad;
                half = (Mathf.Abs(Mathf.Cos(turn)) * foldArrow.rect.width + Mathf.Abs(Mathf.Sin(turn)) * foldArrow.rect.height) / 2;
            }
            float left = Mathf.Min(xMin, arrowX - half), right = Mathf.Max(xMax, arrowX + half);
            var cell = bar.rect;
            var shift = new Vector2((cell.xMin + cellLeft + cell.xMax - cellRight) / 2 - (left + right) / 2, arrowY - middle);
            var word = shift + Vector2.left * foldedWordShift; // 목표 only: the arrow keeps the centred pair's place
            text.offsetMin = lineMin + word; text.offsetMax = lineMax + word;
            if (foldArrow) foldArrow.anchoredPosition = arrowAt + Vector2.right * shift.x;
        }
        // Unscaled time keeps the motion steady while the player pauses or changes the battle speed.
        void Animate()
        {
            float phase = (Time.unscaledTime - since) * (2 * Mathf.PI / bobSeconds);
            bar.anchoredPosition = rest + Vector2.up * (bobPixels * Mathf.Sin(phase));
            bar.localScale = scale * (1f + .004f * (.5f + .5f * Mathf.Sin(phase + .5f)));
            if (!background) return;
            float glow = .5f + .5f * Mathf.Sin(phase - .7f);
            background.color = new Color(colour.r + .015f * glow, colour.g + .025f * glow, colour.b + .03f * glow, colour.a);
        }
    }
}
