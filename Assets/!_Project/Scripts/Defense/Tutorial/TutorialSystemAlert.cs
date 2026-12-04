using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // Lines spoken by "시스템" show here: a red alarm banner (outlined message on a hazard-striped bar over a pulsing red
    // vignette) that plays the warning sound and fades out after a fixed time. With cards (1-1 A01) three warning cards
    // slam in above the bar first, each with the sound. The visuals are built once in the editor inside the scene's boot
    // overlay (panel + CanvasGroup) and saved with it (13차 127, Tools/Optimize/128 Bake Battle UI); only a scene that was
    // never baked builds them at load.
    public sealed class TutorialSystemAlert : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] CanvasGroup fade;
        [SerializeField] TMP_Text message;
        [SerializeField] AudioSource warning;
        [SerializeField, Min(.1f)] float seconds = 1.5f, fadeSeconds = .6f;
        // ponytail: the card wording is fixed here (1-1 A01 only); move it to the sequence if another alert needs cards.
        static readonly (string title, string body)[] Cards =
        {
            ("비정상 코드 감지", "개발툴 내부에서 비정상적인\n코드가 감지되었습니다."),
            ("무단 접근 시도", "허용되지 않은 동작이\n감지되었습니다."),
            ("시스템 이상", "개발 환경의 이상 행위가\n발견되었습니다."),
        };
        static readonly Color Red = new Color(1, .16f, .2f), DarkRed = new Color(.32f, .02f, .04f);
        float clock, duration;
        bool withCards;
        // The scene's first alarm (1-1 A01, right as the loading black lifts) is black from its first frame: fading the
        // black in let the HUD and map show through (play test). Later ones (1-1 D10, mid battle) still fade in.
        bool shown, instant;
        int sounded;
        [SerializeField, HideInInspector] RectTransform bar, stripes, shake;
        [SerializeField, HideInInspector] Image vignette;
        Image[] stripeImages;
        float stripeOuter;
        [SerializeField, HideInInspector] List<RectTransform> cardRects = new List<RectTransform>();
        [SerializeField, HideInInspector] List<CanvasGroup> cardGroups = new List<CanvasGroup>();
        readonly List<(RectTransform rect, CanvasGroup group)> cards = new List<(RectTransform, CanvasGroup)>();
        // The alarm's look: the letters' glow material and the disc, triangle and vignette (Resources/LearningSkins, UI).
        [SerializeField, HideInInspector] Material glow;
        [SerializeField, HideInInspector] Sprite circleSprite, triangleSprite, vignetteSprite;
        [SerializeField, HideInInspector] bool baked;
        public bool Baked => baked;
        public bool IsShowing => panel.activeSelf;

        void Awake()
        {
            if (!panel || !fade || !message || !warning) throw new InvalidOperationException(name + ": 시스템 경고 UI 참조 누락");
            VolumeSettings.Route(warning);
            if (!baked) Build();
            FitStripes();
            barRest = bar.anchoredPosition;
            for (int i = 0; i < cardRects.Count; i++) cards.Add((cardRects[i], cardGroups[i]));
            panel.SetActive(false);
        }

        // spoken: the length of the line's recording; the banner stays until it has been read out.
        public void Show(string text, bool showCards = false, float spoken = 0)
        {
            message.text = text ?? ""; withCards = showCards;
            // New glyphs join the dynamic font atlas while the alert is still dark, not when a card lands: adding them mid
            // sequence stalled a frame (about 1 s in the Editor, which re-imports the font asset) and broke the beat.
            message.font.TryAddCharacters(message.text + (showCards ? string.Concat(Cards.Select(c => c.title + c.body)) : ""));
            clock = 0; duration = Mathf.Max(seconds + (showCards ? Land(Cards.Length) : 0), spoken + .3f);
            foreach (var card in cards) card.rect.gameObject.SetActive(showCards);
            // The bar sits under the cards (40 below the prefab's place), or at that place on its own.
            bar.anchoredPosition = barRest + new Vector2(0, showCards ? -40 : 0);
            panel.SetActive(true);
            instant = !shown; shown = true;
            sounded = 0;
            Animate();
            if (!showCards && warning.clip) warning.Play();
        }
        public void Hide() => panel.SetActive(false);
        Vector2 barRest;

        void Update()
        {
            if (!IsShowing) return;
            // Stalled frames do not count: the first frames after the scene opens (1-1 A01) freeze for over a second, and a card
            // landing just before one read as "탁 … 탁 탁" (play test). Slow but running frames still count (a 1/30 cap slowed
            // every beat at 20 fps).
            float step = GameClock.Delta;
            if (step < .25f) clock += step;
            if (clock >= duration) { Hide(); return; }
            while (withCards && sounded < cards.Count && clock >= Land(sounded)) { sounded++; if (warning.clip) warning.PlayOneShot(warning.clip); }
            Animate();
        }

        void Animate()
        {
            float t = clock;
            fade.alpha = Mathf.Min(instant ? 1 : Mathf.Clamp01(t / .12f),Mathf.Clamp01((duration - t) / fadeSeconds));
            vignette.color = new Color(Red.r, Red.g, Red.b, .24f + .16f * Mathf.Sin(t * 7));
            // Cards slam in one after another (big and clear, then settle).
            for (int i = 0; i < cards.Count; i++)
            {
                float k = Mathf.Clamp01((t - Land(i)) / .22f);
                cards[i].group.alpha = k;
                cards[i].rect.localScale = Vector3.one * Mathf.Lerp(1.35f, 1, 1 - (1 - k) * (1 - k));
            }
            // The bar opens sideways one beat after the last card; the message flickers on like a failing screen.
            float barStart = withCards ? Land(cards.Count) : 0;
            float open = Mathf.Clamp01((t - barStart) / .25f);
            bar.localScale = new Vector3(1 - (1 - open) * (1 - open), 1, 1);
            float lit = t - barStart - .2f;
            message.alpha = lit < 0 ? 0 : lit < .35f ? (Mathf.Sin(lit * 90) > -.2f ? 1 : .15f) : .93f + .07f * Mathf.Sin(t * 9);
            // Each side's stripes march left and wrap inside their band; the alpha follows the position (in over the first
            // spacing, out to nothing at the frame), so a stripe appears and leaves transparent and is never seen cut.
            int half = stripeImages.Length / 2; float band = half * StripeSpacing;
            for (int i = 0; i < stripeImages.Length; i++)
            {
                float side = i < half ? -1 : 1, d = Mathf.Repeat(i % half * StripeSpacing - side * t * 70, band);
                stripeImages[i].rectTransform.anchoredPosition = new Vector2(side * (stripeOuter - band + d), 0);
                var c = stripeImages[i].color; c.a = .85f * Mathf.Clamp01(Mathf.Min(d / StripeSpacing, (band - d) / (band - StripeSpacing)));
                stripeImages[i].color = c;
            }
            // A short jolt when the cards land.
            float jolt = Mathf.Clamp01(1 - (withCards ? t - barStart : t) / .25f);
            if (withCards) for (int i = 0; i < cards.Count; i++) jolt = Mathf.Max(jolt, Mathf.Clamp01(1 - Mathf.Abs(t - Land(i) - .2f) / .25f));
            shake.anchoredPosition = new Vector2(Mathf.Sin(t * 83) * 9, Mathf.Cos(t * 71) * 6) * jolt;
        }

        // The three cards and then the bar come at one even beat (planner); the bar then stays as long as a bar-only alert.
        const float Beat = .5f;
        static float Land(int panel) => .1f + panel * Beat;

