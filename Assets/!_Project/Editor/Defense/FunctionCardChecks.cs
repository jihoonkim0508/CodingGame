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
    // The player's function cards in the real editor (2026-12-02): a def dragged from the palette is a card where it is let
    // go, cards keep their bodies and places through the three tabs, undo and reopening, a call follows its function's name,
    // and a call to a deleted function is flagged. Screenshots go to Report/.
    // Batchmode: -executeMethod CodingGame.Defense.Editor.FunctionCardChecks.Run (no -quit).
    [InitializeOnLoad]
    public static class FunctionCardChecks
    {
        const string Running = "CodingGame.FunctionCards.Check", LogPath = "TestResults/Editor/function-cards.log";
        static readonly System.Collections.Generic.Stack<IEnumerator> run = new System.Collections.Generic.Stack<IEnumerator>();
        static FunctionCardChecks() { EditorApplication.update += Tick; }
        [MenuItem("Tools/Develop/Verify Function Cards (def 블록)")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START function cards check\n");
            SessionState.SetBool(Running, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "FunctionCards");
            DevTest.PlayDefense(2, 1, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
        }
        static void Log(string line) { File.AppendAllText(LogPath, line + "\n"); Debug.Log("[FunctionCards] " + line); }
        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            try
            {
                if (run.Count == 0) run.Push(Steps());
                var top = run.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) run.Push(inner); }
                else { run.Pop(); if (run.Count == 0) End("PASS function cards: palette, drop, bodies, three tabs, places, rename, delete, undo, zoom, reopen"); }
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
        static CommandCodingPanel.PaletteItem Palette(BlockKind kind) => panel.Palette.First(p => p.view.BaseKind == kind);
        static CommandBlockView[] Cards() => panel.Program.Functions().ToArray();
        static string Code() => PythonTreeCompiler.PrintProgram(panel.FunctionName, panel.Program.Read());
        static string Places() => string.Join(" ", Cards().Select(c => c.VariableName + "@" + c.Rect.anchoredPosition));
        // The screen point of a place on the code area (from its top-left, y down negative).
        static Vector2 OnScreen(Vector2 place, Camera camera)
        {
            var area = panel.Program.Rect;
            return RectTransformUtility.WorldToScreenPoint(camera, area.TransformPoint(new Vector3(area.rect.xMin + place.x, area.rect.yMax + place.y)));
        }
        static Vector2 TopLeft(RectTransform rect, Camera camera) { var c = new Vector3[4]; rect.GetWorldCorners(c); return RectTransformUtility.WorldToScreenPoint(camera, c[1]); }

        static IEnumerator Steps()
        {
            battle = DevTest.Battle; sim = battle.Simulation; editor = battle.CodeEditor; panel = editor.Panel;
            battle.EditorGrantAll();
            int robot = Place(RobotRole.Melee), other = Place(RobotRole.Ranged);
            Open(robot);
            yield return Wait(.5);
            var raycaster = panel.GetComponentInParent<GraphicRaycaster>(true); var camera = raycaster.eventCamera;

            // A program from before functions.
            panel.LoadProgram("robot_1", PythonTreeParser.Parse("wait(1)\n").ToArray());
            yield return Wait(.3);
            Require(Cards().Length == 0 && Code() == "def robot_1():\n    wait(1)\n", "a program without functions loads as before");

            // The palette: def and the call under 제어, in both block tabs.
            var def = Palette(BlockKind.Def); var call = Palette(BlockKind.Call);
            panel.ShowCategory(def.category);
            // The two new blocks are the last of the list.
            yield return Wait(.3);
            def.view.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0;
            yield return Wait(.3);
            Require(def.view.gameObject.activeInHierarchy && call.view.gameObject.activeInHierarchy && def.category == call.category, "the def and call blocks are in the 제어 blocks");
            yield return Shot("2026-12-02_인벤토리 제어 칸의 def 블록과 함수 부르기 블록");

            // Dragged onto the code area, a def is a card where it is let go, with the first free name.
            var press = TopLeft(def.view.Rect, camera) + new Vector2(12, -12);
            var drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = press, pressPosition = press,
                pointerPressRaycast = new RaycastResult { module = raycaster } };
            panel.BeginDrag(def.view, drag);
            Require(panel.Dragged == def.view, "the def block drags from the palette");
            var target = OnScreen(new Vector2(470, -40), camera);
            drag.position = Vector2.Lerp(press, target, .5f); panel.MoveDrag(drag);
            yield return null;
            drag.position = target; panel.MoveDrag(drag);
            yield return null;
            panel.FinishDrag(drag);
            yield return Wait(.3);
            Require(Cards().Length == 1 && Cards()[0].VariableName == "func_1", "the drop makes a card named func_1");
            Require((TopLeft(Cards()[0].Rect, camera) - (target - new Vector2(12, -12))).magnitude < 20, "the card lies where it was let go (" + Places() + ")");
            Require(panel.Program.PlaceFree(def.view, new Vector2(250, -300)) && Cards().Length == 2 && Cards()[1].VariableName == "func_2", "a second def is func_2");
            Require(!panel.Program.LooseRoots().Any(), "a function card is not a loose chain");
            Require(!Cards()[0].Body.Insert(def.view, 0) && Cards().Length == 2, "a def does not go inside another card");

            // Bodies and a call; the palette's call block calls the newest function.
            Require(Cards()[0].Body.Insert(Palette(BlockKind.Slash).view, 0) && Cards()[1].Body.Insert(Palette(BlockKind.Slash).view, 0) &&
                Cards()[1].Body.Insert(Palette(BlockKind.Slash).view, 1), "blocks go into the cards' bodies");
            yield return Wait(.2);
            Require(call.view.VariableName == "func_2", "the palette's call block reads the newest function: " + call.view.VariableName);
            Require(panel.Program.Insert(call.view, 0), "a clicked call joins the robot's own code");
            yield return Wait(.3);
            string text = "def robot_1():\n    wait(1)\n    func_2()\n\ndef func_1():\n    slash()\n\ndef func_2():\n    slash()\n    slash()\n";
            Require(Code() == text, "the blocks read as three functions:\n" + Code());
            Require(panel.AppliedSource == text && sim.FindRobot(robot).Program.Source == text, "the robot has the three functions");
            string places = Places();
            yield return Shot("2026-12-02_블록 탭 함수 카드 세 개");

            // 자연어 tab: the same cards at the same places.
            panel.SetMode(CodingMode.Natural);
            yield return Wait(.4);
            Require(Code() == text && Places() == places, "the 자연어 tab keeps the cards and their places (" + Places() + ")");
            yield return Shot("2026-12-02_자연어 탭 함수 카드 세 개");

            // Python tab: every function as a def, the robot's own first.
            panel.SetMode(CodingMode.Python);
            yield return Wait(.4);
            Require(panel.PythonText == text, "the Python tab shows the three defs:\n" + panel.PythonText);
            yield return Shot("2026-12-02_파이썬 탭 def 세 개와 함수 호출");
            // Line numbers count the def lines and the blank lines.
            panel.TypePython(text.Replace("def func_2():\n    slash()", "def func_2():\n    slsh()")); panel.ReadPython();
            Require(panel.SyntaxError != null && panel.SyntaxError.Line == 9 && panel.Squiggles.Any(s => s.line == 9), "a typo in func_2 is underlined on line 9 (" + panel.SyntaxError?.Text + ")");
            panel.TypePython(text.Replace("    func_2()\n", "    gone()\n")); panel.ReadPython();
            yield return Wait(.3);
            Require(panel.SyntaxError == null && panel.Squiggles.Any(s => s.line == 3 && s.color == CommandBlockView.ErrorColor), "a call to a function that is not there is underlined on line 3 (" +
                string.Join(",", panel.Squiggles.Select(s => s.line)) + ")");
            Require(panel.StatusLine.GetComponent<TMP_Text>().text.Contains("함수가 없어요"), "the status line says the function is missing: " + panel.StatusLine.GetComponent<TMP_Text>().text);
            // Typed: a longer func_1 and a new function.
            string typed = text.Replace("def func_1():\n    slash()\n", "def func_1():\n    slash()\n    slash()\n") + "\ndef func_3():\n    slash()\n";
            panel.TypePython(typed); panel.ReadPython();
            Require(panel.SyntaxError == null && panel.AppliedSource == typed, "typed functions apply");
            panel.SetMode(CodingMode.Block);
            yield return Wait(.4);
            Require(Code() == typed && Cards().Length == 3, "the 블록 tab has the typed functions:\n" + Code());
            Require(Places().StartsWith(places), "the cards from before keep their places (" + Places() + ")");
            var third = Cards()[2].Rect;
            Require(Cards().Take(2).All(c => third.anchoredPosition.y <= c.Rect.anchoredPosition.y - c.Rect.rect.height), "a card typed in the Python tab lies under the others (" + Places() + ")");
            panel.SetMode(CodingMode.Python); yield return Wait(.3);
            Require(panel.PythonText == typed, "and back to the same Python text");
            panel.SetMode(CodingMode.Block); yield return Wait(.3);
            Require(Code() == typed && Places().StartsWith(places), "the round trip keeps every function and place");

            // A function's new name goes to its calls.
            Cards()[1].GetComponentInChildren<TMP_InputField>().text = "attack";
            yield return Wait(.3);
            var calls = panel.Program.StartChain().Where(b => b.Kind == BlockKind.Call).ToList();
            Require(calls.Count == 1 && calls[0].VariableName == "attack" && Code().Contains("    attack()\n") && Code().Contains("def attack():"), "renamed, the call reads attack()");
            Require(sim.FindRobot(robot).Program.Fault == null && panel.AppliedSource == Code(), "the renamed program applies");

            // Deleting a function that is called flags the call; undo brings the card back where it was.
            string before = Code(), beforePlaces = Places();
            panel.DeleteUnit(Cards()[1]);
            yield return Wait(.4);
            Require(Cards().Length == 2 && !Code().Contains("def attack"), "the card is deleted like a block");
            Require(calls[0].Problem != null && calls[0].ProblemIsError && calls[0].Problem.Contains("함수가 없어요"), "its call is flagged: " + calls[0].Problem);
            panel.Undo();
            yield return Wait(.4);
            Require(Code() == before && Places() == beforePlaces, "undo brings the card back with its code and place (" + Places() + ")");
            panel.Redo(); yield return Wait(.2);
            Require(Cards().Length == 2, "redo deletes it again");
            panel.Undo(); yield return Wait(.3);

            // Zoomed out, a card is dragged by its green band to another place and stays a card.
            panel.Workspace.ZoomAt(OnScreen(new Vector2(300, -200), camera), camera, .7f);
            yield return Wait(.3);
            Require(Mathf.Approximately(panel.Workspace.Zoom, .7f) && Places() == beforePlaces, "zooming leaves the cards' places");
            var card = Cards()[0]; var from = TopLeft(card.Rect, camera);
            press = from + new Vector2(8, -8);
            drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = press, pressPosition = press,
                pointerPressRaycast = new RaycastResult { module = raycaster } };
            panel.BeginDrag(card, drag);
            Require(panel.Dragged == card, "a card drags by its band");
            drag.position = press + new Vector2(70, -35); panel.MoveDrag(drag);
            yield return null;
            drag.position = press + new Vector2(140, -70); panel.MoveDrag(drag);
            yield return null;
            panel.FinishDrag(drag);
            yield return Wait(.3);
            card = Cards().First(c => c.VariableName == "func_1");
            var moved = TopLeft(card.Rect, camera) - from;
            Require(Cards().Length == 3 && Code().Contains("def func_1():\n    slash()\n    slash()\n"), "the dragged card is still a card with its code");
            Require((moved - new Vector2(140, -70)).magnitude < 8, "it moved with the pointer at 70% zoom (" + moved + ")");
            yield return Wait(3); // the deleted function's message bubble is gone by now
            yield return Shot("2026-12-02_70퍼센트 축소에서 옮긴 함수 카드");

            // Another robot and back: the functions and their places are the robot's.
            string kept = Code(), keptPlaces = Places();
            Open(other); yield return Wait(.4);
            Require(Cards().Length == 0, "another robot has no cards");
            Open(robot); yield return Wait(.4);
            Require(Code() == kept && Places() == keptPlaces, "reopened, the robot's functions are where they were (" + Places() + ")");

            // Use the same context menu actions as a player. Pasting has to rename only the new card.
            var original = Cards().First(c => c.VariableName == "attack");
            void Choose(RectTransform targetRect, Vector2 screen, string action)
            {
                var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right, position = screen,
                    pointerPressRaycast = new RaycastResult { module = raycaster } };
                ExecuteEvents.Execute(targetRect.gameObject, click, ExecuteEvents.pointerClickHandler);
                var button = panel.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == action);
                Require(panel.MenuOpen && button, "opened context action " + action);
                button.onClick.Invoke();
            }
            Choose(original.Rect, TopLeft(original.Rect, camera) + new Vector2(8, -8), "복사");
            Choose(panel.Program.Rect, OnScreen(new Vector2(600, -500), camera), "붙여넣기");
            Require(Cards().Length == 4 && Cards().Last().VariableName == "func_2" && panel.IsApplied &&
                Cards().Last().Body.Blocks.Select(b => b.Kind).SequenceEqual(original.Body.Blocks.Select(b => b.Kind)) &&
                panel.Program.StartChain().Any(b => b.Kind == BlockKind.Call && b.VariableName == "attack"), "pasted card has a free name and a copy of the body; the existing call still uses attack");
            panel.Undo(); Require(Cards().Length == 3 && Code() == kept, "one undo removes the pasted card");
            panel.Redo(); Require(Cards().Length == 4 && panel.IsApplied, "redo restores the pasted card");

            string good = panel.AppliedSource;
            panel.FunctionName = "1robot";
            Require(!panel.IsApplied && panel.StatusLine.GetComponent<TMP_Text>().text.Contains("'1'로 시작") && sim.FindRobot(robot).Program.Source == good,
                "an invalid first digit is explained and the robot keeps the working program");
            Require(panel.NameMarked && panel.TipText != null && panel.TipText.Contains("'1'로 시작"),
                "the invalid name is underlined in red and its message shows beside it: " + panel.TipText);
            yield return Shot("2026-12-05_함수 이름 오류 밑줄과 창");
            panel.FunctionName = "robot_1";
            Require(!panel.NameMarked, "a corrected name loses its red underline");
            var copied = Cards().Last();
            copied.GetComponentInChildren<TMP_InputField>().text = "func!_2";
            Require(!panel.IsApplied && copied.ProblemIsError && copied.Problem.Contains("5번째 글자('!')"), "invalid punctuation is marked on its card");
            copied.GetComponentInChildren<TMP_InputField>().text = "func_2";
            Require(panel.IsApplied, "a corrected name applies again");

            Require(panel.Program.PlaceFree(def.view, new Vector2(600, -730)), "add an empty function card");
            var empty = Cards().Last();
            var source = Cards().First(c => c.VariableName == "attack").Body.Blocks[0];
            Choose(source.Rect, TopLeft(source.Rect, camera) + new Vector2(8, -8), "복사");
            Choose(empty.Body.Rect, TopLeft(empty.Body.Rect, camera) + new Vector2(8, -8), "붙여넣기");
            Require(empty.Body.Blocks.Count == 1 && empty.Body.Blocks[0].Kind == BlockKind.Slash && panel.IsApplied, "paste creates the first line inside a function body");
            Choose(empty.Rect, TopLeft(empty.Rect, camera) + new Vector2(8, -8), "붙여넣기");
            Require(empty.Body.Blocks.Count == 2 && panel.IsApplied, "pasting on a function header appends to its body");
            var main = panel.Program.StartChain();
            Choose(panel.Program.Rect, TopLeft(panel.DefBlock, camera) + new Vector2(8, -8), "붙여넣기");
            Require(panel.Program.StartChain().Skip(1).SequenceEqual(main) && panel.Program.StartChain()[0].Kind == BlockKind.Slash &&
                panel.IsApplied && !panel.Program.LooseRoots().Any(), "pasting onto the robot's def adds a line to its start chain");
            panel.Undo(); Require(panel.Program.StartChain().Count == main.Count && Cards().Last().Body.Blocks.Count == 2, "undo changes only the last paste target");
            editor.Close(false);
        }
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
