using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;

// The library (2026-12-04; the team board, renamed for the player): a def written there once is called by any robot's code
// in one line and runs as the robot that called it. A robot's own def cards are every robot's too (2026-12-05): the library
// is a place to collect functions. Names never clash.
static class LibraryCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("LibraryCheck: " + name); checks++; }
    static DefenseSimulation Make() => new DefenseSimulation(new BattleSetup { Progression = FixtureProgression.Create(),
        Min = new Vector2(-20, -10), Max = new Vector2(20, 10),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r, damage = 20, interval = .1f, range = 6 }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-10, 0), new Vector2(15, 0) }, 1) },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec { health = 10000, speed = .01f }, Count = 1, Interval = 1 } } } });
    static RobotState Bot(DefenseSimulation sim, float x, string name, string code)
    {
        var bot = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 6, damage = 20, interval = .1f }, (int)RobotRole.Melee, new Vector2(x, 2), out var error);
        Assert(bot != null, "placed: " + error);
        if (code != null) sim.ApplyProgram(bot.Id, name, PythonTreeParser.Parse(code, out _));
        return bot;
    }
    // The library's text as the editor's Python tab and the wave table hold it: its def cards, no header.
    static System.Collections.Generic.List<CodeBlock> Library(string text) => DefenseTeamBoard.Parse(text);
    static void Run(DefenseSimulation sim, int frames) { for (int i = 0; i < frames; i++) sim.Advance(1.0 / 60); }
    static string Error(Action action) { try { action(); return null; } catch (FormatException error) { return error.Message; } }

    public static void Run()
    {
        // Two robots call one library def; the body reads each caller's x and slashes as that caller.
        const string Cut = "\ndef cut():\n    if get_pos_x() < -8:\n        slash()\n";
        var sim = Make();
        sim.ApplyBoard(Library(Cut));
        var a = Bot(sim, -9, "robot_1", "def robot_1():\n    while True:\n        cut()\n");
        var b = Bot(sim, -10, "robot_2", "def robot_2():\n    while True:\n        cut()\n");
        var c = Bot(sim, -7, "robot_3", "def robot_3():\n    while True:\n        cut()\n");
        Assert(sim.SharedFor(a.Id).FunctionNames.SequenceEqual(new[] { "cut" }), "every robot's editor knows the library's cut");
        sim.Start();
        Run(sim, 30);
        Assert(a.Executions > 0 && b.Executions > 0 && c.Executions == 0 && new[] { a, b, c }.All(r => r.Program.Fault == null),
            $"cut runs as each caller: {a.Executions} {b.Executions} {c.Executions} {c.Program.Fault}");
        // The code hologram, inside the library function: the library's line the robot stands at (its slash).
        var body = sim.Board.Functions["cut"].Body.SelectMany(s => new[] { s }.Concat(s.Body)).ToList();
        Assert(body.Contains(a.Program.CurrentBlock), "the hologram shows the library line the robot runs: " + a.Program.CurrentBlock?.Kind);

        // A changed library: every caller runs the new body, without new code of its own; a library that does not compile
        // is refused and the last one kept.
        sim = Make();
        sim.ApplyBoard(Library(Cut));
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    while True:\n        cut()\n");
        sim.ApplyBoard(Library("\ndef cut():\n    wait(1000)\n"));
        sim.Start(); Run(sim, 30);
        Assert(a.Executions == 0 && a.Program.Fault == null && a.Program.Running, "the new cut waits, so the caller does not slash: " + a.Executions);
        sim = Make();
        sim.ApplyBoard(Library(Cut));
        string missing = Error(() => sim.ApplyBoard(Library("\ndef cut():\n    gone()\n")));
        Assert(missing != null && missing.Contains("함수가 없어요") && sim.Board.Functions.ContainsKey("cut") && sim.Board.Source.Contains("slash()"),
            "a library calling a missing function is refused, the last one kept: " + missing);

        // Library functions call each other; the call depth limit still ends a loop of them.
        sim = Make();
        sim.ApplyBoard(Library("\ndef hit():\n    slash()\n\ndef twice():\n    hit()\n    hit()\n"));
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    twice()\n    wait(1000)\n");
        sim.Start(); Run(sim, 60);
        Assert(a.Executions == 2 && a.Program.Fault == null, "twice() calls hit() twice: " + a.Executions + " " + a.Program.Fault);
        sim = Make();
        sim.ApplyBoard(Library("\ndef ping():\n    pong()\n\ndef pong():\n    ping()\n"));
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    ping()\n");
        sim.Start(); Run(sim, 3);
        Assert((a.Program.Fault ?? "").Contains("RecursionError"), "library functions calling each other stop at the depth limit: " + a.Program.Fault);

        // A robot's own def is global too (2026-12-05): another robot calls it with no error and it runs as the caller; two
        // robots may not each have a def of one name. The library is only a place to collect functions.
        sim = Make();
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n\ndef mine():\n    slash()\n");
        b = Bot(sim, -10, "robot_2", null);
        Assert(sim.SharedFor(b.Id).FunctionNames.Contains("mine") && !sim.SharedFor(b.Id).LibraryNames.Contains("mine"), "another robot's def is offered, not as the library's");
        sim.ApplyProgram(b.Id, "robot_2", PythonTreeParser.Parse("def robot_2():\n    mine()\n    wait(1000)\n", out _));
        Assert(b.Program != null && b.Program.Fault == null, "B's call to A's def is applied");
        string twice = Error(() => sim.ApplyProgram(b.Id, "robot_2", PythonTreeParser.Parse("def robot_2():\n    mine()\n\ndef mine():\n    wait(1000)\n", out _)));
        Assert(twice == PythonTreeCompiler.TakenName("mine") && b.Program.Source.StartsWith("def robot_2():\n    mine()\n    wait(1000)"), "a second robot's def of one name is refused: " + twice);
        sim.Start(); Run(sim, 30);
        Assert(a.Executions == 0 && b.Executions == 1 && b.Program.Fault == null, $"A's mine slashes as B: {a.Executions} {b.Executions}");

        // Name clashes are compile errors, the last code (or library) kept.
        sim = Make();
        sim.ApplyBoard(Library(Cut));
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n\ndef mine():\n    slash()\n");
        var kept = a.Program;
        string Clash(Action action) { try { action(); return null; } catch (NameTakenError error) { return error.Message; } }
        Assert(Clash(() => sim.ApplyProgram(a.Id, "robot_1", PythonTreeParser.Parse("def robot_1():\n    cut()\n\ndef cut():\n    slash()\n", out _))) ==
            "'cut'은 라이브러리에 있는 함수 이름이에요. 다른 이름을 써 주세요." && a.Program == kept, "a robot's def named like a library function");
        Assert(Clash(() => sim.ApplyProgram(a.Id, "cut", PythonTreeParser.Parse("def cut():\n    slash()\n", out _))) ==
            "'cut'은 라이브러리에 있는 함수 이름이에요. 다른 이름을 써 주세요." && a.Program == kept, "a robot's own function named like a library function");
        var board = sim.Board.Source;
        foreach (var (text, message) in new[] {
            ("\ndef mine():\n    slash()\n", "'mine'은 로봇 코드에 있는 함수 이름이에요. 라이브러리 함수는 다른 이름을 써 주세요."),
            ("\ndef robot_1():\n    slash()\n", "'robot_1'은 로봇 코드에 있는 함수 이름이에요. 라이브러리 함수는 다른 이름을 써 주세요."),
            ("\ndef shoot():\n    slash()\n", "'shoot'은 이미 있는 명령 이름이라 함수 이름으로 쓸 수 없어요."),
            ("\ndef cut():\n    slash()\n\ndef cut():\n    wait(1)\n", "'cut' 함수가 이미 있어요. 함수 이름을 바꿔 주세요.") })
            Assert(Clash(() => sim.ApplyBoard(Library(text))) == message && sim.Board.Source == board, "a library clash: " + message);
        // Only def functions: a line outside one is refused.
        string loose = Error(() => sim.ApplyBoard(Library("x = 3\n")));
        Assert(loose != null && loose.Contains("def") && sim.Board.Source == board, "a library line outside a def is refused: " + loose + " | " + sim.Board.Source);
        Assert(PythonTreeCompiler.TakenBy("cut", sim.SharedFor(a.Id)) == PythonTreeCompiler.LibraryName("cut"), "the editor's Python tab says the library has it");

        // The wave table's cell: the def cards alone, no header; it reads back to the same library.
        sim = Make();
        sim.ApplyBoard(Library(Cut + "\ndef hit():\n    slash()\n"));
        string cell = DefenseTeamBoard.Text(sim.Board.Blocks);
        var again = Make(); again.ApplyBoard(DefenseTeamBoard.Parse(cell));
        Assert(cell.StartsWith("def cut():\n") && cell.Contains("\n\ndef hit():\n") && again.Board.Source == sim.Board.Source &&
            again.Board.Functions.Keys.SequenceEqual(new[] { "cut", "hit" }), "the library's cell reads back:\n" + cell);
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    while True:\n        cut()\n");
        sim.Start();
        Assert(WaveSetup.From(sim.Checkpoint).board == cell, "the wave table row carries the library's functions");
        again = Make(); again.Restore(sim.Checkpoint); again.Start(); Run(again, 30);
        Assert(again.Robots.Single().Executions > 0 && again.Robots.Single().Program.Fault == null, "a retry brings the library and its caller back");

        // A library def renamed: every robot's calls follow it.
        sim = Make();
        sim.ApplyBoard(Library(Cut));
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    while True:\n        cut()\n");
        sim.ApplyBoard(Library("\ndef chop():\n    if get_pos_x() < -8:\n        slash()\n"));
        sim.RenameCalls(DefenseSimulation.BoardId, "cut", "chop");
        sim.Start(); Run(sim, 30);
        Assert(a.Executions > 0 && a.Program.Fault == null && a.Program.Source.Contains("chop()"), "a library rename takes the robots' calls along: " + a.Program.Fault);
        Console.WriteLine($"Library checks passed: {checks}");
    }
}
