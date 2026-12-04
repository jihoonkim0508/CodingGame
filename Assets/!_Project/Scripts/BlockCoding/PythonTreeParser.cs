using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodingGame.BlockCoding
{
    /// <summary>A Python tab line that cannot become blocks: Line counts from 1.</summary>
    public sealed class PythonSyntaxError : FormatException
    {
        public readonly int Line;
        public PythonSyntaxError(int line, string message) : base(message) { Line = line; }
        public string Text => Line + "번째 줄: " + Message;
    }

    /// <summary>The Python tab's text back into blocks. Every block the compiler takes reads, in the form PythonTreeCompiler.Print
    /// writes it: if/elif/else, while True and while condition, for i in range(n) and for name in list, break, continue, pass,
    /// name = value, the block functions and values, members after a name (e.hp, jobs.pop(0), jobs.append(e)), d[k], [], {k: v},
    /// comparisons, in / not in, not, and, or, + - * / and brackets.
    /// ___ is an empty slot and pass an empty body (PythonTreeCompiler.Print writes them). Meaning (types, an elif with no
    /// if, an empty slot) is left to PythonTreeCompiler.Compile, as in the block tabs.</summary>
    public static class PythonTreeParser
    {
        // available: false for a block this stage has not handed out yet (null: every block).
        public static List<CodeBlock> Parse(string text, Func<BlockKind, bool> available = null, IDictionary<CodeBlock, int> lines = null) =>
            Parse(text, out _, available, lines);
        // function: the name on a first `def name():` line (the Python tab shows the def block's header so), whose body is the
        // program; null when there is none (lesson codes and hints are stored without it), the program then at the margin.
        public static List<CodeBlock> Parse(string text, out string function, Func<BlockKind, bool> available = null, IDictionary<CodeBlock, int> lines = null)
        {
            var parser = new Reader { available = available ?? (_ => true), lineOf = lines };
            var raw = (text ?? "").Replace("\r", "").Split('\n');
            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i];
                int hash = line.IndexOf('#');
                if (hash >= 0 && !Header.IsMatch(line)) line = line.Substring(0, hash);
                if (line.Trim().Length == 0) continue;
                int indent = 0, at = 0;
                for (; at < line.Length && (line[at] == ' ' || line[at] == '\t'); at++) indent += line[at] == '\t' ? 4 : 1;
                parser.rows.Add((i + 1, indent, line.Substring(at).TrimEnd()));
            }
            function = null;
            bool Def(int row) => row < parser.rows.Count && parser.rows[row].indent == 0 && Regex.IsMatch(parser.rows[row].text, @"^def\b");
            if (!Def(0)) return parser.Suite(0);
            // Every `def name():` at the margin: the first is the robot's own function, the others the player's (Def blocks after
            // the program's lines). A name with a def is a call wherever it is written, also above its def.
            for (int i = 0; i < parser.rows.Count; i++)
            {
                if (!Def(i)) continue;
                var header = parser.rows[i];
                var match = Header.Match(header.text);
                if (!match.Success) throw new PythonSyntaxError(header.number, "def 줄은 def 이름(): 모양으로 써요. 예: def robot_1():");
                string name = match.Groups[1].Value;
                try { PythonTreeCompiler.NormalizeFunctionName(name); }
                catch (InvalidFunctionNameError error) { throw new PythonSyntaxError(header.number, error.Message); }
                parser.functions.Add(name);
            }
            var blocks = new List<CodeBlock>();
            while (parser.row < parser.rows.Count)
            {
                var header = parser.rows[parser.row];
                if (!Def(parser.row))
                    throw new PythonSyntaxError(header.number, header.indent == 0 ? "def 밖에 쓴 줄이에요. def 안에 쓰려면 들여써 주세요." : "들여쓰기가 맞지 않아요. 위의 어느 줄과도 칸이 맞지 않아요.");
                string name = Header.Match(header.text).Groups[1].Value;
                parser.row++;
                var body = new List<CodeBlock>();
                if (parser.row < parser.rows.Count && parser.rows[parser.row].indent > 0) body = parser.Suite(parser.rows[parser.row].indent);
                else if (parser.row < parser.rows.Count && !Def(parser.row)) throw new PythonSyntaxError(parser.rows[parser.row].number, "def 아래 줄은 들여써야 해요.");
                if (function == null) { function = name; blocks.AddRange(body); continue; }
                var card = new CodeBlock(BlockKind.Def, name) { Body = body };
                parser.Allow(card);
                if (lines != null) lines[card] = header.number;
                blocks.Add(card);
            }
            // The robot's own lines first, as the block tabs hold them.
            return blocks.Where(b => b.Kind != BlockKind.Def).Concat(blocks.Where(b => b.Kind == BlockKind.Def)).ToList();
        }
        // The library's text (PythonTreeCompiler.PrintLibrary): def cards only, every def at the margin a card, none of them the
        // program's own. Read under a header of its own, with the line numbers moved back to the text's.
        public static List<CodeBlock> ParseLibrary(string text, Func<BlockKind, bool> available = null, IDictionary<CodeBlock, int> lines = null)
        {
            var numbered = lines == null ? null : new Dictionary<CodeBlock, int>();
            List<CodeBlock> blocks;
            try { blocks = Parse("def library():\n" + (text ?? ""), out _, available, numbered); }
            catch (PythonSyntaxError error) { throw new PythonSyntaxError(Math.Max(1, error.Line - 1), error.Message); }
            if (numbered != null) foreach (var pair in numbered) lines[pair.Key] = pair.Value - 1;
            return blocks;
        }
        static readonly Regex Header = new Regex(@"^def(?:\s+([^()]*?))?\s*\(\s*\)\s*:\s*(?:#.*)?$");

        // Words the player may have meant, for "did you mean" on a typo (whlie).
        static readonly string[] Words = { "if", "elif", "else", "while", "for", "break", "continue", "pass", "True", "False", "range",
            "shoot", "wait", "slash", "block", "boom", "get_nearest_enemy", "get_pos_x", "get_pos_y", "get_my_pos",
            "my_attack_range", "Enemy", "get_enemies", "get_robots", "Robot", "and", "or", "not", "in" };
        // A name the game already knows (a command, len, range, Enemy): no function may take it (PythonTreeCompiler.Compile).
        public static bool Known(string name) => Calls.ContainsKey(name) || Words.Contains(name);
        internal static readonly Dictionary<string, BlockKind> Calls = new Dictionary<string, BlockKind>
        {
            ["get_nearest_enemy"] = BlockKind.NearestEnemy, ["get_pos_x"] = BlockKind.PositionX, ["get_pos_y"] = BlockKind.PositionY,
            ["get_my_pos"] = BlockKind.MyPos, ["my_attack_range"] = BlockKind.MyAttackRange,
            ["shoot"] = BlockKind.Shot, ["wait"] = BlockKind.Wait, ["slash"] = BlockKind.Slash,
            ["block"] = BlockKind.Block, ["boom"] = BlockKind.Boom,
            ["get_enemies"] = BlockKind.GetEnemies, ["get_robots"] = BlockKind.GetRobots,
            ["len"] = BlockKind.Len,
        };
        // After `name.`: the member's block and its brackets (null: none, "": empty, "0": pop's 0, "x": one value).
        static readonly Dictionary<string, (BlockKind kind, string brackets)> Members = new Dictionary<string, (BlockKind, string)>
        {
            ["hp"] = (BlockKind.Hp, null), ["type"] = (BlockKind.EnemyTypeOf, null),
            ["size"] = (BlockKind.Size, null), ["reflecting"] = (BlockKind.Reflecting, null), ["left"] = (BlockKind.Left, null),
            ["right"] = (BlockKind.Right, null), ["role"] = (BlockKind.Role, null),
            ["is_dead"] = (BlockKind.IsDead, ""), ["front"] = (BlockKind.Front, ""), ["top"] = (BlockKind.Top, ""), ["weak_point"] = (BlockKind.WeakPoint, ""),
            ["pop"] = (BlockKind.Pop, "0"), ["distance"] = (BlockKind.Distance, "x"), ["append"] = (BlockKind.Append, "x"),
        };

        sealed class Reader
        {
            public readonly List<(int number, int indent, string text)> rows = new List<(int, int, string)>();
            public Func<BlockKind, bool> available;
            public IDictionary<CodeBlock, int> lineOf;
            public readonly HashSet<string> functions = new HashSet<string>();
            public int row;
            // The line being read: its tokens and the next one's index.
            List<string> tokens; int next; int number;

            public List<CodeBlock> Suite(int indent)
            {
                var result = new List<CodeBlock>();
                while (row < rows.Count)
                {
                    var line = rows[row];
                    if (line.indent < indent) break;
                    if (line.indent > indent)
                        throw new PythonSyntaxError(line.number, indent == 0 && result.Count == 0 ? "첫 줄은 들여쓰지 않고 맨 앞에서 시작해요." : "들여쓰기가 맞지 않아요. 위 줄과 같은 칸에서 시작해 주세요.");
                    row++;
                    var block = Statement(line.number, line.text, out bool opens);
                    if (opens)
                    {
                        if (row >= rows.Count || rows[row].indent <= indent)
                            throw new PythonSyntaxError(line.number, "콜론(:) 다음 줄은 들여써야 해요. 비워 둘 때는 pass를 써 주세요.");
                        int inner = rows[row].indent;
                        block.Body.AddRange(Suite(inner));
                        if (row < rows.Count && rows[row].indent > indent)
                            throw new PythonSyntaxError(rows[row].number, "들여쓰기가 맞지 않아요. 위의 어느 줄과도 칸이 맞지 않아요.");
                    }
                    if (block.Kind == Pass) continue;
                    if (lineOf != null) lineOf[block] = line.number;
                    result.Add(block);
                }
                return result;
            }
            const BlockKind Pass = (BlockKind)(-1);

            CodeBlock Statement(int line, string text, out bool opens)
            {
                number = line; tokens = Tokenize(text); next = 0; opens = false;
                string first = Peek();
                CodeBlock block;
                switch (first)
                {
                    case "if": case "elif":
                        Take();
                        block = new CodeBlock(first == "if" ? BlockKind.If : BlockKind.Elif, "0", Expression());
                        Colon(first); opens = true; break;
                    case "else":
                        Take(); block = new CodeBlock(BlockKind.Else); Colon("else"); opens = true; break;
                    case "while":
                        Take();
                        // `while True:` is the 계속 반복 block; any other condition the while-condition block.
                        if (Peek() == "True" && Peek(1) == ":") { Take(); block = new CodeBlock(BlockKind.While); }
                        else block = new CodeBlock(BlockKind.WhileCondition, "0", Expression());
                        Colon("while"); opens = true; break;
                    case "for":
                        Take();
                        string name = Peek();
                        if (!IsName(name) || PythonTreeCompiler.Keywords.Contains(name)) throw Error("for 다음에는 이름을 써요. 예: for i in range(3): 또는 for e in get_enemies():");
                        Take(); Expect("in", $"for {name} 다음에는 in을 써요. 예: for {name} in get_enemies():");
                        if (Peek() == "range" && Peek(1) == "(")
                        {
                            if (name != "i") throw Error("range로 셀 때는 i를 써요. 예: for i in range(3):");
                            Take(); Take();
                            block = new CodeBlock(BlockKind.For, "0", Expression());
                            Expect(")", "range( 의 괄호를 ) 로 닫아 주세요.");
                        }
                        else block = new CodeBlock(BlockKind.ForEach, name == PythonTreeCompiler.Hole ? "" : name, Expression());
                        Colon("for"); opens = true; break;
                    case "break": case "continue":
                        Take(); block = new CodeBlock(first == "break" ? BlockKind.Break : BlockKind.Continue); break;
                    case "pass": Take(); block = new CodeBlock(Pass); break;
                    default:
                        if (IsName(first) && Peek(1) == "=")
                        {
                            Take(); Take();
                            if (PythonTreeCompiler.Keywords.Contains(first)) throw Error($"'{first}'는 파이썬이 쓰는 말이라 변수 이름이 될 수 없어요.");
                            block = new CodeBlock(BlockKind.DeclareVariable, first == PythonTreeCompiler.Hole ? "" : first, Expression());
                            break;
                        }
                        if (IsName(first) && Peek(1) != null && Peek(1) != "(" && Peek(1) != "." && !Calls.ContainsKey(first))
                            throw Unknown(first, "명령");
                        block = Expression();
                        if (block == null || PythonTreeCompiler.OutputSlot(block.Kind) != BlockSlotKind.Statement)
                            throw Error("값만 있는 줄은 쓸 수 없어요. 변수에 담거나(enemy = …) 명령 안에 넣어 주세요.");
                        break;
                }
                if (block.Kind != Pass) Allow(block.Kind);
                if (Peek() != null) throw Error(Peek() == ":" ? "이 줄에는 콜론(:)이 필요 없어요." : $"줄 끝의 '{Peek()}'는 필요 없어요.");
                return block;
            }

            void Colon(string keyword)
            {
                if (Peek() == ":") { Take(); return; }
                throw Error(Peek() == null ? keyword + " 줄 끝에 콜론(:)이 필요해요." : $"'{Peek()}' 자리에 콜론(:)이 와야 해요.");
            }

            // How deep Expression and Not are nested: held-down ( or not would otherwise overflow the stack (uncatchable).
            int nest;
            // Python's order: or, and, not, then one comparison (or in / not in), + -, * /, a value.
            CodeBlock Expression()
            {
                if (++nest > 64) throw Error("괄호가 너무 깊어요.");
                var left = And();
                while (Peek() == "or") { Take(); left = Allow(new CodeBlock(BlockKind.Or, "0", left, And())); }
                nest--; return left;
            }
            CodeBlock And()
            {
                var left = Not();
                while (Peek() == "and") { Take(); left = Allow(new CodeBlock(BlockKind.And, "0", left, Not())); }
                return left;
            }
            CodeBlock Not()
            {
                if (Peek() != "not") return Comparison();
                if (++nest > 64) throw Error("괄호가 너무 깊어요.");
                Take(); var inner = Not(); nest--;
                return Allow(new CodeBlock(BlockKind.Not, "0", inner));
            }
            CodeBlock Comparison()
            {
                var left = Sum();
                if (Peek() == "=") throw Error("같은지 비교할 때는 = 대신 ==를 써요.");
                string sign = Sign();
                if (sign == null) return left;
                Take(); if (sign == "not in") Take();
                var right = Sum();
                if (Sign() != null) throw Error("비교는 한 번에 하나만 할 수 있어요.");
                return Allow(new CodeBlock(sign == "in" || sign == "not in" ? BlockKind.In : BlockKind.Comparison, sign, left, right));
            }
            string Sign() => Peek() == "in" ? "in" : Peek() == "not" && Peek(1) == "in" ? "not in" :
                Array.IndexOf(PythonTreeCompiler.Comparisons, Peek()) >= 0 ? Peek() : null;
            CodeBlock Sum()
            {
                var left = Product();
                while (Peek() == "+" || Peek() == "-") { string sign = Take(); left = Allow(new CodeBlock(BlockKind.Arithmetic, sign, left, Product())); }
                return left;
            }
            CodeBlock Product()
            {
                var left = Primary();
                while (Peek() == "*" || Peek() == "/") { string sign = Take(); left = Allow(new CodeBlock(BlockKind.Arithmetic, sign, left, Primary())); }
                return left;
            }
            // A value, then any [key] after it (d[k], jobs[0]).
            CodeBlock Primary()
            {
                string token = Peek();
                if (token == null) throw Error("값이 빠졌어요. 채울 값을 모르면 ___를 써 두세요.");
                CodeBlock value;
                if (token == "(")
                {
                    Take(); value = Expression();
                    Expect(")", "여는 괄호 ( 를 ) 로 닫아 주세요.");
                }
                else if ((token == "-" || token == "+") && IsNumber(Peek(1))) { Take(); value = Allow(new CodeBlock(BlockKind.Number, (token == "-" ? "-" : "") + Take())); }
                else if (IsNumber(token)) value = Allow(new CodeBlock(BlockKind.Number, Take()));
                else if (token == "[") throw Error(PythonTreeCompiler.Unavailable(BlockKind.EmptyList));
                else if (token == "{") value = Dict();
                else if (!IsName(token)) throw Error($"'{token}' 자리에 값이 와야 해요.");
                else value = Named();
                while (Peek() == "[")
                {
                    Take(); var key = Expression();
                    Expect("]", "[ 를 ] 로 닫아 주세요.");
                    value = Allow(new CodeBlock(BlockKind.Index, "0", value, key));
                }
                if (Peek() == ".") throw Error("점(.)은 변수 이름 바로 뒤에만 찍어요. 값을 변수에 담은 뒤 점을 찍어 주세요.");
                return value;
            }
            // {k: v, ...}: the dict block's pairs in order, the ones not written left empty.
            CodeBlock Dict()
            {
                Take();
                var dict = new CodeBlock(BlockKind.DictLiteral);
                if (Peek() != "}")
                    while (true)
                    {
                        if (dict.Arguments.Count == 2 * PythonTreeCompiler.DictPairs) throw Error($"사전 블록에는 {PythonTreeCompiler.DictPairs}쌍까지 넣을 수 있어요.");
                        dict.Arguments.Add(Expression());
                        Expect(":", "사전의 키 다음에는 콜론(:)을 써요. 예: {Enemy.Healer: 0}");
                        dict.Arguments.Add(Expression());
                        if (Peek() != ",") break;
                        Take();
                    }
                Expect("}", "여는 괄호 { 를 } 로 닫아 주세요.");
                while (dict.Arguments.Count < 2 * PythonTreeCompiler.DictPairs) dict.Arguments.Add(null);
                return Allow(dict);
            }
            // A word: True/False, Enemy.Kind, Robot.Role, a call, or a name with its member (enemy.hp, jobs.pop(0)).
            CodeBlock Named()
            {
                string token = Take();
                if (token == "True" || token == "False") return Allow(new CodeBlock(token == "True" ? BlockKind.True : BlockKind.False));
                if ((token == "Enemy" || token == "Robot") && Peek() == ".")
                {
                    Take(); string kind = Take();
                    var names = token == "Enemy" ? PythonTreeCompiler.EnemyTypes : PythonTreeCompiler.RobotRoles;
                    if (Array.IndexOf(names, kind) < 0) throw Error($"{token}. 다음에는 {string.Join(", ", names)} 중 하나를 써요.");
                    return Allow(new CodeBlock(token == "Enemy" ? BlockKind.EnemyTypeName : BlockKind.RobotRoleName, kind));
                }
                if (Peek() == "(")
                {
                    if (!Calls.TryGetValue(token, out var kind))
                    {
                        // The player's own function: name(). A word near a command's is that command mistyped; any other
                        // name is a call, and the compiler says when no such function is there.
                        if (!functions.Contains(token) && Words.Any(w => Distance(w, token) <= Math.Max(1, Math.Min(2, token.Length / 3)))) throw Unknown(token, "함수");
                        Take();
                        if (Peek() != ")") throw Error(token + "()의 괄호 안은 비워 둬요.");
                        Take();
                        return Allow(new CodeBlock(BlockKind.Call, token));
                    }
                    if (BlockKinds.Retired(kind)) throw Error(PythonTreeCompiler.Unavailable(kind)); // len()
                    Take();
                    var arguments = new List<CodeBlock>();
                    if (Peek() != ")")
                        while (true) { arguments.Add(Expression()); if (Peek() != ",") break; Take(); }
                    Expect(")", token + "( 의 괄호를 ) 로 닫아 주세요.");
                    if (kind == BlockKind.Block && arguments.Count == 0) arguments.Add(new CodeBlock(BlockKind.NearestEnemy)); // block(): the tank's hold needs no target
                    int count = PythonTreeCompiler.ArgumentCount(kind);
                    if (arguments.Count != count) throw Error(count == 0 ? token + "()의 괄호 안은 비워 둬요." : $"{token}()의 괄호 안에는 값 {count}개가 들어가요.");
                    if (arguments.Any(a => a != null && PythonTreeCompiler.OutputSlot(a.Kind) == BlockSlotKind.Statement))
                        throw Error("명령은 값 자리에 넣을 수 없어요.");
                    return Allow(new CodeBlock(kind, "0", arguments.ToArray()));
                }
                if (Calls.ContainsKey(token)) throw Error(token + " 다음에 괄호 ()가 필요해요.");
                if (PythonTreeCompiler.Keywords.Contains(token)) throw Error($"'{token}'는 이 자리에 쓸 수 없어요.");
                var variable = new CodeBlock(BlockKind.Variable, token == PythonTreeCompiler.Hole ? "" : token);
                if (Peek() != ".") return token == PythonTreeCompiler.Hole ? null : Allow(variable);
                Take();
                string member = Take();
                if (!Members.TryGetValue(member, out var shape))
                    throw Error($"'.{member}'는 쓸 수 없어요. 점 다음에는 {string.Join(", ", Members.Keys.Where(m => !BlockKinds.Retired(Members[m].kind)))} 중 하나가 와요.");
                if (BlockKinds.Retired(shape.kind)) throw Error(PythonTreeCompiler.Unavailable(shape.kind)); // .append( .pop(
                var made = new CodeBlock(shape.kind, "0", variable);
                if (shape.brackets == null)
                {
                    if (Peek() == "(") throw Error($"{member} 다음에는 괄호를 쓰지 않아요. 예: e.{member}");
                }
                else
                {
                    Expect("(", $"{member} 다음에 괄호 ()가 필요해요.");
                    if (shape.brackets == "0") Expect("0", "pop의 괄호 안에는 0을 써요. 예: targets.pop(0)");
                    if (shape.brackets == "x") made.Arguments.Add(Expression());
                    Expect(")", shape.brackets == "" ? $"{member}()의 괄호 안은 비워 둬요." : $"{member}( 의 괄호를 ) 로 닫아 주세요.");
                }
                Allow(variable); return Allow(made);
            }

            // A block this stage has not handed out cannot be typed either (the palette does not show it). A member comes with
            // what hands it out in the block tabs (CommandBlockView.RefreshVariableOptions).
            public CodeBlock Allow(CodeBlock block)
            {
                var kind = block.Kind == BlockKind.Distance || block.Kind == BlockKind.Hp ? BlockKind.Variable :
                    block.Kind == BlockKind.EnemyTypeOf ? BlockKind.EnemyTypeName : block.Kind == BlockKind.Size ? BlockKind.Front : block.Kind;
                if (!available(kind)) throw Error($"'{PythonTreeCompiler.Label(block.Kind)}' 블록은 아직 열리지 않았어요.");
                return block;
            }
            void Allow(BlockKind kind) => Allow(new CodeBlock(kind));

            PythonSyntaxError Unknown(string word, string what)
            {
                string near = Words.Where(w => Distance(w, word) <= Math.Max(1, Math.Min(2, word.Length / 3))).OrderBy(w => Distance(w, word)).FirstOrDefault();
                return Error($"'{word}'는 모르는 {what}{(what == "명령" ? "이에요" : "예요")}." + (near != null ? $" {near}을(를) 쓰려고 했나요?" : ""));
            }
            static int Distance(string a, string b)
            {
                var d = new int[a.Length + 1, b.Length + 1];
                for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
                for (int j = 0; j <= b.Length; j++) d[0, j] = j;
                for (int i = 1; i <= a.Length; i++)
                    for (int j = 1; j <= b.Length; j++)
                    {
                        d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                        if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                    }
                return d[a.Length, b.Length];
            }

            string Peek(int ahead = 0) => next + ahead < tokens.Count ? tokens[next + ahead] : null;
            string Take() => next < tokens.Count ? tokens[next++] : throw Error("줄이 덜 끝났어요.");
            void Expect(string token, string message) { if (Peek() != token) throw Error(message); Take(); }
            PythonSyntaxError Error(string message) => new PythonSyntaxError(number, message);

            List<string> Tokenize(string text)
            {
                var result = new List<string>();
                for (int i = 0; i < text.Length;)
                {
                    char c = text[i];
                    if (c == ' ' || c == '\t') { i++; continue; }
                    int start = i;
                    if (char.IsLetter(c) || c == '_') { while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++; }
                    else if (char.IsDigit(c) || c == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1]))
                    {
                        while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.')) i++;
                        if (i < text.Length && (char.IsLetter(text[i]) || text[i] == '_')) throw Error($"숫자 '{text.Substring(start, i - start + 1)}…'에 글자가 붙어 있어요.");
                    }
                    else if (i + 1 < text.Length && "=!<>".IndexOf(c) >= 0 && text[i + 1] == '=') i += 2;
                    else if ("=<>+-*/().:,[]{}".IndexOf(c) >= 0) i++;
                    else if (c == '!') throw Error("다른지 비교할 때는 != 를 써요.");
                    else if (c == '"' || c == '\'') throw Error("글자(\"…\")는 블록에 없어서 쓸 수 없어요.");
                    else throw Error($"'{c}'는 쓸 수 없는 글자예요.");
                    result.Add(text.Substring(start, i - start));
                }
                return result;
            }
        }
        // The Python tab's text in VS Code Dark+ colours, as TMP rich text drawn over the field (only colour tags, so every
        // glyph stays where the field puts its caret). Text outside a tag takes the label's own colour (#D4D4D4).
        static readonly HashSet<string> Flow = new HashSet<string> { "if", "elif", "else", "while", "for", "in", "break", "continue", "pass" };
        public static string Colorize(string text)
        {
            var result = new System.Text.StringBuilder();
            text ??= "";
            void Add(string piece, string color)
            {
                piece = piece.Replace("<", "<noparse><</noparse>");
                result.Append(color == null ? piece : "<color=#" + color + ">" + piece + "</color>");
            }
            bool afterEnemy = false;
            for (int i = 0; i < text.Length;)
            {
                char c = text[i]; int start = i;
                if (c == '#') { while (i < text.Length && text[i] != '\n') i++; Add(text.Substring(start, i - start), "6A9955"); continue; }
                if (char.IsLetter(c) || c == '_')
                {
                    while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                    string word = text.Substring(start, i - start);
                    // An empty slot (___) drawn as one: a blank box as wide as its three characters, no underscores shown.
                    if (word == PythonTreeCompiler.Hole) { result.Append("<mark=#FFFFFF38><color=#00000000>" + word + "</color></mark>"); afterEnemy = false; continue; }
                    int after = i; while (after < text.Length && text[after] == ' ') after++;
                    string color = afterEnemy || word == "Enemy" ? "4EC9B0" : Flow.Contains(word) ? "C586C0" : word == "True" || word == "False" || word == "def" ? "569CD6" :
                        after < text.Length && text[after] == '(' ? "DCDCAA" : "9CDCFE";
                    afterEnemy = word == "Enemy" && i < text.Length && text[i] == '.';
                    Add(word, color);
                    continue;
                }
                if (char.IsDigit(c)) { while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.')) i++; Add(text.Substring(start, i - start), "B5CEA8"); continue; }
                if (c != '.') afterEnemy = false;
                i++;
                Add(c.ToString(), null);
            }
            return result.ToString();
        }
        static bool IsNumber(string token) => token != null && token.Length > 0 && (char.IsDigit(token[0]) || token[0] == '.');
        static bool IsName(string token) => token != null && token.Length > 0 && (char.IsLetter(token[0]) || token[0] == '_');
    }
}
