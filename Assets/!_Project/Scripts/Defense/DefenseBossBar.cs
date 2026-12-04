using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // How a hit reads on the boss's plate (DefenseBossBar.Look, 2026-12-04, '보스 피 깎이는 거 시안 여러 개 영상 찍어서 보여줘').
    public enum BossHpLook { Current, Calm, CellBreak, LongTrail, NumberFlight }
    // How the plate itself looks, apart from how a hit reads (DefenseBossBar.Design, 2026-12-04, '보스 피 깎이는 애니메이션은
    // 괜찮은데 UI 디자인이 별로야. 여러 디자인 시안 스샷 찍어서 뽑아줘').
    public enum BossHpDesign { Current, Navy, Paper, Editor, Blocks, Floating }

    // The boss's health at the top of the screen, under the goal bar (2026-12-02, '보스는 위쪽에 피를 넣는 게 좋을 거 같아'):
    // up while a boss is on the road, its bar over its head hidden meanwhile (DefenseActorView.ShowHealth). The BossBarUI module
    // (UI/Modules/BossBarUI.prefab, under the battle's PlayerCanvas before the start check; UIModules.BuildBossBar): this on its
    // root, its parts wired below, its shapes PNGs in UI/Modules/BossBar. EditorBuild made it once, in Current; at run time
    // only the fill, the words and the motion change. Another Design (the game's is 남색 HUD since 2026-12-04) is drawn at run
    // time into the same holder, the prefab's parts hidden meanwhile (UseDesign): once as the battle loads, again on a change.
    // A boss's plate, not a stretched pill (2026-12-03, '보스 체력 UI 인데 UI가 그냥 늘어난 느낌이 강해. 또한 체력 깎일때의 모션을
    // 더 증가 시키는 게 좋을 거 같아'): the goal bar's look (a dark navy plate, cut corners with bracket marks off them, a soft glow)
    // in coral; the boss's portrait in a frame of its own on the left; BOSS, its name, its health in numbers; a bar of
    // ten cells with depth (a shaded fill with a shine and a darker under edge, an inner shadow). It drops in once the fight is
    // moving and its fill sweeps up. A hit, by its size: the plate recoils (and shakes on a big one), the fill's end flashes
    // white, the chunk it took stays yellow a moment and drains, the portrait punches, the numbers pop and the damage drops off
    // the bar's end. Under 30% it pulses red. Its fall stamps 격파! and the plate folds away. Its shapes are white,
    // coloured by Image.color. On GameClock: still behind the Esc menu, and 2x-5x leaves its pace alone.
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
    // Designs to choose from (2026-12-04, '보스 피 깎이는 애니메이션은 괜찮은데 UI 디자인이 별로야. 여러 디자인 시안 스샷 찍어서
    // 뽑아줘'): the plate's frame, portrait, text, bar and colours; every one shows the same things (the portrait, BOSS, the
    // name, the health in numbers, the bar with the chunk and the damage) and takes every Look and the low pulse as they are.
    // ScreenTour.BossHpDesigns takes stills of each. The game uses Navy (시안1, the user's pick, 2026-12-04, '시안 1이랑 사진으로
    // 준 UI 배치 확인해서 수정해줘').
    //   Current: all of the above, as 12-03; the one BossBarUI.prefab holds.
    //   Navy (남색 HUD): the HUD's own navy panel, rounded, a thin pale-blue rim, no glow; a round portrait in a coral ring
    //     inside it; a small coral BOSS chip; a rounded bar with three quarter marks. 640x76, its top where Current's is.
    //   Paper (종이 카드): the cream sticker card of the game's windows; the portrait a tilted sticker hanging off its left;
    //     BOSS a coral tape on its top edge; the name and the count in ink; an ink bar split in ten by cream lines.
    //   Editor (코드 창): a dark code editor window: a title bar with three dots, boss.py and a BOSS chip; the name as a line
    //     of code (boss = "…"); line 2 the hp bar of twenty little blocks and the count in the coding font.
    //   Blocks (블록 칸): a navy panel in a thick blue rim with a tab up off its top holding BOSS and the name; the bar ten
    //     chunky rounded blocks; the count big beside it.
    //   Floating (떠 있는 바): no box: the name over a thick capsule bar on a soft shadow, the count inside the bar, stripes
    //     on its fill; a big round portrait on the bar's left end with a yellow BOSS badge.
    [DefaultExecutionOrder(1)] // after the goal bar's controller, as WaveController: kept below the bar in the same frame
    public sealed class DefenseBossBar : MonoBehaviour
    {
        public static readonly string[] LookNames = { "현재", "차분하게", "칸 깨짐", "긴 잔상", "숫자 날아가기" };
        public const BossHpLook RecommendedLook = BossHpLook.CellBreak;
        // Current until the user picks one of the filmed looks; a plate up when it changes takes it at once.
        public static BossHpLook Look = BossHpLook.Current;
        public static readonly string[] DesignNames = { "현재", "남색 HUD", "종이 카드", "코드 창", "블록 칸", "떠 있는 바" };
        // The game's design: 남색 HUD, the user's pick (2026-12-04, '시안 1이랑 사진으로 준 UI 배치 확인해서 수정해줘'; was Current).
        // The others stay selectable here (ScreenTour.BossHpDesigns films each); a plate made already is made again in a new
        // one at once (2026-12-04).
        public static BossHpDesign Design = BossHpDesign.Navy;
        // For ScreenTour.BossHpLooks: the plate's holder (what it films) and how long the plate has been up (-1 when it is not).
        public static RectTransform Holder => current ? current.holder : null;
        public static float UpFor => current && current.phase == Phase.Up ? current.since : -1;
        // For ScreenTour.BossHpDesigns: the low pulse this frame, 0 (none) to 1 (its peak), and the design the plate is made in.
        public static float Pulse => current ? current.beat : 0;
        public static BossHpDesign? ShownDesign => current ? current.design : (BossHpDesign?)null;

        // Whether the boss's own bar over its head stays hidden: while a boss is on the road (the plate waits out its entrance
        // meanwhile) and while the plate goes away, so that bar never pops on in between. Asked when the head bar is drawn, so
        // the frame a boss comes in already hides it.
        public static bool Showing => current && current.isActiveAndEnabled && current.Covers();
        static DefenseBossBar current;

        // Layout in the canvas's units (1920x1080): the portrait's frame is the full height, the plate behind it shorter.
        // Top: its home, down from the screen's top: the row of pause, speed and 웨이브 재시작's (WaveUI's CombatControls, under the
        // header; 2026-12-04, '목표 접히면 위 버튼 올라오는 거 처럼 보스 채력바로 올려줘'; was 168, 8 under the open goal bar).
        // The open goal bar pushes it down 8 under itself as it does the row (KeepBelowGoal: to 168 under a one-line goal).
        // Set on the holder in Awake: BossBarUI.prefab's holder (top-anchored, its top edge the pivot) keeps its -168, where
        // the editor shows the plate.
        const float Width = 680, Height = 80, Top = 106;
        const float PlateHeight = 60, PlateLeft = 44, Inside = 48, Right = 16, RowTop = 6, Row = 24, BarBottom = 7, BarHeight = 20;
        const float TagWidth = 58, NameMax = 300;
        const float Cut = 12, Corner = 14, GlowSpread = 16, BracketPad = 8; // Cut: off each corner, as the goal panel's
        static readonly Color BodyColor = new Color(.07f, .085f, .14f, .96f), TrackColor = new Color(.03f, .035f, .06f, 1),
            TickColor = new Color(.03f, .035f, .06f, .75f), FillColor = UITheme.Hex(0xFF4D5E), LowFillColor = UITheme.Hex(0xFF1530),
            LowRimColor = UITheme.Hex(0xFF3347), GlowColor = new Color(1, .42f, .42f, .4f), LowGlowColor = new Color(1, .1f, .18f, .95f),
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
        // The bar and the health number in the plate's own space (the holder's, from its middle).
        const float BarLeft = -Width / 2 + PlateLeft + Inside, BarRight = Width / 2 - Right, BarMiddle = -PlateHeight / 2 + BarBottom + BarHeight / 2,
            RowMiddle = PlateHeight / 2 - RowTop - Row / 2;

        enum Phase { Hidden, Waiting, Up, Falling, Leaving }
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The goal bar (TargetUI) the plate keeps below")] TargetController goal;
        // The plate's parts: holder (always on, a canvas of its own: while it shakes it changes every frame, which would rebuild
        // the whole HUD's) and in it root, the plate itself, switched on and off.
        [SerializeField] RectTransform holder, root, track, shine, portrait;
        [SerializeField] CanvasGroup group;
        [SerializeField] Image glow, brackets, rim, flash, fillImage, chipImage, sliceImage, edgeImage, portraitGlow, portraitRim;
        [SerializeField] RawImage icon;
        [SerializeField] TextMeshProUGUI hpText, dropText, stampText;
        // CellBreak's pieces and the cells' flashes, NumberFlight's numbers: hidden until a look uses them.
        [SerializeField] Image[] shardImages, cellFlashes;
        [SerializeField] TextMeshProUGUI[] flyerTexts;
        RectTransform fillBar, chipBar, sliceBar, edge, hpRect, dropRect, stampRect;
        RectTransform[] keptBelow;
        Vector2 home, rootRest;
        float lowered;
        // The design the plate is made in, and what it sets (Current: the constants above): the parts the low pulse turns from
        // their colour to their low one (Current: the rims and brackets coral to red, the glows), the fill's, the count's and
        // its pop's colours, the " / max" after the count ({0}: the max), where the bar is (the plate's own space, from its
        // middle: NumberFlight's numbers), the portrait's icon's box.
        struct Tint { public Graphic Part; public Color Normal, Low; }
        BossHpDesign design;
        readonly List<Tint> tints = new List<Tint>();
        Color fillColor = FillColor, lowFillColor = LowFillColor, textColor = Color.white, lowTextColor = LowTextColor, popColor = UITheme.Sunny;
        string tailFormat = CurrentTail;
        float barLeft = BarLeft, barRight = BarRight, barMiddle = BarMiddle, iconBox = Height - 12;
        Texture picture; // the boss's icon, for a plate made again
        float beat; // the low pulse this frame (Pulse)
        const string CurrentTail = "<size=70%><color=#AEB8CC> / {0}</color></size>";
        // The parts the animation drives, as a set: the prefab's own (Current), kept while another design shows, put back by UseDesign.
        sealed class Parts
        {
            public RectTransform Root, Track, Shine, Portrait; public CanvasGroup Group;
            public Image Flash, Fill, Chip, Slice, Edge; public RawImage Icon; public TextMeshProUGUI Health, Damage, Stamp;
            public Image[] Shards, CellFlashes; public TextMeshProUGUI[] Flyers; public Vector2 Size, Rest;
        }
        Parts baked;
        RectTransform drawnRoot; // the design drawn at run time, if any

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
            home = new Vector2(holder.anchoredPosition.x, -Top); holder.anchoredPosition = home; keptBelow = new[] { holder }; // Top over the prefab's 168
            baked = new Parts
            {
                Root = root, Track = track, Shine = shine, Portrait = portrait, Group = group, Flash = flash, Fill = fillImage, Chip = chipImage,
                Slice = sliceImage, Edge = edgeImage, Icon = icon, Health = hpText, Damage = dropText, Stamp = stampText,
                Shards = shardImages, CellFlashes = cellFlashes, Flyers = flyerTexts, Size = holder.sizeDelta, Rest = root.anchoredPosition,
            };
            rootRest = baked.Rest;
            // The prefab's shade, shine and soft light (UI/Modules/BossBar), which the designs drawn at run time use too.
            shadeSprite = fillImage.sprite; softSprite = edgeImage.sprite;
            for (int i = 0; i < fillImage.transform.childCount; i++)
                if (fillImage.transform.GetChild(i).TryGetComponent<Image>(out var gloss)) { glossSprite = gloss.sprite; break; }
            root.gameObject.SetActive(false); // until a boss comes
            current = this;
            design = Design;
            if (design == BossHpDesign.Current) CurrentLook(); else Draw();
            Wire();
        }
        void OnDestroy() { if (current == this) current = null; }

        // The working parts' own pieces: what the animation moves, CellBreak's pieces and the cells' flashes, NumberFlight's numbers.
        void Wire()
        {
            fillBar = fillImage.rectTransform; chipBar = chipImage.rectTransform; sliceBar = sliceImage.rectTransform; edge = edgeImage.rectTransform;
            hpRect = hpText.rectTransform; dropRect = dropText.rectTransform; stampRect = stampText.rectTransform;
            shards = new Shard[shardImages.Length];
            for (int i = 0; i < shards.Length; i++) shards[i] = new Shard { Rect = shardImages[i].rectTransform, Image = shardImages[i] };
            cellLeft = new float[cellFlashes.Length];
            flyers = new Flyer[flyerTexts.Length];
            for (int i = 0; i < flyers.Length; i++) flyers[i] = new Flyer { Text = flyerTexts[i], Rect = flyerTexts[i].rectTransform };
            newest = null;
        }
        // Current: the prefab's size and parts, the constants' colours and places; its rims and brackets, and its glows, pulse.
        void CurrentLook()
        {
            holder.sizeDelta = baked.Size;
            Colours(FillColor, LowFillColor, Color.white, LowTextColor, UITheme.Sunny, CurrentTail);
            barLeft = BarLeft; barRight = BarRight; barMiddle = BarMiddle; iconBox = Height - 12;
            tints.Clear();
            Pulses(rim, UITheme.Coral, LowRimColor); Pulses(brackets, UITheme.Coral, LowRimColor); Pulses(portraitRim, UITheme.Coral, LowRimColor);
            Pulses(glow, GlowColor, LowGlowColor); Pulses(portraitGlow, GlowColor, LowGlowColor);
        }
        // Made again in another design while it is up (2026-12-04): the new parts take the boss, the phase and the hits as they
        // stand. Current puts the prefab's parts back; another is drawn (the last one drawn gone).
        void UseDesign()
        {
            bool up = root.gameObject.activeSelf;
            root.gameObject.SetActive(false);
            if (drawnRoot) { Destroy(drawnRoot.gameObject); drawnRoot = null; }
            design = Design;
            if (design == BossHpDesign.Current)
            {
                var p = baked;
                root = p.Root; track = p.Track; shine = p.Shine; portrait = p.Portrait; group = p.Group; flash = p.Flash; fillImage = p.Fill;
                chipImage = p.Chip; sliceImage = p.Slice; edgeImage = p.Edge; icon = p.Icon; hpText = p.Health; dropText = p.Damage; stampText = p.Stamp;
                shardImages = p.Shards; cellFlashes = p.CellFlashes; flyerTexts = p.Flyers; rootRest = p.Rest;
                CurrentLook();
            }
            else Draw();
            Wire();
            if (boss != null) { hpTail = string.Format(tailFormat, Mathf.CeilToInt(maxHealth - .001f)); ShowIcon(picture); }
            shownHp = -1;
            stampText.gameObject.SetActive(phase == Phase.Falling); dropText.gameObject.SetActive(false);
            ResetLookParts();
            root.gameObject.SetActive(up);
        }
        // A design other than Current drawn under the holder, beside the prefab's parts (hidden): the parts the animation drives
        // (the same names in every design), NumberFlight's numbers over them; hidden until a boss.
        void Draw()
        {
            root = Node("Bar " + design, holder); Stretch(root, 0); rootRest = root.anchoredPosition;
            drawnRoot = root;
            group = root.gameObject.AddComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;
            tints.Clear();
            switch (design)
            {
                case BossHpDesign.Paper: BuildPaper(); break;
                case BossHpDesign.Editor: BuildEditor(); break;
                case BossHpDesign.Blocks: BuildBlocks(); break;
                case BossHpDesign.Floating: BuildFloating(); break;
                default: BuildNavy(); break;
            }
            stampText.gameObject.SetActive(false); dropText.gameObject.SetActive(false);
            flyerTexts = new TextMeshProUGUI[FlyerCount];
            for (int i = 0; i < flyerTexts.Length; i++)
            {
                var text = flyerTexts[i] = Words("Flying damage", root, UITheme.Display, UITheme.Label, FlySize, UITheme.Sunny, TextAlignmentOptions.Center);
                text.rectTransform.sizeDelta = new Vector2(160, 44);
                text.gameObject.SetActive(false);
            }
            root.gameObject.SetActive(false);
        }
        void Pulses(Graphic part, Color normal, Color low) { part.color = normal; tints.Add(new Tint { Part = part, Normal = normal, Low = low }); }
        void MakeIcon(Transform parent)
        {
            icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            icon.rectTransform.SetParent(parent, false); icon.raycastTarget = false;
        }

        // ---- The designs drawn at run time (2026-12-04, '보스 피 깎이는 애니메이션은 괜찮은데 UI 디자인이 별로야. 여러 디자인 시안 스샷 찍어서 뽑아줘') ----
        // Each sets the holder's size (WaveController.BelowBoss lines the button row up with it, or keeps the row below it) and
        // places its parts in it from its top left (x right, y down, canvas units); the bar, the texts, the flash and the
        // portrait straight under the root, in the order they draw. The name is the entrance warning's, as Current's.
        const string BossName = "거대한 오류 코드";
        static readonly Color ClearRed = new Color(1, .1f, .18f, 0); // a low glow's colour when not low: LowGlowColor, unseen

        // 남색 HUD: the HUD's navy panel (the top bar's and the buttons'), its pale-blue rim; a round portrait inside it.
        static readonly Color NavyRim = UITheme.Hex(0x6E9CC4), NavyBody = UITheme.Hex(0x132638), NavyDeep = UITheme.Hex(0x0B1726),
            NavyTrack = UITheme.Hex(0x08121E);
        void BuildNavy()
        {
            const float W = 640, H = 76;
            holder.sizeDelta = new Vector2(W, H);
            Colours(UITheme.Hex(0xFF5A6A), LowFillColor, Color.white, LowTextColor, UITheme.Sunny, "<size=70%><color=#9FB3C8> / {0}</color></size>");
            var plate = Box("Plate", root, 0, 0, W, H);
            Pulses(Picture("Glow", plate, RoundGlow(12, GlowSpread), ClearRed, -GlowSpread), ClearRed, LowGlowColor);
            Pulses(Picture("Rim", plate, Round(12), NavyRim, 0), NavyRim, LowRimColor);
            Picture("Body", plate, Round(10), NavyBody, 2);
            // BOSS in a small coral chip, the name after it, the count on the right; the bar under them with quarter marks.
            Chip("BOSS", UITheme.Coral, UITheme.Bold, 13, Color.white, 82, 11, 50, 20);
            Line("Name", root, UITheme.Display, null, 22, Color.white, TextAlignmentOptions.MidlineLeft, BossName, 140, 7, 320, 28, 0);
            hpText = Line("Health", root, UITheme.Display, null, 22, Color.white, TextAlignmentOptions.MidlineRight, "", W - 14 - 200, 7, 200, 28, 1);
            hpRect = hpText.rectTransform;
            MakeBar(82, 44, W - 82 - 14, 18, Round(7.5f), NavyTrack, 4, new Color(.03f, .07f, .12f, .85f), 2);
            flash = Piece("Flash", root, Round(12), Color.clear, 0, 0, W, H);
            Stamp(W / 2, H / 2);
            // The portrait: a coral ring, the boss in a navy disc (its mask keeps the icon round), a red light behind it.
            portrait = Box("Portrait", root, 10, 8, 60, 60);
            Pulses(Picture("Ring", portrait, Disc, UITheme.Coral, 0), UITheme.Coral, LowRimColor);
            var back = Picture("Back", portrait, Disc, NavyDeep, 3);
            back.gameObject.AddComponent<Mask>();
            Picture("Light", back.transform, SoftSprite, BackdropColor, 0);
            MakeIcon(back.transform); iconBox = 58;
        }

        // 종이 카드: the windows' cream sticker card (UITheme.Card, its ink outline and shadow drawn in); the portrait a tilted
        // sticker off its left, BOSS a coral tape across its top edge, the words in ink, an ink bar cut in ten by cream lines.
        static readonly Color PaperLow = UITheme.Hex(0xFFD9D2), StickerColor = UITheme.Hex(0xFFD3CC);
        void BuildPaper()
        {
            const float W = 660, H = 98, CardX = 36, CardY = 22;
            holder.sizeDelta = new Vector2(W, H);
            Colours(UITheme.Hex(0xFF5A5F), UITheme.Hex(0xFF1E3C), UITheme.Ink, UITheme.Hex(0xE03131), UITheme.Hex(0xE8590C),
                "<size=70%><color=#6B7085> / {0}</color></size>");
            var cardSprite = UITheme.Card ? UITheme.Card : Round(14);
            var card = Box("Card", root, CardX, CardY, W - CardX, H - CardY);
            Pulses(Picture("Glow", card, RoundGlow(16, GlowSpread), ClearRed, -GlowSpread), ClearRed, LowGlowColor);
            Pulses(Picture("Card", card, cardSprite, UITheme.Paper, 0), UITheme.Paper, PaperLow); // warms toward red when low
            Line("Name", root, UITheme.Display, null, 24, UITheme.Ink, TextAlignmentOptions.MidlineLeft, BossName, 180, 28, 300, 30, 0);
            hpText = Line("Health", root, UITheme.Display, null, 24, UITheme.Ink, TextAlignmentOptions.MidlineRight, "", W - 18 - 200, 28, 200, 30, 1);
            hpRect = hpText.rectTransform;
            MakeBar(100, 62, W - 18 - 100, 18, Round(7.5f), UITheme.Ink, 10, UITheme.Paper, 3);
            // The tape, a little turned, half over the card's top edge.
            var tape = Box("BOSS", root, 98, 7, 72, 30); tape.localRotation = Quaternion.Euler(0, 0, 5);
            Picture("Tape", tape, UITheme.Tab ? UITheme.Tab : Round(8), UITheme.Coral, 0);
            var tapeText = Words("Text", tape, UITheme.Display, UITheme.Label, 16, Color.white, TextAlignmentOptions.Midline);
            Stretch(tapeText.rectTransform, 0); tapeText.rectTransform.anchoredPosition = new Vector2(0, 1.5f); tapeText.characterSpacing = 3; tapeText.text = "BOSS";
            flash = Piece("Flash", root, cardSprite, Color.clear, CardX, CardY, W - CardX, H - CardY);
            Stamp(CardX + (W - CardX) / 2, CardY + (H - CardY) / 2);
            // The sticker, turned under the portrait's own punch: pale coral, deeper coral when low, a white light behind the boss.
            portrait = Box("Portrait", root, 0, 8, 86, 86);
            var sticker = Node("Sticker", portrait); Stretch(sticker, 0); sticker.localRotation = Quaternion.Euler(0, 0, -6);
            Pulses(Picture("Paper", sticker, cardSprite, StickerColor, 0), StickerColor, UITheme.Coral);
            Picture("Light", sticker, SoftSprite, new Color(1, 1, 1, .75f), 10);
            MakeIcon(sticker); icon.rectTransform.anchoredPosition = new Vector2(0, 2); iconBox = 68; // 2 up: the card's shadow is below
        }

        // 코드 창: a dark code editor window: its title bar (three dots, a boss.py tab, a BOSS chip), line 1 the name as code,
        // line 2 hp, a bar of twenty little blocks and the count in D2Coding.
        static readonly Color EditorRim = UITheme.Hex(0x3B4663), EditorBody = UITheme.Hex(0x191D29), EditorTitle = UITheme.Hex(0x262C3D),
            EditorLine = UITheme.Hex(0x0F121A), EditorGutter = UITheme.Hex(0x566078), EditorTrack = UITheme.Hex(0x2A3144);
        void BuildEditor()
        {
            const float W = 660, H = 96;
            holder.sizeDelta = new Vector2(W, H);
            Colours(UITheme.Hex(0xFF5C7A), UITheme.Hex(0xFF1F3D), Color.white, LowTextColor, UITheme.Sunny, "<size=80%><color=#7F8AA3>/{0}</color></size>");
            var code = UITheme.Code; var words = UITheme.Natural ? UITheme.Natural : UITheme.Bold;
            var window = Box("Window", root, 0, 0, W, H);
            Pulses(Picture("Glow", window, RoundGlow(12, GlowSpread), ClearRed, -GlowSpread), ClearRed, LowGlowColor);
            Pulses(Picture("Rim", window, Round(12), EditorRim, 0), EditorRim, LowRimColor);
            Picture("Body", window, Round(10), EditorBody, 2);
            // The title bar: square at its bottom, a line under it; the open tab in the body's colour, joined to the body.
            Piece("Title bar", window, Round(10), EditorTitle, 2, 2, W - 4, 26);
            Piece("Title bar foot", window, null, EditorTitle, 2, 16, W - 4, 12);
            Piece("Title line", window, null, EditorLine, 2, 28, W - 4, 2);
            var dots = new[] { UITheme.Coral, UITheme.Sunny, UITheme.Mint };
            for (int i = 0; i < dots.Length; i++) Piece("Dot", window, Disc, dots[i], 12 + i * 16, 9.5f, 11, 11);
            Piece("Tab", window, Round(6), EditorBody, 62, 5, 92, 24);
            Piece("Tab foot", window, null, EditorBody, 62, 18, 92, 12);
            Line("boss.py", window, code, null, 14, UITheme.Hex(0xDDE3F0), TextAlignmentOptions.Midline, "boss.py", 62, 5, 92, 23);
            Chip("BOSS", UITheme.Coral, code, 13, Color.white, W - 12 - 56, 6, 56, 18);
            // The two lines, numbered: the name as an assignment, then hp: the bar and the count.
            Line("Line 1", root, code, null, 13, EditorGutter, TextAlignmentOptions.MidlineRight, "1", 70, 36, 16, 24, 0);
            Line("Line 2", root, code, null, 13, EditorGutter, TextAlignmentOptions.MidlineRight, "2", 70, 62, 16, 24, 0);
            Line("Name", root, words, null, 19, Color.white, TextAlignmentOptions.MidlineLeft,
                "<color=#56B8FF>boss</color><color=#8A93A8> = </color><color=#FFD27A>\"" + BossName + "\"</color>", 94, 36, 440, 24, 0);
            Line("hp", root, code, null, 16, UITheme.Sky, TextAlignmentOptions.MidlineLeft, "hp", 94, 62, 30, 24, 0);
            const float BarX = 124, BarW = W - BarX - 122;
            MakeBar(BarX, 67, BarW, 14, Blocks(BarW, 14, 20, 3, 2.5f), EditorTrack);
            hpText = Line("Health", root, code, null, 20, Color.white, TextAlignmentOptions.MidlineRight, "", W - 14 - 108, 62, 108, 24, 1);
            hpRect = hpText.rectTransform;
            flash = Piece("Flash", root, Round(12), Color.clear, 0, 0, W, H);
            Stamp(W / 2, H / 2 + 8);
            // The portrait: a rounded square in a coral rim at the body's left.
            portrait = Box("Portrait", root, 12, 36, 52, 52);
            Pulses(Picture("Rim", portrait, Round(9), UITheme.Coral, 0), UITheme.Coral, LowRimColor);
            Picture("Back", portrait, Round(7.5f), UITheme.Hex(0x2A2033), 2);
            Picture("Light", portrait, SoftSprite, BackdropColor, 2);
            MakeIcon(portrait); iconBox = 46;
        }

        // 블록 칸: a navy panel in a thick blue rim, a tab up off its top (BOSS and the name), the bar ten chunky rounded blocks,
        // the count big beside it.
        static readonly Color BlockBlue = UITheme.Hex(0x3D7FD6), BlockBody = UITheme.Hex(0x16244A), BlockTrack = UITheme.Hex(0x0B1530);
        void BuildBlocks()
        {
            const float W = 660, H = 104, PanelY = 28;
            holder.sizeDelta = new Vector2(W, H);
            Colours(UITheme.Hex(0xFF5B6E), LowFillColor, Color.white, LowTextColor, UITheme.Sunny, "<size=55%><color=#9FB3D9> / {0}</color></size>");
            var tab = Piece("Tab", root, Round(10), BlockBlue, 84, 0, 240, 44); // behind the panel: its foot hidden, joined to the rim
            Pulses(tab, BlockBlue, LowRimColor);
            var panel = Box("Panel", root, 0, PanelY, W, H - PanelY);
            Pulses(Picture("Glow", panel, RoundGlow(16, GlowSpread), ClearRed, -GlowSpread), ClearRed, LowGlowColor);
            Pulses(Picture("Rim", panel, Round(16), BlockBlue, 0), BlockBlue, LowRimColor);
            Picture("Body", panel, Round(12.5f), BlockBody, 4);
            Chip("BOSS", UITheme.Coral, UITheme.Bold, 13, Color.white, 96, 5, 50, 20);
            var nameText = Line("Name", root, UITheme.Display, null, 20, Color.white, TextAlignmentOptions.MidlineLeft, BossName, 154, 2, 300, 26, 0);
            At(tab.rectTransform, 84, 0, 154 - 84 + Mathf.Clamp(nameText.preferredWidth, 100, 300) + 16, 44); // as wide as the name
            const float BarX = 82, BarW = W - BarX - 136, BarY = PanelY + 24;
            MakeBar(BarX, BarY, BarW, 28, Blocks(BarW, 28, 10, 5, 7), BlockTrack);
            hpText = Line("Health", root, UITheme.Display, null, 30, Color.white, TextAlignmentOptions.MidlineRight, "", W - 14 - 120, BarY - 6, 120, 40, 1);
            hpRect = hpText.rectTransform;
            flash = Piece("Flash", root, Round(16), Color.clear, 0, PanelY, W, H - PanelY);
            Stamp(W / 2, PanelY + (H - PanelY) / 2);
            portrait = Box("Portrait", root, 12, PanelY + 8, 60, 60);
            Pulses(Picture("Rim", portrait, Round(12), UITheme.Coral, 0), UITheme.Coral, LowRimColor);
            Picture("Back", portrait, Round(9.5f), UITheme.Hex(0x2B1F3F), 3);
            Picture("Light", portrait, SoftSprite, BackdropColor, 3);
            MakeIcon(portrait); iconBox = 54;
        }

        // 떠 있는 바: no box: the name (outlined, as words over the world) over a thick capsule bar on a soft shadow; the count
        // inside the bar, stripes on its fill; a big round portrait on its left end with a yellow BOSS badge.
        static readonly Color FloatTrack = UITheme.Hex(0x1C1220), FloatBack = UITheme.Hex(0x2A1626);
        void BuildFloating()
        {
            const float W = 660, H = 92, RingX = 54, RingY = 44, RingW = W - RingX, RingH = 36;
            holder.sizeDelta = new Vector2(W, H);
            Colours(UITheme.Hex(0xFF4D62), LowFillColor, Color.white, UITheme.Hex(0xFFD0D0), UITheme.Sunny, "<size=75%><color=#F3D9E0> / {0}</color></size>");
            const float Spread = 22;
            Piece("Shade", root, RoundGlow(18, Spread), new Color(0, 0, 0, .45f), 40 - Spread, 6 - Spread, W - 40 + 2 * Spread, 80 + 2 * Spread);
            var ring = Box("Ring", root, RingX, RingY, RingW, RingH);
            Pulses(Picture("Glow", ring, RoundGlow(16.5f, GlowSpread), ClearRed, -GlowSpread), ClearRed, LowGlowColor);
            Pulses(Picture("Rim", ring, Round(16.5f), UITheme.Coral, 0), UITheme.Coral, LowRimColor);
            Line("Name", root, UITheme.Display, UITheme.Label, 26, Color.white, TextAlignmentOptions.MidlineLeft, BossName, 102, 8, 380, 32, 0);
            MakeBar(RingX + 3, RingY + 3, RingW - 6, RingH - 6, Round(13.5f), FloatTrack);
            var stripes = Picture("Stripes", fillBar, StripeSprite, new Color(1, 1, 1, .13f), 0);
            stripes.type = Image.Type.Tiled; stripes.transform.SetSiblingIndex(0); // under the fill's shine
            hpText = Line("Health", root, UITheme.Display, UITheme.Label, 20, Color.white, TextAlignmentOptions.Midline, "", 96, RingY + 3, W - 96 - 8, RingH - 6);
            hpRect = hpText.rectTransform;
            flash = Piece("Flash", root, Round(16.5f), Color.clear, RingX, RingY, RingW, RingH);
            Stamp(W / 2 + 30, H / 2);
            // The medallion: a coral ring, the boss in a dark disc (round, by its mask), a BOSS badge in yellow across its foot.
            portrait = Box("Portrait", root, 0, 0, 88, 88);
            Pulses(Picture("Ring", portrait, Disc, UITheme.Coral, 0), UITheme.Coral, LowRimColor);
            var back = Picture("Back", portrait, Disc, FloatBack, 4);
            back.gameObject.AddComponent<Mask>();
            Picture("Light", back.transform, SoftSprite, BackdropColor, 0);
            MakeIcon(back.transform); iconBox = 80;
            var badge = Piece("Badge", portrait, Round(9), UITheme.Ink, 16, 70, 56, 22);
            Picture("Face", badge.transform, Round(7.5f), UITheme.Sunny, 2);
            var badgeText = Words("Text", badge.transform, UITheme.Display, null, 14, UITheme.Ink, TextAlignmentOptions.Midline);
            Stretch(badgeText.rectTransform, 0); badgeText.characterSpacing = 2; badgeText.text = "BOSS";
        }

        void Colours(Color fill, Color lowFill, Color text, Color lowText, Color pop, string tail)
        {
            fillColor = fill; lowFillColor = lowFill; textColor = text; lowTextColor = lowText; popColor = pop; tailFormat = tail;
        }
        // The bar at (x, y, w, h) of the holder: the track, its shape (a rounded bar, or blocks) masking what is in it: the
        // chunk, the fill with its shine, the white of the last hit, the entrance's sweep and a shadow along its top; over it,
        // unmasked, `cells` - 1 marks, the flash on the fill's end and the damage. Where it is, for NumberFlight's numbers.
        // CellBreak's pieces and the cells' flashes are made with it, as the prefab holds Current's: a hit makes nothing.
        void MakeBar(float x, float y, float w, float h, Sprite shape, Color trackColor, int cells = 0, Color mark = default, float markWidth = 2)
        {
            var size = holder.sizeDelta;
            barLeft = x - size.x / 2; barRight = x + w - size.x / 2; barMiddle = size.y / 2 - (y + h / 2);
            track = Piece("Track", root, shape, trackColor, x, y, w, h).rectTransform;
            track.gameObject.AddComponent<Mask>();
            chipImage = Picture("Chip", track, null, UITheme.Sunny, 0); chipBar = chipImage.rectTransform;
            fillImage = Picture("Fill", track, ShadeSprite, fillColor, 0); fillBar = fillImage.rectTransform;
            var gloss = Picture("Shine", fillBar, GlossSprite, new Color(1, 1, 1, .4f), 0).rectTransform;
            gloss.anchorMin = new Vector2(0, .5f); gloss.offsetMax = new Vector2(0, -Mathf.Max(1, Mathf.Round(h * .1f)));
            sliceImage = Picture("Hit", track, null, Color.white, 0); sliceBar = sliceImage.rectTransform;
            shine = Picture("Sweep", track, SoftSprite, new Color(1, 1, 1, .6f), 0).rectTransform;
            shine.anchorMin = shine.anchorMax = new Vector2(0, .5f); shine.sizeDelta = new Vector2(36, h * 3);
            shine.localRotation = Quaternion.Euler(0, 0, -20);
            var shadow = Picture("Inner shadow", track, null, new Color(0, 0, 0, .35f), 0).rectTransform;
            shadow.anchorMin = new Vector2(0, 1); shadow.offsetMin = new Vector2(0, -Mathf.Max(2, Mathf.Round(h * .14f)));
            var over = Box("Over", root, x, y, w, h);
            for (int i = 1; i < cells; i++)
            {
                var tick = Picture("Mark", over, null, mark, 0).rectTransform;
                tick.anchorMin = new Vector2(i / (float)cells, 0); tick.anchorMax = new Vector2(i / (float)cells, 1);
                tick.offsetMin = new Vector2(-markWidth / 2, 0); tick.offsetMax = new Vector2(markWidth / 2, 0);
            }
            edgeImage = Picture("Edge", over, SoftSprite, Color.white, 0); edge = edgeImage.rectTransform;
            edge.anchorMax = new Vector2(0, 1); edge.sizeDelta = new Vector2(0, Mathf.Round(h * .8f)); edge.gameObject.SetActive(false); // its x and width follow the fill
            dropText = Words("Damage", over, UITheme.Display, UITheme.Label, DropSize, UITheme.Sunny, TextAlignmentOptions.Top);
            dropRect = dropText.rectTransform; dropRect.pivot = new Vector2(.5f, 1); dropRect.sizeDelta = new Vector2(160, 44);
            // CellBreak's pieces in the unmasked layer (they fall out of it), the bar's height; over each of ten cells in the
            // track (its mask keeps them in), its flash, white while a cell just emptied.
            shardImages = new Image[ShardCount];
            for (int i = 0; i < shardImages.Length; i++)
            {
                var image = shardImages[i] = Picture("Piece", over, ShadeSprite, fillColor, 0);
                var r = image.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, .5f); r.sizeDelta = new Vector2(0, h);
                r.gameObject.SetActive(false);
            }
            cellFlashes = new Image[10];
            for (int i = 0; i < cellFlashes.Length; i++)
            {
                cellFlashes[i] = Picture("Cell flash", track, null, Color.clear, 0);
                var r = cellFlashes[i].rectTransform; r.anchorMin = new Vector2(i / 10f, 0); r.anchorMax = new Vector2((i + 1) / 10f, 1);
            }
        }
        // A small rounded chip with a word in it, at (x, y, w, h) of the holder. The words in the plate's boxes (this chip, BOSS's
        // tag, tape and badge, boss.py, the count inside 떠 있는 바's bar) sit by their drawn shape's middle (Midline;
        // 2026-12-04, 'UI 에서 글자나 여백이 안 맞는 경우가 종종 있어 중앙 정렬시켜'; was Center, the font's line box).
        void Chip(string word, Color color, TMP_FontAsset font, float size, Color ink, float x, float y, float w, float h)
        {
            var chip = Piece(word, root, Round(Mathf.Min(6, h / 2 - 1.5f)), color, x, y, w, h);
            var text = Words("Text", chip.transform, font, null, size, ink, TextAlignmentOptions.Midline);
            Stretch(text.rectTransform, 0); text.characterSpacing = 3; text.text = word;
        }
        // 격파! over the plate, its middle at (x, y) of the holder.
        void Stamp(float x, float y)
        {
            stampText = Words("Defeated", root, UITheme.Display, UITheme.Banner, 40, UITheme.Sunny, TextAlignmentOptions.Center);
            stampRect = At(stampText.rectTransform, x - 160, y - 32, 320, 64); stampRect.localRotation = Quaternion.Euler(0, 0, -6);
            stampText.text = "격파!";
        }
        // Placed from its parent's top left (x right, y down), its pivot where asked (the middle by default).
        static RectTransform At(RectTransform r, float x, float y, float w, float h, float pivotX = .5f, float pivotY = .5f)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(pivotX, pivotY);
            r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x + w * pivotX, -(y + h * (1 - pivotY)));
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

