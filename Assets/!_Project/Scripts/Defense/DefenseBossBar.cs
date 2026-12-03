using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The boss's health at the top of the screen, under the goal bar (2026-12-02, '보스는 위쪽에 피를 넣는 게 좋을 거 같아'):
    // up while a boss is on the road, its bar over its head hidden meanwhile (DefenseActorView.ShowHealth). Made at run time on
    // the HUD's canvas (DefensePlayerHUD), so no scene holds it.
    // A boss's plate, not a stretched pill (2026-12-03, '보스 체력 UI 인데 UI가 그냥 늘어난 느낌이 강해. 또한 체력 깎일때의 모션을
    // 더 증가 시키는 게 좋을 거 같아'): the goal bar's look (a dark navy plate, cut corners with bracket marks off them, a soft glow)
    // in coral; the boss's portrait in a frame of its own on the left; BOSS, its name and kind, its health in numbers; a bar of
    // ten cells with depth (a shaded fill with a shine and a darker under edge, an inner shadow). It drops in once the fight is
    // moving and its fill sweeps up. A hit, by its size: the plate recoils (and shakes on a big one), the fill's end flashes
    // white, the chunk it took stays yellow a moment and drains, the portrait punches, the numbers pop and the damage drops off
    // the bar's end. Under 30% it pulses red. Its fall stamps 격파! and the plate folds away. Its shapes are drawn here, white,
    // coloured by Image.color. On GameClock: still behind the Esc menu, and 2x-5x leaves its pace alone.
    [DefaultExecutionOrder(1)] // after the goal bar's controller, as WaveController: kept below the bar in the same frame
    public sealed class DefenseBossBar : MonoBehaviour
    {
        // Whether the boss's own bar over its head stays hidden: while a boss is on the road (the plate waits out its entrance
        // meanwhile) and while the plate goes away, so that bar never pops on in between. Asked when the head bar is drawn, so
        // the frame a boss comes in already hides it.
        public static bool Showing => current && current.isActiveAndEnabled && current.Covers();
        static DefenseBossBar current;

        // Layout in the canvas's units (1920x1080): the portrait's frame is the full height, the plate behind it shorter.
        const float Width = 680, Height = 80, Top = 168; // Top: down from the screen's top, 8 (its gap) under the goal bar (64 at -128)
        const float PlateHeight = 60, PlateLeft = 44, Inside = 48, Right = 16, RowTop = 6, Row = 24, BarBottom = 7, BarHeight = 20;
        const float TagWidth = 58, NameMax = 300;
        const float Cut = 12, Corner = 14, GlowSpread = 16, BracketPad = 8; // Cut: off each corner, as the goal panel's
        static readonly Color BodyColor = new Color(.07f, .085f, .14f, .96f), TrackColor = new Color(.03f, .035f, .06f, 1),
            TickColor = new Color(.03f, .035f, .06f, .75f), FillColor = UITheme.Hex(0xFF4D5E), LowFillColor = UITheme.Hex(0xFF1530),
            LowRimColor = UITheme.Hex(0xFF3347), GlowColor = new Color(1, .42f, .42f, .4f), LowGlowColor = new Color(1, .1f, .18f, .95f),
            BackdropColor = UITheme.Hex(0x8A2640), KindColor = UITheme.Hex(0xFFA8A8), LowTextColor = UITheme.Hex(0xFF8C8C),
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

        enum Phase { Hidden, Waiting, Up, Falling, Leaving }
        DefenseBattle battle;
        TargetController goal;
        RectTransform holder, root, track, fillBar, chipBar, sliceBar, edge, shine, portrait, hpRect, dropRect, stampRect;
        RectTransform[] keptBelow;
        CanvasGroup group;
        Image glow, brackets, rim, flash, fillImage, sliceImage, edgeImage, portraitGlow, portraitRim;
        RawImage icon;
        TextMeshProUGUI nameText, kindText, hpText, dropText, stampText;
        Vector2 home;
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

        // The component stays on an always-active holder; the plate itself is its child, switched on and off.
        public static DefenseBossBar Make(RectTransform canvas, DefenseBattle battle)
        {
            var holder = Node("Boss bar", canvas);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(.5f, 1); holder.anchoredPosition = new Vector2(0, -Top); holder.sizeDelta = new Vector2(Width, Height);
            // A canvas of its own: while it shakes it changes every frame, which would rebuild the whole HUD's (as FeedbackView's numbers).
            holder.gameObject.AddComponent<Canvas>();
            var bar = holder.gameObject.AddComponent<DefenseBossBar>();
            bar.battle = battle; bar.holder = holder; bar.home = holder.anchoredPosition; bar.keptBelow = new[] { holder };
            bar.goal = FindAnyObjectByType<TargetController>(FindObjectsInactive.Include);
            bar.Build();
            current = bar;
            return bar;
        }
        void OnDestroy() { if (current == this) current = null; }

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
            chipBar = Picture("Chip", track, null, UITheme.Sunny, 0).rectTransform;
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
            dropText = Words("Damage", over, UITheme.Display, UITheme.Label, DropSize, UITheme.Sunny, TextAlignmentOptions.Top);
            dropRect = dropText.rectTransform; dropRect.pivot = new Vector2(.5f, 1); dropRect.sizeDelta = new Vector2(160, 44);

            // The row over the bar: BOSS, the name and its kind on the left, the health on the right.
            var row = Node("Row", plate);
            row.anchorMin = new Vector2(0, 1); row.anchorMax = Vector2.one; row.pivot = new Vector2(0, 1);
            row.offsetMin = new Vector2(Inside, -RowTop - Row); row.offsetMax = new Vector2(-Right, -RowTop);
            var tag = Picture("BOSS", row, PlateSprite, UITheme.Coral, 0, 2).rectTransform;
            tag.anchorMin = tag.anchorMax = tag.pivot = new Vector2(0, .5f); tag.sizeDelta = new Vector2(TagWidth, 22); tag.anchoredPosition = Vector2.zero;
            var tagText = Words("Text", tag, UITheme.Display, UITheme.Label, 16, Color.white, TextAlignmentOptions.Center);
            Stretch(tagText.rectTransform, 0); tagText.characterSpacing = 4; tagText.text = "BOSS";
            nameText = Words("Name", row, UITheme.Display, UITheme.Label, 24, Color.white, TextAlignmentOptions.MidlineLeft);
            LeftOfRow(nameText.rectTransform, TagWidth + 10, NameMax); nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.text = "거대한 오류 코드"; // as the entrance's warning calls it (DefenseBossWarning)
            kindText = Words("Kind", row, UITheme.Bold, null, 18, KindColor, TextAlignmentOptions.MidlineLeft);
            LeftOfRow(kindText.rectTransform, 0, 140);
            hpText = Words("Health", row, UITheme.Display, UITheme.Label, 24, Color.white, TextAlignmentOptions.MidlineRight);
            hpRect = hpText.rectTransform; hpRect.anchorMin = new Vector2(1, 0); hpRect.anchorMax = Vector2.one; hpRect.pivot = new Vector2(1, .5f);
            hpRect.sizeDelta = new Vector2(180, 0); hpRect.anchoredPosition = Vector2.zero;

            // The white the whole plate flashes, and its fall's 격파!.
            flash = Picture("Flash", plate, PlateSprite, Color.clear, 0);
            stampText = Words("Defeated", plate, UITheme.Display, UITheme.Banner, 40, UITheme.Sunny, TextAlignmentOptions.Center);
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

            root.gameObject.SetActive(false);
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

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim != shownSim) { shownSim = sim; Hide(); } // a wave started over, another stage: that boss did not leave, it is gone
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
            hpTail = "<size=70%><color=#AEB8CC> / " + Mathf.CeilToInt(maxHealth - .001f) + "</color></size>";
            var definition = battle.EnemyAt(e.DefinitionIndex);
            ShowIcon(definition ? definition.icon : null);
            kindText.text = definition ? definition.displayName : "";
            kindText.rectTransform.anchoredPosition = new Vector2(TagWidth + 10 + Mathf.Min(NameMax, nameText.GetPreferredValues(nameText.text).x) + 8, 0);
            stampText.gameObject.SetActive(false); dropText.gameObject.SetActive(false);
        }
        // The icons are whole bodies in a square (Defense/UI/EnemyIcons): a little closer in for a portrait; the old
        // camera-padded pictures cropped as WaveView crops them; fitted to the frame at their own aspect.
        void ShowIcon(Texture picture)
        {
            icon.texture = picture; icon.enabled = picture;
            if (!picture) return;
            icon.uvRect = picture.name == "EnemyTemp" ? new Rect(.32f, .25f, .36f, .52f) : picture.name == "EnemyPortrait" ? new Rect(.18f, .12f, .64f, .76f) : new Rect(.08f, .16f, .84f, .84f);
            float aspect = picture.width * icon.uvRect.width / (picture.height * icon.uvRect.height), box = Height - 12;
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
            stampText.gameObject.SetActive(true); stampText.alpha = 0;
        }
        void Leave() { phase = Phase.Leaving; since = 0; }
        void Hide()
        {
            phase = Phase.Hidden; since = 0; boss = null;
            if (root) root.gameObject.SetActive(false);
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
            if (now >= chipUntil) chip = Mathf.MoveTowards(chip, ratio, dt * (ChipDrainMin + (chip - ratio) * ChipDrainRate));
            low = Mathf.MoveTowards(low, phase == Phase.Up && ratio < LowShare ? 1 : 0, dt / .4f);
            lowClock += dt * LowHz * (1 + Mathf.Clamp01(1 - ratio / LowShare));
            float beat = low * (.5f + .5f * Mathf.Sin(lowClock * 2 * Mathf.PI));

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
            root.anchoredPosition = new Vector2(Noise(.37f) * shake, lift + recoil + Noise(17.3f) * shake);
            root.localRotation = Quaternion.Euler(0, 0, Noise(41.9f) * shake * ShakeTilt);
            root.localScale = new Vector3(wide, tall, 1);
            group.alpha = alpha;

            // The bar: swept up from empty on the way in, then the fill, the yellow chunk over it, the white of the last hit.
            float sweep = phase == Phase.Up ? EaseOut(Mathf.Clamp01((t - SweepAt) / SweepSeconds)) : 1;
            float shownFill = Mathf.Min(ratio, sweep), shownChip = Mathf.Max(shownFill, Mathf.Min(chip, sweep));
            Span(fillBar, 0, shownFill); Span(chipBar, 0, shownChip);
            Span(sliceBar, shownFill, Mathf.Max(shownFill, Mathf.Min(sliceFrom, sweep)));
            sliceImage.color = new Color(1, 1, 1, sliceLeft * sliceLeft);
            bool edged = edgeLeft > 0 && shownFill > 0;
            if (edge.gameObject.activeSelf != edged) edge.gameObject.SetActive(edged);
            if (edged)
            {
                edge.anchorMin = new Vector2(shownFill, 0); edge.anchorMax = new Vector2(shownFill, 1);
                edge.sizeDelta = new Vector2(edgeSize * (.6f + .4f * edgeLeft), 16); edgeImage.color = new Color(1, 1, 1, edgeLeft);
            }
            float pass = phase == Phase.Up ? (t - ShineAt) / ShineSeconds : -1;
            bool shining = pass > 0 && pass < 1;
            if (shine.gameObject.activeSelf != shining) shine.gameObject.SetActive(shining);
            if (shining) shine.anchorMin = shine.anchorMax = new Vector2(Mathf.Lerp(-.08f, 1.08f, pass), .5f);

            // Colours: the low pulse, the hit's white.
            var rimColor = Color.Lerp(UITheme.Coral, LowRimColor, beat);
            rim.color = brackets.color = portraitRim.color = rimColor;
            glow.color = portraitGlow.color = Color.Lerp(GlowColor, LowGlowColor, beat);
            fillImage.color = Color.Lerp(Color.Lerp(FillColor, LowFillColor, beat), Color.white, edgeLeft * .3f);
            flash.color = new Color(1, 1, 1, blink);

            // The health number counts up with the sweep, pops yellow on a hit.
            int hp = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(lastHealth, sweep * maxHealth) - .001f));
            if (hp != shownHp) { shownHp = hp; hpText.text = hp + hpTail; }
            hpText.color = Color.Lerp(Color.Lerp(Color.white, LowTextColor, beat), UITheme.Sunny, pop);
            hpRect.localScale = Vector3.one * (1 + PopScale * pop * pop);

            // The portrait pops in, punches on a hit (a red flash on the icon), greys on the fall.
            float appear = phase == Phase.Up ? BackOut(Mathf.Clamp01((t - PortraitAt) / PortraitSeconds)) : 1;
            portrait.localScale = Vector3.one * (appear * (1 + punch));
            portrait.localRotation = Quaternion.Euler(0, 0, -punch * PunchTilt);
            icon.color = phase == Phase.Falling ? DeadColor : Color.Lerp(Color.white, HurtColor, edgeLeft * .85f);

            // The damage hangs under the fill's end, falls and fades; its fall's own word is 격파!.
            float rest = now - dropLast;
            bool dropping = phase == Phase.Up && rest < DropSeconds;
            if (dropText.gameObject.activeSelf != dropping) dropText.gameObject.SetActive(dropping);
            if (dropping)
            {
                float fall = EaseOut(Mathf.Clamp01((now - dropBorn) / DropSeconds));
                shownDropX = Mathf.Lerp(shownDropX, dropX, 1 - Mathf.Exp(-14 * dt));
                dropRect.anchorMin = dropRect.anchorMax = new Vector2(shownDropX, 0);
                dropRect.anchoredPosition = new Vector2(0, -2 - DropFall * fall);
                dropText.alpha = Mathf.Clamp01((DropSeconds - rest) / (DropSeconds * .45f));
                dropRect.localScale = Vector3.one * (1 + .45f * (1 - Mathf.Clamp01(rest / .12f)));
            }
            if (phase == Phase.Falling)
            {
                stampRect.localScale = Vector3.one * Mathf.LerpUnclamped(2.4f, 1, BackOut(Mathf.Clamp01(t / .25f)));
                stampText.alpha = Mathf.Clamp01(t / .08f);
            }
            if (phase == Phase.Falling && t >= FallSeconds || phase == Phase.Leaving && t >= LeaveSeconds) Hide();
        }

        // Under the goal bar, which grows down when a long goal wraps (TargetController.Drop, as the next-wave panel keeps below it).
        void KeepBelowGoal()
        {
            if (!goal || !root.gameObject.activeSelf) return;
            float drop = Mathf.Round(goal.Drop(keptBelow, lowered)); // whole units: the bar's breathing scale (TargetView) moves its edge a fraction
            if (drop == lowered) return;
            lowered = drop; holder.anchoredPosition = home + Vector2.down * drop;
        }

        float Noise(float seed) => Mathf.PerlinNoise(seed, shakeClock) * 2 - 1;
        static float BackOut(float k) { const float c = 1.70158f; k -= 1; return 1 + (c + 1) * k * k * k + c * k * k; }
        static float EaseOut(float k) => 1 - (1 - k) * (1 - k) * (1 - k);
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

        // The shapes, made once, white (Image.color colours them), Texels a canvas unit so they stay sharp at 2560x1440.
        const int Texels = 2;
        static Sprite plateSprite, glowSprite, bracketSprite, shadeSprite, glossSprite, softSprite;
        // A square with Cut off each corner, sliced Corner in from each side.
        static Sprite PlateSprite => plateSprite ? plateSprite : plateSprite = Shape("Boss plate", 32, 0, Corner, (p, half) => .5f - Distance(p, half) * Texels);
        // Its glow, GlowSpread round it (drawn that much bigger than what it glows round).
        static Sprite GlowSprite => glowSprite ? glowSprite : glowSprite = Shape("Boss plate glow", 64, GlowSpread, GlowSpread + Corner, (p, half) =>
        {
            float d = Distance(p, half);
            return d <= 0 ? 1 : Mathf.Pow(Mathf.Clamp01(1 - d / GlowSpread), 2.2f);
        });
        // A short stroke off each cut corner, as the goal panel's bracket marks (drawn BracketPad bigger than the plate).
        static Sprite BracketSprite => bracketSprite ? bracketSprite : bracketSprite = Shape("Boss plate brackets", 48, BracketPad, BracketPad + Corner, (p, half) =>
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
            float off = (x + y - (2 * half - Cut)) * .7071f, along = Mathf.Abs(x - y) * .7071f; // out from the cut's line, along it from its middle
            return Mathf.Clamp01((1.1f - Mathf.Abs(off - 4.5f)) * Texels) * Mathf.Clamp01((Cut * .45f - along) * Texels);
        });
        // The fill's shading, bottom to top: a darker under edge, then lighter toward the top.
        static Sprite ShadeSprite => shadeSprite ? shadeSprite : shadeSprite = Strip("Boss bar shade", v =>
        {
            float b = v < .16f ? .58f : Mathf.Lerp(.78f, 1, (v - .16f) / .84f);
            return new Color(b, b, b, 1);
        });
        // Its shine: clear below, white toward the top.
        static Sprite GlossSprite => glossSprite ? glossSprite : glossSprite = Strip("Boss bar shine", v => new Color(1, 1, 1, Mathf.SmoothStep(0, 1, v)));
        // A soft round light: behind the portrait's icon, on the fill's end, the entrance's shine.
        static Sprite SoftSprite => softSprite ? softSprite : softSprite = Shape("Boss soft light", 32, 0, 0, (p, half) =>
        {
            float r = Mathf.Clamp01(p.magnitude / half);
            return (1 - r) * (1 - r);
        });

        // size: the square's side in canvas units; pad: room round the shape (half: the shape's half side); border: the slicing.
        static Sprite Shape(string name, float size, float pad, float border, System.Func<Vector2, float, float> alpha)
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
            texture.SetPixels32(pixels); texture.Apply(false, true);
            float b = border * Texels;
            return Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100 * Texels, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
        // A vertical strip, bottom (v 0) to top (v 1), stretched across what it fills.
        static Sprite Strip(string name, System.Func<float, Color> shade)
        {
            const int n = 32;
            var texture = new Texture2D(2, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[2 * n];
            for (int y = 0; y < n; y++) pixels[2 * y] = pixels[2 * y + 1] = shade((y + .5f) / n);
            texture.SetPixels(pixels); texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, 2, n), new Vector2(.5f, .5f), 100);
        }
        // Signed distance (canvas units, negative inside) from p to a square of half side `half` with Cut off each corner.
        static float Distance(Vector2 p, float half)
        {
            float qx = Mathf.Abs(p.x) - half, qy = Mathf.Abs(p.y) - half;
            float box = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0);
            return Mathf.Max(box, (Mathf.Abs(p.x) + Mathf.Abs(p.y) - (2 * half - Cut)) * .7071f);
        }
    }
}
