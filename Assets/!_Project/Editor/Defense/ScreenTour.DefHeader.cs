using System.Collections;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The def row in the 블록 and 자연어 tabs (2026-12-02 requests: ( ) with room in it, the name in the keyword's font and size,
    // the function card) with a short program and a long nested one. The header's texts logged as "[DefHeader]". Batchmode
    // without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunDefHeader -logFile def.log
    // TestResults/Editor/def-header/NN_*.png.
    public static partial class ScreenTour
    {
        public static void RunDefHeader() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/def-header", DefHeader()); }

        const string ShortCode = "while True:\n    enemy = get_nearest_enemy()\n    shoot(enemy)";
        const string LongCode = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n" +
            "        shoot(enemy)\n    else:\n        wait(1)\n    for e in get_enemies():\n        if e.distance(get_my_pos()) <= 3:\n" +
            "            shoot(e)\n            wait(1)\n    for i in range(3):\n        enemy = get_nearest_enemy()\n        shoot(enemy)";

        static IEnumerator DefHeader()
        {
            DevTest.PlayDefense(2, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, unlockAll = true, inventoryLimit = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            try { DevTest.AutoDeploy(); } catch (System.FormatException) { }
            var battle = DevTest.Battle;
            var bot = battle.Simulation.Robots.First();
            var editor = battle.CodeEditor; var panel = editor.Panel;
            battle.SelectRobot(bot.Id); editor.Open(bot.Id);
            foreach (var (mode, code, name) in new[] { (CodingMode.Block, ShortCode, "block_tab"), (CodingMode.Natural, ShortCode, "natural_tab"), (CodingMode.Block, LongCode, "long_code") })
            {
                panel.SetMode(mode);
                panel.LoadProgram("robot_1", PythonTreeParser.Parse(code).ToArray());
                yield return Seconds(1.2);
                // The long program zoomed out (as the − button does) so all of it shows at the area's top-left.
                var view = (RectTransform)panel.Workspace.transform;
                panel.Workspace.ZoomAt(RectTransformUtility.WorldToScreenPoint(null, view.TransformPoint(view.rect.center)), null, code == LongCode ? .62f : 1);
                panel.ShowDefAtTopLeft();
                yield return Seconds(.3);
                foreach (var text in panel.DefBlock.GetComponentsInChildren<TMPro.TMP_Text>(true).Where(t => t.isActiveAndEnabled))
                    Debug.Log($"[DefHeader] {name}: {text.name} \"{text.text}\" {text.font.name} {text.fontSize} width {text.rectTransform.rect.width:0}");
                Debug.Log($"[DefHeader] {name}: def block {panel.DefBlock.rect.size}, lines {panel.Program.AllBlocks().Count()}");
                yield return Shot(name);
            }
            editor.Close();
        }
    }
}
