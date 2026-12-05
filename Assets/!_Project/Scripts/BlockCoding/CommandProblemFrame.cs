using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.BlockCoding
{
    // A rounded ring: round a block's line for 오류 (red) and 에러 (yellow), and with Fill the Python tab's rounded popups.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CommandProblemFrame : MaskableGraphic
    {
        public float Width = 4, Radius = 14;
        public Color Fill = Color.clear;
        const int Segments = 6;
        // Round a whole C block (2026-12-05, 'ㄷ자에다가 감싸기'): its header, spine and footer, Out inside this rect's edge.
        // Head 0: the plain ring.
        float head, spine, foot, outset;
        public void Shape(float head, float spine, float foot, float outset)
        {
            if (this.head == head && this.spine == spine && this.foot == foot && this.outset == outset) return;
            this.head = head; this.spine = spine; this.foot = foot; this.outset = outset; SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width <= 2 * Width || r.height <= 2 * Width) return;
            if (head > 0 && Fill.a <= 0 && CShape(vh, r)) return;
            float outer = Mathf.Min(Radius, Mathf.Min(r.width, r.height) * .5f), inner = Mathf.Max(0, outer - Width);
            var inside = new Rect(r.x + Width, r.y + Width, r.width - 2 * Width, r.height - 2 * Width);
            int points = (Segments + 1) * 4;
            for (int corner = 0; corner < 4; corner++)
                for (int j = 0; j <= Segments; j++)
                {
                    vh.AddVert(Corner(r, outer, corner, j), color, Vector2.zero);
                    vh.AddVert(Corner(inside, inner, corner, j), color, Vector2.zero);
                }
            for (int i = 0; i < points; i++)
            {
                int a = i * 2, b = (i + 1) % points * 2;
                vh.AddTriangle(a, b, a + 1); vh.AddTriangle(a + 1, b, b + 1);
            }
            if (Fill.a <= 0) return;
            int start = vh.currentVertCount;
            vh.AddVert(inside.center, Fill, Vector2.zero);
            for (int corner = 0; corner < 4; corner++)
                for (int j = 0; j <= Segments; j++) vh.AddVert(Corner(inside, inner, corner, j), Fill, Vector2.zero);
            for (int i = 0; i < points; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % points);
        }
        bool CShape(VertexHelper vh, Rect r)
        {
            float o = outset, x0 = r.xMin, x1 = r.xMax, y0 = r.yMax, y1 = r.yMin; // y0 top, y1 bottom
            float mouthTop = y0 - o - head - o, mouthBottom = y1 + o + foot + o, mouthLeft = x0 + o + spine + o;
            if (mouthTop - mouthBottom < 2 * Width || x1 - mouthLeft < 2 * Width) return false;
            const float Mouth = 6;
            var corners = foot > 0
                ? new[] { new Vector3(x0, y0, Radius), new Vector3(x1, y0, Radius), new Vector3(x1, mouthTop, Mouth), new Vector3(mouthLeft, mouthTop, Mouth),
                    new Vector3(mouthLeft, mouthBottom, Mouth), new Vector3(x1, mouthBottom, Mouth), new Vector3(x1, y1, Radius), new Vector3(x0, y1, Radius) }
                : new[] { new Vector3(x0, y0, Radius), new Vector3(x1, y0, Radius), new Vector3(x1, mouthTop, Mouth), new Vector3(mouthLeft, mouthTop, Mouth),
                    new Vector3(mouthLeft, y1, 0), new Vector3(x0, y1, Radius) };
            int n = corners.Length;
            var path = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                Vector2 c = corners[i], before = corners[(i + n - 1) % n], after = corners[(i + 1) % n];
                float radius = Mathf.Min(corners[i].z, Vector2.Distance(c, before) * .5f, Vector2.Distance(c, after) * .5f);
                if (radius <= 0) { path.Add(c); continue; }
                Vector2 a = (before - c).normalized, b = (after - c).normalized, center = c + (a + b) * radius;
                for (int j = 0; j <= Segments; j++) path.Add(center + (Vector2)Vector3.Slerp(-b, -a, j / (float)Segments) * radius);
            }
            // A band Width wide just inside the path (clockwise in these y-up coordinates, so inward is the right-hand side).
            int count = path.Count, start = vh.currentVertCount;
            Vector2 Inward(int i, int j) { var d = (path[j] - path[i]).normalized; return new Vector2(d.y, -d.x); }
            for (int i = 0; i < count; i++)
            {
                Vector2 before = Inward((i + count - 1) % count, i), after = Inward(i, (i + 1) % count), miter = (before + after).normalized;
                vh.AddVert(path[i], color, Vector2.zero);
                vh.AddVert(path[i] + miter * Width / Mathf.Max(.35f, Vector2.Dot(miter, before)), color, Vector2.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int a = start + 2 * i, b = start + 2 * ((i + 1) % count);
                vh.AddTriangle(a, b, b + 1); vh.AddTriangle(a, b + 1, a + 1);
            }
            return true;
        }
        static Vector2 Corner(Rect rect, float radius, int corner, int segment)
        {
            var center = new Vector2(corner < 2 ? rect.xMax - radius : rect.xMin + radius, corner == 0 || corner == 3 ? rect.yMin + radius : rect.yMax - radius);
            float angle = (-90 + corner * 90 + segment * 90f / Segments) * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
    }
}
