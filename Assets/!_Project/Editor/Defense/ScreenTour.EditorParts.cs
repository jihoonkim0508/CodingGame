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
    // The code editor's inner parts (2026-11-29, CodeEditorUI's parts that CommandCodingPanel once built in code) at 2-1 on the
    // shooter, each as the game shows it and with the world cameras off (_ui, for a pixel-by-pixel before/after comparison):
    // the block tab with a program (the def block, the mode tabs), the block menu, the problem tip on a red and a yellow
    // line, the Python tab typing with the completion list open and with the parameter hint, and the gutter marks on code
    // that runs (에러 only) and on code with an 오류. Only calls that were there before the parts moved, so the same tour runs
    // on both sides. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunEditorParts -logFile parts.log
    // TestResults/Editor/editor-parts/NN_*.png. RunEditorPartsEdited does the same after one prefab edit per part
    // (EditorPartEdits) and puts the prefab back (editor-parts-edited).
    public static partial class ScreenTour
    {
        public static void RunEditorParts() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/editor-parts", EditorParts(false)); }
        public static void RunEditorPartsEdited() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/editor-parts-edited", EditorParts(true)); }

        static IEnumerator EditorParts(bool edited)
        {
            var restore = edited ? EditorPartEdits() : null;
            try
            {
                DevTest.PlayDefense(2, 1, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                var battle = DevTest.Battle; var sim = battle.Simulation;
                battle.EditorGrantAll();
                int definition = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == RobotRole.Ranged);
                var spec = battle.RobotDefinition(definition).stats;
                int shooter = -1;
                for (float x = sim.Setup.Min.X + 1; x < sim.Setup.Max.X - 1 && shooter < 0; x++)
                    for (float y = sim.Setup.Min.Y + 1; y < sim.Setup.Max.Y - 1 && shooter < 0; y++)
                        if (sim.PlacementError(spec, new Point(x, y)) == null && battle.PlaceRobot(definition, new Vector3(x, 0, y))) shooter = sim.Robots.Last().Id;
                var editor = battle.CodeEditor; var panel = editor.Panel;
                battle.SelectRobot(shooter); editor.Open(shooter);
                panel.SetMode(CodingMode.Block);
                yield return Seconds(1);
                var canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
                Debug.Log($"[ScreenTour] parts: editor open {editor.IsOpen}, canvas {canvas.name} {canvas.renderMode}");

                string shown = "enemy = get_nearest_enemy()\nwhile True:\n    if enemy.is_dead():\n        enemy = get_nearest_enemy()\n" +
                    "    if enemy.distance(get_my_pos()) <= my_attack_range():\n        shoot(enemy)\n    wait(0.5)\n";
                panel.LoadProgram("robot_" + shooter, PythonTreeParser.Parse(shown).ToArray());
                yield return Seconds(1.5);
                var tabs = panel.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Tab")).ToList();
                Debug.Log($"[ScreenTour] parts: tabs {string.Join(", ", tabs.Select(t => t.name + " " + t.targetGraphic.color))}, def block {(panel.DefBlock ? panel.DefBlock.rect.size.ToString() : "none")}");
                yield return Pair("blocks");

                // The right-click menu on the loop's header row.
                var loop = panel.Program.StartChain().First(b => b.Kind == BlockKind.While);
                var at = RectTransformUtility.WorldToScreenPoint(null, loop.Rect.TransformPoint(new Vector3(loop.Rect.rect.xMin + 60, loop.Rect.rect.yMax - 20)));
                loop.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right, position = at });
                yield return Seconds(.6);
                Debug.Log($"[ScreenTour] parts: menu open {panel.MenuOpen}");
                yield return Pair("menu");
                panel.CloseMenu();

                // A red line (an empty slot) and a yellow one (the loop on an enemy found before it), each hovered.
                panel.LoadProgram("robot_" + shooter, new[] { new CodeBlock(BlockKind.DeclareVariable, "enemy", new CodeBlock(BlockKind.NearestEnemy)),
                    Lines(new CodeBlock(BlockKind.While), new CodeBlock(BlockKind.Boom, "0", new CodeBlock(BlockKind.Variable, "enemy")), new CodeBlock(BlockKind.Shot, "0", new CodeBlock[] { null })) });
                yield return Seconds(1);
                foreach (var (kind, name) in new[] { (BlockKind.Shot, "tip_error"), (BlockKind.While, "tip_warning") })
                {
                    var line = panel.Program.AllBlocks().First(b => b.Kind == kind);
                    line.OnPointerEnter(null);
                    yield return Seconds(.5);
                    Debug.Log($"[ScreenTour] parts: {name} \"{panel.TipText}\"");
                    yield return Pair(name);
                    line.OnPointerExit(null);
                }

                // The Python tab: typing with the list open, then a call's hint.
                panel.LoadProgram("robot_" + shooter, PythonTreeParser.Parse(shown).ToArray());
                panel.SetMode(CodingMode.Python);
                yield return Seconds(.8);
                // The read after the typing pause pops the half-typed line's 오류: its bubble blinks and fades before each shot.
                panel.TypePython(shown + "    e = get");
                yield return Seconds(3.2);
                Debug.Log($"[ScreenTour] parts: completion {string.Join(", ", panel.CompletionItems.Select(i => i.Text))}");
                yield return Pair("python_completion");
                panel.MoveCompletion(1);
                yield return Seconds(.3);
                yield return Pair("python_completion_second");
                panel.TypePython(shown + "    wait(");
                yield return Seconds(3.2);
                Debug.Log($"[ScreenTour] parts: hint {panel.HintText}");
                yield return Pair("python_hint");
                panel.CloseCompletion();

                // Gutter marks: code that runs with 에러 (yellow), then an 오류 (red); the new problem's bubble fades first.
                foreach (var (code, name) in new[] { ("enemy = get_nearest_enemy()\nwhile True:\n    boom(enemy)\n    shoot(enemy)\n", "python_gutter_running"),
                    ("enemy = get_nearest_enemy()\nwhile True:\n    boom(enemy)\n    shoot(___)\n", "python_gutter_error") })
                {
                    panel.TypePython(code); panel.ReadPython();
                    yield return Seconds(3.2);
                    Debug.Log($"[ScreenTour] parts: {name} applied {panel.IsApplied}, gutter {panel.GutterMarks.Count} ({string.Join(", ", panel.GutterMarks.Select(m => m.targetGraphic.color))})");
                    yield return Pair(name);
                }
                panel.SetMode(CodingMode.Block);
                editor.Close(false);
            }
            finally { restore?.Invoke(); }
        }
        static CodeBlock Lines(CodeBlock block, params CodeBlock[] body) { block.Body.AddRange(body); return block; }

        // One edit per part, as a person would make it in CodeEditorUI.prefab; returns how to put the prefab back.
        static System.Action EditorPartEdits()
        {
            string path = Editor.UIModules.CodeEditorPrefab, before = File.ReadAllText(path);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var window = root.transform.Find("RobotCodeEditor");
                T Part<T>(string at) where T : Component => window.Find(at) is Transform t ? t.GetComponent<T>() : null;
                // The tabs are drawn by their LearningCardShape (rounded geometry, no sprite): its corner and edge, and the colour of
                // a tab not chosen.
                foreach (var tab in new[] { "TabNatural", "TabBlock", "TabPython" })
                {
                    if (!(Part<Image>("Editor/ModeTabs/" + tab) is Image image)) continue;
                    image.color = new Color(.3f, .12f, .38f);                                                                    // colour
                    if (image.GetComponent<LearningCardShape>() is LearningCardShape shape)
                    {
                        var so = new SerializedObject(shape);
                        so.FindProperty("radius").floatValue = 3; so.FindProperty("border").colorValue = UITheme.Orange; so.ApplyModifiedPropertiesWithoutUndo(); // shape
                    }
                }
                foreach (var dot in window.Find("Library/Categories").GetComponentsInChildren<Image>(true).Where(i => i.name == "Dot"))
                { dot.color = Color.white; dot.rectTransform.sizeDelta = new Vector2(14, 14); }                                // colour, size
                if (Part<Image>("Editor/PythonInput") is Image page) page.color = new Color(.1f, .16f, .27f);                                  // colour
                if (Part<Image>("Editor/PythonInput/Completion/Item") is Image row) { row.color = new Color(.18f, .5f, .2f); row.GetComponent<LayoutElement>().preferredHeight = 46; } // colour, size
                if (Part<Image>("Editor/PythonInput/Text Area/Text/GutterMark") is Image mark) { mark.color = new Color(.85f, .2f, .9f); mark.rectTransform.sizeDelta = new Vector2(26, 26); } // colour, size
                if (Part<Button>("Block menu/Box/Item") is Button item) { item.targetGraphic.color = UITheme.Grape; item.GetComponent<LayoutElement>().preferredHeight = 60; } // colour, size
                if (Part<TMP_Text>("ProblemTip/Text") is TMP_Text tip) tip.fontSize = 24;                                                         // font size
                if (Part<Graphic>("Editor/Workspace/Viewport/Program/DefBlock") is Graphic def) def.color = UITheme.Orange;                     // colour
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[ScreenTour] parts edited: tabs purple with square corners and an orange edge, block tab dots white 14, Python page navy, completion row green 46 tall, gutter mark magenta 26, menu item grape 60 tall, tip text 24, def block orange");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return () => { File.WriteAllText(path, before); AssetDatabase.ImportAsset(path); Debug.Log("[ScreenTour] CodeEditorUI put back"); };
        }
    }
}