#if UNITY_EDITOR
        // The plate's parts made under this component's object (the module's root, stretched over the canvas) and wired: for
        // UIModules.BuildBossBar, once. shapes: EditorShapes' sprites in its order; font and its Label and Banner looks.
        public void EditorBuild(Sprite[] shapes, TMP_FontAsset font, Material label, Material banner)
        {
            (plateSprite, glowSprite, bracketSprite, shadeSprite, glossSprite, softSprite) = (shapes[0], shapes[1], shapes[2], shapes[3], shapes[4], shapes[5]);
            bakeFont = font; bakeLabel = label; bakeBanner = banner;
            holder = Node("Boss bar", transform);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(.5f, 1); holder.anchoredPosition = new Vector2(0, -Top); holder.sizeDelta = new Vector2(Width, Height);
            holder.gameObject.AddComponent<Canvas>();
            Build();
        }
        static TMP_FontAsset bakeFont;
        static Material bakeLabel, bakeBanner;
        void Build()
        {
            root = Node("Bar", holder); Stretch(root, 0);
            group = root.gameObject.AddComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;

            // The plate: its glow, the bracket marks off its corners, the coral rim, the navy body.
            var plate = Node("Plate", root);
            plate.anchorMin = new Vector2(0, .5f); plate.anchorMax = new Vector2(1, .5f);
            plate.offsetMin = new Vector2(PlateLeft, -PlateHeight / 2); plate.offsetMax = new Vector2(0, PlateHeight / 2);
            glow = Picture("Glow", plate, GlowSprite, GlowColor, -GlowSpread);
            brackets = Picture("Brackets", plate, BracketSprite, UITheme.Coral, -BracketPad);
            rim = Picture("Rim", plate, PlateSprite, UITheme.Coral, 0);
            Picture("Body", plate, PlateSprite, BodyColor, 2.5f);

            // The bar: the dark track; in it the yellow chunk under the shaded fill and its shine, the white of the chunk just
            // taken, and the entrance's shine (the track's mask keeps it in).
            track = Picture("Track", plate, null, TrackColor, 0).rectTransform; PlaceBar(track);
            track.gameObject.AddComponent<RectMask2D>();
            chipImage = Picture("Chip", track, null, UITheme.Sunny, 0); chipBar = chipImage.rectTransform;
            fillImage = Picture("Fill", track, ShadeSprite, FillColor, 0); fillBar = fillImage.rectTransform;
            var gloss = Picture("Shine", fillBar, GlossSprite, new Color(1, 1, 1, .42f), 0).rectTransform;
            gloss.anchorMin = new Vector2(0, .48f); gloss.offsetMax = new Vector2(0, -2);
            sliceImage = Picture("Hit", track, null, Color.white, 0); sliceBar = sliceImage.rectTransform;
            shine = Picture("Sweep", track, SoftSprite, new Color(1, 1, 1, .6f), 0).rectTransform;
            shine.anchorMin = shine.anchorMax = new Vector2(0, .5f); shine.sizeDelta = new Vector2(36, BarHeight * 3);
            shine.localRotation = Quaternion.Euler(0, 0, -20);

            // Over the bar, unmasked: the track's inner shadow, the ten cells' ticks, the flash on the fill's end, the damage.
            var over = Node("Over", plate); PlaceBar(over);
            var shadow = Picture("Inner shadow", over, null, new Color(0, 0, 0, .4f), 0).rectTransform;
            shadow.anchorMin = new Vector2(0, 1); shadow.offsetMin = new Vector2(0, -3);
            for (int i = 1; i < 10; i++)
            {
                var tick = Picture("Tick", over, null, TickColor, 0).rectTransform;
                tick.anchorMin = new Vector2(i / 10f, 0); tick.anchorMax = new Vector2(i / 10f, 1); tick.offsetMin = new Vector2(-1, 0); tick.offsetMax = new Vector2(1, 0);
            }
            edgeImage = Picture("Edge", over, SoftSprite, Color.white, 0); edge = edgeImage.rectTransform;
            edge.anchorMax = new Vector2(0, 1); edge.sizeDelta = new Vector2(0, 16); edge.gameObject.SetActive(false); // its x and width follow the fill
            dropText = Words("Damage", over, bakeFont, bakeLabel, DropSize, UITheme.Sunny, TextAlignmentOptions.Top);
            dropRect = dropText.rectTransform; dropRect.pivot = new Vector2(.5f, 1); dropRect.sizeDelta = new Vector2(160, 44);

            // The row over the bar: BOSS and the name on the left, the health on the right.
            var row = Node("Row", plate);
            row.anchorMin = new Vector2(0, 1); row.anchorMax = Vector2.one; row.pivot = new Vector2(0, 1);
            row.offsetMin = new Vector2(Inside, -RowTop - Row); row.offsetMax = new Vector2(-Right, -RowTop);
            var tag = Picture("BOSS", row, PlateSprite, UITheme.Coral, 0, 2).rectTransform;
            tag.anchorMin = tag.anchorMax = tag.pivot = new Vector2(0, .5f); tag.sizeDelta = new Vector2(TagWidth, 22); tag.anchoredPosition = Vector2.zero;
            var tagText = Words("Text", tag, bakeFont, bakeLabel, 16, Color.white, TextAlignmentOptions.Center);
            Stretch(tagText.rectTransform, 0); tagText.characterSpacing = 4; tagText.text = "BOSS";
            // The name as the entrance's warning calls it (DefenseBossWarning), at a fixed place after BOSS. Left to overflow its
            // box: Jalnan's line at 24 is taller than the row, and Ellipsis then drops a first line that does not fit whole, so
            // the name drew nothing at all (1-5, 2026-12-03). The enemy's kind beside it (일반병) read oddly for a boss and went.
            var nameText = Words("Name", row, bakeFont, bakeLabel, 24, Color.white, TextAlignmentOptions.MidlineLeft);
            LeftOfRow(nameText.rectTransform, TagWidth + 10, NameMax);
            nameText.text = "거대한 오류 코드";
            hpText = Words("Health", row, bakeFont, bakeLabel, 24, Color.white, TextAlignmentOptions.MidlineRight);
            hpRect = hpText.rectTransform; hpRect.anchorMin = new Vector2(1, 0); hpRect.anchorMax = Vector2.one; hpRect.pivot = new Vector2(1, .5f);
            hpRect.sizeDelta = new Vector2(180, 0); hpRect.anchoredPosition = Vector2.zero;

            // The white the whole plate flashes, and its fall's 격파!.
            flash = Picture("Flash", plate, PlateSprite, Color.clear, 0);
            stampText = Words("Defeated", plate, bakeFont, bakeBanner, 40, UITheme.Sunny, TextAlignmentOptions.Center);
            stampRect = stampText.rectTransform; stampRect.sizeDelta = new Vector2(320, 64); stampRect.localRotation = Quaternion.Euler(0, 0, -6);
            stampText.text = "격파!";

            // The portrait over the plate's left end: its own rim and glow, a red light behind the boss's icon.
            portrait = Node("Portrait", root);
            portrait.anchorMin = portrait.anchorMax = new Vector2(0, .5f); portrait.sizeDelta = new Vector2(Height, Height); portrait.anchoredPosition = new Vector2(Height / 2, 0);
            portraitGlow = Picture("Glow", portrait, GlowSprite, GlowColor, -GlowSpread);
            portraitRim = Picture("Rim", portrait, PlateSprite, UITheme.Coral, 0);
            Picture("Back", portrait, PlateSprite, BodyColor, 3);
            Picture("Light", portrait, SoftSprite, BackdropColor, 3);
            icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            icon.rectTransform.SetParent(portrait, false); icon.raycastTarget = false;
            stampText.gameObject.SetActive(false); dropText.gameObject.SetActive(false);

            // CellBreak's pieces in the bar's unmasked layer (they fall out of it) and, over each cell in the track (its mask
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
        static void PlaceBar(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1, 0);
            r.offsetMin = new Vector2(Inside, BarBottom); r.offsetMax = new Vector2(-Right, BarBottom + BarHeight);
        }
        static void LeftOfRow(RectTransform r, float x, float width)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, .5f);
            r.sizeDelta = new Vector2(width, 0); r.anchoredPosition = new Vector2(x, 0);
        }
