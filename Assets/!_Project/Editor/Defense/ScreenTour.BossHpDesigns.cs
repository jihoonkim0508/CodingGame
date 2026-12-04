using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 보스 체력 디자인 시안 (2026-12-04, the user: '보스 피 깎이는 애니메이션은 괜찮은데 UI 디자인이 별로야. 여러 디자인 시안 스샷 찍어서
    // 뽑아줘'): every DefenseBossBar.Design, its hits read as the Current look (the animation the user kept), in three stills at
    // the screen's own pixels (1920x1080), cropped round the plate with a little room (the same box for every design: the
    // widest plate's width, the tallest's height, the goal bar's foot above, the falling damage below):
    //   시안/2026-12-04/보스 체력 디자인/시안N_<name>/1_등장.png      just up, full (its fill swept up and the shine gone by)
    //                                            2_큰한방.png    0.2 s after a -33.9 hit (18%): the yellow chunk, the damage
    //                                            3_저체력.png    two more hits to 22%, the chunk drained, at the low pulse's peak
    //   시안/2026-12-04/보스 체력 디자인/한눈에.png                    the designs down, the three moments across, labelled
    // Each design plays 1-5's boss wave as ScreenTour.BossHpLooks does (BossPlateUp: no robots, the minions struck down, the
    // battle standing still once the plate is up); the hits go in through the simulation's own Hit. One log line a design and
    // a summary, [BossHpDesigns]. Needs the Game view (the windowed Editor), which it sets to 1920x1080 and puts back; it leaves
    // Play by itself and puts back the design, the look and the speed (and takes out any BossHpLooks player-loop entry).
    // About two minutes.
    //   unity command eval_file: CodingGame.Defense.Editor.BossHpDesigns.Run();
    public static class BossHpDesigns
    {
        [MenuItem("Tools/Develop/보스 체력 디자인 촬영")]
        public static void Run() => ScreenTour.RunBossHpDesigns();
    }

    public static partial class ScreenTour
    {
        const string BossDesignFolder = "시안/2026-12-04/보스 체력 디자인";
        static readonly (string file, string label)[] DesignMoments =
            { ("1_등장", "등장 직후 · 가득"), ("2_큰한방", "큰 한 방 직후 (-33.9)"), ("3_저체력", "저체력 · 붉은 맥박") };
        // The crop, canvas units from the holder's top middle: the widest plate (Current's 680) and the tallest (블록 칸's 104)
        // with room round them.
        const float DesignCropWidth = 680 + 2 * 48, DesignCropAbove = 36, DesignCropBelow = 104 + 96;
        // The hits, in 1-5's boss's health (HpBossHealth, 183.68), scaled to another boss's: the big one (to 82%), then two
        // more half a second apart (to 22%, under the 30% pulse).
        const float DesignBigHit = 33.9f, DesignLowHit = 62, DesignLastHit = 47;
        static int designsGood;

        public static void RunBossHpDesigns()
        {
            var design = DefenseBossBar.Design; var look = DefenseBossBar.Look;
            // Statics outlive Play: put back once Play is over, however it ended.
            void PutBack(PlayModeStateChange state)
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                DefenseBossBar.Design = design; DefenseBossBar.Look = look; HpDisarm();
                EditorApplication.playModeStateChanged -= PutBack;
            }
            EditorApplication.playModeStateChanged += PutBack;
            DefenseSelectionCamera.InputLocked = true; // the tour's end lets go of it
            int size = GameViewSizeIndex; // Start sets the Game view to 1920x1080
            Start(BossDesignFolder, BossHpDesignSteps(size));
        }

        static IEnumerator BossHpDesignSteps(int gameViewSize)
        {
            var designs = (BossHpDesign[])System.Enum.GetValues(typeof(BossHpDesign));
            var stills = new Texture2D[designs.Length, DesignMoments.Length];
            designsGood = 0;
            int tried = 0;
            DefenseBossBar.Look = BossHpLook.Current; // the hit animation the user kept, in every design
            foreach (var design in designs)
            {
                // Play stopped by hand: the tour ends there rather than starting Play again for the next design.
                if (tried++ > 0 && !EditorApplication.isPlaying) { Debug.LogWarning("[BossHpDesigns] Play was stopped: the tour ends here"); failed = true; break; }
                yield return ShootDesign(design, stills);
            }
            DevTest.Speed(1);
            string sheet = Path.Combine(BossDesignFolder, "한눈에.png");
            if (EditorApplication.isPlaying) yield return DesignSheet(stills, designs, sheet);
            else sheet = "no 한눈에.png (Play was stopped)";
            int taken = 0;
            foreach (var still in stills) if (still) { taken++; Object.DestroyImmediate(still); }
            if (designsGood < designs.Length) failed = true;
            Debug.Log($"[BossHpDesigns] {designsGood}/{designs.Length} designs, {taken}/{stills.Length} stills → {Path.GetFullPath(BossDesignFolder)} · {sheet}");
            GameViewSizeIndex = gameViewSize;
        }

        static IEnumerator ShootDesign(BossHpDesign design, Texture2D[,] stills)
        {
            int d = (int)design;
            string name = $"시안{d}_{DefenseBossBar.DesignNames[d]}", into = Path.Combine(BossDesignFolder, name);
            DefenseBossBar.Design = design; // the plate is made again in it at its next frame
            yield return BossPlateUp("BossHpDesigns", name);
            var boss = plateBoss;
            if (boss == null) yield break;
            var sim = DevTest.Sim;
            Directory.CreateDirectory(into);
            foreach (var old in Directory.GetFiles(into, "*.png")) File.Delete(old);
            var hit = typeof(DefenseSimulation).GetMethod("Hit", BindingFlags.NonPublic | BindingFlags.Instance);
            float scale = boss.Spec.health / HpBossHealth;
            void Strike(float damage) { if (boss.Active) hit.Invoke(sim, new object[] { boss, damage * scale, 0, false, null, null }); }
            var holder = DefenseBossBar.Holder;
            var crop = DesignCrop();
            var health = new List<float> { boss.Health };
            var shots = new PlateStill[DesignMoments.Length];

            // 1: just up, full.
            yield return Still(into, 0, d, stills, shots, crop, () => true);
            // 2: the big hit, 0.2 s on: the chunk yellow (held 0.45 s), the damage popped and falling, the white mostly gone.
            Strike(DesignBigHit); health.Add(boss.Health);
            float struck = GameClock.Now;
            yield return Still(into, 1, d, stills, shots, crop, () => GameClock.Now >= struck + .2f);
            // 3: two more to 22%; the chunk drained and the numbers gone; at the low pulse's peak.
            yield return Seconds(1.2);
            Strike(DesignLowHit);
            yield return Seconds(.5);
            Strike(DesignLastHit); health.Add(boss.Health);
            yield return Seconds(2.2);
            yield return Still(into, 2, d, stills, shots, crop, () => DefenseBossBar.Pulse >= .93f);

            int taken = shots.Count(s => s && s.picture);
            var shown = DefenseBossBar.ShownDesign;
            float share = boss.Health / boss.Spec.health;
            var pulse = shots[2] ? shots[2].pulse : 0;
            bool good = taken == shots.Length && shown == design && share < .3f && pulse >= .9f && shots.All(s => s && !s.timedOut);
            string line = $"[BossHpDesigns] {name}: {taken}/{shots.Length} stills {crop.width}x{crop.height}, plate {(holder ? $"{holder.sizeDelta.x:0}x{holder.sizeDelta.y:0}" : "gone")} " +
                $"made as {(shown.HasValue ? shown.Value.ToString() : "nothing")}, health {string.Join(" → ", health.Select(h => h.ToString("0.#")))} ({share:0%}), " +
                $"pulse at the last still {pulse:0.00}{(shots.Any(s => s && s.timedOut) ? ", a still taken without its moment (waited 15 s)" : "")} → {Path.GetFullPath(into)}";
            if (good) { Debug.Log(line); designsGood++; } else { Debug.LogWarning(line); failed = true; }
            foreach (var shot in shots) if (shot) Object.DestroyImmediate(shot.gameObject);
        }

        // The plate's box on the screen (DesignCrop*: the same for every design, from the holder's top middle), in whole
        // pixels from the bottom left, even sizes, inside the screen.
        static RectInt DesignCrop()
        {
            var holder = DefenseBossBar.Holder;
            var canvas = holder.GetComponentInParent<Canvas>().rootCanvas;
            var eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4]; holder.GetWorldCorners(corners);
            Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(eye, corners[1]), topRight = RectTransformUtility.WorldToScreenPoint(eye, corners[2]);
            float unit = canvas.scaleFactor, middle = (topLeft.x + topRight.x) / 2, top = topLeft.y;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(middle - DesignCropWidth / 2 * unit)), x1 = Mathf.Min(Screen.width, Mathf.CeilToInt(middle + DesignCropWidth / 2 * unit));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(top - DesignCropBelow * unit)), y1 = Mathf.Min(Screen.height, Mathf.CeilToInt(top + DesignCropAbove * unit));
            return new RectInt(x0, y0, (x1 - x0) & ~1, (y1 - y0) & ~1);
        }

        // One still: the first drawn frame at whose end `ready` holds (or after 15 s), cut to the crop, saved as
        // <into>/<moment>.png and kept for the sheet.
        static IEnumerator Still(string into, int moment, int design, Texture2D[,] stills, PlateStill[] shots, RectInt crop, System.Func<bool> ready)
        {
            string path = Path.Combine(into, DesignMoments[moment].file + ".png");
            var shot = new GameObject("Boss plate still").AddComponent<PlateStill>();
            shot.path = Path.GetFullPath(path); shot.crop = crop; shot.ready = ready;
            shots[moment] = shot;
            yield return Until(() => shot.done, 20);
            if (shot.done && shot.picture) stills[design, moment] = shot.picture;
            else { Debug.LogWarning("[BossHpDesigns] no still for " + path); failed = true; }
        }
        sealed class PlateStill : MonoBehaviour
        {
            public string path; public RectInt crop; public System.Func<bool> ready;
            public bool done, timedOut; public float pulse; public Texture2D picture;
            IEnumerator Start()
            {
                var endOfFrame = new WaitForEndOfFrame();
                for (float until = Time.realtimeSinceStartup + 15; ;)
                {
                    yield return endOfFrame;
                    if (ready()) break;
                    if (Time.realtimeSinceStartup > until) { timedOut = true; break; }
                }
                pulse = DefenseBossBar.Pulse;
                var screen = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    int x = Mathf.Clamp(crop.x, 0, screen.width - 2), y = Mathf.Clamp(crop.y, 0, screen.height - 2);
                    int w = Mathf.Clamp(crop.width, 2, screen.width - x), h = Mathf.Clamp(crop.height, 2, screen.height - y);
                    picture = new Texture2D(w, h, TextureFormat.RGB24, true) { filterMode = FilterMode.Trilinear };
                    picture.SetPixels(screen.GetPixels(x, y, w, h)); picture.Apply(true);
                    File.WriteAllBytes(path, picture.EncodeToPNG());
                }
                finally { Destroy(screen); }
                done = true;
            }
        }

        // 한눈에.png: the designs down, the moments across, each still fitted to its cell; drawn by a camera of its own into a
        // texture (a canvas on layer 31 only it sees), as RewardLooks' sheet, so it is larger than the screen.
        static IEnumerator DesignSheet(Texture2D[,] stills, BossHpDesign[] designs, string path)
        {
            const int cellWidth = 776, cellHeight = 236, gap = 16, side = 200, top = 100, layer = 31;
            int rows = stills.GetLength(0), columns = stills.GetLength(1);
            int width = side + columns * (cellWidth + gap) + gap, height = top + rows * (cellHeight + gap) + gap;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var camera = new GameObject("Sheet camera").AddComponent<Camera>();
            camera.targetTexture = target; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .09f, .13f);
            camera.cullingMask = 1 << layer; camera.orthographic = true; camera.depth = -100;
            var canvas = new GameObject("Sheet", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer = layer; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            RectTransform Place(GameObject made, float x, float y, float w, float h)
            {
                made.layer = layer;
                var rect = (RectTransform)made.transform; rect.SetParent(canvas.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
                return rect;
            }
            void Label(string text, float x, float y, float w, float h, float size, TextAlignmentOptions align, Color color)
            {
                var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                Place(label.gameObject, x, y, w, h);
                label.font = UITheme.Display ? UITheme.Display : TMP_Settings.defaultFontAsset; label.fontSize = size; label.color = color;
                label.alignment = align; label.textWrappingMode = TextWrappingModes.Normal; label.text = text;
            }
            Label("보스 체력 디자인 시안 · 2026-12-04", gap, 12, side + cellWidth, 40, 30, TextAlignmentOptions.MidlineLeft, Color.white);
            Label("피 깎이는 애니메이션은 모두 '현재' 그대로 · 같은 타격", gap, 52, side + cellWidth * 2, 30, 20, TextAlignmentOptions.MidlineLeft, new Color(.7f, .74f, .84f));
            for (int c = 0; c < columns; c++)
                Label(DesignMoments[c].label, side + c * (cellWidth + gap), top - 36, cellWidth, 32, 24, TextAlignmentOptions.Center, UITheme.Sunny);
            for (int r = 0; r < rows; r++)
            {
                float y = top + r * (cellHeight + gap);
                int d = (int)designs[r];
                Label($"시안{d}\n{DefenseBossBar.DesignNames[d]}", gap, y, side - gap * 2, cellHeight, 28, TextAlignmentOptions.MidlineLeft, Color.white);
                for (int c = 0; c < columns; c++)
                {
                    float x = side + c * (cellWidth + gap);
                    var back = new GameObject("Cell", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    Place(back.gameObject, x, y, cellWidth, cellHeight); back.color = new Color(.12f, .15f, .2f);
                    var still = stills[r, c];
                    if (!still) { Label("없음", x, y, cellWidth, cellHeight, 24, TextAlignmentOptions.Center, Color.white); continue; }
                    float fit = Mathf.Min(cellWidth / (float)still.width, cellHeight / (float)still.height);
                    float w = still.width * fit, h = still.height * fit;
                    var picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    Place(picture.gameObject, x + (cellWidth - w) * .5f, y + (cellHeight - h) * .5f, w, h); picture.texture = still;
                }
            }
            yield return Seconds(.5); // drawn into the texture on the next frames
            var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
            var active = RenderTexture.active; RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, width, height), 0, 0); sheet.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Debug.Log($"[BossHpDesigns] {Path.GetFullPath(path)}: {width}x{height}");
            camera.targetTexture = null;
            Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sheet); target.Release(); Object.DestroyImmediate(target);
        }
    }
}
