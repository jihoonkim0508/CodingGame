using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // Stage 3's end (2026-12-05): 3-4 won shows the prototype's end with 스테이지 4 플레이; the button asks in the start check's
    // card, 아니요 leaves the card, 예 starts Stage 4 from its first wave with the lessons off (the lessons switched on first, as
    // developer rights leave them off). TestResults/Editor/prototype-end/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -force-d3d11 -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunPrototypeEnd -logFile prototype-end.log
    public static partial class ScreenTour
    {
        public static void RunPrototypeEnd() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/prototype-end", PrototypeEnd()); }

        static IEnumerator PrototypeEnd()
        {
            DevTest.PlayDefense(DefenseBattle.PrototypeEndStage, 4, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 300);
            yield return Seconds(.5);
            Begin("prototype_end"); // the pictures are the recorder's frames: a batchmode Game view drew none for Shot
            Deploy(); DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Seconds(4);
            DevTest.Battle.ContinueCampaign(); // the reward claimed: the stage won
            yield return Seconds(2);
            var view = Object.FindFirstObjectByType<PrototypeEndView>(FindObjectsInactive.Include);
            var next = Private<Button>(view, "next");
            Expect(DevTest.Battle.PrototypeEnded && view.Shown && next.gameObject.activeInHierarchy, "3-4 won: the card with " + next.GetComponentInChildren<TMP_Text>().text);
            yield return Recorded("card_3-4");

            var hud = DevTest.Battle.HUD;
            var confirm = Object.FindFirstObjectByType<ConfirmView>(FindObjectsInactive.Include);
            next.onClick.Invoke();
            yield return Seconds(.5);
            Expect(hud.ConfirmOpen, "스테이지 4 플레이 asks: " + string.Join(" / ", new[] { "title", "body", "question", "yesLabel", "noLabel" }.Select(f => Private<TMP_Text>(confirm, f).text)));
            yield return Recorded("ask");

            Private<Button>(confirm, "no").onClick.Invoke();
            yield return Seconds(.5);
            Expect(!hud.ConfirmOpen && view.Shown && DevTest.Battle.Stage == DefenseBattle.PrototypeEndStage, "아니요: the card again");

            DefenseBattle.TutorialChoice = true;
            next.onClick.Invoke();
            yield return Seconds(.3);
            Private<Button>(confirm, "yes").onClick.Invoke();
            yield return Until(() => DevTest.Battle && DevTest.Battle.Stage == DefenseBattle.PrototypeEndStage + 1 && DevTest.Ready && !GameFlow.Loading, 300);
            yield return Seconds(2);
            var sim = DevTest.Sim;
            Expect(sim != null && DevTest.Battle.Stage == 4 && sim.WaveIndex == 0 && sim.Phase == BattlePhase.Ready && !sim.Options.tutorial &&
                DefenseBattle.TutorialChoice == false && !DevTest.Battle.Tutorial.IsActive && DevTest.Battle.FromStageMap,
                $"예: stage {DevTest.Battle.Stage} wave {sim?.WaveIndex + 1} {sim?.Phase}, lessons {(sim != null && sim.Options.tutorial ? "on" : "off")}, director {(DevTest.Battle.Tutorial.IsActive ? "active" : "idle")}");
            yield return Recorded("stage4_no_lessons");
            End();
        }
        // The recorder's next frame as NN_name.png.
        static IEnumerator Recorded(string name)
        {
            string path = Path.Combine(folder, $"{++shot:00}_{name}.png");
            PlayRecorder.Snapshot(path);
            yield return Until(() => File.Exists(path), 10);
            if (!File.Exists(path)) { Debug.LogWarning("[ScreenTour] no frame recorded for " + path); failed = true; }
        }
    }
}
