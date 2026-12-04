using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The wave table (WaveSetupTable) against the game as it is now, in Play mode, for every stage 1-4 wave: 캐싱 불러오기
    // (DefenseBattle.DeveloperLoadCache) builds it without a problem, its robots are the table's row (role, place, level, code
    // applied), and the wave runs from there (CLEAR, or LOST said); the wave jump (DeveloperJumpWave) stands the wave
    // before's row; every lesson line the F1 panel's Dialogue ID takes opens at that line, a line in mid-battle in a battle
    // under way. Writes TestResults/Editor/wave-table-check.log; a batchmode run exits 1 when any jump fails (a LOST wave is
    // only said: it is the balance, not the table).
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.WaveSetupCheck.Run -logFile check.log
    [InitializeOnLoad]
    public static class WaveSetupCheck
    {
        const string Running = "CodingGame.WaveSetupCheck", LogPath = "TestResults/Editor/wave-table-check.log";
        static bool failed;

        static WaveSetupCheck()
        {
            EditorApplication.update += Tick;
            // Quitting from inside Play mode crashed the Editor on the way out: quit once it is back in Edit mode (ScreenTour.Tick).
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Running + ".done", false)) return;
                SessionState.EraseBool(Running + ".done");
                if (Application.isBatchMode) { FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes"); EditorApplication.delayCall += () => EditorApplication.Exit(failed ? 1 : 0); }
            };
        }

        // The table's level-ups worked out again (WaveSetupTable.AddUpgrades) with the campaign's upgrade cost and level cap.
        [MenuItem("Tools/Develop/캐시 표 업그레이드 다시 계산")]
        public static void UpgradeFile()
        {
            var table = JsonUtility.FromJson<WaveSetupTable>(File.ReadAllText(WaveSetupTable.File));
            Upgrade(table);
            File.WriteAllText(WaveSetupTable.File, JsonUtility.ToJson(table, true));
            AssetDatabase.Refresh();
            Debug.Log("[캐시 표] 업그레이드: " + string.Join(", ", table.waves.Select(w => $"{w.id} {string.Join("/", w.robots.Select(r => r.level))} ({w.coins})")));
        }
        public static void Upgrade(WaveSetupTable table)
        {
            var campaign = AssetDatabase.LoadAssetAtPath<DefenseCampaignDefinition>("Assets/!_Project/Defense/Tutorial/Stage1/StageOneCampaign.asset");
            table.AddUpgrades(campaign.progression.upgradeCost, campaign.rules.maxLevel);
        }

        [MenuItem("Tools/Develop/캐시 표 검사")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START wave table check\n");
            SessionState.SetBool(Running, true);
            DevTest.PlayDefense(1, 1, false);
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || !DevTest.Ready || GameFlow.Loading) return;
            SessionState.SetBool(Running, false);
            var battle = DevTest.Battle;
            var table = DefenseBattle.LoadWaveTable();
            int jumps = 0, cleared = 0, lost = 0;
            var problems = new List<string>();
            void Fail(string what) { problems.Add(what); Log("FAIL " + what); }
            for (int stage = 1; stage <= DefenseBattle.PrototypeLastStage; stage++)
                for (int wave = 1; wave <= battle.EditorCampaign.stages[stage - 1].waves.Length; wave++)
                {
                    string id = stage + "-" + wave;
                    try
                    {
                        // 캐싱 불러오기 from a session at that wave.
                        battle.EditorStartSession(stage, wave, true, new DefenseTestOptions());
                        string note = battle.DeveloperLoadCache(); jumps++;
                        var sim = battle.Simulation;
                        if (note != id + " 캐시 불러옴") Fail($"{id} 캐싱 불러오기: {note}");
                        string differs = Differs(sim, table.Find(stage, wave));
                        if (differs != null) Fail($"{id} 캐싱 불러오기: {differs}");
                        // The wave run from there, the robots called again as the ideal play does.
                        sim.Start();
                        for (int tick = 0; tick < 60 * 900 && sim.Phase == BattlePhase.Running; tick++)
                        {
                            sim.Advance(DefenseSimulation.TickDuration);
                            foreach (var bot in sim.Robots.ToArray())
                                if (sim.CanInvoke(bot.Id) && sim.Enemies.Any(e => e.Active && System.Numerics.Vector2.Distance(e.Position, bot.Position) <= bot.Range)) sim.Invoke(bot.Id);
                        }
                        bool won = sim.Phase == BattlePhase.Reward || sim.Phase == BattlePhase.Victory;
                        if (won) cleared++; else lost++;
                        Log($"{id} {(won ? "CLEAR" : "LOST " + sim.Phase)} core={sim.BaseHealth} kills={sim.Kills} leaks={sim.Leaks} robots={sim.Robots.Count}");

                        // The wave jump: the wave before's row at the preparation.
                        note = battle.DeveloperJumpWave(id); jumps++;
                        sim = battle.Simulation;
                        if (note != null) Fail($"{id} 웨이브 이동: {note}");
                        if (sim.Setup.Stage != stage || sim.WaveIndex != wave - 1 || sim.Phase != BattlePhase.Ready) Fail($"{id} 웨이브 이동: {sim.Setup.Stage}-{sim.WaveIndex + 1} {sim.Phase}");
                        differs = Differs(sim, wave == 1 ? new WaveSetup() : table.Find(stage, wave - 1), false);
                        if (differs != null) Fail($"{id} 웨이브 이동: {differs}");

                        // Every lesson line of the wave.
                        foreach (var sequence in battle.Tutorial.Sequences.Where(q => q && q.enabled && q.stage == stage && q.wave == wave))
                            foreach (var step in sequence.steps)
                            {
                                string line = sequence.sequenceId + "." + step.stepId;
                                note = battle.DeveloperJump(line); jumps++;
                                if (note != null) { Fail($"{line}: {note}"); continue; }
                                sim = battle.Simulation;
                                var shown = battle.Tutorial.EditorStep;
                                bool waits = sim.Phase == BattlePhase.Ready; // a line of the preparation opens once the lesson begins (the next frame)
                                if (!waits && shown?.stepId != step.stepId) Fail($"{line}: at {shown?.stepId ?? "no line"} in {sim.Phase}");
                                else if (!waits) Log($"{line} {sim.Phase} t={sim.Time:0.0} enemies={sim.Enemies.Count(e => e.Active)}");
                            }
                    }
                    catch (System.Exception error) { Fail($"{id}: {error.GetType().Name}: {error.Message}"); }
                }
            failed = problems.Count > 0;
            Log((failed ? $"FAIL {problems.Count} problems" : "PASS") + $" · {jumps} jumps, waves {cleared} CLEAR / {lost} LOST");
            SessionState.SetBool(Running + ".done", true);
            EditorApplication.isPlaying = false;
        }

        // How the session's robots differ from the row (role, place, level, code), or null; coins too when ready.
        static string Differs(DefenseSimulation sim, WaveSetup row, bool ready = true)
        {
            if (row == null) return "표에 없음";
            string Robot(string role, float x, float y, int level, string code) =>
                System.FormattableString.Invariant($"{role}@{x:0.00},{y:0.00} L{level} {(string.IsNullOrWhiteSpace(code) ? "-" : PythonTreeCompiler.Print(PythonTreeParser.Parse(code)).Trim())}");
            var want = (row.robots ?? new WaveRobot[0]).Select(r => Robot(r.role, r.x, r.y, r.level, r.code)).ToArray();
            var have = sim.Robots.Select(r => Robot(r.Spec.role.ToString(), r.Position.X, r.Position.Y, r.Level,
                r.Program == null ? null : PythonTreeCompiler.PrintProgram(r.Program.Name, r.Program.CopyBlocks()))).ToArray();
            if (!have.SequenceEqual(want)) return $"로봇 {string.Join(" / ", have)} ≠ 표 {string.Join(" / ", want)}";
            if (ready && sim.Coins != row.coins) return $"코인 {sim.Coins} ≠ 표 {row.coins}";
            if (ready && (row.board ?? "").Trim() != DefenseTeamBoard.Text(sim.Board.Blocks).Trim()) return $"라이브러리 '{sim.Board.Source}' ≠ 표 '{row.board}'";
            return null;
        }

        static void Log(string line)
        {
            File.AppendAllText(LogPath, line + "\n");
            if (line.StartsWith("FAIL")) Debug.LogError("[WaveTable] " + line); else Debug.Log("[WaveTable] " + line);
        }
    }
}
