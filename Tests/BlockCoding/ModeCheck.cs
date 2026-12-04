using System;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;

// The coding panel's three tabs (Docs/코딩_모드_3탭.md 검사): printer and parser round trips, syntax errors with their lines,
// semantic errors that survive the Python tab, the 에러 lint and the completion list.
static class ModeCheck
{
    static CodeBlock B(BlockKind kind, params CodeBlock[] args) => new CodeBlock(kind, "0", args);
    static CodeBlock N(string value) => new CodeBlock(BlockKind.Number, value);
    static CodeBlock V(string name) => new CodeBlock(BlockKind.Variable, name);
    static CodeBlock Set(string name, CodeBlock value) => new CodeBlock(BlockKind.DeclareVariable, name, value);
    static CodeBlock Op(BlockKind kind, string op, CodeBlock a, CodeBlock b) => new CodeBlock(kind, op, a, b);
    static CodeBlock Body(CodeBlock block, params CodeBlock[] children) { block.Body.AddRange(children); return block; }
    static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    // The Python tab's typing rules (CodeTyping, from VS Code and TabOut). | marks the caret.
    static void Typing()
    {
        char Close(string at, char c) => CodeTyping.AutoClose(at.Replace("|", ""), at.IndexOf('|'), c);
        Assert(Close("shoot|", '(') == ')' && Close("x = |", '[') == ']' && Close("d = |", '{') == '}', "brackets bring their closer");
        Assert(Close("shoot(|)", '(') == ')' && Close("f(|, 1)", '[') == ']' && Close("a|\nb", '(') == ')', "a bracket closes before a closer, a comma, the line's end");
        Assert(Close("f|x", '(') == '\0' && Close("|enemy", '[') == '\0', "no closer before a word");
        Assert(Close("x = |", '"') == '"' && Close("x = |", '\'') == '\'' && Close("f(|)", '"') == '"', "quotes bring their closer");
        Assert(Close("it|", '\'') == '\0' && Close("x = \"abc|", '"') == '\0' && Close("x = 'a|", '"') == '\0', "no quote pair after a word or inside a string");
        Assert(Close("x = f|", '"') == '"' && Close("x = \"a\" + |", '"') == '"' && Close("s = 'it\\'s|", '"') == '\0', "f\" is a pair, a closed string is over, an escaped quote does not close one");
        Assert(Close("# note |", '\'') == '\0' && Close("# note |", '"') == '"' && Close("# note |", '(') == ')' && Close("x = 'a |", '(') == ')', "comments: no ' pair; brackets close anywhere");
        Assert(Close("x|", 'a') == '\0' && Close("x|", ')') == '\0', "other characters go in alone");
        bool Over(string at, char c) => CodeTyping.TypesOver(at.Replace("|", ""), at.IndexOf('|'), c);
        Assert(Over("f(|)", ')') && Over("x = \"a|\"", '"') && !Over("f(|]", ')') && !Over("f(|", ')') && !Over("'a\\|'", '\''), "typing a closer steps over the same closer");
        bool Pair(string at) => CodeTyping.InEmptyPair(at.Replace("|", ""), at.IndexOf('|'));
        Assert(Pair("f(|)") && Pair("[|]") && Pair("x = '|'") && !Pair("f(|]") && !Pair("f(a|)") && !Pair("|()") && !Pair("(|"), "an empty pair round the caret");
        bool Tab(string at) => CodeTyping.TabsOut(at.Replace("|", ""), at.IndexOf('|'));
        Assert(Tab("shoot(enemy|)") && Tab("x = [1|]") && Tab("s = \"a|\"") && Tab("a\nf(1|)"), "Tab before a closer steps out");
        Assert(!Tab("    |)") && !Tab("|)") && !Tab("f(|1)") && !Tab("f(1)|") && !Tab("a)\n|"), "Tab indents at the line's start, before other characters, at the end");
        // The indent as one unit: stops every 4 columns and at the end of the blanks.
        int Snap(string at, int dir) => CodeTyping.Snap(at.Replace("|", ""), at.IndexOf('|'), dir);
        Assert(Snap("a\n  |  x", 1) == 6 && Snap("a\n  |  x", -1) == 2 && Snap("a\n  |  x", 0) == 2, "stops 0 and 4 in 4 blanks (a tie goes to the stop before)");
        Assert(Snap("   |     x", -1) == 0 && Snap("   |     x", 1) == 4 && Snap("     |  x", 1) == 7 && Snap("     |  x", 0) == 4, "stops 0, 4 and the end of 7 blanks");
        Assert(Snap("    |x", 1) == 4 && Snap("ab|  c", -1) == 2 && Snap("a  |  \nx", 1) == 3, "outside the leading blanks (and at their end) the caret is free");
        bool Del(string at, bool back, out string text, out int caret) => CodeTyping.IndentDelete(at.Replace("|", ""), at.IndexOf('|'), back, out text, out caret);
        Assert(Del("        |x", true, out var after, out var to) && after == "    x" && to == 4, "Backspace at 8: the 4 before");
        Assert(Del("      |x", true, out after, out to) && after == "    x" && to == 4, "Backspace at the end of 6 blanks: the 2 to the stop");
        Assert(Del("|        x", false, out after, out to) && after == "    x" && to == 0, "Delete at 0: the 4 after");
        Assert(Del("    |  x", false, out after, out to) && after == "    x" && to == 4, "Delete at 4 with 2 blanks left: those 2");
        Assert(!Del("a|  ", true, out after, out to) && !Del("    |x", false, out after, out to) && !Del("|    x", true, out after, out to) && !Del("a   |  b", false, out after, out to), "Backspace and Delete elsewhere are single characters");
        // Ctrl+Backspace / Ctrl+Delete (2026-12-05): blanks and then a word, or a run of signs; a line break alone.
        string Word(string at, bool back) => CodeTyping.WordDelete(at.Replace("|", ""), at.IndexOf('|'), back, out var t, out var c) ? t.Insert(c, "|") : "none";
        Assert(Word("    shoot(enemy|)", true) == "    shoot(|)" && Word("    shoot(|enemy)", true) == "    shoot|enemy)" && Word("x = 1  |", true) == "x = |" &&
            Word("    |slash()", true) == "|slash()" && Word("a\n|b", true) == "a|b" && Word("a\n    |", true) == "a\n|", "Ctrl+Backspace: a word, the signs, the blanks before it");
        Assert(Word("|shoot(enemy)", false) == "|(enemy)" && Word("shoot|(enemy)", false) == "shoot|enemy)" && Word("x|  = 1", false) == "x| 1" &&
            Word("a|\nb", false) == "a|b" && Word("|    \nb", false) == "|\nb", "Ctrl+Delete: the next word, the signs, the blanks after it");
        int a, f;
        a = f = 14; var outdented = CodeTyping.Outdent("def f():\n        x\n", ref a, ref f);
        Assert(outdented == "def f():\n    x\n" && a == 10 && f == 10, "Shift+Tab: one indent off the caret's line, the caret with its letters");
        a = 9; f = 30; outdented = CodeTyping.Outdent("def f():\n        x\n    y\n      z\nw", ref a, ref f);
        Assert(outdented == "def f():\n    x\ny\n    z\nw" && a == 9 && f == 30 - 4 - 4 - 2, "Shift+Tab over a selection: 8, 4 and 6 blanks lose 4, 4 and 2");
        a = 9; f = 15; outdented = CodeTyping.Outdent("def f():\n    x\n    y\n", ref a, ref f);
        Assert(outdented == "def f():\nx\n    y\n" && a == 9 && f == 11, "a selection ending at a line's start leaves that line");

        // The def header (2026-12-04): only the name is typed; select all, paste and Backspace leave "def" and "():".
        const string robot = "def robot():\n    slash()\n";
        Assert(CodeTyping.Header(robot, false, out int ns, out int ne, out int bs) && ns == 4 && ne == 9 && bs == 13 && !CodeTyping.Header("slash()\n", false, out _, out _, out _), "the header's name and body");
        Assert(CodeTyping.HeaderAccepts(robot, false, 9, 'x') && CodeTyping.HeaderAccepts(robot, false, 9, '!') &&
            !CodeTyping.HeaderAccepts(robot, false, 9, '(') && !CodeTyping.HeaderAccepts(robot, false, 2, 'x') &&
            !CodeTyping.HeaderAccepts(robot, false, 11, 'x') && CodeTyping.HeaderAccepts(robot, false, 13, '(') && CodeTyping.HeaderAccepts(robot, true, 5, 'x'), "keys only change the name or the body; the library (nameLocked) has no header");
        Assert(CodeTyping.HeaderKept(robot, "def r():\n    slash()\n", false) && CodeTyping.HeaderKept(robot, "def ():\n    slash()\n", false) &&
            CodeTyping.HeaderKept(robot, robot + "    x = 1\n", false), "the name typed or deleted, the body edited");
        Assert(!CodeTyping.HeaderKept(robot, "defrobot():\n    slash()\n", false) && !CodeTyping.HeaderKept(robot, "def robot()\n    slash()\n", false) &&
            !CodeTyping.HeaderKept(robot, "def robot():    slash()\n", false) && !CodeTyping.HeaderKept(robot, "def other():\n    shoot()\n", false) &&
            CodeTyping.HeaderKept(robot, "def robot2():\n    slash()\n", true), "def, (): and the line break stay; a whole code pasted over does not replace them (the library has no header)");
        a = robot.Length; f = 0; CodeTyping.KeepOffHeader(robot, false, ref a, ref f);
        Assert(a == robot.Length && f == 13, "select all: the body");
        a = 0; f = 3; CodeTyping.KeepOffHeader(robot, false, ref a, ref f);
        Assert(a == 4 && f == 4, "def is not selected");
        a = 1; f = 20; CodeTyping.KeepOffHeader(robot, false, ref a, ref f);
        Assert(a == 13 && f == 20, "a drag from def into the code: the code");
        a = 5; f = 12; CodeTyping.KeepOffHeader(robot, false, ref a, ref f);
        Assert(a == 5 && f == 9, "in the name: up to its end");
        try { PythonTreeParser.Parse("def ():\n    slash()\n", out _); Assert(false, "an empty name reads"); }
        catch (PythonSyntaxError e) { Assert(e.Message.Contains("이름을 써야"), "an empty name: " + e.Message); }
        foreach (var (name, detail) in new[] { ("1robot", "'1'로 시작"), ("@robot", "'@'로 시작"), ("ro!bot", "3번째 글자('!')"),
            ("ro#bot", "3번째 글자('#')"), ("ro bot", "3번째 글자(공백)"), ("for", "예약어") })
        {
            try { PythonTreeCompiler.Compile(name, Array.Empty<CodeBlock>()); Assert(false, "invalid name compiled: " + name); }
            catch (CodeError e)
            {
                Assert(e.Message.Contains(detail), "invalid main name: " + e.Message);
                if (name == "1robot") Assert(e.Message == "함수 이름은 '1'로 시작할 수 없어요.", "first character explanation ends after the reason");
            }
            var card = new CodeBlock(BlockKind.Def, name);
            try { PythonTreeCompiler.Compile("robot", new[] { card }); Assert(false, "invalid card compiled: " + name); }
            catch (CodeError e) { Assert(e.Statement == card && e.Message.Contains(detail), "invalid card name: " + e.Message); }
            string source = PythonTreeCompiler.PrintProgram("robot", new[] { card }).Replace($"def {name}():", $"def {name}(): # helper");
            try { PythonTreeParser.Parse(source); Assert(false, "invalid def parsed: " + name); }
            catch (PythonSyntaxError e) { Assert(e.Line == 4 && e.Message.Contains(detail), "invalid name on its def line: " + e.Text); }
        }
        PythonTreeParser.Parse("def _로봇1(): # a normal comment\n    pass\n", out string valid);
        Assert(valid == "_로봇1" && PythonTreeCompiler.Compile(valid, Array.Empty<CodeBlock>()).StartsWith("def _로봇1():"), "Korean, underscore and later digit stay valid");
    }
    static bool Same(IReadOnlyList<CodeBlock> a, IReadOnlyList<CodeBlock> b) => a.Count == b.Count && a.Zip(b, Same).All(x => x);
    static bool Same(CodeBlock a, CodeBlock b) => a == null || b == null ? a == b :
        a.Kind == b.Kind && (a.Value ?? "0") == (b.Value ?? "0") && Same(a.Arguments, b.Arguments) && Same(a.Body, b.Body);
    static string Why(IReadOnlyList<CodeBlock> blocks) { try { PythonTreeCompiler.Compile("t", blocks); return null; } catch (FormatException e) { return e.Message; } }
    static int SyntaxLine(string text) { try { PythonTreeParser.Parse(text); return 0; } catch (PythonSyntaxError e) { return e.Line; } }
    static IEnumerable<CodeBlock> All(IEnumerable<CodeBlock> blocks) => blocks.Where(b => b != null).SelectMany(b => new[] { b }.Concat(All(b.Arguments)).Concat(All(b.Body)));
    // The smallest program that compiles with kind in it (Attack: the old shot block).
    static List<CodeBlock> Minimal(BlockKind kind)
    {
        var e = Set("e", B(BlockKind.NearestEnemy));
        var priority = Set("d", new CodeBlock(BlockKind.DictLiteral, "0", new CodeBlock(BlockKind.EnemyTypeName, "Tank"), N("0"), null, null, null, null));
        List<CodeBlock> L(params CodeBlock[] blocks) => blocks.ToList();
        CodeBlock If(CodeBlock condition) => Body(B(BlockKind.If, condition), B(BlockKind.Slash));
        switch (kind)
        {
            case BlockKind.Attack: case BlockKind.Shot:
                return L(e, B(kind, V("e")));
            case BlockKind.While: return L(Body(B(BlockKind.While), B(BlockKind.Break)));
            case BlockKind.Break: case BlockKind.Continue: return L(Body(B(BlockKind.While), B(kind)));
            case BlockKind.WhileCondition: return L(Set("n", N("0")), Body(B(BlockKind.WhileCondition, Op(BlockKind.Comparison, "<", V("n"), N("3"))), Set("n", Op(BlockKind.Arithmetic, "+", V("n"), N("1")))));
            case BlockKind.For: return L(Body(B(BlockKind.For, N("3")), B(BlockKind.Slash)));
            case BlockKind.If: case BlockKind.True: return L(If(B(BlockKind.True)));
            case BlockKind.Elif: case BlockKind.False: return L(If(B(BlockKind.True)), Body(B(BlockKind.Elif, B(BlockKind.False)), B(BlockKind.Slash)));
            case BlockKind.Else: return L(If(B(BlockKind.True)), Body(B(BlockKind.Else), B(BlockKind.Slash)));
            case BlockKind.Slash: case BlockKind.Block: return L(B(kind));
            case BlockKind.NearestEnemy: case BlockKind.DeclareVariable: return L(e);
            case BlockKind.Variable: return L(e, Set("f", V("e")));
            case BlockKind.Number: return L(Set("n", N("-2.5")));
            case BlockKind.PositionX: case BlockKind.PositionY: case BlockKind.MyAttackRange: case BlockKind.MyPos:
            case BlockKind.GetEnemies: case BlockKind.GetRobots:
                return L(Set("x", B(kind)));
            case BlockKind.Distance: return L(e, Set("x", B(BlockKind.Distance, V("e"), B(BlockKind.MyPos))));
            case BlockKind.Hp: case BlockKind.Size: case BlockKind.EnemyTypeOf: case BlockKind.Left: case BlockKind.Right:
                return L(e, Set("x", B(kind, V("e"))));
            case BlockKind.Front: case BlockKind.Top: case BlockKind.WeakPoint: return L(e, B(BlockKind.Shot, B(kind, V("e"))));
            case BlockKind.IsDead: case BlockKind.Reflecting: return L(e, If(B(kind, V("e"))));
            case BlockKind.Comparison: return L(If(Op(BlockKind.Comparison, ">=", N("2"), N("1"))));
            case BlockKind.Arithmetic: return L(Set("x", Op(BlockKind.Arithmetic, "/", N("1"), N("2"))));
            case BlockKind.EnemyTypeName: return L(Set("t", new CodeBlock(BlockKind.EnemyTypeName, "Tree")));
            case BlockKind.And: case BlockKind.Or: return L(If(Op(kind, "0", B(BlockKind.True), B(BlockKind.False))));
            case BlockKind.Not: return L(If(B(BlockKind.Not, B(BlockKind.False))));
            case BlockKind.ForEach: return L(Body(new CodeBlock(BlockKind.ForEach, "e", B(BlockKind.GetEnemies)), B(BlockKind.Shot, V("e"))));
            case BlockKind.DictLiteral: return L(priority);
            case BlockKind.In: return L(e, If(new CodeBlock(BlockKind.In, "not in", V("e"), B(BlockKind.GetEnemies))));
            case BlockKind.Index: return L(priority, e, Set("p", B(BlockKind.Index, V("d"), B(BlockKind.EnemyTypeOf, V("e")))));
            case BlockKind.Role: case BlockKind.RobotRoleName:
                return L(Body(new CodeBlock(BlockKind.ForEach, "r", B(BlockKind.GetRobots)),
                    If(Op(BlockKind.Comparison, "==", B(BlockKind.Role, V("r")), new CodeBlock(BlockKind.RobotRoleName, "Tank")))));
            case BlockKind.Def: case BlockKind.Call: return L(new CodeBlock(BlockKind.Call, "f"), Body(new CodeBlock(BlockKind.Def, "f"), B(BlockKind.Slash)));
            default: throw new Exception("no small program for " + kind + ": add one here");
        }
    }

