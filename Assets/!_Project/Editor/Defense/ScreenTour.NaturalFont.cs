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
    // 시안 (mock-ups, nothing built into the game): the 자연어 tab's code words in another font (2026-12-02: Jalnan is far heavier
    // than D2Coding, '한국어 영어 둘다 적당히 보기좋은 폰트로, 작업하기에도 보기좋게'). Each option is a font made here in memory
    // from an installed face; with a Latin face, ASCII but the space comes from it (static, cap height matched to the main
    // face) and the main face is its fallback, so mixed strings need no rich text. It stands in for UITheme.Natural while the
    // tab is switched, so the game's own font pass and refits run. 4-6's second shooter with its hint's code:
    // 시안/2026-12-02/자연어 글꼴 추천/<option>.png (1920x1080) and "<option> (코드 부분 1대1).png". Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunNaturalFont -logFile font.log
    public static partial class ScreenTour
    {
        const string NaturalFontFolder = "시안/2026-12-02/자연어 글꼴 추천";
        const string D2Bold = "Assets/!_Project/Resources/UI/D2CodingBold.ttf";
        static string Installed(string file) => System.Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Microsoft\Windows\Fonts\" + file);

        public static void RunNaturalFont() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/naturalfont", NaturalFont()); }

        static IEnumerator NaturalFont()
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
            Debug.Log($"[NaturalFont] 4-6 원거리 로봇 B (id {robot.Id}): {code.Replace("\n", " / ")}");

            var jalnan = UITheme.Display; var applied = UITheme.Natural; // the tab's font since 시안 4 went in
            var field = typeof(UITheme).GetField("natural", BindingFlags.NonPublic | BindingFlags.Static);
            string bold = Installed("Pretendard-Bold.otf"), semi = Installed("Pretendard-SemiBold.otf");
            var options = new (string name, string main, string latin)[]
            {
                ("현재 - 전부 잘난체", null, null),
                ("시안 1 - Pretendard Bold", bold, null),
                ("시안 2 - Pretendard SemiBold", semi, null),
                ("시안 3 - Pretendard SemiBold, 영어·특수문자 D2Coding Bold", semi, D2Bold),
                ("시안 4 - Pretendard Bold, 영어·특수문자 D2Coding Bold", bold, D2Bold),
            };
            Directory.CreateDirectory(NaturalFontFolder);
            foreach (var option in options)
            {
                var font = jalnan;
                if (option.main != null)
                {
                    if (!File.Exists(option.main)) { Debug.LogError("[NaturalFont] no font file " + option.main); failed = true; continue; }
                    font = TMP_FontAsset.CreateFontAsset(option.main, 0, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048);
                    font.name = option.name; font.isMultiAtlasTexturesEnabled = true;
                    if (option.latin != null)
                    {
                        var main = font;
                        font = TMP_FontAsset.CreateFontAsset(option.latin, 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                        font.name = option.name + " (Latin)";
                        // Not the space: D2Coding's is half an em wide and spreads the Korean words apart.
                        font.TryAddCharacters(new string(Enumerable.Range(0x21, 0x5E).Select(c => (char)c).ToArray()), out _);
                        font.atlasPopulationMode = AtlasPopulationMode.Static;
                        font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { main };
                        var face = font.faceInfo;
                        face.scale = main.faceInfo.capLine / main.faceInfo.pointSize / (face.capLine / face.pointSize);
                        font.faceInfo = face;
                    }
                    Debug.Log($"[NaturalFont] {option.name}: {font.faceInfo.familyName} {font.faceInfo.styleName}, scale {font.faceInfo.scale:0.000}");
                }
                // To 블록 while Display is still the font the texts hold, so they are found again; then 자연어 in the option's.
                panel.SetMode(CodingMode.Block);
                field.SetValue(null, font);
                panel.SetMode(CodingMode.Natural);
                yield return Seconds(.8);
                var texts = panel.Program.Rect.GetComponentsInChildren<TMP_Text>().Where(t => t.isActiveAndEnabled && t.text.Length > 0).ToArray();
                Debug.Log($"[NaturalFont] {option.name}: {texts.Count(t => t.font == font)} of {texts.Length} code texts in it");
                yield return Shot("natural");
                string full = Path.Combine(folder, $"{shot:00}_natural.png");
                if (!File.Exists(full)) continue;
                File.Copy(full, Path.Combine(NaturalFontFolder, option.name + ".png"), true);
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
                File.WriteAllBytes(Path.Combine(NaturalFontFolder, option.name + " (코드 부분 1대1).png"), crop.EncodeToPNG());
                Object.DestroyImmediate(image); Object.DestroyImmediate(crop);
            }
            panel.SetMode(CodingMode.Block);
            field.SetValue(null, applied);
        }
    }
}
