using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // How a hit reads on the boss's plate (DefenseBossBar.Look, 2026-12-04, '보스 피 깎이는 거 시안 여러 개 영상 찍어서 보여줘').
    public enum BossHpLook { Current, Calm, CellBreak, LongTrail, NumberFlight }

    // The boss's health at the top of the screen, under the goal bar (2026-12-02, '보스는 위쪽에 피를 넣는 게 좋을 거 같아'):
    // up while a boss is on the road, its bar over its head hidden meanwhile (DefenseActorView.ShowHealth). The BossBarUI module
    // (UI/Modules/BossBarUI.prefab, under the battle's PlayerCanvas before the start check; UIModules.BuildBossBar): this on its
    // root, its parts wired below, its shapes PNGs in UI/Modules/BossBar. EditorBuild made it once; at run time only the fill,
    // the words and the motion change.
    // A boss's plate, not a stretched pill (2026-12-03, '보스 체력 UI 인데 UI가 그냥 늘어난 느낌이 강해. 또한 체력 깎일때의 모션을
    // 더 증가 시키는 게 좋을 거 같아'), in 남색 HUD (시안1, the user's pick of six designs, 2026-12-04, '시안 1이랑 사진으로 준 UI
    // 배치 확인해서 수정해줘'): the HUD's own navy panel, rounded, a thin pale-blue rim, no glow until low; a round portrait in a
    // coral ring inside it; a small coral BOSS chip, the name after it, its health in numbers on the right; a rounded bar
    // with depth (a shaded fill with a shine, an inner shadow) and three quarter marks. 640x76, its top 168 (96 under a
    // folded goal). It drops in once the fight is moving and its fill sweeps up. A hit, by its size: the plate recoils (and
    // shakes on a big one), the fill's
    // end flashes white, the chunk it took stays yellow a moment and drains, the portrait punches, the numbers pop and the
    // damage drops off the bar's end. Under 30% it pulses red (the rims red, a red glow round it). Its fall stamps 격파! and the
    // plate folds away. Its shapes are white, coloured by Image.color. On GameClock: still behind the Esc menu, and 2x-5x
    // leaves its pace alone.
    // Looks to choose from (2026-12-04, '보스 피 깎이는 거 시안 여러 개 영상 찍어서 보여줘'): the plate, its size, place and parts stay;
    // only how a hit reads changes. ScreenTour.BossHpLooks films each on the same hits.
    //   Current: all of the above, as 12-03.
    //   Calm: no recoil, shake or white; the fill eases down, a pale chunk trails it a moment, the number counts down with
    //     it, a small damage number; the low pulse slower and half as deep.
    //   CellBreak: no yellow chunk: the health a hit took breaks off as pieces (split at the cells' edges) that pop up, spin
    //     and fall away; a cell it empties flashes and kicks the plate.
    //   LongTrail: the chunk flashes white, holds longer in yellow, then drains ever faster in orange; the hits on it add up
    //     under it with how many there were (N연타); no shake but the fall's.
    //   NumberFlight: each hit's number pops out under the bar and flies into the health count, which counts down as it
    //     lands (a pop there, the portrait punched); the chunk holds until then; no shake but the fall's.
    [DefaultExecutionOrder(1)] // after the goal bar's controller, as WaveController: kept below the bar in the same frame
    public sealed class DefenseBossBar : MonoBehaviour
    {
        public static readonly string[] LookNames = { "현재", "차분하게", "칸 깨짐", "긴 잔상", "숫자 날아가기" };
        public const BossHpLook RecommendedLook = BossHpLook.CellBreak;
        // Current until the user picks one of the filmed looks; a plate up when it changes takes it at once.
        public static BossHpLook Look = BossHpLook.Current;
        // For ScreenTour.BossHpLooks: the plate's holder (what it films) and how long the plate has been up (-1 when it is not).
        public static RectTransform Holder => current ? current.holder : null;
        public static float UpFor => current && current.phase == Phase.Up ? current.since : -1;

        // Whether the boss's own bar over its head stays hidden: while a boss is on the road (the plate waits out its entrance
        // meanwhile) and while the plate goes away, so that bar never pops on in between. Asked when the head bar is drawn, so
        // the frame a boss comes in already hides it.
        public static bool Showing => current && current.isActiveAndEnabled && current.Covers();
        static DefenseBossBar current;

        // Layout in the canvas's units (1920x1080), from the plate's top left (x right, y down): the plate, the portrait in
        // it, BOSS and the name, the count, the bar under them.
        const float Width = 640, Height = 76, Top = 168; // Top: down from the screen's top, 8 (its gap) under the goal bar (64 at -128)
        const float BarX = 82, BarY = 44, BarWidth = Width - BarX - 14, BarHeight = 18, IconBox = 58;
        const float GlowSpread = 16;
        static readonly Color RimColor = UITheme.Hex(0x6E9CC4), BodyColor = UITheme.Hex(0x132638), PortraitColor = UITheme.Hex(0x0B1726),
            TrackColor = UITheme.Hex(0x08121E), TickColor = new Color(.03f, .07f, .12f, .85f),
            FillColor = UITheme.Hex(0xFF5A6A), LowFillColor = UITheme.Hex(0xFF1530),
            LowRimColor = UITheme.Hex(0xFF3347), GlowColor = new Color(1, .1f, .18f, 0), LowGlowColor = new Color(1, .1f, .18f, .95f),
            BackdropColor = UITheme.Hex(0x8A2640), LowTextColor = UITheme.Hex(0xFF8C8C),
            HurtColor = new Color(1, .45f, .45f), DeadColor = new Color(.4f, .4f, .45f);

        // The entrance: the battle stands still through the boss's own (DefenseBattle's hold, DefenseBossAura), so the plate
        // waits until the fight has moved FightMoving battle seconds, then EnterDelay more; it drops EnterLift px in over
        // EnterSeconds with a little overshoot, the portrait pops in from PortraitAt, the fill sweeps up from SweepAt (the
        // number counting with it) and a shine runs along the bar from ShineAt.
        const float FightMoving = .15f, EnterDelay = .25f, EnterLift = 46, EnterSeconds = .45f, PortraitAt = .12f, PortraitSeconds = .35f,
            SweepAt = .3f, SweepSeconds = .6f, ShineAt = .9f, ShineSeconds = .5f;
        // A hit's strength: the square root of its share of the boss's health over BigHit, so 1% is .26, 5% .58, BigHit or more 1.
        const float BigHit = .15f;
        // The plate's recoil (a spring kicked down at RecoilKick px/s at full strength: a stream of hits holds it down instead of
        // jittering) and its shake (MaxShake px at full trauma, cubed, so only big hits really shake it; a hit raises trauma to
        // its strength rather than adding to it, so many small hits never pile up into a big shake).
        const float RecoilKick = 170, RecoilSpring = 300, RecoilDamp = 20, MaxShake = 12, ShakeHz = 18, ShakeTilt = .15f, TraumaStack = .1f, TraumaDecay = 2.5f;
        // The yellow chunk a hit takes: held ChipHold after the last hit (at most ChipMaxHold from the first, so a steady stream
        // still drains it), then drained at ChipDrainMin + ChipDrainRate x what is left, a second.
        const float ChipHold = .45f, ChipMaxHold = 1.2f, ChipDrainMin = .15f, ChipDrainRate = 3.5f;
        // The white: over the chunk just taken (SliceSeconds), on the fill's end (EdgeSeconds, EdgeWidth + EdgeExtra px by
        // strength), over the whole plate on a big hit (Blink x strength², fading over BlinkSeconds; full on the boss's fall).
        const float SliceSeconds = .16f, EdgeSeconds = .22f, EdgeWidth = 14, EdgeExtra = 38, Blink = .3f, BlinkSeconds = .3f;
        // The portrait's punch (a spring in its scale kicked at PunchKick at full strength, tilting PunchTilt degrees a unit) and
        // the health number's pop (PopScale bigger and yellow, over PopSeconds).
        const float PunchKick = 7, PunchSpring = 380, PunchDamp = 17, PunchTilt = 28, PopScale = .32f, PopSeconds = .28f;
        // The damage dropping off the bar's end: hits within RollSeconds of the last (up to RollMax from the first) add up into
        // one number, which falls DropFall px over DropSeconds, DropSize + DropExtra by the total's strength.
        const float RollSeconds = .45f, RollMax = 1.2f, DropSeconds = .85f, DropFall = 30, DropSize = 22, DropExtra = 10;
        // Low health: under LowShare the fill, rim, glow and number pulse red, LowHz at LowShare up to twice that near empty.
        const float LowShare = .3f, LowHz = 1.6f;
        // Its fall: 격파! stamps on, the plate holds, then folds away like a screen switched off from FoldAt to FallSeconds. A boss
        // reaching the core, or a lost battle, slides it up and out over LeaveSeconds.
        const float FallSeconds = 1.35f, FoldAt = .85f, LeaveSeconds = .4f;
        const float Step = 1 / 120f; // the springs' step
        // The looks other than Current (2026-12-04). Calm: the fill eases to the health at CalmEase a second, its pale chunk
        // held CalmHold; its damage number CalmDropSize and falling CalmDropFall; the low pulse at CalmLowPace of the pace,
        // CalmLowDepth as deep. CellBreak: ShardCount pieces at once, popped up and falling at ShardGravity px/s², an emptied
        // cell's flash over CellFlashSeconds. LongTrail: the chunk held TrailHold after the last hit (at most TrailMaxHold
        // from the first), then drained at TrailDrain + TrailSpeedUp x seconds draining, a second. NumberFlight: a number pops
        // out under the bar (FlyPop), hangs (FlyHang), flies into the health count (FlyTime); hits within FlyMerge of the
        // last add into its number; FlyerCount at once.
        const float CalmEase = 7, CalmHold = .2f, CalmDropSize = 18, CalmDropFall = 8, CalmLowPace = .6f, CalmLowDepth = .5f;
        const int ShardCount = 24, FlyerCount = 8;
        const float ShardGravity = 760, CellFlashSeconds = .3f;
        const float TrailHold = .8f, TrailMaxHold = 2, TrailDrain = .08f, TrailSpeedUp = 1.6f;
        const float FlyPop = .1f, FlyHang = .22f, FlyTime = .42f, FlyMerge = .12f, FlySize = 24;
        static readonly Color CalmChipColor = new Color(1, .78f, .78f, .55f), CalmDropColor = new Color(1, .86f, .86f);
        // The bar in the plate's own space (the holder's, from its middle): NumberFlight's numbers start under it.
        const float BarLeft = BarX - Width / 2, BarRight = BarX + BarWidth - Width / 2, BarMiddle = Height / 2 - (BarY + BarHeight / 2);

        enum Phase { Hidden, Waiting, Up, Falling, Leaving }
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The goal bar (TargetUI) the plate keeps below")] TargetController goal;
        // The plate's parts: holder (always on, a canvas of its own: while it shakes it changes every frame, which would rebuild
        // the whole HUD's) and in it root, the plate itself, switched on and off.
        [SerializeField] RectTransform holder, root, track, shine, portrait;
        [SerializeField] CanvasGroup group;
        [SerializeField] Image glow, rim, flash, fillImage, chipImage, sliceImage, edgeImage, portraitRim;
        [SerializeField] RawImage icon;
        [SerializeField] TextMeshProUGUI hpText, dropText, stampText;
        // CellBreak's pieces and the cells' flashes, NumberFlight's numbers: hidden until a look uses them.
        [SerializeField] Image[] shardImages, cellFlashes;
        [SerializeField] TextMeshProUGUI[] flyerTexts;
        RectTransform fillBar, chipBar, sliceBar, edge, hpRect, dropRect, stampRect;
        RectTransform[] keptBelow;
        Vector2 home, rootRest;
        float lowered;

        Phase phase;
        float since, wait;
        DefenseSimulation shownSim;
        EnemyState boss;
        float maxHealth = 1, lastHealth, ratio, chip, chipFrom, chipUntil, sliceFrom, sliceLeft, edgeLeft, edgeSize, blink, pop;
        float recoil, recoilVelocity, trauma, shakeClock, punch, punchVelocity, low, lowClock;
        float dropTotal, dropBorn = -100, dropLast = -100, dropX, shownDropX;
        int shownHp = -1;
        string hpTail = "";
        // The look in use, and its own state: Calm's eased fill; LongTrail's hits on the chunk; NumberFlight's damage still in
        // the air (not yet off the count).
        BossHpLook look;
        float shown, flying;
        int trailHits;
        sealed class Shard { public RectTransform Rect; public Image Image; public float Age = -1, Life, Spin; public Vector2 From, Velocity; public Color Color; }
        sealed class Flyer { public TextMeshProUGUI Text; public RectTransform Rect; public float Age = -1, Amount; public Vector2 From, To; public bool Aimed; }
        Shard[] shards;
        float[] cellLeft;
        Flyer[] flyers;
        Flyer newest;

        void Awake()
        {
            fillBar = fillImage.rectTransform; chipBar = chipImage.rectTransform; sliceBar = sliceImage.rectTransform; edge = edgeImage.rectTransform;
            hpRect = hpText.rectTransform; dropRect = dropText.rectTransform; stampRect = stampText.rectTransform;
            home = holder.anchoredPosition; rootRest = root.anchoredPosition; keptBelow = new[] { holder };
            shards = new Shard[shardImages.Length];
            for (int i = 0; i < shards.Length; i++) shards[i] = new Shard { Rect = shardImages[i].rectTransform, Image = shardImages[i] };
            cellLeft = new float[cellFlashes.Length];
            flyers = new Flyer[flyerTexts.Length];
            for (int i = 0; i < flyers.Length; i++) flyers[i] = new Flyer { Text = flyerTexts[i], Rect = flyerTexts[i].rectTransform };
            root.gameObject.SetActive(false); // until a boss comes
            current = this;
            if (goal && goal.View) { goal.View.LayoutChanged += KeepBelowGoal; KeepBelowGoal(); }
        }
        void OnDestroy()
        {
            if (current == this) current = null;
            if (goal && goal.View) goal.View.LayoutChanged -= KeepBelowGoal;
        }

#if UNITY_EDITOR
        // The plate's parts made under this component's object (the module's root, stretched over the canvas) and wired: for
        // UIModules.BuildBossBar. shapes: EditorShapes' sprites in its order; display (Jalnan) and its Label and Banner looks,
        // bold (Pretendard) for the BOSS chip.
        public void EditorBuild(Sprite[] shapes, TMP_FontAsset display, TMP_FontAsset bold, Material label, Material banner)
        {
            (shadeSprite, glossSprite, softSprite, rimSprite, bodySprite, trackSprite, chipSprite, glowSprite, discSprite) =
                (shapes[0], shapes[1], shapes[2], shapes[3], shapes[4], shapes[5], shapes[6], shapes[7], shapes[8]);
            bakeFont = display; bakeBold = bold; bakeLabel = label; bakeBanner = banner;
            holder = Node("Boss bar", transform);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(.5f, 1); holder.anchoredPosition = new Vector2(0, -Top); holder.sizeDelta = new Vector2(Width, Height);
            holder.gameObject.AddComponent<Canvas>();
            Build();
        }
        static TMP_FontAsset bakeFont, bakeBold;
        static Material bakeLabel, bakeBanner;
        void Build()
        {
            root = Node("Bar", holder); Stretch(root, 0);
            group = root.gameObject.AddComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;

            // The plate: a red glow round it only when low, the pale-blue rim, the navy body.
            var plate = Box("Plate", root, 0, 0, Width, Height);
            glow = Picture("Glow", plate, GlowSprite, GlowColor, -GlowSpread);
            rim = Picture("Rim", plate, RimSprite, RimColor, 0);
            Picture("Body", plate, BodySprite, BodyColor, 2);

            // BOSS in a small coral chip, the name after it (as the entrance's warning calls it, DefenseBossWarning), the count
            // on the right.
            var chip = Piece("BOSS", root, ChipSprite, UITheme.Coral, 82, 11, 50, 20);
            // BOSS by its drawn letters' middle (Midline; 2026-12-04, 'UI 에서 글자나 여백이 안 맞는 경우가 종종 있어 중앙 정렬시켜';
            // was Center, the font's line box).
            var chipText = Words("Text", chip.transform, bakeBold, null, 13, Color.white, TextAlignmentOptions.Midline);
            Stretch(chipText.rectTransform, 0); chipText.characterSpacing = 3; chipText.text = "BOSS";
            Line("Name", root, bakeFont, null, 22, Color.white, TextAlignmentOptions.MidlineLeft, "거대한 오류 코드", 140, 7, 320, 28, 0);
            hpText = Line("Health", root, bakeFont, null, 22, Color.white, TextAlignmentOptions.MidlineRight, "", Width - 14 - 200, 7, 200, 28, 1);

            // The bar: the rounded track (its mask keeps in what is in it); in it the yellow chunk under the shaded fill and
            // its shine, the white of the chunk just taken, the entrance's sweep and a shadow along its top.
            track = Piece("Track", root, TrackSprite, TrackColor, BarX, BarY, BarWidth, BarHeight).rectTransform;
            track.gameObject.AddComponent<Mask>();
            chipImage = Picture("Chip", track, null, UITheme.Sunny, 0);
            fillImage = Picture("Fill", track, ShadeSprite, FillColor, 0);
            var gloss = Picture("Shine", fillImage.rectTransform, GlossSprite, new Color(1, 1, 1, .4f), 0).rectTransform;
            gloss.anchorMin = new Vector2(0, .5f); gloss.offsetMax = new Vector2(0, -2);
            sliceImage = Picture("Hit", track, null, Color.white, 0);
            shine = Picture("Sweep", track, SoftSprite, new Color(1, 1, 1, .6f), 0).rectTransform;
            shine.anchorMin = shine.anchorMax = new Vector2(0, .5f); shine.sizeDelta = new Vector2(36, BarHeight * 3);
            shine.localRotation = Quaternion.Euler(0, 0, -20);
            var shadow = Picture("Inner shadow", track, null, new Color(0, 0, 0, .35f), 0).rectTransform;
            shadow.anchorMin = new Vector2(0, 1); shadow.offsetMin = new Vector2(0, -3);

            // Over the bar, unmasked: the quarter marks, the flash on the fill's end, the damage.
            var over = Box("Over", root, BarX, BarY, BarWidth, BarHeight);
            for (int i = 1; i < 4; i++)
            {
                var tick = Picture("Mark", over, null, TickColor, 0).rectTransform;
                tick.anchorMin = new Vector2(i / 4f, 0); tick.anchorMax = new Vector2(i / 4f, 1); tick.offsetMin = new Vector2(-1, 0); tick.offsetMax = new Vector2(1, 0);
            }
            edgeImage = Picture("Edge", over, SoftSprite, Color.white, 0);
            var edgeRect = edgeImage.rectTransform;
            edgeRect.anchorMax = new Vector2(0, 1); edgeRect.sizeDelta = new Vector2(0, 14); edgeRect.gameObject.SetActive(false); // its x and width follow the fill
            dropText = Words("Damage", over, bakeFont, bakeLabel, DropSize, UITheme.Sunny, TextAlignmentOptions.Top);
            dropText.rectTransform.pivot = new Vector2(.5f, 1); dropText.rectTransform.sizeDelta = new Vector2(160, 44);

            // The white the whole plate flashes, and its fall's 격파!.
            flash = Piece("Flash", root, RimSprite, Color.clear, 0, 0, Width, Height);
            stampText = Words("Defeated", root, bakeFont, bakeBanner, 40, UITheme.Sunny, TextAlignmentOptions.Center);
            At(stampText.rectTransform, Width / 2 - 160, Height / 2 - 32, 320, 64).localRotation = Quaternion.Euler(0, 0, -6);
            stampText.text = "격파!";

            // The portrait: a coral ring, the boss in a navy disc (its mask keeps the icon round), a red light behind it.
            portrait = Box("Portrait", root, 10, 8, 60, 60);
            portraitRim = Picture("Ring", portrait, DiscSprite, UITheme.Coral, 0);
            var back = Picture("Back", portrait, DiscSprite, PortraitColor, 3);
            back.gameObject.AddComponent<Mask>();
            Picture("Light", back.transform, SoftSprite, BackdropColor, 0);
            icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            icon.rectTransform.SetParent(back.transform, false); icon.raycastTarget = false;
            stampText.gameObject.SetActive(false); dropText.gameObject.SetActive(false);

            // CellBreak's pieces in the bar's unmasked layer (they fall out of it) and, over each tenth of the track (its mask
            // keeps them in), its flash, white while a cell just emptied; NumberFlight's numbers over the plate.
            shardImages = new Image[ShardCount];
            for (int i = 0; i < shardImages.Length; i++)
            {
                var image = shardImages[i] = Picture("Piece", over, ShadeSprite, FillColor, 0);
                var r = image.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, .5f); r.sizeDelta = new Vector2(0, BarHeight);
                r.gameObject.SetActive(false);
            }
            cellFlashes = new Image[10];
            for (int i = 0; i < cellFlashes.Length; i++)
            {
                cellFlashes[i] = Picture("Cell flash", track, null, Color.clear, 0);
                var r = cellFlashes[i].rectTransform; r.anchorMin = new Vector2(i / 10f, 0); r.anchorMax = new Vector2((i + 1) / 10f, 1);
            }
            flyerTexts = new TextMeshProUGUI[FlyerCount];
            for (int i = 0; i < flyerTexts.Length; i++)
            {
                var text = flyerTexts[i] = Words("Flying damage", root, bakeFont, bakeLabel, FlySize, UITheme.Sunny, TextAlignmentOptions.Center);
                text.rectTransform.sizeDelta = new Vector2(160, 44);
                text.gameObject.SetActive(false);
            }
        }
        // Placed from its parent's top left (x right, y down), its pivot's x where asked (the middle by default).
        static RectTransform At(RectTransform r, float x, float y, float w, float h, float pivotX = .5f)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(pivotX, .5f);
            r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x + w * pivotX, -(y + h / 2));
            return r;
        }
        static RectTransform Box(string name, Transform parent, float x, float y, float w, float h) => At(Node(name, parent), x, y, w, h);
        static Image Piece(string name, Transform parent, Sprite sprite, Color color, float x, float y, float w, float h)
        {
            var image = Picture(name, parent, sprite, color, 0);
            At(image.rectTransform, x, y, w, h);
            return image;
        }
        static TextMeshProUGUI Line(string name, Transform parent, TMP_FontAsset font, Material look, float size, Color color, TextAlignmentOptions alignment,
            string words, float x, float y, float w, float h, float pivotX = .5f)
        {
            var text = Words(name, parent, font, look, size, color, alignment);
            At(text.rectTransform, x, y, w, h, pivotX);
            text.text = words;
            return text;
        }