    public static void Run()
    {
        // Every block kind once (Attack is written as Shot).
        var all = new List<CodeBlock>
        {
            Set("enemy", B(BlockKind.NearestEnemy)), Set("x", B(BlockKind.PositionX)), Set("y", B(BlockKind.PositionY)),
            Set("r", B(BlockKind.MyAttackRange)), Set("f", N("1.5")),
            Set("d", Op(BlockKind.Arithmetic, "*", Op(BlockKind.Arithmetic, "+", V("x"), N("2")), Op(BlockKind.Arithmetic, "-", V("y"), N("-1")))),
            Body(B(BlockKind.While),
                Body(B(BlockKind.If, B(BlockKind.IsDead, V("enemy"))), Set("enemy", B(BlockKind.NearestEnemy)), B(BlockKind.Continue)),
                Body(B(BlockKind.Elif, Op(BlockKind.Comparison, "<=", B(BlockKind.Distance, V("enemy"), B(BlockKind.MyPos)), V("r"))), B(BlockKind.Shot, V("enemy")), B(BlockKind.Slash)),
                Body(B(BlockKind.Elif, Op(BlockKind.Comparison, "==", B(BlockKind.EnemyTypeOf, V("enemy")), new CodeBlock(BlockKind.EnemyTypeName, "Tank"))), B(BlockKind.Block)),
                Body(B(BlockKind.Else), B(BlockKind.Shot, V("enemy"))),
                Body(B(BlockKind.For, N("3")), Body(B(BlockKind.If, Op(BlockKind.Comparison, ">", B(BlockKind.Hp, V("enemy")), N("10"))), B(BlockKind.Break)),
                    Set("w", N("0.5"))),
                Body(B(BlockKind.If, B(BlockKind.True))), Body(B(BlockKind.If, B(BlockKind.False)), Set("w", V("f")))),
        };
        Assert(Why(all) == null, "fixture compiles: " + Why(all));
        var lines = new Dictionary<CodeBlock, int>();
        string text = PythonTreeCompiler.Print(all, lines);
        var back = PythonTreeParser.Parse(text);
        Assert(Same(all, back), "블록 → 파이썬 → 블록 keeps the tree:\n" + text);
        Assert(text.Contains("    if True:\n        pass\n"), "an empty body prints pass");
        Assert(text.Contains("d = (x + 2) * (y - -1)"), "nested calculations keep their brackets: " + text);
        Assert(lines[all[6]] == 7 && lines[all[6].Body[1]] == 11, "line numbers of the lines");
        Assert(PythonTreeCompiler.Compile("t", back) == PythonTreeCompiler.Compile("t", all), "same Python both ways");
        // The Python tab and the compiler agree on the code (the printer writes the compiler's body).
        Assert(PythonTreeCompiler.Compile("t", all).Replace("def t():\n", "").Split('\n').Select(l => l.Length >= 4 ? l.Substring(4) : l)
            .SequenceEqual(text.Split('\n')), "printed text is the compiled body:\n" + text);

        // Every block the compiler takes, in a small program of its own: the Python tab prints it and reads it back as the same
        // tree, which compiles to the same Python (Attack is written as shoot(), so it reads back as Shot).
        foreach (BlockKind kind in Enum.GetValues(typeof(BlockKind)))
        {
            if (BlockKinds.Retired(kind)) continue;
            var program = Minimal(kind);
            Assert(Why(program) == null && All(program).Any(b => b.Kind == kind), kind + ": the fixture compiles and holds it: " + Why(program));
            string printed = PythonTreeCompiler.PrintProgram("t", program); // the Python tab's text, a player's functions with it
            List<CodeBlock> reread;
            try { reread = PythonTreeParser.Parse(printed); }
            catch (PythonSyntaxError e) { throw new Exception(kind + " does not read back: " + e.Text + "\n" + printed); }
            var expected = kind == BlockKind.Attack ? Minimal(BlockKind.Shot) : program;
            Assert(Same(expected, reread), kind + ": 블록 → 파이썬 → 블록 keeps the tree:\n" + printed);
            Assert(PythonTreeCompiler.Compile("t", reread) == PythonTreeCompiler.Compile("t", program), kind + ": same Python both ways:\n" + printed);
        }
        // Brackets: the tree a bracket keeps comes back, and the printer and the compiler write the same text.
        var cases = new (CodeBlock condition, string text)[]
        {
            (Op(BlockKind.And, "0", B(BlockKind.True), Op(BlockKind.Or, "0", B(BlockKind.False), B(BlockKind.True))), "True and (False or True)"),
            (Op(BlockKind.And, "0", Op(BlockKind.Or, "0", B(BlockKind.False), B(BlockKind.True)), B(BlockKind.True)), "(False or True) and True"),
            (Op(BlockKind.Or, "0", B(BlockKind.True), Op(BlockKind.Or, "0", B(BlockKind.False), B(BlockKind.True))), "True or (False or True)"),
            (Op(BlockKind.Or, "0", Op(BlockKind.Or, "0", B(BlockKind.True), B(BlockKind.False)), B(BlockKind.True)), "True or False or True"),
            (Op(BlockKind.And, "0", B(BlockKind.True), Op(BlockKind.And, "0", B(BlockKind.False), B(BlockKind.True))), "True and (False and True)"),
            (B(BlockKind.Not, Op(BlockKind.And, "0", B(BlockKind.True), B(BlockKind.False))), "not (True and False)"),
            (Op(BlockKind.And, "0", B(BlockKind.Not, B(BlockKind.True)), B(BlockKind.False)), "not True and False"),
            (B(BlockKind.Not, Op(BlockKind.Comparison, "<", N("1"), N("2"))), "not 1 < 2"),
            (Op(BlockKind.Comparison, "<", Op(BlockKind.Arithmetic, "+", N("1"), N("2")), Op(BlockKind.Arithmetic, "*", N("3"), N("4"))), "1 + 2 < 3 * 4"),
            (Op(BlockKind.Comparison, "==", Op(BlockKind.Arithmetic, "*", Op(BlockKind.Arithmetic, "+", N("1"), N("2")), N("3")), N("9")), "(1 + 2) * 3 == 9"),
            (Op(BlockKind.Comparison, ">", Op(BlockKind.Arithmetic, "-", N("9"), Op(BlockKind.Arithmetic, "-", N("2"), N("1"))), N("0")), "9 - (2 - 1) > 0"),
        };
        foreach (var (condition, written) in cases)
        {
            var program = new List<CodeBlock> { Body(B(BlockKind.If, condition), B(BlockKind.Slash)) };
            string printed = PythonTreeCompiler.Print(program);
            Assert(printed == "if " + written + ":\n    slash()\n", "printed: " + printed);
            Assert(PythonTreeCompiler.Compile("t", program) == "def t():\n    if " + written + ":\n        slash()\n", "compiled: " + PythonTreeCompiler.Compile("t", program));
            Assert(Same(program, PythonTreeParser.Parse(printed)), "read back: " + written);
            Assert(PythonTreeCompiler.ExpressionText(condition) == written, "loose text: " + PythonTreeCompiler.ExpressionText(condition));
        }
        // An and with an empty slot prints (it threw on the empty side before).
        Assert(PythonTreeCompiler.ExpressionText(Op(BlockKind.And, "0", null, B(BlockKind.True))) == " and True" &&
            PythonTreeCompiler.PrintExpression(Op(BlockKind.Or, "0", B(BlockKind.True), null)) == "True or ___", "empty slots print");

        // Errors in meaning print (___, unpaired elif) and come back with the same message.
        var broken = new List<CodeBlock>[]
        {
            new List<CodeBlock> { Body(B(BlockKind.While), new CodeBlock(BlockKind.Shot, "0", new CodeBlock[] { null })) },
            new List<CodeBlock> { Body(B(BlockKind.While), Body(B(BlockKind.For, B(BlockKind.NearestEnemy)), B(BlockKind.Slash))) },
            new List<CodeBlock> { Body(B(BlockKind.Elif, B(BlockKind.True)), B(BlockKind.Slash)) },
            new List<CodeBlock> { Set("", N("3")), Body(B(BlockKind.If, Op(BlockKind.Comparison, "<", null, N("2")))) },
        };
        foreach (var program in broken)
        {
            string why = Why(program), printed = PythonTreeCompiler.Print(program);
            var reread = PythonTreeParser.Parse(printed);
            Assert(why != null && Why(reread) == why, "semantic error survives the Python tab: " + why + " / " + Why(reread) + "\n" + printed);
            try { PythonTreeCompiler.Compile("t", program); }
            catch (CodeError error) { Assert(error.Statement == program.Last() || program[0].Body.Contains(error.Statement) || program.Contains(error.Statement), "error names its line"); }
        }
        Assert(PythonTreeCompiler.Print(broken[0]) == "while True:\n    shoot(___)\n", "empty slot prints ___");

        // Syntax errors: the line and a reason.
        Assert(SyntaxLine("enemy = get_nearest_enemy()\nwhlie True:\n    shoot(enemy)") == 2, "typo line");
        try { PythonTreeParser.Parse("whlie True:\n    slash()"); } catch (PythonSyntaxError e) { Assert(e.Text.StartsWith("1번째 줄: ") && e.Message.Contains("while"), "typo suggests while: " + e.Text); }
        Assert(SyntaxLine("while True:\n    slsh()") == 2, "a mistyped command");
        // Every Python keyword (the compiler's list, one list since 2026-12-04) is no variable name, already in the parser.
        try { PythonTreeParser.Parse("yield = 3"); Assert(false, "yield = 3 parsed"); } catch (PythonSyntaxError e) { Assert(e.Message.Contains("파이썬이 쓰는 말이라 변수 이름이 될 수 없어요"), "yield as a name: " + e.Message); }
        // A name that is no command's is a call to the player's function (2026-12-02): missing, it is the compiler's 오류.
        Assert(SyntaxLine("while True:\n    sl()") == 0 && (Why(PythonTreeParser.Parse("while True:\n    sl()")) ?? "").Contains("함수가 없어요"), "a call to a function that is not there");
        Assert(SyntaxLine("while True\n    slash()") == 1, "missing colon");
        Assert(SyntaxLine("while True:\n    slash(\n") == 2, "missing bracket");
        Assert(SyntaxLine("while True:\n        slash()\n    slash()") == 3, "broken indentation");
        Assert(SyntaxLine("while True:\nslash()") == 1, "missing body");
        // while <condition> is the while-condition block (stage 3): it reads, and an undeclared name is the compiler's 오류.
        Assert(PythonTreeParser.Parse("while enemy:\n    slash()").Single().Kind == BlockKind.WhileCondition &&
            Why(PythonTreeParser.Parse("while enemy:\n    slash()")) != null, "while <condition> reads; its meaning is the compiler's");
        Assert(SyntaxLine("for x in range(3):\n    slash()") == 1, "range counts with i");
        Assert(SyntaxLine("e = get_nearest_enemy().hp") == 1, "a member only after a name");
        // The list blocks left the game (2026-12-05): typed, each is a Korean "not available" on its line, no crash; `in` stays.
        foreach (var (code, line) in new[] { ("jobs = []", 1), ("jobs = [1]", 1), ("for e in get_enemies():\n    n = len(get_enemies())", 2),
            ("for e in get_enemies():\n    e.append(1)", 2), ("x = get_enemies()\ny = x.pop(0)", 2) })
            try { PythonTreeParser.Parse(code); Assert(false, "a list block typed: " + code); }
            catch (PythonSyntaxError error) { Assert(error.Line == line && error.Message == PythonTreeCompiler.Unavailable(BlockKind.Len), "a list block typed: " + error.Text); }
        Assert(Why(PythonTreeParser.Parse("for e in get_enemies():\n    if e in get_enemies():\n        shoot(e)")) == null, "e in get_enemies() still reads and compiles");
        foreach (var kind in new[] { BlockKind.EmptyList, BlockKind.Append, BlockKind.Pop, BlockKind.Len })
            Assert(BlockKinds.Retired(kind) && Why(new List<CodeBlock> { Set("x", B(BlockKind.NearestEnemy)) }.Concat(kind == BlockKind.Append ? new[] { B(kind, V("x"), N("1")) } :
                new[] { Set("y", kind == BlockKind.EmptyList ? B(kind) : B(kind, V("x"))) }).ToList()) == PythonTreeCompiler.Unavailable(kind), kind + " is retired and does not compile");
        Assert(SyntaxLine("d = {Enemy.Tank: 1, Enemy.Fast: 2, Enemy.Normal: 3, Enemy.Reflector: 4}") == 1, "three pairs at most");
        Assert(SyntaxLine("if 1 < 2 < 3:\n    slash()") == 1, "one comparison at a time");
        Assert(SyntaxLine("get_nearest_enemy()") == 1, "a value alone is no line");
        Assert(SyntaxLine("x = 3\nif x = 3:\n    slash()") == 2, "= in a condition");
        try { PythonTreeParser.Parse("while True:\n    get_pos_x()", k => k != BlockKind.PositionX); throw new Exception("locked block typed"); }
        catch (PythonSyntaxError e) { Assert(e.Message.Contains("열리지"), "locked block: " + e.Message); }
        Assert(PythonTreeParser.Parse("# 주석\nwhile True:  # 계속\n    pass\n").Single().Body.Count == 0, "comments and pass");
        // The Python tab's def line: its body is the program, its name comes out; lines count in the text as shown.
        var defLines = new Dictionary<CodeBlock, int>();
        var underDef = PythonTreeParser.Parse("def robot_7():\n    enemy = get_nearest_enemy()\n    while True:\n        shoot(enemy)\n", out string defName, null, defLines);
        Assert(defName == "robot_7" && Same(underDef, PythonTreeParser.Parse("enemy = get_nearest_enemy()\nwhile True:\n    shoot(enemy)")) &&
            defLines[underDef[1]] == 3 && defLines[underDef[1].Body[0]] == 4, "def line: name and body, lines as shown");
        PythonTreeParser.Parse("slash()", out defName);
        Assert(defName == null, "a code without the def line still reads");
        Assert(PythonTreeParser.Parse("def robot_1():\n    ", out defName).Count == 0 && defName == "robot_1", "an empty def");
        Assert(SyntaxLine("def robot_1():\nslash()") == 2, "the body under def is indented");
        Assert(SyntaxLine("def robot_1():\n    slash()\nslash()") == 3, "a line outside def");
        Assert(SyntaxLine("def robot_1(x):\n    slash()") == 1, "def name(): only");
        Assert(PythonTreeParser.Colorize("def robot_1():").StartsWith("<color=#569CD6>def</color> <color=#DCDCAA>robot_1</color>"), "def coloured as a keyword");

        // 에러: the stale enemy loop, warned on its line.
        var stale = PythonTreeParser.Parse("enemy = get_nearest_enemy()\nwhile True:\n    shoot(enemy)");
        Assert(CodeLint.Check(stale).Single().statement == stale[1], "stale enemy warned on the loop");
        var offRole = PythonTreeParser.Parse("while True:\n    slash()\n    shoot(get_nearest_enemy())");
        var marked = CodeLint.Check(offRole, k => k == BlockKind.Slash ? "off" : null);
        Assert(marked.Count == 1 && marked[0].statement == offRole[0].Body[0] && marked[0].message == "off", "another robot's attack warned on its own line");

        // Completion and hint.
        var items = CodeCompletion.Candidates("while True:\n    enemy = get_n", 29, null, out int start);
        Assert(items.First().Text == "get_nearest_enemy()" && items[0].Label == "가장 가까운 적" && start == 24, "get_n completes: " + string.Join(",", items.Select(i => i.Text)));
        items = CodeCompletion.Candidates("enemy = get_nearest_enemy()\nenemy.", 34, null, out start);
        Assert(items.Select(i => i.Text).SequenceEqual(new[] { "hp", "distance(", "is_dead()", "type" }), "members after a variable");
        items = CodeCompletion.Candidates("x = Enemy.", 10, null, out _);
        Assert(items.Select(i => i.Text).SequenceEqual(PythonTreeCompiler.EnemyTypes), "enemy kinds after Enemy.");
        items = CodeCompletion.Candidates("enemy = 1\nen", 12, k => k != BlockKind.Shot, out _);
        Assert(items.Single().Text == "enemy", "assigned names: " + string.Join(",", items.Select(i => i.Text)));
        items = CodeCompletion.Candidates("s", 1, null, out _);
        Assert(items.Any(i => i.Text == "shoot(") && items.Any(i => i.Text == "slash()"), "one letter s offers shoot( and slash()");
        Typing();
        items = CodeCompletion.Candidates("sh", 2, k => k != BlockKind.Shot, out _);
        Assert(items.Count == 0, "a locked block is not offered");
        Assert(CodeCompletion.Hint("shoot(", 6) == "shoot(적)  〔적〕 에게 쏘기", "shoot( hint: " + CodeCompletion.Hint("shoot(", 6));
        Assert(CodeCompletion.Hint("shoot(e)", 8) == null, "no hint after the call");
        // Dark+ colours, and nothing but colour tags (the caret is placed by the plain text).
        string painted = PythonTreeParser.Colorize("if enemy.hp <= 10:  # 약함\n    shoot(enemy)\nx = Enemy.Tank");
        Assert(painted.Contains("<color=#C586C0>if</color>") && painted.Contains("<color=#9CDCFE>enemy</color>") && painted.Contains("<color=#DCDCAA>shoot</color>") &&
            painted.Contains("<color=#B5CEA8>10</color>") && painted.Contains("<color=#6A9955># 약함</color>") && painted.Contains("<color=#4EC9B0>Tank</color>") &&
            painted.Contains("<noparse><</noparse>="), "Dark+ colouring: " + painted);
        Assert(System.Text.RegularExpressions.Regex.Replace(painted.Replace("<noparse><</noparse>", "\u0001"), "</?color[^>]*>", "").Replace("\u0001", "<") ==
            "if enemy.hp <= 10:  # 약함\n    shoot(enemy)\nx = Enemy.Tank", "colouring keeps the text");
        Console.WriteLine("PASS: 3 tabs: round trip of every block, semantic errors kept, syntax lines, lint, completion");
    }
}
