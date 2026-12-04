using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// Tree legion (Enemy.Tree): one spawn is a whole binary tree of random shape and depth (at most 3, both depth-2 nodes at depth 3), each node with its own HP.
// Every node takes damage times 1 / 2^k, k its living descendants (a melee slash() cuts only the open ones, whole), and falls with its subtree; only the root is in get_enemies()/get_nearest_enemy(), the others are
// reached through e.left / e.right; when the tree reaches the core every living node is a leak.
static class TreeCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("TreeCheck: " + name); checks++; }

    // The lesson's snippet in the shooter's while True: walk down to a leaf, shoot it.
    public const string Snippet =
        "while True:\n" +
        "    n = get_nearest_enemy()\n" +
        "    while n.left or n.right:\n" +
        "        if n.left:\n" +
        "            n = n.left\n" +
        "        else:\n" +
        "            n = n.right\n" +
        "    shoot(n)\n";
    const string Nearest = "while True:\n    e = get_nearest_enemy()\n    shoot(e)\n";

    // A seed whose tree has this depth (BattleSetup.TreeSeed; the first tree of a wave at stage 0 is rolled from it alone).
    static int SeedOfDepth(int depth) => Enumerable.Range(0, 1000).First(s => { TreeNode.Roll((uint)s, out int d); return d == depth; });
    static DefenseSimulation Make(int seed, int trees = 1, float health = 30) => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10), TreeSeed = seed,
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-15, 0), new Vector2(15, 0) }, 1) },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec { type = EnemyType.Tree, health = health, speed = 1 }, Count = trees, Interval = 4 } } } });
    static RobotState Robot(DefenseSimulation sim, string code, Vector2 at, float damage = 30, float range = 30)
    {
        var bot = sim.Place(new RobotSpec { role = RobotRole.Ranged, range = range, damage = damage, interval = 1, projectileSpeed = 1000 }, (int)RobotRole.Ranged, at, out _);
        Assert(bot != null, "shooter placed");
        sim.ApplyProgram(bot.Id, "robot", PythonTreeParser.Parse(code));
        if (sim.Phase == BattlePhase.Running) sim.Invoke(bot.Id);
        return bot;
    }
    static void Seconds(DefenseSimulation sim, double s) { for (int i = 0; i < (int)Math.Round(s * 60); i++) sim.Advance(1.0 / 60); }
    static int DepthOf(DefenseSimulation sim) => sim.Enemies.Where(e => e.Node != null).Max(e => e.Node.Depth);

    public static void RunAll()
    {
        // The snippet reads as blocks and compiles back to the same Python.
        Assert(PythonTreeCompiler.Compile("robot", PythonTreeParser.Parse(Snippet)) == "def robot():\n" + string.Concat(Snippet.Split('\n').Where(l => l.Length > 0).Select(l => "    " + l + "\n")),
            "the snippet compiles back to the same Python");

        // Shapes: never deeper than 3, always as deep as rolled (one path reaches it), parents before children, every depth seen;
        // a depth-3 tree has both depth-2 nodes (it never leans to one side).
        var seen = new int[TreeNode.MaxDepth + 1];
        for (uint seed = 0; seed < 5000; seed++)
        {
            var shape = TreeNode.Roll(seed, out int depth);
            Assert(depth >= 1 && depth <= TreeNode.MaxDepth && shape.Max(n => n.depth) == depth, $"seed {seed}: rolled depth {depth} reached, at most 3");
            Assert(shape[0] == (1, 0) && shape.Skip(1).All(n => shape.IndexOf((n.depth - 1, n.slot >> 1)) is int p && p >= 0 && p < shape.IndexOf(n)) &&
                shape.Distinct().Count() == shape.Count, $"seed {seed}: a tree, parents first");
            Assert(depth < 2 || shape.Count(n => n.depth == 2) >= 1, $"seed {seed}: the root has a child");
            Assert(depth != 3 || shape.Count(n => n.depth == 2) == 2, $"seed {seed}: a depth-3 tree has both depth-2 nodes");
            seen[depth]++;
        }
        Assert(seen.Skip(1).All(n => n > 1400), "every depth 1-3 comes up about as often: " + string.Join(", ", seen.Skip(1)));
        Assert(Enumerable.Range(0, 50).All(s => TreeNode.Roll((uint)s, out _).SequenceEqual(TreeNode.Roll((uint)s, out _))), "the same seed grows the same tree");
        Assert(Enumerable.Range(0, 50).Select(s => string.Join(";", TreeNode.Roll((uint)s, out _))).Distinct().Count() > 10, "different seeds grow different trees");

        // A depth-3 tree on the road: one root, the rest ride on it; two simulations with the same seed spawn the same tree.
        int deep = SeedOfDepth(3);
        var sim = Make(deep);
        sim.Start(); Seconds(sim, 2);
        var nodes = sim.Enemies.ToList(); var root = nodes[0];
        string Shape(DefenseSimulation s) => string.Join(";", s.Enemies.Select(e => $"{e.Node.Depth}/{e.Node.Slot}"));
        var twin = Make(deep); twin.Start(); Seconds(twin, 2);
        Assert(nodes.All(e => e.Spec.type == EnemyType.Tree && e.Node?.Root == root) && root.Node.Parent == null && DepthOf(sim) == 3 &&
            nodes.Count == TreeNode.Roll((uint)deep, out _).Count && Shape(sim) == Shape(twin), "one depth-3 tree, the same in a second run: " + Shape(sim));
        Assert(nodes.All(e => e.Position == root.Position) && root.Position.X > -15, "the whole tree walks as one");
        Assert(PythonTreeCompiler.EnemyTypes.Contains("Tree") && (EnemyType)Enum.Parse(typeof(EnemyType), "Tree") == EnemyType.Tree, "Enemy.Tree names the kind");
        // The wave card counts trees like its group does (3-3 showed x3, then x9 once the first tree's 7 nodes were out);
        // the wave still ends only when every node is gone.
        var legion = Make(deep, trees: 3); legion.Start(); Seconds(legion, 1);
        Assert(legion.Enemies.Count > 1 && legion.RemainingOf(0) == 3 && legion.RemainingEnemies == legion.Enemies.Count + 2,
            $"the card counts trees ({legion.RemainingOf(0)} with {legion.Enemies.Count} nodes out), wave completion every node ({legion.RemainingEnemies})");

        // Only the root is listed: get_enemies() gives one enemy, and get_nearest_enemy() is the root.
        var bot = Robot(sim, "while True:\n    for e in get_enemies():\n        if e.type == Enemy.Tree:\n            shoot(e)", new Vector2(0, 2));
        sim.Events.Clear(); Seconds(sim, 2);
        Assert(bot.Program.Fault == null && sim.Events.Where(e => e.Kind == "shot").All(e => e.Target == root.Id) && sim.Events.Any(e => e.Kind == "shot"),
            "for e in get_enemies() sees only the root");
        int Hits(DefenseSimulation s, EnemyState n) => s.Events.Count(e => e.Kind == "projectile-hit" && e.Target == n.Id);
        Assert(nodes.Skip(1).All(e => e.Health == e.Spec.health) && Hits(sim, root) > 0 &&
            root.Spec.health - root.Health == Hits(sim, root) * 30f / (1 << (nodes.Count - 1)), "a root over n - 1 living nodes takes 1 / 2^(n-1) of each shot");
        sim.RemoveRobot(bot.Id);

        // 1 / 2^k, k the living nodes anywhere below (dead ones do not count).
        EnemyState N(EnemyState l = null, EnemyState r = null) => new EnemyState { Node = new TreeNode { Left = l, Right = r } };
        var deadRight = N(N(), N(N(), N())); deadRight.Node.Right.Active = false;
        Assert(N().Node.DamageScale == 1 && N(N()).Node.DamageScale == .5f && N(N(), N()).Node.DamageScale == .25f &&
            N(N(), N(N(), N())).Node.DamageScale == 1f / 16 && deadRight.Node.DamageScale == 1f / 8, "damage scale 1, 1/2, 1/4, 1/16, 1/8 with a dead middle");

        // A node that falls takes its living subtree with it: one shot that fells the root fells the whole tree, nothing rides on.
        sim = Make(deep); sim.Start(); Seconds(sim, 1);
        nodes = sim.Enemies.ToList();
        Robot(sim, Nearest, new Vector2(0, 2), damage: 30 << nodes.Count);
        Seconds(sim, 1.5);
        Assert(nodes.All(e => !e.Active) && sim.Kills == nodes.Count && sim.Leaks == 0, $"the felled root fells all {nodes.Count} nodes");

        // Leaves first still pays: a shot at a node with children is scaled, a leaf takes it whole; once both children die the parent is open.
        sim = Make(deep, health: 100); sim.Start(); Seconds(sim, 1);
        nodes = sim.Enemies.ToList(); root = nodes[0];
        var inner = nodes.First(e => e.Node.Depth == 2 && !e.Node.Open);
        Assert(nodes.Where(e => e.Node.Open).All(e => e.Node.Depth == 3 || e.Node.Left == null && e.Node.Right == null), "the open nodes are the leaves");
        string Walk(EnemyState n) { var path = ""; for (var p = n; p.Node.Parent != null; p = p.Node.Parent) path = ((p.Node.Slot & 1) == 0 ? ".left" : ".right") + path; return path; }
        // Shoot that inner node by its path from the root: a part of each shot; then each of its children, then it.
        RobotState Aim(string path) => Robot(sim, "while True:\n    n = get_nearest_enemy()\n" +
            string.Concat(path.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(side => "    n = n." + side + "\n")) + "    shoot(n)", new Vector2(0, 2), 50);
        sim.Events.Clear(); bot = Aim(Walk(inner)); Seconds(sim, 1.5);
        float scale = inner.Node.DamageScale;
        Assert(scale < 1 && Hits(sim, inner) > 0 && inner.Health == 100 - Hits(sim, inner) * 50 * scale && bot.Program.Fault == null,
            $"a node with living children takes 1 / 2^k ({scale}): " + Walk(inner));
        sim.RemoveRobot(bot.Id);
        foreach (var child in new[] { inner.Node.Left, inner.Node.Right }.Where(c => c != null))
        {
            bot = Aim(Walk(child)); Seconds(sim, 2.2); sim.RemoveRobot(bot.Id);
            Assert(!child.Active, "the leaf " + Walk(child) + " dies");
        }
        Assert(inner.Node.Open && inner.Active, "its parent is open once its children are dead");
        bot = Aim(Walk(inner)); Seconds(sim, 2.2); sim.RemoveRobot(bot.Id);
        Assert(!inner.Active, "and then it takes damage");
        // e.left / e.right of a dead child, of a leaf and of a non-tree enemy read as None: `if n.left:` is false.
        Assert(PythonTreeCompiler.Compile("robot", PythonTreeParser.Parse("n = get_nearest_enemy()\nif n.left or n.right:\n    shoot(n.left)")).Contains("if n.left or n.right:"), "or and e.left compile");

        // A melee slash() over a tree cuts only its open nodes, at full damage (20 fells a 20 HP leaf); the inner nodes are not
        // touched, even the ones this swing opened; the next swing cuts those.
        sim = Make(deep, health: 20); sim.Start(); Seconds(sim, 1);
        nodes = sim.Enemies.ToList();
        var warrior = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 3, damage = 20, interval = .5f }, (int)RobotRole.Melee, nodes[0].Position + new Vector2(1, 2), out _);
        var open = nodes.Where(e => e.Node.Open).ToList();
        Assert(warrior != null && open.Count < nodes.Count, "a warrior beside a tree with inner nodes");
        sim.RequestAction(warrior.Id, RobotAction.Slash); Seconds(sim, .6);
        Assert(open.All(e => !e.Active) && nodes.Except(open).All(e => e.Active && e.Health == 20), $"one slash() fells the {open.Count} leaves, the {nodes.Count - open.Count} inner nodes untouched");
        var opened = nodes.Where(e => e.Active && e.Node.Open).ToList();
        sim.RequestAction(warrior.Id, RobotAction.Slash); Seconds(sim, .6);
        Assert(opened.Count > 0 && opened.All(e => !e.Active), "the next slash() cuts the nodes the first one opened");

        // The snippet kills the whole tree, root last, nothing leaks.
        foreach (int depth in new[] { 1, 2, 3 })
        {
            sim = Make(SeedOfDepth(depth)); sim.Start(); Seconds(sim, 1);
            nodes = sim.Enemies.ToList(); root = nodes[0];
            bot = Robot(sim, Snippet, new Vector2(0, 2));
            int rootDiedAt = -1, killed = 0;
            for (int t = 0; t < 60 * 30 && sim.Phase == BattlePhase.Running; t++)
            {
                sim.Advance(1.0 / 60);
                foreach (var evt in sim.Events.Where(e => e.Kind == "killed")) { killed++; if (evt.Target == root.Id) rootDiedAt = killed; }
                sim.Events.Clear();
            }
            Assert(bot.Program.Fault == null && sim.Phase == BattlePhase.Victory && sim.Leaks == 0 && killed == nodes.Count && rootDiedAt == nodes.Count,
                $"depth {depth}: the snippet kills all {nodes.Count} nodes, the root last ({sim.Phase}, leaks {sim.Leaks}, kills {killed}): {bot.Program.Fault}");
        }

        // Leaks: the tree reaches the core with some leaves cut; every living node is one leak.
        sim = Make(deep); sim.Start(); Seconds(sim, 1);
        nodes = sim.Enemies.ToList();
        bot = Robot(sim, Snippet, new Vector2(-14, 2), range: 3);
        Seconds(sim, 3); sim.RemoveRobot(bot.Id);
        int living = nodes.Count(e => e.Active);
        Assert(living > 0 && living < nodes.Count, $"some leaves cut ({nodes.Count - living} of {nodes.Count})");
        Seconds(sim, 40);
        Assert(sim.Leaks == living && sim.BaseHealth == Math.Max(0, 12 - living), $"{living} living nodes through, {sim.Leaks} leaks (core {sim.BaseHealth})");

        Console.WriteLine($"Tree checks passed: {checks} (depths over 5000 seeds: {string.Join(", ", seen.Skip(1))})");
    }
}
