using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // Leak and frame-cost soak (2026-12-05, 'a tester's laptop runs 2-1 at 17 fps'): plays a stage for minutes with graphics and every
    // 5 seconds writes the live object counts (GameObjects, runtime Meshes / Materials / Textures, particle systems, line renderers,
    // TMP texts, canvases, the managed heap) and the frame's cost (main / render thread, GC, batches, set-pass calls, triangles);
    // each minute the names of what is alive, so a steady grower can be named by diffing two of them. TestResults/Editor/perf-soak-*.txt.
    //   PERF_MODE=lesson  stage 2's lessons as a player takes them (BeginnerLessonChecks); ends with the stage won, or PERF_SECONDS
    //   PERF_MODE=plain   PERF_STAGE / PERF_WAVE (default 2 / 1), the wave fought over and over with AutoDeploy, tutorial off, PERF_SECONDS (300)
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.PerfSoak.Run -logFile perf.log
    [InitializeOnLoad]
    public static class PerfSoak
    {
        const string Key = "PerfSoak.On", TimingKey = "PerfSoak.Timing";
        static PerfSoak() { EditorApplication.update += Tick; }
        static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;
        static string Mode { get { var m = Environment.GetEnvironmentVariable("PERF_MODE"); return m == "lesson" ? m : "plain"; } }
        static string Tag => Mode != "plain" ? Mode : $"plain-{Env("PERF_STAGE", 2)}-{Env("PERF_WAVE", 1)}";
        static string LogPath => $"TestResults/Editor/perf-soak-{Tag}.txt";

        public static void Run()
        {
            SessionState.SetBool(TimingKey, PlayerSettings.enableFrameTimingStats);
            PlayerSettings.enableFrameTimingStats = true;
            SessionState.SetBool(Key, true);
            Directory.CreateDirectory("TestResults/Editor");
            File.WriteAllText(LogPath, $"PerfSoak {Tag} · {DateTime.Now:s}\n");
            File.Delete(LogPath.Replace("perf-soak-", "perf-soak-hist-"));
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "PerfSoak");
            if (Mode == "lesson") BeginnerLessonChecks.RunStageTwo();
            else DevTest.PlayDefense(Env("PERF_STAGE", 2), Env("PERF_WAVE", 1), true, new DefenseTestOptions { tutorial = false, tutorialInput = false });
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || !DevTest.Ready) return;
            if (!Object.FindFirstObjectByType<Recorder>()) new GameObject("PerfSoak").AddComponent<Recorder>();
        }

        static void End()
        {
            SessionState.SetBool(Key, false);
            PlayerSettings.enableFrameTimingStats = SessionState.GetBool(TimingKey, false);
            if (!Application.isBatchMode) { EditorApplication.isPlaying = false; return; }
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes");
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            };
            EditorApplication.isPlaying = false;
        }

        [DefaultExecutionOrder(int.MaxValue)]
        sealed class Recorder : MonoBehaviour
        {
            const float Window = 5, HistEvery = 60;
            static readonly string[] Wanted = { "Main Thread", "Render Thread", "GC Allocated In Frame", "Batches Count", "SetPass Calls Count", "Triangles Count",
                "Draw Calls Count", "Shadow Casters Count", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate",
                "PostLateUpdate.PlayerUpdateCanvases", "PlayerLoop" };
            readonly List<(string name, bool time, ProfilerRecorder rec, List<double> values)> recs = new List<(string, bool, ProfilerRecorder, List<double>)>();
            readonly List<float> dts = new List<float>(), gpus = new List<float>(); readonly List<long> loopGc = new List<long>();
            readonly FrameTiming[] timing = new FrameTiming[1];
            float start, windowStart, nextHist, phaseSince; int frame, restarts, trees;
            double lastCpu; bool done;

            void Start()
            {
                DontDestroyOnLoad(gameObject);
                var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles);
                var note = new StringBuilder("markers:");
                foreach (var name in Wanted)
                {
                    var h = handles.FirstOrDefault(x => ProfilerRecorderHandle.GetDescription(x).Name == name);
                    if (!h.Valid) { note.Append(" [missing " + name + "]"); continue; }
                    var d = ProfilerRecorderHandle.GetDescription(h);
                    var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default); r.Start();
                    recs.Add((name, d.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds, r, new List<double>()));
                    note.Append($" {name}({d.Category.Name})");
                }
                ProfilerDriver.profileEditor = false; ProfilerDriver.enabled = true;
                start = windowStart = Time.realtimeSinceStartup; nextHist = 15;
                Log($"{SystemInfo.graphicsDeviceType} · {SystemInfo.graphicsDeviceName} · {Screen.width}x{Screen.height} · batch {Application.isBatchMode} · vSync {QualitySettings.vSyncCount} · target {Application.targetFrameRate}");
                Log(note.ToString());
            }

            static void Log(string line) => File.AppendAllText(LogPath, line + "\n");

            void Update()
            {
                if (done) return;
                try
                {
                    var battle = DevTest.Battle; var sim = battle ? battle.Simulation : null;
                    if (sim == null) return;
                    float t = Time.realtimeSinceStartup - start;
                    frame++;
                    dts.Add(Time.unscaledDeltaTime * 1000);
                    foreach (var r in recs) r.values.Add(r.rec.LastValue);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) gpus.Add((float)timing[0].gpuFrameTime);
                    if (frame % 10 == 0 && ProfilerDriver.lastFrameIndex > 0) loopGc.Add(ProfileTree.PlayerLoopAlloc(ProfilerDriver.lastFrameIndex - 1, "Recorder.Update"));
                    if (Time.realtimeSinceStartup - windowStart >= Window) Flush(battle, sim, t);
                    if (t >= nextHist) { nextHist += HistEvery; Histogram(t); }
                    if (Mode == "plain") Drive(battle, sim, t);
                    int seconds = Env("PERF_SECONDS", Mode == "plain" ? 300 : 0);
                    if (seconds > 0 && t > seconds) Finish(t);
                }
                catch (Exception error) { Log("EXCEPTION " + error); Finish(-1); }
            }

            // The wave fought over and over: ready, AutoDeploy, start, and once it ends the same wave again (the session restarts in place).
            void Drive(DefenseBattle battle, DefenseSimulation sim, float t)
            {
                switch (sim.Phase)
                {
                    case BattlePhase.Ready:
                        if (t - phaseSince < 2) return;
                        phaseSince = t;
                        try { DevTest.AutoDeploy(); } catch (Exception e) { Log("AutoDeploy: " + e.Message); }
                        BeginnerLessonChecks.Loops(sim);
                        battle.StartBattle();
                        break;
                    case BattlePhase.Paused: sim.TogglePause(); break;
                    case BattlePhase.Reward: case BattlePhase.Victory: case BattlePhase.Defeat:
                        if (t - phaseSince < 3) return;
                        phaseSince = t; restarts++; Log($"RESTART {restarts} after {sim.Phase}");
                        DevTest.PlayDefense(Env("PERF_STAGE", 2), Env("PERF_WAVE", 1), true, new DefenseTestOptions { tutorial = false, tutorialInput = false });
                        break;
                }
            }

            static float Pick(List<float> values, float at) { if (values.Count == 0) return 0; var v = values.OrderBy(x => x).ToList(); return v[Math.Min(v.Count - 1, (int)(v.Count * at))]; }
            static double Pick(List<double> values, float at) { if (values.Count == 0) return 0; var v = values.OrderBy(x => x).ToList(); return v[Math.Min(v.Count - 1, (int)(v.Count * at))]; }
            static long Pick(List<long> values, float at) { if (values.Count == 0) return 0; var v = values.OrderBy(x => x).ToList(); return v[Math.Min(v.Count - 1, (int)(v.Count * at))]; }

            void Flush(DefenseBattle battle, DefenseSimulation sim, float t)
            {
                float span = Time.realtimeSinceStartup - windowStart; windowStart = Time.realtimeSinceStartup;
                int enemies = sim.Enemies.Count(e => e.Active);
                var sb = new StringBuilder();
                sb.Append($"[t={t,6:0} {sim.Setup.Stage}-{sim.WaveIndex + 1} {sim.Phase} step={(battle.Tutorial ? battle.Tutorial.EditorStep?.stepId : null)} enemies={enemies} robots={sim.Robots.Count}] ");
                sb.Append($"frames={dts.Count} fps={dts.Count / span:0.0} dt={Pick(dts, .5f):0.0}/{Pick(dts, .95f):0.0}ms");
                if (gpus.Count > 0) sb.Append($" gpu={Pick(gpus, .5f):0.0}/{Pick(gpus, .95f):0.0}ms");
                foreach (var r in recs) sb.Append(r.time ? $" | {r.name} {Pick(r.values, .5f) / 1e6:0.00}/{Pick(r.values, .95f) / 1e6:0.00}ms" : $" | {r.name} {Pick(r.values, .5f):0}/{Pick(r.values, .95f):0}");
                sb.Append($" | gameGC {Pick(loopGc, .5f)}/{Pick(loopGc, .95f)}B");
                Log(sb.ToString());
                Log("  COUNTS " + Counts(out _));
                var slow = recs.Where(r => r.name == "Main Thread").Any(r => Pick(r.values, .5f) > 20e6); // a heavy window of any phase (the tutorial's editor steps)
                if (trees < 6 && (slow || sim.Phase == BattlePhase.Running && enemies >= 4 && t > 20 + trees * 40) && ProfilerDriver.lastFrameIndex > 0)
                {
                    trees++; var tree = new StringBuilder();
                    using (var raw = ProfilerDriver.GetRawFrameDataView(ProfilerDriver.lastFrameIndex - 1, 0)) ProfileTree.Append(tree, ProfilerDriver.lastFrameIndex - 1, raw.frameTimeMs, $" · t={t:0} enemies {enemies}", .3f);
                    Log(tree.ToString());
                }
                dts.Clear(); gpus.Clear(); loopGc.Clear(); foreach (var r in recs) r.values.Clear();
            }

            static string Strip(string name)
            {
                name = name.Replace("(Clone)", "").Trim();
                int i = name.LastIndexOf(" (", StringComparison.Ordinal);
                return i > 0 && name.EndsWith(")") ? name.Substring(0, i) : name;
            }

            // One line of live counts. "run" ones are made at runtime (no asset behind them).
            static string Counts(out Dictionary<string, Dictionary<string, int>> names)
            {
                var byKind = names = new Dictionary<string, Dictionary<string, int>>();
                void Add(string kind, string name) { if (!byKind.TryGetValue(kind, out var d)) byKind[kind] = d = new Dictionary<string, int>(); name = Strip(name); d.TryGetValue(name, out int n); d[name] = n + 1; }
                var gos = Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g.scene.IsValid()).ToArray();
                foreach (var g in gos) Add("GameObject", g.name);
                var meshes = Resources.FindObjectsOfTypeAll<Mesh>().Where(m => !EditorUtility.IsPersistent(m)).ToArray();
                foreach (var m in meshes) Add("Mesh", m.name);
                var mats = Resources.FindObjectsOfTypeAll<Material>().Where(m => !EditorUtility.IsPersistent(m)).ToArray();
                foreach (var m in mats) Add("Material", m.name);
                var texes = Resources.FindObjectsOfTypeAll<Texture>().Where(x => !EditorUtility.IsPersistent(x)).ToArray();
                foreach (var x in texes) Add("Texture", x.GetType().Name + ":" + x.name);
                var ps = Resources.FindObjectsOfTypeAll<ParticleSystem>().Where(p => p.gameObject.scene.IsValid()).ToArray();
                var tmp = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.gameObject.scene.IsValid()).ToArray();
                int lines = Resources.FindObjectsOfTypeAll<LineRenderer>().Count(x => x.gameObject.scene.IsValid());
                int renderers = Resources.FindObjectsOfTypeAll<Renderer>().Count(x => x.gameObject.scene.IsValid());
                int canvases = Resources.FindObjectsOfTypeAll<Canvas>().Count(x => x.gameObject.scene.IsValid());
                int all = Resources.FindObjectsOfTypeAll<Object>().Length;
                return $"objects={all} go={gos.Length} goActive={gos.Count(g => g.activeInHierarchy)} renderers={renderers} meshRun={meshes.Length} matRun={mats.Length} texRun={texes.Length} " +
                    $"ps={ps.Length} psActive={ps.Count(p => p.gameObject.activeInHierarchy)} psAlive={ps.Count(p => p.IsAlive())} line={lines} tmp={tmp.Length} canvas={canvases} " +
                    $"managed={GC.GetTotalMemory(false) / 1024}KB monoUsed={Profiler.GetMonoUsedSizeLong() / 1024}KB monoHeap={Profiler.GetMonoHeapSizeLong() / 1024}KB " +
                    $"unity={Profiler.GetTotalAllocatedMemoryLong() / 1048576}MB gfx={Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576}MB";
            }

            void Histogram(float t)
            {
                Counts(out var names);
                var sb = new StringBuilder();
                foreach (var kind in names) foreach (var n in kind.Value) sb.Append($"HIST {t:0} {kind.Key}\t{n.Key}\t{n.Value}\n");
                // The graphics memory's biggest holders: every loaded texture by its size in memory.
                var all = Resources.FindObjectsOfTypeAll<Texture>();
                long total = all.Sum(x => Profiler.GetRuntimeMemorySizeLong(x));
                sb.Append($"TEXTOTAL {t:0}\t{all.Length}\t{total / 1048576}MB\n");
                foreach (var x in all.OrderByDescending(x => Profiler.GetRuntimeMemorySizeLong(x)).Take(25))
                    sb.Append($"TEXTOP {t:0}\t{x.GetType().Name} {x.name} {x.width}x{x.height}{(EditorUtility.IsPersistent(x) ? " " + AssetDatabase.GetAssetPath(x) : " (runtime)")}\t{Profiler.GetRuntimeMemorySizeLong(x) / 1048576}MB\n");
                File.AppendAllText(LogPath.Replace("perf-soak-", "perf-soak-hist-"), sb.ToString());
            }

            void Finish(float t)
            {
                done = true; enabled = false;
                Histogram(t);
                Log("END " + t.ToString("0") + "s restarts " + restarts);
                foreach (var r in recs) r.rec.Dispose();
                ProfilerDriver.enabled = false;
                End();
            }
        }
    }
}
