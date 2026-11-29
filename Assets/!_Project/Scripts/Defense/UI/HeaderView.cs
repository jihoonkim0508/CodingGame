using TMPro;
using UnityEngine;

namespace CodingGame.Defense
{
    // The top bar's view (UI/Modules/HeaderUI.prefab): the stage and its state at the left, 웨이브, 남은 적 and 코인 at the right,
    // and the i (the block guide) under its right end. It shows the texts its controller gives it, and the coin count bumps
    // from its prefab scale as a kill's coin lands. Layout, colours, fonts and sprites are the prefab's.
    public sealed class HeaderView : MonoBehaviour
    {
        [SerializeField] RectTransform bar;
        [SerializeField, Tooltip("Left: the stage and whether it is preparing, fighting or over")] TMP_Text status;
        [SerializeField] TMP_Text wave, enemies, coins;
        [SerializeField, Tooltip("The i under the bar's right end (TargetController moves it below a goal bar that reaches it)")] RectTransform info;
        [SerializeField, Tooltip("How much bigger the coin count gets as a coin lands, and how many seconds it takes to settle")] float bump = .3f, bumpSeconds = .25f;

        public RectTransform Bar => bar;
        public RectTransform Info => info;
        public RectTransform Coins => coins ? coins.rectTransform : null;

        Vector3 coinScale; bool ready, bumped;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (coins) coinScale = coins.transform.localScale;
        }

        public void ShowStatus(string text) { if (status) status.text = text; }
        public void ShowWave(string text) { if (wave) wave.text = text; }
        public void ShowEnemies(string text) { if (enemies) enemies.text = text; }
        public void ShowCoins(string text) { if (coins) coins.text = text; }
        // since: seconds since the last coin landed.
        public void Bump(float since)
        {
            Ready();
            float amount = Mathf.Clamp01(1 - since / Mathf.Max(.01f, bumpSeconds));
            if (!coins || (amount <= 0 && !bumped)) return;
            coins.transform.localScale = coinScale * (1 + bump * amount * amount);
            bumped = amount > 0;
        }
    }
}
