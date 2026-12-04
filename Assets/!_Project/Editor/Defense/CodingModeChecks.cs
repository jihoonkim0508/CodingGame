using System;
using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // The coding panel's three tabs in the real editor (Docs/코딩_모드_3탭.md 검사): the 1-6 example, every block through the
    // Python and 자연어 tabs, errors and 에러 on blocks and lines, completion, and typed code running like built blocks.
    // Screenshots go to Report/. Batchmode: -executeMethod CodingGame.Defense.Editor.CodingModeChecks.Run (no -quit).
    [InitializeOnLoad]
    public static class CodingModeChecks
    {
        const string Running = "CodingGame.CodingModes.Check", LogPath = "TestResults/Editor/coding-modes.log";
        static readonly System.Collections.Generic.Stack<IEnumerator> run = new System.Collections.Generic.Stack<IEnumerator>();
        static CodingModeChecks()
        {
            EditorApplication.update += Tick;
        }
        [MenuItem("Tools/Develop/Verify Coding Tabs (자연어·블록·파이썬)")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START coding tabs check\n");
            SessionState.SetBool(Running, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "CodingModes");
            DevTest.PlayDefense(2, 1, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
        }
        static void Log(string line) { File.AppendAllText(LogPath, line + "\n"); Debug.Log("[CodingModes] " + line); }
        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            try
            {
                if (run.Count == 0) run.Push(Steps());
                var top = run.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) run.Push(inner); }
                else { run.Pop(); if (run.Count == 0) End("PASS coding tabs: 1-6 example, round trips, errors, 에러, bubbles, typing (pairs, Tab out, Enter, undo, Ctrl+V once a press, D2Coding), completion, typed code, hint per tab"); }
            }
            catch (Exception error) { End("FAIL " + error); }
        }
        static void End(string result)
        {
            Log(result); SessionState.SetBool(Running, false); run.Clear();
            if (!Application.isBatchMode) return;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes");
                EditorApplication.delayCall += () => EditorApplication.Exit(result.StartsWith("PASS") ? 0 : 1);
            };
            EditorApplication.isPlaying = false;
        }
        static void Require(bool value, string what) { if (!value) throw new Exception(what); Log("ok " + what); }
        static IEnumerator Wait(double seconds) { for (double end = EditorApplication.timeSinceStartup + seconds; EditorApplication.timeSinceStartup < end;) yield return null; }

        static DefenseBattle battle; static DefenseSimulation sim; static DefenseCodeEditor editor; static CommandCodingPanel panel;
        static CodeBlock B(BlockKind kind, params CodeBlock[] args) => new CodeBlock(kind, "0", args);
        static CodeBlock V(string name) => new CodeBlock(BlockKind.Variable, name);
        static CodeBlock Body(CodeBlock block, params CodeBlock[] children) { block.Body.AddRange(children); return block; }
        static string Chain() => PythonTreeCompiler.Print(panel.Program.StartChain().Select(b => b.Read()).ToList());
        static string RobotCode(int id) => PythonTreeCompiler.Print(sim.FindRobot(id).Program?.CopyBlocks() ?? Array.Empty<CodeBlock>());
        // The Python tab's text of a program: the def block's header, the program one indent in.
        static string Def(string body, string name = "robot_1") => "def " + name + "():\n" + System.Text.RegularExpressions.Regex.Replace(body, "(?m)^(?=.)", "    ");
        static int Place(RobotRole role)
        {
            int definition = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == role);
            var spec = battle.RobotDefinition(definition).stats;
            for (float x = sim.Setup.Min.X + 1; x < sim.Setup.Max.X - 1; x++)
                for (float y = sim.Setup.Min.Y + 1; y < sim.Setup.Max.Y - 1; y++)
                    if (sim.PlacementError(spec, new Point(x, y)) == null && battle.PlaceRobot(definition, new Vector3(x, 0, y))) return sim.Robots.Last().Id;
            throw new Exception("no legal placement for " + role);
        }
        static void Open(int id) { editor.Close(false); editor.Open(id); if (!editor.IsOpen) throw new Exception("editor did not open"); }
        static CommandBlockView Palette(BlockKind kind) => panel.Palette.First(p => p.view.BaseKind == kind).view;

        static void CheckForEachNameClick()
        {
            panel.ShowCategory(0);
            panel.LoadProgram("robot_1", new[] { new CodeBlock(BlockKind.ForEach, "e", B(BlockKind.GetEnemies)) });
            var loop = panel.Program.Blocks.Single();
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(loop.InputRect.gameObject, click, ExecuteEvents.pointerClickHandler);
            Require(panel.Program.Blocks.Count == 1 && loop.Body.Blocks.Count == 0,
                "clicking a placed for-each name does not add a variable assignment");
            var input = loop.InputRect.GetComponent<TMP_InputField>();
            input.text = "target";
            Require(loop.VariableName == "target", "the placed for-each name remains editable");
            EventSystem.current.SetSelectedGameObject(null);

            panel.ClearProgram();
            click.Reset();
            ExecuteEvents.Execute(Palette(BlockKind.ForEach).InputRect.gameObject, click, ExecuteEvents.pointerClickHandler);
            Require(panel.Program.Blocks.Count == 1 && panel.Program.Blocks[0].Kind == BlockKind.ForEach,
                "clicking the palette for-each name adds the loop");
        }

        static IEnumerator Steps()
        {
            battle = DevTest.Battle; sim = battle.Simulation; editor = battle.CodeEditor; panel = editor.Panel;
            battle.EditorGrantAll();
            int shooter = Place(RobotRole.Ranged); Place(RobotRole.Melee);
            yield return PlacementToast(shooter);
            Open(shooter);
            yield return Wait(.5);
            Require(panel.Mode == CodingMode.Block, "the editor opens on the 블록 tab");
            var tabs = panel.transform.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Tab")).ToList();
            Require(tabs.Count == 3 && tabs.All(t => t.gameObject.activeInHierarchy), "three tabs in the 코딩 작업 공간 header");
            CheckForEachNameClick();
            // 2026-12-04: the def row's name selected reads in a darker blue on the pale header.
            var nameField = Field<TMP_InputField>(panel, "functionName");
            nameField.ActivateInputField(); yield return Wait(.2);
            nameField.selectionAnchorPosition = 0; nameField.selectionFocusPosition = nameField.text.Length; nameField.caretBlinkRate = 0; nameField.ForceLabelUpdate();
            yield return Wait(.3);
            Directory.CreateDirectory("Report/2026-12-04");
            yield return Shot("2026-12-04/파이썬 편집기 - 이름 선택 색");
            nameField.DeactivateInputField(); UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); yield return Wait(.2);

            // Example table 1-6.
            string start = "enemy = get_nearest_enemy()\nwhile True:\n    shoot(enemy)\n";
            panel.LoadProgram("robot_1", PythonTreeParser.Parse(start).ToArray());
            panel.Program.PlaceFree(Palette(BlockKind.Slash), new Vector2(380, -330));
            panel.Program.PlaceFree(Palette(BlockKind.Shot), new Vector2(380, -440));
            yield return Wait(.3);
            Require(panel.Program.LooseRoots().Count() == 2, "1: two loose chains in the 블록 tab");
            int five = panel.History.CommitNumber;
            panel.SetMode(CodingMode.Python);
            yield return Wait(.3);
            Require(panel.PythonText == Def(start), "1: the Python text is the start chain only, under def robot_1():");
            string robotBefore = RobotCode(shooter);
            string typo = Def(start).Replace("while True:", "whlie True:");
            panel.TypePython(typo); panel.ReadPython();
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 3 && panel.Squiggles.Any(s => s.line == 3 && s.color == CommandBlockView.ErrorColor),
                "2: whlie gets a red underline on line 3 (" + panel.SyntaxError?.Text + ")");
            Require(panel.History.CommitNumber == five && RobotCode(shooter) == robotBefore, "2: the commit and the robot's code stay");
            yield return Wait(.6);
            yield return Shot("2026-11-25_파이썬 탭 문법 오류 빨간 물결 밑줄");
            yield return Wait(.2);
            panel.SetMode(CodingMode.Block);
            yield return Wait(.3);
            Require(panel.Program.LooseRoots().Count() == 2 && Chain() == start, "3: the 블록 tab comes back with its loose chains");
            Require(panel.StatusLine.GetComponent<TMP_Text>().text.Contains("파이썬 탭에 문법 오류가 있어"), "3: the status line says the Python tab has a syntax error");
            panel.SetMode(CodingMode.Python);
            yield return Wait(.2);
            Require(panel.PythonText == typo, "4: the Python tab keeps the text with the typo");
            string fixedText = start + "    x = 1\n";
            panel.TypePython(Def(fixedText)); panel.ReadPython();
            Require(panel.SyntaxError == null && panel.History.CommitNumber == five + 1, "5: fixed, it commits (" + five + " → " + panel.History.CommitNumber + ")");
            Require(RobotCode(shooter) == fixedText, "5: the robot runs the typed code");
            panel.SetMode(CodingMode.Block);
            yield return Wait(.3);
            Require(!panel.Program.LooseRoots().Any() && Chain() == fixedText, "6: the 블록 tab is rebuilt from the commit, loose chains gone");

            // The def line (2026-12-02): its name is the def block's both ways; a code without it still reads.
            panel.SetMode(CodingMode.Python); yield return Wait(.2);
            panel.TypePython(Def(fixedText, "robot_7")); panel.ReadPython();
            Require(panel.SyntaxError == null && panel.FunctionName == "robot_7" && panel.AppliedSource.StartsWith("def robot_7():"), "def robot_7(): typed renames the def block");
            panel.SetMode(CodingMode.Block); yield return Wait(.2);
            Require(panel.FunctionName == "robot_7" && Chain() == fixedText, "the 블록 tab's def row reads robot_7");
            panel.FunctionName = "robot_1";
            panel.SetMode(CodingMode.Python); yield return Wait(.2);
            Require(panel.PythonText == Def(fixedText), "renamed in the 블록 tab, the def line reads robot_1");
            panel.TypePython(Def(fixedText) + "x = 1\n"); panel.ReadPython();
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 6, "a line outside def is a syntax error on its line (" + panel.SyntaxError?.Text + ")");
            panel.TypePython(fixedText); panel.ReadPython();
            Require(panel.SyntaxError == null && panel.FunctionName == "robot_1" && Chain() == fixedText, "a code without the def line reads, the name kept");
            panel.SetMode(CodingMode.Block); yield return Wait(.2);

            // Every block kind through the Python and 자연어 tabs.
            string every = "enemy = get_nearest_enemy()\nx = get_pos_x()\ny = get_pos_y()\nr = my_attack_range()\nd = (x + 2) * (y - 1)\nwhile True:\n" +
                "    if enemy.is_dead():\n        enemy = get_nearest_enemy()\n        continue\n" +
                "    elif enemy.distance(get_my_pos()) <= r:\n        shoot(enemy)\n        slash()\n" +
                "    elif enemy.type == Enemy.Tank:\n        block()\n" +
                "    else:\n        x = 1\n" +
                "    for i in range(3):\n        if enemy.hp > 10:\n            break\n        slash()\n    if True:\n        pass\n    if False:\n        x = 1.5\n";
            panel.LoadProgram("robot_1", PythonTreeParser.Parse(every).ToArray());
            yield return Wait(.3);
            Require(Chain() == every, "every block kind loads as blocks");
            panel.SetMode(CodingMode.Python); yield return Wait(.2);
            Require(panel.PythonText == Def(every), "블록 → 파이썬: same text");
            panel.SetMode(CodingMode.Block); yield return Wait(.2);
            Require(Chain() == every, "파이썬 → 블록: same tree");
            panel.SetMode(CodingMode.Natural); yield return Wait(.4);
            Require(Chain() == every, "블록 → 자연어: same tree");
            var loop = panel.Program.StartChain().First(b => b.Kind == BlockKind.While);
            Require(loop.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "계속 반복하기" && t.gameObject.activeInHierarchy), "자연어 words on the loop");
            panel.SetMode(CodingMode.Block); yield return Wait(.2);
            Require(Chain() == every && !loop.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "계속 반복하기"), "자연어 → 블록: same tree, Python words back");

            // Screens of the three tabs on a readable program.
            string shown = "enemy = get_nearest_enemy()\nwhile True:\n    if enemy.is_dead():\n        enemy = get_nearest_enemy()\n" +
                "    if enemy.distance(get_my_pos()) <= my_attack_range():\n        shoot(enemy)\n";
            panel.LoadProgram("robot_1", PythonTreeParser.Parse(shown).ToArray());
            panel.SetMode(CodingMode.Natural); yield return Wait(.5);
            yield return Shot("2026-11-25_자연어 탭");
            yield return Wait(.2);
            panel.SetMode(CodingMode.Block); yield return Wait(.5);
            yield return Shot("2026-11-25_블록 탭");
            yield return Wait(.2);
            panel.SetMode(CodingMode.Python); yield return Wait(.5);
            yield return Shot("2026-11-25_파이썬 탭 다크 테마");
            yield return Wait(.2);
            // 2026-12-02: the def line on top, no block list (the code area takes its room), the caret and the selection seen
            // over the current line's band.
            var input = panel.GetComponentsInChildren<TMP_InputField>(true).First(f => f.name == "PythonInput");
            var library = panel.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "Library");
            float Left(Transform t) { var c = new Vector3[4]; ((RectTransform)t).GetWorldCorners(c); return c[0].x; }
            Require(input.text.StartsWith("def robot_1():\n    enemy = get_nearest_enemy()\n") && !library.gameObject.activeInHierarchy &&
                Mathf.Abs(Left(input.transform.parent) - Left(library.transform)) < 1, "파이썬 탭: the def line first, no block list, the code area from its left edge");
            yield return Shot("2026-12-02_파이썬 탭 def 줄과 블록 목록 없앤 코드 칸");
            float blink = input.caretBlinkRate; input.caretBlinkRate = 0; // a still caret for the picture (it blinks in play)
            input.ActivateInputField();
            for (double end = EditorApplication.timeSinceStartup + 5; !input.isFocused && EditorApplication.timeSinceStartup < end;) yield return null;
            yield return Wait(.3); // the focus selects all first
            int lineTwo = input.text.IndexOf('\n', input.text.IndexOf('\n') + 1);
            input.caretPosition = lineTwo; input.ForceLabelUpdate(); yield return Wait(.3); // drawn again (a still caret does not blink a redraw)
            var area = input.textViewport;
            Require(input.isFocused && area.GetChild(area.childCount - 1).GetComponent<TMP_SelectionCaret>(), "the caret is drawn last in the text area, over the current line's band");
            yield return Shot("2026-12-02_파이썬 탭 깜빡이는 커서 보임");
            input.caretPosition = input.text.IndexOf("get_nearest_enemy"); input.selectionFocusPosition = lineTwo; input.ForceLabelUpdate(); yield return Wait(.3);
            yield return Shot("2026-12-02_파이썬 탭 선택 영역 보임");
            input.caretBlinkRate = blink; input.DeactivateInputField(); yield return Wait(.2);
            Require(library.gameObject.activeInHierarchy == false, "still no block list");
            panel.SetMode(CodingMode.Block); yield return Wait(.2);
            Require(library.gameObject.activeInHierarchy && Left(input.transform.parent) > Left(library.transform) + 100, "the 블록 tab: the block list back, the code area beside it");
            panel.SetMode(CodingMode.Python); yield return Wait(.2);
            yield return Typing(input);

            // Completion and the parameter hint.
            panel.TypePython(Def(shown) + "    e = get");
            Require(panel.CompletionItems.Count >= 3 && panel.CompletionItems.All(i => i.Text.StartsWith("get")), "get offers the get_ functions");
            yield return Wait(.3);
            yield return Shot("2026-11-25_파이썬 탭 자동 완성 둥근 목록");
            yield return Wait(.2);
            panel.TypePython(Def(shown) + "    e = get_n");
            Require(panel.CompletionItems.Count > 0 && panel.CompletionItems[0].Text == "get_nearest_enemy()", "get_n offers get_nearest_enemy() first");
            panel.AcceptCompletion();
            Require(panel.PythonText == Def(shown) + "    e = get_nearest_enemy()", "Tab puts it in");
            panel.TypePython(Def(shown) + "    shoot(");
            Require(panel.HintText != null && panel.HintText.StartsWith("shoot(적)"), "shoot( shows its hint: " + panel.HintText);
            panel.CloseCompletion();

            // 에러 and 오류: the enemy found once before the loop, an empty slot.
            panel.TypePython(Def("enemy = get_nearest_enemy()\nwhile True:\n    shoot(enemy)\n")); panel.ReadPython();
            Require(panel.Problems.Any(p => !p.error && p.message == CodeLint.StaleEnemy) && panel.IsApplied, "the enemy found before the loop: 에러, still runs");
            Require(panel.Squiggles.Any(s => s.line == 3 && s.color == CommandCodingPanel.WarningLine), "yellow underline on line 3");
            Require(panel.StatusLine.GetComponent<TMP_Text>().text.Contains("오류 0 · 에러 1"), "status counts: " + panel.StatusLine.GetComponent<TMP_Text>().text);
            yield return Wait(.3);
            yield return Shot("2026-11-25_파이썬 탭 에러 노란 밑줄");
            yield return Wait(.2);
            panel.TypePython(Def("enemy = get_nearest_enemy()\nwhile True:\n    shoot(___)\n")); panel.ReadPython();
            string why = panel.Problems.FirstOrDefault(p => p.error).message;
            Require(why != null && !panel.IsApplied && panel.Squiggles.Any(s => s.line == 4 && s.color == CommandBlockView.ErrorColor), "an empty slot: 오류, the robot stops (" + why + ")");
            yield return HoverRange(4);
            yield return Shot("2026-12-02_파이썬 탭 빨간 밑줄 글자에 0.5초 올리면 오류 메시지");
            HoverAt(Vector2.zero);
            Require(panel.TipText == null, "the message goes when the pointer leaves the underline");
            panel.SetMode(CodingMode.Block); yield return Wait(.3);
            Require(panel.Problems.FirstOrDefault(p => p.error).message == why, "the same 오류 in the 블록 tab");
            var red = panel.Program.AllBlocks().FirstOrDefault(b => b.Problem != null);
            Require(red && red.ProblemIsError && red.Kind == BlockKind.Shot, "red border on the shoot line");

            // Border screen: a red line (empty slot) and a yellow one (the loop on an enemy found before it).
            panel.LoadProgram("robot_1", new[] { new CodeBlock(BlockKind.DeclareVariable, "enemy", B(BlockKind.NearestEnemy)), Body(B(BlockKind.While), new CodeBlock(BlockKind.DeclareVariable, "x", new CodeBlock(BlockKind.Variable, "enemy")), new CodeBlock(BlockKind.Shot, "0", new CodeBlock[] { null })) });
            yield return Wait(.4);
            var lines = panel.Program.AllBlocks().Where(b => b.Problem != null).ToList();
            Require(lines.Any(b => b.ProblemIsError && b.Kind == BlockKind.Shot) && lines.Any(b => !b.ProblemIsError && b.Kind == BlockKind.While), "red on shoot(___) and yellow on the loop together");
            Require(panel.StatusLine.GetComponent<TMP_Text>().text.Contains("오류 1 · 에러 1"), "status counts both: " + panel.StatusLine.GetComponent<TMP_Text>().text);
            var stale = panel.Program.AllBlocks().First(b => b.Kind == BlockKind.While);
            var panelFrame = typeof(CommandCodingPanel).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            stale.OnPointerEnter(null); panelFrame.Invoke(panel, null);
            Require(panel.TipText == null, "pointing at the yellow line: no message at once");
            // Rested HoverDelay (batchmode plays few frames: the pointer's arrival set back by hand, then a frame).
            typeof(CommandCodingPanel).GetField("hoverBlockSince", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(panel, Time.unscaledTime - CommandCodingPanel.HoverDelay - .01f);
            panelFrame.Invoke(panel, null);
            yield return Wait(.3);
            Require(panel.TipText != null && panel.TipText.Contains(CodeLint.StaleEnemy), "resting " + CommandCodingPanel.HoverDelay + " s on the yellow line shows its message: " + panel.TipText);
            yield return Shot("2026-12-02_오류 블록에 0.5초 올리면 메시지");
            yield return Wait(.2);
            stale.OnPointerExit(null);
            Require(panel.TipText == null, "the message goes when the pointer leaves");
            panel.Program.AllBlocks().First(b => b.Kind == BlockKind.Shot).Arguments[0].Insert(panel.VariableTemplate, 0);
            panel.Program.AllBlocks().Last(b => b.Kind == BlockKind.Variable).SetText("enemy"); // the first is x = enemy's
            yield return Wait(.3);
            Require(stale.Problem != null && !stale.ProblemIsError && panel.IsApplied && !panel.Program.AllBlocks().Any(b => b.ProblemIsError && b.Problem != null),
                "the slot filled: red gone, yellow stays on the loop, the robot runs");

            // A new 오류 shows no message: its ! blinks three times (the message does not); nothing blinks again on an unchanged
            // line; clicking ! shows the message, still. After the load (before it, the slot just filled could still be blinking).
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("while True:\n    enemy = get_nearest_enemy()\n    shoot(enemy)\n").ToArray());
            yield return Wait(.8);
            Require(panel.BlinkingMark == null && panel.TipText == null, "an opened program's problems do not blink");
            panel.Program.StartChain()[0].Body.Insert(Palette(BlockKind.Shot), 2);
            var shot = panel.Program.AllBlocks().First(b => b.Kind == BlockKind.Shot && b.Problem != null);
            string popped = shot.Problem;
            Require(popped.Contains("공격 대상") && panel.TipText == null && panel.BlinkingMark && panel.BlinkingMark == shot.ProblemBadge,
                "a new 오류: no message, its ! blinks (" + popped + ")");
            yield return Wait(.05);
            yield return Shot("2026-12-02_새 오류는 느낌표만 깜박임");
            var badgeGroup = shot.ProblemBadge.GetComponent<CanvasGroup>();
            for (double end = EditorApplication.timeSinceStartup + 10; panel.BlinkingMark && EditorApplication.timeSinceStartup < end;) yield return null;
            Require(!panel.BlinkingMark && panel.BubbleBlinks == 3 && panel.TipText == null && badgeGroup && badgeGroup.alpha == 1, $"the ! blinked {panel.BubbleBlinks} times and stays lit, no message");
            Require(shot.ProblemIsError && shot.GetComponentsInChildren<Button>().Any(b => b.name == "Badge"), "the red border and ! stay");
            panel.FunctionName = "robot_9"; panel.FunctionName = "robot_1";
            Require(!panel.BlinkingMark, "an edit that leaves the 오류 as it was does not blink it again");
            shot.GetComponentsInChildren<Button>().First(b => b.name == "Badge").onClick.Invoke();
            Require(panel.BubbleText == popped && panel.TipText == popped, "clicking ! shows the message");
            yield return Wait(.1);
            var tipGroup = panel.TipText != null ? GameObject.Find("ProblemTip").GetComponent<CanvasGroup>() : null;
            Require(!tipGroup || tipGroup.alpha == 1, "the message does not blink");
            yield return Wait(.15);
            yield return Shot("2026-11-25_느낌표 눌러 다시 보기");
            panel.SetMode(CodingMode.Python); yield return Wait(.3);
            Require(panel.BubbleText == popped || panel.BubbleText == null, "a tab switch is no new 오류");
            var gutter = panel.GutterMarks;
            Require(gutter.Count == 1, "one ! in the Python gutter (" + gutter.Count + ")");
            gutter[0].onClick.Invoke();
            Require(panel.BubbleText != null && panel.BubbleText.StartsWith("5번째 줄: ") && panel.BubbleText.Contains("공격 대상"), "the gutter's ! shows the line's message: " + panel.BubbleText);
            panel.SetMode(CodingMode.Block);

            // Bubble layout: padding round centred text, as wide as the text up to the workspace, then more lines.
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("enemy = get_nearest_enemy()\nwhile True:\n    x = ___\n    shoot(enemy)\n").ToArray());
            yield return Wait(.3);
            panel.ReshowProblem(panel.Program.AllBlocks().First(b => b.Problem != null && b.ProblemIsError));
            yield return Wait(.8);
            BubbleFits("short 오류 in the 블록 tab", 1, true);
            yield return Shot("2026-11-25_오류 말풍선 짧은 글");
            panel.SetMode(CodingMode.Natural);
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("enemy = get_nearest_enemy()\nwhile True:\n    shoot(___)\n    x = 1\n").ToArray());
            yield return Wait(.4);
            panel.ReshowProblem(panel.Program.AllBlocks().First(b => b.Problem != null && b.ProblemIsError));
            yield return Wait(.8);
            BubbleFits("long 오류 in the 자연어 tab", 2, true);
            yield return Shot("2026-11-25_오류 말풍선 긴 글 여러 줄");
            panel.SetMode(CodingMode.Python); yield return Wait(.3);
            panel.TypePython(Def("enemy = get_nearest_enemy()\nwhile True:\n    shoot(enemy)\n")); panel.ReadPython();
            yield return Wait(.2);
            panel.GutterMarks[0].onClick.Invoke();
            yield return Wait(.8);
            BubbleFits("에러 in the 파이썬 tab", 0, false);
            yield return Shot("2026-11-25_에러 말풍선 파이썬 탭");
            panel.SetMode(CodingMode.Block);

            // Another robot's attack (2026-12-05): slash() on this shooter runs at a tenth of the damage, an 에러 (yellow !) in
            // every tab, and the robot still runs it.
            string offRole = DefenseCodeEditor.ActionWarningText(BlockKind.Slash, .1f);
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("while True:\n    slash()\n").ToArray());
            yield return Wait(.4);
            var slashLine = panel.Program.AllBlocks().First(b => b.Kind == BlockKind.Slash);
            Require(offRole == "slash()은(는) 이 로봇의 공격이 아니라 피해가 1/10만 들어가요" && slashLine.Problem == offRole && !slashLine.ProblemIsError &&
                slashLine.ProblemBadge && panel.IsApplied, "a shooter's slash(): yellow ! with the 1/10 message, still runs (" + slashLine.Problem + ")");
            Require(panel.StatusLine.GetComponent<TMP_Text>().text.Contains("오류 0 · 에러 1"), "off-role status counts: " + panel.StatusLine.GetComponent<TMP_Text>().text);
            Directory.CreateDirectory("Report/2026-12-05");
            slashLine.GetComponentsInChildren<Button>().First(b => b.name == "Badge").onClick.Invoke();
            yield return Wait(.3);
            yield return Shot("2026-12-05/원거리 로봇 slash() 블록 탭 노란 느낌표");
            panel.SetMode(CodingMode.Python); yield return Wait(.3);
            Require(panel.Squiggles.Any(s => s.line == 3 && s.color == CommandCodingPanel.WarningLine) && panel.GutterMarks.Count == 1, "a shooter's slash(): yellow line and ! in the 파이썬 tab");
            panel.GutterMarks[0].onClick.Invoke();
            Require(panel.BubbleText != null && panel.BubbleText.Contains(offRole), "the 파이썬 tab's ! shows the 1/10 message: " + panel.BubbleText);
            yield return Wait(.3);
            yield return Shot("2026-12-05/원거리 로봇 slash() 파이썬 탭 노란 느낌표");
            panel.SetMode(CodingMode.Natural); yield return Wait(.3);
            slashLine = panel.Program.AllBlocks().First(b => b.Kind == BlockKind.Slash);
            Require(slashLine.Problem == offRole && !slashLine.ProblemIsError && slashLine.ProblemBadge, "a shooter's slash(): yellow ! in the 자연어 tab");
            panel.SetMode(CodingMode.Block);

            // Typed code runs like the same code built from blocks.
            Open(shooter); yield return Wait(.2);
            panel.SetMode(CodingMode.Block);
            panel.LoadProgram("robot_1", PythonTreeParser.Parse(shown).ToArray());
            string built = panel.AppliedSource;
            panel.ClearProgram();
            panel.SetMode(CodingMode.Python); yield return Wait(.2);
            panel.TypePython(shown); // without the def line, as lesson codes are kept: it reads all the same
            // The panel's frame, run by hand: batchmode plays few frames, so the 0.5 s pause is set back on the clock.
            var frame = typeof(CommandCodingPanel).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var edited = typeof(CommandCodingPanel).GetField("pythonEdited", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            frame.Invoke(panel, null);
            Require(panel.AppliedSource != built, "nothing applied before the 0.5 s pause");
            edited.SetValue(panel, Time.unscaledTime - .6f);
            frame.Invoke(panel, null);
            Require(panel.AppliedSource == built && RobotCode(shooter) == shown, "after the pause the typed Python applies the same code as the blocks" +
                $" [applied={panel.AppliedSource}] [built={built}] [robot={RobotCode(shooter)}] [status={panel.StatusLine.GetComponent<TMP_Text>().text}]");
            // The tab is kept when the editor closes and opens again.
            editor.Close(false); editor.Open(shooter); yield return Wait(.2);
            Require(panel.Mode == CodingMode.Python && panel.PythonText == shown, "the Python tab and its text are kept on reopening");
            panel.SetMode(CodingMode.Block);

            // The 예제 힌트: this wave's code for the robot being edited (GameData/Hint.md; 2-1's shooter: its shoot code), with
            // no lesson running, in the form of the tab, following a tab change while it is open: the picture of its blocks in
            // that tab (TutorialHintPictures) in 블록 and 자연어, the code as coloured Python text in 파이썬.
            string hint = editor.HintCode;
            Require(hint.Contains("shoot(") && !hint.Contains("slash("), "the shooter's hint is this wave's shooter code: " + hint);
            var view = Field<CodeEditorView>(editor, "view");
            Image picture = Field<Image>(view, "hintPicture"); TMP_Text text = Field<TMP_Text>(view, "hintText");
            string Shown() => picture.gameObject.activeSelf ? "picture " + (picture.sprite ? picture.sprite.name : "none") : text.gameObject.activeSelf ? "text " + text.text : "nothing";
            Require(Field<Button>(view, "hint").gameObject.activeSelf, "the hint button shows outside a lesson");
            var hintIcon = Field<Button>(view, "hint").GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Icon");
            Require(hintIcon && hintIcon.sprite && hintIcon.sprite.name == "search", "the button shows the magnifier icon");
            yield return Wait(.2); // the blocks laid out after the tab change
            yield return Shot("2026-12-02_힌트 버튼 이름과 글꼴");
            // 디버's gate shows until its 보기 has been pressed once (2026-12-03, StageProgress.HintGatePassed, kept in PlayerPrefs):
            // checked from a player who never passed it, and put back as it was afterwards.
            bool gatePassed = StageMap.StageProgress.HintGatePassed;
            StageMap.StageProgress.HintGatePassed = false;
            Field<Button>(view, "hint").onClick.Invoke();
            yield return Wait(.3);
            var gate = Field<GameObject>(view, "hintGate");
            Require(editor.HintOpen && !view.HintRevealed && gate.activeInHierarchy && Shown() == "nothing" &&
                gate.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("사고하는 과정이 중요해요!")) && gate.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "디버"),
                "힌트 first shows 디버's gate, not the hint");
            yield return Shot("2026-12-02_힌트 누르면 디버가 먼저 말함");
            Field<Button>(view, "hintClose").onClick.Invoke();
            Require(!editor.HintOpen, "닫기 closes the hint");
            Field<Button>(view, "hint").onClick.Invoke();
            yield return Wait(.3);
            Require(!StageMap.StageProgress.HintGatePassed, "닫기 on the gate does not count as passing it");
            Field<Button>(view, "hintReveal").onClick.Invoke();
            Require(view.HintRevealed && !gate.activeSelf, "보기 shows the hint");
            Require(StageMap.StageProgress.HintGatePassed, "보기 is remembered (StageProgress.HintGatePassed)");
            foreach (var (mode, tab) in new[] { (CodingMode.Block, "블록"), (CodingMode.Natural, "자연어"), (CodingMode.Python, "파이썬") })
            {
                panel.SetMode(mode); yield return Wait(.5);
                string expected = mode == CodingMode.Python ? "text " + PythonTreeParser.Colorize(hint) : "picture " + Path.GetFileName(DefenseCodeEditor.HintPicture(hint, mode));
                var size = ((RectTransform)picture.transform.parent).rect.size;
                Require(editor.HintOpen && Shown() == expected && text.richText && size.x > 120 && size.y > 90, $"예제 힌트 in the {tab} tab: {Shown()} in {size.x:0}x{size.y:0}");
                yield return Shot("2026-12-01_예제 힌트 " + tab + " 탭");
            }
            panel.SetMode(CodingMode.Block);
            Field<Button>(view, "hint").onClick.Invoke();
            Require(!editor.HintOpen, "the hint button closes the hint");
            Field<Button>(view, "hint").onClick.Invoke();
            Require(editor.HintOpen && view.HintRevealed && !gate.activeSelf, "once 보기 was pressed, 힌트 opens the hint itself, no gate");
            // 2026-12-04 ('힌트가 뜨면 뒤에 어두워지는데 그것도 없애줘'): nothing dims the editor behind the open hint.
            var popup = (RectTransform)Field<GameObject>(view, "hintPopup").transform;
            Require(popup.parent.Cast<Transform>().All(t => t.name != "HintDim") && popup.Find("Window/Shadow"),
                "no dim behind the hint (the window keeps its own drop shadow)");
            yield return Wait(.3);
            yield return Shot("2026-12-03_힌트 창");
            // A lesson's spotlight lets presses over the open window through (TutorialDirector.OverHintWindow), so its ✕ works there,
            // and a press on it is not a click for 디버's next line (InHintWindow).
            var root = popup.GetComponentInParent<Canvas>().rootCanvas;
            var corners = new Vector3[4]; popup.GetWorldCorners(corners);
            var middle = RectTransformUtility.WorldToScreenPoint(root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera, (corners[0] + corners[2]) / 2);
            Require(editor.HintWindowContains(middle) && !editor.HintWindowContains(Vector2.zero) && editor.InHintWindow(popup.Find("Window/Frame").gameObject) &&
                !editor.InHintWindow(Field<Button>(view, "hint").gameObject), "the open hint window is found under the pointer, and only there");
            // Its grip (bottom-right) scales the whole window (2026-12-04, '이 창 크기 조정 가능하게 해줘 전체 사이즈가 크고 작게 최소
            // 크기 최대 크기 정해주고'): part of the window, so a lesson lets it through and 디버 leaves a drag on it alone; dragged
            // far past either bound, through the grip's own handler, it stops at HintScaleMax (or where the window just fits
            // the canvas) and at HintScaleMin, the window on the canvas, its top-left corner kept while it shrinks; the scale is
            // kept for the next opening. The player's kept scale is put back afterwards.
            var grip = (RectTransform)popup.Find("ResizeGrip");
            Require(grip && grip.gameObject.activeInHierarchy && grip.GetComponent<Graphic>().raycastTarget && grip.GetComponent<UnityEngine.EventSystems.IDragHandler>() != null,
                "the hint window has its resize grip");
            float keptScale = CodeEditorView.KeptHintScale;
            var gripCamera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            var gripRaycaster = root.GetComponent<GraphicRaycaster>();
            Vector2 GripAt() { var c = new Vector3[4]; grip.GetWorldCorners(c); return RectTransformUtility.WorldToScreenPoint(gripCamera, (c[0] + c[2]) / 2); }
            Vector3 WindowCorner(int i) { var c = new Vector3[4]; popup.GetWorldCorners(c); return c[i]; }
            bool OnCanvas()
            {
                var c = new Vector3[4]; ((RectTransform)root.transform).GetWorldCorners(c);
                Vector3 low = WindowCorner(0), high = WindowCorner(2);
                return low.x >= c[0].x - .5f && low.y >= c[0].y - .5f && high.x <= c[2].x + .5f && high.y <= c[2].y + .5f;
            }
            void DragGrip(Vector2 by)
            {
                var from = GripAt();
                var data = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
                    position = from, pressPosition = from, pointerPressRaycast = new UnityEngine.EventSystems.RaycastResult { module = gripRaycaster, gameObject = grip.gameObject } };
                UnityEngine.EventSystems.ExecuteEvents.Execute(grip.gameObject, data, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
                data.position = from + by;
                UnityEngine.EventSystems.ExecuteEvents.Execute(grip.gameObject, data, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
                UnityEngine.EventSystems.ExecuteEvents.Execute(grip.gameObject, data, UnityEngine.EventSystems.ExecuteEvents.endDragHandler);
            }
            Require(editor.HintWindowContains(GripAt()) && editor.InHintWindow(grip.gameObject), "the grip is part of the hint window (a lesson's spotlight lets it through, 디버 leaves it alone)");
            DragGrip(new Vector2(4000, -4000));
            float largest = view.HintWindowScale, fits = view.HintScaleFit;
            Require(Mathf.Abs(largest - Mathf.Min(CodeEditorView.HintScaleMax, fits)) < .001f && OnCanvas() && Mathf.Abs(CodeEditorView.KeptHintScale - largest) < .001f,
                $"dragged far out, the window stops at {largest:0.###} (HintScaleMax {CodeEditorView.HintScaleMax}, fits to {fits:0.###}), on the canvas, and that is kept");
            yield return Wait(.2);
            yield return Shot("2026-12-04_힌트 창 크기 최대");
            var topLeft = WindowCorner(1);
            DragGrip(new Vector2(-4000, 4000));
            float smallest = view.HintWindowScale;
            Require(Mathf.Abs(smallest - CodeEditorView.HintScaleMin) < .001f && OnCanvas() && (WindowCorner(1) - topLeft).magnitude < 1 &&
                Mathf.Abs(CodeEditorView.KeptHintScale - smallest) < .001f,
                $"dragged far in, the window stops at {smallest:0.###} (HintScaleMin {CodeEditorView.HintScaleMin}), its top-left corner kept {(WindowCorner(1) - topLeft).magnitude:0.#} away, and that is kept");
            yield return Wait(.2);
            yield return Shot("2026-12-04_힌트 창 크기 최소");
            view.ScaleHint(100);
            Require(Mathf.Abs(view.HintWindowScale - Mathf.Min(CodeEditorView.HintScaleMax, view.HintScaleFit)) < .001f && OnCanvas(), "ScaleHint past the largest stops there too");
            view.ScaleHint(.01f);
            Require(Mathf.Abs(view.HintWindowScale - CodeEditorView.HintScaleMin) < .001f, "ScaleHint past the smallest stops there too");
            Field<Button>(view, "hint").onClick.Invoke();
            Require(!editor.HintOpen && !editor.HintWindowContains(middle), "the hint button closes the hint again");
            // Only its ✕ (and 힌트, and the editor closing) closes it (2026-12-04, '엑스를 눌러야만 없어지게 바꿔줘').
            Field<Button>(view, "hint").onClick.Invoke();
            var x = popup.Find("Window/TitleBar/Close").GetComponent<Button>();
            Require(editor.HintOpen && x.gameObject.activeInHierarchy, "the hint opens again, with its ✕");
            Require(Mathf.Abs(view.HintWindowScale - CodeEditorView.HintScaleMin) < .001f, $"it opens again at the scale it was left at: {view.HintWindowScale:0.###}");
            // It opens snug in the code area's top-right corner, under the editor's top bar and 파이썬 tab, at its scale (2026-12-04,
            // '힌트 키면 저 사진 처럼 끝 부분 맞춰서 나타나게 해줘'): its top-right corner on the code area's.
            var areaCorners = new Vector3[4]; panel.CodeArea.GetWorldCorners(areaCorners);
            Vector2 areaCorner = popup.parent.InverseTransformPoint(areaCorners[2]), hintCorner = popup.parent.InverseTransformPoint(WindowCorner(2));
            Require((areaCorner - hintCorner).magnitude < .5f, $"the hint opens with its top-right corner on the code area's: {hintCorner} for {areaCorner}");
            x.onClick.Invoke();
            Require(!editor.HintOpen, "its ✕ closes the hint");
            CodeEditorView.KeptHintScale = keptScale;
            StageMap.StageProgress.HintGatePassed = gatePassed;
            yield return Blocks1202();
            yield return MainDef1203();
            yield return EscSlider1205();
        }
        // 2026-12-05: a volume slider picked in the ESC menu stays selected; Left/Right move it 1% (held: repeating) and the
        // UI's own arrow navigation is off meanwhile; a click elsewhere (selection cleared) gives the arrows back.
        static IEnumerator EscSlider1205()
        {
            editor.Close(false); yield return Wait(.3);
            var menu = UnityEngine.Object.FindAnyObjectByType<CodingGame.UI.EscMenuController>();
            Require(menu != null, "the battle has the ESC menu");
            menu.Show(true); yield return Wait(.5);
            var view = UnityEngine.Object.FindAnyObjectByType<CodingGame.UI.EscMenuView>();
            var sound = Field<Slider>(view, "sound"); var events = UnityEngine.EventSystems.EventSystem.current;
            bool navigation = events.sendNavigationEvents;
            var keyboard = UnityEngine.InputSystem.Keyboard.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            void Hold(params UnityEngine.InputSystem.Key[] keys) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys)); UnityEngine.InputSystem.InputSystem.Update(); }
            float kept = sound.value;
            sound.value = .5f; events.SetSelectedGameObject(sound.gameObject); yield return Wait(.2);
            Require(view.SelectedSlider == sound && !events.sendNavigationEvents, "the picked slider stays selected; the UI's arrow navigation is off");
            Hold(UnityEngine.InputSystem.Key.RightArrow); yield return null; yield return null; Hold();
            Require(Mathf.Abs(sound.value - .51f) < .001f, $"Right once: 50% → 51% ({sound.value:0.###})");
            Hold(UnityEngine.InputSystem.Key.LeftArrow); yield return null; yield return null; Hold(); yield return null;
            Hold(UnityEngine.InputSystem.Key.LeftArrow); yield return null; yield return null; Hold();
            Require(Mathf.Abs(sound.value - .49f) < .001f, $"Left twice: 49% ({sound.value:0.###})");
            Hold(UnityEngine.InputSystem.Key.RightArrow); yield return Wait(.8); Hold();
            Require(sound.value > .55f && events.currentSelectedGameObject == sound.gameObject, $"Right held: repeats past 55% ({sound.value:0.###}), the slider still selected");
            sound.value = .73f; yield return Wait(.3);
            yield return Shot("2026-12-05/2026-12-05_ESC 음량 슬라이더 선택");
            events.SetSelectedGameObject(null); yield return Wait(.2);
            Require(view.SelectedSlider == null && events.sendNavigationEvents == navigation, "a click elsewhere clears it: the arrows are the UI's again");
            sound.value = kept; menu.Show(false); yield return Wait(.3);
        }
        // 2026-12-03: the robot's own def card (the one the game calls) is pastel blue; a def card placed from the list (func_1) stays green.
        static IEnumerator MainDef1203()
        {
            panel.SetMode(CodingMode.Python); // a def is a function card only through the Python tab's reader (FunctionCardChecks)
            panel.TypePython("def robot_1():\n    func_1()\n    x = 1\n\ndef func_1():\n    slash()\n"); panel.ReadPython();
            yield return Wait(.3);
            panel.SetMode(CodingMode.Block);
            yield return Wait(.5);
            var placed = panel.Program.Functions().First();
            Require(panel.DefBlock.GetComponent<CommandBlockShape>().color == UITheme.MainDef && placed.GetComponent<CommandBlockShape>().color != UITheme.MainDef &&
                placed.GetComponent<CommandBlockShape>().color.g > placed.GetComponent<CommandBlockShape>().color.r, "the main def card is pastel blue, the placed def func_1 is green");
            yield return Shot("2026-12-03_main def 파스텔 파랑");
        }
        // 2026-12-02: the block list without sideways scrolling, 자연어 blocks as wide as their words and left-aligned, the 적
        // slot's word in its pill's middle, an empty slot drawn empty, and the drop preview on the code's very top.
        static IEnumerator Blocks1202()
        {
            var list = panel.Palette[0].view.GetComponentInParent<ScrollRect>(true);
            var viewCorners = new Vector3[4]; list.viewport.GetWorldCorners(viewCorners);
            foreach (var mode in new[] { CodingMode.Block, CodingMode.Natural })
            {
                panel.SetMode(mode);
                for (int category = 0; category < 4; category++)
                {
                    panel.ShowCategory(category); yield return Wait(.3);
                    var c = new Vector3[4];
                    var wide = panel.Palette.Where(p => p.view.gameObject.activeInHierarchy).Select(p => p.view).Concat(new[] { panel.VariableTemplate }.Where(v => v.gameObject.activeInHierarchy))
                        .Where(v => { v.Rect.GetWorldCorners(c); return c[2].x > viewCorners[2].x + .5f; }).Select(v => v.Kind).ToList();
                    Require(!list.horizontal && list.content.rect.width <= list.viewport.rect.width + .5f && wide.Count == 0,
                        $"{mode} tab, list {category}: no sideways scroll, every block inside the list ({string.Join(", ", wide)})");
                }
            }
            // The list with the block drawn smallest to fit, in the 자연어 tab.
            int smallest = Enumerable.Range(0, 4).OrderBy(c => panel.Palette.Where(p => p.category == c).Select(p => p.view.Rect.localScale.x).DefaultIfEmpty(1).Min()).First();
            panel.ShowCategory(smallest); yield return Wait(.3);
            Log("smallest list " + smallest + ": " + string.Join(", ", panel.Palette.Where(p => p.category == smallest && p.view.Rect.localScale.x < 1).Select(p => p.view.Kind + " " + p.view.Rect.localScale.x.ToString("0.00"))));
            yield return Shot("2026-12-02_블록 인벤토리 가로 스크롤 없음");

            // 자연어: a short line as wide as its words, words from the left; 적 in the middle of its pill.
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("enemy = get_nearest_enemy()\nwhile True:\n    slash()\n    shoot(___)\n").ToArray());
            yield return Wait(.4);
            var slash = panel.Program.AllBlocks().First(b => b.Kind == BlockKind.Slash);
            var row = slash.Rect.GetChild(0).GetComponent<HorizontalLayoutGroup>();
            Require(slash.Rect.rect.width < 100 && row.childAlignment == TextAnchor.MiddleLeft, $"자연어 베기: {slash.Rect.rect.width:0} wide, words {row.childAlignment}");
            yield return Shot("2026-12-02_자연어 블록 왼쪽 정렬 글자 크기만큼");
            foreach (var shotBlock in new[] { panel.Palette.First(p => p.view.BaseKind == BlockKind.Shot).view, panel.Program.AllBlocks().First(b => b.Kind == BlockKind.Shot) })
            {
                var slot = shotBlock.Arguments[0];
                var hint = slot.GetComponentsInChildren<TMP_Text>().First(t => t.transform.parent == slot.transform);
                hint.ForceMeshUpdate();
                var info = hint.textInfo; float left = float.MaxValue, right = float.MinValue;
                for (int i = 0; i < info.characterCount; i++) if (info.characterInfo[i].isVisible) { left = Mathf.Min(left, info.characterInfo[i].bottomLeft.x); right = Mathf.Max(right, info.characterInfo[i].topRight.x); }
                float middle = slot.Rect.InverseTransformPoint(hint.rectTransform.TransformPoint(new Vector3((left + right) / 2, 0))).x - slot.Rect.rect.center.x;
                Require(Mathf.Abs(middle) <= 1, $"'{hint.text}' in its pill ({(shotBlock.IsPalette ? "list" : "code")}): {middle:0.0} off the middle");
            }
            panel.ShowCategory(1); yield return Wait(.3);
            yield return Shot("2026-12-02_적에게 쏘기 적 글자 가운데");
            // The empty slot in the Python tab: a blank box where ___ is (the text keeps ___ for the parser).
            panel.SetMode(CodingMode.Python); yield return Wait(.4);
            var painted = panel.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.text.Contains("<mark="));
            Require(panel.PythonText.Contains("shoot(" + PythonTreeCompiler.Hole + ")") && painted && !System.Text.RegularExpressions.Regex.Replace(painted.text, "<color=#00000000>___</color>", "").Contains("___"),
                "the Python tab draws the empty slot as a blank box");
            yield return Shot("2026-12-02_파이썬 탭 빈칸은 빈 슬롯으로");
            panel.SetMode(CodingMode.Block); yield return Wait(.3);

            // A line dragged from the list onto the very top of the code: the preview shows there, the code moves down.
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("x = 1\ny = 2\n").ToArray());
            yield return Wait(.4);
            var raycaster = panel.GetComponentInParent<GraphicRaycaster>(true); var camera = raycaster.eventCamera;
            var source = panel.Palette.First(p => p.view.BaseKind == BlockKind.Slash).view;
            panel.ShowCategory(panel.Palette.First(p => p.view.BaseKind == BlockKind.Slash).category); yield return Wait(.3);
            var first = panel.Program.StartChain()[0];
            var cs = new Vector3[4]; source.Rect.GetWorldCorners(cs);
            Vector2 press = RectTransformUtility.WorldToScreenPoint(camera, cs[1]) + new Vector2(12, -12);
            first.Rect.GetWorldCorners(cs);
            Vector2 top = RectTransformUtility.WorldToScreenPoint(camera, cs[1]) + new Vector2(12, -12 + 20);
            var drag = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
                position = press, pressPosition = press, pointerPressRaycast = new UnityEngine.EventSystems.RaycastResult { module = raycaster } };
            float firstTop = first.Rect.anchoredPosition.y;
            panel.BeginDrag(source, drag);
            drag.position = Vector2.Lerp(press, top, .5f); panel.MoveDrag(drag); yield return null;
            drag.position = top; panel.MoveDrag(drag); yield return null;
            Canvas.ForceUpdateCanvases(); yield return Wait(.2);
            Require(panel.SnapPreviewShown && first.Rect.anchoredPosition.y < firstTop - 20, $"the very top: preview shown {panel.SnapPreviewShown}, the first line moved {first.Rect.anchoredPosition.y - firstTop:0} down");
            yield return Shot("2026-12-02_맨 위에 끌어다 놓기 미리보기");
            panel.FinishDrag(drag); yield return Wait(.3);
            var chain = panel.Program.StartChain();
            Require(chain.Count == 3 && chain[0].Kind == BlockKind.Slash && Mathf.Approximately(chain[0].Rect.anchoredPosition.y, firstTop),
                "dropped there it is the first line: " + string.Join(", ", chain.Select(b => b.Kind)));
        }
        // 2026-12-02: typing in the Python page as in VS Code (pairs that close, Tab out, Enter, undo, a list from the first
        // letter) and its D2Coding font. A key goes to the field as its own key event, then the panel's frame is run by hand
        // (batchmode plays few frames); the keys the panel asks the keyboard about are held in its state meanwhile.
        static IEnumerator Typing(TMP_InputField input)
        {
            var frame = typeof(CommandCodingPanel).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var keyboard = UnityEngine.InputSystem.Keyboard.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            void Hold(params UnityEngine.InputSystem.Key[] keys) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys)); UnityEngine.InputSystem.InputSystem.Update(); }
            // The field's own end of frame: the caret snapped to the indent stops, what it held remembered.
            var lateFrame = typeof(CodeInputField).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            void Late() => lateFrame.Invoke(input, null);
            void Press(char c, KeyCode code = KeyCode.None)
            {
                Late();
                input.textComponent.ForceMeshUpdate(); // the arrow keys read the letters' places
                ((CodeInputField)input).Keyed(() => input.ProcessEvent(new Event { type = EventType.KeyDown, character = c, keyCode = code }));
                // As the field's own key loop goes on (OnUpdateSelected): the label drawn again with the new text.
                typeof(TMP_InputField).GetField("m_IsTextComponentUpdateRequired", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(input, true);
                input.ForceLabelUpdate();
                Late();
                frame.Invoke(panel, null);
            }
            const string head = "def robot_1():\n    ";
            string Typed() => input.text.StartsWith(head) ? input.text.Substring(head.Length).Replace("\n", "\\n") : "(head lost) " + input.text;
            bool At(string text, int fromEnd = 0) => input.text == head + text && input.caretPosition == input.text.Length - fromEnd;

            Require(input is CodeInputField, "the Python page is a CodeInputField");
            float blink = input.caretBlinkRate; input.caretBlinkRate = 0;
            input.ActivateInputField();
            for (double end = EditorApplication.timeSinceStartup + 5; !input.isFocused && EditorApplication.timeSinceStartup < end;) yield return null;
            yield return Wait(.3);

            // The font: D2Coding on the page, its layers and its pop-ups; every letter as wide, the coloured copy on the field's
            // own letters (the caret and the selection are placed by those), a line number on each line.
            panel.TypePython("def robot_1():\n    while True:\n        enemy = get_nearest_enemy()\n        shoot(enemy)  # 가까운 적\n", head.Length); panel.ReadPython();
            frame.Invoke(panel, null); yield return Wait(.2);
            var coloured = Field<TMP_Text>(panel, "coloured"); var numbers = Field<TMP_Text>(panel, "lineNumbers");
            var faces = new[] { input.textComponent, input.placeholder as TMP_Text, coloured, numbers, Field<Image>(panel, "completionItem").GetComponentInChildren<TMP_Text>(true), Field<TMP_Text>(panel, "hintLabel") };
            Require(UITheme.Code && faces.All(t => t && t.font == UITheme.Code) && input.fontAsset == UITheme.Code, "D2Coding: the page's text, placeholder, coloured copy, line numbers, completion row and hint");
            var field = input.textComponent; field.ForceMeshUpdate(); coloured.ForceMeshUpdate(); numbers.ForceMeshUpdate();
            Vector3 Spot(TMP_Text text, int i) => text.transform.TransformPoint(new Vector3(text.textInfo.characterInfo[i].origin, text.textInfo.characterInfo[i].baseLine));
            int letters = input.text.Length; float off = 0, widest = 0, narrowest = float.MaxValue;
            Require(coloured.textInfo.characterCount >= letters && field.textInfo.characterCount >= letters, "the coloured copy has the field's letters");
            for (int i = 0; i < letters; i++)
            {
                off = Mathf.Max(off, (Spot(field, i) - Spot(coloured, i)).magnitude);
                var c = field.textInfo.characterInfo[i];
                if (c.character > ' ' && c.character < 127) { widest = Mathf.Max(widest, c.xAdvance - c.origin); narrowest = Mathf.Min(narrowest, c.xAdvance - c.origin); }
            }
            float rows = 0;
            for (int i = 0; i < numbers.textInfo.lineCount; i++)
                rows = Mathf.Max(rows, Mathf.Abs(numbers.transform.TransformPoint(0, numbers.textInfo.lineInfo[i].baseline, 0).y - field.transform.TransformPoint(0, field.textInfo.lineInfo[i].baseline, 0).y));
            Require(off < .01f && widest - narrowest < .01f && numbers.textInfo.lineCount >= 4 && rows < .01f,
                $"the coloured copy on the field's letters (off by {off:0.###}), every letter {widest:0.##} wide (narrowest {narrowest:0.##}), {numbers.textInfo.lineCount} line numbers on their lines (off by {rows:0.###})");
            input.caretPosition = input.text.IndexOf("shoot"); input.selectionFocusPosition = input.text.IndexOf("  #"); input.ForceLabelUpdate(); yield return Wait(.3);
            for (double end = EditorApplication.timeSinceStartup + 5; panel.BubbleText != null && EditorApplication.timeSinceStartup < end;) yield return null; // an earlier step's message
            yield return Shot("2026-12-02_파이썬 탭 글꼴 D2Coding");

            // One letter opens the list; Enter takes the chosen item.
            panel.TypePython(head); frame.Invoke(panel, null);
            Press('s');
            Require(At("s") && panel.CompletionItems.Any(i => i.Text == "shoot(") && panel.CompletionItems.Any(i => i.Text == "slash()"),
                "s alone offers " + string.Join(" ", panel.CompletionItems.Select(i => i.Text)) + ": " + Typed() + " caret " + input.caretPosition + "/" + input.text.Length);
            yield return Wait(.3);
            yield return Shot("2026-12-02_파이썬 탭 한 글자부터 자동 완성");
            string first = panel.CompletionItems[0].Text;
            Hold(UnityEngine.InputSystem.Key.Enter); Press('\n'); Hold();
            Require(At(first) && !panel.CompletionOpen, "Enter on the list puts " + first + " in: " + Typed());

            // A bracket brings its closer; typing the closer steps over it.
            panel.TypePython(head + "func"); panel.CloseCompletion(); frame.Invoke(panel, null);
            Press('(');
            Require(At("func()", 1), "( brings ) after the caret: " + Typed() + " caret " + input.caretPosition);
            yield return Wait(.3);
            yield return Shot("2026-12-02_파이썬 탭 괄호 자동 닫기");
            Press('1'); Require(At("func(1)", 1), "typed inside the pair: " + Typed());
            Press(')'); Require(At("func(1)"), "typing ) steps over the closer: " + Typed() + " caret " + input.caretPosition);
            Press(')'); Require(At("func(1))"), "a ) the editor did not put there is typed: " + Typed());
            Press('\0', KeyCode.Backspace); Require(At("func(1)"), "Backspace: " + Typed());

            // 2026-12-05: Backspace on the indent before slash() left the caret at the word's start and opened the list there
            // ('들여쓰기 지웠는데 자동완성이 뜸'); a deletion opens nothing, mid-word or at a word's start.
            panel.TypePython(head + "func(1)\n    slash()"); panel.CloseCompletion(); frame.Invoke(panel, null);
            Caret(input.text.LastIndexOf("slash"));
            Press('\0', KeyCode.Backspace);
            Require(At("func(1)\nslash()", "slash()".Length) && !panel.CompletionOpen, "Backspace on the indent before slash(): the indent goes, no list at the word's start: " + Typed());
            yield return Wait(.3);
            Directory.CreateDirectory("Report/2026-12-05");
            yield return Shot("2026-12-05/2026-12-05_파이썬 단어 앞 자동완성 없음");
            Caret(input.text.LastIndexOf("slash") + 3);
            Press('\0', KeyCode.Backspace); Require(At("func(1)\nslsh()", "sh()".Length) && !panel.CompletionOpen, "Backspace mid-word opens no list: " + Typed());
            Press('\0', KeyCode.Delete); Require(At("func(1)\nslh()", "h()".Length) && !panel.CompletionOpen, "Delete mid-word opens no list: " + Typed());
            // Ctrl+Backspace / Ctrl+Delete: a word at a time (the field itself takes one letter).
            panel.TypePython(head + "shoot(enemy)"); panel.CloseCompletion(); frame.Invoke(panel, null);
            Caret(input.text.Length - 1);
            Hold(UnityEngine.InputSystem.Key.LeftCtrl); Press('\0', KeyCode.Backspace); Hold();
            Require(At("shoot()", 1) && !panel.CompletionOpen, "Ctrl+Backspace takes the word before the caret: " + Typed());
            Caret(head.Length);
            Hold(UnityEngine.InputSystem.Key.LeftCtrl); Press('\0', KeyCode.Delete); Hold();
            Require(At("()", 2) && !panel.CompletionOpen, "Ctrl+Delete takes the word after the caret: " + Typed());
            Require(!UnityEngine.Rendering.DebugManager.instance.enableRuntimeUI, "the Rendering Debugger's Ctrl+Backspace (Display Stats) is off");
            panel.TypePython(head + "func(1)"); panel.CloseCompletion(); frame.Invoke(panel, null); Caret(input.text.Length);

            // Enter: the UI's Submit action (the same key) leaves the page focused; the key's own character is the new line.
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.submitHandler);
            yield return Wait(.2);
            Require(input.isFocused, "the Submit action does not end the typing");
            Hold(UnityEngine.InputSystem.Key.Enter); Press('\n'); Hold();
            Require(At("func(1)\n    "), "Enter: a new line with the line's indent: " + Typed());

            // Quotes pair too; Tab steps out of the pair, and indents on a blank line; Backspace in an empty pair takes both.
            Press('"'); Require(At("func(1)\n    \"\"", 1), "\" brings its closer: " + Typed());
            Press('z');
            Hold(UnityEngine.InputSystem.Key.Tab); Press('\t'); Hold();
            Require(At("func(1)\n    \"z\""), "Tab before the closing quote steps over it: " + Typed() + " caret " + input.caretPosition);
            yield return Wait(.3);
            yield return Shot("2026-12-02_파이썬 탭 Tab으로 따옴표 밖으로");
            Press('['); Require(At("func(1)\n    \"z\"[]", 1), "[ brings ]: " + Typed());
            Press('\0', KeyCode.Backspace); Require(At("func(1)\n    \"z\""), "Backspace in the empty pair takes both: " + Typed());
            Hold(UnityEngine.InputSystem.Key.Enter); Press('\n'); Hold();
            Hold(UnityEngine.InputSystem.Key.Tab); Press('\t'); Hold();
            Require(At("func(1)\n    \"z\"\n        "), "Tab on a blank line still indents: " + Typed());

            // Undo and redo, a step per run of typing.
            string full = input.text;
            yield return Wait(CommandCodingPanel.UndoPause + .1);
            Press('x'); Press('y');
            Require(input.text == full + "xy", "typed xy");
            panel.Undo(); Require(input.text == full && input.isFocused, "Ctrl+Z takes the run xy back: " + Typed());
            panel.Undo(); Require(input.text != full && full.StartsWith(input.text), "again: a step further back: " + Typed());
            panel.Redo(); panel.Redo(); Require(input.text == full + "xy" && input.caretPosition == input.text.Length, "Ctrl+Y twice: xy is back: " + Typed());
            panel.Redo(); Require(input.text == full + "xy", "nothing more to redo");
            panel.Undo(); Press('k'); panel.Redo();
            Require(input.text == full + "k", "a key after an undo drops the redo steps: " + Typed());
            // The keys themselves, through the editor's frame.
            var host = typeof(DefenseCodeEditor).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.Z); host.Invoke(editor, null); Hold();
            Require(input.text == full && input.isFocused, "Ctrl+Z on the keyboard undoes while the page is typed in: " + Typed());
            Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.Y); host.Invoke(editor, null); Hold();
            Require(input.text == full + "k", "Ctrl+Y redoes: " + Typed());
            Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.Z); host.Invoke(editor, null); Hold();
            Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.Z); host.Invoke(editor, null); Hold();
            Require(input.text == full + "k", "Ctrl+Z then Ctrl+Shift+Z: the same text again: " + Typed());

            // 2026-12-05: Ctrl+V held pastes once ("ctrl V 꾹 누르면 계속 붙여넣기가 돼 이거 빼라고 했어"; 2026-12-04: "ctrl V 꾹 눌렀다가 땐 순간
            // ... 줄이 이상하게 바뀌어"). The system sends the field's own Ctrl+V event again and again while the keys are held, and a
            // slow frame hands it those after V or Ctrl went up first, or both: only the first event of a press pastes, as it is. A press
            // let go within the frame still pastes once. Every text field in the editor (names, the blocks' values) is one of those.
            var plain = panel.GetComponentsInChildren<TMP_InputField>(true).Where(f => !(f is PasteOnceInputField)).Select(f => f.name).ToList();
            Require(plain.Count == 0, "every text field in the editor pastes once a press: " + string.Join(", ", plain));
            var ctrl = SystemInfo.operatingSystemFamily == OperatingSystemFamily.MacOSX ? EventModifiers.Command : EventModifiers.Control;
            void Paste(int repeats = 1)
            {
                Late();
                for (int i = 0; i < repeats; i++) input.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.V, modifiers = ctrl });
                typeof(TMP_InputField).GetField("m_IsTextComponentUpdateRequired", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(input, true);
                input.ForceLabelUpdate();
                Late();
                frame.Invoke(panel, null);
            }
            string clipboard = GUIUtility.systemCopyBuffer;
            try
            {
                // The screenshot's: a line and the next one's indent. Then without and with a line break, a line break first, and lines
                // with brackets and quotes inside.
                foreach (string copied in new[] { "slash()\n    ", "slash()", "slash()\n", "\n    slash()", "shoot(get_nearest_enemy())\n    func(1)\n    s = \"a\" + '(b)'\n    " })
                {
                    panel.TypePython(head); panel.CloseCompletion(); frame.Invoke(panel, null);
                    GUIUtility.systemCopyBuffer = copied;
                    string given = GUIUtility.systemCopyBuffer; // what the field pastes (the system's clipboard may give \r\n back)
                    Require(given.Replace("\r", "") == copied, "the clipboard holds the text to paste");
                    // Held: the press, its repeats with both keys down (two in one frame too), then after Ctrl went up first, then both.
                    Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.V); Paste(); Paste(); Paste(2);
                    Hold(UnityEngine.InputSystem.Key.V); Paste();
                    Hold(); Paste(); Paste(2);
                    // Again, V let go first.
                    Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.V); Paste(); Paste();
                    Hold(UnityEngine.InputSystem.Key.LeftCtrl); Paste();
                    Hold(); Paste();
                    // Pressed and let go before the field takes the event: once, its repeat not.
                    Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.V); Hold(); Paste(2);
                    string pasted = head + string.Concat(Enumerable.Repeat(given, 3));
                    Require(input.text == pasted && input.caretPosition == pasted.Length,
                        "Ctrl+V pressed 3 times, held and let go, pastes \"" + copied.Replace("\n", "\\n") + "\" 3 times as it is: " + Typed() + " caret " + input.caretPosition + "/" + input.text.Length);
                }
                panel.TypePython(head); panel.CloseCompletion(); frame.Invoke(panel, null);
                GUIUtility.systemCopyBuffer = "slash()";
                Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.V); Hold(); Paste(); Press('(');
                Require(At("slash()()", 1), "after a paste a typed ( still brings its ): " + Typed() + " caret " + input.caretPosition);
            }
            finally { GUIUtility.systemCopyBuffer = clipboard; Hold(); }

            // 2026-12-02 (2): the page edits as in VS Code. Lines of 8, 4 and 6 blanks: the indent is one unit for the caret, the mouse and
            // Backspace/Delete; Shift+Tab takes one indent off; a click only places the caret and a double click is two clicks close by.
            const string code = "def robot_1():\n        shoot()\n    func(1)\n      x = 1\n";
            int shoot = code.IndexOf("shoot"), line2 = shoot - 8, six = code.IndexOf("x = 1"), line4 = six - 6;
            var rootCanvas = panel.GetComponentInParent<Canvas>().rootCanvas;
            var raycaster = rootCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
            var page = input.textComponent;
            Vector2 Point(int i) // a quarter into the character (TMP puts a click on a blank after it: Click(i) on a blank is the caret at i + 1)
            {
                page.ForceMeshUpdate(); var c = page.textInfo.characterInfo[i];
                var camera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
                return RectTransformUtility.WorldToScreenPoint(camera, page.transform.TransformPoint(new Vector3(c.origin + (c.xAdvance - c.origin) * .25f, (c.ascender + c.descender) / 2)));
            }
            UnityEngine.EventSystems.PointerEventData Mouse(Vector2 at) =>
                new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = at, button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, pointerPressRaycast = new UnityEngine.EventSystems.RaycastResult { module = raycaster } };
            void Click(int i) { UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, Mouse(Point(i)), UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler); Late(); }
            bool Selected() => input.selectionAnchorPosition != input.selectionFocusPosition;
            string Chosen() => Selected() ? input.text.Substring(Mathf.Min(input.selectionAnchorPosition, input.selectionFocusPosition), Mathf.Abs(input.selectionAnchorPosition - input.selectionFocusPosition)) : "";
            string Where() => $"anchor {input.selectionAnchorPosition} focus {input.selectionFocusPosition} of {input.text.Length}, selected \"{Chosen().Replace("\n", "\\n")}\"";
            void Put(int caret) { panel.TypePython(code, caret); input.textComponent.ForceMeshUpdate(); Late(); }

            // A click only places the caret (no select-all), on a stop of the indent.
            input.DeactivateInputField(); UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); Put(0);
            Click(shoot);
            Require(input.isFocused && !Selected() && input.caretPosition == shoot, "a click on the code places the caret, nothing selected: " + Where());
            Click(line2 + 4); Require(!Selected() && input.caretPosition == line2 + 4, "a click inside the indent lands on the stop nearer: " + Where());
            Click(line2 + 6); Require(!Selected() && input.caretPosition == line2 + 8, "and on the other side the stop after: " + Where());
            Click(line4 + 4); Require(input.caretPosition == line4 + 4, "the 6 blanks have stops at 4 and 6: " + Where());
            Click(line4 + 5); Require(input.caretPosition == line4 + 6, "the end of the blanks is a stop: " + Where());

            // Left and Right step over an indent in one move.
            Put(shoot);
            Press('\0', KeyCode.LeftArrow); Require(input.caretPosition == line2 + 4, "Left over 4 blanks: " + Where());
            Press('\0', KeyCode.LeftArrow); Require(input.caretPosition == line2, "Left again: " + Where());
            Press('\0', KeyCode.RightArrow); Require(input.caretPosition == line2 + 4, "Right: " + Where());
            Press('\0', KeyCode.RightArrow); Press('\0', KeyCode.RightArrow);
            Require(input.caretPosition == shoot + 1, "Right to the stop at 8, then into the word: " + Where());
            Put(six); Press('\0', KeyCode.LeftArrow);
            Require(input.caretPosition == line4 + 4, "Left in 6 blanks: the stop at 4: " + Where());
            Put(line4); Press('\0', KeyCode.RightArrow); Press('\0', KeyCode.RightArrow);
            Require(input.caretPosition == line4 + 6, "Right in 6 blanks: 4, then the end of the blanks: " + Where());

            // Backspace and Delete take the whole indent.
            Put(shoot); Press('\0', KeyCode.Backspace);
            Require(input.text == code.Remove(shoot - 4, 4) && input.caretPosition == shoot - 4, "Backspace at an indent takes the 4: " + Where());
            Press('\0', KeyCode.Backspace);
            Require(input.text == code.Remove(line2, 8) && input.caretPosition == line2, "again: the line has no indent: " + Where());
            Put(six); Press('\0', KeyCode.Backspace);
            Require(input.text == code.Remove(line4 + 4, 2) && input.caretPosition == line4 + 4, "Backspace at the end of 6 blanks takes the 2 to the stop: " + Where());
            Put(line2); Press('\0', KeyCode.Delete);
            Require(input.text == code.Remove(line2, 4) && input.caretPosition == line2, "Delete at an indent takes the 4 after it: " + Where());
            Put(shoot + 3); Press('\0', KeyCode.Backspace);
            Require(input.text == code.Remove(shoot + 2, 1), "Backspace in a word is one character: " + Where());
            Put(line4 + 6); Press('\0', KeyCode.Delete);
            Require(input.text == code.Remove(six, 1), "Delete before a character is one character: " + Where());

            // Shift+Tab: a line, or every line the selection touches.
            Put(shoot + 2); Hold(UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.Tab); Press('\t'); Hold();
            Require(input.text == code.Remove(line2, 4) && input.caretPosition == shoot - 2, "Shift+Tab takes one indent off the caret's line, the caret with its letter: " + Where());
            yield return Wait(.1);
            Hold(UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.Tab); Press('\0', KeyCode.Tab); Hold();
            Require(input.text == code.Remove(line2, 8), "the key alone does it too: " + Where());
            yield return Wait(.1);
            Hold(UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.Tab); Press('\t'); Hold();
            Require(input.text == code.Remove(line2, 8), "nothing left to take off: " + Where());
            Put(shoot); input.selectionFocusPosition = six + 2; Late();
            yield return Wait(.1);
            Hold(UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.Tab); Press('\t'); Hold();
            Require(input.text == "def robot_1():\n    shoot()\nfunc(1)\n    x = 1\n" && Chosen().StartsWith("shoot()") && Chosen().EndsWith("x "),
                "Shift+Tab over a selection: every line one indent, the selection with its letters: " + Where());
            yield return Wait(.1);

            // A drag takes the stops too.
            Put(0); Click(line2);
            var drag = Mouse(Point(line2 + 6));
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.dragHandler); Late();
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.endDragHandler);
            Require(input.selectionAnchorPosition == line2 && input.selectionFocusPosition == line2 + 8, "a drag over the indent ends on a stop: " + Where());

            // A double click is two clicks close in time and place, on the focused code.
            void Deselect() { UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); Late(); }
            Put(0); Click(shoot); Click(shoot);
            Require(Chosen() == "shoot", "two clicks together select the word: " + Where());
            Deselect(); Click(shoot);
            Require(input.isFocused && !Selected(), "a click on the code after leaving it is a single click: " + Where());
            Put(0); Click(shoot); Click(shoot + 6);
            Require(!Selected(), "two clicks far apart are two single clicks: " + Where());
            Put(0); Click(shoot); yield return Wait(.6); Click(shoot);
            Require(!Selected(), "two clicks far apart in time too: " + Where());
            Put(0); Click(shoot); Deselect(); Click(shoot + 1); Click(shoot + 1);
            Require(Chosen() == "shoot", "after a click elsewhere, two clicks on the code still select the word: " + Where());

            // 2026-12-04: a paste goes in as it is even when the keyboard no longer shows Ctrl+V (a ) went missing pasting a
            // line again and again), and the def header keeps "def" and "():": only its name is typed, select all takes the body.
            var keyed = (CodeInputField)input;
            // Ctrl+V pressed, and as the field gets it the keyboard state shows no Ctrl (let go within the frame) or, held, both keys.
            void PasteText(string text, bool held = false)
            {
                Late(); GUIUtility.systemCopyBuffer = text;
                Hold(); Hold(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.V); if (!held) Hold();
                keyed.Keyed(() => input.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.V, modifiers = EventModifiers.Control })); input.ForceLabelUpdate(); Late(); frame.Invoke(panel, null);
            }
            void Caret(int at) { input.caretPosition = at; input.textComponent.ForceMeshUpdate(); Late(); }
            string Robot() => sim.FindRobot(editor.EditingId).Program?.Name;
            // The tester's case: 32 lines of slash() pasted again and again, at the end and then with the caret inside the lines.
            string block = string.Concat(Enumerable.Repeat("slash()\n", 32));
            int Closers() => input.text.Count(c => c == ')');
            panel.TypePython(head); frame.Invoke(panel, null); Hold();
            for (int n = 1; n <= 4; n++)
            {
                PasteText(block);
                Require(input.text == head + string.Concat(Enumerable.Repeat(block, n)), $"the 32 lines pasted {n} times at the end, every ) kept ({Closers()} of {32 * n})");
            }
            string pastedBefore = input.text; int middle = head.Length + block.Length * 2 + "slash()\n".Length * 5;
            Caret(middle);
            for (int n = 1; n <= 3; n++)
            {
                PasteText(block);
                Require(input.text == pastedBefore.Insert(middle, string.Concat(Enumerable.Repeat(block, n))) && input.caretPosition == middle + block.Length * n,
                    $"the 32 lines pasted {n} times inside the lines, every ) kept ({Closers()} of {32 * (4 + n)}), caret {input.caretPosition}");
            }
            pastedBefore = input.text; int pastedAt = input.caretPosition;
            PasteText(block, held: true); Hold();
            Require(input.text == pastedBefore.Insert(pastedAt, block), "and with Ctrl still down as it is pasted: " + Closers() + " of " + 32 * 8);
            input.caretPosition = input.text.Length; input.textComponent.ForceMeshUpdate(); yield return Wait(.3);
            yield return Shot("2026-12-04/파이썬 편집기 - slash 반복 붙여넣기");
            panel.TypePython(head + "slash()\n    slash()\n    x = 1"); frame.Invoke(panel, null);
            string body = input.text.Substring(input.text.IndexOf('\n'));
            Caret(0); Require(input.caretPosition == 4, "the caret cannot go into def: " + Where());
            Press('\0', KeyCode.Backspace); Press('x'); Press('(');
            Require(input.text == "def xrobot_1():" + body, "Backspace and ( do nothing in the header, a letter goes into the name: " + Where());
            Caret(9); keyed.Keyed(() => input.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.A, modifiers = EventModifiers.Control })); Late();
            Require(Chosen() == body.Substring(1), "Ctrl+A selects the code under the def line: " + Where());
            PasteText("def robot_2():\n    shoot(get_nearest_enemy())\n");
            Require(input.text.StartsWith("def xrobot_1():\ndef robot_2():\n    shoot("), "a whole robot's code pasted over it leaves the def line as it was: " + Typed());
            panel.TypePython("def xrobot_1():" + body); Caret(6); PasteText("def robot_2():\n    slash()\n");
            Require(input.text == "def xrobot_1():" + body, "pasted into the name, code does nothing: " + input.text);
            Caret(4); Click(1); Click(1);
            Require(!Selected() && input.caretPosition == 4, "a double click on def selects nothing: " + Where());
            yield return Wait(.6); // not a third click of the double one
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, Mouse(Point(0)), UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler); Late();
            var over = Mouse(Point(input.text.Length - 2));
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, over, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, over, UnityEngine.EventSystems.ExecuteEvents.dragHandler); Late();
            UnityEngine.EventSystems.ExecuteEvents.Execute(input.gameObject, over, UnityEngine.EventSystems.ExecuteEvents.endDragHandler);
            Require(Selected() && Mathf.Min(input.selectionAnchorPosition, input.selectionFocusPosition) == input.text.IndexOf('\n') + 1, "a drag from def into the code selects the code only: " + Where());
            Directory.CreateDirectory("Report/2026-12-04");
            yield return Wait(.3);
            yield return Shot("2026-12-04/파이썬 편집기 - def 줄은 선택 안 됨");
            // The name typed away: the error, nothing saved; a name typed again is saved and renames.
            panel.ReadPython(); string named = panel.FunctionName;
            Require(named == "xrobot_1" && Robot() == "xrobot_1", "the name typed in the header is saved: " + named + " / " + Robot());
            panel.TypePython("def ():" + body, 4); panel.ReadPython();
            Require(panel.SyntaxError != null && panel.SyntaxError.Text.Contains("이름을 써야") && panel.FunctionName == named && Robot() == named,
                "the name deleted: " + panel.SyntaxError?.Text + ", the robot keeps " + Robot());
            Press('\0', KeyCode.Backspace); Require(input.text.StartsWith("def ():\n"), "Backspace with no name left keeps def: " + input.text);
            frame.Invoke(panel, null); input.DeactivateInputField(); // the caret's line band off for the picture
            yield return Wait(.3);
            yield return Shot("2026-12-04/파이썬 편집기 - 이름 지우면 오류");
            input.ActivateInputField(); yield return Wait(.2); Caret(4);
            Press('r'); panel.ReadPython();
            Require(panel.SyntaxError == null && panel.FunctionName == "r" && Robot() == "r", "a name typed again is saved: " + panel.FunctionName + " / " + Robot());
            Caret(4); PasteText("@1"); panel.ReadPython();
            Require(input.text.StartsWith("def @1r():\n") && panel.SyntaxError?.Line == 1 && panel.SyntaxError.Message.Contains("'@'로 시작") && Robot() == "r",
                "a pasted invalid name keeps the header and gets a diagnostic: " + panel.SyntaxError?.Text);
            panel.SetMode(CodingMode.Block); panel.SetMode(CodingMode.Python);
            Require(input.text.StartsWith("def @1r():\n") && panel.SyntaxError?.Line == 1, "the invalid name draft survives switching tabs");
            panel.TypePython(Def("slash()\n")); panel.ReadPython();

            // 2026-12-04: 한글 through the IME, a stand-in for it on the UI module (TMP and the panel read the syllable being put
            // together from there): it shows where it goes, the quote's closer goes in after it, and each syllable goes in once,
            // as the next one starts, as the IME ends it, or on a click (which drops the IME's own copy).
            var module = UnityEngine.EventSystems.EventSystem.current.currentInputModule;
            var ime = module.gameObject.AddComponent<Ime>(); module.inputOverride = ime;
            try
            {
                string Shown() => System.Text.RegularExpressions.Regex.Replace(coloured.text, "<[^>]*>", "");
                void Compose(string syllable) { ime.composition = syllable; input.ForceLabelUpdate(); Late(); frame.Invoke(panel, null); }
                panel.TypePython(head + "print()", head.Length + 6); frame.Invoke(panel, null); Late();
                keyed.Keyed(() => input.ProcessEvent(new Event { type = EventType.KeyDown, character = '"' })); Compose("ㅇ");
                Require(input.text == head + "print(\"\")" && Shown().Contains("print(\"ㅇ\")"), "the quote's closer after it, ㅇ shown between them: " + Typed() + " / " + Shown());
                string word = "안녕하세요", jamo = "ㅇㄴㅎㅅㅇ";
                for (int i = 0; i < word.Length; i++)
                {
                    if (i > 0) { ime.composition = jamo[i].ToString(); Press(word[i - 1]); } // the IME ends the last syllable as this one starts
                    Compose(word[i].ToString());
                    Require(input.text == head + "print(\"" + word.Substring(0, i) + "\")" && Shown().Contains("(\"" + word.Substring(0, i + 1) + "\")"),
                        $"{word.Substring(0, i)} in once, {word[i]} shown being put together: " + Typed() + " / " + Shown());
                }
                Click(head.Length + 2);
                Require(input.text == head + "print(\"안녕하세요\")" && ime.composition == "" && Shown().Contains("print(\"안녕하세요\")"), "a click puts 요 in once: " + Typed());
                input.caretPosition = input.text.Length; input.ForceLabelUpdate(); Late(); frame.Invoke(panel, null); yield return Wait(.3);
                yield return Shot("2026-12-04/파이썬 편집기 - 한글 입력");
                // In the def name too: the syllable the IME ends there goes in, though the next one already counts in TMP's place.
                panel.TypePython(head + "slash()", 11); frame.Invoke(panel, null); Late();
                Compose("가"); ime.composition = "ㄴ"; Press('가'); Compose("나"); ime.composition = ""; Press('나');
                Require(input.text == "def robot_1가나():\n    slash()", "한글 in the def name, each once: " + input.text);
            }
            finally { module.inputOverride = null; UnityEngine.Object.Destroy(ime); }
            panel.TypePython(Def("slash()\n")); panel.ReadPython();

            input.caretBlinkRate = blink; input.DeactivateInputField(); yield return Wait(.2);
        }
        // 2026-12-04: the 설치 불가능 note up when 개발 opens the editor (the HUD hidden under it) is gone when it closes; it stayed lit.
        static IEnumerator PlacementToast(int robot)
        {
            int definition = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == RobotRole.Ranged);
            var spec = battle.RobotDefinition(definition).stats;
            const string road = "적 경로에는 탱커만 설치할 수 있습니다.";
            var spot = Enumerable.Range(0, 4000).Select(i => new Point(sim.Setup.Min.X + 1 + i % 60 * .5f, sim.Setup.Min.Y + 1 + i / 60 * .5f)).First(p => sim.PlacementError(spec, p) == road);
            var feedback = UnityEngine.Object.FindAnyObjectByType<FeedbackView>(FindObjectsInactive.Include);
            var toast = Field<CanvasGroup>(feedback, "toast");
            Require(!battle.PlaceRobot(definition, new Vector3(spot.X, 0, spot.Y)) && toast.alpha > .5f && Field<TMP_Text>(feedback, "toastText").text.Contains(road), "a shooter on the road: the note shows");
            yield return Wait(.3);
            editor.Open(robot); // what 개발 does (DefenseBattle.DevelopSelected)
            yield return Wait(.3);
            editor.Close();
            yield return Wait(.3);
            Require(toast.alpha == 0, "after 개발 and closing the editor the note is gone (alpha " + toast.alpha + ")");
            Directory.CreateDirectory("Report/2026-12-04");
            yield return Shot("2026-12-04/설치 안내 - 개발 누른 뒤 사라짐");
        }
        // The pointer at a screen point over the Python tab, as the panel's frame reads the mouse.
        static void HoverAt(Vector2 screen)
        {
            if (UnityEngine.InputSystem.Mouse.current != null) UnityEngine.InputSystem.LowLevel.InputState.Change(UnityEngine.InputSystem.Mouse.current.position, screen);
            typeof(CommandCodingPanel).GetMethod("HoverPython", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(panel, new object[] { screen });
        }
        // The message tip over a red line's underlined characters only, after resting there HoverDelay (2026-12-02); it is left
        // showing, the mouse put on it, for the picture.
        static IEnumerator HoverRange(int line)
        {
            for (double end = EditorApplication.timeSinceStartup + 5; panel.BubbleText != null && EditorApplication.timeSinceStartup < end;) yield return null; // the new 오류's own pop-up first
            var marks = panel.GetComponentInChildren<CodeSquiggles>(true);
            var root = panel.GetComponentInParent<Canvas>().rootCanvas;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            Vector2 on = RectTransformUtility.WorldToScreenPoint(camera, marks.rectTransform.TransformPoint(marks.BoxCenter(line) ?? throw new Exception("no underline on line " + line)));
            var corners = new Vector3[4]; ((RectTransform)marks.transform.parent.parent).GetWorldCorners(corners); // the text area
            Vector2 past = new Vector2(RectTransformUtility.WorldToScreenPoint(camera, corners[2]).x - 20, on.y);
            var since = typeof(CommandCodingPanel).GetField("hoverSince", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            void Rest() => since.SetValue(panel, Time.unscaledTime - CommandCodingPanel.HoverDelay - .01f);
            HoverAt(past); Rest(); HoverAt(past);
            Require(panel.TipText == null, "right of the underlined characters on the same line: no message");
            HoverAt(on);
            Require(panel.TipText == null, "on the underlined characters: no message before " + CommandCodingPanel.HoverDelay + " s");
            Rest(); HoverAt(on);
            Require(panel.TipText != null && panel.TipText == panel.LineProblem(line), "resting " + CommandCodingPanel.HoverDelay + " s on them: " + panel.TipText);
            yield return Wait(.2);
            Require(panel.TipText != null, "it stays while the pointer rests there");
        }
        static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(owner);

        // lines: 1 exactly one line, 2 at least two, 0 any. The text's drawn bounds sit inside the bubble with even margins.
        static void BubbleFits(string what, int lines, bool error)
        {
            var tip = (RectTransform)GameObject.Find("ProblemTip").transform;
            var label = tip.GetComponentInChildren<TextMeshProUGUI>(); label.ForceMeshUpdate();
            var pad = tip.GetComponent<VerticalLayoutGroup>().padding;
            // The glyphs' own bounds (what the eye sees), not TMP's line box.
            Vector3 lo = new Vector3(float.MaxValue, float.MaxValue), hi = new Vector3(float.MinValue, float.MinValue);
            for (int i = 0; i < label.textInfo.characterCount; i++)
            {
                var c = label.textInfo.characterInfo[i]; if (!c.isVisible) continue;
                lo = Vector3.Min(lo, c.bottomLeft); hi = Vector3.Max(hi, c.topRight);
            }
            // One line goes up and down by its letters' top and baseline, as LabelCentre puts it (2026-12-05, '상하 간격은 맞도록
            // 전부 수정해'): what hangs under the baseline is not counted.
            if (label.textInfo.lineCount == 1 && CodingGame.UI.LabelCentre.Letters(label, out float lettersTop, out float lettersBottom)) { lo.y = lettersBottom; hi.y = lettersTop; }
            Vector3 min = tip.InverseTransformPoint(label.transform.TransformPoint(lo)), max = tip.InverseTransformPoint(label.transform.TransformPoint(hi));
            Rect r = tip.rect;
            float left = min.x - r.xMin, right = r.xMax - max.x, top = r.yMax - max.y, bottom = min.y - r.yMin - 7; // the card's shadow is no fill
            var corners = new Vector3[4]; tip.GetWorldCorners(corners);
            var area = new Vector3[4]; ((RectTransform)panel.Program.GetComponentInParent<ScrollRect>(true).transform).GetWorldCorners(area);
            int count = label.textInfo.lineCount;
            Require(tip.GetComponent<Image>().color == (error ? CommandBlockView.ErrorColor : CommandBlockView.WarningColor) &&
                pad.left >= 12 && pad.right >= 12 && pad.top >= 6 && pad.bottom >= 13 && label.alignment == TextAlignmentOptions.CenterGeoAligned &&
                left >= 10 && right >= 10 && top >= 4 && bottom >= 4 && Mathf.Abs(left - right) <= 4 && Mathf.Abs(top - bottom) <= 3 &&
                (lines == 0 || (lines == 1 ? count == 1 : count >= lines)) && corners[2].x <= area[2].x + .5f,
                $"{what}: {r.width:0}x{r.height:0}, {count} line(s), margins L{left:0} R{right:0} T{top:0} B{bottom:0}, inside the workspace ({label.text})");
        }

        // The IME's syllable being put together, as a check sets it; a mode reset drops it, as TMP counts on the OS's IME doing.
        sealed class Ime : UnityEngine.EventSystems.BaseInput
        {
            public string composition = ""; IMECompositionMode mode;
            public override string compositionString => composition;
            public override IMECompositionMode imeCompositionMode { get => mode; set { mode = value; if (value != IMECompositionMode.On) composition = ""; } }
            public override Vector2 compositionCursorPos { get => default; set { } }
        }

        // The Game view's own frame at 1920x1080 (ScreenCapture, as ScreenTour takes its shots), so the robot preview keeps the
        // aspect it has in play; a camera drawing the canvas into a picture stretched it (batchmode's screen is not 16:9).
        static IEnumerator Shot(string name)
        {
            bool saved = false;
            Directory.CreateDirectory("Report");
            var host = EditorCapture.Screen(Path.Combine("Report", name + ".png"), () => saved = true);
            for (double end = EditorApplication.timeSinceStartup + 30; !saved && EditorApplication.timeSinceStartup < end;) yield return null;
            if (host) UnityEngine.Object.DestroyImmediate(host);
            if (!saved) throw new Exception("no frame captured for " + name);
            Log("shot Report/" + name + ".png at " + Screen.width + "x" + Screen.height);
        }
    }
}

