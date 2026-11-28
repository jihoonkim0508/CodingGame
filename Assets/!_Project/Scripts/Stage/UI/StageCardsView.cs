using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.StageMap
{
    // The island cards' view (UI/Modules/StageMap/StageCardsUI.prefab): one card per island (Parts/StageCard.prefab) with its
    // number, title, state and what to do there. It shows the state it is given in the colours and words below, places each
    // card where it is told (kept on the screen) and raises Chosen when a card is clicked. Fonts, sizes, sprites and the
    // inside of a card are the prefab's; the card's width only narrows on a narrow screen (widthShare of it).
    public sealed class StageCardsView : MonoBehaviour
    {
        [Serializable] public sealed class Card
        {
            public int stage;
            public RectTransform root;
            public Button button;
            public Graphic accent;
            public TMP_Text number, title, state, goal;
        }
        [SerializeField] Card[] cards = Array.Empty<Card>();
        [SerializeField] Color lockedColor = new Color(1f, .64f, .19f), openColor = new Color(1f, .72f, .30f), clearedColor = new Color(.35f, 1f, .67f);
        [SerializeField] Color goalColor = new Color(.8f, .9f, .96f), lockedGoalColor = new Color(1, .94f, .76f);
        [SerializeField] string lockedState = "봉인 중", openState = "도전 가능", clearedState = "컴파일 성공";
        [SerializeField, Tooltip("{0}: the stage to clear first")] string lockedGoal = "{0}스테이지 컴파일 성공 후 개방";
        [SerializeField] string openGoal = "도전해서 오류를 고치세요", clearedGoal = "오류 제거 완료 · 다시 도전";
        [SerializeField, Tooltip("The state line's size once cleared (otherwise the prefab's)")] float clearedStateSize = 32;
        [SerializeField, Tooltip("Widest share of the screen a card takes")] float widthShare = .28f;
        [SerializeField, Tooltip("Room kept at the screen's sides, bottom and top (under 디버's box)")] float sideMargin = 12, bottomMargin = 48, topMargin = 165;

        public event Action<int> Chosen; // the card's stage

        float[] width, stateSize;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            width = cards.Select(c => c.root ? c.root.sizeDelta.x : 0).ToArray();
            stateSize = cards.Select(c => c.state ? c.state.fontSize : 0).ToArray();
            foreach (var card in cards) { int stage = card.stage; if (card.button) card.button.onClick.AddListener(() => Chosen?.Invoke(stage)); }
        }
        int Index(int stage) => Array.FindIndex(cards, c => c.stage == stage && c.root);

        public void Show(int stage, StageState state, int previousStage)
        {
            Ready();
            int i = Index(stage); if (i < 0) return;
            var card = cards[i];
            bool locked = state == StageState.Locked, cleared = state == StageState.Cleared;
            var tint = locked ? lockedColor : cleared ? clearedColor : openColor;
            if (card.accent) card.accent.color = tint;
            if (card.number) card.number.color = tint;
            if (card.state) { card.state.color = tint; card.state.text = locked ? lockedState : cleared ? clearedState : openState; card.state.fontSize = cleared ? clearedStateSize : stateSize[i]; }
            if (card.goal) { card.goal.text = locked ? string.Format(lockedGoal, previousStage) : cleared ? clearedGoal : openGoal; card.goal.color = locked ? lockedGoalColor : goalColor; }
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
            card.root.sizeDelta = new Vector2(w, h);
            card.root.anchoredPosition = new Vector2(
                Mathf.Clamp(at.x, -size.x * .5f + w * .5f + sideMargin, size.x * .5f - w * .5f - sideMargin),
                Mathf.Clamp(at.y, -size.y * .5f + bottomMargin + h, size.y * .5f - topMargin));
        }

        // Where a card is on the screen (top-left origin, pixels), for input checks.
        public Rect ScreenRect(int stage)
        {
            var corners = new Vector3[4]; cards[Index(stage)].root.GetWorldCorners(corners);
            return new Rect(corners[0].x, Screen.height - corners[1].y, corners[2].x - corners[0].x, corners[1].y - corners[0].y);
        }
    }
}
