using System.Collections;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-03 Stage 4's server room map (StageFourMap): 4-1's home view with the goal bar up (the spot that fits the map
    // between the goal bar and the robot dock logged), its first wave running, and a closer look at the monitoring screen and the disk stack.
    // TestResults/Editor/stage4map/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunStage4Map -logFile stage4.log
    public static partial class ScreenTour
    {
        public static void RunStage4Map() => Start("TestResults/Editor/stage4map", Stage4Map());

        static IEnumerator Stage4Map()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DevTest.PlayDefense(4, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 300);
            yield return Seconds(4);
            var target = Object.FindFirstObjectByType<TargetView>(FindObjectsInactive.Include);
            if (target && !target.Shown) target.Show("큐에 들어온 순서대로 적을 처리하기");
            yield return Seconds(1);
            var camera = DevTest.Battle.BattleCamera;
            var bar = new Vector3[4]; target.Bar.GetWorldCorners(bar);
            float barBottom = bar.Min(c => c.y), dockTop = 0;
            foreach (var g in Object.FindFirstObjectByType<DeckView>().GetComponentsInChildren<Graphic>())
            { var c = new Vector3[4]; g.rectTransform.GetWorldCorners(c); if (c.Min(p => p.y) < 200) dockTop = Mathf.Max(dockTop, c.Max(p => p.y)); }
            var map = Object.FindAnyObjectByType<ModularMapRoot>();
            var corners = map.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) && !r.GetComponentInParent<BlueprintBackdrop>())
                .SelectMany(r => Enumerable.Range(0, 8).Select(i => r.bounds.center + Vector3.Scale(r.bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))).ToArray();
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var p in corners) { Vector2 v = camera.WorldToScreenPoint(p); min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
            var free = Rect.MinMaxRect(40, dockTop + 24, Screen.width - 40, barBottom - 24);
            var fitted = Fit(camera, corners, free);
            Debug.Log($"[Stage4Map] map {map.name} camera {camera.transform.position.ToString("F4")} bar bottom {barBottom} dock top {dockTop} map on screen {min}..{max}" +
                $" fitted {fitted.x.ToString("R")},{fitted.y.ToString("R")},{fitted.z.ToString("R")} routes " +
                string.Join(" | ", DevTest.Sim.Setup.Routes.Select(r => string.Join(" ", r.Points.Select(q => $"({q.X:0.0},{q.Y:0.0})")))));
            yield return Shot("4-1_home");

            DevTest.AutoDeploy(); DevTest.Battle.StartBattle();
            yield return Seconds(9);
            yield return Shot("4-1_wave");

            // Closer: the camera control off, the camera nearer the monitoring screen along its own angle.
            var control = PlayerCamera; if (control) control.enabled = false;
            var screen = map.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Server_Monitor"));
            camera.transform.position = screen.position + Vector3.right * 2.4f - camera.transform.forward * 10;
            DevTest.Battle.TogglePause();
            yield return Seconds(1);
            yield return Shot("4-1_closeup");
            ShaderUtil.allowAsyncCompilation = async;
        }

        // The camera position, at its own angle and lens, that puts every point inside the free pixel rect (StageOneMap.Fit's way).
        static Vector3 Fit(Camera camera, Vector3[] corners, Rect free)
        {
            var rotation = camera.transform.rotation;
            Vector3 forward = rotation * Vector3.forward, right = rotation * Vector3.right, up = rotation * Vector3.up;
            var center = corners.Aggregate(Vector3.zero, (sum, p) => sum + p) / corners.Length;
            var pixels = camera.pixelRect;
            var want = Rect.MinMaxRect((free.xMin - pixels.x) / pixels.width, (free.yMin - pixels.y) / pixels.height, (free.xMax - pixels.x) / pixels.width, (free.yMax - pixels.y) / pixels.height);
            var saved = camera.transform.position;
            float tanY = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f), tanX = tanY * camera.aspect, distance = 30;
            Vector2 shift = Vector2.zero;
            for (int pass = 0; pass < 40; pass++)
            {
                camera.transform.position = center - forward * distance + right * shift.x + up * shift.y;
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                foreach (var corner in corners) { Vector2 v = camera.WorldToViewportPoint(corner); min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
                var offset = (min + max) * .5f - want.center;
                shift += new Vector2(offset.x * 2 * distance * tanX, offset.y * 2 * distance * tanY);
                distance *= Mathf.Max((max.x - min.x) / want.width, (max.y - min.y) / want.height);
            }
            var fitted = camera.transform.position;
            camera.transform.position = saved;
            return fitted;
        }
    }
}
