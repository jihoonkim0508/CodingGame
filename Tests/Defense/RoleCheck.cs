using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// Three robots: melee and ranged do every attack action at full strength (no class penalty), the tank holds the road. The
// game's ranged robot is the anti-tank one: it hits hard, reaches far and attacks slowly; the melee robot swings often and close.
// The utility robot and its slow() left the game (2026-12-01): roles renumbered 0..2, slow kept as a retired int. The buff is gone.
static class RoleCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("RoleCheck: " + name); checks++; }
    static readonly RobotAction[] AttackActions = { RobotAction.Attack, RobotAction.Slash, RobotAction.Boom, RobotAction.Block };
    static DefenseSimulation Make() => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-15, 0), new Vector2(15, 0) }, 1) },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec { health = 100000, speed = .01f }, Count = 1, Interval = 1 } } } });
    static RobotState Place(DefenseSimulation sim, RobotRole role, float x, float range = 30) =>
        sim.Place(new RobotSpec { role = role, range = range, damage = 8, interval = 1, projectileSpeed = 1000 }, (int)role, new Vector2(x, 3), out _)
        ?? throw new Exception("RoleCheck: placed " + role);
    static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

    public static void Run()
    {
        Assert(Rules.RoleCount == 3 && (int)RobotRole.Melee == 0 && (int)RobotRole.Ranged == 1 && (int)RobotRole.Tank == 2,
            "three roles, Melee 0, Ranged 1, Tank 2 (renumbered when the utility left)");
        Assert(Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => (int)r).SequenceEqual(new[] { 0, 1, 2 }), "roles 0.. in role order (the role-indexed tables)");
        Assert((int)RobotAction.Attack == 4 && (int)RobotAction.Slow == 5 && (int)RobotAction.BreakShield == 6 && (int)BlockKind.Slow == 23 && BlockKinds.Retired(BlockKind.Slow) &&
            BlockKinds.Retired(BlockKind.Shield) && BlockKinds.Retired(BlockKind.BreakShield) && !DefenseProgression.ItemKinds.Contains(BlockKind.BreakShield) &&
            !DefenseProgression.ItemKinds.Contains(BlockKind.Slow), "actions and blocks keep their ints, slow (5, 23), shield and break_shield retired");
        Assert(Rules.NativeAction(RobotRole.Melee) == RobotAction.Slash && Rules.NativeAction(RobotRole.Ranged) == RobotAction.Attack &&
            Rules.NativeAction(RobotRole.Tank) == RobotAction.Block, "native actions");

        var sim = Make();
        var melee = Place(sim, RobotRole.Melee, -2, 3.6f); var ranged = Place(sim, RobotRole.Ranged, 0, 7);
        Assert(melee.Damage == 8 && ranged.Damage == 8 && melee.Interval == 1 && ranged.Interval == 1, "melee and ranged on the same numbers");
        sim.Start();
        Assert(sim.RequestAction(melee.Id, RobotAction.Buff) == ActionResult.Unavailable && sim.RequestAction(ranged.Id, RobotAction.Buff) == ActionResult.Unavailable &&
            sim.RequestAction(ranged.Id, RobotAction.Slow) == ActionResult.Unavailable, "no robot buffs or slows any more");
        bool refused = false; try { PythonTreeParser.Parse("slow(get_nearest_enemy())"); } catch (Exception) { refused = true; }
        Assert(refused, "slow() is not Python the game reads");

        // On the same numbers melee and ranged do every attack action and hit as hard (no class penalty).
        foreach (var action in AttackActions)
        {
            var a = Make(); var near = Place(a, RobotRole.Melee, -14.5f); a.Start(); for (int i = 0; i < 30; i++) a.Advance(1.0 / 60);
            var b = Make(); var far = Place(b, RobotRole.Ranged, -14.5f); b.Start(); for (int i = 0; i < 30; i++) b.Advance(1.0 / 60);
            Assert(a.RequestAction(near.Id, action) == ActionResult.Executed && b.RequestAction(far.Id, action) == ActionResult.Executed, "both do " + action);
            for (int i = 0; i < 120; i++) { a.Advance(1.0 / 60); b.Advance(1.0 / 60); }
            Assert(a.Enemies[0].Health == b.Enemies[0].Health && a.Enemies[0].Health < 100000, "the same damage: " + action);
        }
        // The game's own robots: the Shooter (ranged) is the anti-tank robot (2026-12-04, restored from 9aa21d5b): a hit
        // more than twice the Warrior's, the longer reach and the slower attack; otherwise the assets match.
        string Stats(string file) => Regex.Match(File.ReadAllText(Path.Combine(Root, "Assets/!_Project/Defense/Data", file)), @"  stats:\n((?:    .*\n)+)").Groups[1].Value.Replace("\r", "");
        string Without(string stats, params string[] fields) => string.Join("\n", stats.Split('\n').Where(l => !fields.Any(f => l.TrimStart().StartsWith(f + ":"))));
        string warrior = Stats("Warrior.asset"), shooter = Stats("Shooter.asset");
        Assert(Regex.IsMatch(warrior, @"role: 0\n") && Regex.IsMatch(shooter, @"role: 1\n") && Regex.IsMatch(Stats("Tank.asset"), @"role: 2\n"),
            "robot assets carry Melee 0, Ranged 1, Tank 2");
        float Stat(string stats, string field) => float.Parse(Regex.Match(stats, "    " + field + @": ([\d.]+)\n").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert(Without(warrior, "role", "range", "damage", "interval") == Without(shooter, "role", "range", "damage", "interval") && warrior.Contains("range: 3.6") && shooter.Contains("range: 7") &&
            Stat(shooter, "damage") >= 2 * Stat(warrior, "damage") && Stat(shooter, "interval") > Stat(warrior, "interval"), "ranged asset: anti-tank (hits over twice as hard, slower, farther), otherwise as melee");
        foreach (var dropped in new[] { "Bomber.asset", "Utility.asset", "Buffer.asset" }) Assert(!File.Exists(Path.Combine(Root, "Assets/!_Project/Defense/Data", dropped)), "dropped robot gone: " + dropped);
        var data = GameDataTables.Parse(File.ReadAllText(Path.Combine(Root, "GameData/Award.md")), File.ReadAllText(Path.Combine(Root, "GameData/Balance.md")), 1.2f);
        var m = data.Robots.Single(r => r.Role == RobotRole.Melee); var r2 = data.Robots.Single(r => r.Role == RobotRole.Ranged);
        Assert(r2.Damage >= 2 * m.Damage && m.Interval < r2.Interval && m.Range < r2.Range && data.Robots.Count == 3, "Balance.md: the ranged robot hits harder, slower and farther than melee");
        Assert(r2.Damage == Stat(shooter, "damage") && r2.Interval == Stat(shooter, "interval") && m.Damage == Stat(warrior, "damage") && m.Interval == Stat(warrior, "interval"),
            "Balance.md's robot rows are the assets'");
        // Every serialized role in the campaign is one of the three.
        var roles = Regex.Matches(File.ReadAllText(Path.Combine(Root, "Assets/!_Project/Defense/Tutorial/Stage1/StageOneCampaign.asset")), @"- role: (\d+)").Select(x => int.Parse(x.Groups[1].Value)).ToArray();
        Assert(roles.Length > 0 && roles.All(v => v >= 0 && v <= 2) && roles.Contains(2), "campaign roles are 0..2, the tank among them");
        Console.WriteLine($"Role checks passed: {checks}");
    }
}
