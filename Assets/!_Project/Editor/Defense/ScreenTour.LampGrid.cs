using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 2026-12-03 '조명에서 빛이랑 모델링 떨어져있네' and '회전할때 그리드 ... 안보이는데': each desk lamp close up (stages 1-3's
    // battle maps, the stage map's workshop island; stage 4 has none), its glow's box against its shade's logged as "[Lamp]",
    // and the blueprint grid on stages 1 and 4 at the home view and turned (yaw 90°, 180°, tilted to the orbit's lowest 15°,
    // that zoomed out, straight down zoomed out). Report/2026-12-03/2026-12-03_조명·그리드 - <title> 전|후.png, 1920x1080.
    // Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunLampGridAfter -logFile lampgrid.log
    public static partial class ScreenTour
    {
        const string LampGridReport = "C:/Dev/CodingGame/Report/2026-12-03";
        static string lampGridPhase;
        public static void RunLampGridBefore() { lampGridPhase = "전"; DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/lampgrid", LampGrid()); }
        public static void RunLampGridAfter() { lampGridPhase = "후"; DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/lampgrid", LampGrid()); }

        // The scene camera's own picture (no HUD), as the Game view's frame did not come in batchmode with the screen off.
        static IEnumerator LampGridShot(string title, Camera camera = null)
        {
            yield return null;
            var png = EditorCapture.Render(camera ? camera : View, 1920, 1080, false, 4);
            File.WriteAllBytes(Path.Combine(folder, $"{++shot:00}_{title}.png"), png);
            Directory.CreateDirectory(LampGridReport);
            File.WriteAllBytes(Path.Combine(LampGridReport, $"2026-12-03_조명·그리드 - {title} {lampGridPhase}.png"), png);
        }

        static IEnumerator LampGrid()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            foreach (int stage in new[] { 1, 2, 3, 4 })
            {
                yield return Ready(stage, 1);
                yield return Seconds(2); // the props' build glow gone
                var map = DevTest.Battle.CoreModel.GetComponentInParent<ModularMapRoot>();
                if (stage == 1 || stage == 4)
                {
                    var player = PlayerCamera; var centre = Pivot();
                    var mid = new Vector2(Screen.width / 2f, Screen.height / 2f);
                    Debug.Log($"[Grid] stage {stage} fov {View.fieldOfView:0.0} far {View.farClipPlane}");
                    yield return LampGridShot($"그리드 {stage}스테이지 기본 시점");
                    player.Orbit(centre, 90, 0); yield return Seconds(.6);
                    yield return LampGridShot($"그리드 {stage}스테이지 90도 회전");
                    player.Orbit(centre, 90, 0); yield return Seconds(.6);
                    yield return LampGridShot($"그리드 {stage}스테이지 180도 회전");
                    player.Orbit(centre, 45, -90); yield return Seconds(.6);
                    yield return LampGridShot($"그리드 {stage}스테이지 225도 회전 낮게 기울임");
                    player.ZoomAt(mid, 10); yield return Seconds(.8);
                    yield return LampGridShot($"그리드 {stage}스테이지 낮게 기울임 최대 축소");
                    player.Orbit(centre, 0, 90); yield return Seconds(.6);
                    yield return LampGridShot($"그리드 {stage}스테이지 위에서 내려봄 최대 축소");
                    var quad = map.GetComponentInChildren<BlueprintBackdrop>();
                    Debug.Log($"[Grid] stage {stage} last view: backdrop at {quad.transform.position} size {quad.GetComponent<Renderer>().bounds.size}");
                }
                foreach (var lamp in map.GetComponentsInChildren<Transform>().Where(t => t.name == "Lamp"))
                    yield return LampClose(lamp, $"{stage}스테이지");
            }

            // The stage map's workshop island has a desk lamp of its own (StageSelectionModels.Workshop).
            DevTest.PlayStageMap();
            MeshFilter Glow() => Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).FirstOrDefault(f => f.sharedMesh && f.sharedMesh.name == "Stage1_Theme_AmberGlow");
            yield return Until(() => EditorApplication.isPlaying && !GameFlow.Loading && Glow(), 120);
            yield return Seconds(3);
            var island = Glow().transform; // its parts lie in the island model's own frame (StageSelectionModels.Workshop)
            var camera = Camera.main;
            foreach (var b in camera.GetComponents<MonoBehaviour>()) b.enabled = false;
            var at = island.TransformPoint(new Vector3(-1.68f, 1.8f, .9f));
            float size = island.lossyScale.x;
            camera.transform.position = at + island.rotation * new Vector3(0, .35f, -2.4f) * size;
            camera.transform.LookAt(at);
            yield return Seconds(.5);
            yield return LampGridShot("스테이지 선택 섬 책상 조명", camera);
            ShaderUtil.allowAsyncCompilation = async;
        }

        // The camera control off, the camera in front of the lamp (its own -z, where the shade's tilt shows side on) at the shade's
        // height, higher and to the side, and from below into the shade.
        static IEnumerator LampClose(Transform lamp, string where)
        {
            var glow = lamp.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "AmberGlow");
            var shade = lamp.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Orange");
            if (!glow || !shade) { Debug.LogWarning($"[Lamp] {where} {lamp.name}: no AmberGlow/Orange part"); yield break; }
            Debug.Log($"[Lamp] {where}: glow {glow.bounds.min.ToString("F2")}..{glow.bounds.max.ToString("F2")} shade {shade.bounds.min.ToString("F2")}..{shade.bounds.max.ToString("F2")}");
            var control = PlayerCamera; if (control) control.enabled = false;
            var at = lamp.TransformPoint(new Vector3(-.6f, 2.3f, .1f));
            View.transform.position = at + lamp.rotation * new Vector3(.3f, -.1f, -3.4f) * lamp.lossyScale.x;
            View.transform.LookAt(at);
            yield return Seconds(.4);
            yield return LampGridShot($"{where} 책상 조명");
            View.transform.position = at + lamp.rotation * new Vector3(-1.4f, .9f, -2.8f) * lamp.lossyScale.x;
            View.transform.LookAt(at);
            yield return Seconds(.4);
            yield return LampGridShot($"{where} 책상 조명 위에서");
            View.transform.position = at + lamp.rotation * new Vector3(.4f, -1.5f, -2.4f) * lamp.lossyScale.x;
            View.transform.LookAt(at);
            yield return Seconds(.4);
            yield return LampGridShot($"{where} 책상 조명 아래에서");
            if (control) control.enabled = true;
        }
    }
}
