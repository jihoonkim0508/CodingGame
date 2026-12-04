using System;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;

namespace CodingGame.Defense
{
    // The player sees this as 라이브러리 (2026-12-04; the class keeps its name, so the script's GUID stays): the one place for
    // functions every robot calls. A def card here runs as the robot that called it (DefenseSimulation.Link); a robot's own def
    // cards are its own. It holds def cards only (the shared `name = value` lines left with the jobs lesson, 2026-12-04).
    public sealed class DefenseTeamBoard
    {
        public IReadOnlyList<CodeBlock> Blocks { get; private set; } = Array.Empty<CodeBlock>();
        public string Source { get; private set; } = "";
        public PythonTreeCompiler.Shared Shared { get; private set; }
        public bool IsEmpty => Blocks.Count == 0;
        // The library's def cards by name, which every robot's code calls.
        public readonly Dictionary<string, CodeBlock> Functions = new Dictionary<string, CodeBlock>();
        // Compiles first, so a library that does not compile leaves the last one as it was.
        internal void Apply(IReadOnlyList<CodeBlock> blocks)
        {
            PythonTreeCompiler.Shared shared = null;
            string source = blocks.Count == 0 ? "" : PythonTreeCompiler.CompileBoard(blocks, out shared);
            Shared = blocks.Count == 0 ? null : shared; Source = source;
            Blocks = blocks.Select(DefenseProgram.Clone).ToList();
            Functions.Clear(); foreach (var def in Blocks.Where(b => b.Kind == BlockKind.Def)) Functions[PythonTreeCompiler.NormalizeIdentifier(def.Value)] = def;
        }
        // The library as one text (the wave table's board cell, the Python tab): its def cards, read back by ParseLibrary.
        public static string Text(IReadOnlyList<CodeBlock> blocks) => PythonTreeCompiler.PrintLibrary(blocks);
        public static List<CodeBlock> Parse(string text) => PythonTreeParser.ParseLibrary(text);
    }
}