#endif

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim != shownSim) { shownSim = sim; Hide(); } // a wave started over, another stage: that boss did not leave, it is gone
            if (look != Look) { look = Look; ResetLookParts(); }
            var onRoad = BossOnRoad(sim);
            bool lost = sim != null && sim.Phase == BattlePhase.Defeat;
            float dt = Mathf.Min(GameClock.Delta, .1f);
            since += dt;
            if (phase == Phase.Hidden) { if (onRoad != null && !lost) Begin(onRoad); }
            else if (phase == Phase.Waiting)
            {
                if (onRoad != boss || lost) Hide();
                else
                {
                    // It drops in once the fight moves on (the camera back on the map), not under the entrance's warning.
                    if (sim.Time - boss.SpawnedAt >= FightMoving || sim.Phase == BattlePhase.Paused) wait -= dt;
                    if (wait <= 0) Enter();
                }
            }
            else if (phase == Phase.Up)
            {
                if (onRoad != boss) { if (boss.Health <= 0) Fall(); else Leave(); } // fallen, or it reached the core
                else if (lost) Leave();
                else Follow();
            }
            if (phase != Phase.Hidden && phase != Phase.Waiting) Animate(dt);
        }
        bool Covers() => phase == Phase.Falling || phase == Phase.Leaving || BossOnRoad(battle ? battle.Simulation : null) != null;
        static EnemyState BossOnRoad(DefenseSimulation sim)
        {
            if (sim != null) foreach (var e in sim.Enemies) if (e.Active && e.Boss) return e;
            return null;
        }

        void Begin(EnemyState e)
        {
            boss = e; phase = Phase.Waiting; since = 0; wait = EnterDelay;
            maxHealth = Mathf.Max(.001f, e.Spec.health);
            lastHealth = Mathf.Clamp(e.Health, 0, maxHealth); ratio = chip = sliceFrom = lastHealth / maxHealth;
            sliceLeft = edgeLeft = blink = pop = low = trauma = recoil = recoilVelocity = punch = punchVelocity = 0;
            dropBorn = dropLast = -100; shownHp = -1;
            hpTail = "<size=70%><color=#9FB3C8> / " + Mathf.CeilToInt(maxHealth - .001f) + "</color></size>";
            var definition = battle.EnemyAt(e.DefinitionIndex);
            ShowIcon(definition ? definition.IconFor(true) : null);
            stampText.gameObject.SetActive(false); dropText.gameObject.SetActive(false);
            look = Look; ResetLookParts();
        }
        // The icons are whole bodies in a square (Defense/UI/EnemyIcons): a little closer in for a portrait; the old
        // camera-padded pictures cropped as WaveView crops them; fitted to the frame at their own aspect.
        void ShowIcon(Texture picture)
        {
            icon.texture = picture; icon.enabled = picture;
            if (!picture) return;
            icon.uvRect = picture.name == "EnemyTemp" ? new Rect(.32f, .25f, .36f, .52f) : picture.name == "EnemyPortrait" ? new Rect(.18f, .12f, .64f, .76f) : new Rect(.08f, .16f, .84f, .84f);
            float aspect = picture.width * icon.uvRect.width / (picture.height * icon.uvRect.height), box = IconBox;
            icon.rectTransform.sizeDelta = aspect >= 1 ? new Vector2(box, box / aspect) : new Vector2(box * aspect, box);
        }
        void Enter()
        {
            phase = Phase.Up; since = 0; shakeClock = Random.Range(0f, 100f);
            root.gameObject.SetActive(true);
            if (goal && goal.View) goal.View.KeepRightOf(holder);
        }
        // The killing blow as a hit (it took the rest), then the fall's own: the plate white, a full shake, 격파!, a grey portrait.
        void Fall()
        {
            float before = ratio, rest = lastHealth;
            ratio = 0; lastHealth = 0;
            if (rest > 1e-4f) Hit(rest, before);
            phase = Phase.Falling; since = 0;
            trauma = blink = 1; recoilVelocity = -RecoilKick * 1.5f; punchVelocity = PunchKick * 1.5f;
            if (look == BossHpLook.Calm) { trauma = recoilVelocity = 0; blink = .5f; punchVelocity = PunchKick * .5f; } // Calm: the plate stays still as it goes
            stampText.gameObject.SetActive(true); stampText.alpha = 0;
        }
        void Leave() { phase = Phase.Leaving; since = 0; }
        void Hide()
        {
            phase = Phase.Hidden; since = 0; boss = null;
            if (root) root.gameObject.SetActive(false);
            if (goal && goal.View) goal.View.KeepRightOf(null);
            ResetLookParts();
        }
        // The looks' pieces and numbers gone, their state from the health as it stands (a new boss, or another look).
        void ResetLookParts()
        {
            shown = ratio; flying = 0; trailHits = 0; newest = null;
            if (shards != null)
            {
                foreach (var shard in shards) { shard.Age = -1; shard.Rect.gameObject.SetActive(false); }
                for (int i = 0; i < cellLeft.Length; i++) { cellLeft[i] = 0; cellFlashes[i].color = Color.clear; }
            }
            if (flyers != null) foreach (var flyer in flyers) { flyer.Age = -1; flyer.Text.gameObject.SetActive(false); }
            if (chipImage) chipImage.color = UITheme.Sunny;
            if (dropText) dropText.color = UITheme.Sunny;
        }

        // The boss's health this frame; a drop since the last is a hit (several in one frame read as one).
        void Follow()
        {
            float health = Mathf.Clamp(boss.Health, 0, maxHealth), before = ratio;
            ratio = health / maxHealth;
            if (lastHealth - health > 1e-4f) Hit(lastHealth - health, before);
            chip = Mathf.Max(chip, ratio); // healed: the chunk never sits under the fill
            lastHealth = health;
        }
        void Hit(float amount, float before)
        {
            if (look != BossHpLook.Current) { LookHit(amount, before); return; }
            float now = GameClock.Now, strength = Mathf.Clamp01(Mathf.Sqrt(amount / maxHealth / BigHit));
            // The springs' kicks add up to at most one and a half full ones, so a long stream holds them, never winds them up.
            recoilVelocity = Mathf.Max(recoilVelocity - RecoilKick * strength, -RecoilKick * 1.5f);
            trauma = Mathf.Min(1, Mathf.Max(trauma, strength) + strength * TraumaStack);
            blink = Mathf.Max(blink, Blink * strength * strength);
            if (sliceLeft <= 0) sliceFrom = before; // a hit while the last one's white still shows widens it
            sliceLeft = 1;
            float size = EdgeWidth + EdgeExtra * strength;
            edgeSize = edgeLeft > .3f ? Mathf.Max(edgeSize, size) : size; edgeLeft = 1;
            if (chip <= before + 1e-4f) chipFrom = now; // the chunk had drained: a new one, its longest hold counted from here
            chip = Mathf.Max(chip, before);
            chipUntil = Mathf.Min(now + ChipHold, chipFrom + ChipMaxHold);
            punchVelocity = Mathf.Min(punchVelocity + PunchKick * (.35f + .65f * strength), PunchKick * 1.5f);
            pop = Mathf.Max(pop, .45f + .55f * strength);
            // A stream of small hits reads as one growing number, not a flicker of new ones.
            if (now - dropLast < RollSeconds && now - dropBorn < RollMax) dropTotal += amount;
            else { dropTotal = amount; dropBorn = now; shownDropX = ratio; }
            dropLast = now; dropX = ratio;
            dropText.text = "-" + dropTotal.ToString("0.#");
            dropText.fontSize = DropSize + DropExtra * Mathf.Clamp01(Mathf.Sqrt(dropTotal / maxHealth / BigHit));
        }

        // A hit in the other looks (2026-12-04), by its size as Current's.
        void LookHit(float amount, float before)
        {
            float now = GameClock.Now, strength = Mathf.Clamp01(Mathf.Sqrt(amount / maxHealth / BigHit));
            bool fresh = chip <= before + 1e-4f; // the chunk had drained: a new one
            switch (look)
            {
                case BossHpLook.Calm:
                    // A soft edge; the pale chunk from where the eased fill stands; a small nod of the portrait and number.
                    edgeSize = EdgeWidth; edgeLeft = 1;
                    chip = Mathf.Max(chip, Mathf.Max(before, shown)); chipUntil = now + CalmHold;
                    punchVelocity = Mathf.Min(punchVelocity + PunchKick * .2f * strength, PunchKick * .5f);
                    pop = Mathf.Max(pop, .3f + .3f * strength);
                    Roll(amount, now, CalmDropSize, 0);
                    dropText.color = CalmDropColor;
                    break;
                case BossHpLook.CellBreak:
                {
                    // Current's kick, recoil, shake and white, each emptied cell kicking the plate a little more; no chunk.
                    int broken = BreakCells(before);
                    recoilVelocity = Mathf.Max(recoilVelocity - RecoilKick * Mathf.Min(1, strength + .3f * broken), -RecoilKick * 1.5f);
                    trauma = Mathf.Min(1, Mathf.Max(trauma, strength) + strength * TraumaStack);
                    blink = Mathf.Max(blink, Blink * strength * strength);
                    float size = EdgeWidth + EdgeExtra * strength;
                    edgeSize = edgeLeft > .3f ? Mathf.Max(edgeSize, size) : size; edgeLeft = 1;
                    chip = ratio;
                    punchVelocity = Mathf.Min(punchVelocity + PunchKick * (.35f + .65f * strength), PunchKick * 1.5f);
                    pop = Mathf.Max(pop, .45f + .55f * strength);
                    Roll(amount, now, DropSize, DropExtra);
                    break;
                }
                case BossHpLook.LongTrail:
                    // No shake; the white over the chunk and a wider edge; the chunk held longer; its hits added up under it.
                    recoilVelocity = Mathf.Max(recoilVelocity - RecoilKick * strength, -RecoilKick * 1.5f);
                    if (sliceLeft <= 0) sliceFrom = before;
                    sliceLeft = 1;
                    edgeSize = Mathf.Max(edgeLeft > .3f ? edgeSize : 0, EdgeWidth + 10 + EdgeExtra * strength); edgeLeft = 1;
                    if (fresh) { chipFrom = now; dropBorn = now; dropTotal = 0; trailHits = 0; shownDropX = (ratio + before) / 2; }
                    chip = Mathf.Max(chip, before);
                    chipUntil = Mathf.Min(now + TrailHold, chipFrom + TrailMaxHold);
                    punchVelocity = Mathf.Min(punchVelocity + PunchKick * (.35f + .65f * strength), PunchKick * 1.5f);
                    pop = Mathf.Max(pop, .45f + .55f * strength);
                    dropTotal += amount; trailHits++; dropLast = now;
                    dropText.text = "-" + dropTotal.ToString("0.#") + (trailHits > 1 ? "<size=60%> " + trailHits + "연타</size>" : "");
                    dropText.fontSize = DropSize + DropExtra * Mathf.Clamp01(Mathf.Sqrt(dropTotal / maxHealth / BigHit));
                    break;
                case BossHpLook.NumberFlight:
                {
                    // No shake; half the recoil; the chunk held until its number lands on the count (Land pops that).
                    recoilVelocity = Mathf.Max(recoilVelocity - RecoilKick * .5f * strength, -RecoilKick * 1.5f);
                    if (sliceLeft <= 0) sliceFrom = before;
                    sliceLeft = 1;
                    float size = EdgeWidth + EdgeExtra * strength;
                    edgeSize = edgeLeft > .3f ? Mathf.Max(edgeSize, size) : size; edgeLeft = 1;
                    if (fresh) chipFrom = now;
                    chip = Mathf.Max(chip, before);
                    chipUntil = now + FlyPop + FlyHang + FlyTime;
                    punchVelocity = Mathf.Min(punchVelocity + PunchKick * .3f * strength, PunchKick * 1.5f);
                    Launch(amount, (ratio + before) / 2);
                    break;
                }
            }
        }
        // The damage dropping off the bar's end as Current's (hits close together added up), size + extra by the total's strength.
        void Roll(float amount, float now, float size, float extra)
        {
            if (now - dropLast < RollSeconds && now - dropBorn < RollMax) dropTotal += amount;
            else { dropTotal = amount; dropBorn = now; shownDropX = ratio; }
            dropLast = now; dropX = ratio;
            dropText.text = "-" + dropTotal.ToString("0.#");
            dropText.fontSize = size + extra * Mathf.Clamp01(Mathf.Sqrt(dropTotal / maxHealth / BigHit));
        }

        // CellBreak: the health from the fill's end to `before` as pieces, split at the cells' edges; a cell left empty flashes.
        int BreakCells(float before)
        {
            float width = track.rect.width;
            int broken = 0;
            for (int i = 0; i < cellLeft.Length; i++)
                if (ratio <= i / 10f + 1e-4f && before > i / 10f + 1e-4f) { cellLeft[i] = 1; broken++; }
            for (float a = ratio; a < before - 1e-4f;)
            {
                float b = Mathf.Min(before, (Mathf.Floor(a * 10 + 1e-3f) + 1) / 10f);
                if (b <= a + 1e-5f) break;
                Shatter(a, b, width);
                a = b;
            }
            return broken;
        }
        // One piece (a to b of the bar) popped up and off to a side, spinning, by numbers from where it was (so a hit on the
        // same health breaks the same way every time); a wide piece spins slower. The oldest piece goes if all are in the air.
        void Shatter(float a, float b, float width)
        {
            Shard piece = null;
            foreach (var s in shards) if (s.Age < 0) { piece = s; break; }
            if (piece == null) { piece = shards[0]; foreach (var s in shards) if (s.Age > piece.Age) piece = s; }
            float middle = (a + b) / 2, size = Mathf.Max(3, (b - a) * width);
            float r1 = Mathf.Repeat(Mathf.Sin(middle * 91.7f) * 43758.55f, 1), r2 = Mathf.Repeat(Mathf.Sin(middle * 37.3f + 1) * 43758.55f, 1),
                r3 = Mathf.Repeat(Mathf.Sin(middle * 53.1f + 2) * 43758.55f, 1);
            piece.From = new Vector2(middle * width, 0);
            piece.Velocity = new Vector2(Mathf.Lerp(-40, 120, r1), Mathf.Lerp(90, 210, r2));
            piece.Spin = Mathf.Lerp(160, 480, r3) * (r1 > .5f ? -1 : 1) * Mathf.Lerp(1, .4f, Mathf.Clamp01(size / (width / 10)));
            piece.Life = Mathf.Lerp(.5f, .7f, r2); piece.Age = 0;
            piece.Color = ratio < LowShare ? LowFillColor : FillColor;
            piece.Rect.sizeDelta = new Vector2(size, piece.Rect.sizeDelta.y);
            piece.Rect.gameObject.SetActive(true);
        }
        void AnimateShards(float dt)
        {
            if (shards == null) return;
            foreach (var s in shards)
            {
                if (s.Age < 0) continue;
                s.Age += dt;
                if (s.Age >= s.Life) { s.Age = -1; s.Rect.gameObject.SetActive(false); continue; }
                float t = s.Age, k = t / s.Life;
                s.Rect.anchoredPosition = s.From + s.Velocity * t + Vector2.down * (.5f * ShardGravity * t * t);
                s.Rect.localRotation = Quaternion.Euler(0, 0, s.Spin * t);
                s.Rect.localScale = Vector3.one * Mathf.Lerp(1, .6f, k);
                var color = Color.Lerp(Color.white, s.Color, Mathf.Clamp01((t - .05f) / .1f));
                color.a = 1 - Mathf.Clamp01((k - .55f) / .45f);
                s.Image.color = color;
            }
            for (int i = 0; i < cellLeft.Length; i++)
            {
                cellLeft[i] = Mathf.Max(0, cellLeft[i] - dt / CellFlashSeconds);
                cellFlashes[i].color = new Color(1, 1, 1, cellLeft[i] * cellLeft[i] * .9f);
            }
        }

        // NumberFlight: a hit's number out of the chunk it took (into the last one if that is still popping out).
        void Launch(float amount, float at)
        {
            flying += amount;
            if (newest != null && newest.Age >= 0 && newest.Age < FlyMerge) { newest.Amount += amount; Label(newest); return; }
            Flyer flyer = null;
            foreach (var f in flyers) if (f.Age < 0) { flyer = f; break; }
            if (flyer == null) { flyer = flyers[0]; foreach (var f in flyers) if (f.Age > flyer.Age) flyer = f; Land(flyer); }
            flyer.Amount = amount; flyer.Age = 0; flyer.Aimed = false;
            flyer.From = new Vector2(Mathf.Clamp(BarLeft + at * (BarRight - BarLeft), BarLeft + 20, BarRight - 20), BarMiddle - 26);
            Label(flyer);
            flyer.Rect.anchoredPosition = flyer.From; flyer.Rect.localScale = Vector3.one * .4f;
            flyer.Text.gameObject.SetActive(true);
            newest = flyer;
        }
        void Label(Flyer flyer)
        {
            flyer.Text.text = "-" + flyer.Amount.ToString("0.#");
            flyer.Text.fontSize = FlySize + DropExtra * Mathf.Clamp01(Mathf.Sqrt(flyer.Amount / maxHealth / BigHit));
        }
        // On the count: the damage comes off the number shown, which pops; the portrait and the plate take it.
        void Land(Flyer flyer)
        {
            flying = Mathf.Max(0, flying - flyer.Amount);
            flyer.Age = -1; flyer.Text.gameObject.SetActive(false);
            if (newest == flyer) newest = null;
            pop = 1;
            punchVelocity = Mathf.Min(punchVelocity + PunchKick * .45f, PunchKick * 1.5f);
            recoilVelocity = Mathf.Max(recoilVelocity - RecoilKick * .2f, -RecoilKick * 1.5f);
        }
        // Out (a pop with a little overshoot), a moment's hang, then a curve right and up into the count, quicker as it goes.
        void AnimateFlyers(float dt)
        {
            if (flyers == null) return;
            bool any = false;
            foreach (var f in flyers)
            {
                if (f.Age < 0) continue;
                f.Age += dt;
                float t = f.Age, scale;
                var held = f.From + Vector2.down * 6;
                var color = UITheme.Sunny;
                Vector2 at;
                if (t < FlyPop) { float k = t / FlyPop; at = Vector2.Lerp(f.From + Vector2.up * 8, held, k); scale = Mathf.LerpUnclamped(.4f, 1.3f, BackOut(k)); }
                else if (t < FlyPop + FlyHang) { at = held; scale = Mathf.Lerp(1.3f, 1.1f, (t - FlyPop) / FlyHang); }
                else
                {
                    if (!f.Aimed) { f.To = HealthPoint(); f.Aimed = true; }
                    float k = Mathf.Clamp01((t - FlyPop - FlyHang) / FlyTime), e = k * k;
                    if (k >= 1) { Land(f); continue; }
                    var bend = new Vector2(Mathf.Lerp(held.x, f.To.x, .85f), held.y - 6);
                    at = (1 - e) * (1 - e) * held + 2 * (1 - e) * e * bend + e * e * f.To;
                    scale = Mathf.Lerp(1.1f, .65f, e); color = Color.Lerp(UITheme.Sunny, Color.white, e);
                }
                any = true;
                f.Rect.anchoredPosition = at; f.Rect.localScale = Vector3.one * scale; f.Text.color = color;
            }
            if (!any) flying = 0;
        }
        // The middle of the health number (the count, not its " / max"), from its laid-out characters, through its own
        // transform into the plate's space. Not GetPreferredValues(string), which leaves that string in the text it measures with.
        Vector2 HealthPoint()
        {
            hpText.ForceMeshUpdate();
            var info = hpText.textInfo;
            int digits = Mathf.Max(0, shownHp).ToString().Length;
            Vector3 middle = info != null && info.characterCount >= digits
                ? (info.characterInfo[0].bottomLeft + info.characterInfo[digits - 1].topRight) / 2 : (Vector3)hpRect.rect.center;
            return root.InverseTransformPoint(hpRect.TransformPoint(middle));
        }

        void Animate(float dt)
        {
            float now = GameClock.Now, t = since;
            sliceLeft = Mathf.Max(0, sliceLeft - dt / SliceSeconds);
            edgeLeft = Mathf.Max(0, edgeLeft - dt / EdgeSeconds);
            blink = Mathf.Max(0, blink - dt / BlinkSeconds);
            pop = Mathf.Max(0, pop - dt / PopSeconds);
            trauma = Mathf.Max(0, trauma - dt * TraumaDecay);
            for (float left = dt; left > 1e-5f; left -= Step)
            {
                float h = Mathf.Min(Step, left);
                recoilVelocity += (-RecoilSpring * recoil - RecoilDamp * recoilVelocity) * h; recoil += recoilVelocity * h;
                punchVelocity += (-PunchSpring * punch - PunchDamp * punchVelocity) * h; punch += punchVelocity * h;
            }
            recoil = Mathf.Clamp(recoil, -10, 6); punch = Mathf.Clamp(punch, -.3f, .3f);
            // Calm's fill eases to the health. The chunk drains to the fill as it stands; LongTrail's, ever faster.
            bool calm = look == BossHpLook.Calm;
            if (calm) { shown = Mathf.Lerp(shown, ratio, 1 - Mathf.Exp(-CalmEase * dt)); if (Mathf.Abs(shown - ratio) < .0005f) shown = ratio; }
            float level = calm ? shown : ratio;
            if (look == BossHpLook.LongTrail) { if (now >= chipUntil) chip = Mathf.MoveTowards(chip, ratio, dt * (TrailDrain + TrailSpeedUp * (now - chipUntil))); }
            else if (now >= chipUntil) chip = Mathf.MoveTowards(chip, level, dt * (ChipDrainMin + (chip - level) * ChipDrainRate));
            low = Mathf.MoveTowards(low, phase == Phase.Up && ratio < LowShare ? 1 : 0, dt / .4f);
            lowClock += dt * LowHz * (1 + Mathf.Clamp01(1 - ratio / LowShare)) * (calm ? CalmLowPace : 1);
            float beat = low * (.5f + .5f * Mathf.Sin(lowClock * 2 * Mathf.PI)) * (calm ? CalmLowDepth : 1);

            // Where the plate is: dropping in, its recoil and shake, going away.
            float lift = 0, alpha = 1, wide = 1, tall = 1;
            if (phase == Phase.Up && t < EnterSeconds) { float k = t / EnterSeconds; lift = EnterLift * (1 - BackOut(k)); alpha = Mathf.Clamp01(k * 2.5f); }
            else if (phase == Phase.Leaving) { float k = Mathf.Clamp01(t / LeaveSeconds); lift = 34 * k * k; alpha = 1 - k; }
            else if (phase == Phase.Falling && t > FoldAt)
            {
                // Flat to a line, then the line shrinks away.
                float k = Mathf.Clamp01((t - FoldAt) / (FallSeconds - FoldAt));
                tall = Mathf.Lerp(1, .04f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(k / .55f)));
                wide = Mathf.Lerp(1, 0, Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - .45f) / .55f)));
                alpha = 1 - Mathf.Clamp01((k - .6f) / .4f);
            }
            shakeClock += dt * ShakeHz;
            float shake = MaxShake * trauma * trauma * trauma;
            root.anchoredPosition = rootRest + new Vector2(Noise(.37f) * shake, lift + recoil + Noise(17.3f) * shake);
            root.localRotation = Quaternion.Euler(0, 0, Noise(41.9f) * shake * ShakeTilt);
            root.localScale = new Vector3(wide, tall, 1);
            group.alpha = alpha;

            // The bar: swept up from empty on the way in, then the fill, the yellow chunk over it, the white of the last hit.
            float sweep = phase == Phase.Up ? EaseOut(Mathf.Clamp01((t - SweepAt) / SweepSeconds)) : 1;
            float shownFill = Mathf.Min(level, sweep), shownChip = Mathf.Max(shownFill, Mathf.Min(chip, sweep));
            Span(fillBar, 0, shownFill); Span(chipBar, 0, shownChip);
            Span(sliceBar, shownFill, Mathf.Max(shownFill, Mathf.Min(sliceFrom, sweep)));
            sliceImage.color = new Color(1, 1, 1, sliceLeft * sliceLeft);
            bool edged = edgeLeft > 0 && shownFill > 0;
            if (edge.gameObject.activeSelf != edged) edge.gameObject.SetActive(edged);
            if (edged)
            {
                edge.anchorMin = new Vector2(shownFill, 0); edge.anchorMax = new Vector2(shownFill, 1);
                edge.sizeDelta = new Vector2(edgeSize * (.6f + .4f * edgeLeft), edge.sizeDelta.y); edgeImage.color = new Color(1, 1, 1, calm ? edgeLeft * .45f : edgeLeft);
            }
            float pass = phase == Phase.Up ? (t - ShineAt) / ShineSeconds : -1;
            bool shining = pass > 0 && pass < 1;
            if (shine.gameObject.activeSelf != shining) shine.gameObject.SetActive(shining);
            if (shining) shine.anchorMin = shine.anchorMax = new Vector2(Mathf.Lerp(-.08f, 1.08f, pass), .5f);

            // Colours: the low pulse (the rim and the portrait's ring to red, the red glow up), the hit's white.
            rim.color = Color.Lerp(RimColor, LowRimColor, beat);
            portraitRim.color = Color.Lerp(UITheme.Coral, LowRimColor, beat);
            glow.color = Color.Lerp(GlowColor, LowGlowColor, beat);
            fillImage.color = Color.Lerp(Color.Lerp(FillColor, LowFillColor, beat), Color.white, edgeLeft * (calm ? .1f : .3f));
            flash.color = new Color(1, 1, 1, blink);
            if (look != BossHpLook.Current) chipImage.color = ChunkColor(now);

            // The health number counts up with the sweep, pops yellow on a hit (Calm: counts down with its fill, pops half as
            // much; NumberFlight: still counts the damage in the air).
            float health = calm ? shown * maxHealth : look == BossHpLook.NumberFlight ? Mathf.Min(maxHealth, lastHealth + flying) : lastHealth;
            int hp = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(health, sweep * maxHealth) - .001f));
            if (hp != shownHp) { shownHp = hp; hpText.text = hp + hpTail; }
            float popped = calm ? pop * .5f : pop;
            hpText.color = Color.Lerp(Color.Lerp(Color.white, LowTextColor, beat), UITheme.Sunny, popped);
            hpRect.localScale = Vector3.one * (1 + PopScale * popped * popped);

            // The portrait pops in, punches on a hit (a red flash on the icon), greys on the fall.
            float appear = phase == Phase.Up ? BackOut(Mathf.Clamp01((t - PortraitAt) / PortraitSeconds)) : 1;
            portrait.localScale = Vector3.one * (appear * (1 + punch));
            portrait.localRotation = Quaternion.Euler(0, 0, -punch * PunchTilt);
            icon.color = phase == Phase.Falling ? DeadColor : Color.Lerp(Color.white, HurtColor, edgeLeft * (calm ? .3f : .85f));

            // The damage hangs under the fill's end, falls and fades; its fall's own word is 격파!. LongTrail's stays under its
            // chunk; NumberFlight's numbers fly (AnimateFlyers).
            float rest = now - dropLast;
            if (look == BossHpLook.LongTrail) TrailNumber(dt, rest);
            else
            {
                bool dropping = phase == Phase.Up && rest < DropSeconds && look != BossHpLook.NumberFlight;
                if (dropText.gameObject.activeSelf != dropping) dropText.gameObject.SetActive(dropping);
                if (dropping)
                {
                    float fall = EaseOut(Mathf.Clamp01((now - dropBorn) / DropSeconds));
                    shownDropX = Mathf.Lerp(shownDropX, dropX, 1 - Mathf.Exp(-14 * dt));
                    dropRect.anchorMin = dropRect.anchorMax = new Vector2(shownDropX, 0);
                    dropRect.anchoredPosition = new Vector2(0, -2 - (calm ? CalmDropFall : DropFall) * fall);
                    dropText.alpha = Mathf.Clamp01((DropSeconds - rest) / (DropSeconds * .45f));
                    dropRect.localScale = Vector3.one * (1 + (calm ? 0 : .45f) * (1 - Mathf.Clamp01(rest / .12f)));
                }
            }
            AnimateShards(dt);
            AnimateFlyers(dt);
            if (phase == Phase.Falling)
            {
                stampRect.localScale = Vector3.one * Mathf.LerpUnclamped(2.4f, 1, BackOut(Mathf.Clamp01(t / .25f)));
                stampText.alpha = Mathf.Clamp01(t / .08f);
            }
            if (phase == Phase.Falling && t >= FallSeconds || phase == Phase.Leaving && t >= LeaveSeconds) Hide();
        }

        // The chunk's colour in the other looks: Calm's pale; LongTrail's white on a hit, yellow while held, orange as it drains.
        Color ChunkColor(float now)
        {
            if (look == BossHpLook.Calm) return CalmChipColor;
            if (look != BossHpLook.LongTrail) return UITheme.Sunny;
            var held = Color.Lerp(Color.white, UITheme.Sunny, Mathf.Clamp01((now - dropLast - .06f) / .14f));
            return now < chipUntil ? held : Color.Lerp(held, UITheme.Orange, Mathf.Clamp01((now - chipUntil) / .25f));
        }
        // LongTrail: the hits on the chunk added up under its middle, popping on each, gone as the chunk drains away.
        void TrailNumber(float dt, float rest)
        {
            float alpha = dropLast < -50 ? 0 : Mathf.Clamp01(Mathf.Max((chip - ratio) / .008f, 1 - (rest - .35f) / .25f));
            bool showing = phase == Phase.Up && alpha > 0;
            if (dropText.gameObject.activeSelf != showing) dropText.gameObject.SetActive(showing);
            if (!showing) return;
            shownDropX = Mathf.Lerp(shownDropX, (ratio + Mathf.Max(chip, ratio)) / 2, 1 - Mathf.Exp(-14 * dt));
            dropRect.anchorMin = dropRect.anchorMax = new Vector2(shownDropX, 0);
            dropRect.anchoredPosition = new Vector2(0, -3);
            dropText.alpha = alpha;
            dropRect.localScale = Vector3.one * (1 + .5f * (1 - Mathf.Clamp01(rest / .14f)));
        }

        // Under the goal bar, which grows down when a long goal wraps (TargetController.Drop, as the next-wave panel keeps below it).
        // Folded, the plate takes the open bar's place (2026-12-05, '목표 접었을 때 체력바가 위쪽으로 이동하도록 ...
        // UI에서 event사용해서'), and back down as it opens: on the bar's LayoutChanged, not every frame. The folded tab stays in
        // that row, right of the plate while it is up (Enter, Hide: TargetView.KeepRightOf).
        // The plate's top at the open bar's, 96 down, from wherever the module rests it (PR #30 moved it from 168 to 106, and a
        // fixed lift of 72 put it up in the header's row).
        const float FoldedTop = 96;
        void KeepBelowGoal()
        {
            var view = goal.View;
            float drop = view.Shown && view.Folded ? FoldedTop + home.y : Mathf.Round(goal.Drop(keptBelow, lowered)); // whole units: the bar's breathing scale (TargetView) moves its edge a fraction
            if (drop == lowered) return;
            lowered = drop; holder.anchoredPosition = home + Vector2.down * drop;
        }

        float Noise(float seed) => Mathf.PerlinNoise(seed, shakeClock) * 2 - 1;
        static float BackOut(float k) { const float c = 1.70158f; k -= 1; return 1 + (c + 1) * k * k * k + c * k * k; }
        // A cubic ease out over 0..1, clamped (the boss warning's motion uses it too).
        internal static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1 - (1 - k) * (1 - k) * (1 - k); }
        static void Span(RectTransform part, float from, float to) { part.anchorMin = new Vector2(from, 0); part.anchorMax = new Vector2(Mathf.Max(from, to), 1); }

