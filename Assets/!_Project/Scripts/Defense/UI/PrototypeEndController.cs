using UnityEngine;

namespace CodingGame.Defense
{
    // The prototype's end, on the PrototypeEndUI module in Defense.unity (UI.unity holds one with no battle, for editing): the
    // prototype's last stage won (DefenseBattle.PrototypeEnded) covers the screen, its words filled in as it shows; a click
    // goes on to the stage map (ContinueCampaign). Clears and stars are already recorded with the reward. Switched off, the
    // result card shows instead.
    // On Stage 3's end its 스테이지 4 플레이 asks first in the start check's card (ConfirmUI) with the user's words (2026-12-05):
    // 예 plays Stage 4 without its lessons, 아니요 (or Esc) leaves the card as it is.
    public sealed class PrototypeEndController : MonoBehaviour
    {
        [SerializeField] PrototypeEndView view;
        [SerializeField] DefenseBattle battle;

        void Awake()
        {
            if (!view) return;
            view.Clicked += () => { if (battle) battle.ContinueCampaign(); };
            view.NextClicked += AskNextStage;
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            if (!battle.PrototypeEnded) { view.Hide(); return; }
            if (!view.Shown) view.Show(battle.Stage, $"{battle.Stage}-{sim.Setup.Waves.Length}", battle.Stage < DefenseBattle.PrototypeLastStage);
        }

        void AskNextStage()
        {
            if (!battle) return;
            battle.HUD.Confirm($"스테이지 {battle.Stage + 1} 플레이", new[] { "해당 스테이지는 튜토리얼이 없습니다." },
                "튜토리얼 없이 플레이하시겠습니까?", null, null, PlayNextStage, null);
        }
        // Started as the stage map starts a stage (StageProgress.SelectedStage, the Defense scene loaded again), with the lessons
        // off for the game's run as the F1 panel's 튜토리얼 꺼짐 leaves them (DefenseBattle.TutorialChoice): its lessons are not ready.
        void PlayNextStage()
        {
            if (!GameFlow.LoadScene(GameFlow.DefenseScene)) return;
            DefenseBattle.TutorialChoice = false;
            StageMap.StageProgress.SelectedStage = battle.Stage + 1;
        }
    }
}
