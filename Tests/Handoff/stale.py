import io, sys
root = sys.argv[1] + '/'
def patch(rel, pairs):
    path = root + rel
    raw = io.open(path, encoding='utf-8', newline='').read()
    crlf = '\r\n' in raw
    s = raw.replace('\r\n', '\n')
    for old, new in pairs:
        assert old in s, (rel, old[:70])
        s = s.replace(old, new)
    io.open(path, 'w', encoding='utf-8', newline='').write(s.replace('\n', '\r\n') if crlf else s)

patch('Assets/!_Project/Scripts/BlockCoding/PythonTreeCompiler.cs', [
('''                        // `if enemy.is_dead(): break` (or re-assign) watches the target: that loop is not stale.
                        .Except(All(loop.Body).Where(b => b.Kind == BlockKind.IsDead && b.Arguments.FirstOrDefault()?.Kind == BlockKind.Variable).Select(b => b.Arguments[0].Value));
                    if (Breaks(loop.Body)) stale = stale.Except(repicked);''',
 '''                        // `if enemy.is_dead(): break` (or re-assign) watches the target: that loop is not stale. So does a loop
                        // whose own condition asks (`while not enemy.is_dead():`, 2-5's answer since 2026-12-01).
                        .Except(All(loop.Body.Concat(loop.Kind == BlockKind.WhileCondition ? loop.Arguments : Enumerable.Empty<CodeBlock>()))
                            .Where(b => b.Kind == BlockKind.IsDead && b.Arguments.FirstOrDefault()?.Kind == BlockKind.Variable).Select(b => b.Arguments[0].Value));
                    // A loop that ends (a break, or a condition that turns false) hands back to the loop that picks again.
                    if (Breaks(loop.Body) || loop.Kind == BlockKind.WhileCondition) stale = stale.Except(repicked);'''),
])
patch('Tests/Defense/RangedFocusCheck.cs', [
('''        Assert(PythonTreeCompiler.HasStaleEnemyLoop(PythonTreeParser.Parse("while True:\\n    enemy = get_nearest_enemy()\\n    while True:\\n        shoot(enemy)")),
            "2-6's example (an inner loop that never leaves its enemy) is still warned");''',
 '''        Assert(PythonTreeCompiler.HasStaleEnemyLoop(PythonTreeParser.Parse("while True:\\n    enemy = get_nearest_enemy()\\n    while True:\\n        shoot(enemy)")),
            "2-6's example (an inner loop that never leaves its enemy) is still warned");
        // 2-5's answer since 2026-12-01: the inner loop's own condition watches the target (it was warned as stale: the check
        // looked for is_dead() in the loop's body only), and 3-1's and 3-3's answers built on it.
        foreach (var taught in new[] { CodingGame.Defense.Editor.LessonCodes.Code25, CodingGame.Defense.Editor.LessonCodes.Code31, CodingGame.Defense.Editor.LessonCodes.Code33 })
            Assert(!PythonTreeCompiler.HasStaleEnemyLoop(PythonTreeParser.Parse(taught)), "a taught answer is warned as aiming at a gone target:\\n" + taught);
        Assert(PythonTreeCompiler.HasStaleEnemyLoop(PythonTreeParser.Parse("enemy = get_nearest_enemy()\\nwhile my_hp() > 0:\\n    shoot(enemy)")),
            "a conditional loop that never looks at its target is still warned");'''),
])
print('ok')
