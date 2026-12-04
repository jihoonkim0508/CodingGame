using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The 예제 힌트 pictures (play feedback: text code was hard to read): every wave's hint code (GameData/Hint.md) built as blocks in the real
    // code editor and photographed in the 블록 and the 자연어 tab, Resources/TutorialHints/hint_<code hash>.png and
    // hint_<code hash>_natural.png (DefenseCodeEditor.HintPicture). Rerun after a hint code changes; until then that hint shows
    // as coloured text. A code that cannot be built as blocks is logged and the run fails (exit 1). Plays the Defense scene,
    // so in batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.TutorialHintPictures.Make -logFile hints.log
    public static class TutorialHintPictures
    {
        const string Folder = "Assets/!_Project/Resources/TutorialHints";
        const int Width = 1920, Height = 1080, Margin = 14;
        static readonly Stack<IEnumerator> run = new Stack<IEnumerator>();
        static readonly List<string> made = new List<string>();
        static bool failed; // a batchmode run exits 1
        static bool booth; // the booth run writes outside Resources: no hint pictures to sweep or import

        [MenuItem("Tools/Develop/예제 힌트 그림 만들기")]
        public static void Make()
        {
            var codes = Codes();
            Directory.CreateDirectory(Folder);
            made.Clear(); run.Clear(); failed = false; booth = false; run.Push(Shoot(codes));
            EditorApplication.update += Tick;
        }
        // Every robot's hint code of the campaign (GameData/Hint.md, applied: each wave's code per robot). The library's stays text:
        // a robot's editor takes its first def line for the robot's own header.
        const string Campaign = "Assets/!_Project/Defense/Tutorial/Stage1/StageOneCampaign.asset";
        public static string[] Codes() => AssetDatabase.LoadAssetAtPath<DefenseCampaignDefinition>(Campaign).progression.lessons
            .SelectMany(l => new[] { l.hintMelee, l.hintTank }.Concat(l.hintRanged)).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct()
            .Where(c => PythonTreeParser.Parse(c).Count > 0).ToArray(); // a comments-only hint (no code is best) has no blocks: it shows as text
        static void Tick()
        {
            try
            {
                if (run.Peek().MoveNext()) { if (run.Peek().Current is IEnumerator inner) run.Push(inner); }
                else run.Pop();
            }
            catch (System.Exception error) { Debug.LogError("[TutorialHintPictures] " + error); run.Clear(); failed = true; }
            if (run.Count > 0) return;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged += Finish;
            EditorApplication.isPlaying = false;
        }
        static void Finish(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= Finish;
            // A failed run keeps the pictures it did not get to (it deleted them all, 2026-12-05).
            if (!booth && !failed) foreach (var old in Directory.GetFiles(Folder, "*.png").Select(p => p.Replace('\\', '/')).Where(p => !made.Contains(p))) AssetDatabase.DeleteAsset(old);
            AssetDatabase.Refresh();
            foreach (var path in made)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
            Debug.Log($"[TutorialHintPictures] {made.Count} pictures in {Folder}");
            if (Application.isBatchMode) EditorApplication.delayCall += () => { FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes"); EditorApplication.Exit(failed ? 1 : 0); };
        }

        static IEnumerator Shoot(string[] codes)
        {
            // Every block unlocked and none counted: a hint may use blocks the stage has not handed out.
            DevTest.PlayDefense(2, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, unlockAll = true, inventoryLimit = false });
            for (double end = EditorApplication.timeSinceStartup + 60; !DevTest.Ready && EditorApplication.timeSinceStartup < end;) yield return null;
            var battle = DevTest.Battle;
            try { DevTest.AutoDeploy(); } catch (System.FormatException) { } // runs out of blocks part-way; one robot is enough
            // The library's functions exist, as in the waves whose hints call them: no unknown-name mark on them. The last board has
            // them all (4-4 on), read as the library: a robot's code takes its first def line for its own header and the board failed.
            battle.Simulation.ApplyBoard(DefenseTeamBoard.Parse(AssetDatabase.LoadAssetAtPath<DefenseCampaignDefinition>(Campaign).progression.lessons
                .Select(l => l.hintBoard).LastOrDefault(c => !string.IsNullOrWhiteSpace(c)) ?? ""));
            // Each hint on a robot whose own attack it uses: on another robot shoot() and slash() are marked 에러 (another robot's
            // attack at 1/10, 2026-12-05). A code with neither (block(), a library call) on the tank.
            int Owner(string code) => (battle.Simulation.Robots.FirstOrDefault(r => r.Spec.role ==
                (code.Contains("shoot(") ? RobotRole.Ranged : code.Contains("slash(") ? RobotRole.Melee : RobotRole.Tank)) ?? battle.Simulation.Robots[0]).Id;
            int opened = Owner(codes[0]);
            battle.CodeEditor.Open(opened);
            var panel = battle.CodeEditor.Panel;
            var target = new RenderTexture(Width, Height, 24);
            var camera = Camera.main;
            camera.targetTexture = target;
            // The UI drawn by the scene camera into the texture (an overlay canvas never reaches a camera).
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay))
            { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = camera.nearClipPlane + .05f; }
            var program = panel.Program.Rect;
            // The def block drawn round the code is the player's function, not the hint: its edges showed in the margins.
            var def = program.Find("DefBlock") ? program.Find("DefBlock").GetComponent<UnityEngine.UI.Graphic>() : null;
            if (def) def.enabled = false;
            var mask = program.GetComponentInParent<UnityEngine.UI.RectMask2D>();
            var view = mask ? (RectTransform)mask.transform : (RectTransform)program.parent;
            Vector3 home = program.localPosition;
            for (double end = EditorApplication.timeSinceStartup + 1.5; EditorApplication.timeSinceStartup < end;) yield return null; // the editor opens
            foreach (var mode in new[] { CodingMode.Block, CodingMode.Natural })
            foreach (var code in codes)
            {
                if (Owner(code) != opened)
                {
                    battle.CodeEditor.Close(false); battle.CodeEditor.Open(opened = Owner(code));
                    for (double end = EditorApplication.timeSinceStartup + .5; EditorApplication.timeSinceStartup < end;) yield return null;
                }
                program.localScale = Vector3.one; program.localPosition = home;
                string wanted;
                try { panel.SetMode(mode); var parsed = PythonTreeParser.Parse(code); wanted = PythonTreeCompiler.Print(parsed); panel.LoadProgram(panel.FunctionName, parsed); }
                catch (System.Exception error) { Debug.LogError($"[TutorialHintPictures] cannot build as blocks ({mode}): {code}\n{error.Message}"); failed = true; continue; }
                for (double end = EditorApplication.timeSinceStartup + .3; EditorApplication.timeSinceStartup < end;) yield return null;
                Canvas.ForceUpdateCanvases();
                var chain = panel.Program.StartChain();
                string built = PythonTreeCompiler.Print(chain.Select(b => b.Read()).ToList());
                if (chain.Count == 0 || built != wanted) { Debug.LogError($"[TutorialHintPictures] the blocks ({mode}) read \"{built}\", not the hint: {code}"); failed = true; continue; }
                // A hint is shown as the answer: no block of it carries a problem mark.
                foreach (var marked in panel.Program.AllBlocks().Where(b => b.Problem != null))
                { Debug.LogError($"[TutorialHintPictures] a block of the hint ({mode}) is marked \"{marked.Problem}\": {code}"); failed = true; }
                // A program taller or wider than the code area is drawn smaller, about its top-left corner, so all of it shows.
                var bounds = Bounds(chain, camera); var area = Bounds(new[] { view }, camera);
                float scale = Mathf.Min(1, (bounds.yMax - area.yMin - Margin) / bounds.height, (area.xMax - bounds.xMin - Margin) / bounds.width);
                if (scale < 1)
                {
                    var corner = program.TransformPoint(new Vector3(program.rect.xMin, program.rect.yMax));
                    program.localScale = Vector3.one * scale;
                    program.position += corner - program.TransformPoint(new Vector3(program.rect.xMin, program.rect.yMax));
                    Canvas.ForceUpdateCanvases();
                    bounds = Bounds(chain, camera);
                }
                var crop = Rect.MinMaxRect(Mathf.Max(0, Mathf.Floor(bounds.xMin) - Margin), Mathf.Max(0, Mathf.Floor(bounds.yMin) - Margin),
                    Mathf.Min(Width, Mathf.Ceil(bounds.xMax) + Margin), Mathf.Min(Height, Mathf.Ceil(bounds.yMax) + Margin));
                camera.Render();
                var prior = RenderTexture.active; RenderTexture.active = target;
                var image = new Texture2D((int)crop.width, (int)crop.height, TextureFormat.RGB24, false);
                image.ReadPixels(crop, 0, 0); image.Apply();
                RenderTexture.active = prior;
                string path = "Assets/!_Project/Resources/" + DefenseCodeEditor.HintPicture(code, mode) + ".png";
                File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image);
                made.Add(path);
                Debug.Log($"[TutorialHintPictures] {path} {crop.width}x{crop.height} at {scale:0.00} ({mode}): {code.Replace("\n", " / ")}");
            }
            program.localScale = Vector3.one; program.localPosition = home;
            panel.SetMode(CodingMode.Block);
            if (def) def.enabled = true;
        }
        // The booth trailer's pictures: LessonCodes.Code42 built up in the real editor, a for or an if first with its slots empty and
        // then each slot piece (step_01..16.png, one crop: the whole program's; alpha/ the blocks only; solo/new_NN.png the piece
        // just placed alone, solo/fin_SS.png statement SS alone in the finished program), the Python tab (python.png) and
        // blocks.json with each placement's statement, piece and pixel rects and each line's.
        //   Unity.exe -batchmode -force-d3d11 -projectPath . -executeMethod CodingGame.Defense.Editor.TutorialHintPictures.MakeBooth -logFile blocks.log
        const string BoothFolder = "C:/Dev/CodingGame/My/부스영상/blocks";
        const int BoothHeight = 1440;
        public static void MakeBooth()
        {
            Directory.CreateDirectory(BoothFolder);
            made.Clear(); run.Clear(); failed = false; booth = true; run.Push(Booth());
            EditorApplication.update += Tick;
        }
        static IEnumerator Booth()
        {
            string code = LessonCodes.Code42; var lines = code.Split('\n');
            DevTest.PlayDefense(2, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, unlockAll = true, inventoryLimit = false });
            for (double end = EditorApplication.timeSinceStartup + 60; !DevTest.Ready && EditorApplication.timeSinceStartup < end;) yield return null;
            var battle = DevTest.Battle;
            try { DevTest.AutoDeploy(); } catch (System.FormatException) { }
            battle.CodeEditor.Open(battle.Simulation.Robots[0].Id);
            var panel = battle.CodeEditor.Panel;
            // The whole program (about 907 px) is taller than the 1080p code area: a taller screen at the UI scale of 1920x1080,
            // so the code area grows and nothing is drawn smaller.
            foreach (var scaler in Object.FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsSortMode.None).Where(s => s.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize))
            {
                var r = scaler.referenceResolution;
                scaler.scaleFactor = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(Width / r.x, 2), Mathf.Log(Height / r.y, 2), scaler.matchWidthOrHeight));
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            }
            var target = new RenderTexture(Width, BoothHeight, 24);
            var camera = Camera.main;
            camera.targetTexture = target;
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay))
            { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = camera.nearClipPlane + .05f; }
            var program = panel.Program.Rect;
            var def = program.Find("DefBlock") ? program.Find("DefBlock").GetComponent<UnityEngine.UI.Graphic>() : null;
            if (def) def.enabled = false;
            var mask = program.GetComponentInParent<UnityEngine.UI.RectMask2D>();
            var view = mask ? (RectTransform)mask.transform : (RectTransform)program.parent;
            for (double end = EditorApplication.timeSinceStartup + 1.5; EditorApplication.timeSinceStartup < end;) yield return null;
            panel.SetMode(CodingMode.Block);
            Rect crop = default; var json = new System.Text.StringBuilder(); var finals = new List<Rect[]>();
            var flat = Flat(PythonTreeParser.Parse(code)).ToList();
            // A placement: statement s with its first p slot pieces in (a for's name, then its list; an if's condition), the way
            // the trailer adds them: the statement first with its slots empty, then each piece.
            var placements = Enumerable.Range(0, flat.Count).SelectMany(s => Enumerable.Range(0, 1 + Pieces(flat[s].Kind)).Select(p => (s, p))).ToList();
            // The first pass (the whole program) fixes the crop, each piece's final rect and the fin_SS cutouts; then the placements.
            for (int n = -1; n < placements.Count; n++)
            {
                var (s, p) = n < 0 ? (flat.Count - 1, Pieces(flat[flat.Count - 1].Kind)) : placements[n];
                var tree = Upto(code, s + 1); var last = Flat(tree).Last();
                if (last.Kind == BlockKind.ForEach && p < 1) last.Value = ""; // the name field left empty, as the player can clear it
                if (p < Pieces(last.Kind)) last.Arguments[0] = null; // an empty slot: the game's own "+ hint" pill
                panel.LoadProgram(panel.FunctionName, tree);
                for (double end = EditorApplication.timeSinceStartup + .8; EditorApplication.timeSinceStartup < end;) yield return null;
                var statements = Statements(panel.Program.StartChain()).ToList();
                if (statements.Count != s + 1) { Debug.LogError($"[Booth] placement {n + 1}: {statements.Count} statement blocks, not {s + 1}"); failed = true; yield break; }
                // The game marks a slot left empty (and a loop with no body yet): the pictures show the blocks, not the marks.
                foreach (var marked in panel.Program.AllBlocks()) marked.SetProblem(null, false);
                Canvas.ForceUpdateCanvases();
                if (n < 0)
                {
                    var bounds = Bounds(statements, camera); var area = Bounds(new[] { view }, camera);
                    Debug.Log($"[Booth] program {bounds} in code area {area}");
                    // ponytail: no shrink (the trailer wants 1.0 scale); a program past the code area fails here instead of being cut.
                    if (bounds.yMin < area.yMin || bounds.xMax > area.xMax) { Debug.LogError("[Booth] the program does not fit the code area"); failed = true; yield break; }
                    crop = Rect.MinMaxRect(Mathf.Floor(bounds.xMin) - Margin, Mathf.Floor(bounds.yMin) - Margin, Mathf.Ceil(bounds.xMax) + Margin, Mathf.Ceil(bounds.yMax) + Margin);
                    finals = statements.Select(st => Enumerable.Range(0, 1 + Pieces(st.Kind)).Select(k => Picture(Bounds(new[] { Part(st, k) }, camera), crop)).ToArray()).ToList();
                    for (int i = 0; i < statements.Count; i++) { var st = statements[i]; SnapAlpha(camera, target, crop, $"{BoothFolder}/solo/fin_{i + 1:00}.png", program, g => Own(g, st)); }
                    continue;
                }
                string nn = $"{n + 1:00}";
                Snap(camera, target, crop, $"{BoothFolder}/step_{nn}.png");
                SnapAlpha(camera, target, crop, $"{BoothFolder}/alpha/step_{nn}.png", program, g => statements.Any(b => g.transform.IsChildOf(b.transform)));
                var piece = Part(statements[s], p);
                SnapAlpha(camera, target, crop, $"{BoothFolder}/solo/new_{nn}.png", program, p == 0 ? g => Own(g, statements[s]) : g => g.transform.IsChildOf(piece));
                var rect = Picture(Bounds(new[] { piece }, camera), crop); var final = finals[s][p];
                json.Append(n == 0 ? "" : ",\n  ").Append($"{{\"line\":{Quote(lines[s])}, \"stmt\":{s}, \"piece\":{p}, \"rect\":[{rect.x},{rect.y},{rect.width},{rect.height}], \"final\":[{final.x},{final.y},{final.width},{final.height}]}}");
            }
            // The Python tab: the text field's lines (the def header included), cropped to the text.
            panel.SetMode(CodingMode.Python);
            for (double end = EditorApplication.timeSinceStartup + .8; EditorApplication.timeSinceStartup < end;) yield return null;
            Canvas.ForceUpdateCanvases();
            var field = panel.GetComponentsInChildren<TMPro.TMP_InputField>(true).First(f => f.text.Contains("while True")).textComponent;
            field.ForceMeshUpdate();
            var info = field.textInfo; var rows = new List<(string text, Rect rect)>();
            for (int i = 0; i < info.lineCount; i++)
            {
                var row = info.lineInfo[i];
                var visible = Enumerable.Range(row.firstCharacterIndex, row.characterCount).Where(c => info.characterInfo[c].isVisible).ToList();
                if (visible.Count == 0) continue;
                float left = info.characterInfo[visible[0]].bottomLeft.x, right = info.characterInfo[visible.Last()].topRight.x;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, field.transform.TransformPoint(new Vector3(left, row.descender))),
                    b = RectTransformUtility.WorldToScreenPoint(camera, field.transform.TransformPoint(new Vector3(right, row.ascender)));
                rows.Add((field.text.Substring(row.firstCharacterIndex, row.characterCount).TrimEnd('\n', '\r'), Rect.MinMaxRect(a.x, a.y, b.x, b.y)));
            }
            var all = Rect.MinMaxRect(rows.Min(r => r.rect.xMin), rows.Min(r => r.rect.yMin), rows.Max(r => r.rect.xMax), rows.Max(r => r.rect.yMax));
            var pyCrop = Rect.MinMaxRect(Mathf.Floor(all.xMin) - Margin, Mathf.Floor(all.yMin) - Margin, Mathf.Ceil(all.xMax) + Margin, Mathf.Ceil(all.yMax) + Margin);
            Snap(camera, target, pyCrop, $"{BoothFolder}/python.png");
            var pyLines = rows.Select(r => Picture(r.rect, pyCrop)).Select(r => $"[{r.x},{r.y},{r.width},{r.height}]");
            File.WriteAllText($"{BoothFolder}/blocks.json", $"{{\"size\":[{crop.width},{crop.height}], \"steps\":[\n  {json}],\n \"python\":{{\"size\":[{pyCrop.width},{pyCrop.height}], \"text\":[{string.Join(", ", rows.Select(r => Quote(r.text)))}],\n  \"lines\":[{string.Join(", ", pyLines)}]}}}}\n");
            Debug.Log($"[Booth] steps {crop.width}x{crop.height}, python {pyCrop.width}x{pyCrop.height} in {BoothFolder}");
            panel.SetMode(CodingMode.Block);
            if (def) def.enabled = true;
        }
        // The first n statements in reading order (an if with its condition); a container left empty is drawn as the game draws one.
        static List<CodeBlock> Upto(string code, int n) { var tree = PythonTreeParser.Parse(code); Keep(tree, n); return tree; }
        static int Keep(List<CodeBlock> list, int n)
        { int i = 0; for (; i < list.Count && n > 0; i++) n = Keep(list[i].Body, n - 1); list.RemoveRange(i, list.Count - i); return n; }
        static IEnumerable<CodeBlock> Flat(List<CodeBlock> list) => list.SelectMany(b => new[] { b }.Concat(Flat(b.Body)));
        // The pieces that go into a statement's slots one by one: a for-each's name and list, an if's condition.
        static int Pieces(BlockKind kind) => kind == BlockKind.ForEach ? 2 : kind == BlockKind.If ? 1 : 0;
        // Piece k of a statement: 0 the statement itself, then its slot pieces in reading order.
        static RectTransform Part(CommandBlockView statement, int k) =>
            k == 0 ? statement.Rect : statement.Kind == BlockKind.ForEach && k == 1 ? statement.InputRect : statement.Arguments[0].Blocks[0].Rect;
        // A statement's own graphics: its body and slots with what is in them, not the statements nested in its body.
        static bool Own(UnityEngine.UI.Graphic g, CommandBlockView statement) => g.transform.IsChildOf(statement.transform) &&
            !(statement.Body && statement.Body.Blocks.Any(c => g.transform.IsChildOf(c.transform)));
        static IEnumerable<CommandBlockView> Statements(IEnumerable<CommandBlockView> chain) =>
            chain.SelectMany(b => new[] { b }.Concat(b.Body ? Statements(b.Body.Blocks) : Enumerable.Empty<CommandBlockView>()));
        static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        // A screen rect (bottom-left origin) in the picture's pixels (top-left origin), whole pixels.
        static Rect Picture(Rect screen, Rect crop) => Rect.MinMaxRect(Mathf.Floor(screen.xMin - crop.xMin), Mathf.Floor(crop.yMax - screen.yMax),
            Mathf.Ceil(screen.xMax - crop.xMin), Mathf.Ceil(crop.yMax - screen.yMin));
        static void Snap(Camera camera, RenderTexture target, Rect crop, string path)
        {
            camera.Render();
            var prior = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D((int)crop.width, (int)crop.height, TextureFormat.RGB24, false);
            image.ReadPixels(crop, 0, 0); image.Apply();
            RenderTexture.active = prior;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
        // The same crop with only the blocks, cut out by their real alpha: everything else's graphics and the 3D world off. Alpha from
        // shots over black and over white without post-processing (alpha = 1 - (white - black)); colour from the shot over black with
        // the game's post-processing, less what it makes of the bare black (colour = (black - (1 - alpha) bare) / alpha).
        static void SnapAlpha(Camera camera, RenderTexture target, Rect crop, string path, Transform program, System.Func<UnityEngine.UI.Graphic, bool> keep)
        {
            var hidden = Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None).Where(g => g.enabled && !keep(g)).ToList();
            foreach (var g in hidden) g.enabled = false;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(camera);
            bool post = data.renderPostProcessing; var (flags, colour, layers) = (camera.clearFlags, camera.backgroundColor, camera.cullingMask);
            camera.clearFlags = CameraClearFlags.SolidColor;
            // The canvas sits on the world's layer: moved to the UI layer for the shot, and only that layer drawn.
            var canvases = program.GetComponentInParent<Canvas>().rootCanvas.GetComponentsInChildren<Canvas>(true).Select(c => (c, c.gameObject.layer)).ToList();
            int ui = LayerMask.NameToLayer("UI");
            foreach (var (c, _) in canvases) c.gameObject.layer = ui;
            camera.cullingMask = 1 << ui;
            Color32[] Shot(Color background)
            {
                camera.backgroundColor = background; camera.Render();
                var prior = RenderTexture.active; RenderTexture.active = target;
                var shot = new Texture2D((int)crop.width, (int)crop.height, TextureFormat.RGB24, false);
                shot.ReadPixels(crop, 0, 0); shot.Apply(); RenderTexture.active = prior;
                var pixels = shot.GetPixels32(); Object.DestroyImmediate(shot); return pixels;
            }
            Color32[] graded = Shot(Color.black);
            camera.cullingMask = 0; Color32[] bare = Shot(Color.black); camera.cullingMask = 1 << ui;
            data.renderPostProcessing = false;
            Color32[] black = Shot(Color.black), white = Shot(Color.white);
            data.renderPostProcessing = post; (camera.clearFlags, camera.backgroundColor, camera.cullingMask) = (flags, colour, layers);
            foreach (var (c, layer) in canvases) c.gameObject.layer = layer;
            foreach (var g in hidden) g.enabled = true;
            var cut = new Color32[black.Length];
            for (int i = 0; i < cut.Length; i++)
            {
                Color32 b = black[i], w = white[i], g = graded[i], o = bare[i];
                int a = 255 - Mathf.Clamp(((w.r - b.r) + (w.g - b.g) + (w.b - b.b)) / 3, 0, 255);
                if (a >= 245) a = 255; // block bodies came out 249-252: opaque
                byte Un(byte c, byte under) => a == 0 ? (byte)0 : (byte)Mathf.Clamp((c * 255 - (255 - a) * under + a / 2) / a, 0, 255);
                cut[i] = new Color32(Un(g.r, o.r), Un(g.g, o.g), Un(g.b, o.b), (byte)a);
            }
            var image = new Texture2D((int)crop.width, (int)crop.height, TextureFormat.RGBA32, false);
            image.SetPixels32(cut); image.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
        // Screen-pixel bounds of rects drawn by camera.
        static Rect Bounds(IEnumerable<Component> rects, Camera camera)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            var corners = new Vector3[4];
            foreach (RectTransform rect in rects.Select(r => r.transform))
            {
                rect.GetWorldCorners(corners);
                foreach (var corner in corners) { var p = RectTransformUtility.WorldToScreenPoint(camera, corner); min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
