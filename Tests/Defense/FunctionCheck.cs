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
        var back = PlayLog.Unflatten(PlayLog.Flatten(blocks));
        Assert(back.Count == 3 && back[2].Kind == BlockKind.Def && back[2].Value == "helper" && back[2].Body.Single().Kind == BlockKind.Slash &&
            back[2].Arguments.Select(a => a.Value).SequenceEqual(new[] { "420", "-180" }) && back[0].Kind == BlockKind.Call && back[0].Value == "helper", "functions survive the play log");
        var sim = Make();
        var saved = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 6, damage = 20, interval = .1f }, (int)RobotRole.Melee, new Vector2(-9, 2), out _);
        sim.ApplyProgram(saved.Id, "robot_1", blocks); sim.Start();
        var restored = PlayLog.Load(PlayLog.Save(sim.Checkpoint), sim.Setup).Robots.Single();
        Assert(PythonTreeCompiler.Compile(restored.Name, restored.Code) == called && restored.Code[2].Arguments.Count == 2, "a wave's save carries the functions");
        // A save from before functions: one flat list with no def in it.
        var old = PlayLog.Unflatten(new[] { "While 0 1 0", "Slash 0 0 0" });
        sim = Make(); saved = sim.Place(new RobotSpec { role = RobotRole.Melee, range = 6, damage = 20, interval = .1f }, (int)RobotRole.Melee, new Vector2(-9, 2), out _);
        sim.ApplyProgram(saved.Id, "robot_1", old);
        Assert(saved.Program.Source == "def robot_1():\n    while True:\n        slash()\n", "an old save loads as before");

        // A lesson's answer is compared with the robot's own function.
        robot = Play("def robot_1():\n    slash()\n" + Helper + "    wait(1)\n", 1);
        Assert(TutorialWatcher.Matches(robot.Program, "slash()") && !TutorialWatcher.Matches(robot.Program, "wait(1)"), "lesson matching reads the robot's own function only");
        Console.WriteLine($"Function checks passed: {checks}");
    }
}
