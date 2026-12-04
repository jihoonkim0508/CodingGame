using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-04 ('웨이브재시작 ... 우측하단으로 내려', '우측상단의 버튼들 ... 오른쪽에 붙여. 패딩은 좌측이랑 똑같이'): 웨이브 재시작 back at
    // the bottom right, pause/speed 24 from the right edge as the next-wave panel is from the left. A 2-1 battle with 웨이브
    // 재시작 shown, captured at 1920x1080, then a layout sweep: the HUD canvases turned world-space at each window's canvas size
    // (1920x1080 reference, match 0.5), every campaign goal put in the bar in turn, and the real controllers left to place the
    // bar and the row. "[Hud1204]" lines; "MEETS" marks a failure. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunHudRestart1204 -logFile hud.log
    public static partial class ScreenTour
    {
        public static void RunHudRestart1204() => Start("TestResults/Editor/hud1204", HudRestart1204());

        static readonly Vector2Int[] Hud1204Windows = {
            new(2560, 1440), new(1920, 1080), new(1280, 720), new(1920, 1200), new(1600, 1200), new(1280, 1024), new(1024, 768), new(900, 1000) };

        static Rect WorldRect(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
        static Rect Grow(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);

        static IEnumerator HudRestart1204()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            yield return Ready(2, 1);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            DevTest.AutoDeploy();
            yield return Seconds(.8);
            battle.StartBattle();
            yield return Seconds(4);
            var restart = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(b => b.name == "RestartWave");
            var waveView = Object.FindFirstObjectByType<WaveView>();
            var combat = Private<RectTransform>(waveView, "combat");
            var header = Object.FindFirstObjectByType<HeaderView>(FindObjectsInactive.Include);
            var info = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name == "Info").ToArray();
            // Batchmode has no Game view: the recorder draws the frame at 1920x1080 (the HUD canvases on its camera) and keeps one still.
            PlayRecorder.Start(Path.Combine(folder, "fighting.mp4"), 1920, 30);
            yield return Seconds(.5);
            Debug.Log($"[Hud1204] fighting: phase {sim.Phase} CanRestartWave {battle.CanRestartWave} restart active {restart.gameObject.activeInHierarchy} rect {R((RectTransform)restart.transform)}, row {R(combat)} shown {combat.gameObject.activeInHierarchy}, header {R(header.Bar)}");
            Debug.Log($"[Hud1204] objects named Info: {(info.Length == 0 ? "none" : string.Join(", ", info.Select(r => $"{UiPath(r)} active {r.gameObject.activeInHierarchy}")))}");
            yield return Still("fighting");
            Debug.Log("[Hud1204] " + PlayRecorder.Stop());
            const string report = "C:/Dev/CodingGame/Report/2026-12-04";
            Directory.CreateDirectory(report);
            File.Copy(Path.Combine(folder, $"{shot:00}_fighting.png"), $"{report}/전투 HUD - 일시정지·배속 오른쪽 붙임, 웨이브 재시작 우측 하단.png", true);
            yield return Seconds(.5);

            // The sweep, paused (the row stays up while paused).
            battle.TogglePause();
            yield return Seconds(.5);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (var c in canvases)
            {
                var scaler = c.GetComponent<CanvasScaler>();
                bool same = scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution == new Vector2(1920, 1080) && Mathf.Approximately(scaler.matchWidthOrHeight, .5f);
                Debug.Log($"[Hud1204] canvas {c.name}: {(same ? "1920x1080 match .5" : scaler ? $"{scaler.uiScaleMode} {scaler.referenceResolution} {scaler.matchWidthOrHeight}" : "no scaler")}");
            }
            var hud = canvases.Where(c => c.GetComponent<CanvasScaler>() is CanvasScaler s && s.referenceResolution == new Vector2(1920, 1080)).ToArray();
            foreach (var c in hud) { c.GetComponent<CanvasScaler>().enabled = false; c.renderMode = RenderMode.WorldSpace; var r = (RectTransform)c.transform; r.pivot = new Vector2(.5f, .5f); r.position = Vector3.zero; r.rotation = Quaternion.identity; r.localScale = Vector3.one; }
            var lesson = sim.Lesson; string was = lesson.goal;
            var goals = sim.Setup.Progression.lessons.Where(l => !string.IsNullOrEmpty(l.goal)).Select(l => (name: $"{l.stage}-{l.wave}", l.goal)).ToArray();
            var goalView = Object.FindFirstObjectByType<TargetView>(FindObjectsInactive.Include);
            var bossHolder = Object.FindFirstObjectByType<DefenseBossBar>(FindObjectsInactive.Include);
            var restartRect = (RectTransform)restart.transform;
            int failures = 0;
            foreach (var window in Hud1204Windows)
            {
                float scale = Mathf.Sqrt(window.x / 1920f * (window.y / 1080f));
                var size = new Vector2(window.x / scale, window.y / scale);
                foreach (var c in hud) ((RectTransform)c.transform).sizeDelta = size;
                int lowestGoal = 0; float lowest = float.MaxValue, minGap = float.MaxValue; string worst = "";
                foreach (var (name, goal) in goals)
                {
                    lesson.goal = goal;
                    yield return null; yield return null;
                    Canvas.ForceUpdateCanvases();
                    var row = WorldRect(combat); var bar = goalView.Shown ? WorldRect(goalView.Bar) : Rect.zero; var top = WorldRect(header.Bar);
                    var plate = bossHolder ? WorldRect((RectTransform)bossHolder.transform) : Rect.zero;
                    // BelowBoss acts only while the plate shows: the row as it would sit then (WaveController.BelowBoss's rule).
                    var withBoss = row;
                    if (bossHolder && row.Overlaps(Grow(plate, 8))) { float down = row.yMax - plate.yMin + 8; withBoss.y -= down; }
                    var bad = new List<string>();
                    if (goalView.Shown && row.Overlaps(bar)) bad.Add($"goal bar {bar}");
                    if (goalView.Shown) minGap = Mathf.Min(minGap, bar.yMin - row.yMax); // the bar bobs 2 over its resting place, 8 above the row
                    if (row.Overlaps(top)) bad.Add($"header {top}");
                    foreach (var i in info.Where(i => i.gameObject.activeInHierarchy)) if (row.Overlaps(WorldRect(i))) bad.Add("i");
                    if (bossHolder && withBoss.Overlaps(plate)) bad.Add($"boss plate {plate}");
                    if (goalView.Shown && withBoss.Overlaps(bar)) bad.Add("goal bar (boss shown)");
                    if (bad.Count > 0) { failures++; Debug.Log($"[Hud1204] {window.x}x{window.y} {name}: row {row} MEETS {string.Join(", ", bad)}"); }
                    if (row.yMin < lowest) { lowest = row.yMin; worst = name; }
                    if (bossHolder && row.Overlaps(Grow(plate, 8))) lowestGoal++;
                }
                lesson.goal = was;
                yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                var rowNow = WorldRect(combat); var plateNow = bossHolder ? WorldRect((RectTransform)bossHolder.transform) : Rect.zero;
                Debug.Log($"[Hud1204] {window.x}x{window.y}: canvas {size.x:0}x{size.y:0}, row x {rowNow.xMin - size.x / 2:0}..{rowNow.xMax - size.x / 2:0} (right inset {size.x / 2 - rowNow.xMax:0}), " +
                    $"boss plate x {plateNow.xMin:0}..{plateNow.xMax:0} from the middle; goals that put the row level with the plate (BelowBoss needed): {lowestGoal} of {goals.Length}; lowest row with {worst}; least gap under the goal bar {minGap:0.0}");
                // Bottom right: what 웨이브 재시작 meets (its own parts and the full-screen layers left out).
                var at = WorldRect(restartRect); float screenArea = size.x * size.y;
                var hits = Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None)
                    .Where(g => g.isActiveAndEnabled && !g.transform.IsChildOf(restartRect) && !restartRect.IsChildOf(g.transform) && g.canvas && hud.Contains(g.canvas.rootCanvas))
                    .Where(g => g.color.a > .01f || g.raycastTarget)
                    .Select(g => (g, r: WorldRect(g.rectTransform))).Where(x => x.r.width * x.r.height < screenArea * .25f && x.r.Overlaps(at)).ToArray();
                Debug.Log($"[Hud1204] {window.x}x{window.y}: 웨이브 재시작 x {at.xMin - size.x / 2:0}..{at.xMax - size.x / 2:0} from the right, y {at.yMin + size.y / 2:0}..{at.yMax + size.y / 2:0} from the bottom; meets {(hits.Length == 0 ? "nothing" : "MEETS " + string.Join("; ", hits.Select(x => UiPath(x.g.transform))))}");
                if (hits.Length > 0) failures++;
                // Near it (within 40), for the record.
                var near = Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None)
                    .Where(g => g.isActiveAndEnabled && !g.transform.IsChildOf(restartRect) && g.canvas && hud.Contains(g.canvas.rootCanvas) && (g.color.a > .01f || g.raycastTarget))
                    .Select(g => (g, r: WorldRect(g.rectTransform))).Where(x => x.r.width * x.r.height < screenArea * .25f && !x.r.Overlaps(at) && x.r.Overlaps(Grow(at, 40)))
                    .Select(x => $"{UiPath(x.g.transform)} (x {x.r.xMin - size.x / 2:0}..{x.r.xMax - size.x / 2:0}, y {x.r.yMin + size.y / 2:0}..{x.r.yMax + size.y / 2:0})").Distinct().Take(8);
                Debug.Log($"[Hud1204] {window.x}x{window.y}: near 웨이브 재시작: {string.Join("; ", near)}");
            }
            lesson.goal = was;
            Debug.Log($"[Hud1204] {goals.Length} goals x {Hud1204Windows.Length} windows: {(failures == 0 ? "all clear" : failures + " failures")}");
            ShaderUtil.allowAsyncCompilation = async;
        }
    }
}