#endif

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim != shownSim) { shownSim = sim; Hide(); } // a wave started over, another stage: that boss did not leave, it is gone
            if (design != Design) UseDesign();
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
            KeepBelowGoal();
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
            hpTail = string.Format(tailFormat, Mathf.CeilToInt(maxHealth - .001f));
            var definition = battle.EnemyAt(e.DefinitionIndex);
            picture = definition ? definition.IconFor(true) : null;
            ShowIcon(picture);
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
            float aspect = picture.width * icon.uvRect.width / (picture.height * icon.uvRect.height), box = iconBox;
            icon.rectTransform.sizeDelta = aspect >= 1 ? new Vector2(box, box / aspect) : new Vector2(box * aspect, box);
        }
        void Enter()
        {
            phase = Phase.Up; since = 0; shakeClock = Random.Range(0f, 100f);
            root.gameObject.SetActive(true);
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
            piece.Color = ratio < LowShare ? lowFillColor : fillColor;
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
            flyer.From = new Vector2(Mathf.Clamp(barLeft + at * (barRight - barLeft), barLeft + 20, barRight - 20), barMiddle - 26);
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
        // The middle of the health number (the count, not its " / max"), from its laid-out characters: its right edge is the
        // row's (BarRight). Not GetPreferredValues(string), which leaves that string in the text it measures with. The other
        // designs (2026-12-04) put the count elsewhere: there the digits' middle through its own transform into the plate's.
        Vector2 HealthPoint()
        {
            hpText.ForceMeshUpdate();
            var info = hpText.textInfo;
            int digits = Mathf.Max(0, shownHp).ToString().Length;
            bool laid = info != null && info.characterCount >= digits;
            if (design != BossHpDesign.Current)
            {
                Vector3 middle = laid ? (Vector3)((info.characterInfo[0].bottomLeft + info.characterInfo[digits - 1].topRight) / 2) : (Vector3)hpRect.rect.center;
                return root.InverseTransformPoint(hpRect.TransformPoint(middle));
            }
            float x = -64;
            if (laid)
                x = (info.characterInfo[0].bottomLeft.x + info.characterInfo[digits - 1].topRight.x) / 2 * hpRect.localScale.x;
            return new Vector2(BarRight + x, RowMiddle);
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
            beat = low * (.5f + .5f * Mathf.Sin(lowClock * 2 * Mathf.PI)) * (calm ? CalmLowDepth : 1);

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

            // Colours: the low pulse (the design's parts toward their low colours), the hit's white.
            foreach (var tint in tints) tint.Part.color = Color.Lerp(tint.Normal, tint.Low, beat);
            fillImage.color = Color.Lerp(Color.Lerp(fillColor, lowFillColor, beat), Color.white, edgeLeft * (calm ? .1f : .3f));
            flash.color = new Color(1, 1, 1, blink);
            if (look != BossHpLook.Current) chipImage.color = ChunkColor(now);

            // The health number counts up with the sweep, pops yellow on a hit (Calm: counts down with its fill, pops half as
            // much; NumberFlight: still counts the damage in the air).
            float health = calm ? shown * maxHealth : look == BossHpLook.NumberFlight ? Mathf.Min(maxHealth, lastHealth + flying) : lastHealth;
            int hp = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(health, sweep * maxHealth) - .001f));
            if (hp != shownHp) { shownHp = hp; hpText.text = hp + hpTail; }
            float popped = calm ? pop * .5f : pop;
            hpText.color = Color.Lerp(Color.Lerp(textColor, lowTextColor, beat), popColor, popped);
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

        // Under the goal bar where it reaches over the plate, as the row of pause, speed and 웨이브 재시작 keeps (TargetController.Drop
        // with onlyUnder, as WaveController asks for the row; 2026-12-04, '목표 접히면 위 버튼 올라오는 거 처럼 보스 채력바로 올려줘'):
        // the open bar (as wide as the header) pushes it down, more when a long goal wraps; folded to its left end, or hidden,
        // it lets the plate up to its home, at once as the row. Kept while the plate waits too (was: only while it showed), so
        // WaveController.BelowBoss lays the row beside where the plate will drop in.
        void KeepBelowGoal()
        {
            if (!goal) return;
            float drop = Mathf.Round(goal.Drop(keptBelow, lowered, true)); // whole units: the bar's breathing scale (TargetView) moves its edge a fraction
            if (drop == lowered) return;
            lowered = drop; holder.anchoredPosition = home + Vector2.down * drop;
        }

        float Noise(float seed) => Mathf.PerlinNoise(seed, shakeClock) * 2 - 1;
        static float BackOut(float k) { const float c = 1.70158f; k -= 1; return 1 + (c + 1) * k * k * k + c * k * k; }
        // A cubic ease out over 0..1, clamped (the boss warning's motion uses it too).
        internal static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1 - (1 - k) * (1 - k) * (1 - k); }
        static void Span(RectTransform part, float from, float to) { part.anchorMin = new Vector2(from, 0); part.anchorMax = new Vector2(Mathf.Max(from, to), 1); }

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
        // order: plate, glow, brackets, shade, gloss, soft. The shade, gloss and soft light at run time are the prefab's (Awake).
        const int Texels = 2;
        static Sprite shadeSprite, glossSprite, softSprite;
        static Sprite ShadeSprite => shadeSprite;
        static Sprite GlossSprite => glossSprite;
        static Sprite SoftSprite => softSprite;

        // The shapes of the designs drawn at run time (2026-12-04), made once each, white, Texels a canvas unit, as the prefab's.
        static readonly Dictionary<string, Sprite> drawn = new Dictionary<string, Sprite>();
        static Sprite Cached(string name, System.Func<Sprite> make)
        {
            if (!drawn.TryGetValue(name, out var sprite) || !sprite) drawn[name] = sprite = make();
            return sprite;
        }
        // A rectangle with corners of `radius`, sliced: any size (one under twice radius + 3 shrinks its corners to fit).
        static Sprite Round(float radius) => Cached("Boss round " + radius, () =>
            Drawn("Boss round " + radius, radius * 2 + 4, radius * 2 + 4, radius + 1.5f, p => .5f - RoundBox(p, Vector2.one * (radius + 2), radius) * Texels));
        // Its soft glow, `spread` round it (drawn that much bigger than what it glows round).
        static Sprite RoundGlow(float radius, float spread) => Cached("Boss round glow " + radius + " " + spread, () =>
        {
            float size = (radius + 2 + spread) * 2;
            return Drawn("Boss round glow", size, size, spread + radius + 1.5f, p =>
            {
                float d = RoundBox(p, Vector2.one * (radius + 2), radius);
                return d <= 0 ? 1 : Mathf.Pow(Mathf.Clamp01(1 - d / spread), 2.2f);
            });
        });
        // A disc, not sliced: round at any size.
        static Sprite Disc => Cached("Boss disc", () => Drawn("Boss disc", 64, 64, 0, p => .5f + (32 - p.magnitude) * Texels));
        // `count` rounded blocks with `gap` between them, filling w x h (not sliced: drawn at the size it is shown).
        static Sprite Blocks(float w, float h, int count, float gap, float radius) => Cached($"Boss blocks {w} {h} {count} {gap} {radius}", () =>
        {
            float each = (w - gap * (count - 1)) / count;
            return Drawn("Boss blocks", w, h, 0, p =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < count; i++) d = Mathf.Min(d, RoundBox(new Vector2(p.x + w / 2 - i * (each + gap) - each / 2, p.y), new Vector2(each / 2, h / 2), radius));
                return .5f - d * Texels;
            });
        });
        // Diagonal stripes, 12 a side, repeating (Image.Type.Tiled).
        static Sprite StripeSprite => Cached("Boss stripes", () => Drawn("Boss stripes", 12, 12, 0, p =>
            Mathf.Clamp01(.5f + (3 - Mathf.Abs(Mathf.Repeat((p.x + p.y) / 12, 1) - .5f) * 12) * Texels * .7f), true));

        // width x height canvas units, alpha(p) with p from the middle in canvas units, sliced `border` in from each side.
        static Sprite Drawn(string name, float width, float height, float border, System.Func<Vector2, float> alpha, bool repeat = false)
        {
            int w = Mathf.RoundToInt(width * Texels), h = Mathf.RoundToInt(height * Texels);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2((x + .5f) / Texels - width * .5f, (y + .5f) / Texels - height * .5f);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha(p))));
                }
            texture.SetPixels32(pixels); texture.Apply(false, true);
            float b = border * Texels;
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100 * Texels, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
        // Signed distance (canvas units, negative inside) from p to a rectangle of half sides `half` with corners of `radius`.
        static float RoundBox(Vector2 p, Vector2 half, float radius)
        {
            float qx = Mathf.Abs(p.x) - half.x + radius, qy = Mathf.Abs(p.y) - half.y + radius;
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
        }

