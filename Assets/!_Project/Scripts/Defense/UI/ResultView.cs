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
    // the reward text, the debrief's tip under that window, the claim button and, on a defeat that can go back one
    // wave, a small 스테이지 처음부터 under the card; beside the card a small window with the record, kills and leaks, or on a
    // won wave's result a small 이 웨이브 다시하기. (디버's corner beside the card is the GuideUI module.) It shows what its controller gives it and raises the buttons' clicks and each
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
        [SerializeField, Tooltip("이 웨이브 다시하기 beside the card on a won wave's result; empty: a copy of the restart button, made at run time")] Button replay;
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

        const float TipFitSize = 24;
        float shownAt = -100, cardShift, cardHeight, scrollBottom, tipY, tipSize; int starsEarned, starsRung, starsChimed;
        Vector2 cardRest; Vector4 margin;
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
            if (!replay && restart) replay = MakeReplay();
            if (replay) replay.onClick.AddListener(() => Replayed?.Invoke());
            if (card) { cardRest = card.anchoredPosition; cardHeight = card.sizeDelta.y; }
            if (items) margin = items.margin;
            if (scroll) scrollBottom = ((RectTransform)scroll.transform).offsetMin.y;
            if (debriefRoot) tipY = debriefRoot.anchoredPosition.y;
            if (debriefHeadline) tipSize = debriefHeadline.fontSize;
        }

        public void Show(bool shown) { if (panel) panel.SetActive(shown); }
        // A new result: the banner's words over the screen, and the clock its animations run by.
        public void Begin(string bannerText, bool lost)
        {
            Ready();
            if (banner) { banner.color = lost ? bannerLost : bannerWon; banner.text = bannerText.Replace("  /  ", "  "); }
            shownAt = GameClock.Now; // GameClock stands still behind the Esc menu
        }
        // No result up: a restart right after the result clears its banner too, not only after BannerSeconds.
        public void End() => shownAt = -100;

        // The claim button stays the card's one main button; split adds the small 스테이지 처음부터 under the card (the prefab's place).
        public void ShowClaim(bool interactable, string label, bool split)
        {
            Ready();
            if (claim) claim.interactable = interactable;
            if (claimLabel) claimLabel.text = label;
            if (restart) restart.gameObject.SetActive(split);
        }
        // 이 웨이브 다시하기 beside the card: on a won wave's result the battle can play again from the wave's start (the
        // controller asks DefenseBattle.CanReplayWave); hidden on every other result.
        public void ShowReplay(bool shown) { Ready(); if (replay) replay.gameObject.SetActive(shown); }
        // The button made from the small 스테이지 처음부터 (its sprite, colours, font and press), so the two secondary buttons
        // look alike; never both at once (one is a defeat's, the other a won wave's). It stands on the card's right, 16 out
        // like the stats window (a stage clear's or a defeat's, never a wave reward's), level with the claim button: beside the
        // reward window, as asked, outside the card, so the claim stays the card's one main button. It moves and fades with the card.
        Button MakeReplay()
        {
            var made = Instantiate(restart, restart.transform.parent);
            made.name = "ReplayWave";
            made.onClick = new Button.ButtonClickedEvent(); // none of the restart's
            made.gameObject.SetActive(false);
            var rect = (RectTransform)made.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0); rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(ReplayGap, claim ? ((RectTransform)claim.transform).anchoredPosition.y : rect.sizeDelta.y);
            var label = made.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = "이 웨이브 다시하기";
            return made;
        }
        const float ReplayGap = 16;
        // Never empty (a space instead): an empty text has no height at all (its margins do not count), and the reward pictures' room at its
        // top and the debrief at its bottom went with it (a reward of pictures only showed no debrief).
        public void ShowTexts(string heading, string text) { if (title) title.text = heading; if (items) items.text = string.IsNullOrEmpty(text) ? NoText : text; }

        // The rewarded robots as their cards in the deck (the card's own count shows how many) and the rewarded blocks as they
        // look in the editor (planner: an image, not a name), in rows above the reward text; a picture is made the first
        // time it is a reward and kept for the next.
        public void ShowBlocks(IReadOnlyList<(BlockKind kind, RectTransform source, int count)> blocks, IReadOnlyList<(RobotRole role, RectTransform card, TMP_Text label, Vector2 size, int count)> robots = null)
        {
            Ready();
            if (!items) return;
            items.margin = new Vector4(margin.x, ListTop + 8, margin.z, 12);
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
                // RewardTop clear of the list's top edge, which clipped the blocks as they popped to 1.15x (play feedback 4).
                rewardBlocks.anchorMin = rewardBlocks.anchorMax = rewardBlocks.pivot = new Vector2(0, 1); rewardBlocks.anchoredPosition = new Vector2(RewardInset, -ListTop - RewardTop);
            }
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

        // Three large stars in the reward text's top room (a stage clear has no reward blocks there), gold when earned.
        public void ShowStars(bool show, int earned, Color earnedColor, Color emptyColor)
        {
            Ready();
            if (starRow) starRow.gameObject.SetActive(show);
            if (!show || !starRow) return;
            starsEarned = earned; starsRung = starsChimed = 0;
            for (int i = 0; i < stars.Count; i++)
            {
                stars[i].color = StarTurn[i] < earned ? earnedColor : emptyColor;
                stars[i].rectTransform.localScale = Vector3.zero;
            }
            starRow.anchoredPosition = new Vector2(0, -ListTop);
            if (items) { var m = items.margin; m.y = ListTop + StarRowHeight + 8; items.margin = m; }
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
            if (scroll) { var area = (RectTransform)scroll.transform; area.offsetMin = new Vector2(area.offsetMin.x, scrollBottom + extra); }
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
            // reward window, the card closes up round the title, the tip and the button.
            bool empty = popping.Count == 0 && (!items || items.text == NoText) && !(starRow && starRow.gameObject.activeSelf);
            if (card && scroll)
            {
                card.sizeDelta = new Vector2(card.sizeDelta.x, cardHeight);
                scroll.gameObject.SetActive(!empty);
                Canvas.ForceUpdateCanvases();
                float over = empty ? -((RectTransform)scroll.transform).rect.height : scroll.content.rect.height - scroll.viewport.rect.height;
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
        public void Animate()
        {
            float t = GameClock.Now - shownAt;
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
