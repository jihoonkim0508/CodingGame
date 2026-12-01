using System.Collections.Generic;

namespace CodingGame.BlockCoding
{
    /// <summary>에러: code that compiles and runs but will not work as meant, checked after a successful compile. It never stops
    /// the robot (오류 do).</summary>
    public static class CodeLint
    {
        public const string StaleEnemy = "반복 안에서 적을 다시 찾아 주세요. 반복 밖에서 정한 적이 쓰러지면 로봇이 멈춰요.";

        // Each warning with its line (statement block), in program order.
        public static List<(CodeBlock statement, string message)> Check(IReadOnlyList<CodeBlock> blocks)
        {
            var found = new List<(CodeBlock, string)>();
            if (blocks == null) return found;
            if (PythonTreeCompiler.StaleEnemyLoop(blocks) is CodeBlock loop) found.Add((loop, StaleEnemy));
            return found;
        }
    }
}