#if UNITY_EDITOR
        static Sprite plateSprite, glowSprite, bracketSprite;
        static Sprite PlateSprite => plateSprite;
        static Sprite GlowSprite => glowSprite;
        static Sprite BracketSprite => bracketSprite;
        public static (Texture2D texture, float pixelsPerUnit, float border)[] EditorShapes() => new[]
        {
            // A square with Cut off each corner, sliced Corner in from each side.
            Shape("Boss plate", 32, 0, Corner, (p, half) => .5f - Distance(p, half) * Texels),
            // Its glow, GlowSpread round it (drawn that much bigger than what it glows round).
            Shape("Boss plate glow", 64, GlowSpread, GlowSpread + Corner, (p, half) =>
            {
                float d = Distance(p, half);
                return d <= 0 ? 1 : Mathf.Pow(Mathf.Clamp01(1 - d / GlowSpread), 2.2f);
            }),
            // A short stroke off each cut corner, as the goal panel's bracket marks (drawn BracketPad bigger than the plate).
            Shape("Boss plate brackets", 48, BracketPad, BracketPad + Corner, (p, half) =>
            {
                float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
                float off = (x + y - (2 * half - Cut)) * .7071f, along = Mathf.Abs(x - y) * .7071f; // out from the cut's line, along it from its middle
                return Mathf.Clamp01((1.1f - Mathf.Abs(off - 4.5f)) * Texels) * Mathf.Clamp01((Cut * .45f - along) * Texels);
            }),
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
        };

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
        // Signed distance (canvas units, negative inside) from p to a square of half side `half` with Cut off each corner.
        static float Distance(Vector2 p, float half)
        {
            float qx = Mathf.Abs(p.x) - half, qy = Mathf.Abs(p.y) - half;
            float box = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0);
            return Mathf.Max(box, (Mathf.Abs(p.x) + Mathf.Abs(p.y) - (2 * half - Cut)) * .7071f);
        }
#endif
    }
}
