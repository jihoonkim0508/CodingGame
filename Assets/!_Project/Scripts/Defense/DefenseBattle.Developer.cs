using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense
{
    public sealed partial class DefenseBattle
    {
        public bool DeveloperMode { get; private set; }
        // The developer panel (F1) and the balance window (F2) are for the team only: developer rights (GameFlow.Developer).
        public static bool DeveloperTools => GameFlow.Developer;
        // The guided lessons: on in normal play, off with developer rights; the F1 panel's 튜토리얼 button picks for the game's run.
        public static bool? TutorialChoice;
        public static bool TutorialDefault => TutorialChoice ?? !GameFlow.Developer;
        // F2 balance window (developer rights): a stage-wave's enemy groups (count, delay, interval, health, speed, core damage,
        // as the campaign asset has them before the stage's scaling) changed by hand, for the battle under way and every battle
        // until the game quits; null gives the authored ones back.
        public sealed class GroupEdit { public int count, leak; public float delay, interval, health, speed; }
        static readonly Dictionary<(int stage, int wave, int group), GroupEdit> waveEdits = new Dictionary<(int, int, int), GroupEdit>();
        DefenseDevWindow devWindow;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBalance() { waveEdits.Clear(); TutorialChoice = null; }
        public static bool WaveGroupEdited(int stage, int wave, int group) => waveEdits.ContainsKey((stage, wave, group));
        // A stage's waves as authored, with the edits made in F2.
        internal static SpawnGroup[][] ReadWaves(DefenseCampaignDefinition content, int stage) => content.ReadWaves(stage).Select((groups, wave) =>
        {
            for (int i = 0; i < groups.Length; i++)
                if (waveEdits.TryGetValue((stage, wave, i), out var e))
                {
                    var g = groups[i]; g.Count = e.count; g.Delay = e.delay; g.Interval = e.interval;
                    g.Enemy.health = e.health; g.Enemy.speed = e.speed; g.Enemy.leakDamage = e.leak;
                }
            return groups;
        }).ToArray();
        // Kept for every later battle of that stage-wave; outside a battle (the F2 window on the stage map) this is all of it.
        public static void StoreWaveGroup(int stage, int wave, int group, GroupEdit edit)
        {
            if (edit != null && (edit.count < 1 || !(edit.delay >= 0) || !(edit.interval > 0) || !(edit.health > 0) || !(edit.speed > 0) || edit.leak < 1))
                throw new ArgumentException("수 1 이상, 출현 0 이상, 간격·체력·속도 0보다 크게, 코어 피해 1 이상");
            if (edit == null) waveEdits.Remove((stage, wave, group)); else waveEdits[(stage, wave, group)] = edit;
        }
        // True when the battle takes it now (DefenseSimulation.SetWaveGroups).
        public bool SetWaveGroup(int stage, int wave, int group, GroupEdit edit)
        {
            StoreWaveGroup(stage, wave, group, edit);
            bool now = Simulation.SetWaveGroups(stage, wave, ReadWaves(campaign, stage)[wave]);
            SyncViews(0); RefreshHUD();
            Trace(edit == null ? $"balance {stage}-{wave + 1} group {group + 1} authored" :
                $"balance {stage}-{wave + 1} group {group + 1}: x{edit.count} at {edit.delay}s every {edit.interval}s hp {edit.health} speed {edit.speed} leak {edit.leak}" + (now ? "" : " (from the wave's next start)"));
            return now;
        }

        // F1 panel (developer rights): "1-3.C05" opens that lesson line ("1-3" at its first) on a wave built from the wave
        // table (WaveSetupTable, SetUpWave), nothing replayed. A line of the preparation opens on the wave's start, the robots
        // the table has for the wave before it (what the player brings in), the lesson at the line (an action whose target is
        // not up yet steps back, TutorialDirector.JumpWhenBegun). A line once the battle is under way opens on the wave as
        // the table has it at 전투 시작, the battle run headless until the line comes (TutorialDirector.JumpFromTable),
        // enemies in mid-battle too. The lessons are on for it, on a cleared stage too. Returns a notice, or null; the notice
        // shows on the HUD too.
        public string DeveloperJump(string id)
        {
            if (!DeveloperTools || !tutorial) return "개발자 권한이 없습니다.";
            var parts = (id ?? "").Trim().Split('.');
            var sequence = tutorial.Sequences.FirstOrDefault(s => s && s.sequenceId == parts[0]);
            if (!sequence) return "없는 시퀀스: " + parts[0];
            int step = parts.Length > 1 ? Array.FindIndex(sequence.steps, s => s.stepId == parts[1]) : 0;
            if (step < 0) return "없는 대사 ID: " + id;
            SetDeveloperMode(false);
            bool inBattle = InBattle(sequence, step);
            string missing = SetUpWave(sequence.stage, sequence.wave, inBattle, null, true);
            if (!inBattle) { tutorial.JumpWhenBegun(sequence.sequenceId, step); return Notice(missing); }
            HidePlacement();
            Simulation.Start();
            tutorial.JumpFromTable(sequence, step);
            Simulation.Events.RemoveAll(e => e.Kind != "drop"); // only this wave's block drops are still on the ground
            SyncViews(0); RefreshHUD();
            Trace($"jump {id} at tick {Simulation.Ticks}, {Simulation.Phase}");
            return Notice(missing);
        }
        // A line the lesson reaches once the battle is under way: it or a line before it waits on a battle's signal (a
        // trigger), or a line before it starts the battle.
        static bool InBattle(TutorialSequence sequence, int step) =>
            sequence.steps.Take(step + 1).Any(s => !string.IsNullOrWhiteSpace(s.trigger)) ||
            sequence.steps.Take(step).Any(s => s.completionSignal == TutorialSignals.BattleStarted || (s.targetKeys ?? Array.Empty<string>()).Contains("Battle.Start"));
        // F1 panel's S-W Go ("2-4"): that stage-wave's preparation ('해당 s-w의 대기로') with the wave before it's row of the
        // table placed, what stands there after it (2026-12-05, 'S-W 이동 기능은 이전캐시 불러오도록'; was bare, 12-03): the stock
        // the waves before it give, the battle not started, the lessons left on or off as they are ('onoff를 이 기능이 건드리면
        // 안돼'). A stage's first wave has nothing placed.
        public string DeveloperGoToWave(string id)
        {
            if (!DeveloperTools || Simulation == null) return "개발자 권한이 없습니다.";
            if (!WaveId(id, out int s, out int w)) return "없는 스테이지-웨이브: " + id;
            var options = (Simulation.Options ?? new DefenseTestOptions()).Copy();
            SetDeveloperMode(false);
            string missing = SetUpWave(s, w, false, options);
            return Notice(s + "-" + w + " 대기로 이동" + (w > 1 ? $" · {s}-{w - 1} 캐시" : "") + (missing == null ? "" : " · " + missing));
        }
        bool WaveId(string id, out int s, out int w)
        {
            var parts = (id ?? "").Trim().Split('-'); s = w = 0;
            return parts.Length == 2 && int.TryParse(parts[0], out s) && int.TryParse(parts[1], out w) &&
                s >= 1 && s <= Math.Min(campaign.stages.Length, PrototypeLastStage) && w >= 1 && w <= campaign.stages[s - 1].waves.Length;
        }
        // DevTest's stage-wave jump ("2-4"): the wave's preparation with what the table has the player bring in, its lesson
        // from its first line. Returns a notice, or null.
        public string DeveloperJumpWave(string id)
        {
            if (!DeveloperTools || !tutorial) return "개발자 권한이 없습니다.";
            if (!WaveId(id, out int s, out int w)) return "없는 스테이지-웨이브: " + id;
            var lesson = tutorial.Sequences.FirstOrDefault(q => q && q.enabled && q.stage == s && q.wave == w && q.entryPhase == TutorialEntryPhase.Preparation && q.steps.Length > 0);
            if (lesson) return DeveloperJump(lesson.sequenceId);
            SetDeveloperMode(false);
            return Notice(SetUpWave(s, w, false, null));
        }
        // F1 panel's 캐싱 불러오기: this stage-wave as the table has it at 전투 시작, robots placed and their code in (the user:
        // '로봇 배치랑 코드입력까지 되어있는 상태'), the lessons kept on or off as they are; the wave's own lessons count as done,
        // so they do not start over the robots placed.
        public string DeveloperLoadCache()
        {
            if (!DeveloperTools || Simulation == null || !tutorial) return "개발자 권한이 없습니다.";
            int s = Simulation.Setup.Stage, w = Simulation.WaveIndex + 1;
            var options = Simulation.Options.Copy();
            SetDeveloperMode(false);
            string missing = SetUpWave(s, w, true, options);
            tutorial.JumpFromTable(null, 0);
            return Notice(s + "-" + w + " 캐시 불러옴" + (missing == null ? "" : " · " + missing));
        }
        // The F1 panel closes with the jump (SetDeveloperMode(false)), its notice line with it: the HUD's status line keeps it.
        string Notice(string text) { if (text != null) Tell(text); return text; }
        public static WaveSetupTable LoadWaveTable() => Resources.Load<TextAsset>(WaveSetupTable.Resource) is TextAsset text ? JsonUtility.FromJson<WaveSetupTable>(text.text) : new WaveSetupTable();
        // The stage-wave set up afresh with the stock the waves before it give (BattleSetup.PreviousStageRewards), then the
        // table's row placed: ready, the wave's own (at 전투 시작, coins too); else the wave before it's (what stands at its
        // preparation; the first wave's has nothing). Placed in the simulation, not by PlaceRobot, so the lessons' placement
        // rules (1-1's lit cell) never refuse it. options: null for the setup's own; lesson: those with the lessons on. Returns what
        // could not be set up, or null.
        string SetUpWave(int s, int w, bool ready, DefenseTestOptions options, bool lesson = false)
        {
            stage = s;
            var setup = MakeSetup(campaign, s); setup.InitialWave = w - 1; setup.PreviousStageRewards = true;
            if (options != null) setup.TestOptions = options;
            if (lesson) { setup.TestOptions = setup.TestOptions.Copy(); setup.TestOptions.tutorial = true; }
            ResetSession(setup);
            if (!ready && w == 1) return null;
            var row = LoadWaveTable().Find(s, ready ? w : w - 1);
            if (row == null) return $"캐시 표에 {s}-{(ready ? w : w - 1)} 없음";
            var sim = Simulation; var problems = new List<string>(); var codes = new List<(RobotState bot, string role, string code)>();
            if (!string.IsNullOrWhiteSpace(row.board))
                try { sim.ApplyBoard(DefenseTeamBoard.Parse(row.board)); }
                catch (FormatException error) { problems.Add("라이브러리: " + error.Message); }
            foreach (var r in row.robots ?? Array.Empty<WaveRobot>())
            {
                int index = Enum.TryParse(r.role, out RobotRole role) ? Array.FindIndex(robots, d => d.stats.role == role) : -1;
                if (index < 0) { problems.Add("없는 로봇 " + r.role); continue; }
                if (sim.RobotAvailable(role) < 1) sim.AddRobots(role, 1);
                var bot = sim.Place(robots[index].stats, index, new Point(r.x, r.y), out var error);
                if (bot == null) { problems.Add($"{r.role} ({r.x}, {r.y}): {error}"); continue; }
                // ponytail: the level is set, not bought, so recalling it refunds nothing (UpgradeCostPaid 0); fine for a dev jump.
                bot.Level = Math.Max(1, Math.Min(r.level, bot.LevelCap)); bot.Guard = bot.MaxGuard;
                if (!string.IsNullOrWhiteSpace(r.code)) codes.Add((bot, r.role, r.code));
                SpawnRobotView(bot);
            }
            // The codes once every robot stands, again while one more goes in: a code that calls another robot's def (defs are
            // global) goes in after that robot's, wherever the row has it (2026-12-05: stage 4's third shooter has shoot_target()).
            for (int left = -1; codes.Count > 0 && codes.Count != left;)
            {
                left = codes.Count; var errors = new List<string>();
                foreach (var (bot, role, code) in codes.ToArray())
                    try
                    {
                        var blocks = CodingGame.BlockCoding.PythonTreeParser.Parse(code, out string name);
                        sim.ApplyProgram(bot.Id, name ?? DefenseCodeEditor.DefaultName(sim, bot.Id), blocks); codes.Remove((bot, role, code));
                    }
                    catch (FormatException error2) { errors.Add($"{role} 코드: {error2.Message}"); }
                if (codes.Count == left) problems.AddRange(errors);
            }
            if (ready) sim.SetCoins(row.coins);
            SyncViews(0); RefreshHUD();
            return problems.Count == 0 ? null : string.Join(" · ", problems);
        }
        public void ToggleDeveloper()
        {
            if (!TutorialAllows("Battle.ToggleDeveloper")) return;
            SetDeveloperMode(!DeveloperMode);
            ReportTutorialAction("Battle.ToggleDeveloper", "TargetClicked");
        }
        void SetDeveloperMode(bool on)
        {
            inventoryUI.Close(); codeEditor.Close(); CancelPlacement(); DeveloperMode = on;
            developerRoot.SetActive(on); playerHUD.SetVisible(!on);
        }
        // F1 panel: granted the way a wave's supply grants blocks, so a recorded play replays it; a restart locks them again.
        public string DeveloperUnlockBlocks()
        {
            if (!DeveloperTools || Simulation == null) return "개발자 권한이 없습니다.";
            int count = 0;
            foreach (var kind in DefenseProgression.ItemKinds) if (Simulation.Available(kind) == 0) { Simulation.AddBlocks(kind, 1); count++; }
            RefreshHUD();
            return Notice(count == 0 ? "블록이 모두 해금되어 있습니다." : $"블록 {count}종 해금");
        }
        // F1 panel: a press grants one robot of that kind, up to 50 in stock (as a reward grants it, so a recorded play replays it).
        public const int DeveloperRobotMax = 50;
        public string DeveloperGrantRobot(int index)
        {
            if (!DeveloperTools || Simulation == null || index < 0 || index >= robots.Length) return "개발자 권한이 없습니다.";
            var role = robots[index].stats.role;
            Simulation.RobotInventory.TryGetValue(role, out int have);
            if (have >= DeveloperRobotMax) return Notice($"{robots[index].displayName}: 최대 {DeveloperRobotMax}대");
            Simulation.AddRobots(role, 1); RefreshHUD();
            return Notice($"{robots[index].displayName} 지급 · 보유 {have + 1}대");
        }
        void RefreshDeveloperPanel(bool ended)
        {
            string phase = Simulation.Phase == BattlePhase.Ready ? "준비" : Simulation.Phase == BattlePhase.Running ? "전투 중" :
                Simulation.Phase == BattlePhase.Paused ? "일시정지" : Simulation.Phase == BattlePhase.Reward ? "보상 수령 대기 · F1 사용자 화면" : Simulation.Phase == BattlePhase.Victory ? "방어 성공" : "방어 실패";
            header.text = $"WAVE {Simulation.WaveIndex + 1:00} / {Simulation.Setup.Waves.Length:00}    |    CORE {Simulation.BaseHealth:00}    |    KILL {Simulation.Kills:00}  LEAK {Simulation.Leaks:00}";
            stateText.text = $"{phase}   ·   {Simulation.Time:0.0}s   ·   적 {Simulation.Enemies.Count}   ·   로봇 {Simulation.Robots.Count}/{Simulation.Setup.RobotLimit}";
            pauseLabel.text = Simulation.Phase == BattlePhase.Paused ? "재개" : "일시정지";
            speedLabel.text = "x" + BattleSpeed; // as the HUD's (2026-12-05, '배속은 x1 x2 x3 이렇게 해줘'; was 1x)
            startButton.interactable = Simulation.Phase == BattlePhase.Ready;
            pauseButton.interactable = Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused;
            speedButton.interactable = SpeedUnlocked &&
                (Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused);
            for (int i = 0; i < robotButtons.Length; i++)
                developerRobotLabels[i].text = robots[i].displayName + " 지급";
            var bot = Simulation.FindRobot(selected);
            removeButton.interactable = bot != null && Simulation.CanPrepare;
            if (bot != null)
            {
                string control = bot.Program == null || bot.Program.IsEmpty ? "빈 로봇 · 코드 필요" : bot.Program.Fault == null ? "코드: " + bot.Program.Name : "코드 중지: " + bot.Program.Fault;
                if (bot.Program != null && !bot.Program.IsEmpty) control += bot.Program.Running ? " · 실행 중" : $" · 실행 {bot.Program.CompletedRuns}번 끝";
                string attacks = $"공격 {bot.ActionsThisWave}회";
                selectionText.text = $"{robots[bot.DefinitionIndex].displayName}  #{bot.Id}\n\n사거리 {bot.Range:0.00}    피해 {bot.Damage:0.##}\n공격 간격 {bot.Interval:0.00}s\n\n{ActionName(bot.Action)}\n{control}\n실행 {bot.Executions}회 · {attacks}" + (bot.Spec.role == RobotRole.Tank ? $" · 가드 {bot.Guard:0}/{bot.MaxGuard:0}" : "");
            }
            else if (palette >= 0) selectionText.text = robots[palette].displayName + "\n\n자유 배치 중\n초록: 설치 가능\n빨강: 설치 불가\n\n로봇: 경로 밖\n\n클릭 설치 / 우클릭 취소";
            else selectionText.text = "로봇 클릭: 코드 편집\nSPACE 일시정지 / 재개"; // Space no longer starts the battle (2026-12-04)
            resultPanel.SetActive(ended);
            if (ended)
            {
                HidePlacement();
                resultText.text = (Simulation.Phase == BattlePhase.Victory ? "DEFENSE COMPLETE\n방어 성공" :
                    Simulation.ObjectiveFailed ? "MINIONS ESCAPED\n보스 등장 전 작은 오류 코드 방어 실패" : "CORE LOST\n방어 실패") +
                    $"\n\n처치 {Simulation.Kills} · 돌파 {Simulation.Leaks}\n상단 초기화로 다시 시작";
            }
        }
    }
}
