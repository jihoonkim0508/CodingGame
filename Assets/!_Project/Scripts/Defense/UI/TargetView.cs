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
    // (foldArrow, at its right end) points left while it is open; a click on the bar folds it to ⊕ and 목표 with the arrow
    // pointing right, its ⊕ on the screen's middle line (icon), and a click opens it again. The bar has its own canvas, so the
    // prefab gives it a raycaster.
    // Left-aligned (2026-12-05, '목표도 왼쪽에 붙어있도록만들고, 칸줄여 ... 왼쪽빈공간 없도록'): the line starts right after the ⊕'s
    // cell, open or folded, and only the arrow's room is kept at its right, so the bar ends just past the arrow.
    // Always stretched (2026-12-04, '목표의 크기가 1번째 그림 처럼 바뀔떄가 있는데 2번째로 고정시켜줘'): the prefab's maxWidth is
    // 0, so every goal, a short one too, gets the header bar's width; one that fits on one line keeps the prefab's height.
    // Compact again (2026-12-05, '목표는 다음웨이브랑 우측버튼이랑 겹치지 않으면 작은 상태로 있어야해', replacing the above): maxWidth 0
    // caps at the width given (TargetController: the room between the next-wave panel and the pause/speed buttons), so a
    // goal that fits on one line there is as wide as its line, centred, and a longer one wraps at that width.
    // Long ones full width (2026-12-05, '3-2에서 목표가 긴거보니까 전체로 늘어나야하는데 안늘어나네'): a goal too long for that room
    // stretches to the header bar's width (fitWithin), and the parts under it move down (TargetController.Drop).
    public sealed class TargetView : MonoBehaviour
    {
        [SerializeField] RectTransform bar;
        [SerializeField] TMP_Text line;
        [SerializeField, Tooltip("The fold arrow at the bar's right end: points left while open, right while folded")] RectTransform foldArrow;
        [SerializeField, Tooltip("Words in front of the goal")] string prefix = "목표 · ";
        [SerializeField, Tooltip("Narrowest the bar gets")] float minWidth = 360;
        [SerializeField, Tooltip("Widest the bar gets for a goal on one line; a longer goal stretches the bar and wraps. 0: no cap but the width given (the prefab's; 2026-12-05)")] float maxWidth = 0;
        [SerializeField, Tooltip("Most lines a stretched goal wraps onto (past them its text shrinks to its auto size's minimum)")] int maxLines = 4;
        [SerializeField, Tooltip("Room left at each side of the screen when there is no width to stretch to")] float sideMargin = 24;
        [SerializeField, Tooltip("Room added beside the line and its insets")] float padding = 32;
        [SerializeField, Tooltip("Room added above and below the lines of a wrapped goal")] float wrapPadding = 6;
        [SerializeField, Tooltip("Pixels up and down, and seconds per bob")] float bobPixels = 2, bobSeconds = 3.6f;
        // Folded in the middle (2026-12-05, '목표 접는거를 화면 가운데에 배치되도록 ... 타겟표시 저거 정중앙오도록'): the ⊕ on the
        // screen's middle line, at the open bar's height ('y위치는 똑같아야해'). The boss's plate rises into that row while the
        // goal is folded (DefenseBossBar), so over it the tab moves right of it, gap px off ('보스체력 오른쪽으로 빼').
        [SerializeField, Tooltip("The ⊕ in the bar's left cell: folded, it sits on the screen's middle line")] RectTransform icon;
        [SerializeField, Tooltip("Folded: room between the boss's plate and the tab moved right of it")] float besideGap = 12;
        // Raised when the bar is shown, hidden, folded, opened or refitted: what keeps clear of it moves then, not every frame.
        public event System.Action LayoutChanged;

        public RectTransform Bar => bar;
        public TMP_Text Line => line;
        public bool Shown => bar && bar.gameObject.activeSelf;
        // True in the frame the bar's size changed (a new line, another screen size or another width to stretch to).
        public bool Refitted { get; private set; }
        // Whether the goal is too long for one line within maxWidth (the bar stretched; always, with maxWidth 0).
        public bool Stretched { get; private set; }

        Image background; Vector2 home, rest, size; Vector3 scale; Color colour;
        float since, openWidth; (float, float, float) fittedFor = (-1, -1, -1); string shown;
        bool ready;
        RectTransform beside; readonly Vector3[] besideCorners = new Vector3[4];
        // Folded by a click on the bar: only ⊕ 목표 and the arrow are left, a click opens it again. Kept for the battle.
        public bool Folded { get; private set; }
        void Awake() => Ready();
        void Ready()
        {
            if (ready || !bar) return;
            ready = true;
            home = rest = bar.anchoredPosition; size = bar.sizeDelta; scale = bar.localScale;
            background = bar.GetComponent<Image>();
            if (background) { colour = background.color; background.raycastTarget = true; }
            if (!bar.TryGetComponent(out Button button)) button = bar.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Fold);
        }
        void Fold()
        {
            Folded = !Folded;
            Compose(); fittedFor = (-1, -1, -1);
        }
        void Compose()
        {
            if (line) line.text = Folded ? prefix.TrimEnd(' ', '·') : prefix + shown;
            if (foldArrow) foldArrow.localEulerAngles = new Vector3(0, 0, Folded ? 90 : -90); // the sprite points down
        }

        // The boss's plate while it is up (null: none): the folded tab keeps right of it where they would meet.
        public void KeepRightOf(RectTransform plate)
        {
            if (plate == beside) return;
            beside = plate; fittedFor = (-1, -1, -1);
        }

        // stretchTo: the width a long goal stretches to, in the bar's parent's units (0: the screen less sideMargin a side).
        // fitWithin: the widest the compact bar of a one-line goal gets (0: stretchTo); a longer goal stretches to stretchTo.
        public void Show(string goal, float stretchTo = 0, float fitWithin = 0)
        {
            Ready();
            if (!bar) return;
            bool appeared = !bar.gameObject.activeSelf;
            if (appeared) { since = Time.unscaledTime; bar.gameObject.SetActive(true); }
            if (!ReferenceEquals(goal, shown)) { shown = goal; Compose(); fittedFor = (-1, -1, -1); }
            Refitted = Fit(stretchTo, fitWithin);
            Animate();
            if (appeared || Refitted) LayoutChanged?.Invoke();
        }
        public void Hide()
        {
            Ready();
            Refitted = false;
            if (!bar || !bar.gameObject.activeSelf) return;
            bar.gameObject.SetActive(false);
            bar.anchoredPosition = home; bar.sizeDelta = size; bar.localScale = scale; rest = home;
            fittedFor = (-1, -1, -1); Stretched = false;
            if (background) background.color = colour;
            LayoutChanged?.Invoke();
        }
        // The bar's corners in the world where it rests (its bob left out, so what is kept below it does not shake).
        public void RestingCorners(Vector3[] corners)
        {
            var at = bar.anchoredPosition; bar.anchoredPosition = rest;
            bar.GetWorldCorners(corners); bar.anchoredPosition = at;
        }

        // Laid out first and measured as drawn (GetPreferredValues came out a few % short of the drawn line).
        bool Fit(float stretchTo, float fitWithin)
        {
            float screen = ((RectTransform)bar.parent).rect.width - 2 * sideMargin;
            float wide = stretchTo > 0 ? Mathf.Min(stretchTo, ((RectTransform)bar.parent).rect.width) : screen;
            float fit = fitWithin > 0 ? Mathf.Min(fitWithin, wide) : wide;
            if ((screen, wide, fit) == fittedFor || !line) return false;
            fittedFor = (screen, wide, fit);
            var text = line.rectTransform;
            float sides = text.offsetMin.x - text.offsetMax.x, ends = text.offsetMin.y - text.offsetMax.y;
            // On one line, as wide as the screen allows: the line's own width.
            bar.sizeDelta = new Vector2(screen, size.y);
            var wrapping = line.textWrappingMode; line.textWrappingMode = TextWrappingModes.NoWrap;
            line.ForceMeshUpdate();
            // Room for the arrow inside the line's right inset: to its left edge and a gap (the margin keeps a wrapped line clear
            // of it too).
            float arrowRoom = !foldArrow ? 0 : Mathf.Max(0, -foldArrow.anchoredPosition.x + text.offsetMax.x + foldArrow.rect.width * .5f + 6);
            line.margin = new Vector4(0, 0, arrowRoom, 0);
            float width = line.renderedWidth + sides + padding + arrowRoom;
            line.textWrappingMode = wrapping;
            Stretched = !Folded && width > (maxWidth > 0 ? Mathf.Min(maxWidth, fit) : fit);
            float height = size.y;
            if (!Stretched) bar.sizeDelta = new Vector2(Folded ? width : Mathf.Min(Mathf.Max(width, minWidth), fit), size.y);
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
            // Folded: the ⊕'s middle on the anchor's x (the screen's middle; the icon is anchored at the bar's left edge), or the
            // tab right of the boss's plate where they would meet.
            if (Folded && icon)
            {
                var parent = (RectTransform)bar.parent;
                float lead = bar.sizeDelta.x * bar.pivot.x, x = lead - icon.anchoredPosition.x;
                if (beside && beside.gameObject.activeInHierarchy)
                {
                    beside.GetWorldCorners(besideCorners);
                    float mid = parent.rect.center.x, left = parent.InverseTransformPoint(besideCorners[0]).x, right = parent.InverseTransformPoint(besideCorners[2]).x;
                    if (mid + x - lead < right + besideGap && mid + x - lead + bar.sizeDelta.x > left - besideGap) x = right + besideGap - mid + lead;
                }
                rest = new Vector2(x, home.y);
            }
            line.ForceMeshUpdate();
            return true;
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
