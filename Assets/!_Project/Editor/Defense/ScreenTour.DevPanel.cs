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
    // button up to 50, 캐싱 불러오기 without a cache (a notice, nothing made) and with one. Report/2026-12-03_Dev F1 *.png:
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

            // 캐싱 불러오기 into an empty folder: only a notice (the cache is made from the ideal play alone, never from this
            // session), nothing written, the session as it was; with the game's stage 1 file copied there: loaded. The lessons stay off.
            string folder = "TestResults/Editor/devpanel-cache";
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            string first = battle.DeveloperLoadCache(folder);
            Expect(first == "캐시 없음 · 이상적인 플레이로 캐시를 다시 제작하세요" && !Directory.Exists(folder) && battle.Simulation == sim && battle.Simulation.RobotInventory[role] == DefenseBattle.DeveloperRobotMax,
                "no cache: a notice, nothing made, the session kept · " + first);
            Directory.CreateDirectory(folder);
            File.Copy(PlayCacheStore.Folder + "/PlayCache_1.json", folder + "/PlayCache_1.json");
            string second = battle.DeveloperLoadCache(folder);
            Expect(second == "1-2 캐시 불러옴", "cache there: loaded · " + second);
            yield return Seconds(.5);
            Expect(!battle.Simulation.Options.tutorial, "loaded state: lessons off");
            battle.ToggleDeveloper();
            string kept = battle.DeveloperLoadCache();
            Expect(kept == "1-2 캐시 불러옴" && !battle.Simulation.Options.tutorial, "the game's cache (Resources/Dev) loads fresh with the lessons off · " + kept);

            // A cache out of date says so, plainly, and still loads what it can: the stage 1 file with its fingerprint changed.
            var old = JsonUtility.FromJson<PlayCacheFile>(File.ReadAllText(folder + "/PlayCache_1.json"));
            old.fingerprint = "0000000000000000";
            File.WriteAllText(folder + "/PlayCache_1.json", JsonUtility.ToJson(old));
            battle.ToggleDeveloper();
            string late = battle.DeveloperLoadCache(folder);
            yield return Seconds(.5);
            Expect(late.StartsWith("1-2 캐시 불러옴 · 캐시 오래됨(") && late.EndsWith("이상적인 플레이로 캐시를 다시 제작하세요") && battle.Simulation.Robots.Count > 0,
                "a stale cache: loaded, and out of date said · " + late);
            yield return Seconds(.5);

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

            // S-W Go (the user: '해당 s-w의 대기로', '맨땅으로', '튜토리얼 onoff를 건드리면 안돼'): the panel's own handler, from 1-1
            // set up as loaded above: 2-4's preparation, nothing placed, not started, the lessons still off; then on, and 1-3 keeps them on.
            var jump = typeof(DefenseDevWindow).GetMethod("Jump", BindingFlags.NonPublic | BindingFlags.Instance);
            string went = (string)jump.Invoke(DefenseDevWindow.Instance, new object[] { true, "2-4" });
            yield return Seconds(.5);
            at = battle.Simulation;
            Expect(went == "2-4 대기로 이동" && at.Setup.Stage == 2 && at.WaveIndex == 3 && at.Phase == BattlePhase.Ready && at.Robots.Count == 0 && !at.Options.tutorial,
                $"S-W 2-4: its preparation, bare, lessons untouched (off) · {went} · {at.Setup.Stage}-{at.WaveIndex + 1} {at.Phase}, robots {at.Robots.Count}, tutorial {at.Options.tutorial}");
            yield return Report("S-W 이동 - 2-4 대기");
            Debug.Log("[DevPanel] " + toggle.Invoke(DefenseDevWindow.Instance, null));
            went =(string)jump.Invoke(DefenseDevWindow.Instance, new object[] { true, "1-3" });
            yield return Seconds(.5);
            at = battle.Simulation;
            Expect(went == "1-3 대기로 이동" && at.Setup.Stage == 1 && at.WaveIndex == 2 && at.Phase == BattlePhase.Ready && at.Robots.Count == 0 && at.Options.tutorial,
                $"S-W 1-3 with the lessons on: they stay on · {went} · {at.Setup.Stage}-{at.WaveIndex + 1} {at.Phase}, robots {at.Robots.Count}, tutorial {at.Options.tutorial}");
        }
    }
}
