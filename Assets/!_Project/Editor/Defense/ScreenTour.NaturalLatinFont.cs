using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CodingGame.Defense.Editor
{
    // 시안 (mock-ups, nothing built into the game): the 자연어 tab with Korean in Jalnan and Latin letters, digits and ASCII
    // marks in D2Coding. Each option is a font made here in memory: ASCII only (no space), cut from a D2Coding face and kept static (so
    // it never draws Hangul itself), with Jalnan behind it as fallback; mixed strings need no rich text. It stands in for
    // UITheme.Display while the tab is switched, so the game's own font pass and refits run. 4-6's second shooter with its
    // hint's code: 시안/자연어 영어·특수문자 D2Coding/<option>.png (1920x1080) and "<option> (코드 부분 1대1).png". Batchmode
    // without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunNaturalLatinFont -logFile font.log
    public static partial class ScreenTour
    {
        const string LatinFolder = "시안/자연어 영어·특수문자 D2Coding";
        const string D2Bold = "Assets/!_Project/Resources/UI/D2CodingBold.ttf";
        static readonly string D2All = System.Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Microsoft\Windows\Fonts\D2Coding-Ver1.3.2-20180524-all.ttc");

        public static void RunNaturalLatinFont() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/latinfont", NaturalLatinFont()); }

        static IEnumerator NaturalLatinFont()
        {
            yield return Ready(4, 6);
            var battle = DevTest.Battle; var sim = battle.Simulation;
            battle.PlaceLessonRobot(RobotRole.Ranged, false, 2);
            var robot = sim.Robots.Where(r => r.Spec.role == RobotRole.Ranged).OrderBy(r => r.Id).ElementAt(1);
            battle.CodeEditor.Open(robot.Id);
            yield return Seconds(1.2);
            var panel = battle.CodeEditor.Panel;
            string code = battle.CodeEditor.HintCode;
            panel.LoadProgram(panel.FunctionName, PythonTreeParser.Parse(code));
            Debug.Log($"[LatinFont] 4-6 원거리 로봇 B (id {robot.Id}): {code.Replace("\n", " / ")}");

            // The regular face among the installed collection's (D2Coding, D2Coding ligature, each regular and bold).
            int regular = -1;
            for (int i = 0; i < 8 && FontEngine.LoadFontFace(D2All, 90, i) == FontEngineError.Success; i++)
            {
                var face = FontEngine.GetFaceInfo();
                Debug.Log($"[LatinFont] {Path.GetFileName(D2All)} face {i}: {face.familyName} {face.styleName}");
                if (regular < 0 && face.familyName == "D2Coding" && face.styleName == "Regular") regular = i;
            }
            var jalnan = UITheme.Display;
            var field = typeof(UITheme).GetField("display", BindingFlags.NonPublic | BindingFlags.Static);
            var options = new (string name, string file, int face, bool fit)[]
            {
                ("현재 - 전부 잘난체", null, 0, false),
                ("시안 1 - 영어·특수문자 D2Coding Bold, 글자 크기 그대로", D2Bold, 0, false),
                ("시안 2 - 영어·특수문자 D2Coding Bold, 대문자 높이를 잘난체에 맞춤", D2Bold, 0, true),
                ("시안 3 - 영어·특수문자 D2Coding Regular, 글자 크기 그대로", D2All, regular, false),
                ("시안 4 - 영어·특수문자 D2Coding Regular, 대문자 높이를 잘난체에 맞춤", D2All, regular, true),
            };
            Directory.CreateDirectory(LatinFolder);
            foreach (var option in options)
            {
                var font = jalnan;
                if (option.file != null)
                {
                    if (option.face < 0) { Debug.LogError("[LatinFont] no D2Coding Regular face in " + D2All); failed = true; continue; }
                    font = TMP_FontAsset.CreateFontAsset(option.file, option.face, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                    font.name = option.name;
                    // Not the space: D2Coding's is half an em wide and spread the Korean words apart.
                    font.TryAddCharacters(new string(Enumerable.Range(0x21, 0x5E).Select(c => (char)c).ToArray()), out string missing);
                    font.atlasPopulationMode = AtlasPopulationMode.Static;
                    font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { jalnan };
                    var face = font.faceInfo;
                    float fit = jalnan.faceInfo.capLine / jalnan.faceInfo.pointSize / (face.capLine / face.pointSize);
                    if (option.fit) { face.scale = fit; font.faceInfo = face; }
                    Debug.Log($"[LatinFont] {option.name}: {font.faceInfo.familyName} {font.faceInfo.styleName}, {font.characterTable.Count} characters, missing \"{missing}\", " +
                        $"cap {face.capLine:0.#}/{face.pointSize:0} against Jalnan's {jalnan.faceInfo.capLine:0.#}/{jalnan.faceInfo.pointSize:0} (x{fit:0.000}), scale {font.faceInfo.scale:0.000}");
                }
                // To 블록 while Display is still the font the texts hold, so they are found again; then 자연어 in the option's.
                panel.SetMode(CodingMode.Block);
                field.SetValue(null, font);
                panel.SetMode(CodingMode.Natural);
                yield return Seconds(.8);
                var texts = panel.Program.Rect.GetComponentsInChildren<TMP_Text>().Where(t => t.isActiveAndEnabled && t.text.Length > 0).ToArray();
                Debug.Log($"[LatinFont] {option.name}: {texts.Count(t => t.font == font)} of {texts.Length} code texts in it; " + string.Join(" | ", texts.Select(t => t.text).Distinct().Take(40)));
                yield return Shot("natural");
                string full = Path.Combine(folder, $"{shot:00}_natural.png");
                if (!File.Exists(full)) continue;
                File.Copy(full, Path.Combine(LatinFolder, option.name + ".png"), true);
                // The code itself at the screen's own pixels: the blocks' box with a margin.
                var corners = new Vector3[4]; var box = new Rect();
                foreach (var block in panel.Program.AllBlocks())
                {
                    ((RectTransform)block.transform).GetWorldCorners(corners);
                    var r = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                    box = box.width == 0 ? r : Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax));
                }
                var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(full));
                int x = Mathf.Max(0, (int)box.xMin - 24), y = Mathf.Max(0, (int)box.yMin - 24);
                int w = Mathf.Min(image.width - x, (int)box.width + 48), h = Mathf.Min(image.height - y, (int)box.height + 48);
                var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
                crop.SetPixels(image.GetPixels(x, y, w, h)); crop.Apply();
                File.WriteAllBytes(Path.Combine(LatinFolder, option.name + " (코드 부분 1대1).png"), crop.EncodeToPNG());
                Object.DestroyImmediate(image); Object.DestroyImmediate(crop);
            }
            panel.SetMode(CodingMode.Block);
            field.SetValue(null, jalnan);
        }
    }
}
