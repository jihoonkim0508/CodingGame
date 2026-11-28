using System.Collections;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The battle's world modules (2026-11-29, WorldModules: the camera rig, the core, the workshop map and Stage 1's map): the
    // battle at rest at 1-1 (Stage 1's map), 2-1 and 3-1 (the workshop map), with the core and its bar, held still for
    // a pixel comparison before and after the modules. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunWorldModules -logFile world.log
    // RunWorldModulesEdited does it with one change made in each module's prefab (WorldModules.Edits) and puts them back.
    // TestResults/Editor/world(-edited)/NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunWorldModules() => Start("TestResults/Editor/world", WorldShots(false));
        public static void RunWorldModulesEdited() => Start("TestResults/Editor/world-edited", WorldShots(true));
        static IEnumerator WorldShots(bool edited)
        {
            DefenseSelectionCamera.InputLocked = true;
            var restore = edited ? WorldModules.Edits() : null;
            try
            {
                foreach (var (stage, wave) in new[] { (1, 1), (2, 1), (3, 1) })
                {
                    DevTest.PlayDefense(stage, wave, true, Sandbox);
                    yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                    yield return Until(() => !Object.FindObjectsByType<MapBuildSequence>(FindObjectsSortMode.None).Any(b => b.IsAnimating), 30);
                    yield return Seconds(1.5);
                    yield return HoldWorld();
                    var bar = Object.FindFirstObjectByType<DefenseCoreHealthBar>();
                    var camera = DevTest.Battle.BattleCamera;
                    Debug.Log($"[ScreenTour] {stage}-{wave}: map {Object.FindObjectsByType<ModularMapRoot>(FindObjectsSortMode.None).Single().name}, camera {camera.transform.position} fov {camera.fieldOfView}, " +
                        $"core {DevTest.Battle.CoreModel.position}, bar {bar.Shown.enabled} at {bar.Shown.bounds.center}");
                    yield return Shot($"{stage}-{wave}");
                    LetGo();
                }
            }
            finally { restore?.Invoke(); }
        }
        // HoldStill, and every animator at the start of its state and stopped (the robots' idle).
        static IEnumerator HoldWorld()
        {
            foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                animator.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0); animator.Update(0); animator.speed = 0;
            }
            yield return HoldStill();
        }
    }
}
