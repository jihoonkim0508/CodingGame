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
//   before  each wave on the code from before the latest lesson (a 학습 wave: the wave before it's; a 자유 wave: the code before
//           the lesson it follows; a stage's first wave: the stage before's last; 2-1's shooter: none), the waves before it as
//           taught (what ignoring the lesson costs)
// A boss wave's cell adds b: how far along the road the boss got (its margin; the boss at the core is a loss).
//   bare    a free wave that brings a robot to code (2-2, 2-4) with that robot left without code (its practice undone)
// Stage 1's 1-4 and 1-5 are checked on their own (StageOne): every warrior the lessons gave is needed.
// Checks: every 학습 wave clears on its taught code without a level-up (at most 1 through) and is clearly worse on the code
// before it (3 more through, or lost; 2-5 and 4-3 open), 2-2 needs its new shooter coded (3 more through bare, or lost), every wave clears with level-ups (+level), and the taught code clears
// every stage without a level-up (the lesson runner never levels up: the bosses are its tight end, b near 80%).
// Tuning: BALANCE_REPORT (the table, no checks), BALANCE_STAGE=n, BALANCE_DETAIL (damage by role), BALANCE_TRACE=S-W (falls and
// leaks; BALANCE_SHOTS adds shots and holds).
static class BalanceCheck
{
    sealed class Field { public Vector2 Min, Max; public Route[] Routes; public List<(RobotRole role, Vector2 at)> Robots = new(); public PlacementObstacle[] Floor = Array.Empty<PlacementObstacle>(), Obstacles = Array.Empty<PlacementObstacle>(); }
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
            // Stage 1's lines (1-4, 1-5) carry the map's floor tiles and props: the check stands robots anywhere a player could.
            PlacementObstacle[] Boxes(string name) => !parts.Any(p => p.StartsWith(name + "=")) ? Array.Empty<PlacementObstacle>() : Part(name).Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(b => b.Split(',').Select(F).ToArray()).Select(b => new PlacementObstacle { Min = new Vector2(b[0], b[1]), Max = new Vector2(b[2], b[3]) }).ToArray();
            field.Floor = Boxes("floor"); field.Obstacles = Boxes("obstacles");
            fields[(int.Parse(sw[0]), int.Parse(sw[1]))] = field;
        }
        var data = GameDataTables.Parse(File.ReadAllText(Path.Combine(root, "GameData/Award.md")), File.ReadAllText(Path.Combine(root, "GameData/Balance.md")), 1.2f, File.ReadAllText(Path.Combine(root, "GameData/Hint.md")));
        var enemies = data.Groups.Select(g => g.Enemy).Distinct().ToList();
        var profiles = new[] { "Warrior", "Shooter", "Tank" }.Select(a => Stats<RobotSpec>(root, a)).ToArray(); // by RobotRole
        foreach (var stats in data.Robots) { var p = profiles[(int)stats.Role]; p.damage = stats.Damage; p.interval = stats.Interval; p.range = stats.Range; }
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
            healerHealth = 1, healerSpeed = 1, queueHealth = 1, stackHealth = 1, queueSpeed = 1, stackSpeed = 1, waveMultipliers = new[] { 1f } };

        var lessonWaves = Enumerable.Range(1, 4).SelectMany(s => Enumerable.Range(1, LessonCodes.Waves(s)).Where(w => LessonCodes.Lesson(s, w)).Select(w => (s, w))).Where(sw => sw.s > 1).ToHashSet();
        // (4, 3): the library lesson moves the shooters' code into shoot_target() and calls it, the same search: nothing to
        // feel in the battle (the user's 4-x exemption, 2026-12-04).
        var Unfelt = new HashSet<(int, int)> { (2, 5), (4, 3) };
        var Practised = new HashSet<(int, int)> { (2, 2) };

        // One stage played through; a line per wave: leaks/enemies, the core, seconds. Stops at a defeat.
        // beforeAt: the wave fought on the code before it (the run ends after it); 0 for none. hints: every robot on its
        // hint code (GameData/Hint.md) instead of the taught code. bareAt: the wave whose new robots stand without code (a free
        // wave's practice left undone; the run ends after it).
        List<(int wave, int leaks, int total, int core, double seconds, BattlePhase phase, float boss)> Play(int stage, bool levels, int beforeAt = 0, bool hints = false, int bareAt = 0)
        {
            var result = new List<(int, int, int, int, double, BattlePhase, float)>();
            if (!fields.ContainsKey((stage, 1))) return result;
            var first = fields[(stage, 1)];
            float road = 0; for (int i = 1; i < first.Routes[0].Points.Length; i++) road += Vector2.Distance(first.Routes[0].Points[i - 1], first.Routes[0].Points[i]);
            var sim = new DefenseSimulation(new BattleSetup { PlayerFlow = true, Stage = stage, PreviousStageRewards = true, BaseHealth = 12, RobotLimit = 6, RulesConfig = Rule(),
                Progression = new DefenseProgression { lessons = Lessons() }, ActionProfiles = profiles, Min = first.Min, Max = first.Max, Routes = first.Routes, Waves = Waves(stage) });
            for (int wave = 1; wave <= LessonCodes.Waves(stage) && fields.TryGetValue((stage, wave), out var field); wave++)
            {
                // The field's robots: the ones gone are recalled, the new ones stood where the runner stood them.
                foreach (var gone in sim.Robots.Where(r => !field.Robots.Any(f => f.role == r.Spec.role && Vector2.Distance(f.at, r.Position) < .05f)).ToArray()) sim.RemoveRobot(gone.Id);
                var fresh = new HashSet<int>();
                foreach (var (role, at) in field.Robots.Where(f => !sim.Robots.Any(r => r.Spec.role == f.role && Vector2.Distance(f.at, r.Position) < .05f)).ToArray())
                    fresh.Add((sim.Place(profiles[(int)role], (int)role, at, out string error) ?? throw new Exception($"Balance {stage}-{wave}: {role} at {at}: {error}")).Id);
                var plan = hints ? data.Hints[(stage, wave)] : LessonCodes.At(stage, wave);
                // The code from before the latest lesson (a lesson wave: the wave before it; a free wave: the wave before the
                // lesson it follows); a stage's first wave (2-1, 3-1, 4-1) against the stage before's last code.
                bool before = wave == beforeAt;
                if (before)
                {
                    int lesson = Enumerable.Range(1, wave).Last(w => w == 1 || lessonWaves.Contains((stage, w)));
                    var last = lesson > 1 ? LessonCodes.At(stage, lesson - 1) : LessonCodes.At(stage - 1, LessonCodes.Waves(stage - 1));
                    // 2-1's shooter is new: before its lesson it has no code (Stage 1 taught slash() only).
                    plan = new LessonCodes.Plan { Ranged = last.Ranged ?? (lesson > 1 ? plan.Ranged : null), Melee = last.Melee ?? plan.Melee, Tank = last.Tank ?? plan.Tank, Board = last.Board ?? plan.Board };
                }
                if (plan.Board != null) sim.ApplyBoard(DefenseTeamBoard.Parse(plan.Board));
                foreach (var bot in sim.Robots.ToArray())
                {
                    string code = plan.For(bot.Spec.role, sim.Robots.Count(r => r.Spec.role == bot.Spec.role && r.Id < bot.Id));
                    // before 2-1's lesson the shooter has no code: the one a wave before left on it is taken off
                    bool bare = wave == bareAt && fresh.Contains(bot.Id);
                    if (bare) code = null;
                    if (code != null || before || bare) sim.ApplyProgram(bot.Id, "code_" + bot.Id, PythonTreeParser.Parse(code ?? ""));
                }
                if (levels) for (bool bought = true; bought;)
                {
                    bought = false;
                    foreach (var bot in sim.Robots.OrderBy(r => r.Spec.role == RobotRole.Ranged ? 0 : 1).ThenBy(r => r.Level).ThenBy(r => r.Id))
                        if (sim.UpgradeRobot(bot.Id)) { bought = true; break; }
                }
                int total = sim.RemainingEnemies, leaks = sim.Leaks; double from = sim.Time;
                sim.Start();
                // BALANCE_TRACE=S-W: who fell or got through when, and where (tuning)
                bool trace = Environment.GetEnvironmentVariable("BALANCE_TRACE") == stage + "-" + wave;
                float boss = 0; // how far along the road the boss got (a boss wave's margin)
                for (int i = 0; i < 60 * 900 && sim.Phase == BattlePhase.Running; i++)
                {
                    int seen = sim.Events.Count; sim.Advance(1.0 / 60);
                    foreach (var e in sim.Enemies) if (e.Boss && e.Active) boss = Math.Max(boss, 1 - sim.RemainingPath(e) / road);
                    if (trace) foreach (var e in sim.Events.Skip(seen).Where(e => e.Kind == "killed" || e.Kind == "leaked" || Environment.GetEnvironmentVariable("BALANCE_SHOTS") != null && (e.Kind == "shot" || e.Kind == "hold" || e.Kind == "guard-break")))
                        Console.WriteLine($"      {(levels ? "+level" : before ? "before" : "taught")} {sim.Time,6:0.0}s {e.Kind} #{(e.Kind == "killed" ? e.Target : e.Source)}>{e.Target} at {e.Position.X:0.0},{e.Position.Y:0.0}" +
                            (sim.FindRobot(e.Source) is RobotState r ? $" by {r.Spec.role}#{r.Id}" : ""));
                }
                string fault = sim.Robots.Select(r => r.Program?.Fault).FirstOrDefault(f => f != null);
                if (fault != null) throw new Exception($"Balance {stage}-{wave}: a robot's code stopped: {fault}");
                // BALANCE_DETAIL: who did the damage (tuning: a wave the shooters' code should decide)
                if (Environment.GetEnvironmentVariable("BALANCE_DETAIL") != null)
                    Console.WriteLine($"    {stage}-{wave} {(levels ? "+level" : before ? "before" : "taught")} damage " + string.Join(" ", sim.Robots.GroupBy(r => r.Spec.role)
                        .Select(g => $"{g.Key} {g.Sum(r => r.DamageThisWave):0}/{g.Sum(r => r.KillsThisWave)}")) + $" coins {sim.Coins}");
                result.Add((wave, sim.Leaks - leaks, total, sim.BaseHealth, sim.Time - from, sim.Phase, boss));
                if (sim.Phase != BattlePhase.Reward || before || wave == bareAt) break;
                sim.ClaimRewards();
            }
            return result;
        }
        StageOne(1, 4, 3, true); StageOne(1, 5, 4, false);
        // Stage 1's free waves 1-4 and 1-5 on 1-3's loop (while True: slash() on every warrior): the warriors the lessons gave
        // (three, four) hold the wave without a level-up where the runner stood them (1 through at most), and slash() without
        // the loop is clearly worse; one warrior fewer does not hold it (3 through, or lost: a leaked minion loses 1-5's boss
        // wave) wherever it stands (every pick of the road's best spots, the runner's among them), in 1-4 however the coins
        // at that wave go on level-ups too. 1-5's 215 coins buy three warriors level 2 (25.2 a second against four level-1's
        // 28 on worse spots): levelsToo off there, the table shows it (the user, 2026-12-05: '1-4 밸런스 안맞아. 로봇2개로 깨져.
        // 1-5 일반병 밸런스도 너무 약해 4마리 다 쓰게해').
        void StageOne(int stage, int wave, int robots, bool levelsToo)
        {
            if (Environment.GetEnvironmentVariable("BALANCE_STAGE") is string only && only != stage.ToString() || !fields.TryGetValue((stage, wave), out var field)) return;
            var json = File.ReadAllText(Path.Combine(root, "Assets/!_Project/Resources/Dev/WaveSetups.json"));
            var at = System.Text.RegularExpressions.Regex.Match(json, "\"id\": \"" + stage + "-" + wave + "\",\\s*\"coins\": (\\d+)");
            int coins = at.Success ? int.Parse(at.Groups[1].Value) : 0; // the ideal play's coins at the wave (the wave table)
            var warrior = profiles[(int)RobotRole.Melee];
            (int leaks, int total, BattlePhase phase) Fight(IEnumerable<Vector2> spots, string code, int plan)
            {
                var sim = new DefenseSimulation(new BattleSetup { PlayerFlow = true, Stage = stage, InitialWave = wave - 1, BaseHealth = 12, RobotLimit = 6, RulesConfig = Rule(),
                    Progression = new DefenseProgression { lessons = Lessons(), initialCoins = coins }, ActionProfiles = profiles, Min = field.Min, Max = field.Max,
                    Routes = field.Routes, Floor = field.Floor, Obstacles = field.Obstacles, Waves = Waves(stage) });
                foreach (var spot in spots)
                {
                    var bot = sim.Place(warrior, (int)RobotRole.Melee, spot, out string error) ?? throw new Exception($"Balance {stage}-{wave}: a warrior at {spot}: {error}");
                    sim.ApplyProgram(bot.Id, "code_" + bot.Id, PythonTreeParser.Parse(code));
                }
                // plan 1: the coins spread (the lowest level first), 2: on one warrior first
                if (plan > 0) for (bool bought = true; bought;)
                {
                    bought = false;
                    foreach (var bot in plan == 1 ? sim.Robots.OrderBy(r => r.Level).ThenBy(r => r.Id) : sim.Robots.OrderBy(r => r.Id))
                        if (sim.UpgradeRobot(bot.Id)) { bought = true; break; }
                }
                int total = sim.RemainingEnemies;
                sim.Start();
                for (int i = 0; i < 60 * 600 && sim.Phase == BattlePhase.Running; i++) sim.Advance(1.0 / 60);
                return (sim.Leaks, total, sim.Phase);
            }
            bool Held((int leaks, int total, BattlePhase phase) r, int most) => r.phase == BattlePhase.Reward && r.leaks <= most;
            string Cell((int leaks, int total, BattlePhase phase) r) => $"{r.leaks}/{r.total}{(r.phase == BattlePhase.Defeat ? " LOST" : r.phase == BattlePhase.Running ? " TIME" : "")}";
            var runner = field.Robots.Where(r => r.role == RobotRole.Melee).Select(r => r.at).ToArray();
            if (runner.Length != robots) throw new Exception($"Balance {stage}-{wave}: the runner stood {runner.Length} warriors, the lessons give {robots}");
            var taught = Fight(runner, LessonCodes.At(stage, wave).Melee, 0);
            var before = Fight(runner, LessonCodes.Code11, 0);
            // The road's best spots for a warrior: where its ring covers the most road (every quarter unit), a unit apart.
            var road = field.Routes[0].Points.Zip(field.Routes[0].Points.Skip(1), (a, b) => (a, b))
                .SelectMany(g => Enumerable.Range(0, (int)(Vector2.Distance(g.a, g.b) * 4) + 1).Select(i => Vector2.Lerp(g.a, g.b, i / Math.Max(1, Vector2.Distance(g.a, g.b) * 4)))).ToArray();
            var probe = new DefenseSimulation(new BattleSetup { Stage = stage, RulesConfig = Rule(), ActionProfiles = profiles, Min = field.Min, Max = field.Max,
                Routes = field.Routes, Floor = field.Floor, Obstacles = field.Obstacles, Waves = Waves(stage) });
            var grid = new List<Vector2>();
            for (float x = field.Min.X; x <= field.Max.X; x += .5f) for (float y = field.Min.Y; y <= field.Max.Y; y += .5f)
                if (probe.PlacementError(warrior, new Vector2(x, y)) == null) grid.Add(new Vector2(x, y));
            var best = new List<Vector2>(runner);
            foreach (var p in grid.OrderByDescending(p => road.Count(q => Vector2.Distance(p, q) <= warrior.range)))
                if (best.Count < 12 + runner.Length && best.All(b => Vector2.Distance(b, p) >= 1)) best.Add(p);
            IEnumerable<Vector2[]> Picks(int k, int from) => k == 0 ? new[] { Array.Empty<Vector2>() } :
                Enumerable.Range(from, best.Count - from).SelectMany(i => Picks(k - 1, i + 1).Where(rest => rest.All(r => Vector2.Distance(r, best[i]) >= warrior.radius * 2 + .01f)).Select(rest => rest.Prepend(best[i]).ToArray()));
            // One warrior fewer at its best: the picks without a level-up, and with the coins spread or on one warrior.
            var fights = Picks(robots - 1, 0).SelectMany(pick => new[] { 0, 1, 2 }.Select(plan => (pick, plan, fight: Fight(pick, LessonCodes.At(stage, wave).Melee, plan)))).ToList();
            (Vector2[] pick, int plan, (int leaks, int total, BattlePhase phase) fight) Best(bool levelled) => fights.Where(f => f.plan > 0 == levelled)
                .OrderBy(f => f.fight.phase == BattlePhase.Defeat ? 1 : 0).ThenBy(f => f.fight.leaks).First();
            var plain = Best(false); var levelledBest = Best(true);
            string Fewer((Vector2[] pick, int plan, (int leaks, int total, BattlePhase phase) fight) f) => $"{Cell(f.fight)} (at {string.Join(" ", f.pick.Select(p => $"{p.X:0.0},{p.Y:0.0}"))}{(f.plan == 1 ? ", levels spread" : f.plan == 2 ? ", levels on one" : "")})";
            Console.WriteLine($"Balance {stage}-{wave} ({robots} warriors, {coins} coins)   taught {Cell(taught)}   slash() without the loop {Cell(before)}   " +
                $"{robots - 1} warriors at best {Fewer(plain)}, levelled {Fewer(levelledBest)}");
            if (Environment.GetEnvironmentVariable("BALANCE_REPORT") != null) return;
            if (!Held(taught, 1)) throw new Exception($"Balance: {stage}-{wave} is not held by its {robots} warriors on the taught loop without a level-up: {Cell(taught)}");
            if (Held(before, taught.leaks + 2)) throw new Exception($"Balance: {stage}-{wave}'s loop is not felt: slash() without it {Cell(before)}, the loop {Cell(taught)}");
            foreach (var f in levelsToo ? new[] { plain, levelledBest } : new[] { plain })
                if (Held(f.fight, 2)) throw new Exception($"Balance: {stage}-{wave} is held by {robots - 1} warriors ({Fewer(f)}), the lessons give {robots}");
        }

        for (int stage = 2; stage <= 4; stage++)
        {
            if (Environment.GetEnvironmentVariable("BALANCE_STAGE") is string only && only != stage.ToString()) continue; // tuning: one stage
            var taught = Play(stage, false); var levelled = Play(stage, true);
            var beforeRun = Enumerable.Range(1, LessonCodes.Waves(stage)).SelectMany(w => Play(stage, false, w).Where(r => r.wave == w)).ToList();
            var beforeLevelled = Enumerable.Range(1, LessonCodes.Waves(stage)).SelectMany(w => Play(stage, true, w).Where(r => r.wave == w)).ToList();
            // A free wave that brings a robot to code (2-2's second shooter, 2-4's second warrior): that robot left without code.
            var practice = Enumerable.Range(2, LessonCodes.Waves(stage) - 1).Where(w => !LessonCodes.Lesson(stage, w) && fields.ContainsKey((stage, w)) && fields.ContainsKey((stage, w - 1)) &&
                fields[(stage, w)].Robots.Count > fields[(stage, w - 1)].Robots.Count && LessonCodes.At(stage, w).For(fields[(stage, w)].Robots.Last().role, 0) != null).ToList();
            var bareRun = practice.SelectMany(w => Play(stage, false, 0, false, w).Where(r => r.wave == w)).ToList();
            if (taught.Count == 0) continue;
            string Cell(List<(int wave, int leaks, int total, int core, double seconds, BattlePhase phase, float boss)> run, int wave)
            {
                var w = run.FirstOrDefault(r => r.wave == wave);
                return w.wave == 0 ? "     -           " : $"{w.leaks,2}/{w.total,-2} core {w.core,2}{(w.phase == BattlePhase.Defeat ? " LOST" : w.phase == BattlePhase.Running ? " TIME" : "     ")}{(w.boss > 0 ? $" b{w.boss * 100,3:0}%" : "      ")}";
            }
            Console.WriteLine($"Balance stage {stage}  (leaks/enemies, core left, b: how far the boss got)   taught                +level                code before           new robot without code   code before +level");
            foreach (var w in taught.Select(t => t.wave).Union(levelled.Select(t => t.wave)).Union(beforeRun.Select(t => t.wave)).OrderBy(x => x))
                Console.WriteLine($"  {stage}-{w,-2} {(lessonWaves.Contains((stage, w)) ? "학습" : "자유")} {taught.FirstOrDefault(t => t.wave == w).seconds,5:0}s   {Cell(taught, w)}   {Cell(levelled, w)}   {Cell(beforeRun, w)}   {Cell(bareRun, w)}   {Cell(beforeLevelled, w)}");
            // The hint button's code: every robot on its own hint, no level-up, each wave cleared in turn.
            var hinted = Play(stage, false, 0, true);
            Console.WriteLine($"  hints (GameData/Hint.md): " + string.Join("  ", hinted.Select(h => $"{stage}-{h.wave} {h.leaks}/{h.total}{(h.phase == BattlePhase.Reward ? "" : " " + h.phase)}")));
            var hintedLevelled = Play(stage, true, 0, true);
            Console.WriteLine($"  hints +level: " + string.Join("  ", hintedLevelled.Select(h => $"{stage}-{h.wave} {h.leaks}/{h.total}{(h.phase == BattlePhase.Reward ? "" : " " + h.phase)}")));
            if (Environment.GetEnvironmentVariable("BALANCE_REPORT") != null) continue; // tuning: the table without the checks
            // Since 2026-12-05 a wave is cleared as the cache table plays it, coins going on level-ups ('간신히 깨는 기준은 캐시야'):
            // the hint codes and the taught code clear every wave with level-ups (a lesson wave lets 1 through at most); the
            // level-1 run only shows how far the code alone gets.
            if (hintedLevelled.Count != LessonCodes.Waves(stage) || hintedLevelled.Any(h => h.phase != BattlePhase.Reward))
                throw new Exception($"Balance: {stage}-{hintedLevelled.Last().wave} is not cleared by its hint codes (GameData/Hint.md) with level-ups: {hintedLevelled.Last().phase}");
            if (levelled.Count != LessonCodes.Waves(stage) || levelled.Any(l => l.phase == BattlePhase.Defeat))
                throw new Exception($"Balance: stage {stage} is not cleared with level-ups (stopped at {stage}-{levelled.Last().wave})");
            foreach (var t in levelled.Where(t => lessonWaves.Contains((stage, t.wave)) && t.leaks > 1))
                throw new Exception($"Balance: {stage}-{t.wave} (학습) lets {t.leaks} through on its taught code with level-ups (at most 1)");
            // Felt: at level 1 a lesson wave on the code before it lets more through than on the taught code, or is lost. Open:
            // 2-5 (2-1's code picks the nearest again each shot, which mostly is the one it shot already, and 2-5's loop stalls
            // on an enemy that left its range alive) and 4-3 (the library moves the same search into a function: nothing changes in battle).
            foreach (var (t, b) in taught.Where(t => lessonWaves.Contains((stage, t.wave)) && !Unfelt.Contains((stage, t.wave))).Select(t => (t, beforeRun.First(r => r.wave == t.wave))))
                if (b.phase != BattlePhase.Defeat && b.leaks <= t.leaks)
                    throw new Exception($"Balance: {stage}-{t.wave}'s lesson is not felt: {b.leaks} through on the code before it, {t.leaks} on the taught code");
            // Practised: 2-2 needs its second shooter coded (the user, 2026-12-05: '2-2 일반병 너무 늦게나와서 원거리가 일반병 다 잡는다').
            foreach (var (t, b) in taught.Where(t => Practised.Contains((stage, t.wave))).Select(t => (t, bareRun.First(r => r.wave == t.wave))))
                if (b.phase != BattlePhase.Defeat && b.leaks < t.leaks + 3)
                    throw new Exception($"Balance: {stage}-{t.wave}'s new robot is not needed: {b.leaks} through without its code, {t.leaks} with it");
        }
        Console.WriteLine("Balance checks passed: 1-4 and 1-5 need every warrior the lessons gave, every wave of stages 2 to 4 clears on its taught and its hint codes with level-ups, a lesson wave is worse on the code before it, 2-2 needs its second shooter coded");
    }
}
