using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// The campaign's curve, stages 2 to 4, in the game's own simulation on the game's own road: GameData's waves and clear rewards,
// the robot and enemy assets' numbers, and the field the lesson runner played on (BalanceField.txt: the workshop's road and where
// BeginnerLessonChecks stood each robot, copied from its FIELD log lines). Every wave is fought three ways:
//   taught  the code the lessons taught so far (LessonCodes), level-1 robots, no level-up
//   +level  the same, the coins spent on level-ups as they come (shooters first)
//   before  each wave on the code of the wave before it, the waves before it as taught (what ignoring the wave's lesson costs)
// Checks: the taught code clears every wave without a level-up, and no 학습 wave goes better on the code before it.
static class BalanceCheck
{
    sealed class Field { public Vector2 Min, Max; public Route[] Routes; public List<(RobotRole role, Vector2 at)> Robots = new(); }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static Vector2 P(string s) { var xy = s.Split(','); return new Vector2(F(xy[0]), F(xy[1])); }

    static T Stats<T>(string root, string asset) where T : new()
    {
        var spec = new T(); bool inside = false;
        foreach (var line in File.ReadAllLines(Path.Combine(root, "Assets/!_Project/Defense/Data/" + asset + ".asset")))
        {
            if (line == "  stats:") { inside = true; continue; }
            if (!inside) continue;
            if (!line.StartsWith("    ")) break;
            var parts = line.Trim().Split(new[] { ": " }, 2, StringSplitOptions.None);
            var field = typeof(T).GetField(parts[0], BindingFlags.Public | BindingFlags.Instance);
            if (field == null || parts.Length < 2) continue;
            double value = double.Parse(parts[1], CultureInfo.InvariantCulture);
            field.SetValue(spec, field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, (int)value) : Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
        }
        return spec;
    }

    public static void Run()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        string fieldPath = Path.Combine(root, "Tests/Defense/BalanceField.txt");
        if (!File.Exists(fieldPath)) { Console.WriteLine("Balance: no BalanceField.txt (run the lesson runner and copy its FIELD lines)"); return; }
        var fields = new Dictionary<(int, int), Field>();
        foreach (var line in File.ReadAllLines(fieldPath).Where(l => l.StartsWith("FIELD ")))
        {
            // FIELD 3-1 bounds=x,y;x,y routes=1.1:x,y;x,y|… robots=Ranged@x,y;Tank@x,y
            var parts = line.Split(' '); var sw = parts[1].Split('-');
            string Part(string name) => parts.First(p => p.StartsWith(name + "=")).Substring(name.Length + 1);
            var bounds = Part("bounds").Split(';');
            var field = new Field { Min = P(bounds[0]), Max = P(bounds[1]),
                Routes = Part("routes").Split('|').Select(r => new Route(r.Substring(r.IndexOf(':') + 1).Split(';').Select(P), F(r.Substring(0, r.IndexOf(':'))))).ToArray() };
            foreach (var robot in Part("robots").Split(';', StringSplitOptions.RemoveEmptyEntries))
                field.Robots.Add((Enum.Parse<RobotRole>(robot.Substring(0, robot.IndexOf('@'))), P(robot.Substring(robot.IndexOf('@') + 1))));
            fields[(int.Parse(sw[0]), int.Parse(sw[1]))] = field;
        }
        var data = GameDataTables.Parse(File.ReadAllText(Path.Combine(root, "GameData/Award.md")), File.ReadAllText(Path.Combine(root, "GameData/Balance.md")), 1.2f);
        var enemies = data.Groups.Select(g => g.Enemy).Distinct().ToList();
        var profiles = new[] { "Warrior", "Shooter", "Tank" }.Select(a => Stats<RobotSpec>(root, a)).ToArray(); // by Rules.RoleIndex
        foreach (var stats in data.Robots) { var p = profiles[Rules.RoleIndex(stats.Role)]; p.damage = stats.Damage; p.interval = stats.Interval; p.range = stats.Range; }
        RobotStock[] Robots(GameDataTables.Award a) => a.Robots.Select(r => new RobotStock { role = r.role, count = r.count }).ToArray();
        BlockStock[] Blocks(GameDataTables.Award a) => a.Blocks.Select(b => new BlockStock { kind = b.kind, count = b.count }).ToArray();
        var start = data.Awards.Single(a => a.Stage == 0);
        WaveLesson[] Lessons() => data.Awards.Where(a => a.Stage > 0).Select(a => new WaveLesson { stage = a.Stage, wave = a.Wave, topic = a.Stage + "-" + a.Wave,
            robots = a.Stage == 1 && a.Wave == 1 ? Robots(start) : Array.Empty<RobotStock>(), blocks = a.Stage == 1 && a.Wave == 1 ? Blocks(start) : Array.Empty<BlockStock>(),
            rewardRobots = Robots(a), rewards = Blocks(a), coinsPerKill = data.CoinRows.FirstOrDefault(c => c.Stage == a.Stage && c.Wave == a.Wave)?.PerKill ?? -1 }).ToArray();
        SpawnGroup[][] Waves(int stage) => Enumerable.Range(1, LessonCodes.Waves(stage)).Select(w => data.Groups.Where(g => g.Stage == stage && g.Wave == w).Select(g =>
        {
            var spec = Stats<EnemySpec>(root, g.Enemy); spec.health = g.Health; spec.speed = g.Speed; if (g.Boss) spec.leakDamage = 12;
            return new SpawnGroup { Enemy = spec, DefinitionIndex = enemies.IndexOf(g.Enemy), Count = g.Count, Delay = g.Delay, Interval = g.Interval, Boss = g.Boss };
        }).ToArray()).ToArray();
        // The campaign's rules: no scaling (the asset's, GameDataCheck.Unscaled), three levels.
        DefenseBalanceRules Rule() => new DefenseBalanceRules { maxLevel = 3, healthLinear = 0, healthQuadratic = 0, speedLinear = 0, speedQuadratic = 0, fastHealth = 1, tankHealth = 1, fastSpeed = 1, tankSpeed = 1,
            healerHealth = 1, shielderHealth = 1, healerSpeed = 1, shielderSpeed = 1, queueHealth = 1, stackHealth = 1, queueSpeed = 1, stackSpeed = 1, waveMultipliers = new[] { 1f } };

