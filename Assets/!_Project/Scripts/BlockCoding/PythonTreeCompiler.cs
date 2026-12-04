using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CodingGame.BlockCoding
{
    public enum BlockSlotKind { Statement, Value, Condition }

    /// <summary>A compile error and the line (statement block) it belongs to, for the red border and the Python tab's underline.</summary>
    public class CodeError : FormatException
    {
        public readonly CodeBlock Statement;
        public CodeError(string message, CodeBlock statement) : base(message) { Statement = statement; }
    }
    /// <summary>A function name a command (shoot, len, range), another function of this code, the library or another robot's
    /// own function already has: the editor keeps the last code instead of applying it, as with a def without a name.</summary>
    public sealed class NameTakenError : CodeError
    {
        public NameTakenError(string name, CodeBlock statement, PythonTreeCompiler.Shared shared = null, bool library = false)
            : base(PythonTreeCompiler.TakenBy(name, shared, library), statement) { }
    }
    internal sealed class InvalidFunctionNameError : CodeError
    {
        public InvalidFunctionNameError(string message, CodeBlock statement) : base(message, statement) { }
    }

    /// <summary>Entry-style nested blocks. This does not execute Python or modify Unity objects.</summary>
    public static class PythonTreeCompiler
    {
        // Any: a list's item (a list made with [] holds whatever was appended), known only when it runs; the interpreter checks
        // it then, and every check here lets it through.
        [Flags]
        internal enum ValueType { Integer = 1, Float = 2, Enemy = 4, Boolean = 8, Vector2 = 16, EnemyType = 32, EnemyList = 64,
            List = 128, Dict = 256, Robot = 512, RobotList = 1024, RobotRole = 2048, Any = 4096 }
        const ValueType Numeric = ValueType.Integer | ValueType.Float;
        const ValueType Lists = ValueType.List | ValueType.EnemyList | ValueType.RobotList;
        // The function names around a code (CompileBoard gives the library's; DefenseSimulation.SharedFor adds the robots').
        public sealed class Shared
        {
            // Functions: every function a robot's code may call: the library's and the other robots' def cards (global again
            // 2026-12-05, as before the library: the body runs as the caller). Library: the library's of those. Mains: the other
            // robots' own functions (robot_1 ...), which stay their robot's. Every function name is one only.
            internal readonly HashSet<string> Functions = new HashSet<string>(), Library = new HashSet<string>(), Mains = new HashSet<string>();
            public IReadOnlyCollection<string> FunctionNames => Functions;
            public IReadOnlyCollection<string> LibraryNames => Library;
            public IReadOnlyCollection<string> MainNames => Mains;
            // A name a robot's function may not take: any function's but its own robot's.
            public bool Taken(string name) => Functions.Contains(name) || Mains.Contains(name);
            // A robot's function (a def card or own function), which no library function may take.
            public bool Robots(string name) => !Library.Contains(name) && Taken(name);
            public static Shared With(Shared board, IEnumerable<string> others, IEnumerable<string> mains)
            {
                var shared = new Shared();
                if (board != null) { shared.Functions.UnionWith(board.Library); shared.Library.UnionWith(board.Library); }
                shared.Functions.UnionWith(others); shared.Mains.UnionWith(mains);
                return shared;
            }
        }
        public static string MissingFunction(string name) => $"'{name}' 함수가 없어요. def 블록으로 먼저 만들거나 이름을 확인하세요.";
        public static string TakenName(string name) => $"'{name}' 함수가 이미 있어요. 함수 이름을 바꿔 주세요.";
        public static string CommandName(string name) => $"'{name}'은 이미 있는 명령 이름이라 함수 이름으로 쓸 수 없어요.";
        // A robot's own function (robot_1 ...) is its robot's; the def cards are everyone's.
        public static string OtherMain(string name) => $"'{name}'은 로봇의 기본 함수라 부를 수 없어요. def로 만든 함수를 불러 주세요.";
        public static string LibraryName(string name) => $"'{name}'은 라이브러리에 있는 함수 이름이에요. 다른 이름을 써 주세요.";
        public static string RobotName(string name) => $"'{name}'은 로봇 코드에 있는 함수 이름이에요. 라이브러리 함수는 다른 이름을 써 주세요.";
        // Why a function may not take the name: a command's, the library's (in a robot's code), a robot's (in the library), or
        // another function's (this code's or another robot's).
        public static string TakenBy(string name, Shared shared, bool library = false) => PythonTreeParser.Known(name) ? CommandName(name) :
            library && shared != null && shared.Robots(name) ? RobotName(name) :
            !library && shared != null && shared.Library.Contains(name) ? LibraryName(name) : TakenName(name);
        internal static readonly HashSet<string> Keywords = new HashSet<string>(
            ("False None True and as assert async await break class continue def del elif else except finally for from " +
             "global if import in is lambda nonlocal not or pass raise return try while with yield").Split(' '));

        public static BlockSlotKind OutputSlot(BlockKind kind)
        {
            switch (kind)
            {
                case BlockKind.Comparison: case BlockKind.True: case BlockKind.False: case BlockKind.IsDead:
                case BlockKind.And: case BlockKind.Reflecting: case BlockKind.Or: case BlockKind.In: case BlockKind.Not:
                    return BlockSlotKind.Condition;
                case BlockKind.Number: case BlockKind.Variable: case BlockKind.NearestEnemy:
                case BlockKind.PositionX: case BlockKind.PositionY: case BlockKind.Distance: case BlockKind.Hp:
                case BlockKind.MyAttackRange: case BlockKind.MyPos: case BlockKind.Arithmetic:
                case BlockKind.EnemyTypeOf: case BlockKind.EnemyTypeName: case BlockKind.GetEnemies:
                case BlockKind.Front: case BlockKind.Top: case BlockKind.Size: case BlockKind.Left: case BlockKind.Right:
                case BlockKind.EmptyList: case BlockKind.DictLiteral: case BlockKind.Pop: case BlockKind.Len: case BlockKind.Index:
                case BlockKind.GetRobots: case BlockKind.Role: case BlockKind.RobotRoleName: case BlockKind.WeakPoint:
                    return BlockSlotKind.Value;
                case BlockKind.Attack: case BlockKind.Wait: case BlockKind.DeclareVariable:
                case BlockKind.For: case BlockKind.While: case BlockKind.If: case BlockKind.Elif:
                case BlockKind.Else: case BlockKind.Break: case BlockKind.Continue:
                case BlockKind.Slash: case BlockKind.Block: case BlockKind.Boom:
                case BlockKind.Shot:
                case BlockKind.ForEach: case BlockKind.WhileCondition:
                case BlockKind.Append: case BlockKind.Def: case BlockKind.Call:
                    return BlockSlotKind.Statement;
                default: throw new FormatException(BlockKinds.Retired(kind) ? Unavailable(kind) : "지원하지 않는 블록입니다.");
            }
        }
        // A retired block (BlockKinds.Retired), typed or left in old code: the lists ([], append, pop, len, 2026-12-05) by name.
        public static string Unavailable(BlockKind kind) => BlockKinds.List(kind)
            ? "리스트 기능([], append, pop, len)은 이 게임에서 쓸 수 없어요. 적 목록은 for e in get_enemies():로 하나씩 꺼내 쓰세요."
            : "더 이상 쓰지 않는 블록입니다. 빼고 다시 짜 주세요.";

        public static bool IsLoop(BlockKind kind) => kind == BlockKind.For || kind == BlockKind.While || kind == BlockKind.ForEach || kind == BlockKind.WhileCondition;
        public static bool HasBody(BlockKind kind) => IsLoop(kind) ||
            kind == BlockKind.If || kind == BlockKind.Elif || kind == BlockKind.Else || kind == BlockKind.Def;

        // slash() takes no target: it cuts every enemy around the melee robot.
        public static bool HasEnemyArgument(BlockKind kind) => kind == BlockKind.Block ||
            kind == BlockKind.Boom || kind == BlockKind.Shot || kind == BlockKind.Attack;

        public static int ArgumentCount(BlockKind kind)
        {
            if (HasEnemyArgument(kind)) return 1;
            switch (kind)
            {
                case BlockKind.For: case BlockKind.If: case BlockKind.Elif:
                case BlockKind.Wait: case BlockKind.DeclareVariable: case BlockKind.Hp: case BlockKind.IsDead:
                case BlockKind.EnemyTypeOf: case BlockKind.ForEach:
                case BlockKind.Front: case BlockKind.Top: case BlockKind.Size: case BlockKind.Reflecting: case BlockKind.Left: case BlockKind.Right: return 1; // the members (Hp ... Right): receiver
                case BlockKind.WhileCondition: return 1;
                case BlockKind.Pop: case BlockKind.Role: case BlockKind.WeakPoint: return 1; // members: their receiver
                case BlockKind.Len: case BlockKind.Not: return 1;
                case BlockKind.Comparison: case BlockKind.Arithmetic: case BlockKind.And: case BlockKind.Or: return 2;
                case BlockKind.Append: case BlockKind.In: case BlockKind.Index: return 2; // the list or dict, and the item or key
                case BlockKind.DictLiteral: return 2 * DictPairs;
                case BlockKind.Distance: return 2; // receiver, position (Vector2)
                default: return 0;
            }
        }

        public static BlockSlotKind ArgumentSlot(BlockKind kind, int index)
        {
            if (index < 0 || index >= ArgumentCount(kind)) throw new ArgumentOutOfRangeException(nameof(index));
            return kind == BlockKind.If || kind == BlockKind.Elif || kind == BlockKind.And || kind == BlockKind.WhileCondition || kind == BlockKind.Or ||
                kind == BlockKind.Not ? BlockSlotKind.Condition : BlockSlotKind.Value;
        }
        // The dict block's key/value holes: {[ ]: [ ], [ ]: [ ], [ ]: [ ]}; a pair left empty is left out.
        // ponytail: three pairs fixed in the block; a bigger table needs a block with more holes.
        public const int DictPairs = 3;

        // e.left / e.right are Enemy values that may be None, so they also stand as a condition: `while n.left or n.right:`.
        public static bool Accepts(BlockSlotKind slot, BlockKind kind) => slot == OutputSlot(kind) ||
            slot == BlockSlotKind.Condition && (kind == BlockKind.Left || kind == BlockKind.Right);
        // What the editor offers after `name.`: an enemy's members, a robot's (hp, role), a list's (pop(0)); a list's item any.
        public enum Sort { None, Enemy, Robot, List, Any }
        // Each name's sort as the code assigns it, in order (a name given two sorts keeps the last).
        public static Dictionary<string, Sort> Sorts(IEnumerable<CodeBlock> blocks, Shared shared = null)
        {
            var types = new Dictionary<string, ValueType>();
            foreach (var b in All(blocks))
            {
                string name; ValueType type;
                try
                {
                    if (b.Kind == BlockKind.ForEach) { name = NormalizeIdentifier(b.Value); type = b.Arguments.Count > 0 && b.Arguments[0] != null ? ItemOf(TypeOf(b.Arguments[0], types)) : ValueType.Enemy; }
                    else if (b.Kind == BlockKind.DeclareVariable && b.Arguments.Count > 0 && b.Arguments[0] != null) { name = NormalizeIdentifier(b.Value); type = TypeOf(b.Arguments[0], types); }
                    else continue;
                }
                catch (FormatException) { continue; }
                catch (ArgumentOutOfRangeException) { continue; } // a block with a hole still empty
                catch (NullReferenceException) { continue; }
                types[name] = type;
            }
            return types.ToDictionary(p => p.Key, p => (p.Value & ValueType.Any) != 0 ? Sort.Any : (p.Value & ValueType.Enemy) != 0 ? Sort.Enemy :
                (p.Value & ValueType.Robot) != 0 ? Sort.Robot : (p.Value & Lists) != 0 ? Sort.List : Sort.None);
        }
        // A list's item: get_enemies()' an Enemy, get_robots()' a Robot, one in a list built with [] and append() any.
        static ValueType ItemOf(ValueType list) => (list & ValueType.Any) != 0 ? ValueType.Any :
            ((list & ValueType.EnemyList) != 0 ? ValueType.Enemy : 0) | ((list & ValueType.RobotList) != 0 ? ValueType.Robot : 0) | ((list & ValueType.List) != 0 ? ValueType.Any : 0);

        /// <summary>Check the entire sibling chain before committing a drop, including displaced branches.</summary>
        public static bool CanInsert(IReadOnlyList<CodeBlock> siblings, int index, CodeBlock block)
        {
            if (siblings == null || block == null || index < 0 || index > siblings.Count ||
                OutputSlot(block.Kind) != BlockSlotKind.Statement) return false;
            bool canBranch = false;
            for (int i = 0; i <= siblings.Count; i++)
            {
                var current = i == index ? block : siblings[i < index ? i : i - 1];
                if (current == null || OutputSlot(current.Kind) != BlockSlotKind.Statement) return false;
                if (IsBranch(current.Kind) && !canBranch) return false;
                if (current.Kind == BlockKind.Def && siblings.Count > 0) return false; // a def card stands alone
                canBranch = current.Kind == BlockKind.If || current.Kind == BlockKind.Elif;
            }
            return true;
        }

        internal static bool IsBranch(BlockKind kind) => kind == BlockKind.Elif || kind == BlockKind.Else;

        public static string Compile(string functionName, IReadOnlyList<CodeBlock> blocks, Shared shared = null)
        {
            if (blocks == null) throw new ArgumentNullException(nameof(blocks));
            ValidateTree(blocks, new HashSet<CodeBlock>());
            string own = NormalizeFunctionName(functionName);
            // The player's functions: the top-level def blocks, written after the robot's own function. Each has its own names
            // (Python's locals), so a call neither gives nor takes a variable.
            // No function takes a command's name (shoot, len, range) or any other function's: the library's, another robot's own
            // function's or def card's.
            if (PythonTreeParser.Known(own) || shared != null && shared.Taken(own)) throw new NameTakenError(own, null, shared);
            var mine = new HashSet<string> { own };
            var defs = blocks.Where(b => b.Kind == BlockKind.Def).ToList();
            foreach (var def in defs)
            {
                string name = NormalizeFunctionName(def.Value, def);
                if (PythonTreeParser.Known(name) || !mine.Add(name) || shared != null && shared.Taken(name)) throw new NameTakenError(name, def, shared);
            }
            // The robot's own function and def cards, the library's and the other robots' def cards (not their own functions).
            var functions = new HashSet<string>(mine);
            if (shared != null)
            {
                functions.UnionWith(shared.Functions);
                foreach (var call in All(blocks).Where(b => b.Kind == BlockKind.Call && !string.IsNullOrEmpty(b.Value)))
                    if (!functions.Contains(call.Value) && shared.Mains.Contains(call.Value)) throw new CodeError(OtherMain(call.Value), call);
            }
            var source = new StringBuilder();
            void Function(string name, IReadOnlyList<CodeBlock> body)
            {
                source.Append(source.Length > 0 ? "\n" : "").Append("def ").Append(name).Append("():\n");
                // No implicit names: every variable, including the enemy target, has to be declared first.
                EmitSuite(body, source, 1, 0, new Dictionary<string, ValueType>(), functions);
            }
            Function(own, blocks.Where(b => b.Kind != BlockKind.Def).ToList());
            foreach (var def in defs) Function(def.Value, def.Body);
            return source.ToString();
        }
        // The library (DefenseTeamBoard): def cards every robot's code calls (2026-12-04), nothing else; a place to collect
        // functions, as a robot's def cards are every robot's too. robots: the robots' function names (SharedFor(BoardId)), which
        // no library function may take; null skips that check.
        public static string CompileBoard(IReadOnlyList<CodeBlock> blocks, out Shared shared, Shared robots = null)
        {
            if (blocks == null) throw new ArgumentNullException(nameof(blocks));
            ValidateTree(blocks, new HashSet<CodeBlock>());
            shared = new Shared();
            var source = new StringBuilder();
            var defs = blocks.Where(b => b.Kind == BlockKind.Def).ToList();
            foreach (var block in blocks.Where(b => b.Kind != BlockKind.Def))
                throw new CodeError("라이브러리에는 def 함수만 만들 수 있어요. 이 줄을 함수 안에 넣어 주세요.", block);
            foreach (var def in defs)
                try
                {
                    string name = NormalizeIdentifier(def.Value);
                    if (PythonTreeParser.Known(name) || !shared.Library.Add(name) || robots != null && robots.Robots(name)) throw new NameTakenError(name, def, robots, true);
                    shared.Functions.Add(name);
                }
                catch (FormatException error) when (!(error is CodeError)) { throw new CodeError(error.Message, def); }
            // Library functions call each other, no robot's.
            foreach (var def in defs)
            {
                source.Append(source.Length > 0 ? "\n" : "").Append("def ").Append(NormalizeIdentifier(def.Value)).Append("():\n");
                EmitSuite(def.Body, source, 1, 0, new Dictionary<string, ValueType>(), shared.Functions);
            }
            return source.ToString();
        }
        static IEnumerable<CodeBlock> All(IEnumerable<CodeBlock> blocks) =>
            blocks.Where(b => b != null).SelectMany(b => new[] { b }.Concat(All(b.Arguments)).Concat(All(b.Body)));
        // A loop that acts on an enemy variable without re-assigning it keeps aiming at the first target after it is gone.
        public static bool HasStaleEnemyLoop(IReadOnlyList<CodeBlock> blocks) => StaleEnemyLoop(blocks) != null;
        // The first such loop (the line the warning goes on); null when there is none.
        public static CodeBlock StaleEnemyLoop(IReadOnlyList<CodeBlock> blocks)
        {
            var enemies = new HashSet<string>(All(blocks).Where(b => b.Kind == BlockKind.DeclareVariable && b.Arguments.FirstOrDefault()?.Kind == BlockKind.NearestEnemy).Select(b => b.Value));
            return StaleLoop(blocks, enemies, new HashSet<string>());
        }
        // repicked: names an enclosing loop assigns again; a loop that can break out to it is not stale (2-6's answer).
        static CodeBlock StaleLoop(IEnumerable<CodeBlock> blocks, HashSet<string> enemies, HashSet<string> repicked)
        {
            foreach (var loop in blocks.Where(b => b != null))
            {
                var inner = repicked;
                if (IsLoop(loop.Kind))
                {
                    var declared = All(loop.Body).Where(b => b.Kind == BlockKind.DeclareVariable).Select(b => b.Value).ToList();
                    if (loop.Kind == BlockKind.ForEach) declared.Add(loop.Value); // its variable is a new enemy every turn
                    var stale = All(loop.Body).Where(b => b.Kind == BlockKind.Variable && enemies.Contains(b.Value)).Select(b => b.Value)
                        .Except(declared)
                        // `if enemy.is_dead(): break` (or re-assign) watches the target: that loop is not stale. So does a loop
                        // whose own condition asks (`while not enemy.is_dead():`, 2-5's answer since 2026-12-01).
                        .Except(All(loop.Body.Concat(loop.Kind == BlockKind.WhileCondition ? loop.Arguments : Enumerable.Empty<CodeBlock>()))
                            .Where(b => b.Kind == BlockKind.IsDead && b.Arguments.FirstOrDefault()?.Kind == BlockKind.Variable).Select(b => b.Arguments[0].Value));
                    // A loop that ends (a break, or a condition that turns false) hands back to the loop that picks again.
                    if (Breaks(loop.Body) || loop.Kind == BlockKind.WhileCondition) stale = stale.Except(repicked);
                    if (stale.Any()) return loop;
                    inner = new HashSet<string>(repicked.Concat(declared));
                }
                if (StaleLoop(loop.Body, enemies, inner) is CodeBlock found) return found;
            }
            return null;
        }
        // A break of this loop: in its body or an if inside it, not in a nested loop.
        static bool Breaks(IEnumerable<CodeBlock> body) => body.Where(b => b != null).Any(b => b.Kind == BlockKind.Break ||
            !IsLoop(b.Kind) && Breaks(b.Body));

        // statement: the line the blocks belong to (null for a list of lines).
        static void ValidateTree(IReadOnlyList<CodeBlock> blocks, HashSet<CodeBlock> path, CodeBlock statement = null)
        {
            foreach (var block in blocks)
            {
                try { ValidateBlock(block, path, statement); }
                catch (FormatException error) when (!(error is CodeError)) { throw new CodeError(error.Message, statement ?? block); }
            }
        }
        static void ValidateBlock(CodeBlock block, HashSet<CodeBlock> path, CodeBlock statement)
        {
            {
                if (block == null) throw new FormatException("비어 있는 블록 슬롯이 있습니다.");
                if (!path.Add(block)) throw new FormatException("블록을 자기 자신의 내부에 연결할 수 없습니다.");
                if (BlockKinds.Retired(block.Kind)) throw new FormatException(Unavailable(block.Kind));
                OutputSlot(block.Kind);
                if (block.Kind == BlockKind.Def) { ValidateTree(block.Body, path); path.Remove(block); return; } // its Arguments are its card's place
                if (HasEnemyArgument(block.Kind) && (block.Arguments == null || block.Arguments.Count == 0 || block.Arguments[0] == null))
                    throw new FormatException("공격 대상을 넣어 주세요. 예: enemy = get_nearest_enemy() 다음에 " + Method(block.Kind) + "(enemy)");
                if (block.Arguments == null || block.Arguments.Count != ArgumentCount(block.Kind))
                    throw new FormatException($"{Label(block.Kind)}: 빈칸을 모두 채워 주세요.");
                for (int i = 0; i < block.Arguments.Count; i++)
                    if (block.Kind == BlockKind.DictLiteral && block.Arguments[i] == null && block.Arguments[i ^ 1] == null) continue; // an empty pair
                    else if (block.Arguments[i] == null || !Accepts(ArgumentSlot(block.Kind, i), block.Arguments[i].Kind))
                        throw new FormatException($"{Label(block.Kind)}: {i + 1}번째 빈칸에 {(ArgumentSlot(block.Kind, i) == BlockSlotKind.Condition ? "논리" : "값")} 탭의 블록을 넣어 주세요.");
                if (block.Body == null || (!HasBody(block.Kind) && block.Body.Count != 0))
                    throw new FormatException($"{Label(block.Kind)}: 안쪽에 명령을 넣을 수 없는 블록입니다.");
                ValidateTree(block.Arguments.Where(b => b != null).ToList(), path, statement ?? block);
                ValidateTree(block.Body, path);
                path.Remove(block);
            }
        }

        static void EmitSuite(IReadOnlyList<CodeBlock> blocks, StringBuilder source, int depth, int loopDepth,
            Dictionary<string, ValueType> variables, HashSet<string> functions)
        {
            if (blocks.Count == 0) Append(source, depth, "pass");
            for (int index = 0; index < blocks.Count; index++)
            {
                var current = blocks[index];
                try { index = EmitStatement(blocks, index, source, depth, loopDepth, variables, functions, ref current); }
                catch (FormatException error) when (!(error is CodeError)) { throw new CodeError(error.Message, current); }
            }
        }

        // Emits blocks[index] (an if with its elif/else) and returns the last index used; current: the branch being emitted.
        static int EmitStatement(IReadOnlyList<CodeBlock> blocks, int index, StringBuilder source, int depth, int loopDepth,
            Dictionary<string, ValueType> variables, HashSet<string> functions, ref CodeBlock current)
        {
            {
                var block = blocks[index];
                if (OutputSlot(block.Kind) != BlockSlotKind.Statement)
                    throw new FormatException("명령 영역에는 명령 블록만 연결할 수 있습니다.");
                switch (block.Kind)
                {
                    case BlockKind.If:
                        var outcomes = new List<Dictionary<string, ValueType>>();
                        bool hasElse = false;
                        do
                        {
                            var branch = current = blocks[index];
                            hasElse = branch.Kind == BlockKind.Else;
                            var state = new Dictionary<string, ValueType>(variables);
                            Append(source, depth, Header(branch, null, i => Expression(branch.Arguments[i], variables)));
                            EmitSuite(branch.Body, source, depth + 1, loopDepth, state, functions);
                            outcomes.Add(state);
                            if (hasElse || index + 1 == blocks.Count || !IsBranch(blocks[index + 1].Kind)) break;
                            index++;
                        } while (true);
                        if (!hasElse)
                        {
                            var skipped = new Dictionary<string, ValueType>(variables);
                            if (block.Arguments[0] is CodeBlock test && test.Kind == BlockKind.IsDead && test.Arguments[0]?.Kind == BlockKind.Variable)
                                skipped[NormalizeIdentifier(test.Arguments[0].Value)] = ValueType.Enemy;
                            outcomes.Add(skipped);
                        }
                        MergeOutcomes(variables, outcomes);
                        break;
                    case BlockKind.Elif: case BlockKind.Else:
                        throw new FormatException("elif/else는 같은 명령 목록의 if/elif 바로 아래에만 연결할 수 있습니다.");
                    case BlockKind.For: case BlockKind.While:
                        bool isFor = block.Kind == BlockKind.For;
                        var inner = new Dictionary<string, ValueType>(variables);
                        if (isFor)
                        {
                            Require(block.Arguments[0], variables, ValueType.Integer, "range의 n은 정수여야 합니다.");
                            inner["i"] = ValueType.Integer;
                        }
                        Append(source, depth, Header(block, null, i => Expression(block.Arguments[i], variables)));
                        EmitSuite(block.Body, source, depth + 1, loopDepth + 1, inner, functions);
                        // A loop can execute zero times; newly assigned names are not definite afterwards.
                        MergeOutcomes(variables, new[] { new Dictionary<string, ValueType>(variables), inner });
                        break;
                    case BlockKind.WhileCondition:
                        var turns = new Dictionary<string, ValueType>(variables);
                        Append(source, depth, Header(block, null, i => Expression(block.Arguments[i], variables)));
                        EmitSuite(block.Body, source, depth + 1, loopDepth + 1, turns, functions);
                        MergeOutcomes(variables, new[] { new Dictionary<string, ValueType>(variables), turns });
                        break;
                    case BlockKind.ForEach:
                        // for e in get_enemies(): e is an Enemy in the body, like a declared variable.
                        string each = NormalizeIdentifier(block.Value);
                        Require(block.Arguments[0], variables, Lists, "for ... in 뒤에는 get_enemies(), get_robots() 같은 리스트를 넣어 주세요.");
                        var turn = new Dictionary<string, ValueType>(variables) { [each] = ItemOf(TypeOf(block.Arguments[0], variables)) };
                        Append(source, depth, Header(block, each, i => Expression(block.Arguments[i], variables)));
                        EmitSuite(block.Body, source, depth + 1, loopDepth + 1, turn, functions);
                        MergeOutcomes(variables, new[] { new Dictionary<string, ValueType>(variables), turn });
                        break;
                    case BlockKind.Break: case BlockKind.Continue:
                        if (loopDepth == 0) throw new FormatException("break/continue는 반복문 내부에만 배치할 수 있습니다.");
                        Append(source, depth, Header(block, null, null));
                        break;
                    case BlockKind.DeclareVariable:
                        string name = NormalizeIdentifier(block.Value);
                        // The value is read before the name is given its type: `x = x + 1` needs an x before it.
                        string line = Header(block, name, i => Expression(block.Arguments[i], variables));
                        variables[name] = TypeOf(block.Arguments[0], variables);
                        Append(source, depth, line);
                        break;
                    case BlockKind.Def:
                        throw new FormatException("def 블록은 다른 블록 안에 넣을 수 없어요. 코드 칸의 빈 곳에 놓아 주세요.");
                    case BlockKind.Call:
                        if (string.IsNullOrEmpty(block.Value)) throw new FormatException("부를 함수의 이름을 써 주세요.");
                        string called = NormalizeFunctionName(block.Value, block);
                        if (!functions.Contains(called)) throw new FormatException(MissingFunction(called));
                        Append(source, depth, called + "()");
                        break;
                    default:
                        Append(source, depth, Expression(block, variables));
                        break;
                }
            }
            return index;
        }

        static void MergeOutcomes(Dictionary<string, ValueType> target, IEnumerable<Dictionary<string, ValueType>> outcomes)
        {
            var states = outcomes.ToArray();
            target.Clear();
            foreach (string name in states[0].Keys)
            {
                if (!states.All(state => state.ContainsKey(name))) continue;
                ValueType type = 0;
                foreach (var state in states) type |= state[name];
                target[name] = type;
            }
        }

        static ValueType TypeOf(CodeBlock block, IReadOnlyDictionary<string, ValueType> variables)
        {
            switch (block.Kind)
            {
                case BlockKind.Number:
                    return NormalizeNumber(block.Value).Contains(".") ? ValueType.Float : ValueType.Integer;
                case BlockKind.PositionX: case BlockKind.PositionY: case BlockKind.Distance: case BlockKind.Hp:
                case BlockKind.MyAttackRange: return ValueType.Float;
                case BlockKind.Size: return ValueType.Integer;
                case BlockKind.Front: case BlockKind.Top: case BlockKind.Left: case BlockKind.Right: case BlockKind.WeakPoint: return ValueType.Enemy;
                case BlockKind.GetEnemies: return ValueType.EnemyList;
                case BlockKind.GetRobots: return ValueType.RobotList;
                case BlockKind.DictLiteral: return ValueType.Dict;
                case BlockKind.Index: return (TypeOf(block.Arguments[0], variables) & ValueType.Dict) != 0 ? Numeric : ItemOf(TypeOf(block.Arguments[0], variables));
                case BlockKind.Role: case BlockKind.RobotRoleName: return ValueType.RobotRole;
                case BlockKind.In: case BlockKind.Not: return ValueType.Boolean;
                case BlockKind.MyPos: return ValueType.Vector2;
                case BlockKind.NearestEnemy: return ValueType.Enemy;
                case BlockKind.EnemyTypeOf: case BlockKind.EnemyTypeName: return ValueType.EnemyType;
                case BlockKind.True: case BlockKind.False: case BlockKind.Comparison: case BlockKind.IsDead:
                case BlockKind.And: case BlockKind.Reflecting: case BlockKind.Or: return ValueType.Boolean;
                case BlockKind.Arithmetic:
                    return block.Value == "/" || ((TypeOf(block.Arguments[0], variables) | TypeOf(block.Arguments[1], variables)) & ValueType.Float) != 0
                        ? ValueType.Float : ValueType.Integer;
                case BlockKind.Variable:
                    string name = NormalizeIdentifier(block.Value);
                    if (!variables.TryGetValue(name, out var type))
                        throw new FormatException($"'{name}' 변수는 사용 전에 모든 실행 경로에서 선언해야 합니다.");
                    return type;
                default: throw new FormatException("반환값이 없는 블록입니다.");
            }
        }

        static void Require(CodeBlock block, IReadOnlyDictionary<string, ValueType> variables, ValueType allowed, string message)
        {
            var type = TypeOf(block, variables);
            if ((type & ValueType.Any) == 0 && (type & ~allowed) != 0) throw new FormatException(message);
        }

        // A block as the player sees it on screen, for the status line (it showed the enum name: "Comparison", "If").
        internal static string Label(BlockKind kind) => kind switch
        {
            BlockKind.Comparison => "비교 블록", BlockKind.Arithmetic => "계산 블록", BlockKind.DeclareVariable => "변수 = 값",
            BlockKind.Distance => "distance()", BlockKind.IsDead => "is_dead()", BlockKind.EnemyTypeOf => "type", BlockKind.Hp => "hp",
            BlockKind.ForEach => "for ... in",
            BlockKind.Front => "front()", BlockKind.Top => "top()", BlockKind.Size => "size", BlockKind.And => "and 블록", BlockKind.Reflecting => "reflecting",
            BlockKind.Left => "left", BlockKind.Right => "right", BlockKind.Or => "or", BlockKind.WhileCondition => "while 조건",
            BlockKind.DictLiteral => "{ } 사전", BlockKind.Append => "append()", BlockKind.Pop => "pop(0)", BlockKind.Len => "len()",
            BlockKind.In => "in 블록", BlockKind.Not => "not 블록", BlockKind.Index => "[ ] 꺼내기", BlockKind.Role => "role",
            BlockKind.RobotRoleName => "Robot.종류", BlockKind.WeakPoint => "weak_point()", BlockKind.Def => "def 블록", BlockKind.Call => "함수 부르기",
            BlockKind.Shot or BlockKind.Attack => "shoot()", BlockKind.Wait => "wait()", BlockKind.Block => "block()", BlockKind.Boom => "boom()",
            _ => Call(kind) ?? kind.ToString().ToLowerInvariant(),
        };
        // Blocks that read as a fixed call or literal.
        static string Call(BlockKind kind)
        {
            switch (kind)
            {
                case BlockKind.PositionX: return "get_pos_x()";
                case BlockKind.PositionY: return "get_pos_y()";
                case BlockKind.MyAttackRange: return "my_attack_range()";
                case BlockKind.MyPos: return "get_my_pos()";
                case BlockKind.NearestEnemy: return "get_nearest_enemy()";
                case BlockKind.GetEnemies: return "get_enemies()";
                case BlockKind.GetRobots: return "get_robots()";
                case BlockKind.EmptyList: return "[]";
                case BlockKind.True: return "True";
                case BlockKind.False: return "False";
                case BlockKind.Slash: return "slash()";
                default: return null;
            }
        }

        /// <summary>Python text of an expression block without type checks, e.g. a condition not yet connected to the program
        /// (an empty slot is left empty).</summary>
        public static string ExpressionText(CodeBlock block) => PrintExpression(block, "");

        static string Expression(CodeBlock block, IReadOnlyDictionary<string, ValueType> variables)
        {
            if (HasEnemyArgument(block.Kind))
                Require(block.Arguments[0], variables, ValueType.Enemy, "공격 대상에는 Enemy 객체가 필요합니다.");
            else switch (block.Kind)
            {
                case BlockKind.Number: return NormalizeNumber(block.Value);
                case BlockKind.Variable:
                    TypeOf(block, variables);
                    return NormalizeIdentifier(block.Value);
                case BlockKind.PositionX: case BlockKind.PositionY: case BlockKind.MyAttackRange: case BlockKind.MyPos: case BlockKind.NearestEnemy:
                case BlockKind.GetEnemies: case BlockKind.True: case BlockKind.False: case BlockKind.Slash:
                case BlockKind.GetRobots:
                    break;
                case BlockKind.DictLiteral:
                    for (int i = 0; i + 1 < block.Arguments.Count; i += 2)
                    {
                        if (block.Arguments[i] == null && block.Arguments[i + 1] == null) continue;
                        if (block.Arguments[i] == null || block.Arguments[i + 1] == null) throw new FormatException("{ } 사전: 키와 값을 짝으로 채워 주세요. 예: {Enemy.Healer: 0}");
                        Require(block.Arguments[i], variables, ValueType.EnemyType | ValueType.RobotRole | ValueType.Integer, "{ } 사전의 키는 Enemy.Healer 같은 종류나 정수예요.");
                        Require(block.Arguments[i + 1], variables, Numeric, "{ } 사전의 값은 숫자예요. 예: {Enemy.Healer: 0}");
                    }
                    break;
                case BlockKind.In:
                    if (block.Value != "in" && block.Value != "not in") throw new FormatException("in 블록은 in 또는 not in이에요.");
                    Require(block.Arguments[1], variables, Lists | ValueType.Dict, block.Value + "의 오른쪽에는 get_enemies() 같은 리스트나 사전을 넣어 주세요. 예: e in get_enemies()");
                    break;
                case BlockKind.Not: case BlockKind.And: case BlockKind.Or: // their slots take only logic blocks (ValidateTree)
                    break;
                case BlockKind.Index:
                    Require(block.Arguments[0], variables, ValueType.Dict | Lists, "[ ]로는 사전의 값(priority[e.type])이나 리스트의 칸(targets[0])을 꺼내요.");
                    if ((TypeOf(block.Arguments[0], variables) & ValueType.Dict) != 0)
                        Require(block.Arguments[1], variables, ValueType.EnemyType | ValueType.RobotRole | ValueType.Integer, "사전의 키는 Enemy.Healer 같은 종류나 정수예요. 예: priority[e.type]");
                    else Require(block.Arguments[1], variables, ValueType.Integer, "리스트의 칸 번호는 정수예요. 예: targets[0]");
                    break;
                case BlockKind.Role:
                    Require(block.Arguments[0], variables, ValueType.Robot, "role은 로봇에서만 읽을 수 있어요. 예: for r in get_robots(): r.role");
                    break;
                case BlockKind.RobotRoleName:
                    if (!RobotRoles.Contains(block.Value)) throw new FormatException("로봇 종류는 " + string.Join(", ", RobotRoles.Select(t => "Robot." + t)) + " 중 하나입니다.");
                    break;
                case BlockKind.WeakPoint:
                    Require(block.Arguments[0], variables, ValueType.Enemy, "weak_point()는 Enemy 객체에서만 쓸 수 있어요. 예: e.weak_point()");
                    break;
                case BlockKind.Wait:
                    Require(block.Arguments[0], variables, Numeric, "wait에는 초 단위의 숫자가 필요합니다.");
                    break;
                case BlockKind.Distance:
                    Require(block.Arguments[0], variables, ValueType.Enemy, "distance의 대상은 Enemy 객체여야 합니다.");
                    Require(block.Arguments[1], variables, ValueType.Vector2, "distance에는 위치(Vector2)가 필요합니다. 예: enemy.distance(get_my_pos())");
                    break;
                case BlockKind.Hp:
                    Require(block.Arguments[0], variables, ValueType.Enemy, "hp는 Enemy 객체에서만 읽을 수 있습니다. 예: enemy.hp");
                    break;
                case BlockKind.Front: case BlockKind.Top: case BlockKind.Size: case BlockKind.Left: case BlockKind.Right:
                    Require(block.Arguments[0], variables, ValueType.Enemy, Label(block.Kind) + "는 Enemy 객체에서만 쓸 수 있습니다. 예: e" + Member(block.Kind));
                    break;
                case BlockKind.EnemyTypeOf:
                    Require(block.Arguments[0], variables, ValueType.Enemy, "type은 Enemy 객체에서만 읽을 수 있습니다. 예: enemy.type");
                    break;
                case BlockKind.Reflecting:
                    Require(block.Arguments[0], variables, ValueType.Enemy, "reflecting은 Enemy 객체에서만 읽을 수 있습니다. 예: e.reflecting");
                    break;
                case BlockKind.EnemyTypeName:
                    if (!EnemyTypes.Contains(block.Value)) throw new FormatException("적 종류는 " + string.Join(", ", EnemyTypes.Select(t => "Enemy." + t)) + " 중 하나입니다.");
                    break;
                case BlockKind.IsDead:
                    // A name not assigned yet reads as no enemy, which is dead: `while True: if enemy.is_dead(): enemy = ...`
                    // picks its first target on the first turn.
                    // ponytail: real Python would raise NameError there; the game's Python treats it as None.
                    var receiver = block.Arguments[0];
                    if (receiver.Kind == BlockKind.Variable && !variables.ContainsKey(NormalizeIdentifier(receiver.Value)))
                        return NormalizeIdentifier(receiver.Value) + ".is_dead()";
                    Require(receiver, variables, ValueType.Enemy, "is_dead()는 Enemy 객체에서만 쓸 수 있습니다. 예: enemy.is_dead()");
                    break;
                case BlockKind.Arithmetic:
                    if (!Operators.Contains(block.Value)) throw new FormatException("지원하지 않는 계산 기호입니다.");
                    Require(block.Arguments[0], variables, Numeric, "계산에는 숫자가 필요합니다.");
                    Require(block.Arguments[1], variables, Numeric, "계산에는 숫자가 필요합니다.");
                    break;
                case BlockKind.Comparison:
                    if (!Comparisons.Contains(block.Value)) throw new FormatException("지원하지 않는 비교 연산자입니다.");
                    // An enemy's kind is compared only with a kind: `enemy.type != 3` says nothing in the game.
                    bool kind(int i) => (TypeOf(block.Arguments[i], variables) & ValueType.EnemyType) != 0;
                    if (kind(0) != kind(1)) throw new FormatException("적 종류는 Enemy.Tank 같은 종류와 비교해야 합니다. 예: enemy.type != Enemy.Tank");
                    bool role(int i) => (TypeOf(block.Arguments[i], variables) & ValueType.RobotRole) != 0;
                    if (role(0) != role(1)) throw new FormatException("로봇 종류는 Robot.Melee 같은 종류와 비교해야 합니다. 예: r.role == Robot.Tank");
                    if (block.Value != "==" && block.Value != "!=") // equality works on any values; order needs numbers
                    {
                        Require(block.Arguments[0], variables, Numeric, "대소 비교에는 숫자가 필요합니다.");
                        Require(block.Arguments[1], variables, Numeric, "대소 비교에는 숫자가 필요합니다.");
                    }
                    break;
                default: throw new FormatException("이 블록은 식으로 사용할 수 없습니다.");
            }
            return Write(block, i => Expression(block.Arguments[i], variables));
        }

        // ---- Blocks as Python text: one writer for Compile (checked, names and numbers normalized), the Python tab (Print, ___ in
        // an empty slot) and the loose-condition and code-chip text (ExpressionText, an empty slot left empty) ----

        // The line of an if, elif, else, loop, break, continue or `name = value`, without its body (text(i): the block in
        // slot i as text); null for any other block, which is its expression (Write).
        static string Header(CodeBlock block, string name, Func<int, string> text) => block.Kind switch
        {
            BlockKind.If or BlockKind.Elif => block.Kind.ToString().ToLowerInvariant() + " " + text(0) + ":",
            BlockKind.Else => "else:",
            BlockKind.While => "while True:",
            BlockKind.WhileCondition => "while " + text(0) + ":",
            BlockKind.For => "for i in range(" + text(0) + "):",
            BlockKind.ForEach => "for " + name + " in " + text(0) + ":",
            BlockKind.Break or BlockKind.Continue => block.Kind.ToString().ToLowerInvariant(),
            BlockKind.DeclareVariable => name + " = " + text(0),
            BlockKind.Def => "def " + name + "():",
            BlockKind.Call => name + "()",
            _ => null,
        };
        // An expression block other than a number or a name. A slot's text is bracketed where Python would read it as another
        // tree (PythonTreeParser reads it back the same): a calculation inside a calculation, an `or` inside `and`, `and` or
        // `or` inside `not`, a right-hand `and`/`or` of its own kind, an operator before a member's dot.
        static string Write(CodeBlock block, Func<int, string> text)
        {
            var arguments = block.Arguments ?? new List<CodeBlock>();
            string Side(int i, int binds) => i < arguments.Count && arguments[i] is CodeBlock inner && Binding(inner) < binds ? "(" + text(i) + ")" : text(i);
            if (block.Kind == BlockKind.Block && arguments.Count == 1 && arguments[0]?.Kind == BlockKind.NearestEnemy) return "block()";
            if (HasEnemyArgument(block.Kind)) return Method(block.Kind) + "(" + text(0) + ")";
            switch (block.Kind)
            {
                case BlockKind.Wait: return "wait(" + text(0) + ")";
                case BlockKind.Len: return "len(" + text(0) + ")";
                case BlockKind.Distance: return Side(0, Atom) + ".distance(" + text(1) + ")";
                case BlockKind.Hp: return Side(0, Atom) + ".hp";
                case BlockKind.IsDead: return Side(0, Atom) + ".is_dead()";
                case BlockKind.EnemyTypeOf: return Side(0, Atom) + ".type";
                case BlockKind.Reflecting: return Side(0, Atom) + ".reflecting";
                case BlockKind.Front: case BlockKind.Top: case BlockKind.Size: case BlockKind.Left: case BlockKind.Right:
                case BlockKind.Pop: case BlockKind.Role: case BlockKind.WeakPoint: return Side(0, Atom) + Member(block.Kind);
                case BlockKind.Append: return Side(0, Atom) + ".append(" + text(1) + ")";
                case BlockKind.Index: return Side(0, Atom) + "[" + text(1) + "]";
                case BlockKind.EnemyTypeName: return "Enemy." + block.Value;
                case BlockKind.RobotRoleName: return "Robot." + block.Value;
                case BlockKind.Arithmetic: return Side(0, Atom) + " " + block.Value + " " + Side(1, Atom);
                case BlockKind.Comparison: case BlockKind.In: return Side(0, 5) + " " + block.Value + " " + Side(1, 5);
                case BlockKind.Not: return "not " + Side(0, 3);
                case BlockKind.And: return Side(0, 2) + " and " + Side(1, 3);
                case BlockKind.Or: return Side(0, 1) + " or " + Side(1, 2);
                case BlockKind.DictLiteral: // a pair left empty is left out
                    return "{" + string.Join(", ", Enumerable.Range(0, arguments.Count / 2).Where(i => arguments[2 * i] != null || arguments[2 * i + 1] != null)
                        .Select(i => text(2 * i) + ": " + text(2 * i + 1))) + "}";
                default: return Call(block.Kind) ?? Label(block.Kind);
            }
        }
        // How tightly a block's text holds together: or 1, and 2, not 3, a comparison or in 4, + - 5, * / 6, anything else Atom.
        const int Atom = 7;
        static int Binding(CodeBlock block) => block.Kind switch
        {
            BlockKind.Or => 1, BlockKind.And => 2, BlockKind.Not => 3, BlockKind.Comparison or BlockKind.In => 4,
            BlockKind.Arithmetic => block.Value == "*" || block.Value == "/" ? 6 : 5,
            _ => Atom,
        };

        // The Python tab's text: the tree printed without checks, so a draft with errors still reads. An empty slot is ___,
        // an empty if/while body pass (PythonTreeParser reads both back). lines: each line block's line number, from 1.
        public const string Hole = "___";
        public static string Print(IReadOnlyList<CodeBlock> blocks, IDictionary<CodeBlock, int> lines = null)
        {
            var source = new StringBuilder();
            PrintSuite(blocks ?? Array.Empty<CodeBlock>(), source, 0, lines);
            return source.ToString();
        }
        // The Python tab's whole text: the robot's own function, then each def card's under a blank line (PythonTreeParser.Parse
        // reads it back). An empty own function is one indent, ready to type in.
        public static string PrintProgram(string name, IReadOnlyList<CodeBlock> blocks, IDictionary<CodeBlock, int> lines = null)
        {
            var source = new StringBuilder("def ").Append(name).Append("():\n");
            var own = blocks.Where(b => b != null && b.Kind != BlockKind.Def).ToList();
            if (own.Count == 0) source.Append("    "); else PrintSuite(own, source, 1, lines);
            foreach (var def in blocks.Where(b => b != null && b.Kind == BlockKind.Def))
            {
                source.Append(source[source.Length - 1] == '\n' ? "\n" : "\n\n");
                PrintSuite(new[] { def }, source, 0, lines);
            }
            return source.ToString();
        }
        // The library's Python tab (and the wave table's cell): its def cards one under another, no header of its own
        // (PythonTreeParser.ParseLibrary reads it back).
        public static string PrintLibrary(IReadOnlyList<CodeBlock> blocks, IDictionary<CodeBlock, int> lines = null)
        {
            var source = new StringBuilder();
            foreach (var block in (blocks ?? Array.Empty<CodeBlock>()).Where(b => b != null))
            {
                if (source.Length > 0) source.Append(source[source.Length - 1] == '\n' ? "\n" : "\n\n");
                PrintSuite(new[] { block }, source, 0, lines);
            }
            return source.ToString();
        }
        static void PrintSuite(IReadOnlyList<CodeBlock> blocks, StringBuilder source, int depth, IDictionary<CodeBlock, int> lines)
        {
            if (blocks.Count == 0 && depth > 0) Append(source, depth, "pass");
            foreach (var block in blocks.Where(b => b != null))
            {
                if (lines != null) lines[block] = source.ToString().Count(c => c == '\n') + 1;
                // Keep an unfinished def name in the Python editor so its syntax error can point to the original text.
                Append(source, depth, block.Kind == BlockKind.Def ? Header(block, block.Value, null) : PrintLine(block));
                if (HasBody(block.Kind) && block.Body != null) PrintSuite(block.Body, source, depth + 1, lines);
            }
        }
        /// <summary>One line of code as the Python tab writes it: a statement's own line (an if's or a loop's without its body)
        /// or an expression; hole stands in an empty slot.</summary>
        public static string PrintLine(CodeBlock block, string hole = Hole) =>
            block == null ? hole : Header(block, Named(block, hole), i => PrintSlot(block, i, hole)) ?? PrintExpression(block, hole);
        /// <summary>A statement's line with slot(i) standing in slot i (the code chips put marks there and colour the line's own
        /// words round them).</summary>
        public static string PrintLine(CodeBlock block, Func<int, string> slot) => Header(block, Named(block, Hole), slot) ?? Write(block, slot);
        static string Named(CodeBlock block, string hole) => block.Kind is BlockKind.ForEach or BlockKind.DeclareVariable or BlockKind.Def or BlockKind.Call ? PrintName(block.Value, hole) : null;
        public static string PrintExpression(CodeBlock block, string hole = Hole)
        {
            if (block == null) return hole;
            switch (block.Kind)
            {
                case BlockKind.Number: return Number.IsMatch(block.Value ?? "") ? block.Value : hole;
                case BlockKind.Variable: return PrintName(block.Value, hole);
                default: return Write(block, i => PrintSlot(block, i, hole));
            }
        }
        static string PrintSlot(CodeBlock block, int index, string hole) =>
            block.Arguments != null && index < block.Arguments.Count ? PrintExpression(block.Arguments[index], hole) : hole;
        static string PrintName(string name, string hole)
        {
            try { NormalizeIdentifier(name); return name; }
            catch (FormatException) { return hole; }
        }

        // The 자연어 tab's words for a block (Entry's way of saying it): {name} is a slot or field, in the block's own order.
        // Null: the block reads the same in both tabs.
        public static string Natural(BlockKind kind) => kind switch
        {
            BlockKind.If => "만약 {조건} 이라면", BlockKind.Elif => "아니고 만약 {조건} 이라면", BlockKind.Else => "아니면",
            BlockKind.While => "계속 반복하기", BlockKind.For => "{n} 번 반복하기",
            BlockKind.Break => "반복 멈추기", BlockKind.Continue => "다음 반복으로 넘어가기",
            BlockKind.DeclareVariable => "{이름} 을(를) {값} (으)로 정하기",
            BlockKind.Wait => "{초} 초 기다리기", BlockKind.Shot or BlockKind.Attack => "{적} 에게 쏘기",
            BlockKind.Block => "{적} 막기", BlockKind.Boom => "{적} 에 폭탄 던지기",
            BlockKind.Slash => "베기",
            BlockKind.NearestEnemy => "가장 가까운 적", BlockKind.PositionX => "내 x 위치", BlockKind.PositionY => "내 y 위치",
            BlockKind.MyPos => "내 위치", BlockKind.MyAttackRange => "내 공격 범위",
            BlockKind.True => "참", BlockKind.False => "거짓", BlockKind.EnemyTypeName => "{종류}",
            BlockKind.Distance => "{적} 와(과) {위치} 사이 거리", BlockKind.Hp => "{적} 의 체력",
            BlockKind.IsDead => "{적} 이(가) 쓰러졌는가?", BlockKind.EnemyTypeOf => "{적} 의 종류",
            // The members stages 2-4 add (CommandBlockView.MemberKinds): the 자연어 tab's member picker shows these words.
            BlockKind.Front => "{적} 의 맨 앞 마디", BlockKind.Top => "{적} 의 맨 위 층", BlockKind.Size => "{적} 의 마디 수",
            BlockKind.Reflecting => "{적} 이(가) 반사 중인가?", BlockKind.Left => "{적} 의 왼쪽 가지", BlockKind.Right => "{적} 의 오른쪽 가지",
            BlockKind.WeakPoint => "{적} 의 약점", BlockKind.Role => "{로봇} 의 종류", BlockKind.Pop => "{리스트} 의 맨 앞 꺼내기",
            BlockKind.Def => "함수 {이름}():", BlockKind.Call => "{이름} 함수 부르기",
            _ => null,
        };
        // The words with each slot as 〔slot〕, for the completion list and hints.
        public static string NaturalText(BlockKind kind) => Natural(kind) is string text ? Regex.Replace(text, @"\{([^}]*)\}", "〔$1〕") : null;
        public static readonly string[] NaturalComparisons = { "=", "≠", "<", ">", "≤", "≥" };
        // EnemyTypes in words, one for one (the 자연어 picker and the completion list index both arrays alike).
        public static readonly string[] NaturalEnemyTypes = { "일반 적", "빠른 적", "탱커", "힐러", "큐 지네", "스택 지네", "반사병", "군단 트리" };

        public static readonly string[] Comparisons = { "==", "!=", "<", ">", "<=", ">=" };
        public static readonly string[] Operators = { "+", "-", "*", "/" };
        // The game's enemy kinds (Defense.EnemyType) as the Python names after `Enemy.`; values map by name (the retired Shielder,
        // EnemyType 4, is left out since 2026-12-04).
        public static readonly string[] EnemyTypes = { "Normal", "Fast", "Tank", "Healer", "Queue", "Stack", "Reflector", "Tree" };
        // The robots (Defense.RobotRole's names; values map by name, not by index here) as the Python names after `Robot.`, and
        // the in block's two choices.
        public static readonly string[] RobotRoles = { "Melee", "Ranged", "Tank" };
        public static readonly string[] Membership = { "in", "not in" };
        static string Member(BlockKind kind) => kind == BlockKind.Front ? ".front()" : kind == BlockKind.Top ? ".top()" : kind == BlockKind.Left ? ".left" : kind == BlockKind.Right ? ".right" :
            kind == BlockKind.Pop ? ".pop(0)" : kind == BlockKind.Role ? ".role" : kind == BlockKind.WeakPoint ? ".weak_point()" : ".size";
        // The Python name of an action that takes an enemy: shoot(enemy), block(enemy) ...
        internal static string Method(BlockKind kind) => kind == BlockKind.Shot || kind == BlockKind.Attack ? "shoot" : kind.ToString().ToLowerInvariant();
        static readonly Regex Number = new Regex(@"\A[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)\z");

        public static string NormalizeNumber(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOfAny(new[] { 'e', 'E', 'f', 'F' }) >= 0)
                throw new FormatException("수치를 입력해 주세요. 소수점(.)이 있으면 float, 없으면 int입니다.");
            if (!Number.IsMatch(text)) throw new FormatException("올바른 숫자를 입력해 주세요.");
            // Keep arbitrary-length input as text; parsing as float would lose precision or impose a range.
            string sign = text[0] == '-' ? "-" : "";
            string unsigned = text.TrimStart('+', '-');
            int end = unsigned.IndexOf('.');
            if (end < 0) end = unsigned.Length;
            string integer = unsigned.Substring(0, end).TrimStart('0');
            return sign + (integer.Length == 0 ? "0" : integer) + unsigned.Substring(end);
        }

        public static string NormalizeIdentifier(string name) => NormalizeIdentifier(name, false, null);
        internal static string NormalizeFunctionName(string name, CodeBlock statement = null) => NormalizeIdentifier(name, true, statement);

        static string NormalizeIdentifier(string name, bool function, CodeBlock statement)
        {
            try { name = (name ?? "").Normalize(NormalizationForm.FormKC); }
            catch (ArgumentException)
            {
                if (function) throw new InvalidFunctionNameError("함수 이름에 읽을 수 없는 문자가 있어요. 예: robot_1", statement);
                throw new FormatException("유효하지 않은 Python 변수명입니다.");
            }
            if (function)
            {
                if (name.Length == 0) throw new InvalidFunctionNameError("함수 이름을 써야 해요. 예: robot_1", statement);
                if (Keywords.Contains(name)) throw new InvalidFunctionNameError($"'{name}'는 파이썬 예약어라 함수 이름으로 쓸 수 없어요. 예: robot_1", statement);
            }
            else if (name.Length == 0 || Keywords.Contains(name)) throw new FormatException("Python 예약어는 이름으로 사용할 수 없습니다.");
            for (int i = 0, position = 1; i < name.Length; position++)
            {
                int code = char.ConvertToUtf32(name, i);
                int width = code > 0xFFFF ? 2 : 1;
                var category = CharUnicodeInfo.GetUnicodeCategory(name, i);
                bool start = code == '_' || category == UnicodeCategory.UppercaseLetter || category == UnicodeCategory.LowercaseLetter ||
                    category == UnicodeCategory.TitlecaseLetter || category == UnicodeCategory.ModifierLetter ||
                    category == UnicodeCategory.OtherLetter || category == UnicodeCategory.LetterNumber ||
                    code == 0x1885 || code == 0x1886 || code == 0x2118 || code == 0x212E;
                bool continuation = start || category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark ||
                    category == UnicodeCategory.DecimalDigitNumber || category == UnicodeCategory.ConnectorPunctuation ||
                    code == 0xB7 || code == 0x387 || (code >= 0x1369 && code <= 0x1371) || code == 0x19DA;
                if (!(i == 0 ? start : continuation))
                {
                    if (!function) throw new FormatException("Python 변수명은 문자 또는 _로 시작하고 공백과 기호를 포함할 수 없습니다.");
                    string character = char.IsWhiteSpace(name, i) ? "공백" : char.IsControl(name, i) ? $"제어 문자(U+{code:X4})" : $"'{name.Substring(i, width)}'";
                    if (i == 0) throw new InvalidFunctionNameError($"함수 이름은 {character}로 시작할 수 없어요.", statement);
                    throw new InvalidFunctionNameError($"함수 이름 {position}번째 글자({character})는 쓸 수 없어요. 글자, 숫자, 밑줄(_)을 써 주세요. 예: robot_1", statement);
                }
                i += width;
            }
            return name;
        }

        static void Append(StringBuilder source, int depth, string text) => source.Append(' ', depth * 4).Append(text).Append('\n');
    }
}
