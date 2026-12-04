using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// for e in get_enemies() (front of the road first) with break and the Healer's heal (the shielder and break_shield() left
// the game 2026-12-04). Code is read from Python text the way a tutorial answer is.
static class ForEachCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("ForEachCheck: " + name); checks++; }

    // The loop the user pasted, inside the shooter's program so target is declared on every path.
    public const string PickHealer =
        "while True:\n" +
        "    target = get_nearest_enemy()\n" +
        "    for e in get_enemies():\n" +
        "        if e.type == Enemy.Tank:\n" +
        "            target = e\n" +
        "            break\n" +
        "    shoot(target)\n";
    static SpawnGroup G(EnemyType type, float delay, float health = 100000) =>
        new SpawnGroup { Enemy = new EnemySpec { type = type, health = health, speed = 1, abilityInterval = 2, abilityRadius = 3, abilityAmount = 12 }, Count = 1, Interval = 1, Delay = delay };
    static DefenseSimulation Make(params SpawnGroup[] wave) => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-15, 0), new Vector2(15, 0) }, 1) }, Waves = new[] { wave } });
    static RobotState Shooter(DefenseSimulation sim, string code)
    {
        // Stands by the road's front: the first enemy is always the nearest one.
        var bot = sim.Place(new RobotSpec { role = RobotRole.Ranged, range = 30, damage = 20, interval = 1, projectileSpeed = 1000 }, (int)RobotRole.Ranged, new Vector2(5, 2), out _);
        Assert(bot != null, "shooter placed");
        sim.ApplyProgram(bot.Id, "robot", PythonTreeParser.Parse(code));
        if (sim.Phase == BattlePhase.Running) sim.Invoke(bot.Id); // placed mid-battle: start its function as Play does
        return bot;
    }
    static void Seconds(DefenseSimulation sim, double s) { for (int i = 0; i < (int)(s * 60); i++) sim.Advance(1.0 / 60); }

    public static void RunAll()
    {
        var parsed = PythonTreeParser.Parse(PickHealer);
        Assert(PythonTreeCompiler.Compile("robot", parsed) == "def robot():\n" + string.Concat(PickHealer.Split('\n').Where(l => l.Length > 0).Select(l => "    " + l + "\n")),
            "the pasted loop compiles back to the same Python");
        bool Refused(string code) { try { PythonTreeCompiler.Compile("r", PythonTreeParser.Parse(code)); return false; } catch (Exception) { return true; } }
        Assert(Refused("e = get_nearest_enemy()\nbreak_shield(e)") && Refused("e = get_nearest_enemy()\nx = e.shield"), "shield and break_shield() left with the shielder");
        Assert(!PythonTreeCompiler.HasStaleEnemyLoop(parsed), "a for-each's variable is a new enemy every turn: not a stale aim");
        bool Rejects(string code) { try { PythonTreeCompiler.Compile("r", PythonTreeParser.Parse(code)); return false; } catch (FormatException) { return true; } }
        Assert(Rejects("for e in get_enemies():\n    x = 1\nshoot(e)"), "the loop variable is not definite after the loop");
        Assert(Rejects("for e in get_nearest_enemy():\n    shoot(e)"), "for-each takes get_enemies() only");

        // A normal enemy in front (the shooter's nearest), two tanks behind it: the code picks the front tank and breaks
        // there (without the break the last one, the back tank, would be the target). Enemy.Healer left the language 2026-12-05.
        var sim = Make(G(EnemyType.Normal, 0), G(EnemyType.Tank, 1.5f), G(EnemyType.Tank, 3));
        var bot = Shooter(sim, PickHealer);
        sim.Start(); Seconds(sim, 3.2);
        var normal = sim.Enemies[0]; var front = sim.Enemies[1]; var back = sim.Enemies[2];
        Assert(front.Spec.type == EnemyType.Tank && back.Spec.type == EnemyType.Tank && sim.RemainingPath(front) < sim.RemainingPath(back), "tanks spawned in order");
        sim.Events.Clear(); Seconds(sim, 1.1);
        var shots = sim.Events.Where(e => e.Kind == "shot").Select(e => e.Target).ToList();
        Assert(bot.Program.Fault == null && shots.Count > 0, "the loop runs and shoots: " + bot.Program.Fault);
        Assert(Rules.Nearest(sim.Enemies.Where(e => e.Active), bot.Position) == normal, "the tank is not the nearest enemy");
        Assert(shots.All(t => t == front.Id), "the shot goes at the front tank, so break left the loop on it");

        // Healer: heals the others in its radius up to their health, not itself.
        sim = Make(G(EnemyType.Normal, 0, 100), G(EnemyType.Healer, 1, 100));
        sim.Start(); Seconds(sim, 1.05);
        normal = sim.Enemies[0]; var healer = sim.Enemies[1];
        normal.Health = 50; healer.Health = 50;
        Seconds(sim, 2.1);
        Assert(normal.Health == 62 && healer.Health == 50, $"healer heals 12 on others, not itself ({normal.Health}, {healer.Health})");
        normal.Health = 95; Seconds(sim, 2);
        Assert(normal.Health == 100, "a heal stops at full health");

        Console.WriteLine("ForEach/healer checks passed: " + checks);
    }
}
