using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CodingGame.BlockCoding;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // Optimization check (2026-12-04): what a frame allocates on the screens a player sits on, and the fixes that keep it down.
    // 4-3 with every block (robots AutoDeploy places, the team board on): a robot selected in the Ready phase, the code editor
    // open, a wave running; then 1-1's lesson at B01 (dimmed, a target); then the stage map. 240 frames each after 30.
    // Also: completion rows reused while typing, no mesh left behind by a robot placed and recalled ten times, the stage map's
    // camera given the opaque copy its text glitch reads. TestResults/Editor/optimize-check.txt, with graphics (exits 0 or 1):
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.OptimizeCheck.Run -logFile optimize.log
    [InitializeOnLoad]
    public static class OptimizeCheck
    {
        const string Key = "OptimizeCheck.On", LogPath = "TestResults/Editor/optimize-check.txt";
        const int Warmup = 30, Measured = 240;
        // Median GC bytes the game's PlayerLoop may allocate a frame, by screen. Before the 2026-12-04 work: 3164, 6538, 4724,
        // 9668, 11600; after: 528, 2260, 1472, 840, 656. The battle keeps the simulation's own ticks (AllocCheck).
        static readonly Dictionary<string, long> Budget = new Dictionary<string, long>
        {
            ["준비·로봇 선택·라이브러리"] = 1024, ["코드 편집기 열림"] = 3072, ["전투 중"] = 2048, ["튜토리얼 1-1 B01"] = 1536, ["스테이지 맵"] = 1536,
        };
        static OptimizeCheck() { EditorApplication.update += Tick; }

        [MenuItem("Tools/Develop/최적화 검사")]
        public static void Run()
        {
            SessionState.SetBool(Key, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "OptimizeCheck");
            DevTest.PlayDefense(4, 3, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
        }
        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            if (!Object.FindFirstObjectByType<Recorder>()) new GameObject("OptimizeCheck").AddComponent<Recorder>();
        }
        static void End(bool pass)
        {
            SessionState.SetBool(Key, false);
            if (!Application.isBatchMode) { EditorApplication.isPlaying = false; return; }
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes");
                EditorApplication.delayCall += () => EditorApplication.Exit(pass ? 0 : 1);
            };
            EditorApplication.isPlaying = false;
        }

        [DefaultExecutionOrder(int.MaxValue)]
        sealed class Recorder : MonoBehaviour
        {
            static readonly string[] Markers = { "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "PostLateUpdate.PlayerUpdateCanvases" };
            readonly List<ProfilerRecorder> marks = new List<ProfilerRecorder>();
            ProfilerRecorder gc;
            readonly StringBuilder report = new StringBuilder();
            bool pass = true;
            IEnumerator<object> steps;
            // The screen being measured: its frames' GC bytes and marker ms.
            string measuring; int frame; readonly List<long> bytes = new List<long>(), all = new List<long>(); readonly List<float[]> ms = new List<float[]>();

            void Start()
            {
                DontDestroyOnLoad(gameObject);
                gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                var handles = new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(handles);
                foreach (var name in Markers)
                {
                    var h = handles.FirstOrDefault(x => ProfilerRecorderHandle.GetDescription(x).Name == name);
                    if (!h.Valid) throw new Exception("마커 없음: " + name);
                    var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default); r.Start(); marks.Add(r);
                }
                ProfilerDriver.profileEditor = false; ProfilerDriver.enabled = true;
                report.AppendLine($"OptimizeCheck · {SystemInfo.graphicsDeviceType} · 화면 {Screen.width}x{Screen.height} · 배치모드 {Application.isBatchMode}");
                report.AppendLine("화면별 프레임당 값: 중앙값 / p95 (게임 GC: PlayerLoop의 할당, 이 검사기 제외 · 마커 ms)");
                steps = Steps();
            }
            void Update()
            {
                try
                {
                    if (measuring != null) { Sample(); return; }
                    if (!steps.MoveNext()) Finish();
                }
                catch (Exception error) { Fail("예외: " + error); Finish(); }
            }
            void Fail(string line) { pass = false; report.AppendLine("FAIL " + line); }
            void Note(string line) => report.AppendLine(line);
            object Measure(string name) { measuring = name; frame = 0; bytes.Clear(); all.Clear(); ms.Clear(); return null; }

            void Sample()
            {
                if (++frame <= Warmup) return;
                bytes.Add(ProfileTree.PlayerLoopAlloc(ProfilerDriver.lastFrameIndex, "Recorder.Update")); all.Add(gc.LastValue);
                ms.Add(marks.Select(m => m.LastValue / 1e6f).ToArray());
                if (frame < Warmup + Measured) return;
                long median = Pick(bytes, .5f), p95 = Pick(bytes, .95f);
                var line = $"{measuring}: 게임 GC {median} / {p95} B (에디터 포함 {Pick(all, .5f)} / {Pick(all, .95f)})";
                for (int i = 0; i < Markers.Length; i++) line += $" · {Markers[i].Split('.').Last()} {Pick(ms.Select(m => m[i]).ToList(), .5f):0.00} / {Pick(ms.Select(m => m[i]).ToList(), .95f):0.00}";
                Note(line);
                if (ProfilerDriver.lastFrameIndex > 0) ProfileTree.AppendAllocs(report, ProfilerDriver.lastFrameIndex - 1, "Recorder.Update");
                if (Budget.TryGetValue(measuring, out long budget) && median > budget) Fail($"{measuring}: 프레임당 GC 중앙값 {median}B > 예산 {budget}B");
                measuring = null;
            }
            static T Pick<T>(List<T> values, float at) { var v = values.OrderBy(x => x).ToList(); return v.Count == 0 ? default : v[Math.Min(v.Count - 1, (int)(v.Count * at))]; }

            IEnumerator<object> Steps()
            {
                var battle = DevTest.Battle; var sim = battle.Simulation;
                battle.EditorGrantAll();
                DevTest.AutoDeploy();
                sim.ApplyBoard(DefenseTeamBoard.Parse("def helper():\n    shoot(get_nearest_enemy())\n"));
                battle.SelectRobot(sim.Robots[0].Id);
                Note($"4-3 준비 단계 · 로봇 {sim.Robots.Count}");
                yield return Measure("준비·로봇 선택·라이브러리");

                // Robots placed and recalled leave no meshes behind (their health bars made one each). The first round makes what is shared.
                int meshes = 0;
                for (int i = 0; i <= 10; i++)
                {
                    int definition = Enumerable.Range(0, battle.RobotDefinitions.Count).First(d => battle.DefinitionRole(d) == RobotRole.Ranged);
                    var spot = FreeSpot(sim, battle.RobotDefinition(definition).stats);
                    if (!battle.PlaceRobot(definition, new Vector3(spot.X, 0, spot.Y))) { Fail("로봇 배치 실패"); break; }
                    yield return null;
                    int placed = sim.Robots.Last().Id;
                    battle.RobotView(placed).ShowHealth(50, 100, Quaternion.identity); // a damaged robot's bar
                    yield return null;
                    battle.SelectRobot(placed); battle.RemoveSelected();
                    yield return null; yield return null;
                    if (i == 0) meshes = RuntimeMeshes();
                }
                int left = RuntimeMeshes() - meshes;
                Note($"로봇 배치·회수 10번 뒤 남은 런타임 메시 {left}");
                if (left > 2) Fail($"로봇 배치·회수 10번 뒤 런타임 메시가 {left}개 늘어남");

                var editor = battle.CodeEditor; var panel = editor.Panel;
                editor.Open(sim.Robots[0].Id);
                if (!editor.IsOpen) throw new Exception("코드 편집기가 열리지 않음");
                panel.SetMode(CodingMode.Block);
                yield return Measure("코드 편집기 열림");

                // Completion rows: one set reused while typing and moving through the list.
                panel.SetMode(CodingMode.Python); yield return null;
                var box = (RectTransform)typeof(CommandCodingPanel).GetField("completionBox", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(panel);
                var seen = new HashSet<int>(); int most = 0;
                void Rows() { int shown = 0; foreach (Transform row in box) if (row.gameObject.activeSelf) { seen.Add(row.GetInstanceID()); shown++; } most = Math.Max(most, shown); }
                string head = "def robot_" + sim.Robots[0].Id + "():\n    e = ";
                foreach (var typed in new[] { "g", "ge", "get", "get_", "s", "sh" }) { panel.TypePython(head + typed); Rows(); }
                panel.TypePython(head + "get");
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 20; i++) { panel.MoveCompletion(1); Rows(); }
                Note($"자동완성: 보인 행 최대 {most}, 쓰인 행 오브젝트 {seen.Count} · 목록 이동 1회 GC {(GC.GetAllocatedBytesForCurrentThread() - before) / 20}B");
                if (most == 0) Fail("자동완성 목록이 열리지 않음");
                else if (seen.Count > most) Fail($"자동완성 행을 다시 만듦: 보인 행 최대 {most}, 만든 행 {seen.Count}");
                panel.CloseCompletion(); editor.Close(false);
                yield return null;

                battle.StartBattle();
                if (sim.Phase != BattlePhase.Running) throw new Exception("웨이브가 시작되지 않음: " + battle.StatusMessage);
                yield return Measure("전투 중");

                // A new simulation builds the map's steam and dust again (DefenseBattleFx.BuildMap): their materials go with the old ones.
                GameObject Motes() => GameObject.Find("Dust motes");
                int afterTwo = 0, afterFour = 0;
                for (int i = 1; i <= 4; i++)
                {
                    var old = Motes();
                    DevTest.PlayDefense(4, 3, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
                    for (int f = 0; f < 900 && (!Motes() || Motes() == old); f++) yield return null;
                    yield return null; yield return null;
                    if (i == 2) afterTwo = RuntimeMaterials(); else if (i == 4) afterFour = RuntimeMaterials();
                }
                Note($"시뮬레이션 다시 시작 4번 · 런타임 머티리얼 2번째 뒤 {afterTwo}, 4번째 뒤 {afterFour}");
                if (afterFour > afterTwo) Fail($"시뮬레이션 다시 시작 뒤 런타임 머티리얼이 {afterFour - afterTwo}개 늘어남 (맵의 김·먼지 머티리얼이 남음)");

                DevTest.PlayDefense(1, 1, true, false);
                while (!(DevTest.Ready && DevTest.Battle && DevTest.Battle.Stage == 1 && DevTest.Battle.Tutorial && DevTest.Battle.Tutorial.EditorSynced && DevTest.Battle.Tutorial.EditorStep != null)) yield return null;
                DevTest.JumpTutorial(1, 6);
                for (int i = 0; i < 10; i++) yield return null;
                var step = DevTest.Battle.Tutorial.EditorStep;
                if (step == null || step.stepId != "B01") throw new Exception("1-1 B01로 이동하지 못함: " + step?.stepId);
                yield return Measure("튜토리얼 1-1 B01");

                GameFlow.LoadScene(GameFlow.StageScene);
                StageMap.StageMapController Map() => StageMap.StageMapController.Current;
                while (!(Map() && Map().Nodes != null && !Map().Quiet && !GameFlow.Loading)) yield return null;
                // The stage map's text glitch reads the scene colour (the battle's distortion hits do too: the asset keeps it on).
                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var camera = Camera.main;
                if (!camera || !camera.GetUniversalAdditionalCameraData().requiresColorTexture && !(asset && asset.supportsCameraOpaqueTexture))
                    Fail("스테이지 맵 카메라에 Opaque Texture가 없음 (글리치가 화면을 못 읽음)");
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)); EditorCapture.SaveScreen("TestResults/Editor/optimize-stagemap.png");
                yield return Measure("스테이지 맵");
            }

            static int RuntimeMaterials() => Resources.FindObjectsOfTypeAll<Material>().Count(m => !EditorUtility.IsPersistent(m));
            // Meshes made at runtime (no asset behind them) that are still alive.
            static int RuntimeMeshes() => Resources.FindObjectsOfTypeAll<Mesh>().Count(m => !EditorUtility.IsPersistent(m));
            static System.Numerics.Vector2 FreeSpot(DefenseSimulation sim, RobotSpec spec)
            {
                for (float x = sim.Setup.Min.X + 1; x < sim.Setup.Max.X - 1; x++)
                    for (float y = sim.Setup.Min.Y + 1; y < sim.Setup.Max.Y - 1; y++)
                        if (sim.PlacementError(spec, new System.Numerics.Vector2(x, y)) == null) return new System.Numerics.Vector2(x, y);
                throw new Exception("배치할 자리가 없음");
            }

            void Finish()
            {
                enabled = false;
                report.AppendLine(pass ? "PASS" : "FAIL");
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                File.WriteAllText(LogPath, report.ToString());
                Debug.Log("[OptimizeCheck] " + (pass ? "PASS" : "FAIL") + " " + LogPath + "\n" + report);
                gc.Dispose(); foreach (var m in marks) m.Dispose();
                ProfilerDriver.enabled = false;
                End(pass);
            }
        }
    }
}
