using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    // Wavy underlines under whole lines of the Python tab's text: red for 오류, yellow for 에러. A child of the text, so it
    // scrolls and clips with it.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CodeSquiggles : MaskableGraphic
    {
        readonly List<(int line, Color color)> marks = new List<(int, Color)>();
        readonly List<(float from, float to, float y, Color color)> waves = new List<(float, float, float, Color)>();
        // The underlined characters' box per mark, from the text's top-left like the waves: the hover tip shows over them only.
        readonly List<(int line, Rect box)> boxes = new List<(int, Rect)>();
        public IReadOnlyList<(int line, Color color)> Marks => marks;

        // The underlined line under a point in this graphic's space (it covers the text), 0 when the point is on none.
        public int LineAt(Vector2 local)
        {
            var r = rectTransform.rect; local -= new Vector2(r.xMin, r.yMax);
            foreach (var (line, box) in boxes) if (box.Contains(local)) return line;
            return 0;
        }
        // The box's middle in this graphic's space, for the checks to point at (null when the line has no underline).
        public Vector2? BoxCenter(int line)
        {
            var r = rectTransform.rect;
            foreach (var (at, box) in boxes) if (at == line) return box.center + new Vector2(r.xMin, r.yMax);
            return null;
        }

        // lines count from 1.
        public void Show(TMP_Text text, IEnumerable<(int line, Color color)> lines)
        {
            marks.Clear(); marks.AddRange(lines);
            waves.Clear(); boxes.Clear();
            text.ForceMeshUpdate();
            var info = text.textInfo;
            foreach (var (line, color) in marks)
            {
                if (line < 1 || line > info.lineCount) continue;
                var row = info.lineInfo[line - 1];
                float from = float.MaxValue, to = float.MinValue;
                for (int i = row.firstCharacterIndex; i <= row.lastCharacterIndex && i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i];
                    if (!c.isVisible) continue;
                    from = Mathf.Min(from, c.bottomLeft.x); to = Mathf.Max(to, c.topRight.x);
                }
                // A line of spaces only (a missing body): a short wave where it starts.
                if (from > to) { from = row.lineExtents.min.x; to = from + 40; }
                // Kept from the top-left corner (the text is laid out from there): the rect may be resized before it draws.
                var corner = text.rectTransform.rect;
                waves.Add((from - corner.xMin, Mathf.Max(to, from + 16) - corner.xMin, row.descender - 1 - corner.yMax, color));
                // The line's height down to the wave's bottom (it hangs 1 + 3 under the descender).
                boxes.Add((line, Rect.MinMaxRect(from - corner.xMin, row.descender - 5 - corner.yMax, Mathf.Max(to, from + 16) - corner.xMin, row.ascender - corner.yMax)));
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            const float Step = 4, Height = 3f, Thick = 2.2f;
            var r = rectTransform.rect;
            foreach (var (left, right, top, tone) in waves)
            {
                float from = left + r.xMin, to = right + r.xMin, y = top + r.yMax;
                Vector2 previous = new Vector2(from, y);
                for (float x = from + Step; x <= to + .01f; x += Step)
                {
                    var point = new Vector2(x, y + (((int)((x - from) / Step)) % 2 == 0 ? 0 : -Height));
                    var normal = new Vector2(-(point - previous).y, (point - previous).x).normalized * Thick * .5f;
                    int start = vh.currentVertCount;
                    vh.AddVert(previous - normal, tone, Vector2.zero); vh.AddVert(previous + normal, tone, Vector2.zero);
                    vh.AddVert(point + normal, tone, Vector2.zero); vh.AddVert(point - normal, tone, Vector2.zero);
                    vh.AddTriangle(start, start + 1, start + 2); vh.AddTriangle(start, start + 2, start + 3);
                    previous = point;
                }
            }
        }
    }
}