#if UNITY_EDITOR
        static RectTransform Node(string name, Transform parent)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            return r;
        }
        static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset);
        }
        // inset < 0: bigger than its parent (a glow round it). corners: how much smaller the sliced corners draw.
        static Image Picture(string name, Transform parent, Sprite sprite, Color color, float inset, float corners = 1)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false); Stretch(image.rectTransform, inset);
            image.sprite = sprite; image.type = sprite && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = corners; image.color = color; image.raycastTarget = false;
            return image;
        }
        static TextMeshProUGUI Words(string name, Transform parent, TMP_FontAsset font, Material look, float size, Color color, TextAlignmentOptions alignment)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            if (font) text.font = font;
            if (font && look) text.fontSharedMaterial = look; // UITheme's shared outlines (Label, Banner), no material per text
            text.fontSize = size; text.color = color; text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.raycastTarget = false;
            return text;
        }

        // The shapes, white (Image.color colours them), Texels a canvas unit so they stay sharp at 2560x1440: made once as
        // textures, saved by UIModules.BuildBossBar as sprites (pixels a unit, the sliced border in pixels, FullRect) in EditorShapes'
        // order: shade, gloss, soft, rim, body, track, chip, glow, disc.
        const int Texels = 2;
        static Sprite shadeSprite, glossSprite, softSprite, rimSprite, bodySprite, trackSprite, chipSprite, glowSprite, discSprite;
        static Sprite ShadeSprite => shadeSprite;
        static Sprite GlossSprite => glossSprite;
        static Sprite SoftSprite => softSprite;
        static Sprite RimSprite => rimSprite;
        static Sprite BodySprite => bodySprite;
        static Sprite TrackSprite => trackSprite;
        static Sprite ChipSprite => chipSprite;
        static Sprite GlowSprite => glowSprite;
        static Sprite DiscSprite => discSprite;
        public static (Texture2D texture, float pixelsPerUnit, float border)[] EditorShapes() => new[]
        {
            // The fill's shading, bottom to top: a darker under edge, then lighter toward the top.
            Strip("Boss bar shade", v =>
            {
                float b = v < .16f ? .58f : Mathf.Lerp(.78f, 1, (v - .16f) / .84f);
                return new Color(b, b, b, 1);
            }),
            // Its shine: clear below, white toward the top.
            Strip("Boss bar shine", v => new Color(1, 1, 1, Mathf.SmoothStep(0, 1, v))),
            // A soft round light: behind the portrait's icon, on the fill's end, the entrance's shine.
            Shape("Boss soft light", 32, 0, 0, (p, half) =>
            {
                float r = Mathf.Clamp01(p.magnitude / half);
                return (1 - r) * (1 - r);
            }),
            // Rounded rectangles, sliced: the plate's rim (and its flash), its body, the bar's track, the BOSS chip.
            Round("Boss plate rim", 12), Round("Boss plate body", 10), Round("Boss bar track", 7.5f), Round("Boss chip", 6),
            // The rim's glow, GlowSpread round it (drawn that much bigger than what it glows round).
            Shape("Boss plate glow", (12 + 2 + GlowSpread) * 2, GlowSpread, GlowSpread + 12 + 1.5f, (p, half) =>
            {
                float d = RoundBox(p, half, 12);
                return d <= 0 ? 1 : Mathf.Pow(Mathf.Clamp01(1 - d / GlowSpread), 2.2f);
            }),
            // A disc, not sliced: round at any size (the portrait's ring and its back).
            Shape("Boss disc", 64, 0, 0, (p, half) => .5f + (half - p.magnitude) * Texels),
        };
        // A rectangle with corners of `radius`, sliced: any size.
        static (Texture2D, float, float) Round(string name, float radius) =>
            Shape(name, radius * 2 + 4, 0, radius + 1.5f, (p, half) => .5f - RoundBox(p, half, radius) * Texels);

        // size: the square's side in canvas units; pad: room round the shape (half: the shape's half side); border: the slicing.
        static (Texture2D, float, float) Shape(string name, float size, float pad, float border, System.Func<Vector2, float, float> alpha)
        {
            int n = Mathf.RoundToInt(size * Texels);
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            float half = size * .5f - pad;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + .5f) / Texels - size * .5f, (y + .5f) / Texels - size * .5f);
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha(p, half))));
                }
            texture.SetPixels32(pixels); texture.Apply(false);
            return (texture, 100 * Texels, border * Texels);
        }
        // A vertical strip, bottom (v 0) to top (v 1), stretched across what it fills.
        static (Texture2D, float, float) Strip(string name, System.Func<float, Color> shade)
        {
            const int n = 32;
            var texture = new Texture2D(2, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[2 * n];
            for (int y = 0; y < n; y++) pixels[2 * y] = pixels[2 * y + 1] = shade((y + .5f) / n);
            texture.SetPixels(pixels); texture.Apply(false);
            return (texture, 100, 0);
        }
        // Signed distance (canvas units, negative inside) from p to a square of half side `half` with corners of `radius`.
        static float RoundBox(Vector2 p, float half, float radius)
        {
            float qx = Mathf.Abs(p.x) - half + radius, qy = Mathf.Abs(p.y) - half + radius;
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
        }
#endif
    }
}
