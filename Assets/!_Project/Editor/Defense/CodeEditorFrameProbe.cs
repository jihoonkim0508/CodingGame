using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CodingGame.BlockCoding;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // The code editor's frame cost (play feedback: the frame rate stutters once the code editor is open). Stage 4 in its Ready
    // phase with the robots on their 4-3 lesson codes and 4-3's code (11 lines, three deep) in the editor, 300 frames in each
    // state: the editor closed, open and idle, a block dragged over the code with the pointer moving, and held still. Per
    // state the main thread's markers, the GC alloc, and how many times a frame worked out the snap preview and rebuilt the
    // program's layout; one profiler frame's call tree each. Fails when a drag frame works out the preview or rebuilds the
    // program more than once. TestResults/Editor/code-editor-frames.txt. Batchmode measures the CPU only (no GPU frame):
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.CodeEditorFrameProbe.Run   (exits 0 or 1)
    [InitializeOnLoad]
    public static class CodeEditorFrameProbe
    {
        const string Key = "CodeEditorFrameProbe.On", LogPath = "TestResults/Editor/code-editor-frames.txt";
        const int Warmup = 30, Measured = 300;
        static CodeEditorFrameProbe() { EditorApplication.update += Tick; }

        [MenuItem("Tools/Develop/Measure Code Editor Frames")]
        public static void Run()
        {
            SessionState.SetBool(Key, true);
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "CodeEditorFrames");
            DevTest.PlayDefense(4, 3, false, new DefenseTestOptions { tutorial = false, tutorialInput = false, deploymentLimit = false, inventoryLimit = false, unlockAll = true });
        }
        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            if (!UnityEngine.Object.FindFirstObjectByType<Recorder>()) new GameObject("CodeEditorFrameProbe").AddComponent<Recorder>();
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

        // Counts the layout rebuilds that reach the program (forced ones and the canvas's own pass), by frame.
        sealed class RebuildCount : MonoBehaviour, ILayoutController
        {
            public readonly Dictionary<int, int> frames = new Dictionary<int, int>();
            public void SetLayoutHorizontal() { frames.TryGetValue(Time.frameCount, out int n); frames[Time.frameCount] = n + 1; }
            public void SetLayoutVertical() { }
        }

        [DefaultExecutionOrder(int.MaxValue)]
        sealed class Recorder : MonoBehaviour
        {
            enum State { Closed, OpenIdle, DragMoving, DragStill, Done }
            static readonly string[] StateNames = { "편집기 닫힘 (전투 화면만)", "편집기 열림, 가만히", "블록 드래그, 포인터 이동", "블록 드래그, 포인터 정지" };
            static readonly string[] Wanted = { "PlayerLoop", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate",
                "PostLateUpdate.PlayerUpdateCanvases", "Layout", "Canvas.BuildBatch", "RenderPlayModeViewCameras", "Inl_Forward+ Setup", "GC.Collect" };
            sealed class Frame { public State state; public float[] marks; public long gcBytes, gcCount; public int previews, rebuilds; public double dragMs; }
            readonly List<(string name, ProfilerRecorder rec)> recs = new List<(string, ProfilerRecorder)>();
            ProfilerRecorder gcBytes, gcCount;
            readonly List<Frame> frames = new List<Frame>();
            readonly StringBuilder trees = new StringBuilder(), notes = new StringBuilder();
            DefenseBattle battle; DefenseSimulation sim; DefenseCodeEditor editor; CommandCodingPanel panel; RebuildCount rebuilds;
            GraphicRaycaster raycaster; PointerEventData drag; Vector2 top, bottom;
            State state = State.Closed; int stateFrame = -1, lastPreviews;
            Frame current;

            void Start()
            {
                DontDestroyOnLoad(gameObject);
                battle = DevTest.Battle; sim = battle.Simulation; editor = battle.CodeEditor; panel = editor.Panel;
                battle.EditorGrantAll();
                var plan = LessonCodes.At(4, 2);
                var placed = new Dictionary<RobotRole, int>();
                foreach (var role in new[] { RobotRole.Ranged, RobotRole.Ranged, RobotRole.Ranged, RobotRole.Melee, RobotRole.Tank })
                {
                    int id = Place(role);
                    placed.TryGetValue(role, out int n); placed[role] = n + 1;
                    string code = plan.For(role, n);
                    if (code != null) sim.ApplyProgram(id, "robot_" + id, PythonTreeParser.Parse(code).ToArray());
                }
                raycaster = panel.GetComponentInParent<GraphicRaycaster>(true);
                var handles = new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(handles);
                foreach (var name in Wanted)
                {
                    var h = handles.FirstOrDefault(x => ProfilerRecorderHandle.GetDescription(x).Name == name);
                    if (!h.Valid) { notes.AppendLine("마커 없음: " + name); continue; }
                    var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default);
                    if (!r.IsRunning) r.Start();
                    recs.Add((name, r));
                }
                gcBytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                gcCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count");
                ProfilerDriver.ClearAllFrames(); ProfilerDriver.profileEditor = false; ProfilerDriver.enabled = true;
                notes.AppendLine($"{SystemInfo.graphicsDeviceType} · 화면 {Screen.width}x{Screen.height} · 배치모드 {Application.isBatchMode} · 스테이지 4-3 준비 단계 · 로봇 {sim.Robots.Count}");
            }
            int Place(RobotRole role)
            {
                int definition = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == role);
                var spec = battle.RobotDefinition(definition).stats;
                for (float x = sim.Setup.Min.X + 1; x < sim.Setup.Max.X - 1; x++)
                    for (float y = sim.Setup.Min.Y + 1; y < sim.Setup.Max.Y - 1; y++)
                        if (sim.PlacementError(spec, new Point(x, y)) == null && battle.PlaceRobot(definition, new Vector3(x, 0, y))) return sim.Robots.Last().Id;
                throw new Exception("no legal placement for " + role);
            }

            void Update()
            {
                try { Step(); }
                catch (Exception error)
                {
                    state = State.Done;
                    Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                    File.WriteAllText(LogPath, "FAIL " + error + "\n" + notes);
                    Debug.LogError("[CodeEditorFrameProbe] " + error);
                    End(false);
                }
            }
            void Step()
            {
                // The markers' last values are the frame before's.
                if (current != null)
                {
                    current.marks = recs.Select(r => r.rec.LastValue / 1e6f).ToArray();
                    current.gcBytes = gcBytes.LastValue; current.gcCount = gcCount.LastValue;
                    if (rebuilds) rebuilds.frames.TryGetValue(Time.frameCount - 1, out current.rebuilds);
                    // The call trees of a state's first two frames over 16 ms (the profiler's newest frame is the one just ended).
                    if (recs.Count > 0 && current.marks[0] > 16 && frames.Count(f => f.state == state && f.marks[0] > 16) < 2)
                    {
                        int last = ProfilerDriver.lastFrameIndex;
                        if (last >= 0) ProfileTree.Append(trees, last, current.marks[0], " · 느린 프레임 · " + StateNames[(int)state], .5f);
                    }
                    frames.Add(current); current = null;
                }
                if (state == State.Done) return;
                if (++stateFrame == Warmup + Measured) { Next(); if (state == State.Done) { Write(); return; } }
                if (stateFrame >= Warmup) current = new Frame { state = state };
                if (state == State.DragMoving)
                {
                    // Up and down over the code, one sweep in 120 frames, as OnDrag does each frame the pointer moves.
                    float t = Mathf.PingPong(stateFrame / 60f, 1);
                    drag.position = Vector2.Lerp(top, bottom, t);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    panel.MoveDrag(drag);
                    if (current != null) current.dragMs = watch.Elapsed.TotalMilliseconds;
                }
            }
            void LateUpdate()
            {
                if (!panel) return;
                int previews = panel.EditorPreviewCount;
                if (current != null) current.previews = previews - lastPreviews;
                lastPreviews = previews;
            }
            void Next()
            {
                Tree();
                stateFrame = 0;
                switch (state)
                {
                    case State.Closed:
                        state = State.OpenIdle;
                        editor.Open(sim.Robots[0].Id);
                        if (!editor.IsOpen) throw new Exception("the editor did not open");
                        panel.SetMode(CodingMode.Block);
                        // With two of the player's function cards beside the robot's (2026-12-02).
                        panel.LoadProgram("robot_1", PythonTreeParser.Parse(LessonCodes.Code42).Concat(
                            PythonTreeParser.Parse("def robot_1():\n\ndef func_1():\n    slash()\n\ndef func_2():\n    slash()\n    slash()\n")).ToArray());
                        if (panel.Program.Functions().Count() != 2) throw new Exception("the two function cards did not load");
                        rebuilds = panel.Program.gameObject.AddComponent<RebuildCount>();
                        // What one layout of the whole program costs (each preview pass used to force two).
                        LayoutRebuilder.ForceRebuildLayoutImmediate(panel.Program.Rect);
                        long bytes = GC.GetAllocatedBytesForCurrentThread();
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        for (int i = 0; i < 20; i++) LayoutRebuilder.ForceRebuildLayoutImmediate(panel.Program.Rect);
                        notes.AppendLine("편집기 코드: 4-2 (" + panel.Program.AllBlocks().Count() + "블록, 줄 " + LessonCodes.Code42.Split('\n').Length + ") · 프로그램 레이아웃 1회 " +
                            $"{watch.Elapsed.TotalMilliseconds / 20:0.00}ms, GC {(GC.GetAllocatedBytesForCurrentThread() - bytes) / 20}B");
                        break;
                    case State.OpenIdle:
                        state = State.DragMoving;
                        var program = panel.Program.Rect;
                        var c = new Vector3[4]; program.GetWorldCorners(c);
                        var chain = panel.Program.StartChain();
                        var last = chain[chain.Count - 1].Rect; var lc = new Vector3[4]; last.GetWorldCorners(lc);
                        var cam = raycaster.eventCamera;
                        // From over the first line to the bottom of the last, 90 px in from the code's left edge.
                        var first = new Vector3[4]; chain[0].Rect.GetWorldCorners(first);
                        top = RectTransformUtility.WorldToScreenPoint(cam, first[1]) + new Vector2(90, -10);
                        bottom = RectTransformUtility.WorldToScreenPoint(cam, lc[0]) + new Vector2(90, -10);
                        var shot = panel.Palette.First(p => p.view.BaseKind == BlockKind.Shot);
                        panel.ShowCategory(shot.category);
                        var block = shot.view.Rect; var bc = new Vector3[4]; block.GetWorldCorners(bc);
                        var press = RectTransformUtility.WorldToScreenPoint(cam, bc[1]) + new Vector2(12, -12);
                        drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = press, pressPosition = press,
                            pointerPressRaycast = new RaycastResult { module = raycaster } };
                        panel.BeginDrag(shot.view, drag);
                        if (panel.Dragged != shot.view) throw new Exception("the drag did not start");
                        break;
                    case State.DragMoving:
                        state = State.DragStill;
                        // Held in the middle of the code (inside the loops), where the room is open.
                        drag.position = Vector2.Lerp(top, bottom, .55f);
                        panel.MoveDrag(drag);
                        break;
                    case State.DragStill:
                        state = State.Done;
                        panel.EndDrag(); editor.Close(false);
                        break;
                }
            }
            // The last finished profiler frame's call tree, samples of 0.2 ms or more.
            void Tree()
            {
                int last = ProfilerDriver.lastFrameIndex - 1;
                if (last < ProfilerDriver.firstFrameIndex || last < 0) { trees.AppendLine("=== " + StateNames[(int)state] + ": 프로파일러 프레임 없음"); return; }
                float ms;
                using (var raw = ProfilerDriver.GetRawFrameDataView(last, 0)) ms = raw.valid ? raw.frameTimeMs : -1;
                ProfileTree.Append(trees, last, ms, " · " + StateNames[(int)state], .2f);
            }

            static string Stat(IEnumerable<float> values)
            {
                var v = values.OrderBy(x => x).ToArray();
                if (v.Length == 0) return "-";
                return $"{v[v.Length / 2]:0.00} / {v[Math.Min(v.Length - 1, (int)(v.Length * .95))]:0.00} / {v[v.Length - 1]:0.00}";
            }
            void Write()
            {
                var s = new StringBuilder();
                bool pass = true;
                s.AppendLine("CodeEditorFrameProbe · 값: 중앙값 / p95 / 최대 (ms, 메인 스레드 CPU)");
                s.Append(notes);
                for (int i = 0; i < StateNames.Length; i++)
                {
                    var set = frames.Where(f => f.state == (State)i && f.marks != null).ToList();
                    s.AppendLine($"--- {StateNames[i]} · 프레임 {set.Count}");
                    for (int m = 0; m < recs.Count; m++) s.AppendLine($"  {recs[m].name}: {Stat(set.Select(f => f.marks[m]))}");
                    s.AppendLine($"  GC 할당 바이트/프레임: {Stat(set.Select(f => (float)f.gcBytes))} · 횟수/프레임: {Stat(set.Select(f => (float)f.gcCount))}");
                    s.AppendLine($"  미리보기 계산/프레임: 평균 {(set.Count > 0 ? set.Average(f => f.previews) : 0):0.00} 최대 {(set.Count > 0 ? set.Max(f => f.previews) : 0)}" +
                        $" · 프로그램 레이아웃 재계산/프레임: 평균 {(set.Count > 0 ? set.Average(f => f.rebuilds) : 0):0.00} 최대 {(set.Count > 0 ? set.Max(f => f.rebuilds) : 0)}");
                    if ((State)i == State.DragMoving) s.AppendLine($"  MoveDrag(OnDrag) ms: {Stat(set.Select(f => (float)f.dragMs))}");
                    if (recs.Count > 0 && recs[0].name == "PlayerLoop" && set.Count > 0)
                    {
                        s.AppendLine($"  PlayerLoop 16.7ms 넘음 {set.Count(f => f.marks[0] > 16.7f)} · 33ms 넘음 {set.Count(f => f.marks[0] > 33)}");
                        foreach (var f in set.OrderByDescending(f => f.marks[0]).Take(3))
                            s.AppendLine("    느린 프레임: " + string.Join(" ", recs.Select((r, k) => $"{r.name}={f.marks[k]:0.00}")) + $" GC={f.gcBytes}B 미리보기={f.previews} 재계산={f.rebuilds}");
                    }
                    if ((State)i >= State.DragMoving && set.Any(f => f.previews > 1 || f.rebuilds > 1))
                    { pass = false; s.AppendLine("  FAIL: 한 프레임에 미리보기를 두 번 이상 계산하거나 프로그램을 두 번 이상 재계산함"); }
                }
                s.AppendLine(pass ? "PASS 드래그 중 미리보기·프로그램 재계산은 프레임당 최대 1회" : "FAIL 드래그 중 프레임당 2회 이상");
                s.AppendLine().Append(trees);
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                File.WriteAllText(LogPath, s.ToString());
                Debug.Log("[CodeEditorFrameProbe] " + (pass ? "PASS" : "FAIL") + " " + LogPath);
                foreach (var r in recs) r.rec.Dispose();
                gcBytes.Dispose(); gcCount.Dispose();
                ProfilerDriver.enabled = false;
                End(pass);
            }
        }
    }
}
