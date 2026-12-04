using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.StageMap
{
    // The island cards' view (UI/Modules/StageMap/StageCardsUI.prefab): one card per island (Parts/StageCard.prefab) with its
    // number, title and state. It shows the state it is given in the colours and words below, places each
    // card where it is told (kept on the screen) and raises Chosen when a card is clicked. Fonts, sizes, sprites and the
    // inside of a card are the prefab's; the card's width only narrows on a narrow screen (widthShare of it).
    // The look (시안/2026-12-03/스테이지 선택 패널/시안2, StageCardLook): a stripe on top in the state's colour, the yellow
    // edge on a card that is open and not yet cleared, a lock before the locked state, the best clear's stars after the
    // cleared state (2026-12-03, '스테이지 선택에서 별 몇 개 획득했는지 뜨면 좋을 거 같아').
    public sealed class StageCardsView : MonoBehaviour
    {
        [Serializable] public sealed class Card
        {
            public int stage;
            public RectTransform root;
            public Button button;
            public Graphic accent;
            public TMP_Text number, title, state;
        }
        [SerializeField] Card[] cards = Array.Empty<Card>();
        [SerializeField, Tooltip("The number, the state and (unless locked) the stripe")] Color lockedColor = new Color32(122, 138, 158, 255), openColor = new Color32(255, 200, 61, 255), clearedColor = new Color32(89, 255, 171, 255);
        [SerializeField] Color lockedStripe = new Color32(74, 86, 104, 255), titleColor = new Color32(240, 244, 250, 255), lockedTitleColor = new Color32(150, 162, 178, 255);
        [SerializeField] string lockedState = "봉인 중", openState = "도전 가능", clearedState = "컴파일 성공";
        [SerializeField, Tooltip("A cleared card's stars: earned in the result's gold (UITheme.Sunny), the rest dim on the navy")] Color starColor = new Color32(255, 197, 49, 255), emptyStarColor = new Color32(74, 86, 104, 255);
        [SerializeField, Tooltip("Room between the cleared state and its stars")] float starGap = 12;
        [SerializeField, Tooltip("Room the lock icon takes before the locked state")] float lockRoom = 30;
        [SerializeField, Tooltip("Widest share of the screen a card takes")] float widthShare = .28f;
        [SerializeField, Tooltip("Room kept at the screen's sides, bottom and top (under 디버's box)")] float sideMargin = 12, bottomMargin = 48, topMargin = 165;

        public event Action<int> Chosen; // the card's stage

        float[] width;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            width = cards.Select(c => c.root ? c.root.sizeDelta.x : 0).ToArray();
            foreach (var card in cards) { int stage = card.stage; if (card.button) card.button.onClick.AddListener(() => Chosen?.Invoke(stage)); }
        }
        int Index(int stage)
        {
            for (int i = 0; i < cards.Length; i++) if (cards[i].stage == stage && cards[i].root) return i; // no lambda: it runs per island per frame
            return -1;
        }

        // stars: the stage's best clear (StageProgress.BestStars), shown only on a cleared card.
        public void Show(int stage, StageState state, int previousStage, int stars = 0)
        {
            Ready();
            int i = Index(stage); if (i < 0) return;
            var card = cards[i];
            bool locked = state == StageState.Locked, cleared = state == StageState.Cleared;
            var tint = locked ? lockedColor : cleared ? clearedColor : openColor;
            if (card.accent) card.accent.color = locked ? lockedStripe : tint;
            if (card.number) card.number.color = tint;
            if (card.title) card.title.color = locked ? lockedTitleColor : titleColor;
            var edge = card.root.Find("Edge"); if (edge) edge.gameObject.SetActive(state == StageState.Available);
            if (!card.state) return;
            card.state.color = tint; card.state.text = locked ? lockedState : cleared ? clearedState + Stars(stars) : openState;
            // The lock and the words centred together: the words move right by half the lock's room.
            var line = card.state.rectTransform; line.anchoredPosition = new Vector2(locked ? lockRoom * .5f : 0, line.anchoredPosition.y);
            var icon = line.Find("Lock icon") as RectTransform; if (!icon) return;
            icon.gameObject.SetActive(locked);
            if (!locked) return;
            icon.GetComponent<Graphic>().color = tint;
            icon.anchoredPosition = new Vector2(-card.state.GetPreferredValues(card.state.text).x * .5f - lockRoom + icon.rect.width * .5f, icon.anchoredPosition.y);
        }

        // The stars on the state's own line, as the result card shows them: three ★ (U+2605, in Pretendard Bold, the line's
        // font), the earned ones gold and the rest dim, so a 2-star clear reads 컴파일 성공 ★★☆ (about 200 of the card's 352).
        // Always three on a cleared card: a developer preview's clear (no stars recorded) shows three dim ones, as the map's
        // 디버 then also says there are stars to win (StageMapController.Revisit). An open card shows none: its yellow
        // 도전 가능 and edge call the player, and an empty row beside them would read as a lost try, not a stage still to play.
        string Stars(int earned)
        {
            earned = Mathf.Clamp(earned, 0, 3);
            return $"<space={Mathf.RoundToInt(starGap)}><cspace=3><color=#{ColorUtility.ToHtmlStringRGBA(starColor)}>{new string('★', earned)}</color>" +
                $"<color=#{ColorUtility.ToHtmlStringRGBA(emptyStarColor)}>{new string('★', 3 - earned)}</color></cspace>";
        }

        // at: the card's top middle in this view's rect; the card stays inside the screen.
        public void Place(int stage, Vector2 at, bool shown)
        {
            Ready();
            int i = Index(stage); if (i < 0) return;
            var card = cards[i];
            card.root.gameObject.SetActive(shown);
            if (card.button) card.button.interactable = shown;
            var size = ((RectTransform)transform).rect.size;
            float w = Mathf.Min(width[i], size.x * widthShare), h = card.root.sizeDelta.y;
            var cardSize = new Vector2(w, h);
            if (card.root.sizeDelta != cardSize) card.root.sizeDelta = cardSize;
            var place = new Vector2(
                Mathf.Clamp(at.x, -size.x * .5f + w * .5f + sideMargin, size.x * .5f - w * .5f - sideMargin),
                Mathf.Clamp(at.y, -size.y * .5f + bottomMargin + h, size.y * .5f - topMargin));
            if (card.root.anchoredPosition != place) card.root.anchoredPosition = place;
        }

        // Where a card is on the screen (top-left origin, pixels), for input checks.
        public Rect ScreenRect(int stage)
        {
            var corners = new Vector3[4]; cards[Index(stage)].root.GetWorldCorners(corners);
            return new Rect(corners[0].x, Screen.height - corners[1].y, corners[2].x - corners[0].x, corners[1].y - corners[0].y);
        }
    }
}
