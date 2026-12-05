using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;

// 탱커 로봇 (2026-11-26, on the road again 2026-12-03): it stands on the road, its body inside it, and holds it within blockRadius; the ones behind the
// held enemy queue, up to 3 held (4, 5 at levels 2, 3; the rest walk past); held enemies wear its guard by their summed weight
// (a tank-type 2.5, a stunned one nothing) until it falls, they walk on, and it stands up full; a boss is slowed, not held.
// The buff is gone.
static class TankCheck
{
    static int checks;
    static void Assert(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    static RobotSpec Tank() => new RobotSpec { role = RobotRole.Tank, range = 2.6f, damage = 2, interval = 2.5f, radius = .75f, blockRadius = 2.2f, guard = 10, knockback = 3, duration = 1.2f };
    static RobotSpec Other(RobotRole role) => new RobotSpec { role = role, range = 5, damage = 5, interval = 1 };
    static BattleSetup Setup(int count, EnemyType type = EnemyType.Normal, bool boss = false) => new BattleSetup {
        Min = new Vector2(-14, -6), Max = new Vector2(14, 6), BaseHealth = 20,
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => r == RobotRole.Tank ? Tank() : Other(r)).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-12, 0), new Vector2(12, 0) }, .8f) },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec { type = type, health = 1000, speed = 2, weight = type == EnemyType.Tank ? 2.5f : 1 }, Count = count, Interval = .5f, Boss = boss } } },
        RulesConfig = new DefenseBalanceRules { maxLevel = 3 } };
    static void Advance(DefenseSimulation sim, double seconds) { for (int i = 0; i < (int)Math.Round(seconds * 60); i++) sim.Advance(1.0 / 60); }
    // The tank holds only while its block() runs (2026-12-05): placed with `while True: block()` unless code is false.
    static RobotState Place(DefenseSimulation sim, Vector2 at, bool code = true)
    {
        var bot = sim.Place(Tank(), (int)RobotRole.Tank, at, out var error) ?? throw new Exception(error);
        if (code) sim.ApplyProgram(bot.Id, "robot_" + bot.Id, PythonTreeParser.Parse("while True:\n    block()"));
        return bot;
    }

    public static void Run()
    {
        Assert((int)RobotRole.Tank == 2 && Rules.RoleCount == 3, "three roles, Tank is 2");
        Assert(Rules.NativeAction(RobotRole.Tank) == RobotAction.Block && Rules.RoleName(RobotRole.Tank) == "탱커 로봇", "the tank bashes");
        // Placed on the road, its whole body inside it; not beside it, not hanging over its edge.
        var held = new DefenseSimulation(Setup(3));
        Assert(held.PlacementError(Tank(), new Vector2(0, 1.6f)) != null && held.PlacementError(Tank(), new Vector2(0, .5f)) != null, "the tank stands only inside the road");
        var tank = Place(held, new Vector2(0, 0));
        Assert(tank.Guard == 10 && !tank.Holding(0), "placed with a full guard, not holding before its first block()");
        held.Start(); Advance(held, 5.5); // the zone starts 9.8 from the spawn, 4.9 s at speed 2
        var front = held.Enemies.OrderBy(e => held.RemainingPath(e)).First();
        float edge = -2.2f;
        Assert(front.BlockedBy == tank.Id && !front.Queued && Math.Abs(front.Position.X - edge) < .05f, $"the first enemy stops where the road enters the hold zone (x {front.Position.X:0.00}, edge {edge:0.00})");
        Assert(held.Events.Any(e => e.Kind == "hold" && e.Source == tank.Id) && tank.HeldThisWave == 1, "a hold event and the count for the debrief");
        Advance(held, 1);
        var line = held.Enemies.OrderBy(e => held.RemainingPath(e)).ToArray();
        Assert(line.Length == 3 && line.All(e => e.BlockedBy == tank.Id) && line.Skip(1).All(e => e.Queued), "the two behind queue, held by the same tank");
        Assert(line.Zip(line.Skip(1), (a, b) => held.RemainingPath(b) - held.RemainingPath(a)).All(gap => gap >= DefenseSimulation.QueueGap - .05f && gap < DefenseSimulation.QueueGap + .05f),
            "the line waits QueueGap apart");
        // Three held wear 3 a second: the guard breaks about 10/3 s after the line formed, the three walk on.
        float before = tank.Guard; Advance(held, .5);
        Assert(Math.Abs(before - tank.Guard - 1.5f) < .1f, $"three held wear 3 a second ({before - tank.Guard:0.00} in .5 s)");
        double broke = -1;
        for (int i = 0; i < 600 && broke < 0; i++) { held.Advance(1.0 / 60); if (tank.Knocked(held.Time)) broke = held.Time; }
        Assert(broke > 0 && held.Events.Any(e => e.Kind == "guard-break") && tank.KnockedThisWave == 1, "the guard runs out: it falls");
        Assert(held.Enemies.All(e => e.BlockedBy == 0) && Math.Abs(tank.KnockedUntil - broke - 3) < .02, "knocked back 3 s, the held ones let go");
        float x = held.Enemies.Max(e => e.Position.X); Advance(held, 1);
        Assert(held.Enemies.Max(e => e.Position.X) > x + 1.5f && tank.Guard > 2 && tank.Guard < 5, $"they walk past while the guard fills again ({tank.Guard:0.0})");
        Advance(held, 2.1);
        Assert(tank.Holding(held.Time) && Math.Abs(tank.Guard - tank.MaxGuard) < .01f, "it stands up with its guard full");

        // Six come: it holds the first three, the other three walk past it; level 3 holds five, with a guard of 10 + 2 × 5 and a 2 s fall.
        var crowd = new DefenseSimulation(Setup(6)); var keeper = Place(crowd, new Vector2(0, 0));
        crowd.Start(); Advance(crowd, 8);
        Assert(crowd.Enemies.Count(e => e.BlockedBy == keeper.Id) == 3 && crowd.Enemies.Count(e => e.BlockedBy == 0 && e.Position.X > 0) >= 1 && keeper.Holding(crowd.Time),
            $"level 1 holds three, the rest walk past ({crowd.Enemies.Count(e => e.BlockedBy == keeper.Id)} held)");
        var big5 = new DefenseSimulation(Setup(6)); big5.SetCoins(1000); var top = Place(big5, new Vector2(0, 0));
        Assert(big5.UpgradeRobot(top.Id) && big5.UpgradeRobot(top.Id) && top.Level == 3 && top.HoldLimit == 5 && top.MaxGuard == 20 && top.Knockback == 2 && top.Guard == 20,
            $"level 3: holds {top.HoldLimit}, guard {top.MaxGuard}, fall {top.Knockback}");
        big5.Start(); Advance(big5, 6);
        Assert(big5.Enemies.Count(e => e.BlockedBy == top.Id) == 5, $"level 3 holds five ({big5.Enemies.Count(e => e.BlockedBy == top.Id)})");
        before = top.Guard; Advance(big5, .2);
        Assert(Math.Abs(before - top.Guard - 1) < .05f, $"five held wear 5 a second ({(before - top.Guard) / .2f:0.00})");

        // A tank-type enemy wears 2.5 a second; a stunned one (block()) nothing.
        var heavy = new DefenseSimulation(Setup(1, EnemyType.Tank)); var wall = Place(heavy, new Vector2(0, 0));
        heavy.Start(); Advance(heavy, 6); before = wall.Guard; Advance(heavy, .4);
        Assert(heavy.Enemies.Single().BlockedBy == wall.Id && Math.Abs(before - wall.Guard - 1) < .05f, $"a tank-type enemy wears 2.5 a second ({(before - wall.Guard) / .4f:0.00})");
        Assert(wall.Executions > 0 && !heavy.Enemies.Single().Stunned(heavy.Time), "the tank's block() is the hold itself: it stuns nothing");

        // No block(), no hold: a tank with no code lets the enemy walk past and wears nothing; with while True: block() it holds it.
        var bare = new DefenseSimulation(Setup(1)); var idle = Place(bare, new Vector2(0, 0), code: false);
        bare.Start(); Advance(bare, 8);
        Assert(bare.Enemies.Single().BlockedBy == 0 && bare.Enemies.Single().Position.X > 2.2f && idle.HeldThisWave == 0 && idle.Guard == 10, "a tank with no code holds nothing: the enemy walks past");
        var looped = new DefenseSimulation(Setup(1)); var blocker = Place(looped, new Vector2(0, 0));
        looped.Start(); Advance(looped, 8);
        Assert(looped.Enemies.Single().BlockedBy == blocker.Id && looped.Enemies.Single().Position.X < 0, "a tank on while True: block() holds the enemy");
        // One block() without a loop holds 0.1 s (2026-12-05, 'block은 0.1초 적을 붙잡는 코드야') and is done after it.
        var once = new DefenseSimulation(Setup(1)); var single = once.Place(Tank(), (int)RobotRole.Tank, new Vector2(0, 0), out _);
        once.Start(); Advance(once, 5.4); double from = once.Time;
        Assert(once.RequestAction(single.Id, RobotAction.Block) == ActionResult.Executed && single.Holding(once.Time) && Math.Abs(single.NextAction - from - Rules.BlockHold) < 1e-6,
            "block() holds and comes back after 0.1 s");
        Advance(once, .15);
        Assert(!single.Holding(once.Time), "one block() holds no longer than 0.1 s and a tick");

        // A boss is not held, only slowed while at the shield.
        var boss = new DefenseSimulation(Setup(1, boss: true)); var stand = Place(boss, new Vector2(0, 0));
        boss.Start(); Advance(boss, 5.5);
        var big = boss.Enemies.Single();
        Assert(big.BlockedBy == 0 && Vector2.Distance(big.Position, stand.Position) <= 2.2f && Math.Abs(big.Speed(boss.Time) - 1) < .01f && stand.Guard < 10,
            $"the boss walks on at half speed through the zone, wearing the guard (speed {big.Speed(boss.Time):0.00}, guard {stand.Guard:0.0})");

        // Two tanks at most (DefenseBalanceRules.roleLimits).
        var many = new DefenseSimulation(Setup(1)); Place(many, new Vector2(-6, 0)); Place(many, new Vector2(6, 0));
        Assert(many.Place(Tank(), (int)RobotRole.Tank, new Vector2(0, 0), out var limit) == null && limit.Contains("탱커 로봇"), "a third tank is refused: " + limit);

        // The buff is gone: no action, no word, no block.
        var plain = new DefenseSimulation(Setup(1)); var melee = plain.Place(Other(RobotRole.Melee), 0, new Vector2(0, 3), out _); plain.Start();
        Assert(plain.RequestAction(melee.Id, RobotAction.Buff) == ActionResult.Unavailable, "RequestAction(Buff) does nothing");
        bool refused = false; try { PythonTreeCompiler.Compile("r", new[] { new CodeBlock(BlockKind.Buff) }); } catch (FormatException) { refused = true; }
        Assert(refused && !DefenseProgression.ItemKinds.Contains(BlockKind.Buff) && !DefenseProgression.ItemKinds.Contains(BlockKind.BuffRobot), "a buff block does not compile and is no item");
        // The wave table cache (not reseeded: its tanks edited by hand): every code parses, every tank's is while True: block().
        using (var table = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../Assets/!_Project/Resources/Dev/WaveSetups.json"))))
            foreach (var wave in table.RootElement.GetProperty("waves").EnumerateArray())
                foreach (var robot in wave.GetProperty("robots").EnumerateArray())
                {
                    string text = robot.GetProperty("code").GetString(), id = wave.GetProperty("id").GetString();
                    bool isTank = robot.GetProperty("role").GetString() == "Tank";
                    if (text == "" && !isTank) continue;
                    Assert(text != "" && PythonTreeParser.Parse(text, out _).Count > 0, $"wave table {id}: code parses");
                    if (isTank) Assert(text.EndsWith("    while True:\n        block()\n"), $"wave table {id}: the tank runs while True: block()");
                }
        Console.WriteLine($"Tank checks passed: {checks} (guard broke {broke:0.0} s into the wave)");
    }
}
