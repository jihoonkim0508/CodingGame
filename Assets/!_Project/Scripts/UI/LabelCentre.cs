using TMPro;
using UnityEngine;

namespace CodingGame.UI
{
    // Every one-line UI text centred up and down (TMP's Middle, Geometry or Capline) sits in its rect, less its margins, by its
    // drawn letters: as much room over the top of its tallest letter as under its baseline (2026-12-05, '칸이 달라 이거처럼 계속
    // 가운데가 안 맞는 게 엄청 많은데 상하 간격은 맞도록 전부 수정해'). What hangs under the baseline does not count (the tails
    // of g, j, p, q, y, the foot of ( ) [ ] { }, a comma, Hangul's overshoot); a text drawn wholly over its baseline (×, ·, -)
    // goes by its own foot. TMP's Middle centres the font's ascent and descent lines and Geometry the glyphs' boxes with their
    // tails, so "shoot(Enemy)" in the block guide's list and Jalnan labels rode high.
    // The text's mesh, and the character and line info carets and checks read, are moved right after TMP lays the text out
    // (TMPro_EventManager.TEXT_CHANGED_EVENT): once per new text, size or style, nothing in other frames, nothing allocated.
    // Its alignment, rect and horizontal place are left as they are. Multi-line texts and world-space TextMeshPro are left as
    // TMP draws them.
    public static class LabelCentre
    {
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod] // so the editor draws the labels where the game does
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook() => TMPro_EventManager.TEXT_CHANGED_EVENT.Add(Changed); // a second Add is ignored

        static void Changed(Object changed)
        {
            if (changed is TextMeshProUGUI text) Centre(text);
        }

        // A one-line text centred up and down: the texts this puts by their letters.
        public static bool Applies(TMP_Text text)
        {
            if (!text) return false;
            var v = text.verticalAlignment;
            if (v != VerticalAlignmentOptions.Middle && v != VerticalAlignmentOptions.Geometry && v != VerticalAlignmentOptions.Capline) return false;
            var info = text.textInfo;
            return info != null && info.lineCount == 1 && info.characterCount > 0;
        }

        // Moves the text's drawn letters onto the middle of its rect less its margins; returns how far up (0 when it does not
        // apply). Measured from the text as laid out, so a second call moves nothing.
        public static float Centre(TMP_Text text)
        {
            if (!Applies(text) || !Letters(text, out float top, out float bottom)) return 0;
            var rect = text.rectTransform.rect; var margin = text.margin; // x left, y top, z right, w bottom
            float shift = (rect.yMin + margin.w + rect.yMax - margin.y - top - bottom) / 2;
            if (Mathf.Abs(shift) < .001f) return 0;
            Shift(text.textInfo, shift);
            if (text.IsActive()) text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
            return shift;
        }

        // The letters' top (the tallest glyph's) and bottom (the baseline, or the lowest glyph's foot when every glyph is drawn
        // over it), in the text's own space; false when nothing is drawn.
        public static bool Letters(TMP_Text text, out float top, out float bottom)
        {
            top = float.MinValue; bottom = 0;
            var info = text ? text.textInfo : null;
            if (info == null) return false;
            float foot = float.MaxValue, baseline = float.MaxValue;
            var characters = info.characterInfo;
            for (int i = 0, count = Mathf.Min(info.characterCount, characters.Length); i < count; i++)
            {
                ref var c = ref characters[i];
                if (!c.isVisible) continue;
                float high, low;
                var glyph = c.elementType == TMP_TextElementType.Character ? c.alternativeGlyph ?? c.textElement?.glyph : null;
                if (glyph != null) // its outline, without the quad's SDF padding
                {
                    var metrics = glyph.metrics;
                    high = c.baseLine + metrics.horizontalBearingY * c.scale; low = high - metrics.height * c.scale;
                }
                else { high = c.topLeft.y; low = c.bottomLeft.y; } // a sprite
                top = Mathf.Max(top, high); foot = Mathf.Min(foot, low); baseline = Mathf.Min(baseline, c.baseLine);
            }
            if (top == float.MinValue) return false;
            bottom = Mathf.Max(baseline, foot);
            return true;
        }

        // Up by y: the drawn vertices and the laid-out characters and lines, as TMP's own alignment offset moves them.
        static void Shift(TMP_TextInfo info, float y)
        {
            for (int m = 0, count = Mathf.Min(info.materialCount, info.meshInfo.Length); m < count; m++)
            {
                var vertices = info.meshInfo[m].vertices;
                if (vertices == null) continue;
                for (int v = 0, used = Mathf.Min(info.meshInfo[m].vertexCount, vertices.Length); v < used; v++) vertices[v].y += y;
            }
            var characters = info.characterInfo;
            for (int i = 0, count = Mathf.Min(info.characterCount, characters.Length); i < count; i++)
            {
                ref var c = ref characters[i];
                c.bottomLeft.y += y; c.topLeft.y += y; c.topRight.y += y; c.bottomRight.y += y;
                c.vertex_BL.position.y += y; c.vertex_TL.position.y += y; c.vertex_TR.position.y += y; c.vertex_BR.position.y += y;
                c.ascender += y; c.descender += y; c.baseLine += y;
            }
            var lines = info.lineInfo;
            for (int l = 0, count = Mathf.Min(info.lineCount, lines.Length); l < count; l++)
            {
                ref var line = ref lines[l];
                line.ascender += y; line.baseline += y; line.descender += y;
                line.lineExtents.min.y += y; line.lineExtents.max.y += y;
            }
        }
    }
}
