using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // Where the boss's entrance shot holds the boss and where its title goes (DefenseBossWarning.Look).
    public enum BossEntranceLook { Current, TopBand, BottomBand, BigThenTop, SideTag, CentreBand }

    // The boss's entrance warning (12차 120), shown over the map while the camera holds on the boss. Five drafts to choose
    // from; Style picks the one the game plays. The played draft is the BossWarningUI module (UI/Modules/BossWarningUI.prefab,
    // under the scene's BossWarningCanvas, order 70, under the tutorial's 80): root is its Warning layer, shown and faded
    // here; the battle plays it (its screen controller). The other drafts are built when previewed.
    public sealed class DefenseBossWarning : MonoBehaviour
    {
        public static readonly string[] Drafts = { "hazard_bands", "glitch_title", "terminal_window", "boss_reticle", "comic_burst" };
        // ponytail: draft 0 until the team picks one; then delete the other four builders.
        public static int Style = 0;
        // As long as the boss's entrance holds the battle (DefenseBossAura's beats).
        public const float Seconds = DefenseBossAura.EntranceSeconds;
        // The red WARNING band lay across the middle of the screen, right over the boss the camera held there (2026-12-03, the
        // user's screenshot: '건물하고 너무 겹쳐서 보스가 눈에 안 들어와'). It stands BandRaise over the middle now, the boss is
        // framed under it (DefenseSelectionCamera.FocusBoss, in BossZone), and it folds away over FoldSeconds before the camera
        // leaves the boss (DefenseBossAura.CameraBackAt), so it never lies over the boss on its way back to the player's view.
        // The yellow-black bands at the top and bottom stay to the end.
        public const float BandRaise = 200, BandHeight = 190, FoldSeconds = .25f, FoldAt = DefenseBossAura.CameraBackAt - FoldSeconds;
        // The deck along the bottom of the battle's screen (DeckUI, 185 high, over the bottom band's 96), which stays up.
        const float DeckHeight = 185;
        // Where on screen the boss may stand while the WARNING shows, as shares of the screen's height from its bottom: over the
        // deck and under the raised band. The canvases scale from 1920 x 1080, width and height matched half and half.
        public static Vector2 BossZone(float width, float height)
        {
            if (Centred) return LookZone(width, height);
            float scale = Mathf.Sqrt(width / 1920f * (height / 1080f));
            return new Vector2(DeckHeight * scale / height, .5f + (BandRaise - BandHeight / 2) * scale / height);
        }
        // The yellow-black bands' height (Bands, and the baked prefab's).
        const float StripeHeight = 96;
        // What of the screen the WARNING leaves open, as shares of its height from its bottom: over the bottom band and under
        // the raised one (x-y), over the raised band and under the top one (z-w). The boss's shot fills it with the map
        // (2026-12-03, the team's capture: half the screen was the empty grid round the map).
        public static Vector4 Open(float width, float height)
        {
            if (Centred) return LookOpen(width, height);
            float scale = Mathf.Sqrt(width / 1920f * (height / 1080f)) / height;
            return new Vector4(StripeHeight * scale, .5f + (BandRaise - BandHeight / 2) * scale, .5f + (BandRaise + BandHeight / 2) * scale, 1 - StripeHeight * scale);
        }

        // ---- the entrance's looks (2026-12-04) ----
        // The user's screenshot of the boss rising out of its portal low in the picture: '이 애니메이션이 나올때 너무 아래로 보여주는
        // 게 큰 거 같아 가운데로 바뀌면 좋을 거 같은데 그럼 보스 출현이라는 글자랑 겹칠 거 같아서 보스 출현 다 다르게 영상 뽑아서 보여줘
        // 그 중에서 선택할게'. It sat low because the shot framed it in the strip between the deck and the raised band (BossZone),
        // its middle about 36% up the screen. Current is that shot and band as they were. The others hold the boss's middle at
        // CentreHeight (a touch over the screen's middle: its portal adds weight under its feet), slid at most CentredSlide off
        // the middle across, from its landing through its roar, and keep the title off it (draft 0's bands; the other drafts
        // only get the shot):
        //   TopBand: the band thinner (ThinBand) right under the top hazard stripe (which lies over the HUD's top bar).
        //   BottomBand: the same thin band in the lower third, over the deck and under the boss's feet and portal.
        //   BigThenTop: the band large over the middle while the effects gather (nothing stands there yet); as the boss drops in
        //     it shrinks and slides up into a small tag under the top stripe (ShrinkAt to LandAt), clear before it lands.
        //   SideTag: no middle band; a stacked tag (BOSS, 보스 출현, the name the boss bar gives it) slides in at the left or
        //     right third, on the side away from the boss (DefenseSelectionCamera.FramedBoss), punched by the landing and
        //     shaken by the roar.
        //   CentreBand (2026-12-04, after the pick: '경고 표시 가운데로 오게해줘', '보스 등장 애니메이션 너무 하이앵글이야 4번째
        //     사진처럼 각도를 바꿔줘', with the 마지막 웨이브 call as the picture of it): BottomBand's thin band with its middle on
        //     the screen's middle (the call's band, WaveUI, stands 104 higher), and the low close shot (LowShot): the boss big, its
        //     feet under the band, the band over its legs, its chest, arms and head over the band.
        // The hazard stripes, the fold before CameraBackAt and every beat stay as they were. ScreenTour.BossEntranceLooks films
        // each; Look is the one the game plays.
        public static readonly string[] LookNames = { "현재", "위 띠", "아래 띠", "먼저 크게 후 위로", "옆 태그", "가운데 띠" };
        // The user picked 시안2 아래 띠 (2026-12-04: '보스 출현은 하단에 경고 표시'), then asked the same day for the band in the
        // middle and the camera lower ('경고 표시 가운데로 오게해줘', '... 너무 하이앵글이야'): 가운데 띠. The tour's stage-2 shot
        // films it.
        public const BossEntranceLook RecommendedLook = BossEntranceLook.CentreBand;
        public static BossEntranceLook Look = RecommendedLook;
        public static bool Centred => Look != BossEntranceLook.Current;
        // The low close shot (DefenseSelectionCamera.FrameBoss) goes with the centred band; the other looks keep their shots.
        public static bool LowShot => Look == BossEntranceLook.CentreBand;
        public const float CentreHeight = .53f, CentredSlide = .125f;
        const float Gap = 10, ThinBand = 124, BigBand = 250, TagBand = 92, TagWidth = 520;
        const float ShrinkAt = DefenseBossAura.DropAt - .12f, ShrinkSeconds = DefenseBossAura.LandAt - ShrinkAt;
        const float SideWidth = 460, SideHeight = 300, SideIn = .1f, SideInSeconds = .35f;
        // A look's band as its lower and upper edge over the screen's middle, in canvas units, the canvas `half` units high
        // (540 at 16:9; BigThenTop's where it ends, the tag; SideTag has none).
        static Vector2 BandEdges(BossEntranceLook look, float half) => look switch
        {
            BossEntranceLook.TopBand => new Vector2(half - StripeHeight - Gap - ThinBand, half - StripeHeight - Gap),
            BossEntranceLook.BottomBand => new Vector2(-half + DeckHeight + Gap, -half + DeckHeight + Gap + ThinBand),
            BossEntranceLook.CentreBand => new Vector2(-ThinBand / 2, ThinBand / 2),
            BossEntranceLook.BigThenTop => new Vector2(half - StripeHeight - Gap - TagBand, half - StripeHeight - Gap),
            _ => new Vector2(BandRaise - BandHeight / 2, BandRaise + BandHeight / 2),
        };
        // BossZone for the looks other than Current: over the deck and under the band, over the band and under the top stripe
        // (BottomBand), or between the deck and the top stripe (SideTag; CentreBand, whose band the shot lays over its legs).
        static Vector2 LookZone(float width, float height)
        {
            float scale = Mathf.Sqrt(width / 1920f * (height / 1080f)), half = height / scale * .5f, top = 1 - StripeHeight * scale / height;
            var edges = BandEdges(Look, half);
            return Look switch
            {
                BossEntranceLook.BottomBand => new Vector2(.5f + edges.y * scale / height, top),
                BossEntranceLook.SideTag or BossEntranceLook.CentreBand => new Vector2(DeckHeight * scale / height, top),
                _ => new Vector2(DeckHeight * scale / height, .5f + edges.x * scale / height),
            };
        }
        // Open for the looks other than Current: the larger open part first (x-y), the smaller second (z-w); CentreBand's
        // halves are as large, under the band first (y: the band's lower edge, which the low shot sets the boss's feet by).
        static Vector4 LookOpen(float width, float height)
        {
            float scale = Mathf.Sqrt(width / 1920f * (height / 1080f)), half = height / scale * .5f, stripe = StripeHeight * scale / height;
            var edges = BandEdges(Look, half);
            float low = .5f + edges.x * scale / height, high = .5f + edges.y * scale / height;
            return Look switch
            {
                BossEntranceLook.BottomBand => new Vector4(high, 1 - stripe, stripe, low),
                BossEntranceLook.SideTag => new Vector4(stripe, 1 - stripe, stripe, 1 - stripe),
                _ => new Vector4(stripe, low, high, 1 - stripe),
            };
        }
        // A middle band's layout in canvas units: its middle over the screen's middle, its size, and its two lines' places in it
        // and scales (WARNING's, then the sub line's).
        readonly struct BandLayout
        {
            public readonly float y, width, height, titleScale, subScale; public readonly Vector2 title, sub;
            public BandLayout(float y, float width, float height, Vector2 title, float titleScale, Vector2 sub, float subScale)
            { this.y = y; this.width = width; this.height = height; this.title = title; this.titleScale = titleScale; this.sub = sub; this.subScale = subScale; }
            public static BandLayout Lerp(BandLayout a, BandLayout b, float k) => new BandLayout(Mathf.Lerp(a.y, b.y, k), Mathf.Lerp(a.width, b.width, k),
                Mathf.Lerp(a.height, b.height, k), Vector2.Lerp(a.title, b.title, k), Mathf.Lerp(a.titleScale, b.titleScale, k), Vector2.Lerp(a.sub, b.sub, k), Mathf.Lerp(a.subScale, b.subScale, k));
        }
        // Draft 0's band as built (Bands) or baked (the prefab's, read in BindBands): Current's.
        static readonly BandLayout BuiltBand = new BandLayout(BandRaise, 1920, BandHeight, new Vector2(0, 22), 1, new Vector2(0, -52), 1);
        // Where look's band rests (BigThenTop: the tag it ends as), from Current's (`band`).
        static BandLayout Resting(BossEntranceLook look, BandLayout band, float half)
        {
            var edges = BandEdges(look, half); float middle = (edges.x + edges.y) * .5f;
            return look switch
            {
                BossEntranceLook.TopBand or BossEntranceLook.BottomBand or BossEntranceLook.CentreBand =>
                    new BandLayout(middle, band.width, ThinBand, new Vector2(0, 16), .62f, new Vector2(0, -36), .7f),
                BossEntranceLook.BigThenTop => new BandLayout(middle, TagWidth, TagBand, new Vector2(0, 12), .5f, new Vector2(0, -27), .52f),
                _ => band,
            };
        }
        // BigThenTop's band before the boss drops in: large over the screen's middle.
        static BandLayout Big(BandLayout band) => new BandLayout(0, band.width, BigBand, new Vector2(0, 30), 1.35f, new Vector2(0, -78), 1.15f);

        static readonly Color Red = new Color(1, .18f, .22f), Yellow = new Color(1, .82f, .18f), Ink = new Color(.06f, .07f, .1f);
        [SerializeField, HideInInspector] RectTransform root;
        [SerializeField, HideInInspector] int bakedStyle = -1;
        [SerializeField, HideInInspector] Texture2D hazardTexture; // Resources/LearningSkins/BossHazard
        [SerializeField, HideInInspector] Sprite guideArt; // 디버, surprised (UI/Learning/GuideRobotSurprised)
        Action<float> animate;
        float startedAt = -1;
        TMP_FontAsset font;

        public void Play(int style)
        {
            if (!root) Build();
            if (style == bakedStyle && style == 0) animate = BindBands();
            else
            {
                foreach (Transform child in root) Destroy(child.gameObject);
                sideTag = null; // gone at the end of this frame: made again if wanted
                bakedStyle = -1;
                animate = style switch { 1 => Glitch(), 2 => Terminal(), 3 => Reticle(), 4 => Burst(), _ => Bands() };
            }
            // The side tag rides on draft 0's motion (built here, not in Bands, which the editor's bake runs too).
            var tag = style == 0 ? SideTagMotion() : null;
            if (tag != null) { var bands = animate; animate = t => { bands(t); tag(t); }; }
            startedAt = GameClock.Now; // waits behind the Esc menu with the entrance
            root.gameObject.SetActive(true);
            animate(0);
        }

        public void Hide() { if (root) root.gameObject.SetActive(false); startedAt = -1; }

        void Update()
        {
            if (startedAt < 0) return;
            float t = GameClock.Now - startedAt;
            if (t >= Seconds) { Hide(); return; }
            animate(t);
            // Everything fades out over the last .3 s.
            root.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01((Seconds - t) / .3f);
        }

        public bool Baked => root && bakedStyle == Style;
#if UNITY_EDITOR
        public void Bake(Texture2D hazard, Sprite guide)
        {
            hazardTexture = hazard; guideArt = guide;
            if (!root) Build();
            for (int i = root.childCount - 1; i >= 0; i--) DestroyImmediate(root.GetChild(i).gameObject);
            font = UITheme.Display;
            Bands(); bakedStyle = 0;
            root.gameObject.SetActive(false);
        }
#endif
        void Build()
        {
            var canvasObject = new GameObject("BossWarningCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 70;
            var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var group = canvasObject.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
            root = (RectTransform)canvasObject.transform;
            font = UITheme.Display;
            root.gameObject.SetActive(false);
        }

        // ---- the five drafts ----

        // 0: yellow-black hazard bands slide in top and bottom; a red band over the middle (BandRaise) reads WARNING, blinking.
        Action<float> Bands()
        {
            var top = Stripes("TopBand", new Vector2(0, 1), 96); var bottom = Stripes("BottomBand", new Vector2(0, 0), 96);
            var band = Box("MiddleBand", new Color(.55f, .02f, .05f, .82f), Vector2.zero, new Vector2(1920, BandHeight));
            var title = Label("Warning", band, "WARNING", 104, Yellow, new Vector2(0, 22));
            Label("Sub", band, "거대한 오류 코드 출현!", 40, Color.white, new Vector2(0, -52));
            return BandsMotion(top, bottom, band, title, BuiltBand);
        }
        // The baked bands (the BossWarningUI module's prefab), found by name; they slide in to where the prefab puts them.
        Vector2? topRest, bottomRest, bandRest;
        BandLayout? bakedBand; // the prefab's middle band as baked, before any look moved it: Current's
        Action<float> BindBands()
        {
            var top = (RectTransform)root.Find("TopBand"); var bottom = (RectTransform)root.Find("BottomBand");
            var band = (RectTransform)root.Find("MiddleBand");
            var title = band.Find("Warning").GetComponent<TMP_Text>(); var sub = (RectTransform)band.Find("Sub");
            topRest ??= top.anchoredPosition; bottomRest ??= bottom.anchoredPosition; bandRest ??= band.anchoredPosition;
            bakedBand ??= new BandLayout(BandRaise, band.sizeDelta.x, band.sizeDelta.y, title.rectTransform.anchoredPosition, title.rectTransform.localScale.y,
                sub ? sub.anchoredPosition : Vector2.zero, sub ? sub.localScale.y : 1);
            return BandsMotion((top, top.GetComponent<RawImage>()), (bottom, bottom.GetComponent<RawImage>()), band, title, bakedBand.Value, topRest.Value, bottomRest.Value, bandRest.Value);
        }
        // `rest` is the middle band as Current shows it; the look (read now) moves, sizes and scales it from there every frame,
        // so a look played after another starts from its own layout. Current sets the band's place, size and lines to what they
        // were and keeps its old motion: the band opens over .25 s, blinks, and folds away at FoldAt.
        Action<float> BandsMotion((RectTransform rect, RawImage raw) top, (RectTransform rect, RawImage raw) bottom, RectTransform band, TMP_Text title, BandLayout rest, Vector2 topRest = default, Vector2 bottomRest = default, Vector2 bandRest = default)
        {
            var look = Look;
            var sub = (RectTransform)band.Find("Sub");
            float half = root && root.rect.height > 1 ? root.rect.height * .5f : 540;
            BandLayout to = Resting(look, rest, half), from = look == BossEntranceLook.BigThenTop ? Big(rest) : to;
            return t =>
            {
                float slide = Ease(t / .3f);
                top.rect.anchoredPosition = topRest + new Vector2(0, Mathf.Lerp(96, 0, slide)); bottom.rect.anchoredPosition = bottomRest + new Vector2(0, Mathf.Lerp(-96, 0, slide));
                top.raw.uvRect = bottom.raw.uvRect = new Rect(t * 1.5f, 0, 1920f / 64, 96f / 64);
                var at = look == BossEntranceLook.BigThenTop ? BandLayout.Lerp(from, to, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - ShrinkAt) / ShrinkSeconds))) : to;
                band.anchoredPosition = bandRest + new Vector2(0, at.y);
                band.sizeDelta = new Vector2(at.width, at.height);
                title.rectTransform.anchoredPosition = at.title; title.rectTransform.localScale = Vector3.one * at.titleScale;
                if (sub) { sub.anchoredPosition = at.sub; sub.localScale = Vector3.one * at.subScale; }
                band.localScale = new Vector3(1, look == BossEntranceLook.SideTag ? 0 : Ease(t / .25f) * (1 - Ease((t - FoldAt) / FoldSeconds)), 1);
                title.alpha = .55f + .45f * Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2.5f));
            };
        }

        // SideTag's tag (made once, on the canvas, kept hidden for the other looks): a dark panel with a red edge toward the
        // boss, BOSS, 보스 출현 and the boss's name as the boss bar gives it. It slides in from its side of the screen from SideIn,
        // its middle at the boss's height, kicks bigger as the boss lands, shakes with the roar, slides out from FoldAt.
        RectTransform sideTag, sideEdge; TMP_Text sideBoss;
        Action<float> SideTagMotion()
        {
            if (Look != BossEntranceLook.SideTag) { if (sideTag) sideTag.gameObject.SetActive(false); return null; }
            if (!sideTag)
            {
                if (!font) font = UITheme.Display;
                sideTag = Box("SideTag", new Color(.06f, .07f, .1f, .9f), Vector2.zero, new Vector2(SideWidth, SideHeight));
                sideEdge = Box("Edge", Red, Vector2.zero, new Vector2(14, SideHeight), sideTag);
                sideBoss = Label("Boss", sideTag, "BOSS", 120, Yellow, new Vector2(0, 76));
                var title = Label("Title", sideTag, "보스 출현", 70, Color.white, new Vector2(0, -22));
                Label("Name", sideTag, "거대한 오류 코드", 32, new Color(1, .55f, .6f), new Vector2(0, -100));
                if (UITheme.Banner) sideBoss.fontSharedMaterial = title.fontSharedMaterial = UITheme.Banner;
            }
            sideTag.gameObject.SetActive(true); sideTag.SetAsLastSibling();
            // Away from the boss: it stands at the middle or slid a little to one side (the shot's choice).
            float bossX = DefenseSelectionCamera.FramedBoss.x, side = bossX > .51f ? -1 : bossX < .49f ? 1 : -1;
            float width = root.rect.width > 1 ? root.rect.width : 1920, height = root.rect.height > 1 ? root.rect.height : 1080;
            float rest = side * width / 3, off = side * (width * .5f + SideWidth * .5f + 40), y = (CentreHeight - .5f) * height;
            sideEdge.anchoredPosition = new Vector2(-side * (SideWidth * .5f - 7), 0);
            return t =>
            {
                float x = Mathf.Lerp(Mathf.Lerp(off, rest, Ease((t - SideIn) / SideInSeconds)), off, Ease((t - FoldAt) / FoldSeconds));
                float land = t - DefenseBossAura.LandAt, roar = t - DefenseBossAura.RoarAt;
                float kick = land >= 0 && land < .3f ? .1f * Mathf.Sin(Mathf.PI * land / .3f) : 0;
                float shake = roar >= 0 && roar < DefenseBossAura.RoarSeconds ? 8 * (1 - roar / DefenseBossAura.RoarSeconds) : 0;
                sideTag.anchoredPosition = new Vector2(x + shake * Mathf.Sin(roar * 95), y + shake * Mathf.Cos(roar * 70));
                sideTag.localScale = Vector3.one * (1 + kick);
                sideBoss.alpha = .7f + .3f * Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2.5f));
            };
        }

        // 1: the screen darkens; BOSS splits into red and cyan copies that jitter, with scan lines running down.
        Action<float> Glitch()
        {
            var shade = Box("Shade", new Color(0, 0, 0, .55f), Vector2.zero, new Vector2(1920, 1080));
            var cyan = Label("Cyan", shade, "BOSS", 240, new Color(.2f, 1, 1, .8f), Vector2.zero);
            var red = Label("Red", shade, "BOSS", 240, new Color(1, .1f, .25f, .8f), Vector2.zero);
            var white = Label("White", shade, "BOSS", 240, Color.white, Vector2.zero);
            Label("Sub", shade, "ERROR_CODE.exe 가 깨어났어", 42, new Color(1, .55f, .6f), new Vector2(0, -170));
            var lines = new RectTransform[6];
            for (int i = 0; i < lines.Length; i++) lines[i] = Box("Scan" + i, new Color(1, 1, 1, .06f), Vector2.zero, new Vector2(1920, 10), shade);
            var noise = new System.Random(7);
            return t =>
            {
                bool burst = (int)(t * 12) % 5 == 0;
                float j = burst ? 14 : 4;
                cyan.rectTransform.anchoredPosition = new Vector2(-j + (float)noise.NextDouble() * 3, (float)noise.NextDouble() * 4 - 2);
                red.rectTransform.anchoredPosition = new Vector2(j - (float)noise.NextDouble() * 3, (float)noise.NextDouble() * 4 - 2);
                white.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1, Ease(t / .2f));
                for (int i = 0; i < lines.Length; i++) lines[i].anchoredPosition = new Vector2(0, 540 - Mathf.Repeat(t * 700 + i * 190, 1080));
            };
        }

        // 2: a red system window pops up and types its report line by line.
        Action<float> Terminal()
        {
            var window = Box("Window", new Color(.05f, .06f, .09f, .95f), new Vector2(0, 40), new Vector2(980, 380));
            var bar = Box("TitleBar", Red, new Vector2(0, 165), new Vector2(980, 50), window);
            var title = Label("Title", bar, "! SYSTEM ALERT", 30, Color.white, Vector2.zero);
            title.rectTransform.sizeDelta = new Vector2(920, 50); title.alignment = TextAlignmentOptions.Left;
            var body = Label("Body", window, "", 38, new Color(1, .45f, .45f), new Vector2(0, -25));
            body.rectTransform.sizeDelta = new Vector2(880, 280); body.alignment = TextAlignmentOptions.TopLeft;
            // Jalnan has no block glyphs, so the health bar is drawn with I.
            const string report = "> 거대한 오류 코드 감지\n> 체력: IIIIIIIIIIII  보통의 4배\n> 목표: 코어\n> 모든 로봇, 전투 준비!";
            return t =>
            {
                window.localScale = Vector3.one * Mathf.Lerp(.6f, 1, Ease(t / .18f));
                int shown = Mathf.Clamp(Mathf.FloorToInt((t - .15f) * 38), 0, report.Length);
                body.text = report.Substring(0, shown) + ((int)(t * 4) % 2 == 0 ? "_" : "");
            };
        }

        // 3: the camera holds the boss in the middle; red edges close in and a reticle locks onto it.
        Action<float> Reticle()
        {
            var edges = new[] {
                Box("EdgeTop", new Color(.8f, .02f, .05f, .45f), new Vector2(0, 500), new Vector2(1920, 80)),
                Box("EdgeBottom", new Color(.8f, .02f, .05f, .45f), new Vector2(0, -500), new Vector2(1920, 80)),
                Box("EdgeLeft", new Color(.8f, .02f, .05f, .35f), new Vector2(-930, 0), new Vector2(60, 1080)),
                Box("EdgeRight", new Color(.8f, .02f, .05f, .35f), new Vector2(930, 0), new Vector2(60, 1080)) };
            var outer = Ring("Outer", 360, 10); var inner = Ring("Inner", 230, 6);
            var pill = Box("Tag", Red, new Vector2(0, 230), new Vector2(240, 64));
            Label("BossTag", pill, "BOSS", 44, Color.white, Vector2.zero);
            var caption = Box("Caption", new Color(.05f, .06f, .09f, .85f), new Vector2(0, 420), new Vector2(760, 76));
            Label("CaptionText", caption, "거대한 오류 코드를 조준했어!", 38, Yellow, Vector2.zero);
            return t =>
            {
                float lockOn = Ease(t / .45f);
                outer.localScale = Vector3.one * Mathf.Lerp(2.2f, 1, lockOn); outer.localEulerAngles = new Vector3(0, 0, t * 60);
                inner.localScale = Vector3.one * Mathf.Lerp(.3f, 1, lockOn); inner.localEulerAngles = new Vector3(0, 0, -t * 90);
                foreach (var edge in edges) edge.GetComponent<Image>().color = new Color(.8f, .02f, .05f, .3f + .2f * Mathf.Abs(Mathf.Sin(t * 6)));
                pill.localScale = Vector3.one * (t < .45f ? 0 : 1 + .08f * Mathf.Sin(t * 10));
            };
        }

        // 4: a comic burst slams in with 디버 shouting from the corner.
        Action<float> Burst()
        {
            var back = Star("BurstInk", new Vector2(1040, 610), Ink);
            var star = Star("Burst", new Vector2(980, 560), Yellow);
            var title = Label("Title", star.rectTransform, "보스 등장!!", 120, Ink, new Vector2(0, 10));
            var guide = new GameObject("Guide", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            guide.rectTransform.SetParent(root, false); guide.rectTransform.anchoredPosition = new Vector2(-720, -330); guide.rectTransform.sizeDelta = new Vector2(260, 280);
            guide.sprite = guideArt; guide.preserveAspect = true; guide.enabled = guideArt;
            var shout = Box("Shout", Color.white, new Vector2(-470, -230), new Vector2(300, 90));
            Label("ShoutText", shout, "조심해!", 46, Red, Vector2.zero);
            return t =>
            {
                float pop = t < .18f ? Mathf.Lerp(0, 1.25f, t / .18f) : Mathf.Lerp(1.25f, 1, Ease((t - .18f) / .15f));
                star.rectTransform.localScale = back.rectTransform.localScale = Vector3.one * pop * (1 + .03f * Mathf.Sin(t * 18));
                star.rectTransform.localEulerAngles = back.rectTransform.localEulerAngles = new Vector3(0, 0, -4 + 2 * Mathf.Sin(t * 5));
                title.rectTransform.localEulerAngles = Vector3.zero;
                guide.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-1100, -720, Ease((t - .2f) / .3f)), -330);
                shout.localScale = Vector3.one * Ease((t - .45f) / .15f);
            };
        }

        // ---- small builders ----

        static float Ease(float x) { x = Mathf.Clamp01(x); return 1 - (1 - x) * (1 - x) * (1 - x); }

        RectTransform Box(string name, Color color, Vector2 position, Vector2 size, Transform parent = null)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent ? parent : root, false);
            image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = size;
            image.color = color; image.raycastTarget = false;
            return image.rectTransform;
        }

        TMP_Text Label(string name, Transform parent, string text, float size, Color color, Vector2 position)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false); label.rectTransform.anchoredPosition = position; label.rectTransform.sizeDelta = new Vector2(1600, size * 1.4f);
            if (font) label.font = font;
            label.text = text; label.fontSize = size; label.color = color; label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false; label.raycastTarget = false;
            return label;
        }

        (RectTransform rect, RawImage raw) Stripes(string name, Vector2 anchor, float height)
        {
            var raw = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.rectTransform.SetParent(root, false);
            raw.rectTransform.anchorMin = anchor; raw.rectTransform.anchorMax = new Vector2(1, anchor.y); raw.rectTransform.pivot = anchor;
            raw.rectTransform.sizeDelta = new Vector2(0, height); raw.texture = hazardTexture ? hazardTexture : HazardTexture(); raw.raycastTarget = false;
            return (raw.rectTransform, raw);
        }

        RectTransform Ring(string name, float size, float width)
        {
            var raw = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.rectTransform.SetParent(root, false); raw.rectTransform.sizeDelta = new Vector2(size, size);
            raw.texture = RingTexture(width / size); raw.color = Red; raw.raycastTarget = false;
            return raw.rectTransform;
        }

        static Texture2D hazard, ring;
        public static Texture2D HazardTexture()
        {
            if (hazard) return hazard;
            hazard = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) hazard.SetPixel(x, y, (x + y) % 64 < 32 ? Yellow : Ink);
            hazard.Apply();
            return hazard;
        }
        // A dashed ring: eight arcs with gaps, the band `width` of the radius.
        static Texture2D RingTexture(float width)
        {
            if (ring) return ring;
            const int n = 256; ring = new Texture2D(n, n) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2) * 8, 1);
                bool on = r <= 1 && r >= 1 - 2 * width && angle < .72f;
                ring.SetPixel(x, y, on ? Color.white : Color.clear);
            }
            ring.Apply();
            return ring;
        }

        RawImage Star(string name, Vector2 size, Color color)
        {
            var raw = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.rectTransform.SetParent(root, false); raw.rectTransform.sizeDelta = size;
            raw.texture = StarTexture(); raw.color = color; raw.raycastTarget = false;
            return raw;
        }
        static Texture2D star;
        // A sixteen-point comic starburst mask.
        static Texture2D StarTexture()
        {
            if (star) return star;
            const int n = 256, points = 16; star = new Texture2D(n, n) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Repeat(Mathf.Atan2(dy, dx) / (Mathf.PI * 2) * points, 1);   // 0..1 across one point
                float edge = Mathf.Lerp(.72f, 1, 1 - Mathf.Abs(a * 2 - 1));                  // tip at the middle
                star.SetPixel(x, y, r <= edge ? Color.white : Color.clear);
            }
            star.Apply();
            return star;
        }
    }
}
