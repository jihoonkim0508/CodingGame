using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame
{
    // The toy-workshop look: cream paper cards and buttons with a dark ink outline, Jalnan for headings. The sprites
    // (Resources/UI, drawn by Editor/UI~/ui_sprites.py) are white with the outline and shadow baked in, so Image.color
    // picks the fill. Tools/Develop/UI 스타일 적용 (UIRestyle) puts this on the scenes and prefabs; runtime-built UI uses
    // the same pieces from here.
    // Colour roles: Primary (a beige gold) fills the one main action on a screen (a chosen block tab takes its blocks' colour);
    // other buttons are paper; Coral is for recall, leaving and errors only; Mint stays 디버's own colour.
    public static class UITheme
    {
        public static readonly Color Ink = Hex(0x262A3E), Paper = Hex(0xFFF8EC), PaperDeep = Hex(0xF1E7D3), GridPaper = Hex(0xFBF7EE),
            Muted = Hex(0x6B7085), Sunny = Hex(0xFFC531), Mint = Hex(0x3DD6A3), Sky = Hex(0x56B8FF), Coral = Hex(0xFF6B6B),
            Grape = Hex(0xB08CFF), Orange = Hex(0xFFA34D), Night = Hex(0x1B2133),
            Primary = Hex(0xEFCB84), World = Hex(0x4B8BBE); // Primary: a beige gold, softer than Sunny; World: the stage map's sky, behind full-screen panels
        // Code block faces by palette tab (제어 blue, 명령 red, 값 yellow, 논리 purple), and the same on the tabs: their dots and the
        // chosen tab's fill (ink text reads on each). A block's face goes by its shape (CommandBlockView.RefreshShape).
        public static readonly Color[] BlockCategories = { new Color(.27f, .72f, .9f), new Color(.97f, .43f, .57f), new Color(1f, .76f, .3f), new Color(.73f, .53f, .94f) };
        // The robot's own def card (the function the game calls): pastel blue, apart from the placed def cards' green.
        public static readonly Color MainDef = new Color(.6f, .77f, .98f); // pastel blue ('main def는 파스텔색의 파란색'), its header words in Ink
        // Rich-text colours that read on paper.
        public const string MutedHex = "#6B7085", CodeHex = "#1971C2", GoodHex = "#2B8A3E", WarnHex = "#E8590C",
            DangerHex = "#E03131", GoldHex = "#A35C00", KeywordHex = "#D6336C", CalmHex = "#0C8A73";

        public static Sprite Card => Load("ui_card");
        public static Sprite Button => Load("ui_button");
        public static Sprite Pill => Load("ui_pill");
        public static Sprite Chip => Load("ui_chip");
        public static Sprite Tab => Load("ui_tab"); // a rounded rectangle, squarer than Pill
        public static Sprite Circle => Load("ui_circle");
        public static Sprite Fill => Load("ui_fill"); // no outline: the coloured part inside a sticker
        static Sprite Load(string name) => Resources.Load<Sprite>("UI/" + name);

        // The light face of each sticker, in sprite px in from its top and bottom edges (measured on the PNGs, 2026-12-05): the
        // outline over it; under it a button's lip, the outline and the shadow. A label in a sticker is centred on its face, not
        // on the rect (2026-12-04 '이거 가운데 정렬', the Esc menu's buttons; 2026-12-05 '상하 간격은 맞도록 전부 수정해').
        static readonly (string sprite, float top, float bottom)[] Faces =
            { ("ui_button", 4, 17), ("ui_pill", 3, 8), ("ui_card", 4, 11), ("ui_tab", 3, 7), ("ui_chip", 3, 4), ("ui_card_flat", 3, 4) };
        // How far a sticker image's face lies in from its rect's top (x) and bottom (y), in the rect's units, as the image draws
        // it now (a sliced border shrinks with a short rect); zero for other art. Reads the sprite's name: not for every frame.
        public static Vector2 FaceInsets(Image image)
        {
            if (!image || !image.sprite) return Vector2.zero;
            string name = image.sprite.name;
            foreach (var face in Faces)
            {
                if (face.sprite != name) continue;
                float height = image.rectTransform.rect.height;
                if (image.type == Image.Type.Sliced || image.type == Image.Type.Tiled)
                {
                    float scale = 1 / Mathf.Max(.0001f, image.pixelsPerUnit * image.pixelsPerUnitMultiplier);
                    float borders = image.sprite.border.y + image.sprite.border.w;
                    if (borders > 0 && borders * scale > height) scale = height / borders; // as Image.GetAdjustedBorders
                    return new Vector2(face.top, face.bottom) * scale;
                }
                return new Vector2(face.top, face.bottom) * (height / Mathf.Max(1, image.sprite.rect.height));
            }
            return Vector2.zero;
        }
        // How far up from its rect's middle a sticker image's face has its middle.
        public static float FaceLift(Image image) { var face = FaceInsets(image); return (face.y - face.x) / 2; }

        static TMP_FontAsset display;
        // Jalnan 2 for headings, buttons and banners (Resources/UI/Jalnan2 SDF, made by UIRestyle); null before that runs.
        public static TMP_FontAsset Display => display ? display : display = Resources.Load<TMP_FontAsset>("UI/Jalnan2 SDF");
        static TMP_FontAsset bold;
        // Pretendard Bold for body text that has to read clearly (Resources/UI/Pretendard Bold SDF, made by UIRestyle).
        public static TMP_FontAsset Bold => bold ? bold : bold = Resources.Load<TMP_FontAsset>("UI/Pretendard Bold SDF");
        static TMP_FontAsset code;
        // D2Coding Bold (SIL OFL, a coding font: every letter as wide) for the words on code blocks and the hint's code
        // (Resources/UI/D2Coding Bold SDF, from D2CodingBold.ttf; 2026-12-02).
        public static TMP_FontAsset Code => code ? code : code = Resources.Load<TMP_FontAsset>("UI/D2Coding Bold SDF");
        static TMP_FontAsset natural;
        // The 자연어 tab's code words (2026-12-02, 시안 4; Jalnan read far heavier than D2Coding beside it): Latin letters, digits
        // and marks in D2Coding Bold, Hangul and the space in Pretendard Bold behind it (Resources/UI/D2Coding Latin SDF, made by
        // UIRestyle.MakeNaturalFont).
        public static TMP_FontAsset Natural => natural ? natural : natural = Resources.Load<TMP_FontAsset>("UI/D2Coding Latin SDF");
        static TMP_FontAsset lines;
        // 에이투지체 (A2Z, SIL OFL) for 디버's lines (9차 105; Resources/UI/A2Z SDF, made by UIRequests9).
        public static TMP_FontAsset Lines => lines ? lines : lines = Resources.Load<TMP_FontAsset>("UI/A2Z SDF");
        // Jalnan looks shared by every text that uses them (one material, not an instance per text; play feedback on text,
        // Docs/References/비주얼_레퍼런스.md 2): Banner for big words over the world (wave call, banners, stars), a thick ink
        // outline and a hard ink drop below; Label for small words over the world, a thin ink outline so white reads on the
        // blue backdrop and the desk. Null before UIRestyle has made the Jalnan font.
        public static Material Banner => banner ? banner : banner = Outlined(Display, .3f, true);
        public static Material Label => label ? label : label = Outlined(Display, .24f, false);
        // Caption: small Pretendard Bold sentences in white on the blue backdrop (the code editor's shortcut line), the same
        // thin ink outline as Label.
        public static Material Caption => caption ? caption : caption = Outlined(Bold, .2f, false);
        static Material banner, label, caption;

        // Body text is Pretendard Bold (비주얼_레퍼런스.md 2): every text under root not set in Jalnan (regular Pretendard, Malgun
        // Gothic) switches to it. The game's strings use no glyph Pretendard lacks; texts with a material of their own (glow,
        // outline) keep theirs.
        public static void BoldBody(Component root)
        {
            if (!Bold || !root) return;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                if (text.font && text.font != Bold && text.font != Display && text.font != Lines && text.fontSharedMaterial == text.font.material)
                { text.font = Bold; text.fontStyle &= ~FontStyles.Bold; }
        }
        static Material Outlined(TMP_FontAsset font, float width, bool drop)
        {
            if (!font) return null;
            var material = new Material(font.material) { name = font.name + (drop ? " Banner" : " Label") };
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, width); material.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            if (drop)
            {
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, Ink); material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.5f);
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, .3f); material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0);
            }
            return material;
        }

        // Sliced sticker art on an Image; the corners shrink to fit small rects.
        public static Image Style(Image image, Sprite sprite, Color fill)
        {
            if (!image) return image;
            image.sprite = sprite; image.type = sprite && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = fill;
            if (sprite)
            {
                var size = image.rectTransform.rect.size; var b = sprite.border;
                float fit = Mathf.Max(1, (b.y + b.w) / Mathf.Max(1, size.y * .9f), (b.x + b.z) / Mathf.Max(1, size.x * .9f));
                image.pixelsPerUnitMultiplier = size.y > 0 ? fit : 1;
            }
            return image;
        }

        public static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }
}
