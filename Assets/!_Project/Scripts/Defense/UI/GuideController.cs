using UnityEngine;

namespace CodingGame.Defense
{
    // 디버's corner's controller, on the GuideUI module in Defense.unity (UI.unity holds one with no battle, for editing). He
    // stands beside the result card while it shows (ResultController: shown, fade, how far the card moved) and says one line
    // for each result (DefenseDebrief.GuideSays), surprised when the result worries him; while the tutorial's own 디버 is
    // talking (1-1's reward lines) he steps aside. After the result's controller, so he follows its card in the same frame.
    [DefaultExecutionOrder(1)]
    public sealed class GuideController : MonoBehaviour
    {
        [SerializeField] GuideView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The result card he stands beside")] ResultController result;

        (BattlePhase, int, int) said = (BattlePhase.Ready, -1, -1);

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            if (!result || !result.Shown) said = (BattlePhase.Ready, -1, -1); // the next result speaks again, even the same wave's
            bool shown = result && result.Shown && !(battle.Tutorial && battle.Tutorial.IsActive);
            view.Show(shown);
            if (!shown) return;
            view.Follow(result.CardOffset, result.Fade);
            var now = (sim.Phase, sim.WaveIndex, battle.Stage);
            if (now == said) return;
            said = now;
            var (mood, line) = DefenseDebrief.GuideSays(sim);
            view.Say(mood == GuideMood.Worried || mood == GuideMood.Surprised, $"<color={UITheme.CalmHex}><b>디버</b></color>\n{line}");
        }
    }
}
