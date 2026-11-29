using UnityEngine;

namespace CodingGame.Defense
{
    // The top bar's controller, on the HeaderUI module in Defense.unity (UI.unity holds one with no battle, for editing): the
    // stage and whether it is preparing, fighting or over, the wave of the stage's waves, the enemies left and the coins, each
    // string made only when its number changes (13차 132). The coin count bumps as a kill's coin lands in it
    // (FeedbackController.CoinLanded). A long goal bar stretches to Width (TargetController).
    public sealed class HeaderController : MonoBehaviour
    {
        [SerializeField] HeaderView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The FeedbackUI module: its kill coins land in the coin count")] FeedbackController feedback;

        // The bar's width in its canvas's units; 0 while it is switched off.
        public float Width => isActiveAndEnabled && view && view.Bar && view.Bar.gameObject.activeInHierarchy ? view.Bar.rect.width : 0;

        (int, int) shownStatus = (-1, -1), shownWave = (-1, -1);
        int shownEnemies = -1, shownCoins = -1;
        float landedAt = -9;

        void OnEnable() { if (feedback) feedback.CoinLanded += Landed; }
        void OnDisable() { if (feedback) feedback.CoinLanded -= Landed; }
        void Landed() => landedAt = Time.unscaledTime;

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            bool ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            bool fighting = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            var status = (battle.Stage, ended ? 2 : fighting ? 1 : 0);
            if (status != shownStatus) { shownStatus = status; view.ShowStatus($"{battle.Stage} 스테이지  ·  {(ended ? "작전 종료" : fighting ? "전투 중" : "정비 중")}"); }
            var wave = (sim.WaveIndex, sim.Setup.Waves.Length);
            if (wave != shownWave) { shownWave = wave; view.ShowWave($"{sim.WaveIndex + 1} / {sim.Setup.Waves.Length}"); }
            if (sim.RemainingEnemies != shownEnemies) { shownEnemies = sim.RemainingEnemies; view.ShowEnemies(shownEnemies.ToString()); }
            if (sim.Coins != shownCoins) { shownCoins = sim.Coins; view.ShowCoins(shownCoins.ToString("N0")); }
            view.Bump(Time.unscaledTime - landedAt);
        }
    }
}
