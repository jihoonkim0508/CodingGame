using System.Collections;
using System.Reflection;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The title and the stage map as the player first meets them, held still so two runs can be compared pixel by pixel
    // (UI modules phase 2, 2026-11-29: the screens before and after their UI became modules). Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunScreens -logFile screens.log
    // TestResults/Editor/screens/NN_*.png, 1920x1080: the title after its intro, the map on a new game, the map with stage 1
    // cleared (a developer preview). Everything that moves is put at the same moment in every run (HoldStill).
    public static partial class ScreenTour
    {
        public static void RunScreens() => Start("TestResults/Editor/screens", Screens());
        // The edit scenes (Scenes/Edit/Robots, Enemies) in Play, as their camera shows them.
        public static void RunEditScenes() => Start("TestResults/Editor/edit-scenes", EditScenes());
        static IEnumerator EditScenes()
        {
            foreach (var path in new[] { UIScreenModules.RobotsScene, UIScreenModules.EnemiesScene })
            {
                DevTest.PlayScene(path);
                yield return Until(() => UnityEditor.EditorApplication.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == path && !GameFlow.Loading, 120);
                yield return Seconds(2);
                yield return Shot(System.IO.Path.GetFileNameWithoutExtension(path));
            }
        }

        // The coding-experience question after 게임 시작, 튜토리얼 필요 없어요 picked (2026-12-05: the fourth card turns the lessons off).
        public static void RunTitleExperience()
        {
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "ScreenTour"); // batchmode too, as GlobalDefChecks
            Start("TestResults/Editor/title-experience", TitleExperience());
        }
        static IEnumerator TitleExperience()
        {
            DevTest.PlayTitle();
            yield return Until(() => UnityEditor.EditorApplication.isPlaying && !GameFlow.Loading, 120);
            var title = Object.FindFirstObjectByType<TitleScreen.TitlePresentation>();
            yield return Until(() => title && title.IsReady, 60);
            var view = System.Linq.Enumerable.First(Object.FindObjectsByType<TitleScreen.TitleExperienceView>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                v => !v.GetComponentInParent<global::CodingGame.UI.EscMenuView>(true)); // not the Esc menu's copy (레벨 재선택)
            view.Show(true); view.Level(3).onClick.Invoke();
            yield return Seconds(1);
            yield return Shot("title_experience");
        }

        static IEnumerator Screens()
        {
            DevTest.PlayTitle();
            yield return Until(() => UnityEditor.EditorApplication.isPlaying && !GameFlow.Loading, 120);
            var title = Object.FindFirstObjectByType<TitleScreen.TitlePresentation>();
            yield return Until(() => title && title.IsReady, 60);
            yield return Seconds(1);
            yield return HoldStill();
            yield return Shot("title");
            LetGo();

            DevTest.PlayStageMap();
            yield return Until(() => !GameFlow.Loading && Object.FindFirstObjectByType<StageMap.StageMapController>(), 120);
            yield return Seconds(3);
            yield return HoldStill();
            yield return Shot("stage_map");
            LetGo();
            StageMap.StageProgress.MarkClearedForPreview(1);
            var map = Object.FindFirstObjectByType<StageMap.StageMapController>();
            typeof(StageMap.StageMapController).GetMethod("RefreshNodes", Any).Invoke(map, null);
            yield return Seconds(2);
            yield return HoldStill();
            yield return Shot("stage_map_cleared_1");
            LetGo();
        }

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        // The game's clock stopped at 100 s (the map's bob, pulses and glitches), every motion clock on the title held at 20 s
        // (Pin), each particle system run again from seed 1 to 5 s and paused; then a few frames to draw it.
        static IEnumerator HoldStill()
        {
            GameClock.Pause(true);
            var pausedAt = (float)typeof(GameClock).GetField("pausedAt", Any).GetValue(null);
            typeof(GameClock).GetField("pausedTotal", Any).SetValue(null, pausedAt - 100f);
            new GameObject("ScreenTour pin").AddComponent<Pin>();
            foreach (var particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.useAutoRandomSeed = false; particles.randomSeed = 1;
                particles.Simulate(5, false, true, true);
            }
            for (int frame = Time.frameCount; Time.frameCount < frame + 4;) yield return null;
            Debug.Log($"[ScreenTour] held still: GameClock {GameClock.Now:0.000}");
        }
        static void LetGo()
        {
            foreach (var pin in Object.FindObjectsByType<Pin>(FindObjectsSortMode.None)) Object.Destroy(pin.gameObject);
            GameClock.Pause(false);
            foreach (var particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) particles.Play(false);
        }
        // First in every frame: each motion clock (MotionTime, idleTime) set to 20 s less this frame's step, which its own
        // Update then adds, so every frame draws 20 s whatever the frame time was.
        [DefaultExecutionOrder(-10000)]
        sealed class Pin : MonoBehaviour
        {
            void Update()
            {
                foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    foreach (var name in new[] { "MotionTime", "idleTime" }) SetFloat(behaviour, name, 20 - Time.unscaledDeltaTime);
            }
        }
        static void SetFloat(object target, string name, float value)
        {
            for (var type = target.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                var property = type.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (property != null && property.PropertyType == typeof(float) && property.GetSetMethod(true) != null) { property.SetValue(target, value); return; }
                var field = type.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (field != null && field.FieldType == typeof(float)) { field.SetValue(target, value); return; }
            }
        }
    }
}
