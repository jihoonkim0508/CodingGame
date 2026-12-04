using System;
using System.IO;
using System.Linq;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// GameData/*.md tables: × and x counts, spaces, '-', increments in brackets, unknown names, derived columns, and the x → × fix.
static class GameDataCheck
{
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    // Award.md against the lessons' code (LessonCodes): a session started at each wave as the game starts it (the stock the
    // earlier clears gave, DefenseSimulation's own carry-over between stages) has every block and robot the wave's taught
    // code uses, and from Stage 2 on a clear hands out no block the next wave's code does not use.
    // hints: the same for GameData/Hint.md's code (the hint button's, per wave and robot) instead: every wave has a row, its
    // code reads back, uses only what is unlocked by then and names no robot the player does not have; at a lesson wave (an
    // odd wave before the stage's last) the robot the lesson teaches gets the lesson's code.
    static void Unlocks(GameDataTables real, bool hints = false)
    {
        RobotStock[] Robots(GameDataTables.Award a) => a.Robots.Select(r => new RobotStock { role = r.role, count = r.count }).ToArray();
        BlockStock[] Blocks(GameDataTables.Award a) => a.Blocks.Select(b => new BlockStock { kind = b.kind, count = b.count }).ToArray();
        var start = real.Awards.Single(a => a.Stage == 0);
        var lessons = real.Awards.Where(a => a.Stage > 0).Select(a => new WaveLesson { stage = a.Stage, wave = a.Wave, topic = a.Stage + "-" + a.Wave,
            robots = a.Stage == 1 && a.Wave == 1 ? Robots(start) : Array.Empty<RobotStock>(), blocks = a.Stage == 1 && a.Wave == 1 ? Blocks(start) : Array.Empty<BlockStock>(),
            rewardRobots = Robots(a), rewards = Blocks(a) }).ToArray();
        int waves = 0;
        for (int stage = 1; stage <= DefenseCurriculum.StageCount; stage++)
            for (int wave = 1; wave <= LessonCodes.Waves(stage); wave++, waves++)
            {
                Require(real.Groups.Any(g => g.Stage == stage && g.Wave == wave) && real.Groups.Where(g => g.Stage == stage).Max(g => g.Wave) == LessonCodes.Waves(stage),
                    $"Balance.md: stage {stage} has {LessonCodes.Waves(stage)} waves");
                var sim = new DefenseSimulation(new BattleSetup { PlayerFlow = true, Stage = stage, InitialWave = wave - 1, PreviousStageRewards = true,
                    Progression = new DefenseProgression { lessons = lessons }, Min = new System.Numerics.Vector2(-20, -10), Max = new System.Numerics.Vector2(20, 10),
                    ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
                    Routes = new[] { new Route(new[] { new System.Numerics.Vector2(-10, 0), new System.Numerics.Vector2(10, 0) }, 1) },
                    Waves = Enumerable.Range(0, wave).Select(_ => new[] { new SpawnGroup { Enemy = new EnemySpec(), Count = 1, Interval = 1 } }).ToArray() });
                var plan = LessonCodes.At(stage, wave);
                if (hints)
                {
                    Require(real.Hints.TryGetValue((stage, wave), out var hint), $"Hint.md: no row for {stage}-{wave}");
                    Require(hint.Melee != null, $"Hint.md {stage}-{wave}: the melee robot has no hint");
                    Require(sim.RobotAvailable(RobotRole.Ranged) == (hint.Ranged?.Length ?? 0), $"Hint.md {stage}-{wave}: {sim.RobotAvailable(RobotRole.Ranged)} shooters in stock, {hint.Ranged?.Length ?? 0} with a hint");
                    // A robot whose taught code changes at this wave (its lesson; a free wave's given code) gets that code.
                    var last = wave > 1 ? LessonCodes.At(stage, wave - 1) : stage > 1 ? LessonCodes.At(stage - 1, LessonCodes.Waves(stage - 1)) : new LessonCodes.Plan();
                    if (LessonCodes.Lesson(stage, wave))
                        Require((plan.Melee == last.Melee || hint.Melee == plan.Melee) && (plan.Tank == last.Tank || hint.Tank == plan.Tank) && (plan.Board == last.Board || hint.Board == plan.Board) &&
                            (hint.Ranged ?? new string[0]).Select((c, n) => plan.For(RobotRole.Ranged, n) == last.For(RobotRole.Ranged, n) || c == plan.For(RobotRole.Ranged, n)).All(same => same),
                            $"Hint.md {stage}-{wave}: the robot this lesson teaches is hinted the code the lesson teaches (LessonCodes)");
                    plan = hint;
                }
                var used = new System.Collections.Generic.HashSet<BlockKind>();
                // The team board's names, shared by every robot's code; each code reads back as the Python it was written as.
                PythonTreeCompiler.Shared shared = null;
                if (plan.Board != null) Require(PythonTreeCompiler.CompileBoard(DefenseTeamBoard.Parse(plan.Board), out shared) != null && DefenseTeamBoard.Text(DefenseTeamBoard.Parse(plan.Board)).Trim() == plan.Board.Trim(), $"{stage}-{wave}: the board's code does not read back");
                foreach (var (role, code) in (plan.Ranged ?? new string[0]).Distinct().Select(c => ((RobotRole?)RobotRole.Ranged, c))
                    .Concat(new (RobotRole?, string)[] { (RobotRole.Melee, plan.Melee), (RobotRole.Tank, plan.Tank), (null, plan.Board) }))
                {
                    if (code == null) continue;
                    if (role != null) Require(sim.RobotAvailable(role.Value) > 0, $"{stage}-{wave}: no {role} robot in stock for its code");
                    var blocks = PythonTreeParser.Parse(code);
                    // A comments-only hint (no code is best: 2-6 ~ 3-1's tank) has no lines to read back.
                    if (role != null && blocks.Count > 0) Require(PythonTreeCompiler.Compile("robot", blocks, shared) == "def robot():\n" + string.Concat(code.Split('\n').Select(l => "    " + l + "\n")), $"{stage}-{wave}: {role}'s code does not read back as written");
                    // A taught answer is never warned as aiming at a gone target (PythonTreeCompiler.StaleLoop).
                    if (role != null) Require(!PythonTreeCompiler.HasStaleEnemyLoop(blocks), $"{stage}-{wave}: {role}'s taught code is warned as a stale-target loop");
                    foreach (var kind in DefenseProgression.Used(blocks))
                    { used.Add(kind); Require(sim.Available(kind) > 0, $"{stage}-{wave}: {(role?.ToString() ?? "the board")}'s code uses {DefenseProgression.Label(kind)}, which is still locked"); }
                }
                // What the clear before this wave gave (the stage before's last clear for a stage's first wave).
                var before = wave > 1 ? real.Awards.Single(a => a.Stage == stage && a.Wave == wave - 1) : stage > 1 ? real.Awards.Single(a => a.Stage == stage - 1 && a.Wave == LessonCodes.Waves(stage - 1)) : start;
                if (!hints && stage > 1 && !(stage == 2 && wave == 1))
                    foreach (var (kind, _) in before.Blocks)
                        Require(used.Contains(DefenseProgression.Canonical(kind)), $"{stage}-{wave}: the clear before it gives {DefenseProgression.Label(kind)}, which this wave's code does not use");
            }
        Console.WriteLine(hints ? $"GameData hints: {waves} waves, every robot's hint code reads back as written and uses only the blocks and robots owned by then"
            : $"GameData unlocks: {waves} waves, each wave's stock covers its taught code and each clear gives only what the next wave uses");
    }
    // The campaign's rules scale no enemy: Balance.md's health and speed are the game's (they were multiplied by a stage and
    // wave curve the table did not show).
    static void Unscaled(string asset)
    {
        var lines = File.ReadAllLines(asset).SkipWhile(l => l != "  rules:").Skip(1).TakeWhile(l => l.StartsWith("    ")).Select(l => l.Trim()).ToArray();
        float Value(string name) => float.Parse(lines.Single(l => l.StartsWith(name + ": ")).Substring(name.Length + 2), System.Globalization.CultureInfo.InvariantCulture);
        Require(new[] { "healthLinear", "healthQuadratic", "speedLinear", "speedQuadratic" }.All(n => Value(n) == 0) &&
            new[] { "fastHealth", "tankHealth", "fastSpeed", "tankSpeed", "healerHealth", "healerSpeed", "queueHealth", "stackHealth", "queueSpeed", "stackSpeed" }.All(n => Value(n) == 1) &&
            lines.SkipWhile(l => l != "waveMultipliers:").Skip(1).TakeWhile(l => l.StartsWith("- ")).All(l => l == "- 1"),
            "the campaign's rules scale enemies: Balance.md's numbers would not be the game's");
        Console.WriteLine("GameData: the campaign scales no enemy (Balance.md's health and speed are the game's)");
    }
    public static void Run()
    {
        const string award = "# 보상\r\n\r\n| S-W | 로봇 | 블록 | 해금 |\r\n|:-:|:-:|:-:|:-:|\r\n" +
            "| start | 근접 로봇 ×1 | slash() × 1 |  |\r\n" +
            "| 1-1 | 근접 로봇 x 2 | while True ×2, 변수 = 값 X1, get_pos_x() ×1 | 배속 |\r\n" +
            "| 1-2 | - | - | - |\r\n" +
            "| 1-3 | | 순간이동() ×1 | |\r\n\r\n" +
            "| S-W | 시작 코인 | 처치당 | 처치 코인 (전멸 시) |\r\n|:-:|-:|-:|-:|\r\n| 1-1 | 100 | 5 | 20 |\r\n| 1-2 | - | 5 | 15 |\r\n";
        const string balance = "> Level 1\n> \n> | 종류 | 피해 | 공격 간격(초) | DPS | 사거리 |\n> |:-:|:-:|:-:|:-:|:-:|\n" +
            "> | 원거리 로봇 | 16 (−16) | 2.4 (−3.6) | 6.67 (+1.34) | 7 |\n\n> Level 2\n> \n> | 종류 | 피해 | 공격 간격(초) | DPS | 사거리 |\n> |:-:|:-:|:-:|:-:|:-:|\n" +
            "> | 원거리 로봇 | 19 | 2.4 | 8 | - |\n\n" +
            "| S-W | 종류 | 총 출현 수 | 출현(초) | 스폰 간격(초) | 체력 | 속도 | 마지막 출현(초) |\n|:-:|:-:|-:|-:|-:|-:|-:|-:|\n" +
            "| 1-1 | 일반 | 2 (+1) | 1 | 2 | 14 | 1.4 | 3 |\n| 1-1 | 탱커병 (보스) | 1 | 졸개 처치 후 | - | 50 | 1 | 졸개 처치 후 |\n" +
            "| 1-2 | 빠른 적 | 3 | 0 | 1.5 | 9 (−1) | 2 | 4 |\n";
        var data = GameDataTables.Parse(award, balance, 1.2f);
        var start = data.Awards.Single(a => a.Stage == 0);
        Require(start.Robots.SequenceEqual(new[] { (RobotRole.Melee, 1) }) && start.Blocks.SequenceEqual(new[] { (BlockKind.Slash, 1) }), "start row with '× 1' spaced");
        var first = data.Awards.Single(a => a.Stage == 1 && a.Wave == 1);
        Require(first.Robots.SequenceEqual(new[] { (RobotRole.Melee, 2) }), "x as the count sign reads as ×");
        Require(first.Blocks.SequenceEqual(new[] { (BlockKind.While, 2), (BlockKind.DeclareVariable, 1), (BlockKind.PositionX, 1) }), "while True, 변수 = 값 X1, get_pos_x() with its x kept");
        Require(data.Awards.Single(a => a.Wave == 2).Blocks.Count == 0 && data.Awards.Single(a => a.Wave == 2).Robots.Count == 0, "'-' is nothing");
        Require(data.Errors.Count == 1 && data.Errors[0].StartsWith("8줄") && data.Errors[0].Contains("순간이동()"), "unknown block named with its line: " + string.Join(" / ", data.Errors));
        Require(data.CoinRows.Single(c => c.Wave == 1).Start == 100 && data.CoinRows.Single(c => c.Wave == 2).Start == -1, "start coins, '-' carries over");
        var shooter = data.Robots.Single();
        Require(shooter.Role == RobotRole.Ranged && shooter.Damage == 16 && shooter.Interval == 2.4f && shooter.Range == 7, "Level 1 numbers without their increments");
        Require(data.Groups.Count == 3 && data.Groups[0].Count == 2 && data.Groups[1].Boss && data.Groups[1].Enemy == "Heavy" && data.Groups[1].Delay == 0 &&
            data.Groups[2].Enemy == "Runner" && data.Groups[2].Health == 9, "enemy groups, the boss after its minions");
        // Level 2's 19 against 16 × 1.2 = 19.2; 1-2's last at 4 against 0 + 1.5 × 2 = 3; 1-1 at 20 coins against 3 × 5.
        Require(data.Warnings.Count == 3 && data.Warnings.Any(w => w.Contains("Level 2") && w.Contains("19.2")) &&
            data.Warnings.Any(w => w.Contains("마지막 출현 4")) && data.Warnings.Any(w => w.StartsWith("12줄") && w.Contains("처치 코인 20")), "derived columns: " + string.Join(" / ", data.Warnings));
        string fixedAward = GameDataTables.FixTimes(award);
        Require(fixedAward == award.Replace("근접 로봇 x 2", "근접 로봇 × 2").Replace("값 X1", "값 ×1"), "x → × touches the count signs only: " + fixedAward);
        // Hint.md: a row's cells name the codes under `### name`; an unknown name and a code that does not parse are errors.
        var hinted = GameDataTables.Parse(award, balance, 1.2f, "| S-W | 근접 로봇 | 원거리 로봇 A | 원거리 로봇 B | 탱커 로봇 | 라이브러리 |\n|:-:|:-:|:-:|:-:|:-:|:-:|\n| 1-1 | 베기 | 쏘기 | - | 없는 코드 | - |\n\n" +
            "### 베기\n\n```python\nwhile True:\n    slash()\n```\n\n### 쏘기\n```python\nshoot(\n```\n");
        Require(hinted.Hints[(1, 1)].Melee == "while True:\n    slash()" && hinted.Hints[(1, 1)].Ranged.Length == 1 && hinted.Hints[(1, 1)].Tank == null && hinted.Hints[(1, 1)].Board == null &&
            hinted.Errors.Count(e => e.StartsWith("Hint.md")) == 2 && hinted.Errors.Any(e => e.Contains("없는 코드")) && hinted.Errors.Any(e => e.Contains("'쏘기'")), "hint rows and their errors: " + string.Join(" / ", hinted.Errors));
        Require(GameDataTables.FixTimes("Level x 2 없음\n| a | max2 | box x |\n") == "Level x 2 없음\n| a | max2 | box x |\n", "x outside tables or inside names kept");
        // The real files parse without errors.
        string root = Path.Combine(AppContext.BaseDirectory, "../../../../../GameData");
        if (Directory.Exists(root))
        {
            var real = GameDataTables.Parse(File.ReadAllText(Path.Combine(root, "Award.md")), File.ReadAllText(Path.Combine(root, "Balance.md")), 1.2f, File.ReadAllText(Path.Combine(root, "Hint.md")));
            Require(real.Errors.Count == 0, "GameData errors: " + string.Join(" / ", real.Errors));
            Console.WriteLine("GameData: " + real.Awards.Count + " award rows, " + real.Groups.Count + " groups, warnings: " + (real.Warnings.Count == 0 ? "none" : string.Join(" / ", real.Warnings)));
            Unlocks(real);
            Unlocks(real, true);
            Unscaled(Path.Combine(root, "../Assets/!_Project/Defense/Tutorial/Stage1/StageOneCampaign.asset"));
        }
        Console.WriteLine("GameData checks passed");
    }
}
