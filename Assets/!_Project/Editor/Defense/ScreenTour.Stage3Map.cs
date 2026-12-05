using System.Collections;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 2026-12-05 Stage 3's factory map (StageThreeMap): 3-1's home view, its first wave running on the conveyor, and a closer look
    // at the gate end of the line. TestResults/Editor/stage3map/NN_*.png, 1920x1080, the battle camera drawn on its own (no HUD), so a
    // locked screen that leaves the Game view undrawn still gets its pictures. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunStage3Map -logFile stage3.log
    public static partial class ScreenTour
    {
        public static void RunStage3Map() => Start("TestResults/Editor/stage3map", Stage3Map());

        static IEnumerator Stage3Map()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DevTest.PlayDefense(3, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 300);
            yield return Seconds(4);
            var map = Object.FindAnyObjectByType<ModularMapRoot>();
            Debug.Log($"[Stage3Map] map {map.name} routes " +
                string.Join(" | ", DevTest.Sim.Setup.Routes.Select(r => string.Join(" ", r.Points.Select(q => $"({q.X:0.0},{q.Y:0.0})")))));
            yield return Photo("3-1_home");

            DevTest.AutoDeploy(); DevTest.Battle.StartBattle();
            yield return Seconds(9);
            yield return Photo("3-1_wave");

            // Closer: the camera control off, the camera nearer the gate and the first bend along its own angle.
            var control = PlayerCamera; if (control) control.enabled = false;
            var camera = DevTest.Battle.BattleCamera;
            var gate = map.GetComponentsInChildren<Transform>(true).First(t => t.name == "ErrorGate");
            camera.transform.position = gate.position + Vector3.right * 6f + Vector3.forward * 2f - camera.transform.forward * 15;
            DevTest.Battle.TogglePause();
            yield return Seconds(1);
            yield return Photo("3-1_closeup");
            ShaderUtil.allowAsyncCompilation = async;
        }

        static IEnumerator Photo(string name)
        {
            yield return null;
            string path = System.IO.Path.Combine(folder, $"{++shot:00}_{name}.png");
            EditorCapture.Render(DevTest.Battle.BattleCamera, 1920, 1080, false, 4); // the first draw of a new material came out flat orange/cream
            System.IO.File.WriteAllBytes(path, EditorCapture.Render(DevTest.Battle.BattleCamera, 1920, 1080, false, 4));
            Debug.Log("[Stage3Map] " + path);
        }
    }
}
