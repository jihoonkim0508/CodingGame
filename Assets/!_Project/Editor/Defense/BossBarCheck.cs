using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // Play Mode check of the boss's plate (DefenseBossBar), also in batchmode (with graphics: it takes pictures): 1-5's boss
    // wave with no robots and no enemy walking, its minions struck down at 20x until the boss comes in. It fails unless the
    // plate is the BossBarUI module placed in Defense.unity (one prefab instance), its parts are wired in the Inspector, and
    // showing it (and a hit in the CellBreak and NumberFlight looks) makes no GameObject under it and draws no texture made
    // at run time. Pictures: the entrance's warning 1.2 s in, the plate once it is up.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.BossBarCheck.Run -logFile bossbar.log
    // Report: TestResults/Editor/bossbar-check.txt, pictures bossbar-check-warning.png and bossbar-check-bar.png.
    [InitializeOnLoad]
    public static class BossBarCheck
    {
        const string Key = "CodingGame.BossBarCheck.", Folder = "TestResults/Editor/", Prefab = "Assets/!_Project/UI/Modules/BossBarUI.prefab",
            DefenseScenePath = "Assets/!_Project/Scenes/Defense.unity";
        const double StepSeconds = 120;
        // The plate's parts the Inspector must hold.
        static readonly string[] Parts = { "battle", "goal", "holder", "root", "group", "track", "glow", "brackets", "rim", "flash", "fillImage", "chipImage",
            "sliceImage", "edgeImage", "shine", "portrait", "portraitGlow", "portraitRim", "icon", "hpText", "dropText", "stampText", "shardImages", "cellFlashes", "flyerTexts" };
        static int step, partsBefore = -1; static double since; static float enteredAt, waitUntil;
        static GameObject shooter;
        static readonly StringBuilder report = new StringBuilder();

        static BossBarCheck() { if (SessionState.GetBool(Key + "on", false)) Hook(); }
        static void Hook() { Application.logMessageReceived += Record; EditorApplication.update += Tick; Next(1); }
        static void Next(int to) { step = to; since = EditorApplication.timeSinceStartup; }

        [MenuItem("Tools/Develop/보스 체력바 모듈 검사")]
        public static void Run()
        {
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "BossBarCheck");
            Directory.CreateDirectory(Folder);
            SessionState.SetBool(Key + "on", true);
            // The game loads its scenes at run time, which keeps no prefab link: the placement is read from the scene file.
            string guid = AssetDatabase.AssetPathToGUID(Prefab), scene = File.ReadAllText(DefenseScenePath);
            SessionState.SetBool(Key + "placed", guid != "" && scene.Contains("m_SourcePrefab: {fileID: 100100000, guid: " + guid + ", type: 3}"));
            Hook(); // lost if the scripts reload on the way into Play Mode: the constructor hooks again
            var options = new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false, enemyMovement = false, drops = false };
            DevTest.PlayDefense(1, 5, false, options);
        }
        static void Record(string message, string stack, LogType type)
        {
            if (stack.Contains("UnityEditor.Search.")) return; // the editor's own search index, at a batchmode start
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Note("ERROR " + message + "\n" + stack);
        }
        static void Note(string line) { report.AppendLine(line); Debug.Log("[BossBarCheck] " + line); }
        static void Require(bool ok, string what) => Note((ok ? "PASS " : "FAIL ") + what);
        static void Tick()
        {
            try { Advance(); }
            catch (System.Exception error) { Finish($"exception at step {step}: {error}"); }
        }

        static void Advance()
        {
            if (EditorApplication.timeSinceStartup - since > StepSeconds) { Finish("timeout at step " + step); return; }
            if (!EditorApplication.isPlaying || shooter) return;
            var battle = DevTest.Battle; var sim = battle ? battle.Simulation : null;
            switch (step)
            {
                case 1: // ready: the plate before any boss, then the wave
                    if (!DevTest.Ready || GameFlow.Loading || sim.WaveIndex != 4) return;
                    var bars = Object.FindObjectsByType<DefenseBossBar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    partsBefore = bars.Sum(b => b.GetComponentsInChildren<Transform>(true).Length);
                    Note($"before the boss: {bars.Length} plate(s), {partsBefore} objects under them");
                    battle.StartBattle();
                    if (sim.Phase != BattlePhase.Running) { Finish("the wave did not start: " + battle.StatusMessage); return; }
                    DevTest.Speed(20); Next(2); break;
                case 2: // the minions struck down as they come, as a robot's blow would fell them, until the boss comes in
                    if (!battle.EditorBossEntered)
                    {
                        var fall = typeof(DefenseSimulation).GetMethod("Fall", BindingFlags.NonPublic | BindingFlags.Instance);
                        foreach (var minion in sim.Enemies.Where(e => e.Active && !e.Boss).ToArray()) fall.Invoke(sim, new object[] { minion, 0 });
                        return;
                    }
                    DevTest.Speed(1); enteredAt = GameClock.Now; Next(3); break;
                case 3: // the warning 1.2 s into the entrance
                    if (GameClock.Now - enteredAt < 1.2f) return;
                    Shoot("bossbar-check-warning.png"); Next(4); break;
                case 4: // the plate up, swept and shone
                    if (DefenseBossBar.UpFor < 1.6f) return;
                    Shoot("bossbar-check-bar.png"); Next(5); break;
                case 5:
                    CheckPlate("shown (Current)");
                    Hit(sim, BossHpLook.CellBreak); waitUntil = GameClock.Now + .4f; Next(6); break;
                case 6:
                    if (GameClock.Now < waitUntil) return;
                    CheckPlate("a CellBreak hit");
                    Hit(sim, BossHpLook.NumberFlight); waitUntil = GameClock.Now + .4f; Next(7); break;
                case 7:
                    if (GameClock.Now < waitUntil) return;
                    CheckPlate("a NumberFlight hit");
                    Finish(null); break;
            }
        }
        static void Shoot(string name) => shooter = EditorCapture.Screen(Folder + name, () => { Object.Destroy(shooter); shooter = null; });
        static void Hit(DefenseSimulation sim, BossHpLook look)
        {
            DefenseBossBar.Look = look;
            var boss = sim.Enemies.First(e => e.Active && e.Boss);
            typeof(DefenseSimulation).GetMethod("Hit", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(sim, new object[] { boss, boss.Spec.health * .12f, 0, false, null, null });
        }

        static void CheckPlate(string when)
        {
            var bars = Object.FindObjectsByType<DefenseBossBar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Require(bars.Length == 1, $"{when}: one plate ({bars.Length})");
            if (bars.Length == 0) return;
            var bar = bars[0];
            bool placed = SessionState.GetBool(Key + "placed", false);
            Require(placed && bar.gameObject.scene.name == GameFlow.DefenseScene && bar.name == "BossBarUI",
                $"{when}: the plate is the {Prefab} instance placed in {DefenseScenePath} (in the scene file: {placed}; at run time {bar.name} in {bar.gameObject.scene.name})");
            int parts = bar.GetComponentsInChildren<Transform>(true).Length;
            Require(partsBefore > 1 && parts == partsBefore, $"{when}: no objects made under the plate ({partsBefore} before the boss, {parts} now)");
            var made = new List<string>();
            foreach (var image in bar.GetComponentsInChildren<Image>(true)) if (image.sprite && !EditorUtility.IsPersistent(image.sprite)) made.Add(image.name + ":" + image.sprite.name);
            foreach (var raw in bar.GetComponentsInChildren<RawImage>(true)) if (raw.texture && !EditorUtility.IsPersistent(raw.texture)) made.Add(raw.name + ":" + raw.texture.name);
            Require(made.Count == 0, $"{when}: every picture on the plate is an asset ({made.Count} made at run time: {string.Join(", ", made.Distinct().Take(8))})");
            var so = new SerializedObject(bar);
            var unwired = new List<string>();
            foreach (var name in Parts)
            {
                var p = so.FindProperty(name);
                if (p == null) unwired.Add(name + " (not serialized)");
                else if (p.isArray) { if (p.arraySize == 0 || Enumerable.Range(0, p.arraySize).Any(i => !p.GetArrayElementAtIndex(i).objectReferenceValue)) unwired.Add(name + "[]"); }
                else if (!p.objectReferenceValue) unwired.Add(name);
            }
            Require(unwired.Count == 0, $"{when}: the plate's parts wired ({(unwired.Count == 0 ? "all " + Parts.Length : "missing: " + string.Join(", ", unwired))})");
        }

        static void Finish(string failure)
        {
            if (failure != null) Note("ERROR " + failure);
            DefenseBossBar.Look = BossHpLook.Current; // as the game starts
            DevTest.Speed(1);
            string log = report.ToString();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "bossbar-check.txt", log);
            SessionState.EraseBool(Key + "on"); EditorApplication.update -= Tick; Application.logMessageReceived -= Record;
            int code = log.Contains("ERROR ") || log.Contains("FAIL ") ? 1 : 0;
            Debug.Log("[BossBarCheck] " + (code == 0 ? "PASS" : "FAIL") + " · " + Folder + "bossbar-check.txt");
            if (Application.isBatchMode) EditorApplication.Exit(code);
            else EditorApplication.isPlaying = false;
        }
    }
}
