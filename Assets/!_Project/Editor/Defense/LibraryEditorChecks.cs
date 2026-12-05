using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CodingGame.Defense.Editor
{
    // The library's editor (2026-12-05, '왼쪽에 빈공간 없애. 라이브러리 블록 삭제해'): no 라이브러리 card, its def cards from the
    // code area's top-left, and the block list where a robot's preview and stats stand; and a placed C block's hollow is the
    // code area's, not the block's ('ㄷ자블록은 안에 선택안되도록 … 배경판정'): a pointer there finds no block, the C's header,
    // spine and footer find it, a block inside finds itself. Pictures to Report/2026-12-05/.
    // Batchmode: -executeMethod CodingGame.Defense.Editor.LibraryEditorChecks.Run (no -quit; log TestResults/Editor/library-editor.log).
    [InitializeOnLoad]
    public static class LibraryEditorChecks
    {
        const string Running = "CodingGame.LibraryEditorChecks", LogPath = "TestResults/Editor/library-editor.log", Folder = "Report/2026-12-05";
        static readonly Stack<IEnumerator> run = new Stack<IEnumerator>();
        static LibraryEditorChecks() { EditorApplication.update += Tick; }
        [MenuItem("Tools/Develop/Verify Library Editor (라이브러리 편집 화면)")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START library editor check\n");
            SessionState.SetBool(Running, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "LibraryEditorChecks");
            DevTest.PlayDefense(4, 4, false);
        }
        static void Log(string line) { File.AppendAllText(LogPath, line + "\n"); Debug.Log("[LibraryEditorChecks] " + line); }
        static void Require(bool value, string what) { if (!value) throw new Exception(what); Log("ok " + what); }
        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            try
            {
                if (run.Count == 0) run.Push(Steps());
                var top = run.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) run.Push(inner); }
                else { run.Pop(); if (run.Count == 0) End("PASS library editor: no library card, no empty left column, C hollows are the code area's"); }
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
        static IEnumerator Wait(double seconds) { for (double end = EditorApplication.timeSinceStartup + seconds; EditorApplication.timeSinceStartup < end;) yield return null; }
        static IEnumerator Until(Func<bool> done, double seconds, string what)
        {
            for (double end = EditorApplication.timeSinceStartup + seconds; !done();) { if (EditorApplication.timeSinceStartup > end) throw new Exception("timed out: " + what); yield return null; }
        }

        static IEnumerator Steps()
        {
            // 4-4 from the wave table: the library holds shoot_centipede() and shoot_leaf().
            yield return Until(() => DevTest.Ready && !GameFlow.Loading && DevTest.Sim.WaveIndex == 3, 120, "4-4");
            yield return Wait(1);
            var battle = DevTest.Battle; var editor = battle.CodeEditor; var panel = editor.Panel;
            Log("cache: " + battle.DeveloperLoadCache());
            yield return Wait(1.5);

            // The library: no 라이브러리 card, its first def card at the code area's top-left, the block list in the left column.
            editor.OpenBoard();
            Require(editor.EditingBoard, "the library opens");
            panel.SetMode(CodingMode.Block);
            yield return Wait(1);
            yield return Shot("라이브러리 편집 블록 탭");
            // Required after the C blocks' check, so a run on the old editor still reports them.
            bool cardShown = panel.DefBlock.gameObject.activeInHierarchy;
            var window = (RectTransform)panel.transform;
            float Left(string part) { var r = (RectTransform)window.Find(part); var c = new Vector3[4]; r.GetWorldCorners(c); return window.InverseTransformPoint(c[0]).x; }
            float listLeft = Left("Library"), columnLeft = Left("RobotStats");
            var first = panel.Program.Functions().OrderByDescending(card => card.Rect.anchoredPosition.y).First().Rect.anchoredPosition;
            panel.SetMode(CodingMode.Python);
            yield return Wait(1);
            yield return Shot("라이브러리 편집 파이썬 탭");
            panel.SetMode(CodingMode.Block);
            editor.Close(false);
            yield return Wait(.5);

            // A robot's code with C blocks: the while's and the if's hollows beside their short lines.
            var robot = battle.Simulation.Robots.First(r => r.Spec.role == RobotRole.Melee).Id;
            editor.Open(robot);
            Require(editor.IsOpen, "the warrior's code opens");
            Require(panel.DefBlock.gameObject.activeInHierarchy, "a robot's code has its def card");
            panel.LoadProgram(panel.FunctionName, PythonTreeParser.Parse("while True:\n    enemy = get_nearest_enemy()\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n        slash()\n"));
            yield return Wait(1);
            Canvas.ForceUpdateCanvases();
            var loop = panel.Program.StartChain()[0]; var line = loop.Body.Blocks[0]; var branch = loop.Body.Blocks[1]; var hit = branch.Body.Blocks[0];
            Require(loop.Kind == BlockKind.While && branch.Kind == BlockKind.If && hit.Kind == BlockKind.Slash, "while > (enemy =, if > slash())");
            yield return Shot("ㄷ자 블록 판정 확인 코드");
            const float Spine = CommandBlockShape.ControlSpineWidth, Footer = CommandBlockShape.ControlFooterHeight;
            // (block, x from its left, y down from its top) → the block a press there takes (null: the code area's).
            float Head(CommandBlockView b) => b.HeaderHeight;
            var cases = new (string name, CommandBlockView block, float x, float y, CommandBlockView expected)[]
            {
                ("if 빈 곳 (slash() 오른쪽)", branch, (Spine + hit.Rect.rect.width + branch.Rect.rect.width) / 2, Head(branch) + hit.Rect.rect.height / 2, null),
                ("while 빈 곳 (enemy = 오른쪽)", loop, (Spine + line.Rect.rect.width + loop.Rect.rect.width) / 2, Head(loop) + line.Rect.rect.height / 2, null),
                ("if 머리", branch, 5, Head(branch) / 2, branch),
                ("if 왼쪽 기둥", branch, Spine / 2, Head(branch) + hit.Rect.rect.height / 2, branch),
                ("if 아래 받침", branch, branch.Rect.rect.width / 2, branch.Rect.rect.height - Footer / 2, branch),
                ("while 머리", loop, 5, Head(loop) / 2, loop),
                ("while 왼쪽 기둥", loop, Spine / 2, Head(loop) + line.Rect.rect.height / 2, loop),
                ("while 아래 받침", loop, loop.Rect.rect.width / 2, loop.Rect.rect.height - Footer / 2, loop),
                ("안쪽 slash()", hit, hit.Rect.rect.width / 2, hit.Rect.rect.height / 2, hit),
                ("안쪽 enemy =", line, 6, line.Rect.rect.height / 2, line),
            };
            Require(branch.Rect.rect.width - Spine - hit.Rect.rect.width > 20 && loop.Rect.rect.width - Spine - line.Rect.rect.width > 20, "both C blocks have a hollow beside their short line");
            var canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var system = EventSystem.current; var hits = new List<RaycastResult>();
            foreach (var (name, block, x, y, expected) in cases)
            {
                var r = block.Rect.rect;
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, block.Rect.TransformPoint(new Vector3(r.xMin + x, r.yMax - y)));
                hits.Clear(); system.RaycastAll(new PointerEventData(system) { position = screen }, hits);
                var top = hits.Count > 0 ? hits[0].gameObject : null;
                var taken = top ? top.GetComponentInParent<CommandBlockView>() : null;
                var drag = top ? ExecuteEvents.GetEventHandler<IBeginDragHandler>(top) : null;
                Log($"{name}: {(top ? top.name : "none")} → block {(taken ? taken.Kind.ToString() : "none")}, drag {(drag ? drag.name : "none")}");
                if (expected) Require(taken == expected, $"{name} takes the {expected.Kind}");
                else Require(!taken && drag && !drag.GetComponent<CommandBlockView>() && drag.GetComponent<UnityEngine.UI.ScrollRect>(), $"{name} is the code area's (a drag pans it)");
            }
            editor.Close(false);

            Require(!cardShown, "no 라이브러리 card in the library");
            Require(Mathf.Abs(listLeft - columnLeft) < 1, $"the block list starts at the left column ({listLeft:0} vs {columnLeft:0})");
            Require(first == CommandCodingPanel.DefOrigin, $"the first def card where the library card was ({first})");
        }

        static IEnumerator Shot(string name)
        {
            bool saved = false;
            Directory.CreateDirectory(Folder);
            var host = EditorCapture.Screen(Path.Combine(Folder, name + ".png"), () => saved = true);
            for (double end = EditorApplication.timeSinceStartup + 30; !saved && EditorApplication.timeSinceStartup < end;) yield return null;
            if (host) UnityEngine.Object.DestroyImmediate(host);
            if (!saved) throw new Exception("no frame captured for " + name);
            Log("shot " + Folder + "/" + name + ".png at " + Screen.width + "x" + Screen.height);
        }
    }
}
