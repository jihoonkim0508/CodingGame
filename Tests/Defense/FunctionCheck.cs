using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;

// The player's own functions (2026-12-02): `def name():` cards beside the robot's function, called by `name()`. The robot
// runs only its own function; a call runs the callee with its own variables and comes back; recursion ends at a depth
// limit; saves and the play log carry the functions inside the robot's one block list.
static class FunctionCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("FunctionCheck: " + name); checks++; }
    static DefenseSimulation Make() => new DefenseSimulation(new BattleSetup { Progression = FixtureProgression.Create(),
        Min = new Vector2(-20, -10), Max = new Vector2(20, 10),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role = r, damage = 20, interval = .1f, range = 6 }).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-10, 0), new Vector2(15, 0) }, 1) },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec { health = 10000, speed = .01f }, Count = 1, Interval = 1 } } } });
    static RobotState Play(string code, int frames, string board = null)
    {
        var sim = Make();
        var robot = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 6, damage = 20, interval = .1f }, (int)RobotRole.Melee, new Vector2(-9, 2), out _);
        if (board != null) sim.ApplyBoard(PythonTreeParser.Parse(board));
        sim.ApplyProgram(robot.Id, "robot_1", PythonTreeParser.Parse(code, out _));
        sim.Start();
        for (int i = 0; i < frames; i++) sim.Advance(1.0 / 60);
        return robot;
    }
    static string Why(string code)
    {
        try { PythonTreeCompiler.Compile("robot_1", PythonTreeParser.Parse(code, out _)); return null; }
        catch (FormatException error) { return error.Message; }
    }
    const string Helper = "\ndef helper():\n";

    // Def cards are global (2026-12-04): any robot's code calls another robot's def; the body runs as the caller.
    static RobotState Bot(DefenseSimulation sim, float x, string name, string code)
    {
        var bot = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 6, damage = 20, interval = .1f }, (int)RobotRole.Melee, new Vector2(x, 2), out var error);
        Assert(bot != null, "placed: " + error);
        if (code != null) sim.ApplyProgram(bot.Id, name, PythonTreeParser.Parse(code, out _));
        return bot;
    }
    static void Global()
    {
        const string Slashes = "\ndef helper():\n    slash()\n";
        var sim = Make();
        var a = Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n" + Slashes);
        var b = Bot(sim, -7, "robot_2", "def robot_2():\n    while True:\n        helper()\n");
        Assert(sim.SharedFor(b.Id).FunctionNames.SequenceEqual(new[] { "helper" }) && !sim.SharedFor(a.Id).FunctionNames.Any(), "B's editor knows A's helper, not the robots' own functions");
        Assert(PythonTreeCompiler.Compile("robot_2", PythonTreeParser.Parse("def robot_2():\n    helper()\n", out _), sim.SharedFor(b.Id)) != null, "B's live check passes a call to A's def");
        sim.Start();
        for (int i = 0; i < 30; i++) sim.Advance(1.0 / 60);
        Assert(b.Executions > 0 && a.Executions == 0 && b.Program.Fault == null, "B's call to A's helper slashes as B: " + b.Executions + " " + a.Executions + " " + b.Program.Fault);
        // A's helper changed: B runs the new body, without new code of its own.
        var program = b.Program;
        sim.ApplyProgram(a.Id, "robot_1", PythonTreeParser.Parse("def robot_1():\n    wait(1000)\n\ndef helper():\n    wait(1000)\n", out _));
        for (int i = 0; i < 3; i++) sim.Advance(1.0 / 60);
        int before = b.Executions;
        for (int i = 0; i < 30; i++) sim.Advance(1.0 / 60);
        Assert(b.Program == program && b.Executions == before && b.Program.Fault == null && b.Program.Running, "A's new helper waits, so B stops slashing: " + b.Executions + " " + before);
        // A recalled: B's call faults like any code error, and B's editor shows the missing function.
        Assert(sim.RemoveRobot(a.Id), "A recalled");
        try { PythonTreeCompiler.Compile("robot_2", PythonTreeParser.Parse("def robot_2():\n    helper()\n", out _), sim.SharedFor(b.Id)); Assert(false, "B compiled without A"); }
        catch (CodeError error) { Assert(error.Message.Contains("함수가 없어요"), "B's editor: " + error.Message); }

        // A recalled while B runs its call: the call faults like any code error.
        sim = Make();
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n" + Slashes);
        b = Bot(sim, -7, "robot_2", "def robot_2():\n    while True:\n        helper()\n");
        sim.Start();
        for (int i = 0; i < 30; i++) sim.Advance(1.0 / 60);
        Assert(sim.RemoveRobot(a.Id), "A recalled");
        for (int i = 0; i < 30; i++) sim.Advance(1.0 / 60);
        Assert((b.Program.Fault ?? "").Contains("함수가 없어요"), "B's call to the gone helper faults: " + b.Program.Fault);

        // Every function name is one robot's only: a second helper, or a def named like another robot's function, is refused.
        sim = Make();
        Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n" + Slashes);
        var c = Bot(sim, -7, "robot_2", null);
        foreach (var taken in new[] { "def robot_2():\n    wait(1000)\n" + Slashes, "def robot_2():\n    wait(1000)\n\ndef robot_1():\n    slash()\n" })
            try { sim.ApplyProgram(c.Id, "robot_2", PythonTreeParser.Parse(taken, out _)); Assert(false, "a taken name applied"); }
            catch (NameTakenError error) { Assert(error.Message.Contains("이미 있어요") && c.Program == null, "a taken name is refused: " + error.Message); }
        // Another robot's own function is not callable.
        try { sim.ApplyProgram(c.Id, "robot_2", PythonTreeParser.Parse("def robot_2():\n    robot_1()\n", out _)); Assert(false, "another robot's own function called"); }
        catch (CodeError error) { Assert(error.Message.Contains("다른 로봇의 함수") && error.Statement?.Kind == BlockKind.Call, "calling another robot's own function: " + error.Message); }
        // Another robot's own function's name, as this robot's own (not only on a rename): refused, the last code kept.
        sim.ApplyProgram(c.Id, "robot_2", PythonTreeParser.Parse("def robot_2():\n    wait(1)\n", out _));
        var kept = c.Program;
        try { sim.ApplyProgram(c.Id, "robot_1", PythonTreeParser.Parse("def robot_1():\n    slash()\n", out _)); Assert(false, "another robot's own name applied"); }
        catch (NameTakenError error) { Assert(error.Message.Contains("이미 있어요") && c.Program == kept, "two robots' own functions of one name: " + error.Message); }
        // A command's name (shoot, len, range) is no function's, the robot's own or a def card: refused, the last code kept.
        foreach (var (name, code) in new[] { ("shoot", "def shoot():\n    slash()\n"), ("len", "def robot_2():\n    slash()\n\ndef len():\n    slash()\n"),
            ("range", "def robot_2():\n    slash()\n\ndef range():\n    slash()\n") })
            try { var blocks = PythonTreeParser.Parse(code, out string own); sim.ApplyProgram(c.Id, own, blocks); Assert(false, name + " taken as a function"); }
            catch (NameTakenError error) { Assert(error.Message == $"'{name}'은 이미 있는 명령 이름이라 함수 이름으로 쓸 수 없어요." && c.Program == kept, "a command's name: " + error.Message); }
        // Copy and paste between robots: the block tab's lines, and the Python tab's (select all takes the body, never the def
        // line), go in under the receiving robot's own name.
        var first = sim.Robots.First(r => r.Program?.Name == "robot_1");
        sim.ApplyProgram(c.Id, c.Program.Name, first.Program.CopyBlocks().Where(b => b.Kind != BlockKind.Def).ToList());
        Assert(c.Program.Name == "robot_2" && first.Program.Name == "robot_1", "a block copy keeps each robot's own name");
        string text = PythonTreeCompiler.PrintProgram("robot_1", first.Program.CopyBlocks().Where(b => b.Kind != BlockKind.Def).ToList());
        int anchor = text.Length, focus = 0; CodeTyping.KeepOffHeader(text, false, ref anchor, ref focus);
        var pasted = PythonTreeParser.Parse("def robot_2():\n" + text.Substring(Math.Min(anchor, focus)), out string pastedName);
        sim.ApplyProgram(c.Id, pastedName, pasted);
        Assert(pastedName == "robot_2" && c.Program.Name == "robot_2", "a Python copy keeps each robot's own name: " + pastedName);

        // The helper runs as its caller: A's position, A's slash, though B owns it.
        sim = Make();
        var owner = Bot(sim, -7, "robot_2", "def robot_2():\n    wait(1000)\n\ndef left_slash():\n    if get_pos_x() < -8:\n        slash()\n");
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    while True:\n        left_slash()\n");
        sim.Start();
        for (int i = 0; i < 30; i++) sim.Advance(1.0 / 60);
        Assert(a.Executions > 0 && owner.Executions == 0, "the helper reads the caller's x and slashes as the caller: " + a.Executions + " " + owner.Executions);
        // B's helper renamed: A's calls follow, A keeps running, and the renamed helper still runs.
        sim.ApplyProgram(owner.Id, "robot_2", PythonTreeParser.Parse("def robot_2():\n    wait(1000)\n\ndef cut():\n    if get_pos_x() < -8:\n        slash()\n", out _));
        sim.RenameCalls(owner.Id, "left_slash", "cut");
        program = a.Program; before = a.Executions;
        for (int i = 0; i < 30; i++) sim.Advance(1.0 / 60);
        Assert(a.Program == program && a.Program.Fault == null && a.Executions > before && PythonTreeCompiler.Print(a.Program.CopyBlocks()).Contains("cut()") && a.Program.Source.Contains("cut()"),
            "a rename takes the other robot's calls along: " + a.Program.Fault + " " + a.Executions + "\n" + a.Program.Source);

        // A checkpoint restores B (calling) before A (defining): linked once every robot is back.
        sim = Make();
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n" + Slashes);
        b = Bot(sim, -7, "robot_2", "def robot_2():\n    while True:\n        helper()\n");
        sim.ApplyProgram(a.Id, "robot_1", PythonTreeParser.Parse("def robot_1():\n    wait(1000)\n" + Slashes, out _));
        sim.Robots.Reverse(); // B first in the checkpoint
        sim.Start();
        var again = Make();
        again.Restore(sim.Checkpoint);
        again.Start();
        for (int i = 0; i < 30; i++) again.Advance(1.0 / 60);
        b = again.Robots.Single(r => r.Program.Name == "robot_2");
        Assert(again.Robots[0] == b && b.Executions > 0 && b.Program.Fault == null, "the restored B calls the restored A's helper: " + b.Executions + " " + b.Program.Fault);

        // Calls back and forth across robots link once each; the call depth limit still ends them.
        sim = Make();
        a = Bot(sim, -9, "robot_1", "def robot_1():\n    wait(1000)\n\ndef ping():\n    wait(0)\n");
        b = Bot(sim, -7, "robot_2", "def robot_2():\n    ping()\n\ndef pong():\n    ping()\n");
        sim.ApplyProgram(a.Id, "robot_1", PythonTreeParser.Parse("def robot_1():\n    wait(1000)\n\ndef ping():\n    pong()\n", out _));
        sim.Start();
        for (int i = 0; i < 3; i++) sim.Advance(1.0 / 60);
        Assert((b.Program.Fault ?? "").Contains("RecursionError"), "mutual calls across robots stop at the depth limit: " + b.Program.Fault);
    }

    public static void Run()
    {
        // A call runs the callee and comes back to the line after it.
        string called = "def robot_1():\n    helper()\n    wait(100)\n" + Helper + "    slash()\n";
        var robot = Play(called, 30);
        Assert(robot.Executions == 1 && robot.Program.Fault == null, "a call runs the callee once: " + robot.Executions + " " + robot.Program.Fault);
        Assert(robot.Program.Source == called, "the source shows every function, the robot's own first:\n" + robot.Program.Source);
        robot = Play("def robot_1():\n    wait(100)\n" + Helper + "    slash()\n", 30);
        Assert(robot.Executions == 0 && robot.Program.Fault == null, "a function never called does nothing");
        robot = Play("def robot_1():\n" + Helper + "    slash()\n", 30);
        Assert(robot.Executions == 0 && robot.Program.IsEmpty, "a robot with only a helper has no code of its own");

        // Variables are the call's own, as in Python.
        robot = Play("def robot_1():\n    x = 1\n    helper()\n    if x == 1:\n        slash()\n    wait(100)\n" + Helper + "    x = 2\n", 30);
        Assert(robot.Executions == 1 && robot.Program.Fault == null, "the callee's x = 2 leaves the caller's x: " + robot.Executions + " " + robot.Program.Fault);
        Assert((Why("def robot_1():\n    helper()\n    if y == 1:\n        slash()\n" + Helper + "    y = 1\n") ?? "").Contains("선언"), "a name set in the callee is not the caller's");
        Assert((Why("def robot_1():\n    x = 1\n    helper()\n" + Helper + "    if x == 1:\n        slash()\n") ?? "").Contains("선언"), "the callee does not see the caller's names");
        robot = Play("def robot_1():\n    for i in range(2):\n        helper()\n    wait(100)\n" + Helper + "    for i in range(2):\n        slash()\n", 120);
        Assert(robot.Executions == 4 && robot.Program.Fault == null, "the callee's loop and its i are its own: " + robot.Executions);

        // A call to a function that is not there: an error on that line.
        var gone = PythonTreeParser.Parse("def robot_1():\n    slash()\n    gone()\n", out _);
        Assert(gone.Count == 2 && gone[1].Kind == BlockKind.Call && gone[1].Value == "gone", "name() reads as a call");
        try { PythonTreeCompiler.Compile("robot_1", gone); Assert(false, "a missing function compiled"); }
        catch (CodeError error) { Assert(error.Statement == gone[1] && error.Message.Contains("함수가 없어요"), "the missing call's line: " + error.Message); }
        // The Python tab's text: every function as a def, the robot's own first, and back to the same blocks.
        string text = PythonTreeCompiler.PrintProgram("robot_1", PythonTreeParser.Parse(called, out _));
        Assert(text == called && PythonTreeCompiler.Compile("robot_1", PythonTreeParser.Parse(text, out string own)) == called && own == "robot_1", "the Python text round trips:\n" + text);
        Assert(PythonTreeCompiler.PrintProgram("robot_1", PythonTreeParser.Parse("def robot_1():\n" + Helper + "    pass\n", out _)) == "def robot_1():\n    \n\ndef helper():\n    pass\n", "empty functions print");
        var numbered = new System.Collections.Generic.Dictionary<CodeBlock, int>(); var cards = PythonTreeParser.Parse(called, out _, null, numbered);
        Assert(numbered[cards[0]] == 2 && numbered[cards[2]] == 5 && numbered[cards[2].Body[0]] == 6, "line numbers count the def lines and the blank line");
        try { PythonTreeParser.Parse("def robot_1():\n    slash()\nwait(1)\n", out _); Assert(false, "a line outside every def parsed"); }
        catch (PythonSyntaxError error) { Assert(error.Line == 3 && error.Message.Contains("def 밖"), "a line outside every def: " + error.Text); }
        try { PythonTreeParser.Parse("def robot_1():\n    slsh()\n", out _); Assert(false, "a mistyped command parsed as a call"); }
        catch (PythonSyntaxError error) { Assert(error.Message.Contains("slash"), "a mistyped command still asks: " + error.Text); }
        Assert((Why("def robot_1():\n    slash()\n\ndef a():\n    slash()\n\ndef a():\n    slash()\n") ?? "").Contains("이미"), "two functions of one name");
        Assert((Why("def robot_1():\n    slash()\n\ndef shoot():\n    slash()\n") ?? "").Contains("명령 이름"), "a command's name is not a function's");
        var nested = new CodeBlock(BlockKind.While); nested.Body.Add(new CodeBlock(BlockKind.Def, "inner"));
        try { PythonTreeCompiler.Compile("robot_1", new[] { nested }); Assert(false, "a def inside a loop compiled"); }
        catch (FormatException error) { Assert(error.Message.Contains("안에 넣을 수 없어요"), "a def inside a block: " + error.Message); }

        // Recursion: allowed, to a depth; the tick's budget still bounds a function that never ends.
        robot = Play("def robot_1():\n    helper()\n" + Helper + "    helper()\n", 3);
        Assert((robot.Program.Fault ?? "").Contains("RecursionError") && robot.Program.StepsLastTick <= DefenseProgram.InstructionBudget, "endless recursion stops with RecursionError: " + robot.Program.Fault);
        robot = Play("def robot_1():\n    a()\n\ndef a():\n    b()\n\ndef b():\n    a()\n", 3);
        Assert((robot.Program.Fault ?? "").Contains("RecursionError"), "indirect recursion stops too");
        robot = Play("def robot_1():\n    slash()\n    helper()\n" + Helper + "    robot_1()\n", 400);
        Assert((robot.Program.Fault ?? "").Contains("RecursionError") && robot.Executions > 1, "through the robot's own function too: " + robot.Executions + " " + robot.Program.Fault);
        robot = Play("def robot_1():\n    helper()\n    wait(100)\n" + Helper + "    if n > 0:\n        n = n - 1\n        slash()\n        helper()\n", 120, "n = 3\n");
        Assert(robot.Executions == 3 && robot.Program.Fault == null, "recursion that ends runs: " + robot.Executions + " " + robot.Program.Fault);
        robot = Play("def robot_1():\n    helper()\n" + Helper + "    while True:\n        x = 1\n", 3);
        Assert(robot.Program.StepsLastTick == DefenseProgram.InstructionBudget && robot.Program.Fault == null && robot.Program.Running, "a callee's endless loop is bounded per tick");

        // Saves and the play log: the functions travel in the robot's block list, a card's place in its two numbers.
        var blocks = PythonTreeParser.Parse(called, out _);
        blocks[2].Arguments.Add(new CodeBlock(BlockKind.Number, "420")); blocks[2].Arguments.Add(new CodeBlock(BlockKind.Number, "-180"));
        Assert(PythonTreeCompiler.Compile("robot_1", blocks) == called, "a card's place does not change the code");
        Assert(DefenseProgression.Used(blocks).SequenceEqual(new[] { BlockKind.Wait, BlockKind.Number, BlockKind.Slash }), "def, call and a card's place take nothing from the inventory");
        var sim = Make();
        var saved = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 6, damage = 20, interval = .1f }, (int)RobotRole.Melee, new Vector2(-9, 2), out _);
        sim.ApplyProgram(saved.Id, "robot_1", blocks); sim.Start();
        var restored = sim.Checkpoint.Robots.Single();
        Assert(PythonTreeCompiler.Compile(restored.Name, restored.Code) == called && restored.Code[2].Arguments.Count == 2, "a wave's checkpoint carries the functions");
        // The wave table's row (WaveSetup.From): the code as text, read back by the jump to the same program.
        var row = WaveSetup.From(sim.Checkpoint).robots.Single();
        var back = PythonTreeParser.Parse(row.code, out string name);
        Assert(row.role == "Melee" && row.x == -9 && row.y == 2 && row.level == 1 && name == "robot_1" && PythonTreeCompiler.Compile(name, back) == called,
            "a wave table row carries the robot and its functions: " + row.code);

        // A lesson's answer is compared with the robot's own function.
        robot = Play("def robot_1():\n    slash()\n" + Helper + "    wait(1)\n", 1);
        Assert(TutorialWatcher.Matches(robot.Program, "slash()") && !TutorialWatcher.Matches(robot.Program, "wait(1)"), "lesson matching reads the robot's own function only");
        Global();
        Console.WriteLine($"Function checks passed: {checks}");
    }
}
