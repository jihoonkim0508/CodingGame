using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // The battle's F1 panel with the lessons off (developer rights' default): 튜토리얼 켜짐/꺼짐, a robot per press of its
    // button up to 50, 캐싱 불러오기 without a cache (made, then loaded) and with one. Report/2026-12-03_Dev F1 *.png:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunDevPanel -logFile devpanel.log
    public static partial class ScreenTour
    {
        public static void RunDevPanel() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/devpanel", DevPanel()); }

        static void Expect(bool ok, string what) { Debug.Log("[DevPanel] " + (ok ? "ok " : "FAIL ") + what); if (!ok) failed = true; }

        static IEnumerator DevPanel()
        {
            DevTest.PlayDefense(1, 2, false);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            Expect(GameFlow.Developer && !DefenseBattle.TutorialDefault, "developer rights: lessons off by default");
            Expect(!sim.Options.tutorial, "battle started with the lessons off");
            battle.ToggleDeveloper();
            yield return Seconds(.3);

            // 튜토리얼: on, then off again (the window's button handler).
            var window = DefenseDevWindow.Instance;
            var toggle = typeof(DefenseDevWindow).GetMethod("ToggleTutorial", BindingFlags.NonPublic | BindingFlags.Instance);
            Debug.Log("[DevPanel] " + toggle.Invoke(window, null));
            Expect(sim.Options.tutorial && DefenseBattle.TutorialChoice == true, "튜토리얼 켜짐");
            Debug.Log("[DevPanel] " + toggle.Invoke(window, null));
            Expect(!sim.Options.tutorial && DefenseBattle.TutorialChoice == false, "튜토리얼 꺼짐");

            // 로봇 지급: the panel's own buttons, 55 presses stop at 50.
            var buttons = (Button[])typeof(DefenseBattle).GetField("robotButtons", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(battle);
            var role = battle.EditorCampaign.robots[0].stats.role;
            sim.RobotInventory.TryGetValue(role, out int before);
            buttons[0].onClick.Invoke();
            sim.RobotInventory.TryGetValue(role, out int once);
            Expect(once == before + 1, $"one press grants one ({before} -> {once})");
            for (int i = 0; i < 54; i++) buttons[0].onClick.Invoke();
            Expect(sim.RobotInventory[role] == DefenseBattle.DeveloperRobotMax, $"stock stops at {DefenseBattle.DeveloperRobotMax} ({sim.RobotInventory[role]})");

            // 캐싱 불러오기 into an empty folder: made, then loaded; again: loaded. The lessons stay off.
            string folder = "TestResults/Editor/devpanel-cache";
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            string first = battle.DeveloperLoadCache(folder);
            Expect(first.StartsWith("캐시를 만들고 1-2 캐시 불러옴") && File.Exists(folder + "/PlayCache_1.json"), "no cache: made and loaded · " + first);
            yield return Seconds(.5);
            Expect(!battle.Simulation.Options.tutorial && battle.Simulation.RobotInventory[role] == DefenseBattle.DeveloperRobotMax, "loaded state: lessons off, the granted stock kept");
            battle.ToggleDeveloper();
            string second = battle.DeveloperLoadCache(folder);
            Expect(second == "1-2 캐시 불러옴", "cache there: loaded · " + second);
            yield return Seconds(.5);
            battle.ToggleDeveloper();
            string kept = battle.DeveloperLoadCache();
            Expect(kept.StartsWith("1-2 캐시 불러옴") &&!battle.Simulation.Options.tutorial, "the game's cache (Resources/Dev) loads with the lessons off · " + kept);
            yield return Seconds(.5);

            // The picture: the panel open, its notice line over the strip.
            battle.ToggleDeveloper();
            buttons[1].onClick.Invoke();
            typeof(DefenseDevWindow).GetField("message", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, battle.DeveloperGrantRobot(1));
            yield return Seconds(.5);
            yield return Report("Dev F1 튜토리얼 토글·로봇 지급·캐싱 불러오기");
        }
    }
}
