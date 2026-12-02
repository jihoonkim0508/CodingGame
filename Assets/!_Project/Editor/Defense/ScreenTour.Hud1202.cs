using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-02 battle HUD and flow: the dock's strip without "Esc 메뉴", 웨이브 재시작 (bottom right), Esc during the title
    // intro, no confetti on the stage's victory, the reward window's scroll hint, the F1 panel's 캐싱 button.
    // TestResults/Editor/hud1202/NN_*.png and Report/2026-12-02_*.png. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunHud1202 -logFile hud.log
    public static partial class ScreenTour
    {
        public static void RunHud1202() => Start("TestResults/Editor/hud1202", Hud1202());

        static void ToReport(string name, string shotName) // the last shot, as is
        {
            string full = Path.Combine(folder, $"{shot:00}_{shotName}.png");
            if (File.Exists(full)) File.Copy(full, $"Report/2026-12-02_{name}.png", true);
        }
        static void ToReportBottom(string name, string shotName, int rows)
        {
            string full = Path.Combine(folder, $"{shot:00}_{shotName}.png");
            if (!File.Exists(full)) return;
            var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(full));
            var crop = new Texture2D(image.width, rows, TextureFormat.RGB24, false);
            crop.SetPixels(image.GetPixels(0, 0, image.width, rows)); crop.Apply();
            File.WriteAllBytes($"Report/2026-12-02_{name}.png", crop.EncodeToPNG());
            Object.DestroyImmediate(image); Object.DestroyImmediate(crop);
        }

        static IEnumerator Hud1202()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            Directory.CreateDirectory("Report");
            // 1. Esc in the title intro: during the team logo and during the armies' entrance.
            DevTest.PlayTitle();
            yield return Until(() => EditorApplication.isPlaying && Object.FindFirstObjectByType<CodingGame.TitleScreen.TitlePresentation>() && !GameFlow.Loading, 60);
            var title = Object.FindFirstObjectByType<CodingGame.TitleScreen.TitlePresentation>();
            yield return Seconds(1.2);
            yield return PressEsc();
            Debug.Log($"[Hud] title splash phase (ready {title.IsReady}, elapsed {title.Elapsed:0.0}): {MenuState()}");
            yield return Shot("title_splash_esc");
            yield return PressEsc();
            yield return Seconds(1);
            Debug.Log($"[Hud] title after second Esc: {MenuState()}");
            yield return Until(() => title.Elapsed > title.FactionsStart + 1.5f, 30);
            yield return PressEsc();
            Debug.Log($"[Hud] title entrance phase (ready {title.IsReady}, elapsed {title.Elapsed:0.0}): {MenuState()}");
            yield return Shot("title_entrance_esc");
            ToReport("타이틀 애니메이션 중 Esc 메뉴", "title_entrance_esc");
            yield return PressEsc();

            // 2. 2-1: dock strip, 웨이브 재시작.
            yield return Ready(2, 1);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            DevTest.AutoDeploy();
            yield return Seconds(.8);
            Debug.Log($"[Hud] prep: CanRestartWave {battle.CanRestartWave}");
            yield return Shot("prep");
            ToReportBottom("하단 독 Esc 메뉴 글자 뺌", "prep", 300);
            battle.StartBattle();
            yield return Seconds(4);
            var restart = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(b => b.name == "RestartWave");
            Debug.Log($"[Hud] fighting: phase {sim.Phase} wave {sim.WaveIndex} enemies {sim.Enemies.Count(e => e.Active)} restart active {restart.gameObject.activeInHierarchy} rect {R((RectTransform)restart.transform)} CanRestartWave {battle.CanRestartWave}");
            yield return Shot("fighting_restart");
            ToReport("웨이브 재시작 버튼 (오른쪽 아래)", "fighting_restart");
            restart.onClick.Invoke();
            yield return Seconds(1.5);
            sim = battle.Simulation;
            Debug.Log($"[Hud] after restart: phase {sim.Phase} wave {sim.WaveIndex} robots {sim.Robots.Count} enemies {sim.Enemies.Count(e => e.Active)} restart active {restart.gameObject.activeInHierarchy} status \"{battle.StatusMessage}\"");
            yield return Shot("after_restart");
            battle.StartBattle();
            yield return Seconds(3);
            Debug.Log($"[Hud] second run: phase {sim.Phase} enemies {sim.Enemies.Count(e => e.Active)}");

            // 3. F1 panel with 캐싱 in a lesson battle.
            DevTest.PlayDefense(1, 1, true);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(6);
            battle = DevTest.Battle;
            if (tourKeyboard == null) tourKeyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("TourKeyboard");
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(tourKeyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F1));
            yield return Seconds(.2);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(tourKeyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return Seconds(.8);
            Debug.Log("[Hud] F1: developer mode " + battle.DeveloperMode);
            yield return Shot("f1_panel");
            ToReport("F1 패널 캐싱 버튼", "f1_panel");
            var window = Object.FindFirstObjectByType<DefenseDevWindow>();
            var cache = typeof(DefenseDevWindow).GetMethod("Cache", BindingFlags.NonPublic | BindingFlags.Instance);
            Debug.Log("[Hud] 캐싱 press 1: " + cache.Invoke(window, null) + $" | recording {DefenseBattle.Recording != null}");
            yield return Seconds(1);
            yield return Shot("f1_recording");
            var recording = DefenseBattle.StopRecording();
            Debug.Log("[Hud] cache write: " + PlayCacheStore.Write(recording, "TestResults/Editor/hud1202/cache"));

            // 4. 1-5: the stage's last wave: no confetti on the victory, the reward window's hint.
            DevTest.PlayDefense(1, 5, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            Debug.Log($"[Hud] 1-5 ended: {DevTest.Sim.Phase}");
            yield return Seconds(.7);
            yield return Shot("victory");
            ToReport("승리 순간 폭죽 없음", "victory");
            yield return Seconds(4);
            var scroll = Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(s => s.name == "RewardScroll");
            Debug.Log($"[Hud] reward scroll {(scroll ? $"content {scroll.content.rect.height:0} viewport {scroll.viewport.rect.height:0} pos {scroll.verticalNormalizedPosition:0.00}" : "none")}");
            yield return Shot("reward_top");
            ToReport("보상창 아래로 더 있다는 표시", "reward_top");
            if (scroll) { scroll.verticalNormalizedPosition = .5f; yield return Seconds(.5); yield return Shot("reward_mid"); scroll.verticalNormalizedPosition = 0; yield return Seconds(.6); yield return Shot("reward_end"); }
            ShaderUtil.allowAsyncCompilation = async;
        }
    }
}