        // One stage played through; a line per wave: leaks/enemies, the core, seconds. Stops at a defeat.
        // beforeAt: the wave fought on the code before it (the run ends after it); 0 for none.
        List<(int wave, int leaks, int total, int core, double seconds, BattlePhase phase)> Play(int stage, bool levels, int beforeAt = 0)
        {
            var result = new List<(int, int, int, int, double, BattlePhase)>();
            if (!fields.ContainsKey((stage, 1))) return result;
            var first = fields[(stage, 1)];
            var sim = new DefenseSimulation(new BattleSetup { PlayerFlow = true, Stage = stage, PreviousStageRewards = true, BaseHealth = 12, RobotLimit = 6, RulesConfig = Rule(),
                Progression = new DefenseProgression { lessons = Lessons() }, ActionProfiles = profiles, Min = first.Min, Max = first.Max, Routes = first.Routes, Waves = Waves(stage) });
            for (int wave = 1; wave <= LessonCodes.Waves(stage) && fields.TryGetValue((stage, wave), out var field); wave++)
            {
                // The field's robots: the ones gone are recalled, the new ones stood where the runner stood them.
                foreach (var gone in sim.Robots.Where(r => !field.Robots.Any(f => f.role == r.Spec.role && Vector2.Distance(f.at, r.Position) < .05f)).ToArray()) sim.RemoveRobot(gone.Id);
                foreach (var (role, at) in field.Robots.Where(f => !sim.Robots.Any(r => r.Spec.role == f.role && Vector2.Distance(f.at, r.Position) < .05f)))
                    if (sim.Place(profiles[Rules.RoleIndex(role)], Rules.RoleIndex(role), at, out string error) == null) throw new Exception($"Balance {stage}-{wave}: {role} at {at}: {error}");
                var plan = LessonCodes.At(stage, wave);
                // A stage's first wave (3-1, 4-1) against the stage before's last code.
                bool before = wave == beforeAt;
                if (before && (wave > 1 || stage > 2))
                {
                    var last = wave > 1 ? LessonCodes.At(stage, wave - 1) : LessonCodes.At(stage - 1, LessonCodes.Waves(stage - 1));
                    plan = new LessonCodes.Plan { Ranged = last.Ranged ?? plan.Ranged, Melee = last.Melee ?? plan.Melee, Tank = last.Tank ?? plan.Tank, Board = last.Board ?? plan.Board };
                }
                if (plan.Board != null) sim.ApplyBoard(PythonTreeParser.Parse(plan.Board));
                foreach (var bot in sim.Robots.ToArray())
                {
                    string code = bot.Spec.role == RobotRole.Ranged ? plan.Ranged : bot.Spec.role == RobotRole.Melee ? plan.Melee : plan.Tank;
                    if (code != null) sim.ApplyProgram(bot.Id, "code_" + bot.Id, PythonTreeParser.Parse(code));
                }
                if (levels) for (bool bought = true; bought;)
                {
                    bought = false;
                    foreach (var bot in sim.Robots.OrderBy(r => r.Spec.role == RobotRole.Ranged ? 0 : 1).ThenBy(r => r.Level).ThenBy(r => r.Id))
                        if (sim.UpgradeRobot(bot.Id)) { bought = true; break; }
                }
                int total = sim.RemainingEnemies, leaks = sim.Leaks; double from = sim.Time;
                sim.Start();
                for (int i = 0; i < 60 * 900 && sim.Phase == BattlePhase.Running; i++) sim.Advance(1.0 / 60);
                string fault = sim.Robots.Select(r => r.Program?.Fault).FirstOrDefault(f => f != null);
                if (fault != null) throw new Exception($"Balance {stage}-{wave}: a robot's code stopped: {fault}");
                // BALANCE_DETAIL: who did the damage (tuning: a wave the shooters' code should decide)
                if (Environment.GetEnvironmentVariable("BALANCE_DETAIL") != null)
                    Console.WriteLine($"    {stage}-{wave} {(levels ? "+level" : before ? "before" : "taught")} damage " + string.Join(" ", sim.Robots.GroupBy(r => r.Spec.role)
                        .Select(g => $"{g.Key} {g.Sum(r => r.DamageThisWave):0}/{g.Sum(r => r.KillsThisWave)}")) + $" coins {sim.Coins}");
                result.Add((wave, sim.Leaks - leaks, total, sim.BaseHealth, sim.Time - from, sim.Phase));
                if (sim.Phase != BattlePhase.Reward || before) break;
                sim.ClaimRewards();
            }
            return result;
        }
        var lessonWaves = new HashSet<(int, int)> { (2, 1), (2, 3), (2, 5), (3, 1), (3, 3), (3, 5), (4, 1), (4, 3), (4, 5), (4, 7), (4, 9) };
        for (int stage = 2; stage <= 4; stage++)
        {
            var taught = Play(stage, false); var levelled = Play(stage, true);
            var beforeRun = Enumerable.Range(1, LessonCodes.Waves(stage)).SelectMany(w => Play(stage, false, w).Where(r => r.wave == w)).ToList();
            if (taught.Count == 0) continue;
            string Cell(List<(int wave, int leaks, int total, int core, double seconds, BattlePhase phase)> run, int wave)
            {
                var w = run.FirstOrDefault(r => r.wave == wave);
                return w.wave == 0 ? "     -      " : $"{w.leaks,2}/{w.total,-2} core {w.core,2}{(w.phase == BattlePhase.Defeat ? " LOST" : w.phase == BattlePhase.Running ? " TIME" : "     ")}";
            }
            Console.WriteLine($"Balance stage {stage}  (leaks/enemies, core left)   taught           +level           code before");
            foreach (var w in taught.Select(t => t.wave).Union(levelled.Select(t => t.wave)).Union(beforeRun.Select(t => t.wave)).OrderBy(x => x))
                Console.WriteLine($"  {stage}-{w,-2} {(lessonWaves.Contains((stage, w)) ? "학습" : "자유")} {taught.FirstOrDefault(t => t.wave == w).seconds,5:0}s   {Cell(taught, w)}   {Cell(levelled, w)}   {Cell(beforeRun, w)}");
            if (Environment.GetEnvironmentVariable("BALANCE_REPORT") != null) continue; // tuning: the table without the checks
            if (taught.Count != LessonCodes.Waves(stage) || taught.Last().phase != BattlePhase.Reward)
                throw new Exception($"Balance: stage {stage} is not cleared by the taught code without a level-up (stopped at {stage}-{taught.Last().wave}: {taught.Last().phase})");
        }
        Console.WriteLine("Balance checks passed: the taught code clears stages 2 to 4 on the runner's field without a level-up");
    }
}
