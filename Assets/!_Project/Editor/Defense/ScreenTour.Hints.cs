using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The hint popup of a wave's robot (GameData/Hint.md) in the three tabs, with no lesson running: 2-6's melee robot, 3-6's
    // first shooter, 4-6's second shooter (its own job) and 4-8's tank. Report/2026-12-02_힌트 - S-W 로봇 탭.png, 1920x1080;
    // the code and what the popup shows logged as "[Hints]". Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunHints -logFile hints.log
    public static partial class ScreenTour
    {
        public static void RunHints() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/hints", Hints()); }

        static IEnumerator Hints()
        {
            foreach (var (stage, wave, role, nth, name) in new[] { (2, 6, RobotRole.Melee, 0, "근접 로봇"), (3, 6, RobotRole.Ranged, 0, "원거리 로봇 A"),
                (4, 6, RobotRole.Ranged, 1, "원거리 로봇 B"), (4, 8, RobotRole.Tank, 0, "탱커 로봇") })
            {
                yield return Ready(stage, wave);
                var battle = DevTest.Battle; var sim = battle.Simulation;
                battle.PlaceLessonRobot(role, false, nth + 1);
                var robot = sim.Robots.Where(r => r.Spec.role == role).OrderBy(r => r.Id).ElementAtOrDefault(nth);
                if (robot == null) { Debug.LogError($"[Hints] {stage}-{wave}: no {name}"); failed = true; continue; }
                battle.CodeEditor.Open(robot.Id);
                yield return Seconds(1.2);
                EditorHintButton().onClick.Invoke();
                foreach (var (mode, tab) in new[] { (CodingMode.Block, "블록"), (CodingMode.Natural, "자연어"), (CodingMode.Python, "파이썬") })
                {
                    battle.CodeEditor.Panel.SetMode(mode);
                    yield return Seconds(.8);
                    string code = battle.CodeEditor.HintCode;
                    bool picture = mode != CodingMode.Python && Resources.Load<Sprite>(DefenseCodeEditor.HintPicture(code, mode));
                    Debug.Log($"[Hints] {stage}-{wave} {name} {tab}: button {EditorHintButton().gameObject.activeSelf}, open {battle.CodeEditor.HintOpen}, {(picture ? "picture" : "text")}: {code.Replace("\n", " / ")}");
                    if (!battle.CodeEditor.HintOpen || code.Length == 0 || picture != (mode != CodingMode.Python)) failed = true;
                    bool saved = false;
                    Directory.CreateDirectory("Report");
                    var host = EditorCapture.Screen(Path.Combine("Report", $"2026-12-02_힌트 - {stage}-{wave} {name} {tab} 탭.png"), () => saved = true);
                    yield return Until(() => saved, 10);
                    if (!saved) failed = true;
                    if (host) Object.DestroyImmediate(host);
                }
                battle.CodeEditor.Panel.SetMode(CodingMode.Block);
                battle.CodeEditor.Close();
                yield return Seconds(.4);
            }
        }
    }
}
