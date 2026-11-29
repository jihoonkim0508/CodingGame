using UnityEngine;

namespace CodingGame.Defense
{
    // The prototype's end, on the PrototypeEndUI module in Defense.unity (UI.unity holds one with no battle, for editing): the
    // prototype's last stage won (DefenseBattle.PrototypeEnded) covers the screen, its words filled in as it shows; a click
    // goes on to the stage map (ContinueCampaign). Clears and stars are already recorded with the reward. Switched off, the
    // result card shows instead.
    public sealed class PrototypeEndController : MonoBehaviour
    {
        [SerializeField] PrototypeEndView view;
        [SerializeField] DefenseBattle battle;

        void Awake() { if (view) view.Clicked += () => { if (battle) battle.ContinueCampaign(); }; }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            if (!battle.PrototypeEnded) { view.Hide(); return; }
            if (!view.Shown) view.Show(battle.Stage, $"{battle.Stage}-{sim.Setup.Waves.Length}");
        }
    }
}
