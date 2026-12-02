using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CodingGame.Defense.Editor
{
    // The map's build animation as the player meets it on entering a battle (2026-12-02: floor, road, props, gate, core, then
    // the core's bar), recorded from under the loading screen to a moment after the build. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunMapBuild -logFile build.log
    // TestResults/Editor/mapbuild/stageN.mp4 (1920x1080, 30 fps); the log gives the second the loading screen lifted and the
    // second the build ended, for cutting. The run fails if the core's bar shows while the map builds, or if a prop's
    // footprint in the battle's rules is not the one of the built map.
    public static partial class ScreenTour
    {
        public static void RunMapBuild() => Start("TestResults/Editor/mapbuild", MapBuildClips());
        static IEnumerator MapBuildClips()
        {
            // The first entry compiles the scene's shaders: not recorded.
            foreach (var (stage, name) in new[] { (1, null), (1, "stage1"), (2, "stage2") }) yield return MapBuildClip(stage, name, null);
        }
        // before: called with the map's build while the loading screen still covers it.
        static IEnumerator MapBuildClip(int stage, string name, System.Action<MapBuildSequence> before)
        {
            DefenseSelectionCamera.InputLocked = true;
            if (EditorApplication.isPlaying)
            {
                GameFlow.LoadScene(GameFlow.TitleScene);
                yield return Until(() => SceneManager.GetActiveScene().name == GameFlow.TitleScene, 60);
                yield return Seconds(1);
                yield return Until(() => !GameFlow.Loading, 60);
                SceneManager.LoadScene(GameFlow.DefenseScene);
            }
            else DevTest.PlayDefense(stage, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready, 120);
            double began = EditorApplication.timeSinceStartup;
            if (name != null) Begin(name);
            // The scene opens on Stage 1 here (no stage picked on the stage map) and its map's build has begun: the stage asked
            // for, with its map's build from the start as when the stage map enters it.
            MapBuildSequence.BeginStageEntry();
            DevTest.PlayDefense(stage, 1, true, Sandbox);
            var build = DevTest.Battle.CoreModel.GetComponentInParent<MapBuildSequence>();
            bool covered = GameFlow.Loading && build.IsAnimating;
            before?.Invoke(build);
            yield return Until(() => !GameFlow.Loading, 120);
            var bar = Object.FindFirstObjectByType<DefenseCoreHealthBar>();
            double lifted = EditorApplication.timeSinceStartup; bool early = false;
            while (build.IsAnimating && EditorApplication.timeSinceStartup < lifted + 30) { early |= bar.Shown.enabled; yield return null; }
            double built = EditorApplication.timeSinceStartup;
            yield return Seconds(1.5);
            if (name != null) End();
            var map = build.GetComponent<ModularMapRoot>();
            var boxes = ((IEnumerable<Bounds>)typeof(DefenseBattle).GetMethod("MapProps", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { map })).ToArray();
            var rules = DevTest.Sim.Setup.Obstacles;
            int off = boxes.Count(b => !rules.Any(o => Mathf.Abs(o.Min.X - b.min.x) + Mathf.Abs(o.Min.Y - b.min.z) + Mathf.Abs(o.Max.X - b.max.x) + Mathf.Abs(o.Max.Y - b.max.z) < .05f));
            Debug.Log($"[ScreenTour] map build {name ?? "(warm-up)"}: stage {stage}, map {map.name}, {build.duration} s set, loading lifted at {lifted - began:0.00} s, " +
                $"built at {built - began:0.00} s ({built - lifted:0.00} s), covered at the start {covered}, bar shown while building {early}, bar shown after {bar.Shown.enabled}, " +
                $"{off} of {boxes.Length} prop footprints differ from the rules'\n" +
                string.Join("\n", map.transform.Cast<Transform>().Select(g => $"  {g.name}: " + string.Join(", ", g.Cast<Transform>().GroupBy(p => p.name).Select(p => p.Count() > 1 ? p.Key + " x" + p.Count() : p.Key)) +
                    (g.GetComponentsInChildren<Renderer>(true).Any(r => r.isPartOfStaticBatch) ? " [static batch]" : ""))));
            if (!covered || early || !bar.Shown.enabled || off > 0) failed = true;
        }
    }
}
