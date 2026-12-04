using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // The battle's F1 panel with the lessons off (developer rights' default): 튜토리얼 켜짐/꺼짐, a robot per press of its
    // button up to 50, 캐싱 불러오기 from the wave table. Report/2026-12-03_Dev F1 *.png:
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

            // 캐싱 불러오기: 1-2 from the wave table (Resources/Dev/WaveSetups.json), the lessons left off.
            string kept = battle.DeveloperLoadCache();
            yield return Seconds(.5);
            Expect(kept == "1-2 캐시 불러옴" && !battle.Simulation.Options.tutorial && battle.Simulation.Robots.Count > 0, "the wave table's 1-2 loads with the lessons off · " + kept);

            // The picture: the panel open, its notice line over the strip.
            battle.ToggleDeveloper();
            buttons[1].onClick.Invoke();
            typeof(DefenseDevWindow).GetField("message", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, battle.DeveloperGrantRobot(1));
            yield return Seconds(.5);
            yield return Report("Dev F1 튜토리얼 토글·로봇 지급·캐싱 불러오기");

            // 1-1 from the game's cache (the user: '로봇 배치랑 코드입력까지 되어있는 상태'): the wave set up as the recorded play
            // left it, robots placed with their code, still before 전투 시작.
            DevTest.PlayDefense(1, 1, false);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            battle = DevTest.Battle;
            Expect(battle.Simulation.Robots.Count == 0, "1-1 begins with no robot placed");
            string setUp = battle.DeveloperLoadCache();
            yield return Seconds(.5);
            var at = battle.Simulation;
            Expect(setUp.StartsWith("1-1 캐시 불러옴") && at.Phase == BattlePhase.Ready && at.WaveIndex == 0 && at.Robots.Count > 0 && at.Robots.All(r => !string.IsNullOrEmpty(r.Program?.Source)),
                $"1-1 loads placed and coded, before 전투 시작 · {setUp} · {at.Phase}, robots: {string.Join(" / ", at.Robots.Select(r => r.Program?.Source))}");
            yield return Report("캐싱 불러오기 - 1-1 배치·코드까지");

            // S-W Go (the user: '해당 s-w의 대기로', '이전캐시 불러오도록', '튜토리얼 onoff를 건드리면 안돼'): the panel's own handler,
            // from 1-1 set up as loaded above: 2-4's preparation with 2-3's row placed, not started, the lessons still off; then on,
            // and 1-3 (1-2's row) keeps them on.
            var jump = typeof(DefenseDevWindow).GetMethod("Jump", BindingFlags.NonPublic | BindingFlags.Instance);
            string went = (string)jump.Invoke(DefenseDevWindow.Instance, new object[] { true, "2-4" });
            yield return Seconds(.5);
            at = battle.Simulation;
            Expect(went == "2-4 대기로 이동 · 2-3 캐시" && at.Setup.Stage == 2 && at.WaveIndex == 3 && at.Phase == BattlePhase.Ready && at.Robots.Count > 0 && !at.Options.tutorial,
                $"S-W 2-4: its preparation with 2-3's cache, lessons untouched (off) · {went} · {at.Setup.Stage}-{at.WaveIndex + 1} {at.Phase}, robots {at.Robots.Count}, tutorial {at.Options.tutorial}");
            yield return Report("S-W 이동 - 2-4 대기");
            Debug.Log("[DevPanel] " + toggle.Invoke(DefenseDevWindow.Instance, null));
            went =(string)jump.Invoke(DefenseDevWindow.Instance, new object[] { true, "1-3" });
            yield return Seconds(.5);
            at = battle.Simulation;
            Expect(went == "1-3 대기로 이동 · 1-2 캐시" && at.Setup.Stage == 1 && at.WaveIndex == 2 && at.Phase == BattlePhase.Ready && at.Robots.Count > 0 && at.Options.tutorial,
                $"S-W 1-3 with the lessons on: they stay on · {went} · {at.Setup.Stage}-{at.WaveIndex + 1} {at.Phase}, robots {at.Robots.Count}, tutorial {at.Options.tutorial}");
        }

        // A screenshot into Report/ (the user's work folder), named by the date and what it shows.
        static IEnumerator Report(string name)
        {
            bool saved = false;
            Directory.CreateDirectory("Report");
            var host = EditorCapture.Screen(Path.Combine("Report", "2026-12-03_" + name + ".png"), () => saved = true);
            yield return Until(() => saved, 10);
            if (!saved) failed = true;
            if (host) Object.DestroyImmediate(host);
        }
    }
}
