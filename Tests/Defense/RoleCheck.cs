using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// Three robots, each with its own attacks (melee slash() and block(), ranged shoot(), tank block()): another robot's attack still
// runs, at a tenth of the damage (DefenseBalanceRules.reducedStrength, 2026-12-05). The tank holds the road. The
// game's ranged robot is the anti-tank one: it hits hard, reaches far and attacks slowly; the melee robot swings often and close.
// The utility robot and its slow() left the game (2026-12-01): roles renumbered 0..2, slow kept as a retired int. The buff is gone.
static class RoleCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("RoleCheck: " + name); checks++; }
    static readonly RobotAction[] AttackActions = { RobotAction.Attack, RobotAction.Slash, RobotAction.Block };
    static DefenseSimulation Make() => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-15, 0), new Vector2(15, 0) }, 1) },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec { health = 100000, speed = .01f }, Count = 1, Interval = 1 } } } });
    static RobotState Place(DefenseSimulation sim, RobotRole role, float x, float range = 30, float y = 3) =>
        sim.Place(new RobotSpec { role = role, range = range, damage = 8, interval = 1, projectileSpeed = 1000 }, (int)role, new Vector2(x, y), out _)
        ?? throw new Exception("RoleCheck: placed " + role);
    static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

    public static void Run()
    {
        Assert(Rules.RoleCount == 3 && (int)RobotRole.Melee == 0 && (int)RobotRole.Ranged == 1 && (int)RobotRole.Tank == 2,
            "three roles, Melee 0, Ranged 1, Tank 2 (renumbered when the utility left)");
        Assert(Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => (int)r).SequenceEqual(new[] { 0, 1, 2 }), "roles 0.. in role order (the role-indexed tables)");
        Assert((int)RobotAction.Boom == 3 && (int)RobotAction.Attack == 4 && (int)RobotAction.Slow == 5 && (int)RobotAction.BreakShield == 6 && (int)BlockKind.Slow == 23 && BlockKinds.Retired(BlockKind.Slow) &&
            BlockKinds.Retired(BlockKind.Shield) && BlockKinds.Retired(BlockKind.BreakShield) && !DefenseProgression.ItemKinds.Contains(BlockKind.BreakShield) &&
            !DefenseProgression.ItemKinds.Contains(BlockKind.Slow), "actions and blocks keep their ints, slow (5, 23), shield and break_shield retired");
        Assert((int)BlockKind.Wait == 1 && (int)BlockKind.Block == 20 && (int)BlockKind.Boom == 21 && (int)BlockKind.Shot == 22 && BlockKinds.Retired(BlockKind.Wait) && BlockKinds.Retired(BlockKind.Boom) &&
            !DefenseProgression.ItemKinds.Contains(BlockKind.Wait) && !DefenseProgression.ItemKinds.Contains(BlockKind.Boom), "wait() and boom() retired (2026-12-05), the ints after them kept");
        Assert(Rules.NativeAction(RobotRole.Melee) == RobotAction.Slash && Rules.NativeAction(RobotRole.Ranged) == RobotAction.Attack &&
            Rules.NativeAction(RobotRole.Tank) == RobotAction.Block, "native actions");

        var sim = Make();
        var melee = Place(sim, RobotRole.Melee, -2, 3.6f); var ranged = Place(sim, RobotRole.Ranged, 0, 7);
        Assert(melee.Damage == 8 && ranged.Damage == 8 && melee.Interval == 1 && ranged.Interval == 1, "melee and ranged on the same numbers");
        sim.Start();
        Assert(sim.RequestAction(melee.Id, RobotAction.Buff) == ActionResult.Unavailable && sim.RequestAction(ranged.Id, RobotAction.Buff) == ActionResult.Unavailable &&
            sim.RequestAction(ranged.Id, RobotAction.Slow) == ActionResult.Unavailable && sim.RequestAction(ranged.Id, RobotAction.Boom) == ActionResult.Unavailable, "no robot buffs, slows or throws bombs any more");
        bool refused = false; try { PythonTreeParser.Parse("slow(get_nearest_enemy())"); } catch (Exception) { refused = true; }
        Assert(refused, "slow() is not Python the game reads");
        // block() takes no argument now: block(x) is an 오류 as any call with a wrong argument count. wait() and boom() are no
        // names the game knows: wait(1) is refused as an unknown call with an argument, boom() compiles to a missing function.
        string Refused(Action read) { try { read(); return null; } catch (Exception error) { return error.Message; } }
        Assert(Refused(() => PythonTreeParser.Parse("block(get_nearest_enemy())")) == "block()의 괄호 안은 비워 둬요." &&
            Refused(() => PythonTreeParser.Parse("slash(get_nearest_enemy())")) == "slash()의 괄호 안은 비워 둬요.", "block(x) is refused as slash(x) is");
        var plain = PythonTreeParser.Parse("block()");
        Assert(plain.Single().Kind == BlockKind.Block && plain.Single().Arguments.Count == 0 && PythonTreeCompiler.Compile("r", plain).Contains("block()"), "block() reads and compiles with no argument");
        Assert(Refused(() => PythonTreeParser.Parse("wait(1)")) != null && !PythonTreeParser.Known("wait") && !PythonTreeParser.Known("boom") &&
            PythonTreeParser.Parse("boom()").Single().Kind == BlockKind.Call && Refused(() => PythonTreeCompiler.Compile("r", PythonTreeParser.Parse("boom()"))) != null,
            "wait() and boom() are unknown names");
        Assert(Refused(() => PythonTreeCompiler.Compile("r", new[] { new CodeBlock(BlockKind.Boom, "0", new CodeBlock(BlockKind.NearestEnemy)) })) != null &&
            Refused(() => PythonTreeCompiler.Compile("r", new[] { new CodeBlock(BlockKind.Wait, "0", new CodeBlock(BlockKind.Number, "1")) })) != null, "old wait/boom blocks do not compile");

        // Every robot does every attack: its own at full damage (8), another robot's at a tenth (0.8). The tank's block() is the hold
        // (no damage); a ranged robot's block() stuns for a tenth of the time too.
        Assert(Rules.Native(RobotRole.Melee, RobotAction.Slash) && Rules.Native(RobotRole.Melee, RobotAction.Block) && !Rules.Native(RobotRole.Melee, RobotAction.Attack) &&
            Rules.Native(RobotRole.Ranged, RobotAction.Attack) && !Rules.Native(RobotRole.Ranged, RobotAction.Slash) && !Rules.Native(RobotRole.Ranged, RobotAction.Block) &&
            Rules.Native(RobotRole.Tank, RobotAction.Block) && !Rules.Native(RobotRole.Tank, RobotAction.Slash) && !Rules.Native(RobotRole.Tank, RobotAction.Attack) &&
            new DefenseBalanceRules().reducedStrength == .1f, "own attacks: melee slash/block, ranged shoot, tank block; the rest at 0.1");
        foreach (RobotRole role in Enum.GetValues(typeof(RobotRole)))
            foreach (var action in AttackActions)
            {
                if (role == RobotRole.Tank && action == RobotAction.Block) continue;
                var a = Make(); var bot = Place(a, role, -14.5f, y: role == RobotRole.Tank ? 0 : 3); bot.AutoExecute = false; a.Start(); for (int i = 0; i < 30; i++) a.Advance(1.0 / 60);
                double at = a.Time;
                Assert(a.RequestAction(bot.Id, action) == ActionResult.Executed, role + " does " + action);
                if (action == RobotAction.Block)
                {
                    double stun = a.Enemies[0].Effects.Single(e => e.Source == bot.Id).StunUntil - at;
                    Assert(Math.Abs(stun - (Rules.Native(role, action) ? 2 : .2)) < .01, $"{role} block(): stunned for {stun} s");
                }
                for (int i = 0; i < 120; i++) a.Advance(1.0 / 60);
                float dealt = 100000 - a.Enemies[0].Health, wanted = Rules.Native(role, action) ? 8 : .8f;
                Assert(Math.Abs(dealt - wanted) < .02f, $"{role} {action}: {dealt} damage, wanted {wanted}");
            }
        // The debrief names it: a ranged robot that only slashed hears its own attack is stronger.
        var weak = Make(); var slasher = Place(weak, RobotRole.Ranged, -14.5f);
        weak.ApplyProgram(slasher.Id, "robot_1", PythonTreeParser.Parse("while True:\n    slash()\n"));
        weak.Start(); for (int i = 0; i < 180; i++) weak.Advance(1.0 / 60);
        Assert(slasher.ActionsThisWave > 0 && DefenseDebrief.Diagnose(weak, slasher) == DefenseDebrief.Issue.Reduced &&
            DefenseDebrief.Advice(weak, slasher, DefenseDebrief.Issue.Reduced).Contains("10%"), "debrief: another robot's attack, at 10%");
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
