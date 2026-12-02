using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // Play Mode check of the battle's pools and the loading screen, also in batchmode (with graphics: it takes pictures):
    // stage map → stage 1 → stage map → stage 2 as the player enters them, every frame of each change written down (the
    // cover's alpha, the loading screen shown or not, its animation frame, the frame's length), then real-time waves of
    // stage 2 and stage 3 with the enemies spawned counted against the view objects ever made for them.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.PoolCheck.Run -logFile pool.log -watchdog 15
    // Report: TestResults/Editor/poolcheck.txt (frames: poolcheck-frames.csv, pictures: TestResults/Editor/poolcheck/).
    // Fails (exit 1) on a logged error, a battle load that held the black over half a second before the
    // loading screen's first frame, or no view reused.
    [InitializeOnLoad]
    public static class PoolCheck
    {
        const string Key = "CodingGame.PoolCheck.", Folder = "TestResults/Editor/", Pictures = Folder + "poolcheck/";
        const double StepSeconds = 240;
        static readonly DefenseTestOptions Sandbox = new DefenseTestOptions { tutorial = false, tutorialInput = false };
        static int step; static double since; static int waves; static Probe probe;
        static readonly StringBuilder report = new StringBuilder();

        static PoolCheck() { if (SessionState.GetBool(Key + "on", false)) Hook(); }
        static void Hook() { Application.logMessageReceived += Record; EditorApplication.update += Tick; Next(1); }
        static void Next(int to) { step = to; since = EditorApplication.timeSinceStartup; }

        [MenuItem("Tools/Develop/풀·로딩 화면 검사")]
        public static void Run()
        {
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "PoolCheck");
            if (Directory.Exists(Pictures)) Directory.Delete(Pictures, true);
            Directory.CreateDirectory(Pictures);
            SessionState.SetBool(Key + "on", true);
            Hook(); // lost if the scripts reload on the way into Play Mode: the constructor hooks again
            DevTest.PlayStageMap();
        }
        static void Record(string message, string stack, LogType type)
        {
            if (stack.Contains("UnityEditor.Search.")) return; // the editor's own search index, at a batchmode start
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Note("ERROR " + message + "\n" + stack);
        }
        static void Note(string line) { report.AppendLine(line); Debug.Log("[PoolCheck] " + line); }
        static void Tick()
        {
            try { Advance(); }
            catch (System.Exception error) { Finish($"exception at step {step}: {error}"); }
        }

        static StageMap.StageMapController Map => StageMap.StageMapController.Current;
        static bool MapReady => Map && Map.Nodes != null && !Map.Quiet && Shown;
        static bool Shown => probe && !GameFlow.Loading && probe.Cover <= 0;
        static bool BattleReady => DevTest.Ready && Shown && SceneManager.GetActiveScene().name == GameFlow.DefenseScene;

        static void Advance()
        {
            if (EditorApplication.timeSinceStartup - since > StepSeconds) { Finish("timeout at step " + step); return; }
            if (!EditorApplication.isPlaying) return;
            if (!probe) { probe = new GameObject("PoolCheck probe").AddComponent<Probe>(); Object.DontDestroyOnLoad(probe.gameObject); }
            var battle = DevTest.Battle;
            switch (step)
            {
                case 1: // the stage map → stage 1
                    if (!MapReady) return;
                    probe.Mark("map to stage 1"); Map.Enter(Map.Nodes[0]); Next(2); break;
                case 2: // back to the map with stage 1 cleared: stage 2 opens
                    if (!BattleReady) return;
                    Entered("stage 1", battle);
                    StageMap.StageProgress.MarkClearedForPreview(1);
                    probe.Mark("stage 1 to map"); GameFlow.LoadScene(GameFlow.StageScene); Next(3); break;
                case 3:
                    if (!MapReady || Map.Nodes[1].State != StageMap.StageState.Available) return;
                    probe.Mark("map to stage 2"); Map.Enter(Map.Nodes[1]); Next(4); break;
                case 4:
                    if (!BattleReady) return;
                    Entered("stage 2", battle);
                    DevTest.SetOptions(Sandbox); probe.Watch(battle); waves = 0; Next(5); break;
                case 5: // stage 2's first waves in real time
                    if (!Fought(battle, "stage 2", 3)) return;
                    DevTest.PlayDefense(3, 3, true, Sandbox); probe.Watch(battle); waves = 0; Next(6); break;
                case 6: // 3-3 on: the reflector, the centipedes and the support monsters
                    if (!DevTest.Ready || battle.Simulation.Setup.Stage != 3) return;
                    if (!Fought(battle, "stage 3", 3)) return;
                    Finish(null); break;
            }
        }
        // A battle load as the player saw it, from the frames since the last mark.
        static void Entered(string name, DefenseBattle battle)
        {
            var loading = probe.Since.Where(f => f.loading).ToList();
            if (loading.Count == 0) { Note($"ERROR {name}: no loading screen"); return; }
            // The loading screen is switched on in the frame the cover turns black and drawn at that frame's end: the black
            // alone stayed on screen for as long as that frame took (the next frame's length).
            float black = loading[0].length;
            int moved = Enumerable.Range(1, loading.Count - 1).Count(i => loading[i].cell != loading[i - 1].cell);
            Note($"{name} entered: black alone before the loading screen {black * 1000:0} ms, loading screen {loading.Count} frames over " +
                $"{loading[loading.Count - 1].time - loading[0].time:0.00} s, its animation changed cell {moved} times, longest frame under it " +
                $"{loading.Skip(1).Max(f => f.length) * 1000:0} ms; {Counts(battle)}");
            if (black > .5f) Note($"ERROR {name}: the black alone stayed {black * 1000:0} ms before the loading screen");
        }
        // Plays waves as they come (the robots AutoDeploy places, 5x); true once `count` are over or the stage is.
        static bool Fought(DefenseBattle battle, string name, int count)
        {
            var sim = battle.Simulation;
            switch (sim.Phase)
            {
                case BattlePhase.Ready:
                    if (sim.Robots.Count == 0) DevTest.AutoDeploy();
                    battle.StartBattle();
                    if (sim.Phase != BattlePhase.Running) { Note($"ERROR {name}: wave {sim.WaveIndex + 1} did not start: {battle.StatusMessage}"); return true; }
                    while (battle.BattleSpeed < 5) battle.ToggleSpeed();
                    since = EditorApplication.timeSinceStartup;
                    return false;
                case BattlePhase.Reward:
                    Note($"{name} wave {sim.WaveIndex + 1} over: {Counts(battle)}");
                    battle.ContinueCampaign();
                    return ++waves >= count;
                case BattlePhase.Victory:
                case BattlePhase.Defeat:
                    Note($"{name} ended {sim.Phase} at wave {sim.WaveIndex + 1}: {Counts(battle)}");
                    return true;
            }
            return false;
        }
        static string Counts(DefenseBattle battle)
        {
            var found = GameObject.Find("RuntimeActors"); var root = found ? found.transform : probe.Actors;
            if (!root) return "no actors root";
            int views = 0, parked = 0, drops = 0, bursts = 0, effects = 0;
            foreach (Transform child in root)
            {
                if (child.GetComponent<DefenseActorView>()) { views++; if (!child.gameObject.activeSelf) parked++; }
                else if (child.name.StartsWith("BlockDrop")) drops++;
                else if (child.GetComponents<MonoBehaviour>().Any(m => m && m.GetType().Name == "DefenseBurst")) bursts++;
                else if (child.GetComponent<ParticleSystem>()) effects++;
            }
            return $"enemies spawned {probe.Enemies.Count}, enemy views ever made {probe.Views.Count}; under the actors now: views {views} ({parked} parked, robots included), " +
                $"drops {drops}, bursts {bursts}, hit effects {effects}";
        }

        static void Finish(string failure)
        {
            if (failure != null) Note("ERROR " + failure);
            if (probe)
            {
                if (failure == null && probe.Views.Count >= probe.Enemies.Count) Note($"ERROR no enemy view reused: {probe.Views.Count} made for {probe.Enemies.Count} enemies");
                File.WriteAllText(Folder + "poolcheck-frames.csv", probe.Csv());
            }
            string log = report.ToString();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "poolcheck.txt", log);
            SessionState.EraseBool(Key + "on"); EditorApplication.update -= Tick; Application.logMessageReceived -= Record;
            int code = log.Contains("ERROR ") ? 1 : 0;
            if (Application.isBatchMode) EditorApplication.Exit(code);
            else { EditorApplication.isPlaying = false; Debug.Log("[PoolCheck] " + (code == 0 ? "통과" : "실패") + " · " + Folder + "poolcheck.txt"); }
        }

        // Kept across the scene changes: writes each frame down, and takes a picture every .3 s while the screen is covered and every 3 s of a wave.
        sealed class Probe : MonoBehaviour
        {
            public struct Frame { public float time, length, cover; public bool loading; public int cell; public string scene, mark; public bool shot; }
            readonly List<Frame> frames = new List<Frame>();
            int markAt; string mark; float lastShot; int shots;
            UI.FadeView fade; GameObject loading; RawImage sheet;
            DefenseBattle watched;
            public readonly HashSet<int> Enemies = new HashSet<int>(), Views = new HashSet<int>();
            public Transform Actors { get; private set; }
            public float Cover => fade ? fade.Alpha : 0;
            public List<Frame> Since => frames.GetRange(markAt, frames.Count - markAt);
            public void Mark(string name) { mark = name; markAt = frames.Count; }
            // From here on: this battle's enemies and the views made for them.
            public void Watch(DefenseBattle battle) { watched = battle; Enemies.Clear(); Views.Clear(); }

            void Update()
            {
                var flow = GameObject.Find("GameFlow");
                if (!fade && flow) fade = flow.GetComponentInChildren<UI.FadeView>(true);
                if (!loading && flow) foreach (Transform child in flow.transform) if (child.name.StartsWith("LoadingScreen")) { loading = child.gameObject; sheet = child.GetComponentInChildren<RawImage>(true); }
                bool shown = loading && loading.activeInHierarchy;
                // The frame's length from the clock: unscaledDeltaTime leaves out the time a scene load held.
                float now = Time.realtimeSinceStartup;
                var frame = new Frame { time = now, length = frames.Count > 0 ? now - frames[frames.Count - 1].time : 0, cover = Cover, loading = shown,
                    cell = shown && sheet ? Mathf.RoundToInt(sheet.uvRect.x * 1000) * 1000 + Mathf.RoundToInt(sheet.uvRect.y * 1000) : -1,
                    scene = SceneManager.GetActiveScene().name, mark = mark };
                mark = null;
                bool fighting = watched && watched.Simulation != null && watched.Simulation.Phase == BattlePhase.Running;
                if ((frame.cover > 0 || shown) && frame.time - lastShot >= .3f || fighting && frame.time - lastShot >= 3) { lastShot = frame.time; frame.shot = true; StartCoroutine(Shoot(frames.Count)); }
                frames.Add(frame);
                if (!watched || watched.Simulation == null) return;
                foreach (var enemy in watched.Simulation.Enemies)
                {
                    if (!Enemies.Add(enemy.Id)) continue;
                    var view = watched.EnemyView(enemy.Id); // made this frame or the last: the battle's update may come after this one
                    if (view) { Views.Add(view.GetInstanceID()); Actors = view.transform.parent; } else Enemies.Remove(enemy.Id);
                }
            }
            IEnumerator Shoot(int index)
            {
                yield return new WaitForEndOfFrame();
                EditorCapture.SaveScreen($"{Pictures}{++shots:000}_frame{index}.png");
            }
            public string Csv()
            {
                var text = new StringBuilder("frame,time,ms,scene,cover,loading,cell,picture,mark\n");
                for (int i = 0; i < frames.Count; i++)
                {
                    var f = frames[i];
                    text.Append(i).Append(',').Append(f.time.ToString("0.000")).Append(',').Append((f.length * 1000).ToString("0.0")).Append(',').Append(f.scene).Append(',')
                        .Append(f.cover.ToString("0.00")).Append(',').Append(f.loading ? 1 : 0).Append(',').Append(f.cell).Append(',').Append(f.shot ? 1 : 0).Append(',').Append(f.mark).Append('\n');
                }
                return text.ToString();
            }
        }
    }
}
