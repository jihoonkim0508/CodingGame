using System;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The result's view (UI/Modules/ResultUI.prefab): the banner across the screen (its own canvas, over the whole HUD), and
    // the full-screen shade with the result card: title, the stage's stars, the rewarded blocks as they look in the editor,
    // the reward text, the debrief's tip under that window, the claim button across the card's bottom bar (on a won wave's
    // result sharing it with 이 웨이브 다시하기, half and half) and, on a defeat that can go back one wave, a small 스테이지
    // 처음부터 under the card; beside the card a small window with the record, kills and leaks. (디버's corner beside the
    // card is the GuideUI module.) It shows what its controller gives it and raises the buttons' clicks and each
    // earned star's landing; layout, colours, fonts and sprites are the prefab's. The banner, the panel's fade, the stars'
    // spin and the blocks' pop run by the time the result began (GameClock, so they wait behind the Esc menu); the card's
    // move under a tutorial line, its height (grown to its list) and the list's top and bottom room are offsets from the prefab.
    public sealed class ResultView : MonoBehaviour
    {
        [SerializeField, Tooltip("The full-screen shade with the card")] GameObject panel;
        [SerializeField, Tooltip("On the panel: it fades in under the banner")] CanvasGroup fade;
        [SerializeField] RectTransform card;
        [SerializeField] TMP_Text title, items, claimLabel;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Button claim, restart;
        [SerializeField, Tooltip("이 웨이브 다시하기 right of the claim button in the card's bottom bar on a won wave's result; empty: a copy of the claim button, made at run time")] Button replay;
        [SerializeField, Tooltip("The tutorial's reward focus (Battle.RewardPanel): from the card's top to just under the reward text")] RectTransform focus;
        [SerializeField] TextMeshProUGUI banner;
        [SerializeField] CanvasGroup bannerGroup;
        [SerializeField] Color bannerWon = new Color(.88f, .96f, 1), bannerLost = new Color(1, .35f, .35f);
        [SerializeField] RectTransform starRow;
        [SerializeField] List<TextMeshProUGUI> stars = new List<TextMeshProUGUI>();
        [SerializeField] RectTransform debriefRoot;
        [SerializeField] TextMeshProUGUI debriefHeadline;
        [SerializeField, Tooltip("The small window beside the card (2026-12-03): the record and the core on a stage clear, kills and leaks; grows to its text")] RectTransform statsWindow;
        [SerializeField] TMP_Text statsText;
        [SerializeField, Tooltip("Room between a tutorial line at the top and the card")] float cardLineGap = 12;
        [SerializeField, Tooltip("The card grows to show its whole list, up to this height; past it the list scrolls")] float cardMaxHeight = 640;
        [SerializeField, Tooltip("The tutorial focus ends this far under the reward text")] float focusMargin = 24;

        public event Action Claimed, Restarted, Replayed;
        public event Action<int> StarRang; // the n-th earned star landed (1 to 3)
        public event Action CoinRang; // after the stars
        public bool Shown => panel && panel.activeInHierarchy;
        public float Fade => fade ? fade.alpha : 1;
        public Vector2 CardOffset => card && ready ? card.anchoredPosition - cardRest : Vector2.zero;

        // The banner, the panel fading in under it, then the rewarded blocks popping out in turn; the panel waits until the
        // banner has nearly faded, so TIME UP/CLEAR never sits on top of the reward text.
        const float BannerSeconds = 1.4f, PanelFadeFrom = 1.3f, BlocksFrom = 1.6f, BlockStagger = .15f, BlockPop = .3f;
        // The stars land left, right, then the middle one (2 stars: left and right, the middle stays empty).
        static readonly int[] StarTurn = { 0, 2, 1 };
        const string NoText = " ";
        const float StarsFrom = 1.7f, StarStagger = .4f, StarPop = .5f, StarRowHeight = 110;
        // The scroll area reaches up to the title band and the list starts ListTop under its top: the area cuts what goes
        // past its edge, and the stars popping to 1.4x lost their tops on it while they sat right under it.
        const float ListTop = 36, RewardTop = 14, RewardInset = 6, CardShiftSpeed = 1600;
        // 시안 (블록 외곽선 보상창): the look the user picks stays.
        const CommandBlockShape.OutlineLook RewardOutline = CommandBlockShape.OutlineLook.Dark;

        // 시안 (보상 창, 2026-12-04; the user: '보상창 이상해 위에 너무 많은 공간에 비어 이 부분 수정해줘 그리고 코드가 어두운 거 같아'):
        // a lone while True sat low at the left of the dark inner window, ListTop + RewardTop (50) under the list's top (the
        // room the stars' 1.4x pop needs, not the blocks' 1.15x), with a dark edge (RewardOutline) on the dark window. The looks
        // are made here at run time; Look picks one (ScreenTour.RunRewardLooks shoots them all) and DefaultLook is the user's
        // pick. Every look but Current lays the rewards out alike (LayRewards): Pad above, under and beside them, rows
        // centred on the window and evened out (six come 3 + 3), the robots' row(s) before the blocks', each picture in a slot
        // that pops, the room for its 1.15x pop (and a glow or badge) kept inside that padding, the list as tall as all that
        // (Settle grows the card to it), and the blocks as bright as in the editor (Brighten).
        // 시안0 현재: as before. 시안1 정돈: just that, the blocks with a light edge. 시안2 타일: a heading over each kind (새 로봇,
        // 획득한 블록) between two thin rules, each reward on a pale rounded tile. 시안3 밝은 창: the inner window pale sky, so
        // the blocks' colours stand out on it (ink text, no edge on the blocks). 시안4 강조: the rewards a quarter larger on a
        // soft gold glow, a NEW badge on each block not unlocked before. The 이 웨이브 다시하기 button and the tip line are the same in every look.
        public enum RewardLook { Current, Tidy, Tiles, LightWindow, Spotlight }
        public const RewardLook DefaultLook = RewardLook.Tidy; // the user picked 시안1 정돈 (2026-12-04: '보상창은 시안 1로 진행')
        public static RewardLook Look = DefaultLook;
        // Back to the default with every Play (domain reload is off): a tour stopped halfway leaves no look behind.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetLook() => Look = DefaultLook;
        readonly struct Style
        {
            public readonly CommandBlockShape.OutlineLook outline; public readonly bool tiles, light, glow; public readonly float scale, gap, rowGap;
            public Style(CommandBlockShape.OutlineLook outline, bool tiles, bool light, bool glow, float scale, float gap, float rowGap)
            { this.outline = outline; this.tiles = tiles; this.light = light; this.glow = glow; this.scale = scale; this.gap = gap; this.rowGap = rowGap; }
        }
        static Style StyleOf(RewardLook look) => look switch
        {
            RewardLook.Tiles => new Style(CommandBlockShape.OutlineLook.None, true, false, false, 1, 14, 14),
            RewardLook.LightWindow => new Style(CommandBlockShape.OutlineLook.None, false, true, false, 1, 24, 16),
            RewardLook.Spotlight => new Style(CommandBlockShape.OutlineLook.Light, false, false, true, 1.25f, 34, 28),
            _ => new Style(CommandBlockShape.OutlineLook.Light, false, false, false, 1, 28, 24), // 시안1: 28 side by side, rows 24 apart (were 24, 16)
        };
        // Room (2026-12-04, '보상 창 너무 다닥다닥 붙어있어. 조금 키워서 줄 간격 조금 더 늘려.'): the card 824 wide (was 760);
        // the window 16 under the title band's line (was 4; its top 86 under the card's, was 74), the tip 16 under the window
        // (was 6) and 12 over the bottom bar's line (was 2; its middle 100.5 over the card's bottom, was 90.5), its lines
        // 0.2 em further apart (lineSpacing 20, was 0), all the prefab's; in the window Pad 26 round the rewards (was 20;
        // 시안4's glow and NEW badge keep their own, larger), SectionGap 32 between the robots' row and the blocks' (was 22),
        // TextGap 16 between the pictures and a reward's line (was 12), and 시안1's rows (StyleOf). The card grows to all that
        // (Settle), up to the prefab's cardMaxHeight 700 (was 640); 디버's corner (GuideUI) stays 28 left of it.
        // PopOver: how far past its edge a picture reaches at the pop's 1.15x, per unit of its size. StarPad: the stars' 1.4x
        // ((1.4 x 120 - 110) / 2 = 29 over their row).
        const float Pad = 26, SectionGap = 32, TextGap = 16, PopOver = .075f, StarPad = 30;
        const float TilePadX = 18, TilePadY = 12, TileMinWidth = 120, TileMinHeight = 64;
        const float HeadHeight = 24, HeadGap = 10, HeadSize = 18, HeadRule = 110, HeadRuleGap = 12;
        const float GlowSpread = 24, BadgeWidth = 52, BadgeHeight = 24, BadgeInset = 22;
        static readonly Color TileColor = new Color(.8f, .91f, 1f, .2f), HeadColor = new Color(.69f, .88f, 1f), RuleColor = new Color(.34f, .72f, 1f, .5f),
            LightWindowColor = new Color(.93f, .97f, 1f), LightEmptyStar = new Color(.74f, .81f, .89f), GlowColor = new Color(1f, .84f, .38f, .5f);
        sealed class Slot { public RectTransform root, picture, badge, unlock; public Image tile, glow; public TMP_Text count; public Vector2 size; }
        readonly Dictionary<BlockKind, Slot> blockSlots = new Dictionary<BlockKind, Slot>();
        readonly Dictionary<RobotRole, Slot> robotSlots = new Dictionary<RobotRole, Slot>();
        readonly List<(RectTransform root, TMP_Text text, RectTransform left, RectTransform right)> headings = new List<(RectTransform, TMP_Text, RectTransform, RectTransform)>();
        RewardLook shownLook; bool lookApplied;
        LayoutElement listHeight;
        Image frame; Sprite frameSprite; Color frameColor, itemsColor; Image.Type frameType; float framePixels; HorizontalAlignmentOptions itemsAlignment;

        const float TipFitSize = 24, NoTipGap = 16;
        float shownAt = -100, cardShift, cardHeight, scrollBottom, tipY, tipSize; int starsEarned, starsRung, starsChimed;
        Vector2 cardRest; Vector4 margin;
        // The claim button's place in the prefab: the card's bottom bar. barSplit: how it was last laid (-1 not yet, 0 the
        // claim alone, 1 the claim and 이 웨이브 다시하기 side by side).
        Vector2 barAnchorMin, barAnchorMax, barOffsetMin, barOffsetMax; int barSplit = -1;
        RectTransform rewardBlocks;
        readonly List<RectTransform> popping = new List<RectTransform>();
        readonly Dictionary<BlockKind, (RectTransform copy, TextMeshProUGUI count)> blocksShown = new Dictionary<BlockKind, (RectTransform, TextMeshProUGUI)>();
        readonly Dictionary<RobotRole, (RectTransform copy, TMP_Text count)> robotsShown = new Dictionary<RobotRole, (RectTransform, TMP_Text)>();
        static readonly Vector3[] corners = new Vector3[4];
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (claim) claim.onClick.AddListener(() => Claimed?.Invoke());
            if (restart) restart.onClick.AddListener(() => Restarted?.Invoke());
            if (claim)
            {
                var bar = (RectTransform)claim.transform;
                barAnchorMin = bar.anchorMin; barAnchorMax = bar.anchorMax; barOffsetMin = bar.offsetMin; barOffsetMax = bar.offsetMax;
            }
            if (!replay && claim) replay = MakeReplay();
            if (replay) replay.onClick.AddListener(() => Replayed?.Invoke());
            if (card) { cardRest = card.anchoredPosition; cardHeight = card.sizeDelta.y; }
            if (items)
            {
                margin = items.margin; itemsColor = items.color; itemsAlignment = items.horizontalAlignment;
                // The list as tall as LayRewards makes it; -1 (ignored): the text's own height, as before. Its blank line took
                // ~28 more under the pictures.
                if (!items.TryGetComponent(out listHeight)) { listHeight = items.gameObject.AddComponent<LayoutElement>(); listHeight.preferredHeight = -1; }
            }
            if (scroll) scrollBottom = ((RectTransform)scroll.transform).offsetMin.y;
            if (scroll && scroll.TryGetComponent(out frame)) { frameSprite = frame.sprite; frameColor = frame.color; frameType = frame.type; framePixels = frame.pixelsPerUnitMultiplier; }
            if (debriefRoot) tipY = debriefRoot.anchoredPosition.y;
            if (debriefHeadline) tipSize = debriefHeadline.fontSize;
        }

        public void Show(bool shown) { if (panel && panel.activeSelf != shown) { panel.SetActive(shown); posed = false; } }
        // A new result: the banner's words over the screen, and the clock its animations run by.
        public void Begin(string bannerText, bool lost)
        {
            Ready();
            if (banner) { banner.color = lost ? bannerLost : bannerWon; banner.text = bannerText.Replace("  /  ", "  "); }
            shownAt = GameClock.Now; posed = false; // GameClock stands still behind the Esc menu
        }
        // No result up: a restart right after the result clears its banner too, not only after BannerSeconds.
        public void End() { if (shownAt != -100) { shownAt = -100; posed = false; } }

        // The claim button in the card's bottom bar (alone, or its left half when ShowReplay shows 이 웨이브 다시하기); split adds
        // the small 스테이지 처음부터 under the card (the prefab's place), a defeat's, never with the replay (a won wave's).
        public void ShowClaim(bool interactable, string label, bool split)
        {
            Ready();
            if (claim) claim.interactable = interactable;
            if (claimLabel) claimLabel.text = label;
            if (restart) restart.gameObject.SetActive(split);
        }
        // 이 웨이브 다시하기: on a won wave's result the battle can play again from the wave's start (the controller asks
        // DefenseBattle.CanReplayWave). It shares the card's bottom bar with the claim button (2026-12-04, '보상창 이렇게 바꿔줘',
        // drawn as two buttons side by side in the bar): the claim on the left, the replay on the right, each half the bar less
        // half of BarGap. Hidden on every other result (a defeat, a stage clear, a lesson's result, 1-1 and 1-3, and since
        // 2026-12-04's '보상창에서 이 웨이브 다시하기는 코어가 깎였을때만 나오게 해줘' a wave won with the core untouched, and
        // '1-1에도 보상창 이 웨이브 다시하기 없애줘' 1-1 with the lessons off too), where the
        // claim spans the whole bar as the prefab has it, and where the tutorial points at it (1-2, 1-4, 1-5).
        public void ShowReplay(bool shown)
        {
            Ready();
            shown = shown && replay;
            if (replay) replay.gameObject.SetActive(shown);
            LayBar(shown);
        }
        void LayBar(bool split)
        {
            if (!claim || barSplit == (split ? 1 : 0)) return;
            barSplit = split ? 1 : 0;
            var left = (RectTransform)claim.transform;
            left.anchorMin = barAnchorMin; left.anchorMax = barAnchorMax; left.offsetMin = barOffsetMin; left.offsetMax = barOffsetMax;
            if (!split) return;
            // The bar's middle as an anchor and an offset (halfway between its edges' own), so each half follows the card's
            // width as the bar does: the prefab's bar is 48 in from each side of the 824 card, two buttons 351.25 x 40, 25.5 apart.
            float anchor = (barAnchorMin.x + barAnchorMax.x) * .5f, offset = (barOffsetMin.x + barOffsetMax.x) * .5f;
            left.anchorMax = new Vector2(anchor, barAnchorMax.y); left.offsetMax = new Vector2(offset - BarGap * .5f, barOffsetMax.y);
            var right = (RectTransform)replay.transform;
            right.anchorMin = new Vector2(anchor, barAnchorMin.y); right.anchorMax = barAnchorMax;
            right.offsetMin = new Vector2(offset + BarGap * .5f, barOffsetMin.y); right.offsetMax = barOffsetMax;
        }
        // The gap between the claim and the replay in the bar (each swells 1.05x under the mouse, ~8 into it): as wide as the
        // room between a button and the bar's side, by what is drawn (2026-12-04, '이 부분 버튼부분이 조금 안 맞아. 정렬 맞춰'):
        // the bar's inner side is 20.9 in from the card's edge (SkyResultPanel, sprite px 46 at 2.2), the button's 48, its
        // drawn edge 1.6 further in (SkyClaimButton's 13 clear px at 8), so 28.7 at each side, and 25.5 + 2 x 1.6 between them.
        const float BarGap = 25.5f;
        // The button made from the claim button (its sprite, fill, colours, font, size and press), so the two in the bar look
        // alike; right after it among the card's children. It moves and fades with the card.
        Button MakeReplay()
        {
            var made = Instantiate(claim, claim.transform.parent);
            made.name = "ReplayWave";
            made.onClick = new Button.ButtonClickedEvent(); // none of the claim's
            made.transform.SetSiblingIndex(claim.transform.GetSiblingIndex() + 1);
            made.gameObject.SetActive(false);
            var label = made.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = "이 웨이브 다시하기";
            return made;
        }
        // Never empty (a space instead): an empty text has no height at all (its margins do not count), and the reward pictures' room at its
        // top and the debrief at its bottom went with it (a reward of pictures only showed no debrief).
        public void ShowTexts(string heading, string text) { if (title) title.text = heading; if (items) items.text = string.IsNullOrEmpty(text) ? NoText : text; }

        // The rewarded robots as their cards in the deck (the card's own count shows how many) and the rewarded blocks as they
        // look in the editor (planner: an image, not a name), in rows above the reward text; a picture is made the first
        // time it is a reward and kept for the next (per look). owned: a block the player has already (시안4 gives the others
        // a NEW badge); null: none owned.
        public void ShowBlocks(IReadOnlyList<(BlockKind kind, RectTransform source, int count)> blocks, IReadOnlyList<(RobotRole role, RectTransform card, TMP_Text label, Vector2 size, int count)> robots = null,
            Func<BlockKind, bool> owned = null)
        {
            Ready();
            if (!items) return;
            ApplyLook(); posed = false;
            // A reward with no picture (its name only) sits Pad from the window's top and bottom too in the looks after 시안0.
            items.margin = Look == RewardLook.Current ? new Vector4(margin.x, ListTop + 8, margin.z, 12) : new Vector4(margin.x, Pad, margin.z, Pad);
            if (listHeight) listHeight.preferredHeight = -1;
            if (rewardBlocks) foreach (Transform child in rewardBlocks) child.gameObject.SetActive(false);
            popping.Clear();
            blocks ??= Array.Empty<(BlockKind, RectTransform, int)>(); robots ??= Array.Empty<(RobotRole, RectTransform, TMP_Text, Vector2, int)>();
            if (blocks.Count == 0 && robots.Count == 0) return;
            // The list shown while its pictures are measured. Settle hides it after a result with nothing in it (a wave with no
            // reward, a defeat), and under a hidden list no layout runs: every block measured as its minimum (a value 36 px, a
            // line 100) and was drawn squeezed in a pile with its words and slots spilling out (2-2's rewards after 2-1's empty
            // result, 2026-12-04). Settle shows or hides it again for this result.
            if (scroll) scroll.gameObject.SetActive(true);
            if (!rewardBlocks)
            {
                rewardBlocks = new GameObject("Reward blocks", typeof(RectTransform)).GetComponent<RectTransform>();
                rewardBlocks.SetParent(items.transform, false);
                rewardBlocks.anchorMin = rewardBlocks.anchorMax = rewardBlocks.pivot = new Vector2(0, 1);
            }
            if (Look != RewardLook.Current) { rewardBlocks.anchoredPosition = Vector2.zero; LayRewards(blocks, robots, owned); return; }
            // RewardTop clear of the list's top edge, which clipped the blocks as they popped to 1.15x (play feedback 4).
            rewardBlocks.anchoredPosition = new Vector2(RewardInset, -ListTop - RewardTop);
            float x = 0, y = 0, rowHeight = 0, width = items.rectTransform.rect.width - 2 * RewardInset;
            foreach (var (role, card, label, size, n) in robots)
            {
                if (!robotsShown.TryGetValue(role, out var made))
                {
                    var newCopy = DefenseViews.GraphicCopy(card, rewardBlocks);
                    robotsShown[role] = made = (newCopy, newCopy.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => label && t.name == label.name));
                }
                made.copy.gameObject.SetActive(true);
                if (made.count) made.count.text = n.ToString();
                float w = size.x, h = size.y;
                if (x > 0 && x + w + 60 > width) { x = 0; y += rowHeight + 12; rowHeight = 0; }
                made.copy.anchorMin = made.copy.anchorMax = new Vector2(0, 1); made.copy.pivot = new Vector2(.5f, .5f); made.copy.sizeDelta = new Vector2(w, h); made.copy.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
                x += w + 60; rowHeight = Mathf.Max(rowHeight, h);
                popping.Add(made.copy); popping.Add(null); // a card carries its own count
            }
            foreach (var (kind, source, n) in blocks)
            {
                if (!blocksShown.TryGetValue(kind, out var made))
                {
                    var newCount = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                    newCount.rectTransform.SetParent(rewardBlocks, false); newCount.rectTransform.anchorMin = newCount.rectTransform.anchorMax = new Vector2(0, 1); newCount.rectTransform.pivot = new Vector2(.5f, .5f);
                    newCount.font = items.font; newCount.fontSize = 26; newCount.alignment = TextAlignmentOptions.MidlineLeft; newCount.raycastTarget = false;
                    newCount.color = new Color(.81f, .87f, .91f);
                    blocksShown[kind] = made = (DefenseViews.GraphicCopy(source, rewardBlocks), newCount);
                    // An edge on the block itself (not its slot wells): a while True was the panel's own blue.
                    foreach (var block in made.copy.GetComponentsInChildren<CommandBlockView>(true))
                        if (block.TryGetComponent<CommandBlockShape>(out var shape)) shape.Outline = RewardOutline;
                }
                var copy = made.copy;
                copy.gameObject.SetActive(true);
                var preview = copy.GetComponentInChildren<CommandBlockView>();
                LayoutRebuilder.ForceRebuildLayoutImmediate(preview.Rect);
                float w = preview.preferredWidth, h = preview.preferredHeight;
                if (x > 0 && x + w + 60 > width) { x = 0; y += rowHeight + 12; rowHeight = 0; }
                // Centred pivots, so the pop grows from the middle.
                copy.anchorMin = copy.anchorMax = new Vector2(0, 1); copy.pivot = new Vector2(.5f, .5f); copy.sizeDelta = new Vector2(w, h); copy.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(preview.Rect);
                var count = made.count; count.gameObject.SetActive(true);
                count.rectTransform.anchoredPosition = new Vector2(x + w + 30, -y - h * .5f); count.rectTransform.sizeDelta = new Vector2(48, h);
                count.text = ""; // a block is unlimited once handed out (DefenseSimulation.Available): no count beside it
                x += w + 60; rowHeight = Mathf.Max(rowHeight, h);
                popping.Add(copy); popping.Add(count.rectTransform);
            }
            // No reward text: the debrief follows the pictures at its own gap (the text's 16 more pushed a card out of the list).
            items.margin = new Vector4(margin.x, ListTop + RewardTop + y + rowHeight + (items.text == NoText ? 0 : 16), margin.z, 12);
        }

        // Three large stars in the reward text's top room (a stage clear has no reward blocks there), gold when earned. In the
        // looks after 시안0, as much room under them as above, just what their 1.4x spin needs (StarPad), centred on the window.
        public void ShowStars(bool show, int earned, Color earnedColor, Color emptyColor)
        {
            Ready(); posed = false;
            if (starRow) starRow.gameObject.SetActive(show);
            if (!show || !starRow) return;
            ApplyLook();
            if (StyleOf(Look).light) emptyColor = LightEmptyStar; // the paper colour was lost on the pale window
            starsEarned = earned; starsRung = starsChimed = 0;
            for (int i = 0; i < stars.Count; i++)
            {
                stars[i].color = StarTurn[i] < earned ? earnedColor : emptyColor;
                stars[i].rectTransform.localScale = Vector3.zero;
            }
            if (Look == RewardLook.Current)
            {
                starRow.anchoredPosition = new Vector2(0, -ListTop);
                if (items) { var m = items.margin; m.y = ListTop + StarRowHeight + 8; items.margin = m; }
                return;
            }
            starRow.anchoredPosition = new Vector2(FrameShift, -StarPad);
            if (items) { var m = items.margin; m.y = StarPad + StarRowHeight; m.w = 0; items.margin = m; }
            if (listHeight && items && items.text == NoText) listHeight.preferredHeight = 2 * StarPad + StarRowHeight;
        }

        // The look's window and text, the first time a result shows in it. The pictures made in another look go: each look
        // makes its own, so 시안0 is exactly as before.
        void ApplyLook()
        {
            if (lookApplied && shownLook == Look) return;
            lookApplied = true; shownLook = Look;
            if (rewardBlocks) { rewardBlocks.gameObject.SetActive(false); Destroy(rewardBlocks.gameObject); rewardBlocks = null; }
            blocksShown.Clear(); robotsShown.Clear(); blockSlots.Clear(); robotSlots.Clear(); headings.Clear();
            var style = StyleOf(Look);
            if (frame)
            {
                frame.sprite = style.light ? UITheme.Fill : frameSprite; frame.type = style.light ? Image.Type.Sliced : frameType;
                frame.pixelsPerUnitMultiplier = style.light ? 1 : framePixels; frame.color = style.light ? LightWindowColor : frameColor;
            }
            if (!items) return;
            items.color = style.light ? UITheme.Ink : itemsColor;
            items.horizontalAlignment = Look == RewardLook.Current ? itemsAlignment : HorizontalAlignmentOptions.Center;
        }
        // The window's middle against the list's: the viewport stands 6 in on the left and 20 on the right (the scroll bar's room).
        float FrameShift => scroll && scroll.viewport ? (-scroll.viewport.offsetMax.x - scroll.viewport.offsetMin.x) * .5f : 0;

        // The looks after 시안0: robots, then blocks, each in its slot; see RewardLook.
        void LayRewards(IReadOnlyList<(BlockKind kind, RectTransform source, int count)> blocks, IReadOnlyList<(RobotRole role, RectTransform card, TMP_Text label, Vector2 size, int count)> robots,
            Func<BlockKind, bool> owned)
        {
            var style = StyleOf(Look);
            var robotRow = new List<Slot>(); var blockRow = new List<Slot>();
            foreach (var (role, card, label, size, n) in robots)
            {
                if (!robotSlots.TryGetValue(role, out var slot))
                {
                    var copy = DefenseViews.GraphicCopy(card, rewardBlocks);
                    robotSlots[role] = slot = NewSlot(copy, style);
                    slot.count = copy.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => label && t.name == label.name);
                    // A light edge as the blocks' (2026-12-05, '보상창에서 로봇얻을때도 외곽선 넣어'): the card's own selection ring, pale.
                    if (style.outline == CommandBlockShape.OutlineLook.Light)
                        foreach (var edge in copy.GetComponentsInChildren<LearningCardShape>(true))
                            if (edge.name == "SelectionOutline") { edge.gameObject.SetActive(true); edge.Configure(10, 2, RobotEdge, false, false); }
                }
                slot.root.gameObject.SetActive(true);
                if (slot.count) slot.count.text = n.ToString();
                Fit(slot, size, style);
                Brighten(slot.picture);
                robotRow.Add(slot);
            }
            foreach (var (kind, source, _) in blocks) // no count: a block is unlimited once handed out (DefenseSimulation.Available)
            {
                if (!blockSlots.TryGetValue(kind, out var slot))
                {
                    var copy = DefenseViews.GraphicCopy(source, rewardBlocks);
                    blockSlots[kind] = slot = NewSlot(copy, style);
                    foreach (var block in copy.GetComponentsInChildren<CommandBlockView>(true))
                        if (block.TryGetComponent<CommandBlockShape>(out var shape)) shape.Outline = style.outline;
                    slot.unlock = Unlocked(slot.root);
                }
                slot.root.gameObject.SetActive(true);
                var preview = slot.picture.GetComponentInChildren<CommandBlockView>();
                if (!preview) { slot.root.gameObject.SetActive(false); continue; }
                slot.picture.localScale = Vector3.one;
                LayoutRebuilder.ForceRebuildLayoutImmediate(preview.Rect);
                var size = new Vector2(preview.preferredWidth, preview.preferredHeight);
                slot.picture.sizeDelta = size;
                LayoutRebuilder.ForceRebuildLayoutImmediate(preview.Rect);
                Fit(slot, size, style);
                Brighten(slot.picture);
                if (slot.badge) slot.badge.gameObject.SetActive(owned == null || !owned(kind));
                slot.unlock.gameObject.SetActive(owned == null || !owned(kind));
                blockRow.Add(slot);
            }
            var all = robotRow.Concat(blockRow).ToList();
            float width = items.rectTransform.rect.width, centre = width * .5f + FrameShift, around = style.glow ? GlowSpread : 0;
            bool badges = blockRow.Any(s => s.badge && s.badge.gameObject.activeSelf);
            float padY = all.Count == 0 ? Pad : Mathf.Max(Pad, Mathf.Ceil(all.Max(s => s.size.y) * PopOver + around) + 2, badges ? BadgeHeight * .5f + 6 : 0);
            float padX = all.Count == 0 ? Pad : Mathf.Max(Pad, Mathf.Ceil(all.Max(s => s.size.x) * PopOver + around) + 2);
            float room = 2 * (Mathf.Min(centre, width - centre) - padX);
            // A picture wider than the window is drawn smaller to fit it.
            foreach (var slot in all.Where(s => s.size.x > room))
            {
                float fit = room / slot.size.x;
                slot.picture.localScale *= fit; slot.size *= fit;
            }
            float y = padY; int section = 0;
            foreach (var (row, name) in new[] { (robotRow, "새 로봇"), (blockRow, "획득한 블록") })
            {
                if (row.Count == 0) continue;
                if (section > 0) y += SectionGap;
                if (style.tiles)
                {
                    y = PlaceHeading(section, name, centre, room, y);
                    float tall = row.Max(s => s.size.y);
                    foreach (var slot in row) slot.size.y = tall; // a section's tiles one height, so a row lines up top and bottom
                }
                section++;
                y = PlaceRows(row, centre, room, y, style);
            }
            for (int i = section; i < headings.Count; i++) headings[i].root.gameObject.SetActive(false);
            // The list's height: the pictures and Pad under them. A reward with no picture is a line under them (the text's own
            // height); with none, the text's blank line goes under the pictures and counts for nothing (and margin.y, the
            // pictures' bottom, is where Settle ends the tutorial's focus).
            if (items.text == NoText) { items.margin = new Vector4(margin.x, y, margin.z, 0); if (listHeight) listHeight.preferredHeight = y + padY; }
            else { items.margin = new Vector4(margin.x, y + TextGap, margin.z, padY); if (listHeight) listHeight.preferredHeight = -1; }
        }
        // A slot's size: the picture at the look's scale, or its tile round it.
        static void Fit(Slot slot, Vector2 size, Style style)
        {
            var picture = slot.picture;
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(.5f, .5f);
            picture.anchoredPosition = Vector2.zero; picture.sizeDelta = size; picture.localScale = Vector3.one * style.scale;
            var drawn = size * style.scale;
            slot.size = style.tiles ? new Vector2(Mathf.Max(TileMinWidth, drawn.x + 2 * TilePadX), Mathf.Max(TileMinHeight, drawn.y + 2 * TilePadY)) : drawn;
        }
        // Rows from `top` down, each centred on the window; returns the last row's bottom. The slots pop in this order.
        float PlaceRows(List<Slot> row, float centre, float room, float top, Style style)
        {
            int at = 0;
            foreach (int count in Rows(row.Select(s => s.size.x).ToList(), room, style.gap))
            {
                float rowWidth = style.gap * (count - 1), rowHeight = 0;
                for (int i = at; i < at + count; i++) { rowWidth += row[i].size.x; rowHeight = Mathf.Max(rowHeight, row[i].size.y); }
                float x = centre - rowWidth * .5f;
                for (int i = at; i < at + count; i++)
                {
                    var slot = row[i];
                    slot.root.sizeDelta = slot.size;
                    slot.root.anchoredPosition = new Vector2(x + slot.size.x * .5f, -(top + rowHeight * .5f));
                    x += slot.size.x + style.gap;
                    popping.Add(slot.root); popping.Add(null); // in pairs, as a block with its count in 시안0
                }
                at += count; top += rowHeight + style.rowGap;
            }
            return top - style.rowGap;
        }
        // How many pictures go on each row: as few rows as fit `room`, then evened out to the narrowest width that needs no more
        // rows than that (six come 3 + 3, not 5 + 1).
        static List<int> Rows(List<float> widths, float room, float gap)
        {
            int rows = Fill(widths, room, gap).Count;
            float low = widths.Max(), high = Mathf.Max(low, room);
            for (int i = 0; i < 24 && high - low > .5f; i++) { float mid = (low + high) * .5f; if (Fill(widths, mid, gap).Count <= rows) high = mid; else low = mid; }
            return Fill(widths, high, gap);
        }
        static List<int> Fill(List<float> widths, float room, float gap)
        {
            var rows = new List<int>(); float x = 0; int count = 0;
            foreach (float w in widths)
            {
                if (count > 0 && x + gap + w > room + .01f) { rows.Add(count); count = 0; }
                x = count == 0 ? w : x + gap + w; count++;
            }
            if (count > 0) rows.Add(count);
            return rows;
        }
        // A slot for a picture (GraphicCopy's, inactive): a glow (시안4) and a tile (시안2) behind it, a NEW badge (시안4) on its
        // top right corner. The slot pops; the picture stays at the look's scale inside it.
        Slot NewSlot(RectTransform picture, Style style)
        {
            var root = new GameObject("Reward slot", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(rewardBlocks, false);
            root.anchorMin = root.anchorMax = new Vector2(0, 1); root.pivot = new Vector2(.5f, .5f);
            var slot = new Slot { root = root, picture = picture };
            if (style.glow) slot.glow = Plate(root, "Glow", GlowSprite, GlowColor, GlowSpread, 1);
            if (style.tiles) slot.tile = Plate(root, "Tile", UITheme.Fill, TileColor, 0, 1.5f); // corners about 12 round
            picture.SetParent(root, false);
            picture.gameObject.SetActive(true);
            if (style.glow) slot.badge = Badge(root);
            return slot;
        }
        static Image Plate(RectTransform parent, string name, Sprite sprite, Color color, float outset, float pixels)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform; rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = -Vector2.one * outset; rect.offsetMax = Vector2.one * outset;
            image.sprite = sprite; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = pixels; image.color = color; image.raycastTarget = false;
            return image;
        }
        RectTransform Badge(RectTransform parent)
        {
            var badge = new GameObject("NEW", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = badge.rectTransform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(BadgeWidth, BadgeHeight); rect.anchoredPosition = new Vector2(-BadgeInset, 0); // across the top edge
            badge.sprite = UITheme.Pill; badge.type = Image.Type.Sliced; badge.pixelsPerUnitMultiplier = 2.4f; badge.color = UITheme.Sunny; badge.raycastTarget = false;
            var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one; text.rectTransform.offsetMin = new Vector2(0, 2); text.rectTransform.offsetMax = Vector2.zero;
            text.font = UITheme.Display ? UITheme.Display : items.font; text.fontSize = 14; text.color = UITheme.Ink; text.text = "NEW";
            // Midline: NEW by its drawn shape, 1 over the pill's middle as its face is over its shadow (2026-12-04, '중앙 정렬시켜').
            text.alignment = TextAlignmentOptions.Midline; text.textWrappingMode = TextWrappingModes.NoWrap; text.raycastTarget = false;
            return rect;
        }
        // 해금! on each block handed out for the first time, over its top right corner (2026-12-05, '해금은 패널이 아니라 블록에
        // 붙어있어야해'; it was over the window's corner: '우측상단에 기울인채로 잘난체로 해금! 띄워. 해금!은 확대축소 애니메이션
        // 반복되도록'): Jalnan, tilted UnlockTilt, pulsing in Animate. A child of the block's slot, so it pops with the block;
        // Pad round the rewards holds it inside the window.
        const float UnlockTilt = 14, UnlockSize = 22, UnlockPulse = .1f, UnlockSeconds = .9f;
        static readonly Vector2 UnlockAt = new Vector2(-12, 2);
        static readonly Color RobotEdge = new Color(.86f, .94f, 1f);
        RectTransform Unlocked(RectTransform slot)
        {
            var text = new GameObject("Unlocked", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var rect = text.rectTransform; rect.SetParent(slot, false);
            rect.anchorMin = rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = UnlockAt; rect.sizeDelta = new Vector2(80, 32); rect.localEulerAngles = new Vector3(0, 0, UnlockTilt);
            text.font = UITheme.Display ? UITheme.Display : items.font;
            if (UITheme.Display) text.fontSharedMaterial = UITheme.Label; // the game's Jalnan labels' dark edge, readable on any window
            text.fontSize = UnlockSize; text.color = UITheme.Sunny; text.text = "해금!";
            text.alignment = TextAlignmentOptions.Center; text.textWrappingMode = TextWrappingModes.NoWrap; text.raycastTarget = false;
            return rect;
        }
        // 시안2's section heading at `top` across `room`, two thin rules either side of its name; returns where its pictures start.
        float PlaceHeading(int index, string name, float centre, float room, float top)
        {
            while (headings.Count <= index)
            {
                var root = new GameObject("Heading", typeof(RectTransform)).GetComponent<RectTransform>();
                root.SetParent(rewardBlocks, false);
                root.anchorMin = root.anchorMax = new Vector2(0, 1); root.pivot = new Vector2(.5f, 1);
                var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(root, false);
                label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one; label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.font = UITheme.Display ? UITheme.Display : items.font; label.fontSize = HeadSize; label.color = HeadColor;
                label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap; label.raycastTarget = false;
                RectTransform Rule(string called)
                {
                    var line = new GameObject(called, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    line.rectTransform.SetParent(root, false);
                    line.rectTransform.anchorMin = line.rectTransform.anchorMax = line.rectTransform.pivot = new Vector2(.5f, .5f);
                    line.color = RuleColor; line.raycastTarget = false;
                    return line.rectTransform;
                }
                headings.Add((root, label, Rule("Rule left"), Rule("Rule right")));
            }
            var (head, text, left, right) = headings[index];
            head.gameObject.SetActive(true);
            head.anchoredPosition = new Vector2(centre, -top); head.sizeDelta = new Vector2(room, HeadHeight);
            text.text = name;
            float named = text.GetPreferredValues(name).x, rule = Mathf.Min(HeadRule, (room - named) * .5f - HeadRuleGap);
            foreach (var (side, sign) in new[] { (left, -1f), (right, 1f) })
            {
                side.gameObject.SetActive(rule >= 8);
                side.sizeDelta = new Vector2(Mathf.Max(0, rule), 2);
                side.anchoredPosition = new Vector2(sign * (named * .5f + HeadRuleGap + rule * .5f), 0);
            }
            return top + HeadHeight + HeadGap;
        }
        // The picture as bright as in the editor. A reward is a block not unlocked yet, so its palette item is drawn faded
        // (CommandBlockView.SetFaded: shapes mixed towards the dark, texts and fields at .45 through their renderers). A copy
        // should carry none of it (Fade, outOfStock and a renderer's colour are not serialized, so Instantiate starts them
        // afresh): this only makes sure. What made the blocks look dark is the Dark edge on the near-black inset window; the
        // tour logs the copies' alpha, tint and fade to show it.
        static void Brighten(RectTransform picture)
        {
            foreach (var graphic in picture.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is CommandBlockShape shape && shape.Fade > 0) { shape.Fade = 0; shape.SetVerticesDirty(); }
                graphic.canvasRenderer.SetColor(Color.white); graphic.canvasRenderer.SetAlpha(1);
            }
        }
        // 시안4's glow: a soft edge GlowSpread wide round a box, sliced so it hugs a slot of any size. Made once; it outlives scenes.
        static Sprite glow;
        static Sprite GlowSprite
        {
            get
            {
                if (glow) return glow;
                const int size = 64, edge = (int)GlowSpread;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(edge - (x + .5f), x + .5f - (size - edge))), dy = Mathf.Max(0, Mathf.Max(edge - (y + .5f), y + .5f - (size - edge)));
                        float t = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) / edge);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(t * t * (3 - 2 * t) * 255));
                    }
                texture.SetPixels32(pixels); texture.Apply();
                glow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
                glow.hideFlags = HideFlags.HideAndDontSave;
                return glow;
            }
        }

        // The debrief's tip, its own line between the reward window and the claim button (2026-12-03, '보상이랑 안내문구는
        // 따로둬'), in the prefab's 26 px (2026-12-04, '이 팁 부분 폰트 키워줘': it was 19.55, shrunk to fit down to 15 and
        // cut with "…"). A tip a little too long for one line is drawn a little smaller, down to TipFitSize, rather than leave a
        // word alone on a second line (the leak tip, '…옮겨 보세요.', is a few % too long at 26). A longer one wraps: the lines past
        // the first raise the reward window's bottom by their height (the tip's own bottom stays over the claim button), and
        // Settle grows the card by as much. Empty: none.
        public void ShowTip(string tip)
        {
            Ready();
            if (!debriefRoot) return;
            if (debriefHeadline) { debriefHeadline.text = tip; debriefHeadline.fontSize = tipSize; }
            debriefRoot.gameObject.SetActive(!string.IsNullOrEmpty(tip));
            float extra = 0;
            if (debriefHeadline && debriefRoot.gameObject.activeInHierarchy)
            {
                float width = debriefRoot.rect.width, line = debriefHeadline.GetPreferredValues(tip).x;
                if (line > width && line * TipFitSize / tipSize <= width) debriefHeadline.fontSize = Mathf.Floor(tipSize * width / line * 10) / 10;
                extra = Mathf.Max(0, Mathf.Ceil(debriefHeadline.GetPreferredValues(tip, width, 0).y - debriefHeadline.GetPreferredValues("가", width, 0).y));
            }
            debriefRoot.anchoredPosition = new Vector2(debriefRoot.anchoredPosition.x, tipY + extra * .5f); // centred: grown by extra, its bottom stays
            // No tip (a stage clear, 2026-12-05): the window comes down to NoTipGap over the button, so no empty band is left.
            float bottom = debriefRoot.gameObject.activeSelf || !claim ? scrollBottom + extra : barOffsetMax.y + NoTipGap;
            if (scroll) { var area = (RectTransform)scroll.transform; area.offsetMin = new Vector2(area.offsetMin.x, bottom); }
        }
        // The window beside the card, as tall as its text; empty: hidden.
        public void ShowStats(string text)
        {
            Ready();
            if (!statsWindow || !statsText) return;
            statsWindow.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (!statsWindow.gameObject.activeSelf) return;
            statsText.text = text;
            var r = statsText.rectTransform;
            float height = statsText.GetPreferredValues(text, r.rect.width, 0).y + r.offsetMin.y - r.offsetMax.y;
            statsWindow.sizeDelta = new Vector2(statsWindow.sizeDelta.x, Mathf.Ceil(height));
        }


        // The list back at its top, and the tutorial's focus ended just under the reward text (1-1 E06a), so the dialogue box
        // below does not cover it.
        public void Settle()
        {
            // The card as tall as its list, shorter or taller (a list cut off under a scroll bar hid the tip; a tip alone sat in
            // a mostly empty window, 2026-12-03), up to cardMaxHeight. Nothing in the list (a defeat, a wave with no reward): no
            // reward window, the card closes up round the title, the tip and the button (by the room under the window too, so the
            // tip sits as far under the title band as the window would: TipRoom).
            bool empty = popping.Count == 0 && (!items || items.text == NoText) && !(starRow && starRow.gameObject.activeSelf);
            if (card && scroll)
            {
                card.sizeDelta = new Vector2(card.sizeDelta.x, cardHeight);
                scroll.gameObject.SetActive(!empty);
                Canvas.ForceUpdateCanvases();
                float over = empty ? -(((RectTransform)scroll.transform).rect.height + TipRoom()) : scroll.content.rect.height - scroll.viewport.rect.height;
                card.sizeDelta = new Vector2(card.sizeDelta.x, Mathf.Min(cardMaxHeight, cardHeight + over));
            }
            Canvas.ForceUpdateCanvases();
            if (scroll) scroll.verticalNormalizedPosition = 1;
            if (!focus || !items) return;
            items.ForceMeshUpdate();
            var area = (RectTransform)focus.parent;
            var textBottom = items.rectTransform.TransformPoint(new Vector3(0, items.text == NoText ? items.rectTransform.rect.yMax - items.margin.y : items.textBounds.min.y)); // no text: under the reward pictures
            float bottom = area.InverseTransformPoint(textBottom).y - focusMargin;
            focus.anchorMin = Vector2.zero; focus.anchorMax = Vector2.one;
            focus.offsetMax = Vector2.zero; focus.offsetMin = new Vector2(0, Mathf.Max(0, bottom - area.rect.yMin));
        }

        // From the window's bottom to the tip's top (both from the card's bottom), the prefab's 16 (2026-12-04, '보상 창 너무
        // 다닥다닥 붙어있어. 조금 키워서 줄 간격 조금 더 늘려.'; was 6); 0 with no tip.
        float TipRoom()
        {
            if (!debriefRoot || !debriefRoot.gameObject.activeSelf || !scroll) return 0;
            float tipTop = debriefRoot.anchoredPosition.y + debriefRoot.rect.height * (1 - debriefRoot.pivot.y);
            return Mathf.Max(0, ((RectTransform)scroll.transform).offsetMin.y - tipTop);
        }

        // The card moves down under a line at the top (its bottom edge, `line`) by the overlap, and back once it goes.
        public void KeepCardBelow(RectTransform line)
        {
            Ready();
            if (!card) return;
            float target = 0;
            if (Shown && line && card.rect.height > 0)
            {
                float top = ScreenY(card, true), perUnit = (top - ScreenY(card, false)) / card.rect.height;
                // Where the card's top would be unmoved, against the line's bottom edge (screen pixels to card units).
                target = Mathf.Max(0, (top + cardShift * perUnit - ScreenY(line, false)) / perUnit + cardLineGap);
            }
            cardShift = Shown ? Mathf.MoveTowards(cardShift, target, CardShiftSpeed * Time.unscaledDeltaTime) : 0;
            card.anchoredPosition = cardRest - new Vector2(0, cardShift);
        }
        static float ScreenY(RectTransform r, bool top)
        {
            r.GetWorldCorners(corners);
            var canvas = r.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, corners[top ? 1 : 0]).y;
        }

        // Each frame, by the time the result began.
        // posed: the last pass was past every animation, so there is nothing to do until a result begins or its pictures change.
        bool posed;
        public void Animate()
        {
            // 해금! pulses for as long as it shows, on unscaled time (the reward may show while the battle is paused).
            float pulse = 1 + UnlockPulse * Mathf.Sin(Time.unscaledTime * (2 * Mathf.PI / UnlockSeconds));
            foreach (var slot in blockSlots.Values)
                if (slot.unlock && slot.unlock.gameObject.activeInHierarchy) slot.unlock.localScale = Vector3.one * pulse;
            float t = GameClock.Now - shownAt;
            float over = Mathf.Max(Mathf.Max(BannerSeconds, StarsFrom + (stars.Count + 1) * StarStagger + StarPop), BlocksFrom + (popping.Count / 2 + 1) * BlockStagger + BlockPop); // the fade ends before the stars begin
            if (posed && t >= over) return;
            posed = t >= over;
            if (banner)
            {
                banner.transform.parent.gameObject.SetActive(t < BannerSeconds);
                float k = Mathf.Clamp01(t / .25f);
                banner.rectTransform.localScale = Vector3.one * (t < .25f ? Mathf.Lerp(1.8f, 1, Mathf.SmoothStep(0, 1, k)) : 1 + .03f * (t - .25f));
                if (bannerGroup) bannerGroup.alpha = t < .25f ? k : t > BannerSeconds - .4f ? Mathf.Clamp01((BannerSeconds - t) / .4f) : 1;
            }
            if (fade) fade.alpha = Mathf.Clamp01((t - PanelFadeFrom) / .4f);
            // Stage clear: each star spins a full turn in; every earned one rings a bell a step higher than the last.
            for (int i = 0; starRow && starRow.gameObject.activeInHierarchy && i < stars.Count; i++)
            {
                float p = Mathf.Clamp01((t - StarsFrom - StarTurn[i] * StarStagger) / StarPop);
                stars[i].rectTransform.localScale = Vector3.one * (p < .55f ? Mathf.Lerp(0, 1.4f, p / .55f) : Mathf.Lerp(1.4f, 1, (p - .55f) / .45f));
                stars[i].rectTransform.localEulerAngles = new Vector3(0, 0, (1 - p) * (1 - p) * 360);
                if (p > 0 && StarTurn[i] < starsEarned && (starsRung & 1 << i) == 0) { starsRung |= 1 << i; StarRang?.Invoke(++starsChimed); }
            }
            // A coin one step after the three stars (bit 3 of starsRung marks it rung).
            if (starRow && starRow.gameObject.activeInHierarchy && t >= StarsFrom + stars.Count * StarStagger && (starsRung & 1 << 3) == 0) { starsRung |= 1 << 3; CoinRang?.Invoke(); }
            // Blocks come in pairs with their counts (a robot's card with nothing).
            for (int i = 0; i < popping.Count; i++)
            {
                if (!popping[i]) continue;
                float p = Mathf.Clamp01((t - BlocksFrom - i / 2 * BlockStagger) / BlockPop);
                popping[i].localScale = Vector3.one * (p < .6f ? Mathf.Lerp(0, 1.15f, p / .6f) : Mathf.Lerp(1.15f, 1, (p - .6f) / .4f));
            }
        }
    }
}
