using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // The reward window's 시안 side by side (2026-12-04): RewardLooks.Run() from `unity command eval_file`, or the menu.
    public static class RewardLooks
    {
        public static void Run() => ScreenTour.RunRewardLooks();
    }

    // 시안 (보상 창, 2026-12-04; '보상창 이상해 위에 너무 많은 공간에 비어 ... 코드가 어두운 거 같아 ... 여러 시안들 스샷 찍어서 비교할
    // 수 있게 보내줘'): every ResultView.RewardLook on five real results, each shown right after a result with nothing in it
    // (as 2-2's after 2-1's, RunRewardBlocks): (a) 1-2, one while True (the user's case, with the 완벽 방어 tip), (b) 2-2's
    // if, comparison, get_my_pos(), my_attack_range(), (c) 4-4's six blocks, (d) 1-5's two robots and six blocks with
    // 이 웨이브 다시하기 beside the claim button in the card's bottom bar, (e) Stage 1's clear with its stars (1-5's reward
    // claimed; the claim alone across the bar). Each wave is won for real (the core takes no damage; a lost one is played
    // again with every robot), then each look is put on the same result (ResultController refreshed by hand) and the card
    // and the stats window are cut out at the screen's own pixels: 시안/2026-12-04/보상 창/시안N_<이름>_<case>.png, and
    // 한눈에.png (looks down, cases across). The whole frames go to TestResults/Editor/rewardlooks. One line per picture in
    // the log ([RewardLooks]): the card, the paddings round the rewards, the bottom bar's buttons, where the tutorial focus
    // ends, the blocks' brightness, and any zero-size rect, overlap, button out of its place or picture its pop would push
    // past the window. Leaves Play by itself; puts back the look, the stage map's selected stage
    // (a clear from the map would be recorded) and the Game view's size.
    public static partial class ScreenTour
    {
        const string RewardLooksFolder = "시안/2026-12-04/보상 창";
        static readonly (ResultView.RewardLook look, string name)[] LookNames =
        {
            (ResultView.RewardLook.Current, "시안0_현재"), (ResultView.RewardLook.Tidy, "시안1_정돈"), (ResultView.RewardLook.Tiles, "시안2_타일"),
            (ResultView.RewardLook.LightWindow, "시안3_밝은창"), (ResultView.RewardLook.Spotlight, "시안4_강조"),
        };
        static readonly (string id, string label, int stage, int wave, bool clear)[] LookCases =
        {
            ("a_1-2", "(a) 1-2 while 하나 · 완벽 방어", 1, 2, false),
            ("b_2-2", "(b) 2-2 블록 넷", 2, 2, false),
            ("c_4-4", "(c) 4-4 블록 여섯", 4, 4, false),
            ("d_1-5", "(d) 1-5 로봇 둘 + 블록 · 다시하기", 1, 5, false),
            ("e_클리어", "(e) 1스테이지 클리어 · 별", 1, 5, true),
        };

        [MenuItem("Tools/Develop/보상 창 시안 캡처")]
        public static void RunRewardLooks()
        {
            int size = GameViewSizeIndex; // Start sets the Game view to 1920x1080
            Start("TestResults/Editor/rewardlooks", RewardLooksTour(size));
        }

        static IEnumerator RewardLooksTour(int gameViewSize)
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            int selected = StageMap.StageProgress.SelectedStage;
            StageMap.StageProgress.SelectedStage = 0; // not from the stage map: the stage clear records no stars
            DefenseSelectionCamera.InputLocked = true;
            Directory.CreateDirectory(RewardLooksFolder);
            foreach (var old in Directory.GetFiles(RewardLooksFolder, "*.png")) File.Delete(old);
            var crops = new Texture2D[LookNames.Length, LookCases.Length];
            int problems = 0;
            for (int c = 0; c < LookCases.Length; c++)
            {
                var (id, label, stage, wave, clear) = LookCases[c];
                if (clear)
                {
                    // The stage's last reward claimed: Stage 1 cleared, its stars and record beside the card.
                    if (DevTest.Sim.Phase == BattlePhase.Reward) DevTest.Battle.ClaimRewards();
                }
                else yield return WonWave(stage, wave);
                // 이 웨이브 다시하기 only after a wave that cost the core health (2026-12-04, '보상창에서 이 웨이브 다시하기는 코어가
                // 깎였을때만 나오게 해줘'), and WonWave's core takes none: (d)'s core one lower than it began, put back after its
                // pictures so (e)'s stars are a whole core's. Every other case shows the claim alone.
                int core = DevTest.Sim.BaseHealth;
                bool hurt = id.StartsWith("d");
                if (hurt) SetCore(core - 1);
                yield return Seconds(3.5); // the banner, the fade, the pops and the stars' spin all done
                var sim = DevTest.Sim;
                Debug.Log($"[RewardLooks] {label}: {sim.Phase}, rewards {sim.PendingDrops.Count} blocks + {sim.PendingRobots.Count} robots, " +
                    $"stars {sim.StageStars}, core {sim.BaseHealth}, can replay {DevTest.Battle.CanReplayWave}");
                if (DevTest.Battle.CanReplayWave != hurt) { problems++; Debug.LogWarning($"[RewardLooks] {label}: can replay {DevTest.Battle.CanReplayWave}, expected {hurt}"); }
                for (int l = 0; l < LookNames.Length; l++)
                {
                    var (look, name) = LookNames[l];
                    ResultView.Look = look;
                    var view = Object.FindFirstObjectByType<ResultView>();
                    var controller = Object.FindFirstObjectByType<ResultController>();
                    // Looked up each time: a look's first result makes its pictures' parent anew.
                    RectTransform Named(string called) => view.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == called);
                    // The result before it: nothing in the list (the list hidden), then this one again, as the controller gives it.
                    view.ShowTexts("", ""); view.ShowBlocks(null); view.ShowStars(false, 0, Color.white, Color.white); view.ShowTip(""); view.ShowStats(""); view.Settle();
                    bool hidden = !Named("RewardScroll").gameObject.activeSelf;
                    typeof(ResultController).GetField("shownWave", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(controller, -1);
                    yield return Seconds(.3);
                    string forced = "";
                    if (id.StartsWith("a"))
                    {
                        // The user's picture had the 완벽 방어 line; a wave won with a leak says something else.
                        var tip = Named("Debrief").GetComponentInChildren<TMP_Text>(true);
                        if (!tip || !tip.text.Contains("완벽 방어"))
                        {
                            var mvp = sim.Robots.OrderByDescending(r => r.DamageThisWave).FirstOrDefault();
                            view.ShowTip($"<color=#8CE99A><b>완벽 방어!</b></color> MVP {(mvp != null ? DevTest.Battle.DefinitionName(mvp.DefinitionIndex) : "근접 로봇")} · 피해 {(mvp != null ? mvp.DamageThisWave : 120):0}");
                            view.Settle();
                            forced = " (tip set to 완벽 방어: the wave let one through)";
                        }
                        yield return Seconds(.2);
                    }
                    Canvas.ForceUpdateCanvases();
                    var (line, found, area) = RewardLooksCheck(view, Named, hidden);
                    problems += found.Count;
                    string file = $"{name}_{id}";
                    yield return Shot(file);
                    var crop = Cut(Path.Combine(folder, $"{shot:00}_{file}.png"), area, view.GetComponentInParent<Canvas>().rootCanvas.pixelRect.size, Path.Combine(RewardLooksFolder, file + ".png"));
                    crops[l, c] = crop;
                    Debug.Log($"[RewardLooks] {file}{forced}: {line}, picture {(crop ? crop.width + "x" + crop.height : "none")}: " +
                        (found.Count == 0 ? "ok" : "PROBLEMS " + string.Join("; ", found)));
                    if (!crop) problems++;
                }
                if (hurt) SetCore(core);
            }
            yield return Overview(crops, Path.Combine(RewardLooksFolder, "한눈에.png"));
            foreach (var crop in crops) if (crop) Object.DestroyImmediate(crop);
            Debug.Log($"[RewardLooks] {(problems == 0 ? "every picture ok" : problems + " problems")} → {Path.GetFullPath(RewardLooksFolder)}");
            if (problems > 0) failed = true;
            ResultView.Look = ResultView.DefaultLook;
            StageMap.StageProgress.SelectedStage = selected;
            ShaderUtil.allowAsyncCompilation = async;
            GameViewSizeIndex = gameViewSize;
        }

        // The stage-wave played from the wave table's start (DevTest.PlayDefense) and won: every robot it can place, the core
        // taking no damage. A boss wave is lost when a minion gets through (ObjectiveFailed); then once more with every robot
        // (GrantAll), robots that cannot be hurt and enemies that do not attack.
        static IEnumerator WonWave(int stage, int wave)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false, robotDamage = attempt == 0, enemyAttack = attempt == 0 });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                if (attempt > 0) DevTest.GrantAll();
                DevTest.AutoDeploy();
                DevTest.Battle.StartBattle(); DevTest.RunWave();
                yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
                if (DevTest.Sim.Phase == BattlePhase.Reward) yield break;
                Debug.LogWarning($"[RewardLooks] {stage}-{wave} ended {DevTest.Sim.Phase} (try {attempt + 1}); again with every robot");
            }
        }
        // The core's health set by hand (its setter is private, as ScreenTour's stage-clear clip mends it).
        static void SetCore(int health) => typeof(DefenseSimulation).GetProperty(nameof(DefenseSimulation.BaseHealth)).SetValue(DevTest.Sim, health);

        // The result as drawn: the card's and window's sizes, the paddings round the rewards (from the window's frame), the
        // bottom bar's buttons, where the tutorial focus ends under the rewards, and the blocks' brightness; and what is wrong:
        // a zero-size rect, pictures overlapping, a picture its pop (1.15x, the stars' 1.4x) would push past the window, the
        // bottom bar out of its place (2026-12-04, '보상창 이렇게 바꿔줘': the claim and 이 웨이브 다시하기 side by side in it,
        // inside the card, not overlapping, level, as wide, the pair on the card's middle; the claim alone: across it, more
        // than half the card), the tip on the window or the claim button, an empty result that left the list shown. area: the
        // card with the stats window beside it and the small 스테이지 처음부터 under it, on screen.
        static (string line, List<string> found, Rect area) RewardLooksCheck(ResultView view, System.Func<string, RectTransform> named, bool hidden)
        {
            var found = new List<string>();
            var card = named("Card"); var scroll = named("RewardScroll"); var viewport = named("Viewport"); var claim = named("Claim");
            var tip = named("Debrief"); var stats = named("Stats"); var replay = named("ReplayWave"); var restart = named("RestartStage");
            var focus = named("Tutorial Focus"); var starRow = named("Stars");
            var pictures = RewardPictures(named("Reward blocks"));
            var shownStars = starRow && starRow.gameObject.activeInHierarchy ? starRow.Cast<Transform>().Select(t => (RectTransform)t).ToList() : new List<RectTransform>();
            foreach (var (part, called) in new[] { (card, "card"), (claim, "claim button") })
                if (!part || part.rect.width < 1 || part.rect.height < 1) found.Add($"{called} has no size");
            bool window = scroll && scroll.gameObject.activeInHierarchy;
            if (window && (viewport.rect.width < 1 || viewport.rect.height < 1)) found.Add("the window has no size");
            if (!hidden) found.Add("the empty result before it left the list shown");
            var frame = window ? World(scroll) : default; var inner = window ? World(viewport) : default;
            // The rewards' box (the stars' glyph boxes on a stage clear), and each picture at the top of its pop.
            var boxes = pictures.Select(World).Concat(shownStars.Select(World)).ToList();
            for (int i = 0; i < pictures.Count; i++)
            {
                var picture = pictures[i];
                if (picture.rect.width < 1 || picture.rect.height < 1) found.Add($"{PictureName(picture)} has no size");
                var a = Local(picture);
                for (int j = 0; j < i; j++) if (a.Overlaps(Local(pictures[j]))) found.Add($"{PictureName(picture)} overlaps {PictureName(pictures[j])}");
                foreach (RectTransform part in picture.GetComponentsInChildren<RectTransform>().Where(p => p == picture || p.name == "Glow" || p.name == "NEW"))
                    if (window && !Inside(Grown(World(part), World(picture).center, 1.15f), inner, .5f)) found.Add($"{PictureName(picture)}{(part == picture ? "" : "'s " + part.name)} cut by the window as it pops");
            }
            foreach (var star in shownStars)
                if (window && !Inside(Grown(World(star), World(star).center, 1.4f), inner, .5f)) found.Add($"{star.name} cut by the window as it spins in");
            string pads = "";
            if (window && boxes.Count > 0)
            {
                var box = boxes.Aggregate((p, q) => Rect.MinMaxRect(Mathf.Min(p.xMin, q.xMin), Mathf.Min(p.yMin, q.yMin), Mathf.Max(p.xMax, q.xMax), Mathf.Max(p.yMax, q.yMax)));
                pads = $", rewards {box.width:0}x{box.height:0} with top {frame.yMax - box.yMax:0} bottom {box.yMin - frame.yMin:0} left {box.xMin - frame.xMin:0} right {frame.xMax - box.xMax:0} to the frame";
                if (focus) pads += $", focus ends {box.yMin - World(focus).yMin:0} under them";
            }
            // The blocks' brightness: what fade, alpha or tint the copies carry, and their edge.
            var graphics = pictures.SelectMany(p => p.GetComponentsInChildren<Graphic>(true)).Where(g => g.GetComponentInParent<CommandBlockView>(true)).ToList();
            var shapes = graphics.OfType<CommandBlockShape>().ToList();
            string bright = graphics.Count == 0 ? "" : $", blocks' renderer alpha >= {graphics.Min(g => g.canvasRenderer.GetAlpha()):0.00}, " +
                $"tint >= {graphics.Min(g => g.canvasRenderer.GetColor().grayscale):0.00}, fade <= {(shapes.Count == 0 ? 0 : shapes.Max(s => s.Fade)):0.00}, edge {(shapes.Count == 0 ? "-" : shapes[0].Outline.ToString())}";
            // The bottom bar: the claim and 이 웨이브 다시하기 side by side, or the claim alone across it.
            var sheet = World(card); var c = claim ? World(claim) : default;
            string button = "no claim button";
            if (claim && replay && replay.gameObject.activeInHierarchy)
            {
                var r = World(replay);
                button = $"claim {c.width:0}x{c.height:0} at x {c.xMin:0}-{c.xMax:0} and replay {r.width:0}x{r.height:0} at x {r.xMin:0}-{r.xMax:0}, " +
                    $"{r.xMin - c.xMax:0} apart, y {r.yMin:0}-{r.yMax:0}, the pair's middle {(c.xMin + r.xMax) * .5f - sheet.center.x:0} off the card's";
                if (r.width < 1 || r.height < 1) found.Add("the replay button has no size");
                if (r.Overlaps(c)) found.Add("the replay button is on the claim button");
                if (r.xMin < c.xMax) found.Add("the replay button is not right of the claim button");
                if (!Inside(c, sheet, .5f)) found.Add("the claim button is not inside the card");
                if (!Inside(r, sheet, .5f)) found.Add("the replay button is not inside the card");
                if (Mathf.Abs(r.yMin - c.yMin) > .5f || Mathf.Abs(r.height - c.height) > .5f) found.Add("the replay button is not level with the claim button");
                if (Mathf.Abs(r.width - c.width) > 1) found.Add("the two buttons are not as wide");
                if (Mathf.Abs((c.xMin + r.xMax) * .5f - sheet.center.x) > 1) found.Add("the two buttons are off the card's middle");
            }
            else if (claim)
            {
                button = $"claim alone {c.width:0}x{c.height:0} at x {c.xMin:0}-{c.xMax:0}";
                if (!Inside(c, sheet, .5f)) found.Add("the claim button is not inside the card");
                if (c.width <= sheet.width * .5f || Mathf.Abs(c.center.x - sheet.center.x) > 1) found.Add("the claim button alone does not span the bar");
            }
            // The room round the window and the tip, in the card's units (2026-12-04, '보상 창 너무 다닥다닥 붙어있어. 조금 키워서 줄
            // 간격 조금 더 늘려.'): the window 86 under the card's top (16 under the title band's line), the tip 16 under the
            // window (with no window, 86 under the card's top) and 15.5 over the claim button (12 over the bar's line).
            float unit = card && card.rect.height > 0 ? World(card).height / card.rect.height : 1;
            string room = "";
            if (window)
            {
                room += $", window {(sheet.yMax - frame.yMax) / unit:0.#} under the card's top";
                if (sheet.yMax - frame.yMax < 80 * unit) found.Add("the window is close under the title band");
            }
            if (tip && tip.gameObject.activeInHierarchy)
            {
                var t = World(tip);
                room += $", tip {((window ? frame.yMin : sheet.yMax) - t.yMax) / unit:0.#}{(window ? " under the window" : " under the card's top")} and {(t.yMin - World(claim).yMax) / unit:0.#} over the claim";
                if (t.yMin < World(claim).yMax - .5f) found.Add("the tip runs into the claim button");
                else if (t.yMin - World(claim).yMax < 12 * unit) found.Add("the tip is close over the claim button");
                if (window && t.yMax > frame.yMin + .5f) found.Add("the tip runs into the reward window");
                else if (window && frame.yMin - t.yMax < 12 * unit) found.Add("the tip is close under the reward window");
            }
            var area = World(card);
            foreach (var beside in new[] { stats, restart })
                if (beside && beside.gameObject.activeInHierarchy)
                {
                    var b = World(beside);
                    area = Rect.MinMaxRect(Mathf.Min(area.xMin, b.xMin), Mathf.Min(area.yMin, b.yMin), Mathf.Max(area.xMax, b.xMax), Mathf.Max(area.yMax, b.yMax));
                }
            string line = $"card {card.rect.width:0}x{card.rect.height:0}" + (window ? $", window {frame.width:0}x{frame.height:0}" : ", no window") +
                $", {pictures.Count} picture(s) [{string.Join(", ", pictures.Select(p => $"{PictureName(p)} {p.rect.width:0}x{p.rect.height:0}"))}]{pads}{room}, {button}{bright}";
            return (line, found, area);
        }
        // On the screen, in pixels (the overlay canvas: world units are pixels); grown about a point.
        static Rect Grown(Rect r, Vector2 about, float scale) => Rect.MinMaxRect(about.x + (r.xMin - about.x) * scale, about.y + (r.yMin - about.y) * scale, about.x + (r.xMax - about.x) * scale, about.y + (r.yMax - about.y) * scale);
        static bool Inside(Rect part, Rect outer, float slack) => part.xMin >= outer.xMin - slack && part.xMax <= outer.xMax + slack && part.yMin >= outer.yMin - slack && part.yMax <= outer.yMax + slack;

        // The area (screen pixels, 24 round it) out of the whole frame, at its own pixels, written to `to`; null if the frame is missing.
        static Texture2D Cut(string from, Rect area, Vector2 screen, string to)
        {
            if (!File.Exists(from)) return null;
            var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(from));
            // The frame is the Game view's 1920x1080, the overlay canvas's pixels (`screen`) the same unless the view could not take it.
            float sx = image.width / Mathf.Max(1, screen.x), sy = image.height / Mathf.Max(1, screen.y);
            int x = Mathf.Clamp(Mathf.FloorToInt((area.xMin - 24) * sx), 0, image.width - 1), y = Mathf.Clamp(Mathf.FloorToInt((area.yMin - 24) * sy), 0, image.height - 1);
            int w = Mathf.Clamp(Mathf.CeilToInt((area.width + 48) * sx), 1, image.width - x), h = Mathf.Clamp(Mathf.CeilToInt((area.height + 48) * sy), 1, image.height - y);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, true) { filterMode = FilterMode.Trilinear };
            crop.SetPixels(image.GetPixels(x, y, w, h)); crop.Apply(true);
            File.WriteAllBytes(to, crop.EncodeToPNG());
            Object.DestroyImmediate(image);
            return crop;
        }

        // 한눈에.png: the looks down, the cases across, each picture fitted to its cell; drawn by a camera of its own into a
        // texture (a canvas on layer 31 only it sees), so the sheet is larger than the screen.
        static IEnumerator Overview(Texture2D[,] crops, string path)
        {
            const int cellWidth = 640, cellHeight = 400, gap = 20, side = 230, top = 80, layer = 31;
            int columns = crops.GetLength(1), rows = crops.GetLength(0);
            int width = side + columns * (cellWidth + gap) + gap, height = top + rows * (cellHeight + gap) + gap;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var camera = new GameObject("Overview camera").AddComponent<Camera>();
            camera.targetTexture = target; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .09f, .13f);
            camera.cullingMask = 1 << layer; camera.orthographic = true; camera.depth = -100;
            var canvas = new GameObject("Overview", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer = layer; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            RectTransform Place(GameObject made, float x, float y, float w, float h)
            {
                made.layer = layer;
                var rect = (RectTransform)made.transform; rect.SetParent(canvas.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
                return rect;
            }
            void Label(string text, float x, float y, float w, float h, float size, TextAlignmentOptions align)
            {
                var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                Place(label.gameObject, x, y, w, h);
                label.font = UITheme.Display ? UITheme.Display : TMP_Settings.defaultFontAsset; label.fontSize = size; label.color = Color.white;
                label.alignment = align; label.textWrappingMode = TextWrappingModes.Normal; label.text = text;
            }
            Label("보상 창 시안\n2026-12-04", gap, gap * .5f, side - gap, top - gap, 22, TextAlignmentOptions.MidlineLeft);
            for (int c = 0; c < columns; c++) Label(LookCases[c].label, side + c * (cellWidth + gap), gap * .5f, cellWidth, top - gap, 24, TextAlignmentOptions.Center);
            for (int l = 0; l < rows; l++)
            {
                float y = top + l * (cellHeight + gap);
                Label(LookNames[l].name.Replace('_', '\n'), gap, y, side - gap * 2, cellHeight, 30, TextAlignmentOptions.MidlineLeft);
                for (int c = 0; c < columns; c++)
                {
                    float x = side + c * (cellWidth + gap);
                    var back = new GameObject("Cell", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    Place(back.gameObject, x, y, cellWidth, cellHeight); back.color = new Color(.12f, .15f, .2f);
                    var crop = crops[l, c];
                    if (!crop) { Label("없음", x, y, cellWidth, cellHeight, 24, TextAlignmentOptions.Center); continue; }
                    float fit = Mathf.Min(cellWidth / (float)crop.width, cellHeight / (float)crop.height);
                    float w = crop.width * fit, h = crop.height * fit;
                    var picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    Place(picture.gameObject, x + (cellWidth - w) * .5f, y + (cellHeight - h) * .5f, w, h); picture.texture = crop;
                }
            }
            yield return Seconds(.5); // drawn into the texture on the next frames
            var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
            var active = RenderTexture.active; RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, width, height), 0, 0); sheet.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Debug.Log($"[RewardLooks] {path}: {width}x{height}");
            camera.targetTexture = null;
            Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sheet); target.Release(); Object.DestroyImmediate(target);
        }

        // The Game view's chosen size (its index in the size list), to put back after Start set 1920x1080; -1 when not found.
        static int GameViewSizeIndex
        {
            get
            {
                try
                {
                    var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    var view = type == null ? null : Resources.FindObjectsOfTypeAll(type).FirstOrDefault();
                    var index = type?.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    return view && index != null ? (int)index.GetValue(view) : -1;
                }
                catch (System.Exception) { return -1; }
            }
            set
            {
                if (value < 0) return;
                try
                {
                    var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    var index = type?.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    foreach (var view in type == null ? new Object[0] : Resources.FindObjectsOfTypeAll(type)) index?.SetValue(view, value);
                }
                catch (System.Exception error) { Debug.LogWarning("[RewardLooks] the Game view's size was not put back: " + error.Message); }
            }
        }
    }
}
