// Run in Defense Play Mode using unity command run_script.
using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CodingGame.Defense;
using TMPro;
using Point = System.Numerics.Vector2;

public static class PlacementFeedbackCheck
{
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    static void Place(DefenseBattle battle, RobotRole role)
    {
        int index = Enumerable.Range(0, Rules.RoleCount).Single(i => battle.DefinitionRole(i) == role);
        var sim = battle.Simulation;
        for (float x = sim.Setup.Min.X + 1; x < sim.Setup.Max.X - 1; x++)
            for (float y = sim.Setup.Min.Y + 1; y < sim.Setup.Max.Y - 1; y++)
                if (sim.PlacementError(battle.RobotDefinition(index).stats, new Point(x, y)) == null &&
                    battle.PlaceRobot(index, new Vector3(x, 0, y))) return;
        throw new Exception("No legal placement for " + role);
    }
    public static string Main()
    {
        Require(Application.isPlaying, "Enter Play Mode first");
        var battle = UnityEngine.Object.FindFirstObjectByType<DefenseBattle>();
        // Stage 2 with the Stage 1 rewards carried over (Restart alone only carries them when entered from the stage map).
        battle.EditorStartSession(2, 1, true, new DefenseTestOptions { tutorial = true });
        SerializedObject data;
        // 2-1 starts with an empty stock (GameData/Award.md): the robots the stage-1 lessons would have given.
        battle.Simulation.GrantRobot(RobotRole.Ranged, 2); battle.Simulation.GrantRobot(RobotRole.Melee, 1); battle.Simulation.GrantRobot(RobotRole.Tank, 1);
        Place(battle, RobotRole.Ranged); Place(battle, RobotRole.Ranged); Place(battle, RobotRole.Melee);
        Place(battle, RobotRole.Tank);
        Require(battle.Simulation.Robots.Count == 4, "Stage 2 wave 1 tank must fit");
        battle.Simulation.GrantRobot(RobotRole.Ranged, 2);
        Place(battle, RobotRole.Ranged); Place(battle, RobotRole.Ranged);
        int tank = Enumerable.Range(0, Rules.RoleCount).Single(i => battle.DefinitionRole(i) == RobotRole.Tank);
        battle.Simulation.GrantRobot(RobotRole.Tank, 1);
        Require(battle.Simulation.DeploymentError(RobotRole.Tank).Contains("설치개수 초과"), "Shared limit reason");
        Require(battle.Simulation.PlacementError(battle.RobotDefinition(tank).stats, new Point(999, 999)).Contains("설치개수 초과"), "Limit takes precedence over geometry");
        battle.ChooseRobot(tank);
        // The toast is the FeedbackUI module's (FeedbackView), the placed count and the robot cards the DeckUI module's (DeckView),
        // the next wave's cards the WaveUI module's (WaveView); each refreshes in its controller's LateUpdate.
        var feedback = UnityEngine.Object.FindFirstObjectByType<FeedbackView>(FindObjectsInactive.Include); var deck = UnityEngine.Object.FindFirstObjectByType<DeckView>(FindObjectsInactive.Include);
        var wave = UnityEngine.Object.FindFirstObjectByType<WaveView>(FindObjectsInactive.Include);
        deck.SendMessage("LateUpdate"); wave.SendMessage("LateUpdate");
        data = new SerializedObject(feedback);
        var toast = (CanvasGroup)data.FindProperty("toast").objectReferenceValue;
        var text = (TMP_Text)data.FindProperty("toastText").objectReferenceValue;
        Require(toast.alpha == 1 && text.gameObject.activeInHierarchy && text.text.Contains("설치개수 초과"), "Visible limit feedback");
        var countLabel = (TMP_Text)new SerializedObject(deck).FindProperty("placed").objectReferenceValue;
        Require(countLabel.gameObject.activeInHierarchy && countLabel.text.Contains("6 / 6"), "Limit count visible");
        var cards = new SerializedObject(wave).FindProperty("cards");
        // A card per enemy type the next wave has, in spawn order (a boss group its own card): the rest stay hidden.
        int kinds = battle.Simulation.UpcomingWave.Select(g => (g.DefinitionIndex, g.Boss)).Distinct().Count();
        for (int i = 0; i < cards.arraySize; i++)
            Require(((GameObject)cards.GetArrayElementAtIndex(i).objectReferenceValue).activeSelf == i < kinds, "Only upcoming enemies visible");
        var tip = UnityEngine.Object.FindFirstObjectByType<DefenseTooltip>(FindObjectsInactive.Include);
        int ranged = Enumerable.Range(0, Rules.RoleCount).Single(i => battle.DefinitionRole(i) == RobotRole.Ranged);
        var anchor = ((UnityEngine.UI.Button)new SerializedObject(deck).FindProperty("robotButtons").GetArrayElementAtIndex(ranged).objectReferenceValue).transform as RectTransform;
        var shooter = battle.RobotDefinition(ranged);
        tip.Show(shooter.displayName, shooter.description, anchor, false);
        Canvas.ForceUpdateCanvases();
        var tipData = new SerializedObject(new SerializedObject(tip).FindProperty("view").objectReferenceValue); // the TooltipUI module's view
        var description = (TMP_Text)tipData.FindProperty("description").objectReferenceValue;
        description.ForceMeshUpdate();
        Require(description.preferredHeight <= description.rectTransform.rect.height + 1, "Tooltip description fits");
        Application.runInBackground = true;
        ScreenCapture.CaptureScreenshot("C:/Users/jihoon/.codex/tmp/placement-feedback.png");
        return "PASS: S2W1 tank 4/6; shared limit rejection; visible toast/count; absent enemies hidden; tooltip fits";
    }
    public static string AfterFade()
    {
        var data = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<FeedbackView>(FindObjectsInactive.Include));
        var toast = (CanvasGroup)data.FindProperty("toast").objectReferenceValue;
        Require(toast.alpha == 0, "Toast must fade out");
        Require(((RectTransform)toast.transform).anchoredPosition == Vector2.zero, "Shake must restore position");
        return "PASS: fade completed and shake position restored";
    }
    // 개발 while the toast shows (2026-12-04, '... 뜨는 도중에 개발 누르면 설치 불가능 UI 계속 남아있대'): the code editor hides
    // the HUD mid-shake; closed again, the toast is gone, not standing at full. After Main, in the same Play session.
    public static string CodeEditorMidToast()
    {
        var battle = UnityEngine.Object.FindFirstObjectByType<DefenseBattle>();
        var editor = UnityEngine.Object.FindFirstObjectByType<DefenseCodeEditor>();
        var data = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<FeedbackView>(FindObjectsInactive.Include));
        var toast = (CanvasGroup)data.FindProperty("toast").objectReferenceValue;
        UnityEngine.Object.FindFirstObjectByType<DefensePlayerHUD>().ShowPlacementError("적 경로에는 탱커만 설치할 수 있습니다.");
        Require(toast.alpha == 1, "Toast shown");
        editor.Open(battle.Simulation.Robots.First().Id);
        Require(editor.IsOpen && !toast.gameObject.activeInHierarchy, "Code editor open, HUD hidden");
        editor.Close(false);
        Require(toast.gameObject.activeInHierarchy, "HUD back");
        Require(toast.alpha == 0, "Toast gone after the code editor");
        Require(((RectTransform)toast.transform).anchoredPosition == Vector2.zero, "Shake position restored");
        return "PASS: toast ended when the code editor hid the HUD";
    }
}
