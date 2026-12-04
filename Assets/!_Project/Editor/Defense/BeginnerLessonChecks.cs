using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // Integration check: uses the live editor, inventory, tutorial predicates and battle entry points.
    // Native pointer/keyboard interaction is checked separately; this is not a replacement for that check.
    [InitializeOnLoad]
    public static class BeginnerLessonChecks
    {
        const string Running = "CodingGame.BeginnerLessons.Check", LogPath = "TestResults/Editor/beginner-lessons.log";
        const string BodyPreview = "CodingGame.BeginnerLessons.BodyPreview";
        static double bodyReadyAt;
        static string last;
        static double since, next;
        static bool practiced, practicedFour, practicedFive, bossVisualSeen, gapPressed, controlsTried;
        static double tankFrom = -1, tankTo = -1, rushFrom = -1;
        static int coreAtThirdWave, killsAtThirdWave, leaksAtThirdWave, killsAtFifthWave;
        // The boss pause check: 1 paused, 2 aura sampled, then held and resumed (0 again).
        static int pauseStage; static float[] pausedMotes; static float pausedClock;
        static BeginnerLessonChecks()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Running, false)) End("INTERRUPTED: left Play mode");
                // 전체 제작: the next stage of the queue starts once the editor is out of Play mode again.
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetString(RecordNext, "") is string next && next != "")
                { SessionState.EraseString(RecordNext); EditorApplication.delayCall += () => RecordFrom(next); }
                // Play resets the session's progress (StageProgress): the experience the run is for goes back in before the lesson begins.
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Running, false))
                    StageMap.StageProgress.SetExperience(SessionState.GetInt(Level, 0), SessionState.GetBool(LevelBlock, false));
            };
        }

        // LESSON_LEVEL=3, 1b, 0b ...: the run plays the lessons cut down for that coding experience (the title's question; b:
        // 블록코딩 해봤어요). 3 (튜토리얼 필요 없어요) turns the lessons off, so every wave is set up and fought as a free wave.
        const string Level = "CodingGame.BeginnerLessons.Level", LevelBlock = "CodingGame.BeginnerLessons.LevelBlock";
        static void ReadLevel()
        {
            string level = Environment.GetEnvironmentVariable("LESSON_LEVEL");
            if (string.IsNullOrEmpty(level)) level = "0";
            SessionState.SetInt(Level, level[0] - '0'); SessionState.SetBool(LevelBlock, level.EndsWith("b"));
            if (level != "0") File.AppendAllText(LogPath, "EXPERIENCE " + level + "\n");
        }
        static string shownWait; static int shownFrom;
        static bool Expert => SessionState.GetInt(Level, 0) >= 3;
        // A level-3 run's session is a developer one (DevTest: its options win, as over a cleared stage's replay), so it starts
        // with the lessons off; the game's own setup (DefenseBattle.MakeSetup, the title's choice) is checked to turn them off.
        static bool experienceChecked;

        public static void PreviewCondition()
        {
            SessionState.SetBool(Running, false);
            if (!EditorApplication.isPlaying) TutorialSequenceBuilder.ApplyFirstThree();
            DevTest.JumpTutorial(3, 0);
        }

        public static void PreviewAttackSlot()
        {
            SessionState.SetBool(Running, false);
            SessionState.SetBool(BodyPreview, true);
            bodyReadyAt = 0;
            DevTest.JumpTutorial(3, 0);
        }


        public static void Run()
        {
            TutorialSequenceBuilder.ApplyFirstThree();
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START beginner lessons integration check\n");
            last = null; practiced = false; coreAtThirdWave = -1; next = 0;
            SessionState.SetBool(Running, true);
            SessionState.SetBool("CodingGame.BeginnerLessons.AllFive", false);
            DevTest.PlayDefense(1, 1, true, false);
        }

        public static void RunConditionOnly()
        {
            TutorialSequenceBuilder.ApplyFirstThree();
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START beginner lesson 1-3 integration check\n");
            last = null; practiced = false; coreAtThirdWave = -1; next = 0;
            SessionState.SetBool(Running, true);
            SessionState.SetBool("CodingGame.BeginnerLessons.AllFive", false);
            DevTest.PlayDefense(1, 3, true, true);
        }

        [MenuItem("Tools/Develop/Verify Beginner Lessons 1-1 to 1-5")]
        public static void RunAllFive()
        {
            TutorialSequenceBuilder.ApplyAllFive();
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START beginner lessons 1-1 to 1-5 integration check\n");
            last = null; practiced = practicedFour = practicedFive = bossVisualSeen = false;
            coreAtThirdWave = -1; next = 0;
            SessionState.SetBool(Running, true);
            SessionState.SetBool("CodingGame.BeginnerLessons.AllFive", true);
            ReadLevel(); experienceChecked = false;
            DevTest.PlayDefense(1, 1, !Expert, false);
        }

        // Stages 2 to 4 (5 / 7 / 7 / 10 waves since 2026-12-01): every lesson's guided steps as a player takes them, every free
        // wave with the code the lessons taught so far (LessonCodes) on every robot in stock; ends with the stage won.
        [MenuItem("Tools/Develop/Verify Stage 2 Lessons 2-1 to 2-7")]
        public static void RunStageTwo() => RunStage(2);
        [MenuItem("Tools/Develop/Verify Stage 3 Lessons 3-1 to 3-4")]
        public static void RunStageThree() => RunStage(3);
        // The same stage with every wave fought on the code of the wave before it (the lesson's steps are still taken, then
        // its answer is put aside): what ignoring a lesson costs, to hold against the taught run's CLEAR lines (balance).
        const string Naive = "CodingGame.BeginnerLessons.Naive";
        public static void RunStageTwoNaive() { RunStage(2); SessionState.SetBool(Naive, true); }
        public static void RunStageThreeNaive() { RunStage(3); SessionState.SetBool(Naive, true); }
        [MenuItem("Tools/Develop/Verify Stage 4 Lessons 4-1 to 4-5")]
        public static void RunStageFour() => RunStage(4);
        public static void RunStageFourNaive() { RunStage(4); SessionState.SetBool(Naive, true); }
        // One wave on the code before it, the waves before it as taught (NAIVE_AT=S-W, e.g. 3-5): a later lesson's cost
        // without the earlier lessons' leaks (BalanceCheck's "code before" column).
        const string NaiveAt = "CodingGame.BeginnerLessons.NaiveAt";
        public static void RunNaiveAt()
        {
            var at = Environment.GetEnvironmentVariable("NAIVE_AT").Split('-');
            RunStage(int.Parse(at[0])); SessionState.SetInt(NaiveAt, int.Parse(at[0]) * 100 + int.Parse(at[1]));
        }
        static void RunStage(int stage)
        {
            SessionState.SetBool(Naive, false); SessionState.SetInt(NaiveAt, 0);
            TutorialSequenceBuilder.ApplyAllFive();
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, $"START stage {stage} lessons {stage}-1 to {stage}-{LessonCodes.Waves(stage)} integration check\n");
            last = null; practiced = practicedFour = practicedFive = bossVisualSeen = false;
            coreAtThirdWave = -1; next = 0;
            SessionState.SetBool(Running, true);
            SessionState.SetBool("CodingGame.BeginnerLessons.AllFive", false);
            ReadLevel(); experienceChecked = false;
            DevTest.PlayDefense(stage, 1, !Expert, true);
        }

        public static void RunLastTwo()
        {
            TutorialSequenceBuilder.ApplyAllFive();
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "START beginner lessons 1-4 and 1-5 integration check\n");
            last = null; practiced = practicedFour = practicedFive = bossVisualSeen = false;
            next = 0;
            SessionState.SetBool(Running, true);
            SessionState.SetBool("CodingGame.BeginnerLessons.AllFive", true);
            DevTest.JumpTutorial(4, 0);
        }

        // The wave table the developer jumps build from (WaveSetupTable, Resources/Dev/WaveSetups.json) is seeded from this
        // ideal play: the level-0 lesson run as a player takes it, each wave's 전투 시작 (the battle's checkpoint: robots,
        // code, board, coins) taken and, once the run passes, written over that stage's rows (a run that fails writes
        // nothing). After that the table is plain data; redo it only to start over from the lessons. WaveSetupCheck checks it.
        const string Record = "CodingGame.BeginnerLessons.Record", RecordNext = "CodingGame.BeginnerLessons.RecordNext";
        static readonly Action[] StageRuns = { RunAllFive, RunStageTwo, RunStageThree, RunStageFour };
        static readonly System.Collections.Generic.Dictionary<string, WaveSetup> recorded = new System.Collections.Generic.Dictionary<string, WaveSetup>();
        public static void RecordStage1Cache() => RecordFrom("1");
        public static void RecordStage2Cache() => RecordFrom("2");
        public static void RecordStage3Cache() => RecordFrom("3");
        public static void RecordStage4Cache() => RecordFrom("4");
        [MenuItem("Tools/Develop/캐시 표 다시 만들기 (1 → 4스테이지)")]
        public static void RecordAllCaches() => RecordFrom("1234");
        // queue: the stages to record, one after the other in this editor (batchmode too); a failed run ends the queue.
        public static void RecordFrom(string queue)
        {
            string level = Environment.GetEnvironmentVariable("LESSON_LEVEL");
            if (!string.IsNullOrEmpty(level) && level != "0") throw new InvalidOperationException("The cache is the ideal play: LESSON_LEVEL must be 0 or unset, not " + level);
            StageRuns[queue[0] - '1']();
            SessionState.SetBool(Record, true); recorded.Clear();
            SessionState.SetString(RecordNext, queue.Substring(1)); // taken up when this run ends (End)
        }

        static void Log(string value) => File.AppendAllText(LogPath, value + "\n");
        // A passed run's rows replace their stages' rows; a failed run keeps every wave start it reached (rows are taken at 전투 시작).
        static string WriteTable(bool passed)
        {
            int Stage(WaveSetup row) => int.Parse(row.id.Split('-')[0]);
            int Wave(WaveSetup row) => int.Parse(row.id.Split('-')[1]);
            var table = File.Exists(WaveSetupTable.File) ? JsonUtility.FromJson<WaveSetupTable>(File.ReadAllText(WaveSetupTable.File)) : new WaveSetupTable();
            var stages = recorded.Values.Select(Stage).Distinct().ToArray();
            table.waves = table.waves.Where(row => passed ? !stages.Contains(Stage(row)) : !recorded.ContainsKey(row.id)).Concat(recorded.Values).OrderBy(Stage).ThenBy(Wave).ToArray();
            WaveSetupCheck.Upgrade(table);
            File.WriteAllText(WaveSetupTable.File, JsonUtility.ToJson(table, true));
            AssetDatabase.Refresh();
            return string.Join(", ", recorded.Keys.OrderBy(k => k));
        }
        // What each tank did this wave: enemies its shield stopped, times its guard broke, where it stands.
        static string Tanks(DefenseSimulation sim) => string.Concat(sim.Robots.Where(r => r.Spec.role == RobotRole.Tank)
            .Select(t => $" tank held={t.HeldThisWave} knocked={t.KnockedThisWave} at={t.Position.X:0.0},{t.Position.Y:0.0}"));
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
        static CommandDropZone Slot(DefenseCodeEditor editor, string key) => (CommandDropZone)typeof(DefenseCodeEditor)
            .GetMethod("TutorialSlot", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(editor, new object[] { key });
        static void Select(CommandCodingPanel panel, CommandDropZone slot) => typeof(CommandCodingPanel)
            .GetMethod("Select", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel, new object[] { slot, -1 });
        static void Add(CommandCodingPanel panel, BlockKind kind) => panel.AddFromPalette(kind == BlockKind.Variable
            ? panel.VariableTemplate : panel.Palette.First(p => p.view.BaseKind == kind).view);

        static void Tick()
        {
            if (SessionState.GetBool(BodyPreview, false) && EditorApplication.isPlaying && DevTest.Ready &&
                DevTest.Sim.WaveIndex == 2 && DevTest.Battle.Tutorial.EditorSynced && DevTest.Battle.Tutorial.EditorStep != null)
            {
                // DevTest's asynchronous jump and the director may finish on adjacent editor ticks.
                if (bodyReadyAt == 0) { bodyReadyAt = EditorApplication.timeSinceStartup + 1; return; }
                if (EditorApplication.timeSinceStartup < bodyReadyAt) return;
                SessionState.SetBool(BodyPreview, false);
                var battle = DevTest.Battle; var director = battle.Tutorial;
                var sequence = director.Sequences.Single(s => s.sequenceId == "1-3");
                director.EditorStop();
                battle.SelectRobot(TutorialWatcher.TeachingRobot(DevTest.Sim).Id); battle.DevelopSelected();
                battle.CodeEditor.Panel.LoadProgram("condition_example", PythonTreeParser.Parse(
                    "while True:\n    enemy = get_nearest_enemy()\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n        pass"));
                director.EditorRun(sequence, Array.FindIndex(sequence.steps, s => s.stepId == "E01"));
            }
            if (!SessionState.GetBool(Running, false)) return;
            try { Advance(); }
            catch (Exception error) { End("FAIL " + error); }
        }
        static void End(string result)
        {
            Log(result); SessionState.SetBool(Running, false); Time.timeScale = 1; SessionState.EraseInt(Level); SessionState.EraseBool(LevelBlock);
            bool recorded = SessionState.GetBool(Record, false);
            string next = SessionState.GetString(RecordNext, ""); SessionState.EraseString(RecordNext);
            if (recorded)
            {
                SessionState.SetBool(Record, false);
                if (BeginnerLessonChecks.recorded.Count > 0) Log("WAVE TABLE " + WriteTable(result.StartsWith("PASS")));
            }
            if (result.StartsWith("FAIL")) Debug.LogError(result); else Debug.Log(result);
            if (recorded && result.StartsWith("PASS") && next != "") // the next stage, from Edit mode (EnteredEditMode above)
            { SessionState.SetString(RecordNext, next); EditorApplication.isPlaying = false; return; }
            // A batchmode run (a worktree without the open editor) ends with the result.
            if (Application.isBatchMode) EditorApplication.Exit(result.StartsWith("PASS") ? 0 : 1); // INTERRUPTED is not a pass
        }

        static void Advance()
        {
            if (!EditorApplication.isPlaying || !DevTest.Ready) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < next) return;
            next = now + .4;
            var battle = DevTest.Battle; var sim = DevTest.Sim; var director = battle.Tutorial;
            if (!director.EditorSynced && sim.Options.tutorial) return; // lessons off: the director never takes the session
            Require(!Expert || !sim.Options.tutorial && !director.IsActive, "튜토리얼 필요 없어요: a lesson came up at " + battle.Stage + "-" + (sim.WaveIndex + 1));
            if (Expert && !experienceChecked)
            {
                experienceChecked = true;
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var campaign = typeof(DefenseBattle).GetField("campaign", hidden).GetValue(battle);
                var setup = (BattleSetup)typeof(DefenseBattle).GetMethod("MakeSetup", hidden).Invoke(battle, new[] { campaign, (object)battle.Stage });
                Require(StageMap.StageProgress.Experience == 3 && !setup.TestOptions.tutorial, "튜토리얼 필요 없어요: the game's setup keeps the lessons on (experience " + StageMap.StageProgress.Experience + ")");
                File.AppendAllText(LogPath, "EXPERIENCE 3: the game's setup has the lessons off\n");
            }
            if (SessionState.GetBool(Record, false) && sim.Checkpoint != null) recorded[sim.Checkpoint.Stage + "-" + (sim.Checkpoint.Wave + 1)] = WaveSetup.From(sim.Checkpoint);
            if (sim.Phase == BattlePhase.Running && !director.DialogueView.IsVisible)
                foreach (var robot in sim.Robots.ToArray())
                    if (robot.Program != null && !robot.Program.Running &&
                        sim.Enemies.Any(e => e.Active && System.Numerics.Vector2.Distance(e.Position, robot.Position) <= robot.Range))
                        battle.PlayRobot(robot.Id);
            bool allFive = SessionState.GetBool("CodingGame.BeginnerLessons.AllFive", false);
            if (battle.Stage >= 2 || Expert)
            {
                if (sim.Phase == BattlePhase.Victory)
                {
                    if (battle.Stage < DefenseBattle.PrototypeLastStage) Require(sim.CanAdvanceStage && !battle.PrototypeEnded, "Stage " + battle.Stage + " won but the next stage does not come");
                    End($"PASS {battle.Stage}-1 to {battle.Stage}-{sim.Setup.Waves.Length} completed: every lesson's steps, every free wave with the taught code, the boss; kills={sim.Kills} leaks={sim.Leaks} core={sim.BaseHealth}"); return;
                }
                if (sim.Phase == BattlePhase.Defeat) { End($"FAIL stage {battle.Stage} wave {sim.WaveIndex + 1} lost; kills={sim.Kills} leaks={sim.Leaks}"); return; }
                // A wave whose lesson does not claim its reward: the checker does.
                if (sim.Phase == BattlePhase.Reward && !director.IsActive)
                {
                    Log($"CLEAR wave={battle.Stage}-{sim.WaveIndex + 1} core={sim.BaseHealth} kills={sim.Kills} leaks={sim.Leaks}" + Tanks(sim));
                    battle.ClaimRewards(); return;
                }
                // Free time (a wave without a lesson, or a lesson waiting for the wave's end): every robot in stock placed
                // and coded, then the battle.
                if (sim.Phase == BattlePhase.Ready && (!director.IsActive || director.EditorStep?.trigger == TutorialSignals.WaveCleared))
                {
                    if (Expert)
                    {
                        var deck = UnityEngine.Object.FindFirstObjectByType<DeckView>();
                        Require(deck, "The level-3 deployment UI is missing");
                        var start = Field<Button>(deck, "start");
                        Require(start && start.isActiveAndEnabled && start.IsInteractable(), "The level-3 start button is unavailable");
                    }
                    FreeSetup(battle); StartWave(battle); return;
                }
            }
            if (!allFive && battle.Stage == 1 && sim.WaveIndex >= 3) { End("PASS waves 1-1, 1-2, 1-3 completed; reached 1-4 without changing it"); return; }
            if (allFive && sim.Phase == BattlePhase.Victory)
            {
                Require(bossVisualSeen && Field<bool>(battle, "bossCameraRestored"), "Boss entrance or camera return was not completed");
                End("PASS waves 1-1 to 1-5 completed, minions defeated before animated boss entrance"); return;
            }
            if (allFive && sim.WaveIndex == 4 && sim.Phase == BattlePhase.Running && !bossVisualSeen)
            {
                var boss = sim.Enemies.FirstOrDefault(e => e.Boss);
                if (boss != null)
                {
                    var views = Field<System.Collections.Generic.Dictionary<int, DefenseActorView>>(battle, "enemyViews");
                    if (views.TryGetValue(boss.Id, out var enemyView) && enemyView.GetComponent<DefenseBossAura>() is DefenseBossAura shown && shown &&
                        shown.Grown) // landed at full size (its entrance drops it in, 2026-12-03)
                    {
                        Require(sim.Kills >= killsAtFifthWave + 3 && sim.Enemies.All(enemy => enemy.Boss),
                            "Boss appeared before every minion died");
                        Require(enemyView.GetComponent<DefenseBossAura>() && enemyView.transform.localScale.x > 1.5f &&
                            enemyView.GetComponentInChildren<ParticleSystem>().isPlaying &&
                            enemyView.GetComponentInChildren<Light>().intensity > 1 && Field<bool>(battle, "bossEntranceStarted"),
                            "Boss must use the basic enemy model with visible enlarged aura");
                        CaptureBoss(battle, "TestResults/Editor/boss-entrance.png");
                        bossVisualSeen = true;
                        sim.TogglePause(); pauseStage = 1; return;
                    }
                }
            }
            // Paused, the boss aura's motes, flicker and grow-in stand still on the battle clock and the core shows its normal
            // look; sampled a tick after the pause (the views take the pace on their next frame), checked a tick later.
            if (pauseStage > 0)
            {
                var aura = Field<System.Collections.Generic.Dictionary<int, DefenseActorView>>(battle, "enemyViews").Values
                    .Select(v => v.GetComponent<DefenseBossAura>()).First(a => a); var motes = aura.GetComponentsInChildren<ParticleSystem>();
                Require(sim.Phase == BattlePhase.Paused, "The pause check's battle is not paused");
                if (pauseStage == 1) { pausedMotes = motes.Select(p => p.time).ToArray(); pausedClock = Field<float>(aura, "clock"); pauseStage = 2; return; }
                Require(motes.All(p => p.main.simulationSpeed == 0) && motes.Select(p => p.time).SequenceEqual(pausedMotes) &&
                    Field<float>(aura, "clock") == pausedClock, "Boss aura kept playing while paused");
                var glitch = Field<DefenseCoreGlitch>(battle, "coreGlitch");
                Require(!glitch || Field<Material[][]>(glitch, "shown") != Field<Material[][]>(glitch, "hitLook"), "Core hit glitch shown while paused");
                CaptureBoss(battle, "TestResults/Editor/boss-paused.png");
                Log("PAUSE boss aura held: motes t=" + string.Join(",", pausedMotes.Select(t => t.ToString("0.000"))) + " clock=" + pausedClock.ToString("0.000"));
                sim.TogglePause(); pauseStage = 0; return;
            }
            var step = director.EditorStep;
            if (step == null) return;
            string key = (battle.Stage > 1 ? battle.Stage + ":" : "") + (sim.WaveIndex + 1) + "/" + step.stepId;
            if (key != last)
            {
                last = key; since = now;
                if (key == "1/A01")
                {
                    var groups = sim.UpcomingWave.ToArray();
                    // Two basic enemies, one more that walks in while pace and pause are explained (a crowd of four until 13차 175),
                    // and one strong enemy in the tank's body (play feedback 4).
                    Require(groups.Length == 3 && groups[0].DefinitionIndex == groups[1].DefinitionIndex &&
                        groups[0].Count == 2 && groups[1].Count == 1 && groups[2].Count == 1 &&
                        groups[2].DefinitionIndex != groups[0].DefinitionIndex && groups[2].Enemy.type == EnemyType.Tank &&
                        groups[2].Enemy.health > groups[0].Enemy.health * 10,
                        "1-1 must send two basic enemies, then one more, and one tank-bodied strong enemy");
                }
                if (key == "3/A01") { coreAtThirdWave = sim.BaseHealth; killsAtThirdWave = sim.Kills; leaksAtThirdWave = sim.Leaks; }
                if (key == "5/A02") killsAtFifthWave = sim.Kills;
                Log("STEP " + key + " " + step.completionSignal + " " + step.trigger);
                return; // Wait for layout and target registration.
            }
            Require(now - since < 85, "Stalled at " + key + " phase=" + sim.Phase + " time=" + sim.Time.ToString("0.0") +
                " enemies=" + string.Join(",", sim.Enemies.Select(e => (e.Boss ? "boss" : "minion") + ":" + e.Health.ToString("0.0"))) +
                " runs=" + string.Join(",", sim.Robots.Select(r => r.Program?.CompletedRuns.ToString() ?? "none")));
            if (key == "1/B05")
            {
                var bridge = Field<TutorialInputBridge>(director, "bridge");
                // The 3D range ring, tinted inside, is the highlight: no screen hole or outline that would not line up with it.
                Require(Field<System.Collections.Generic.List<Rect>>(bridge, "roundAreas").Count == 0 &&
                    Field<System.Collections.Generic.List<Rect>>(bridge, "outlinedAreas").Count == 0 && director.Highlighted(TutorialKeys.Range(0)),
                    "1-1 B05 must highlight the range ring itself, without a spotlight hole or outline over it");
            }
            // Free play: the lesson waits for the wave's end (1-2 B01, 1-4 B01, 1-5 B01), its guide hidden and input released.
            bool free = !director.IsActive || director.EditorStep?.trigger == TutorialSignals.WaveCleared;
            if (battle.Stage == 1 && sim.WaveIndex == 1 && free && sim.Phase == BattlePhase.Ready && !practiced)
            {
                FreePlay(battle); practiced = true; return;
            }
            if (allFive && sim.WaveIndex == 3 && free && sim.Phase == BattlePhase.Ready && !practicedFour)
            { FreePlayFour(battle); practicedFour = true; return; }
            if (allFive && sim.WaveIndex == 4 && free && sim.Phase == BattlePhase.Ready && !practicedFive)
            { FreePlayFive(battle); practicedFive = true; return; }
            // 1-3 leaves the battle start to the player after the loop lesson.
            if (battle.Stage == 1 && sim.WaveIndex == 2 && !director.IsActive && sim.Phase == BattlePhase.Ready) { battle.StartBattle(); return; }
            // 1-1 between the battle start and E03b (E03a and E03b waiting hidden): 실행 does nothing yet, so the battle start's
            // swing plays out and E03b's press is the one that calls the function again.
            if ((key == "1/E03a" || key == "1/E03b" || key == "1/E03c") && !director.IsActive && sim.Phase == BattlePhase.Running)
            {
                var teacher = TutorialWatcher.TeachingRobot(sim); bool running = teacher.Program.Running; int runs = teacher.Program.CompletedRuns;
                battle.PlayRobot(teacher.Id);
                Require(!battle.TutorialAllows(TutorialKeys.Play(0)) && teacher.Program.Running == running && teacher.Program.CompletedRuns == runs,
                    "실행 called the function before its step at " + key);
                gapPressed = true;
            }
            if (key == "1/E04") Require(gapPressed, "실행 was never pressed between the battle start and E03c");
            // 1-1's tank: from its arrival to the core (the leak), in battle seconds, and when the tutorial's rush began.
            if (battle.Stage == 1 && sim.WaveIndex == 0)
            {
                var tank = sim.Enemies.FirstOrDefault(e => e.Active && e.Spec.type == EnemyType.Tank);
                if (tank != null && tankFrom < 0) tankFrom = sim.Time;
                if (director.Rushing && rushFrom < 0) { rushFrom = sim.Time; Log("RUSH from battle " + (rushFrom - tankFrom).ToString("0.0") + " s after the tank came"); }
                if (tank == null && tankFrom >= 0 && tankTo < 0 && sim.Leaks > 0 && (key == "1/E05" || key == "1/E06" || sim.Phase != BattlePhase.Running))
                { tankTo = sim.Time; Log("TANK walk battle " + (tankTo - tankFrom).ToString("0.0") + " s, rush from " + (rushFrom < 0 ? "never" : (rushFrom - tankFrom).ToString("0.0") + " s")); }
            }
            // Told about in 1-2 (A04, A05), pause and speed work in its free play at once.
            if (key == "2/B01" && !director.IsActive && sim.Phase == BattlePhase.Running && !controlsTried)
            {
                var wave = UnityEngine.Object.FindFirstObjectByType<WaveView>(); // the WaveUI module's pause and speed
                Button pause = Field<Button>(wave, "pause"), speed = Field<Button>(wave, "speed");
                pause.onClick.Invoke(); Require(sim.Phase == BattlePhase.Paused, "Pause did not stop 1-2's battle");
                pause.onClick.Invoke(); Require(sim.Phase == BattlePhase.Running, "Continue did not resume 1-2's battle");
                Require(battle.SpeedUnlocked && speed.interactable, "Speed is locked in 1-2's free play");
                speed.onClick.Invoke(); Require(battle.BattleSpeed == 2, "Speed did not change to 2x in 1-2");
                speed.onClick.Invoke(); Require(battle.BattleSpeed == 3, "Speed cannot reach 3x in 1-2");
                speed.onClick.Invoke();
                if (GameFlow.FastSpeed) { Require(battle.BattleSpeed == 5, "Developer rights do not add 5x after 3x"); speed.onClick.Invoke(); }
                Require(battle.BattleSpeed == 1, "Speed cannot return to 1x after 3x");
                controlsTried = true;
            }
            if (!director.IsActive) { Time.timeScale = 3; return; }
            var view = director.DialogueView;
            if (!view.IsVisible) return; // System banner.
            if (key == "1/C05" || key == "1/C08")
                Require(!battle.TutorialBlocksPreview && Field<DefenseAttackPreview>(battle, "attackPreview").IsShowing,
                    "1-1 preview stopped while placing blocks at " + key);
            // Until its slot holds a block (a filled one needs no demo: 2-3 C06 waits on the name typed after the drop).
            if (!string.IsNullOrWhiteSpace(step.dragDemo) && step.dragDemo.Split('|').Select(pair => pair.Split('>')).Any(ends => ends.Length == 2 && !battle.CodeEditor.DemoDone(ends[1].Trim())))
                Require(Field<TutorialView>(director, "ui").Pointer.IsDragVisible,
                    "Block placement drag preview is missing at " + key);
            // A line on screen holds the battle (no 0.2x): the Play, pause and speed lessons too.
            if (sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused)
                Require(director.BattlePace == 0, "The battle runs under a line at " + key);
            if (key == "1/E04" || key == "1/E04d")
            {
                var speed = Field<Button>(UnityEngine.Object.FindFirstObjectByType<WaveView>(), "speed");
                Require(!battle.SpeedUnlocked && !speed.interactable && battle.BattleSpeed == 1,
                    "Speed is available in 1-1 at " + key);
                battle.ToggleSpeed();
                Require(battle.BattleSpeed == 1, "Speed changed while locked at " + key);
            }
            // 1-2 A04 and A05 tell about pause and speed, the buttons lit, while the battle stands still.
            if (key == "2/A04" || key == "2/A05")
                Require(sim.Phase == BattlePhase.Running, "1-2's controls lines came before its battle at " + key);
            // 1-2 A00a, A00b (레벨업, 회수 on the selected warrior) and A04, A05: what the line tells about is on screen.
            if (key == "2/A00a" || key == "2/A00b" || key == "2/A04" || key == "2/A05")
            {
                bool shown = step.texts.All(t => t.focusKeys.All(k => director.EditorBridge.TryGetArea(k, out _))) && director.EditorBridge.TryGetArea(string.IsNullOrEmpty(step.pointerKey) ? step.texts[0].focusKeys[0] : step.pointerKey, out _); // an asset read back has "" for none
                // The pause and speed buttons show in the HUD's LateUpdate after the battle starts: a few frames for them.
                if (!shown && shownWait != key) { shownWait = key; shownFrom = Time.frameCount; }
                if (!shown && Time.frameCount - shownFrom < 10) return;
                Require(shown, "What the line tells about is not on screen at " + key);
            }
            if (key == "2/A00b") Require(sim.RecallUnlocked && sim.UpgradeUnlocked, "레벨업 or 회수 is still locked as 1-2 tells about them");
            director.EditorFinishTyping(); Canvas.ForceUpdateCanvases();
            foreach (var text in view.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Dialogue"))
            { text.ForceMeshUpdate(); Require(!text.isTextOverflowing, "Dialogue overflow at " + key); }
            foreach (var target in step.texts.SelectMany(t => t.focusKeys).Where(k => TutorialKeys.IsEditorArea(k) || k == TutorialKeys.Goal))
                Require(director.EditorBridge.TryGetArea(target, out _), "Missing focus " + target + " at " + key);
            if (step.kind != TutorialStepKind.ActionGuide) { director.EditorNext(); return; }
            var editor = battle.CodeEditor; var panel = editor.Panel;
            if (step.targetKeys.Contains("Battle.ClaimRewards"))
            {
                Log("CLEAR wave=" + battle.Stage + "-" + (sim.WaveIndex + 1) + " core=" + sim.BaseHealth + " kills=" + sim.Kills +
                    " leaks=" + sim.Leaks + Tanks(sim));
                // 1-1: the Play presses fell the three basic enemies (two swings each); the tank-bodied one still gets through.
                if (battle.Stage == 1 && sim.WaveIndex == 0) Require(sim.Kills >= 3 && sim.Leaks >= 1 && sim.BaseHealth >= 8,
                    "1-1's Play lesson did not hold the road; core=" + sim.BaseHealth + " kills=" + sim.Kills + " leaks=" + sim.Leaks);
                // 1-3: two warriors' ten-swing loops (and Play between calls) hold eight enemies.
                if (battle.Stage == 1 && sim.WaveIndex == 2) Require(sim.Leaks - leaksAtThirdWave <= 1 && sim.Kills - killsAtThirdWave >= 7,
                    "1-3's loops did not hold the road; leaks=" + (sim.Leaks - leaksAtThirdWave) + " kills=" + (sim.Kills - killsAtThirdWave));
                battle.ClaimRewards(); return;
            }
            if (step.targetKeys.Contains(TutorialKeys.Play(0)))
            {
                var teacher = TutorialWatcher.TeachingRobot(sim);
                if (key == "1/E03b") Require(sim.CanInvoke(teacher.Id), "The first Play instruction paused the battle while the robot was still running or cooling down");
                Require(battle.TutorialAllows(TutorialKeys.Play(0)) && director.EditorBridge.TryGetArea(TutorialKeys.Play(0), out _),
                    "The robot's Play button is not offered at " + key);
                // The button itself, as the player presses it (its slot once called no robot, 2026-12-01); the teacher's is shown first.
                UnityEngine.Object.FindFirstObjectByType<DeckView>().Plays.First(b => b.gameObject.activeInHierarchy).onClick.Invoke();
                Require(teacher.Program.Running, "Play did not call the robot's function at " + key);
                return;
            }
            // The editor's 닫기 (no step closes it on its own): the start button waits until it is pressed.
            if (step.targetKeys.Contains(TutorialKeys.Close))
            {
                Require(editor.IsOpen && !battle.TutorialAllows(TutorialKeys.Start), "The editor is shut or the start button free before 닫기 at " + key);
                Field<Button>(Field<CodeEditorView>(editor, "view"), "close").onClick.Invoke();
                Require(!editor.IsOpen, "닫기 did not close the editor at " + key);
                return;
            }
            // The library's 편집 (4-3, 4-4): the button itself, as the player presses it.
            if (step.targetKeys.Contains(TutorialKeys.TeamBoard))
            {
                Require(director.EditorBridge.TryGetArea(TutorialKeys.TeamBoard, out _), "The library's 편집 is not offered at " + key);
                Field<Button>(UnityEngine.Object.FindFirstObjectByType<DefenseTeamBoardView>(), "edit").onClick.Invoke();
                Require(editor.EditingBoard, "편집 did not open the library at " + key);
                return;
            }
            var robotButton = step.targetKeys.FirstOrDefault(k => k.StartsWith(TutorialKeys.RobotButtonPrefix, StringComparison.Ordinal));
            // The key names the role's int; ChooseRobot takes the robot's place in the campaign's robots.
            if (robotButton != null) { battle.ChooseRobot(Place(battle, (RobotRole)int.Parse(robotButton.Substring(TutorialKeys.RobotButtonPrefix.Length)))); return; }
            if (step.completionSignal == TutorialSignals.RobotPlaced)
            {
                if (key == "1/B02")
                {
                    int melee = Place(battle, RobotRole.Melee);
                    var button = Field<Button[]>(UnityEngine.Object.FindFirstObjectByType<DeckView>(), "robotButtons")[melee]; // the DeckUI module's card
                    battle.BeginRobotDrag(melee);
                    battle.EndRobotDrag(RectTransformUtility.WorldToScreenPoint(null, button.transform.position));
                    Require(Field<int>(battle, "palette") == melee && sim.Robots.Count == 0,
                        "Releasing a slight drag over the robot button cleared the selected robot");
                }
                if (key == "1/B02")
                {
                    // The lit cell stays off the road the spotlight lights (1.25× the walkable half-width, DefenseBattle's Route).
                    var cell = battle.FirstSpotCell;
                    for (int i = 0; i <= 16; i++)
                        foreach (var (u, v) in new[] { (i / 16f, 0f), (i / 16f, 1f), (0f, i / 16f), (1f, i / 16f) })
                        {
                            var edge = new System.Numerics.Vector2(Mathf.Lerp(cell.min.x, cell.max.x, u), Mathf.Lerp(cell.min.z, cell.max.z, v));
                            Require(sim.Setup.Routes.All(r => r.Distance(edge) >= r.HalfWidth * 1.25f - .01f), "1-1's lit cell reaches the road at " + edge);
                        }
                    // 1-1 takes only the lit cell: a click beside it is turned away, one inside it stands on the spot.
                    Require(!battle.PlaceRobot(Field<int>(battle, "palette"), DefenseBattle.FirstWarriorPosition + new Vector3(3, 0, 0)) && sim.Robots.Count == 0,
                        "1-1 placed the warrior off the lit cell");
                    Require(battle.PlaceRobot(Field<int>(battle, "palette"), DefenseBattle.FirstWarriorPosition + new Vector3(.3f, 0, -.3f)) &&
                        System.Numerics.Vector2.Distance(sim.Robots[0].Position, new System.Numerics.Vector2(DefenseBattle.FirstWarriorPosition.x, DefenseBattle.FirstWarriorPosition.z)) < .01f,
                        "1-1 did not stand the warrior on its spot");
                    return;
                }
                PlaceBest(battle, Field<int>(battle, "palette")); return;
            }
            if (step.targetKeys.Contains(TutorialKeys.Unit(step.robotIndex))) { battle.SelectRobot(TutorialWatcher.Robot(sim, step.robotIndex).Id); return; }
            if (step.completionSignal == TutorialSignals.EditorOpened) { battle.DevelopSelected(); return; }
            if (step.completionSignal == TutorialSignals.BattleStarted) { if (battle.Stage >= 2) { FreeSetup(battle); StartWave(battle); } else battle.StartBattle(); return; }
            if (step.completionSignal == TutorialSignals.PreviewHit ||
                step.completionSignal == TutorialSignals.PreviewSingleHit || step.completionSignal == TutorialSignals.PreviewMultiHit)
            { Require(Field<DefenseAttackPreview>(battle, "attackPreview").IsShowing, "Preview is closed at " + key); return; }
            var tab = step.targetKeys.FirstOrDefault(k => k.StartsWith(TutorialKeys.PaletteTabPrefix, StringComparison.Ordinal));
            if (tab != null)
            {
                Require(director.EditorBridge.TryGetArea(tab, out _), "Palette tab " + tab + " is not offered at " + key);
                panel.CategoryTab(int.Parse(tab.Substring(TutorialKeys.PaletteTabPrefix.Length))).GetComponent<Button>().onClick.Invoke();
                return;
            }
            // 2-6 F02 and F07: the right-click 복사 on the top line, 붙여넣기 at the start slot on the second shooter.
            if (step.completionSignal == TutorialSignals.CodeCopied) { Require(editor.IsOpen && battle.TutorialAllows(TutorialKeys.DropZone), "Copy blocked at " + key); panel.Copy(editor.Line("1")); return; }
            if (step.completionSignal == TutorialSignals.ProgramMatches && step.pointerKey == "Editor.Code.Start")
            { Require(panel.Paste(Vector2.zero), "Paste was refused at " + key + " (not enough blocks in the stock?)"); return; }
            Require(editor.IsOpen && battle.TutorialAllows(TutorialKeys.Palette), "Editor action blocked at " + key);
            if (step.completionSignal == TutorialSignals.SlotSelected) { Select(panel, Slot(editor, step.expectedCode)); return; }
            if (step.completionSignal == TutorialSignals.CodeLinePlaced)
            {
                var placed = step.expectedCode.Split(':'); var kind = (BlockKind)Enum.Parse(typeof(BlockKind), placed[1]);
                int cut = placed[0].LastIndexOf('/');
                // A line inside a body goes where the step says (2-5's if in front of shoot(enemy)), as a drag would put it.
                // A step with a drag demo or an AutoSlot has its place chosen: a click on the palette puts the line there.
                if (cut < 0 || !string.IsNullOrEmpty(step.dragDemo) || !string.IsNullOrEmpty(step.autoSelectSlot)) Add(panel, kind);
                else editor.Line(placed[0].Substring(0, cut)).Body.Insert(panel.Palette.First(p => p.view.BaseKind == kind).view, int.Parse(placed[0].Substring(cut + 1)) - 1);
                return;
            }
            if (step.completionSignal == TutorialSignals.DraftValueMatches)
            {
                var pair = step.expectedCode.Split('|'); var path = pair[0].Split('.');
                var block = editor.Line(path[0]); // "1/3" is the third line inside line 1
                foreach (int arg in path.Skip(1).Select(int.Parse)) block = block ? block.Arguments[arg].Blocks.FirstOrDefault() : null;
                // One line for the block and its value (2-5 C02, 2-8 C02): the block first.
                if (!block) { Select(panel, Slot(editor, step.autoSelectSlot)); Add(panel, PaletteKind(step.pointerKey)); return; }
                if (block.BaseKind == BlockKind.Comparison) block.SelectOption(Array.IndexOf(PythonTreeCompiler.Comparisons, pair[1]));
                else if (block.BaseKind == BlockKind.EnemyTypeName) block.SelectOption(Array.IndexOf(PythonTreeCompiler.EnemyTypes, pair[1]));
                else if (step.stepId == "4-2.C05a")
                {
                    var front = Slot(editor, "Editor.Code.Arg.1/1/1.0").Blocks[0];
                    var type = Slot(editor, "Editor.Code.Arg.1/1/2.0.0").Blocks[0];
                    // Typing the new name passes through a name that no other block uses yet.
                    block.SetText("t");
                    block.SetText(pair[1]);
                    Require(front.Kind == BlockKind.Front && front.VariableName == "enemy" &&
                        type.Kind == BlockKind.EnemyTypeOf && type.VariableName == "enemy",
                        $"4-2.C05a changed the loop variable references: {front.VariableName}.front(), {type.VariableName}.type");
                }
                else block.SetText(pair[1]);
                return;
            }
            string memberKind = step.completionSignal == TutorialSignals.SlotFilled && step.expectedCode.Contains(":") ? step.expectedCode.Split(':')[1] : null;
            if (memberKind != null && Members.TryGetValue(memberKind, out string member))
            {
                // A member after `enemy.` (distance(, is_dead(), type): the variable block, its name with the dot, then the member.
                var slot = Slot(editor, step.expectedCode.Split(':')[0]);
                if (slot.Blocks.Count == 0) { Select(panel, slot); Add(panel, BlockKind.Variable); return; }
                var block = slot.Blocks[0];
                // The name with its dot opens the picker: the one the step's line says (enemy., target., jobs.).
                string named = Dotted(director, step);
                if (block.VariableName != named.TrimEnd('.') || !block.OptionRect.gameObject.activeSelf)
                { block.SetText(named); return; }
                block.SelectOption(block.OptionRect.GetComponent<TMP_Dropdown>().options.FindIndex(o => o.text == member));
                return;
            }
            if (step.completionSignal == TutorialSignals.ConditionBuilt && step.expectedCode.Contains(".distance("))
            {
                // 2-6 C03: enemy.distance(get_my_pos()) on the left, my_attack_range() on the right, a piece a tick.
                var left = Slot(editor, step.autoSelectSlot); var right = Slot(editor, step.autoSelectSlot.Substring(0, step.autoSelectSlot.Length - 1) + "1");
                if (left.Blocks.Count == 0) { Select(panel, left); Add(panel, BlockKind.Variable); return; }
                var near = left.Blocks[0];
                if (near.VariableName != "enemy" || !near.OptionRect.gameObject.activeSelf) { near.SetText("enemy."); return; }
                if (near.Kind != BlockKind.Distance) { near.SelectOption(near.OptionRect.GetComponent<TMP_Dropdown>().options.FindIndex(o => o.text == "distance(")); return; }
                if (near.Arguments[0].Blocks.Count == 0) { Select(panel, near.Arguments[0]); Add(panel, BlockKind.MyPos); return; }
                if (right.Blocks.Count == 0) { Select(panel, right); Add(panel, BlockKind.MyAttackRange); }
                return;
            }
            if (step.completionSignal == TutorialSignals.SlotFilled || step.completionSignal == TutorialSignals.ConditionBuilt)
            { Add(panel, (BlockKind)Enum.Parse(typeof(BlockKind), step.pointerKey.Substring(TutorialKeys.PalettePrefix.Length))); return; }
            if (step.completionSignal == TutorialSignals.ProgramMatches)
            {
                // A step that points at a palette block finishes by adding it (1-1 C08 and 1-3 D02: slash()); otherwise
                // the last variable still needs its name.
                if (step.pointerKey != null && step.pointerKey.StartsWith(TutorialKeys.PalettePrefix))
                { Add(panel, (BlockKind)Enum.Parse(typeof(BlockKind), step.pointerKey.Substring(TutorialKeys.PalettePrefix.Length))); return; }
                var variable = panel.Program.AllBlocks().Last(b => b.BaseKind == BlockKind.Variable && b.Kind == BlockKind.Variable);
                variable.SetText("enemy");
                return;
            }
            throw new InvalidOperationException("Unknown action at " + key);
        }

        // The member picker's entry for each member a lesson asks for after `enemy.`.
        static readonly System.Collections.Generic.Dictionary<string, string> Members = new System.Collections.Generic.Dictionary<string, string> {
            [nameof(BlockKind.IsDead)] = "is_dead()", [nameof(BlockKind.Distance)] = "distance(", [nameof(BlockKind.EnemyTypeOf)] = "type",
            [nameof(BlockKind.Reflecting)] = "reflecting", [nameof(BlockKind.Front)] = "front()", [nameof(BlockKind.Top)] = "top()",
            [nameof(BlockKind.Left)] = "left", [nameof(BlockKind.Right)] = "right", [nameof(BlockKind.WeakPoint)] = "weak_point()" };
        // The name a member step's variable takes: the dotted one the step before named (EnemyIn's DraftValueMatches), else enemy.
        static string Dotted(TutorialDirector director, TutorialStep step)
        {
            // The lesson on screen may be a copy cut down for the experience: its step found again in the asset.
            var steps = director.Sequences.SelectMany(s => s.steps).ToList();
            int at = steps.FindIndex(s => s == step || s.stepId == step.stepId && s.expectedCode == step.expectedCode && s.pointerKey == step.pointerKey);
            var before = at > 0 ? steps[at - 1] : null;
            string value = before?.completionSignal == TutorialSignals.DraftValueMatches ? before.expectedCode.Split('|').Last() : "";
            return value.EndsWith(".") ? value : "enemy.";
        }

        static void FreePlay(DefenseBattle battle)
        {
            var sim = battle.Simulation; var first = TutorialWatcher.TeachingRobot(sim);
            var goal = UnityEngine.Object.FindFirstObjectByType<TargetView>().Line; // the TargetUI module's bar
            Require(goal.transform.parent.gameObject.activeSelf && goal.text.Contains("새 근접 로봇을 배치하고 '실행'으로 베기"),
                "1-2 free-play goal is not visible at the top of the HUD");
            Require(sim.StartError() == null, "1-2 free play must start with only the original robot: " + sim.StartError());
            string preserved = first.Program.Source;
            Require(battle.TutorialAllows(TutorialKeys.Start) && battle.TutorialAllows(TutorialKeys.Close), "Free play still restricts input");
            int warrior = Place(battle, RobotRole.Melee); battle.ChooseRobot(warrior); PlaceBest(battle, warrior);
            var second = sim.Robots.OrderBy(r => r.Id).Last();
            Require(second.Id != first.Id, "Practice warrior was not granted");
            Require(sim.StartError() == null, "1-2 free play must start with an uncoded new robot: " + sim.StartError());
            battle.SelectRobot(second.Id); battle.DevelopSelected();
            var panel = battle.CodeEditor.Panel;
            panel.LoadProgram("robot_2", PythonTreeParser.Parse("slash()"));
            Require(panel.IsApplied, "The new warrior's slash() did not compile");
            var hint = Field<Button>(Field<CodeEditorView>(battle.CodeEditor, "view"), "hint");
            Require(hint.gameObject.activeSelf, "Optional hint unavailable"); hint.onClick.Invoke();
            Require(battle.CodeEditor.HintOpen, "Hint did not open"); hint.onClick.Invoke();
            panel.LoadProgram("robot_2", new[] { new CodeBlock(BlockKind.Shot) }); // no target
            Require(!panel.IsApplied, "Incomplete draft unexpectedly applied");
            battle.CodeEditor.Close(); Require(!battle.CodeEditor.IsOpen, "Incomplete draft cannot close in free play");
            battle.DevelopSelected();
            Require(!panel.IsApplied, "Incomplete draft not preserved on reopen");
            panel.LoadProgram("robot_2", PythonTreeParser.Parse("slash()"));
            Require(panel.IsApplied && first.Program.Source == preserved, "Free practice changed the original robot");
            battle.CodeEditor.Close(); battle.StartBattle();
            Require(sim.Phase == BattlePhase.Running, "Free play cannot start battle");
            Log("PASS free play: one slash() for the extra warrior, optional hint, close/reopen unfinished draft, original code retained, battle start");
        }

        static int Place(DefenseBattle battle, RobotRole role) => Enumerable.Range(0, battle.Simulation.Setup.ActionProfiles.Length).First(i => battle.DefinitionRole(i) == role);
        static BlockKind PaletteKind(string pointer) => (BlockKind)Enum.Parse(typeof(BlockKind),
            pointer.Split('|').Last().Substring(TutorialKeys.PalettePrefix.Length));
        // Every robot in stock on the map, as a player places what they have (the lessons stand their own first), up to the
        // field's limit.
        static void FreeSetup(DefenseBattle battle)
        {
            var sim = battle.Simulation;
            foreach (var role in new[] { RobotRole.Ranged, RobotRole.Melee, RobotRole.Tank })
            {
                int index = Enumerable.Range(0, sim.Setup.ActionProfiles.Length).First(i => battle.DefinitionRole(i) == role);
                while (sim.RobotAvailable(role) > 0 && sim.DeploymentError(role) == null) { battle.ChooseRobot(index); PlaceBest(battle, index); }
            }
        }

        // The battle with the code the lessons taught so far on every robot (LessonCodes.At, a shooter's by its place among
        // the shooters). A lesson that guided a shooter's code must have left its answer on that robot by itself: Unit 0 in
        // Stage 2, the first shooter in Stage 3, in Stage 4 the shooter it taught (A 4-1 to 4-3, C 4-4).
        static readonly System.Collections.Generic.Dictionary<string, int> ShooterLessons = new System.Collections.Generic.Dictionary<string, int> {
            ["2-1"] = 0, ["2-5"] = 0, ["3-1"] = 0, ["3-2"] = 0, ["3-3"] = 0, ["4-1"] = 0, ["4-2"] = 0, ["4-3"] = 0, ["4-4"] = 2 };
        static void StartWave(DefenseBattle battle)
        {
            var sim = battle.Simulation; string wave = battle.Stage + "-" + (sim.WaveIndex + 1);
            int planStage = battle.Stage, planWave = sim.WaveIndex + 1;
            bool naive = SessionState.GetBool(Naive, false) || SessionState.GetInt(NaiveAt, 0) == planStage * 100 + planWave;
            // Naive: a kind of robot that had no code the wave before keeps this wave's.
            var plan = LessonCodes.At(planStage, planWave) ?? new LessonCodes.Plan();
            // A stage's first wave falls back on the stage before's last code (BalanceCheck's "code before"); 2-1's shooter had
            // none (Stage 1 taught slash() only), so its lesson's answer is taken off.
            if (naive)
            {
                var before = planWave > 1 ? LessonCodes.At(planStage, planWave - 1) : LessonCodes.At(planStage - 1, LessonCodes.Waves(planStage - 1));
                plan = new LessonCodes.Plan { Ranged = before.Ranged ?? (planWave > 1 ? plan.Ranged : null), Melee = before.Melee ?? plan.Melee, Tank = before.Tank ?? plan.Tank, Board = before.Board ?? plan.Board };
            }
            if (!naive && !Expert && ShooterLessons.TryGetValue(wave, out int nth))
            {
                var taught = TutorialWatcher.Robot(sim, battle.Stage >= 3 ? TutorialKeys.NthOf(RobotRole.Ranged, nth) : 0);
                Require(TutorialWatcher.Matches(taught?.Program, plan.For(RobotRole.Ranged, nth)), wave + "'s lesson did not leave its answer on the taught robot: " + taught?.Program?.Source);
            }
            // 4-3 and 4-4 leave the library as their lessons put it in.
            if (!naive && !Expert && (wave == "4-3" || wave == "4-4"))
                Require(DefenseTeamBoard.Text(sim.Board.Blocks).Trim() == plan.Board, wave + "'s lesson did not leave the library as taught: " + DefenseTeamBoard.Text(sim.Board.Blocks));
            if (battle.Stage == 2) { StandAt(battle, RobotRole.Melee, StageTwoMelee); StandAt(battle, RobotRole.Ranged, StageTwoRanged); }
            if (battle.Stage == 3) foreach (var (role, n, spot) in StageThree) StandAt(battle, role, spot, n);
            if (plan.Board != null) sim.ApplyBoard(DefenseTeamBoard.Parse(plan.Board));
            // Each robot's function is robot_<its place on the map> (by Id, from 1), as the wave table shows it; renamed in that
            // order, a name is only ever held before by a robot later in the order, which is renamed after it.
            var robots = sim.Robots.OrderBy(r => r.Id).ToArray();
            for (int place = 1; place <= robots.Length; place++)
            {
                var bot = robots[place - 1]; string name = "robot_" + place;
                string code = plan.For(bot.Spec.role, sim.Robots.Count(r => r.Spec.role == bot.Spec.role && r.Id < bot.Id));
                // Within the stock, as a player: code with a block still locked is refused (the unlock table is wrong then).
                if (code == null)
                {
                    if (naive) sim.ApplyProgram(bot.Id, name, PythonTreeParser.Parse(""));
                    // Code the plan leaves on a robot keeps its blocks under this wave's name, so no two names collide.
                    else if (bot.Program != null && bot.Program.Name != name) sim.ApplyProgram(bot.Id, name, bot.Program.CopyBlocks());
                    continue;
                }
                try { sim.ApplyProgram(bot.Id, name, PythonTreeParser.Parse(code)); }
                catch (FormatException error) { throw new InvalidOperationException(wave + ": the taught code does not apply to the " + bot.Spec.role + " robot: " + error.Message); }
            }
            LogField(sim, wave);
            battle.StartBattle();
            Require(sim.Phase == BattlePhase.Running, wave + " did not start: " + sim.StartError());
            Log((naive ? "NAIVE " : "START ") + wave + " core=" + sim.BaseHealth + " kills=" + sim.Kills + " leaks=" + sim.Leaks + " coins=" + sim.Coins + " robots=" +
                string.Join(",", TutorialWatcher.OrderedRobots(sim).Select(r => r.Spec.role + (r.Program == null || r.Program.IsEmpty ? ":-" : ""))));
        }

        // The field as it is fought on, for Tests/Defense/BalanceCheck (BalanceField.txt holds these lines): the road and
        // where each robot stands; Stage 1's lines (1-4, 1-5) add the map's floor and props, where a robot may stand.
        static void LogField(DefenseSimulation sim, string wave)
        {
            string N(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            string Boxes(PlacementObstacle[] boxes) => string.Join(";", boxes.Select(f => N(f.Min.X) + "," + N(f.Min.Y) + "," + N(f.Max.X) + "," + N(f.Max.Y)));
            Log("FIELD " + wave + " bounds=" + N(sim.Setup.Min.X) + "," + N(sim.Setup.Min.Y) + ";" + N(sim.Setup.Max.X) + "," + N(sim.Setup.Max.Y) +
                " routes=" + string.Join("|", sim.Setup.Routes.Select(r => N(r.HalfWidth) + ":" + string.Join(";", r.Points.Select(p => N(p.X) + "," + N(p.Y))))) +
                " robots=" + string.Join(";", TutorialWatcher.OrderedRobots(sim).Select(r => r.Spec.role + "@" + N(r.Position.X) + "," + N(r.Position.Y))) +
                (sim.Setup.Stage == 1 ? " floor=" + Boxes(sim.Setup.Floor) + " obstacles=" + Boxes(sim.Setup.Obstacles) : ""));
        }

        // Stage 2's first warrior and shooter stand inside the road's U-bend by the keyboard, the warrior above the shooter
        // (the user's spots, 2026-12-04); 2-1's lesson stands them by the road, the runner moves them before the battle.
        // Stage 3's six robots (2026-12-04, BalanceCheck's placement search): where 3-1's break and 3-2's continue are felt.
        static readonly (RobotRole, int, System.Numerics.Vector2)[] StageThree = {
            (RobotRole.Ranged, 0, new System.Numerics.Vector2(-5.966f, -2.223f)), (RobotRole.Ranged, 1, new System.Numerics.Vector2(1.3f, 1.2f)), (RobotRole.Ranged, 2, new System.Numerics.Vector2(-4.3f, -2.5f)),
            (RobotRole.Melee, 0, new System.Numerics.Vector2(5.9f, -1f)), (RobotRole.Melee, 1, new System.Numerics.Vector2(0.6f, -1.6f)), (RobotRole.Tank, 0, new System.Numerics.Vector2(-1.7f, -2.1f)) };
        static readonly System.Numerics.Vector2 StageTwoMelee = new System.Numerics.Vector2(-4.84f, 2.89f), StageTwoRanged = new System.Numerics.Vector2(-3.56f, -.29f);
        static void StandAt(DefenseBattle battle, RobotRole role, System.Numerics.Vector2 spot, int nth = 0)
        {
            var sim = battle.Simulation; var bot = sim.Robots.Where(r => r.Spec.role == role).OrderBy(r => r.Id).Skip(nth).FirstOrDefault();
            if (bot == null || System.Numerics.Vector2.Distance(bot.Position, spot) < .01f) return;
            // The spot itself, else the nearest point it may stand on (rings .05 apart).
            var at = Enumerable.Range(0, 60).SelectMany(ring => Enumerable.Range(0, Math.Max(1, ring * 8)).Select(k =>
                    spot + ring * .05f * new System.Numerics.Vector2(Mathf.Cos(k * Mathf.PI * 2 / Math.Max(1, ring * 8)), Mathf.Sin(k * Mathf.PI * 2 / Math.Max(1, ring * 8)))))
                .Cast<System.Numerics.Vector2?>().FirstOrDefault(p => sim.MoveError(bot.Id, p.Value) == null);
            Require(at != null, "Stage " + battle.Stage + "'s " + role + " robot has no spot near " + spot);
            if (System.Numerics.Vector2.Distance(at.Value, spot) > .001f) Log("MOVE " + role + " " + spot + " refused, nearest " + at.Value);
            Require(sim.MoveRobot(bot.Id, at.Value, out string error), "Stage " + battle.Stage + "'s " + role + " robot did not move: " + error);
        }

        static void FreePlayFour(DefenseBattle battle)
        {
            var sim = battle.Simulation;
            // 1-4 brings a third warrior (the shooter waits for 2-1 since 13차 179).
            Require(sim.RobotAvailable(RobotRole.Melee) >= 1 && sim.RobotAvailable(RobotRole.Ranged) == 0, "1-4 must bring a new warrior and no shooter");
            Require(sim.StartError() == null, "1-4 free play must start without new code: " + sim.StartError());
            // The 1-2 warrior (second on the map) loops too: three looping warriors, as 1-3 taught the first.
            var middle = sim.Robots.OrderBy(r => r.Id).ElementAt(1);
            battle.SelectRobot(middle.Id); battle.DevelopSelected();
            battle.CodeEditor.Panel.LoadProgram("robot_2", PythonTreeParser.Parse("while True:\n    slash()"));
            Require(battle.CodeEditor.Panel.IsApplied, "1-4 middle warrior's loop was not applied: " + Field<TMP_Text>(battle.CodeEditor.Panel, "status").text);
            battle.CodeEditor.Close();
            int warrior = Enumerable.Range(0, sim.Setup.ActionProfiles.Length).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            battle.ChooseRobot(warrior); PlaceBest(battle, warrior);
            var learner = sim.Robots.OrderBy(r => r.Id).Last();
            Require(learner.Spec.role == RobotRole.Melee, "1-4's new robot is not a warrior");
            battle.SelectRobot(learner.Id); battle.DevelopSelected();
            battle.CodeEditor.Panel.LoadProgram("robot_3", PythonTreeParser.Parse("while True:\n    slash()"));
            Require(battle.CodeEditor.Panel.IsApplied, "1-4 warrior code was not applied: " +
                Field<TMP_Text>(battle.CodeEditor.Panel, "status").text);
            battle.CodeEditor.Close();
            LogField(sim, "1-4"); battle.StartBattle();
            Require(sim.Phase == BattlePhase.Running, "1-4 battle did not start");
            Log("PASS 1-4: free play starts without new code, the middle and the new warrior loop slash()");
        }

        // Every robot without code gets its own action in a loop, on a found enemy where the action needs one (shoot); the stock is not counted (test only, as the screen tour does).
        public static void Loops(DefenseSimulation sim)
        {
            var setup = sim.Setup; var options = setup.TestOptions;
            setup.TestOptions = options.Copy(); setup.TestOptions.inventoryLimit = false;
            try
            {
                foreach (var bot in sim.Robots.Where(r => r.Program == null || r.Program.IsEmpty).ToArray())
                {
                    var kind = DefenseProgression.ActionBlock(bot.Spec.NativeAction);
                    var loop = new CodeBlock(BlockKind.While);
                    if (PythonTreeCompiler.HasEnemyArgument(kind))
                    {
                        loop.Body.Add(new CodeBlock(BlockKind.DeclareVariable, "enemy", new CodeBlock(BlockKind.NearestEnemy)));
                        loop.Body.Add(new CodeBlock(kind, "0", new CodeBlock(BlockKind.Variable, "enemy")));
                    }
                    else loop.Body.Add(new CodeBlock(kind));
                    sim.ApplyProgram(bot.Id, "loop_" + bot.Id, new[] { loop });
                }
            }
            finally { setup.TestOptions = options; }
        }

        static void FreePlayFive(DefenseBattle battle)
        {
            var sim = battle.Simulation;
            var groups = sim.UpcomingWave.ToArray();
            Require(groups.Length == 2 && !groups[0].Boss && groups[1].Boss && groups[0].Count == 6 &&
                groups[0].DefinitionIndex == groups[1].DefinitionIndex &&
                groups[1].Enemy.health >= 80 && groups[1].Enemy.health > groups[0].Enemy.health * 3,
                "1-5 boss must strengthen the existing basic enemy only");
            // 1-5 brings no blocks (play feedback: no spare grants); 1-4's clear gave a fourth warrior with its slash() and while,
            // placed and looped here as 1-4's (three warriors do not hold the boss). Its clear reward is 2-1's.
            Require(sim.Lesson != null && sim.Lesson.blocks.Length == 0 && sim.Lesson.robots.Length == 0,
                "1-5 should bring no blocks or robots");
            Require(sim.RobotAvailable(RobotRole.Melee) >= 1, "1-5 must have the warrior 1-4's clear gave");
            int warrior = Enumerable.Range(0, sim.Setup.ActionProfiles.Length).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            battle.ChooseRobot(warrior); PlaceBest(battle, warrior);
            var fourth = sim.Robots.OrderBy(r => r.Id).Last();
            battle.SelectRobot(fourth.Id); battle.DevelopSelected();
            battle.CodeEditor.Panel.LoadProgram("robot_4", PythonTreeParser.Parse("while True:\n    slash()"));
            Require(battle.CodeEditor.Panel.IsApplied, "1-5 fourth warrior code was not applied: " + Field<TMP_Text>(battle.CodeEditor.Panel, "status").text);
            battle.CodeEditor.Close();
            Require(sim.Robots.Count(r => r.Spec.role == RobotRole.Melee && r.Program != null && !r.Program.IsEmpty) == 4, "1-5 starts with four coded warriors");
            Require(sim.Available(BlockKind.DeclareVariable) == 0 && sim.Available(BlockKind.If) == 0, "Variables and conditions open in Stage 2, not 1-5");
            LogField(sim, "1-5"); battle.StartBattle();
            Require(battle.Simulation.Phase == BattlePhase.Running, "1-5 battle did not start");
        }

        static void CaptureBoss(DefenseBattle battle, string path)
        {
            try { File.WriteAllBytes(path, EditorCapture.Render(Field<Camera>(battle, "battleCamera"), 1920, 1080)); }
            catch (Exception error) { Log("Boss screenshot unavailable: " + error.Message); }
        }

        static void PlaceBest(DefenseBattle battle, int robot)
        {
            var sim = battle.Simulation; var spec = battle.RobotDefinition(robot).stats;
            // Points every half unit along the roads: the corners alone are just the two ends on Stage 1's straight road.
            var samples = sim.Setup.Routes.SelectMany(r => r.Points.Zip(r.Points.Skip(1), (a, b) => (a, b)))
                .SelectMany(s => Enumerable.Range(0, Mathf.CeilToInt(System.Numerics.Vector2.Distance(s.a, s.b) * 2) + 1)
                    .Select(i => System.Numerics.Vector2.Lerp(s.a, s.b, Mathf.Clamp01(i / Mathf.Max(1, System.Numerics.Vector2.Distance(s.a, s.b) * 2)))))
                .ToArray();
            var candidates = new System.Collections.Generic.List<System.Numerics.Vector2>();
            for (float x = sim.Setup.Min.X + .5f; x < sim.Setup.Max.X; x += 1)
                for (float z = sim.Setup.Min.Y + .5f; z < sim.Setup.Max.Y; z += 1)
                {
                    var p = new System.Numerics.Vector2(x, z);
                    if (sim.PlacementError(spec, p) == null) candidates.Add(p);
                }
            // The tank stands on the road: its middle line too, as the grid may miss a narrow road.
            if (spec.role == RobotRole.Tank) candidates.AddRange(samples.Where(q => sim.PlacementError(spec, q) == null));
            // A tank stands where its shield holds the road the other robots cover most (as the 2-6 lines tell the player).
            float Score(System.Numerics.Vector2 p) => spec.role != RobotRole.Tank ? samples.Count(q => System.Numerics.Vector2.Distance(p, q) <= spec.range) :
                samples.Where(q => System.Numerics.Vector2.Distance(p, q) <= spec.blockRadius)
                    .Sum(q => sim.Robots.Count(r => r.Spec.role != RobotRole.Tank && System.Numerics.Vector2.Distance(r.Position, q) <= r.Range));
            var best = candidates.OrderByDescending(Score).First();
            if (sim.WaveIndex == 0 && battle.Tutorial && battle.Tutorial.EditorStep?.stepId == "B02")
            {
                var point = new Vector3(best.X, 0, best.Y);
                var camera = Field<Camera>(battle, "battleCamera");
                var eventSystem = Field<EventSystem>(battle, "eventSystem");
                var hits = new System.Collections.Generic.List<RaycastResult>();
                eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = camera.WorldToScreenPoint(point) }, hits);
                Require(hits.Count == 0, "Robot placement point is blocked by UI: " + string.Join(",", hits.Select(h => h.gameObject.name)));
                Require(battle.Tutorial.AllowsWorldPoint(point), "Robot placement point is outside the tutorial click area");
            }
            Require(battle.PlaceRobot(robot, new Vector3(best.X, 0, best.Y)), "Could not place warrior");
        }
    }
}
