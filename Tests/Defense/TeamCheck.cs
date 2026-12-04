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

// The team (stage 4): lists and dicts in the interpreter (each robot's own), get_robots()/r.role, e.weak_point() per enemy
// kind, and the priority snippet, as blocks.
static class TeamCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("TeamCheck: " + name); checks++; }
    public const string Priority =
        "priority = {Enemy.Healer: 0, Enemy.Fast: 1, Enemy.Normal: 2}\n" +
        "best = get_nearest_enemy()\n" +
        "for e in get_enemies():\n" +
        "    if priority[e.type] < priority[best.type]:\n" +
        "        best = e\n" +
        "shoot(best.weak_point())\n";
    const string Nearest = "while True:\n    e = get_nearest_enemy()\n    shoot(e)\n";

    static string Python(string code) => string.Concat(code.Split('\n').Where(l => l.Length > 0).Select(l => "    " + l + "\n"));
    static DefenseSimulation Make(params SpawnGroup[] groups) => Make(0, groups);
    static DefenseSimulation Make(int stage, params SpawnGroup[] groups) => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10), Stage = stage,
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-18, 0), new Vector2(18, 0) }, 1) }, Waves = new[] { groups } });
    static SpawnGroup Group(EnemyType type, int count, float health = 1000, float speed = .01f, float interval = .5f, float delay = 0) =>
        new SpawnGroup { Enemy = new EnemySpec { type = type, health = health, speed = speed }, Count = count, Interval = interval, Delay = delay };
    static RobotState Robot(DefenseSimulation sim, RobotRole role, Vector2 at, string code = null, RobotSpec spec = null)
    {
        var bot = sim.Place(spec ?? new RobotSpec { role = role, range = 40, damage = 7, interval = 1.6f, projectileSpeed = 1000 }, (int)role, at, out var error);
        Assert(bot != null, "robot placed: " + error);
        if (code != null) sim.ApplyProgram(bot.Id, "robot_" + bot.Id, PythonTreeParser.Parse(code));
        return bot;
    }
    static void Seconds(DefenseSimulation sim, double s) { for (int i = 0; i < (int)Math.Round(s * 60); i++) sim.Advance(1.0 / 60); }
    static string Fault(Action run) { try { run(); return null; } catch (FormatException e) { return e.Message; } }

    public static void Run()
    {
        // As blocks: the snippet reads into blocks and compiles back to the same Python.
        Assert(PythonTreeCompiler.Compile("ranged", PythonTreeParser.Parse(Priority)) == "def ranged():\n" + Python(Priority), "the priority snippet compiles back");
        Assert(Fault(() => PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("x = jobs.pop(0)"))) is string missing && missing.Contains("jobs"), "a list not made first is not declared");
        Assert(Fault(() => PythonTreeCompiler.CompileBoard(PythonTreeParser.ParseLibrary("jobs = []"), out _)) != null, "the library takes def functions only");
        Assert(Fault(() => PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("x = 3\nx.append(1)"))) != null, "append() needs a list");
        Assert(Fault(() => PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("for r in get_robots():\n    shoot(r)"))) != null, "shoot() takes no robot");
        Assert(PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("for r in get_robots():\n    if r.role == Robot.Tank:\n        break")).Contains("if r.role == Robot.Tank:"), "r.role and Robot.Tank");
        Assert(PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("d = {Enemy.Tank: 1}")) .Contains("d = {Enemy.Tank: 1}"), "a dict with one pair: the empty pairs are left out");

        Lists(); Dicts(); Apart(); Unguarded(); WeakPoints(); Robots(); PrioritySnippet();
        Console.WriteLine($"Team checks passed: {checks}");
    }

    // A list: append keeps order, pop(0) takes the first (FIFO), len counts, in/not in look, for walks a copy, an empty pop faults.
    static void Lists()
    {
        var sim = Make(Group(EnemyType.Normal, 3, interval: .001f));
        var bot = Robot(sim, RobotRole.Ranged, new Vector2(0, 3),
            "q = []\nfor e in get_enemies():\n    q.append(e)\nn = len(q)\nfirst = q.pop(0)\nm = len(q)\nfor e in q:\n    shoot(e)\nwhile True:\n    x = q.pop(0)\n");
        sim.Start(); Seconds(sim, 4); // two shots, each returning after its 1.6 s cooldown
        Assert(bot.Program.Fault != null && bot.Program.Fault.Contains("IndexError"), "pop(0) on an empty list faults (IndexError): " + bot.Program.Fault);
        // The same, read step by step through a second robot that only reads.
        var check = Make(Group(EnemyType.Normal, 3, interval: .001f)); var reader = Robot(check, RobotRole.Ranged, new Vector2(0, 3),
            "q = []\nfor e in get_enemies():\n    q.append(e)\nfirst = q.pop(0)\nif len(q) == 2 and first not in q:\n    if q.pop(0) in get_enemies():\n        shoot(first)\n");
        check.Start(); Seconds(check, 1.5);
        Assert(reader.Program.Fault == null && reader.Executions == 1, "len after pop is 2, the popped one is not in the list any more, an item is in get_enemies()");
    }
    static void Dicts()
    {
        var sim = Make(Group(EnemyType.Healer, 1), Group(EnemyType.Normal, 1, delay: .2f));
        var bot = Robot(sim, RobotRole.Ranged, new Vector2(0, 3),
            "p = {Enemy.Healer: 0, Enemy.Normal: 2}\nfor e in get_enemies():\n    if p[e.type] == 0:\n        shoot(e)\nx = p[Enemy.Tank]\n");
        sim.Start(); Seconds(sim, 2); // the shot returns after its 1.6 s cooldown
        var healer = sim.Enemies.Single(e => e.Spec.type == EnemyType.Healer);
        Assert(healer.Health < 1000, "d[k] reads the value for the key");
        Assert(bot.Program.Fault != null && bot.Program.Fault.Contains("KeyError"), "a key the dict lacks faults (KeyError): " + bot.Program.Fault);
    }
    // A robot's own list is its own: two robots with `mine = []` do not share.
    static void Apart()
    {
        var apart = Make(Group(EnemyType.Normal, 1));
        var a = Robot(apart, RobotRole.Ranged, new Vector2(-3, 3), "mine = []\nmine.append(1)\nmine.append(2)\nwait(5)\n");
        var b = Robot(apart, RobotRole.Ranged, new Vector2(3, 3), "mine = []\nmine.append(1)\nwait(1)\nif len(mine) == 1:\n    shoot(get_nearest_enemy())\n");
        apart.Start(); Seconds(apart, 2);
        Assert(b.Executions == 1, "a robot's names stay its own");
    }
    // A loop that appends without `if e not in seen:` and never waits: the append faults at the list's limit with a lesson,
    // so the list stops growing instead of ~20 a tick for ever.
    static void Unguarded()
    {
        var sim = Make(Group(EnemyType.Normal, 1));
        var bot = Robot(sim, RobotRole.Melee, new Vector2(0, 3), "seen = []\nwhile True:\n    e = get_nearest_enemy()\n    seen.append(e)\n");
        sim.Start(); Seconds(sim, 1);
        Assert(bot.Program.Fault != null && bot.Program.Fault.Contains("if e not in seen:"), "an unguarded append loop faults within 1 s, pointing to the guard: " + bot.Program.Fault);
    }
    // e.weak_point(): queue front, stack top, a tree's leftmost living leaf, any other enemy itself.
    static void WeakPoints()
    {
        const string Code = "e = get_nearest_enemy()\nw = e.weak_point()\nshoot(w)\n";
        foreach (var type in new[] { EnemyType.Normal, EnemyType.Healer, EnemyType.Reflector, EnemyType.Fast, EnemyType.Tank })
        {
            var sim = Make(Group(type, 1)); var bot = Robot(sim, RobotRole.Ranged, new Vector2(0, 3), Code); sim.Start(); Seconds(sim, .6);
            var e = sim.Enemies.Single();
            Assert(DefenseSimulation.WeakPoint(e) == e && (e.Health < 1000 || e.Reflecting) && bot.Program.Fault == null, type + ": weak_point() is itself");
        }
        foreach (var stack in new[] { false, true })
        {
            var sim = Make(Group(stack ? EnemyType.Stack : EnemyType.Queue, 4, speed: 1, interval: .9f));
            sim.Start(); Seconds(sim, 4);
            var chain = sim.Enemies.First().Chain;
            foreach (var segment in chain.Segments) Assert(DefenseSimulation.WeakPoint(segment) == (stack ? chain.Top : chain.Front), (stack ? "stack: top" : "queue: front") + " from any segment");
        }
        // A tree of depth 3 at least: the weak point is the leaf reached going left where it can.
        int seed = Enumerable.Range(0, 2000).First(s => { TreeNode.Roll((uint)s, out int d); return d >= 3; });
        var tree = new DefenseSimulation(new BattleSetup { Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10), TreeSeed = seed,
            ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
            Routes = new[] { new Route(new[] { new Vector2(-18, 0), new Vector2(18, 0) }, 1) },
            Waves = new[] { new[] { Group(EnemyType.Tree, 1, health: 5, speed: .01f) } } });
        var cutter = Robot(tree, RobotRole.Ranged, new Vector2(0, 3), "while True:\n    e = get_nearest_enemy()\n    shoot(e.weak_point())\n", new RobotSpec { role = RobotRole.Ranged, range = 40, damage = 30, interval = .5f, projectileSpeed = 1000 });
        tree.Start(); Seconds(tree, .05);
        var root = tree.Enemies.Single(e => e.Node != null && e.Node.Parent == null);
        EnemyState Leftmost(EnemyState n) { while (true) { var l = n.Node.Left; var r = n.Node.Right; if (l != null && l.Active) n = l; else if (r != null && r.Active) n = r; else return n; } }
        var leaf = DefenseSimulation.WeakPoint(root);
        Assert(leaf == Leftmost(root) && leaf.Node.Open && leaf != root, "tree: the leftmost living leaf");
        int nodes = tree.Enemies.Count(e => e.Node?.Root == root);
        Seconds(tree, nodes * .5 + 3);
        Assert(!root.Active && tree.Events.Where(e => e.Kind == "projectile-hit").All(e => e.Amount == 30), $"shoot(e.weak_point()) fells the whole tree ({nodes} nodes), every shot at full damage");
    }
    // get_robots() and r.role: the tank blocks only while a melee robot is on the team, wherever it stands.
    // A robot has no hp (robot health left the game 2026-12-03).
    static void Robots()
    {
        bool Bashed(bool melee)
        {
            var sim = Make(Group(EnemyType.Normal, 1));
            Robot(sim, RobotRole.Ranged, new Vector2(15, 8)); if (melee) Robot(sim, RobotRole.Melee, new Vector2(-1, 3));
            var tank = Robot(sim, RobotRole.Tank, new Vector2(-15, 0), "for r in get_robots():\n    if r.role == Robot.Melee:\n        e = get_nearest_enemy()\n        block(e)\n");
            sim.Start(); Seconds(sim, .5);
            return tank.Executions > 0; // the tank's block() holds, it hurts nothing
        }
        Assert(Bashed(true) && !Bashed(false), "get_robots() finds the melee robot by r.role anywhere on the map");
        Assert(Fault(() => PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("for r in get_robots():\n    if r.hp < 30:\n        break"))) != null, "r.hp: a robot has no hp");
    }
    // The second snippet as written: one pass that shoots the most urgent kind's weak point, the nearer normal aside.
    static void PrioritySnippet()
    {
        var sim = Make(Group(EnemyType.Healer, 1), Group(EnemyType.Normal, 1, delay: 0));
        var bot = Robot(sim, RobotRole.Ranged, new Vector2(0, 3), Priority);
        sim.Start(); Seconds(sim, 1.8); // the run ends as the shot's 1.6 s cooldown does
        var healer = sim.Enemies.Single(e => e.Spec.type == EnemyType.Healer); var normal = sim.Enemies.Single(e => e.Spec.type == EnemyType.Normal);
        Assert(bot.Program.Fault == null && healer.Health < 1000 && normal.Health == 1000 && bot.Program.CompletedRuns == 1, "priority[e.type] min-search shoots the healer once");
    }

    // An asset's `stats:` block (Assets/!_Project/Defense/Data/<name>.asset) into the spec's fields of the same names.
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
}