#if UNITY_EDITOR
        public void Bake(Sprite circle, Sprite triangle, Sprite vignetteGlow, Material glowMaterial)
        {
            if (baked) return;
            circleSprite = circle; triangleSprite = triangle; vignetteSprite = vignetteGlow; glow = glowMaterial;
            Build();
            baked = true;
        }
#endif
        // ---- the visuals ----
        void Build()
        {
            var root = (RectTransform)panel.transform;
            if (panel.TryGetComponent<Image>(out var background)) background.color = Color.black;
            vignette = NewImage("Alarm vignette", root, vignetteSprite ? vignetteSprite : Vignette(), Color.clear); Stretch(vignette);
            shake = Stretch(New("Alarm content", root));
            // Jalnan like every other heading, so the alarm reads as part of the game rather than a terminal (play feedback:
            // the square red frames looked stiff). Panels and stripes are rounded a little (ui_fill), framed thicker, on a shadow.
            if (UITheme.Display) message.font = UITheme.Display;
            // Light letters with a dark maroon outline and a hard dark drop, the banner look in the alarm's colours (Jalnan's
            // material has no glow pass; the glow stays for a font that has one).
            if (!glow) { glow = new Material(message.fontSharedMaterial); Glow(glow); }

            bar = New("Alarm bar", shake); bar.sizeDelta = new Vector2(1560, 92);
            Panel(bar, BarWide, BarRadius, new Color(.36f, 0, .04f, .92f));
            var mask = Stretch(New("Stripes mask", bar)); mask.gameObject.AddComponent<RectMask2D>();
            stripes = New("Stripes", mask); stripes.anchorMin = stripes.anchorMax = new Vector2(.5f, .5f); stripes.sizeDelta = new Vector2(1560, 92);
            // Six slanted stripes at each end, scrolling (laid out by Animate); the middle stays clear for the message.
            for (int i = 0; i < 12; i++)
            {
                var stripe = Rounded(NewImage("Stripe", stripes, null, new Color(1, .1f, .15f, .85f)), 7).rectTransform;
                stripe.sizeDelta = new Vector2(18, 70); stripe.localEulerAngles = new Vector3(0, 0, -25);
            }
            message.transform.SetParent(bar, false);
            var text = message.rectTransform;
            text.anchorMin = text.anchorMax = text.pivot = new Vector2(.5f, .5f);
            text.sizeDelta = new Vector2(1000, 90); text.anchoredPosition = Vector2.zero;
            // Midline: the line by its drawn shape, in the bar's middle (2026-12-04, 'UI 에서 글자나 여백이 안 맞는 경우가 종종 있어 중앙 정렬시켜').
            message.textWrappingMode = TextWrappingModes.NoWrap; message.alignment = TextAlignmentOptions.Midline;
            message.fontSize = 42; message.fontStyle = UITheme.Display ? FontStyles.Normal : FontStyles.Bold; message.color = Color.white;
            message.enableAutoSizing = true; message.fontSizeMax = 42; message.fontSizeMin = 30; // longer lines stay inside the stripes
            message.fontSharedMaterial = glow;

            var circle = circleSprite ? circleSprite : Circle(); var triangle = triangleSprite ? triangleSprite : Triangle();
            for (int i = 0; i < Cards.Length; i++)
            {
                var card = New("Warning card", shake); card.sizeDelta = new Vector2(350, 182);
                card.anchoredPosition = new Vector2((i - 1) * 382, 150);
                var group = card.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false;
                Panel(card, 0, 12, new Color(.16f, .01f, .03f, .97f));
                var ring = NewImage("Icon ring", card, circle, new Color(.95f, .1f, .15f, 1)).rectTransform;
                ring.sizeDelta = new Vector2(90, 90); ring.anchoredPosition = new Vector2(0, 91);
                var disc = NewImage("Icon", ring, circle, DarkRed).rectTransform; disc.sizeDelta = new Vector2(82, 82);
                var sign = NewImage("Sign", disc, triangle, Red).rectTransform; sign.sizeDelta = new Vector2(52, 46); sign.anchoredPosition = new Vector2(0, 2);
                Label(sign, "!", 30, Color.white, new Vector2(0, -6), new Vector2(40, 40));
                Label(card, Cards[i].title, 30, new Color(1, .9f, .9f), new Vector2(0, 12), new Vector2(330, 44)).fontStyle = UITheme.Display ? FontStyles.Normal : FontStyles.Bold;
                // Sentences in Pretendard Bold without the glow (the glow material is Jalnan's).
                var body = Label(card, Cards[i].body, 21, new Color(1, .76f, .76f), new Vector2(0, -48), new Vector2(330, 64));
                if (UITheme.Bold) { body.font = UITheme.Bold; body.fontSharedMaterial = UITheme.Bold.material; }
                cardRects.Add(card); cardGroups.Add(group);
            }
        }
        // The bar's fill reaches BarWide past its rect on each side; the stripe mask covers that fill less its rounded corners
        // (RectMask2D is square), and a stripe (18x70 at -25 deg, about 23 px either side of its centre) stops inside it.
        // Also run on a baked scene, whose mask was the bar's rect and cut the outer stripes 40 px inside the frame.
        const float BarWide = 40, BarRadius = 16, StripeHalf = 23, StripeSpacing = 40;
        void FitStripes()
        {
            var mask = (RectTransform)stripes.parent;
            mask.offsetMin = new Vector2(BarRadius - BarWide, 0); mask.offsetMax = new Vector2(BarWide - BarRadius, 0);
            stripes.anchoredPosition = Vector2.zero;
            stripeImages = stripes.GetComponentsInChildren<Image>(true);
            stripeOuter = bar.rect.width / 2 + BarWide - BarRadius - StripeHalf;
        }
        // The banner's letters: a red glow, a dark maroon outline and a hard dark drop over the heading font's material.
        public static void Glow(Material glow)
        {
            glow.EnableKeyword(ShaderUtilities.Keyword_Glow);
            glow.SetColor(ShaderUtilities.ID_GlowColor, new Color(1, .05f, .1f, .8f));
            glow.SetFloat(ShaderUtilities.ID_GlowOuter, .55f); glow.SetFloat(ShaderUtilities.ID_GlowPower, .75f);
            glow.EnableKeyword(ShaderUtilities.Keyword_Outline);
            glow.SetFloat(ShaderUtilities.ID_OutlineWidth, .25f); glow.SetColor(ShaderUtilities.ID_OutlineColor, new Color(.12f, 0, .02f));
            glow.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            glow.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(.08f, 0, .01f, .9f)); glow.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.45f);
            glow.SetFloat(ShaderUtilities.ID_UnderlayDilate, .25f); glow.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0);
        }

        TMP_Text Label(RectTransform parent, string text, float size, Color color, Vector2 position, Vector2 box)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false); label.rectTransform.sizeDelta = box; label.rectTransform.anchoredPosition = position;
            label.font = message.font; label.fontSharedMaterial = glow; label.fontSize = size; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.text = text;
            return label;
        }
        // A rounded panel behind parent's content: an ink shadow 6 px below, a 3 px red frame, then the dark fill. wide: how far
        // the fill reaches past parent's sides; radius: the fill's corner radius in px.
        static void Panel(RectTransform parent, float wide, float radius, Color fill)
        {
            var shadow = Stretch(Rounded(NewImage("Shadow", parent, null, new Color(0, 0, 0, .45f)), radius + 3));
            shadow.offsetMin = new Vector2(-wide - 3, -9); shadow.offsetMax = new Vector2(wide + 3, -3);
            var frame = Stretch(Rounded(NewImage("Frame", parent, null, new Color(1, .16f, .2f, .9f)), radius + 3));
            frame.offsetMin = new Vector2(-wide - 3, -3); frame.offsetMax = new Vector2(wide + 3, 3);
            var inside = Stretch(Rounded(NewImage("Fill", parent, null, fill), radius));
            inside.offsetMin = new Vector2(-wide, 0); inside.offsetMax = new Vector2(wide, 0);
        }
        // ui_fill is a white rounded square with a 16 px radius; the multiplier scales the corners to radius.
        static Image Rounded(Image image, float radius)
        {
            image.sprite = UITheme.Fill; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 16f / radius;
            return image;
        }
        static RectTransform New(string name, RectTransform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); return rect;
        }
        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false); image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return image;
        }
        static RectTransform Stretch(Component c)
        {
            var rect = (RectTransform)c.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
        static Sprite Draw(int size, Func<float, float, float> alpha)
        {
            var texture = DrawTexture(size, alpha);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
        }
        static Texture2D DrawTexture(int size, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha((x + .5f) / size, (y + .5f) / size))));
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }
        // Antialiased disc, triangle and a dark-centred red edge glow (saved as Resources/LearningSkins/Alert* by the editor).
        static readonly Func<float, float, float> CircleAlpha = (u, v) => (.5f - new Vector2(u - .5f, v - .5f).magnitude) * 128,
            TriangleAlpha = (u, v) => Mathf.Min(Mathf.Min(v - .08f, (.92f - v) * .5f - Mathf.Abs(u - .5f) + .02f), 1) * 128,
            VignetteAlpha = (u, v) => Mathf.Pow(Mathf.Clamp01(new Vector2((u - .5f) * 1.25f, v - .5f).magnitude * 1.6f - .35f), 1.6f);
        static Sprite Circle() => Draw(128, CircleAlpha);
        static Sprite Triangle() => Draw(128, TriangleAlpha);
        static Sprite Vignette() => Draw(128, VignetteAlpha);
        public static Texture2D CircleTexture() => DrawTexture(128, CircleAlpha);
        public static Texture2D TriangleTexture() => DrawTexture(128, TriangleAlpha);
        public static Texture2D VignetteTexture() => DrawTexture(128, VignetteAlpha);
    }
}
