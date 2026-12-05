using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using CodingGame.Defense.Editor;

// The Reflector: normal for reflectOff, reflecting for reflectOn, from its spawn; it stands still while it reflects. A hit
// made while it reflects does it no harm and knocks the robot that made it down for KnockdownSeconds (robots have no health
// since 2026-12-03): the robot does nothing meanwhile and its code waits as in a cooldown, then carries on. e.reflecting
// and `and`; my_hp() is gone.
static class ReflectorCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("ReflectorCheck: " + name); checks++; }
    public const string Snippet =
        "while True:\n" +
        "    for e in get_enemies():\n" +
        "        if e.type == Enemy.Reflector and e.reflecting:\n" +
        "            continue\n" +
        "        shoot(e)\n" +
        "        break\n";
    const string Plain = "while True:\n    e = get_nearest_enemy()\n    shoot(e)\n";
    const string OldMelee = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.reflecting:\n        continue\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n        slash()";
    static SpawnGroup Reflectors(int count, float health, float speed) => new SpawnGroup {
        Enemy = new EnemySpec { type = EnemyType.Reflector, health = health, speed = speed, reflectOn = 2, reflectOff = 3 }, Count = count, Interval = .7f };
    static DefenseSimulation Make(params SpawnGroup[] wave) => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-20, -10), Max = new Vector2(20, 10),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-15, 0), new Vector2(15, 0) }, 1) }, Waves = new[] { wave } });
    static RobotState Robot(DefenseSimulation sim, RobotRole role = RobotRole.Ranged, string code = null, Vector2? at = null)
    {
        var bot = sim.Place(new RobotSpec { role = role, range = 40, damage = 7, interval = 1.6f, projectileSpeed = 1000 }, (int)role, at ?? new Vector2(0, 3), out var error);
        Assert(bot != null, "robot placed: " + error);
        if (code != null) sim.ApplyProgram(bot.Id, "robot", PythonTreeParser.Parse(code));
        return bot;
    }
    static void Seconds(DefenseSimulation sim, double s) { for (int i = 0; i < (int)Math.Round(s * 60); i++) sim.Advance(1.0 / 60); }
    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;

    public static void Run()
    {
        // The code: `a and b` and e.reflecting read back as the Python the player sees; my_hp() and a robot's hp are no more.
        Assert(PythonTreeCompiler.Compile("robot", PythonTreeParser.Parse(Snippet)).Contains("if e.type == Enemy.Reflector and e.reflecting:"), "the snippet compiles");
        bool Rejects(string code) { try { PythonTreeCompiler.Compile("r", PythonTreeParser.Parse(code)); return false; } catch (FormatException) { return true; } }
        Assert(Rejects("x = 3\nif x.reflecting:\n    break"), "reflecting needs an Enemy");
        Assert(Rejects("while True:\n    if my_hp() < 50:\n        break"), "my_hp() is not in the language");
        Assert(Rejects("for r in get_robots():\n    if r.hp < 30:\n        break"), "a robot has no hp");

        // The visible timer: 3 s normal, then 2 s reflecting, again and again.
        var timer = Make(Reflectors(1, 1000, .01f)); Robot(timer); timer.Start();
        Seconds(timer, .5); var r = timer.Enemies.Single();
        Assert(!r.Reflecting && Near(r.PhaseEnds - 3, r.SpawnedAt), "normal first, flips 3 s after the spawn");
        Seconds(timer, 3); Assert(r.Reflecting && timer.Events.Any(e => e.Kind == "reflect-on"), "reflecting after 3 s");
        Seconds(timer, 2); Assert(!r.Reflecting, "normal again after 2 s");

        // It stands still while it reflects and walks on from the same spot when the phase ends.
        var walk = Make(Reflectors(1, 1000, 1)); walk.Start(); Seconds(walk, 1);
        var pacer = walk.Enemies.Single(); var before = pacer.Position;
        Seconds(walk, 1); Assert(pacer.Position.X > before.X, "it walks while normal");
        Seconds(walk, 1.05); Assert(pacer.Reflecting, "reflecting");
        var stopAt = pacer.Position; Seconds(walk, 1.9);
        Assert(pacer.Reflecting && pacer.Position == stopAt, "it does not move while it reflects");
        Seconds(walk, .2); Assert(!pacer.Reflecting && pacer.Position.X > stopAt.X && pacer.Position.X - stopAt.X < .2f, "it walks on from the same spot after");

        // Hits while normal hurt it; a shot fired while it reflects does it nothing and knocks the robot down for 5 s.
        var reflect = Make(Reflectors(1, 1000, .01f)); var shooter = Robot(reflect); reflect.Start(); Seconds(reflect, .5);
        var mirror = reflect.Enemies.Single();
        Assert(reflect.RequestAction(shooter.Id, RobotAction.Attack, mirror.Id) == ActionResult.Executed, "shot while normal");
        Seconds(reflect, .2); Assert(mirror.Health == 993 && !shooter.Down(reflect.Time), "a normal reflector takes the hit");
        Seconds(reflect, 3); Assert(mirror.Reflecting, "now reflecting");
        shooter.NextAction = 0; reflect.Events.Clear();
        Assert(reflect.RequestAction(shooter.Id, RobotAction.Attack, mirror.Id) == ActionResult.Executed, "shot while reflecting");
        Seconds(reflect, .2);
        var down = reflect.Events.SingleOrDefault(e => e.Kind == "robot-down");
        Assert(mirror.Health == 993 && reflect.Events.Any(e => e.Kind == "reflect" && e.Target == shooter.Id) && down != null && down.Target == shooter.Id,
            "it takes nothing; the hit comes back (reflect) and knocks the robot down (robot-down)");
        double fell = shooter.DownUntil - DefenseSimulation.KnockdownSeconds;
        Assert(DefenseSimulation.KnockdownSeconds == 5 && shooter.Down(reflect.Time) && fell > reflect.Time - .2 && fell <= reflect.Time, "down for 5 s from the hit");
        // Down: no action of any kind goes, the Play button waits; nothing is hurt meanwhile.
        shooter.NextAction = 0;
        Assert(reflect.CoolingDown(shooter) && !reflect.CanInvoke(shooter.Id), "down reads as cooling down");
        foreach (var action in new[] { RobotAction.Attack, RobotAction.Slash })
            Assert(reflect.RequestAction(shooter.Id, action, mirror.Id) == ActionResult.CoolingDown, "no " + action + " while down");
        Assert(reflect.RequestAction(shooter.Id, RobotAction.Block, mirror.Id) == ActionResult.Unavailable, "block() is the tank's only");
        Seconds(reflect, shooter.DownUntil - reflect.Time - .05); Assert(shooter.Down(reflect.Time) && mirror.Health == 993, "still down just before 5 s");
        Seconds(reflect, .1); Assert(!shooter.Down(reflect.Time) && !reflect.CoolingDown(shooter), "up after 5 s");
        // A second reflected hit while down only keeps it down longer (the later end).
        var twice = Make(Reflectors(1, 1000, .01f)); var again = Robot(twice); twice.Start(); Seconds(twice, 3.6);
        twice.RequestAction(again.Id, RobotAction.Attack); Seconds(twice, .1); double first = again.DownUntil;
        Assert(twice.KnockDown(again.Id) && again.DownUntil > first && Near(again.DownUntil, twice.Time + 5), "down again: max(DownUntil, now + 5)");

        // Melee too: a slash that lands while it reflects knocks the warrior down.
        var cut = Make(Reflectors(1, 1000, .01f)); var sword = Robot(cut, RobotRole.Melee); cut.Start(); Seconds(cut, 3.6);
        var cutMirror = cut.Enemies.Single(); Assert(cutMirror.Reflecting, "reflecting before the slash");
        cut.RequestAction(sword.Id, RobotAction.Slash); Seconds(cut, 1);
        Assert(cutMirror.Health == 1000 && sword.Down(cut.Time), "a slash comes back: the melee robot is down");

        // Its code waits without a fault and carries on where it was once the robot is up.
        var waiting = Make(Reflectors(1, 1000, .01f)); var coder = Robot(waiting, code: Plain); waiting.Start();
        for (int i = 0; i < 60 * 20 && !coder.Down(waiting.Time); i++) waiting.Advance(1.0 / 60);
        Assert(coder.Down(waiting.Time), "the plain code shoots into the mirror and is knocked down");
        int shots = coder.Executions; var program = coder.Program;
        Seconds(waiting, coder.DownUntil - waiting.Time - .05);
        Assert(coder.Executions == shots && program.Fault == null && program.Running && coder.Program == program, "no shot while down, no fault, still running");
        Seconds(waiting, 4);
        Assert(coder.Executions > shots && program.Fault == null && program.Running, $"shooting again once up ({shots} → {coder.Executions})");

        // The tank: down, it lets go of the ones it holds, holds nobody and its guard waits; up, it holds again.
        var road = Make(new SpawnGroup { Enemy = new EnemySpec { type = EnemyType.Normal, health = 1000, speed = 1 }, Count = 1, Interval = 1 });
        var tank = road.Place(new RobotSpec { role = RobotRole.Tank, range = 2, damage = 1, interval = 2 }, (int)RobotRole.Tank, new Vector2(0, 0), out var placeError);
        Assert(tank != null, "tank placed: " + placeError);
        road.ApplyProgram(tank.Id, "tank", CodingGame.BlockCoding.PythonTreeParser.Parse("while True:\n    block()")); // it holds only while its block() runs
        road.Start();
        for (int i = 0; i < 60 * 30 && !road.Enemies.Any(e => e.BlockedBy == tank.Id); i++) road.Advance(1.0 / 60);
        var walker = road.Enemies.Single(); Assert(walker.BlockedBy == tank.Id, "setup: the tank holds the walker");
        Seconds(road, 1); float guard = tank.Guard; Assert(guard < tank.MaxGuard, "setup: holding wears its guard");
        Assert(road.KnockDown(tank.Id) && walker.BlockedBy == 0, "down: the held one walks on");
        bool held = false; float x = walker.Position.X;
        for (int i = 0; i < 60 * 2; i++) { road.Advance(1.0 / 60); held |= walker.BlockedBy != 0; }
        Assert(!held && walker.Position.X > x + 1 && tank.Guard == guard, "down: it blocks nobody, its guard neither wears nor fills");
        Seconds(road, tank.DownUntil - road.Time + .1);
        walker.Position = new Vector2(-3, 0); walker.NextPoint = 1; // walk it up to the tank again
        for (int i = 0; i < 60 * 5 && walker.BlockedBy == 0; i++) road.Advance(1.0 / 60);
        Assert(!tank.Down(road.Time) && walker.BlockedBy == tank.Id, "up: it holds the road again");

        // No robot stays down: not into the next wave, not on a retry, not after a move; the editor switch turns it off.
        var waves = Make(Reflectors(1, 1, .01f)); var ender = Robot(waves); waves.Start(); Seconds(waves, .2);
        waves.KnockDown(ender.Id); waves.Enemies.Single().Active = false; Seconds(waves, .1);
        Assert(waves.Phase == BattlePhase.Victory && ender.DownUntil == 0, "the wave's end stands it up");
        var retried = Make(Reflectors(1, 1000, .01f)); var lost = Robot(retried); retried.Start(); retried.KnockDown(lost.Id);
        var retry = Make(Reflectors(1, 1000, .01f)); retry.Restore(retried.Checkpoint);
        Assert(retry.Robots.Single().DownUntil == 0, "a retry places it up");
        var moved = Make(Reflectors(1, 1000, .01f)); var mover = Robot(moved); moved.Start(); moved.KnockDown(mover.Id);
        Assert(mover.Down(moved.Time) && moved.MoveRobot(mover.Id, new Vector2(2, 3), out _) && !mover.Down(moved.Time), "a move stands it up");
        var off = Make(Reflectors(1, 1000, .01f)); off.Options.robotDamage = false; var free = Robot(off); off.Start(); Seconds(off, 3.6);
        off.RequestAction(free.Id, RobotAction.Attack); Seconds(off, .1);
        Assert(!free.Down(off.Time) && off.Enemies.Single().Health == 1000 && off.Events.Any(e => e.Kind == "reflect") && !off.Events.Any(e => e.Kind == "robot-down"),
            "robotDamage off: reflected, not knocked down");

        // The lesson: the snippet clears a wave of reflectors and is never knocked down; shooting the nearest one is.
        var smart = Make(Reflectors(3, 28, .25f)); var skipper = Robot(smart, code: Snippet); int smartDowns = 0;
        smart.Start(); for (int i = 0; i < 60 * 70; i++) { smart.Advance(1.0 / 60); smartDowns += smart.Events.Count(e => e.Kind == "robot-down"); smart.Events.Clear(); }
        var blunt = Make(Reflectors(3, 28, .25f)); var naive = Robot(blunt, code: Plain); int bluntDowns = 0;
        blunt.Start(); for (int i = 0; i < 60 * 70; i++) { blunt.Advance(1.0 / 60); bluntDowns += blunt.Events.Count(e => e.Kind == "robot-down"); blunt.Events.Clear(); }
        Assert(smart.Kills == 3 && smart.Leaks == 0 && smartDowns == 0, $"the snippet beats the reflectors untouched (kills {smart.Kills}, downs {smartDowns})");
        Assert(bluntDowns > 0, $"plain shoot(e) is knocked down ({bluntDowns} times)");
        // Melee: a slash hits everything in range, so the hint holds back while any reflector is in range (a reflecting one, or one that starts before the strike lands).
        int MeleeDowns(string code, out int kills)
        {
            var sim = Make(Reflectors(3, 141, 1.51f), new SpawnGroup { Enemy = new EnemySpec { type = EnemyType.Normal, health = 7, speed = 2.15f }, Count = 6, Delay = 20, Interval = 1.2f });
            var bot = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 3.6f, damage = 7, interval = 1 }, (int)RobotRole.Melee, new Vector2(0, 2.5f), out var error);
            Assert(bot != null, "melee placed: " + error);
            sim.ApplyProgram(bot.Id, "robot", PythonTreeParser.Parse(code));
            int downs = 0; sim.Start();
            for (int i = 0; i < 60 * 70; i++) { sim.Advance(1.0 / 60); downs += sim.Events.Count(e => e.Kind == "robot-down"); sim.Events.Clear(); }
            kills = sim.Kills; return downs;
        }
        int meleeDowns = MeleeDowns(LessonCodes.Melee33, out int meleeKills), oldDowns = MeleeDowns(OldMelee, out _);
        Assert(meleeDowns == 0 && meleeKills == 6, $"the melee hint is never knocked down and still cuts the plain ones (downs {meleeDowns}, kills {meleeKills})");
        Assert(oldDowns > 0, $"skipping only a reflecting nearest one is knocked down ({oldDowns} times)");
        Console.WriteLine($"Reflector checks passed: {checks} (snippet robot down {smartDowns} times, {smart.Kills} kills; plain shoot robot down {bluntDowns} times, {blunt.Kills} kills; melee hint down {meleeDowns}, old melee hint down {oldDowns})");
    }
}
