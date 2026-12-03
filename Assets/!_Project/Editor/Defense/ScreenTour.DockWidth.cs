using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The placement dock as wide as its cards (2026-12-03 '좌우동적으로'): 1 card (1-1), 2 cards, 3 cards (2-6 with the tank),
    // and 1-1's lesson with a dock target lit. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunDockWidth -logFile dockwidth.log
    public static partial class ScreenTour
    {
        const string DockWidthReport = "C:/Dev/CodingGame/Report/2026-12-03";
        public static void RunDockWidth() => Start("TestResults/Editor/dockwidth", DockWidth());

        static IEnumerator DockWidth()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            yield return Ready(1, 1);
            yield return WidthShot("카드 1장 (1-1)", true);
            yield return Ready(2, 1);
            yield return WidthShot("카드 2장 (2-1)", true);
            yield return Ready(2, 6);
            yield return WidthShot("카드 3장 (2-6 탱커)", true);
            DevTest.PlayDefense(1, 1, true);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(3);
            DevTest.JumpTutorial(1, System.Array.FindIndex(DevTest.Sequence(1, 1).steps, s => s.stepId == "B01")); // 근접 카드를 누르는 단계
            yield return Seconds(3);
            DevTest.Battle.Tutorial.EditorFinishTyping();
            yield return WidthShot("1-1 튜토리얼 카드 강조", false);
            ShaderUtil.allowAsyncCompilation = async;
        }

        static IEnumerator WidthShot(string title, bool crop)
        {
            yield return Seconds(1);
            var dock = Object.FindFirstObjectByType<DefensePlacementDock>();
            var placed = dock ? dock.transform.Find("DeploymentCount")?.GetComponent<TMPro.TMP_Text>() : null;
            var cards = dock ? dock.GetComponentsInChildren<LearningRobotBadge>().Select(b => R((RectTransform)b.transform)) : Enumerable.Empty<string>();
            Debug.Log($"[DockWidth] {title}: dock {(dock ? R((RectTransform)dock.transform) + " size " + ((RectTransform)dock.transform).rect.size : "-")}, " +
                      $"label \"{(placed ? placed.text : "-")}\" {(placed ? placed.preferredWidth : 0):0}, cards [{string.Join("; ", cards)}]");
            yield return Shot("dock");
            string full = Path.Combine(folder, $"{shot:00}_dock.png");
            if (!File.Exists(full)) yield break;
            Directory.CreateDirectory(DockWidthReport);
            string to = Path.Combine(DockWidthReport, $"2026-12-03_배치 도크 - {title}.png");
            if (!crop) { File.Copy(full, to, true); yield break; }
            var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(full));
            var bottom = new Texture2D(image.width, 300, TextureFormat.RGB24, false);
            bottom.SetPixels(image.GetPixels(0, 0, image.width, 300)); bottom.Apply();
            File.WriteAllBytes(to, bottom.EncodeToPNG());
            Object.DestroyImmediate(image); Object.DestroyImmediate(bottom);
        }
    }
}
