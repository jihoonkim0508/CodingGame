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

patch('Assets/!_Project/Editor/Defense/LessonCodes.cs', [
('''        // What the robots of a player who followed the lessons run at a wave''',
 '''        // Stage 4, data structures. 4-1: a queue centipede takes damage only at its front; 4-3: a stack centipede at its top;
        // 4-4 (free): an if for each kind.
        public const string Code41 = "while True:\\n    enemy = get_nearest_enemy()\\n    shoot(enemy.front())";
        public const string Code43 = "while True:\\n    enemy = get_nearest_enemy()\\n    shoot(enemy.top())";
        public const string Code44 = "while True:\\n    enemy = get_nearest_enemy()\\n    if enemy.type == Enemy.Queue:\\n        shoot(enemy.front())\\n    if enemy.type == Enemy.Stack:\\n        shoot(enemy.top())";
        // 4-5: the queue the player builds. The team board's list, the utility robot lining the healers up in it, the shooters
        // taking the first one out and shooting it until it falls (2-5's loop), else the nearest enemy as before.
        public const string Board45 = "jobs = []";
        public const string Scout45 = "while True:\\n    for enemy in get_enemies():\\n        if enemy.type == Enemy.Healer:\\n            if enemy not in jobs:\\n                jobs.append(enemy)\\n    enemy = get_nearest_enemy()\\n    slow(enemy)";
        public const string Code45 = "while True:\\n    if len(jobs) > 0:\\n        target = jobs.pop(0)\\n        while not target.is_dead():\\n            shoot(target)\\n    else:\\n        enemy = get_nearest_enemy()\\n        shoot(enemy)";
        // 4-7: a table of how urgent each kind is, and the search for the most urgent enemy on the road.
        public const string Board47 = "jobs = []\\npriority = {Enemy.Healer: 0, Enemy.Shielder: 1, Enemy.Normal: 2}";
        public const string Code47 = "while True:\\n    target = get_nearest_enemy()\\n    for enemy in get_enemies():\\n        if priority[enemy.type] < priority[target.type]:\\n            target = enemy\\n    shoot(target)";
        // 4-9: down the tree's branches to a leaf. 4-10 (free): weak_point() does 4-1's, 4-3's and 4-9's look-ups in one call.
        public const string Code49 = "while True:\\n    node = get_nearest_enemy()\\n    while node.left or node.right:\\n        if node.left:\\n            node = node.left\\n        else:\\n            node = node.right\\n    shoot(node)";
        public const string Code410 = "while True:\\n    for enemy in get_enemies():\\n        if enemy.reflecting:\\n            continue\\n        shoot(enemy.weak_point())";
        // 4-10's other gift, get_robots(): the utility robot slows the nearest enemy while a shooter is hurt (shown as a hint;
        // the runner keeps the utility robot on Scout45, which slows all the time).
        public const string Team410 = "while True:\\n    for robot in get_robots():\\n        if robot.role == Robot.Ranged:\\n            if robot.hp < 50:\\n                enemy = get_nearest_enemy()\\n                slow(enemy)";

        // What the robots of a player who followed the lessons run at a wave'''),
('''        public sealed class Plan { public string Ranged, Melee, Tank, Utility, Board; }''',
 '''        // Extra: code the wave's opening offers besides (a hint), counted for the unlocks but not run.
        public sealed class Plan { public string Ranged, Melee, Tank, Utility, Board, Extra; }'''),
('''            return null; // stage 4: phase 2
        }
        public static int Waves(int stage) => stage == 1 ? 5 : stage == 2 ? 7 : stage == 3 ? 7 : 0;''',
 '''            return new Plan {
                Ranged = wave < 3 ? Code41 : wave == 3 ? Code43 : wave == 4 ? Code44 : wave < 7 ? Code45 : wave < 9 ? Code47 : wave == 9 ? Code49 : Code410,
                Melee = Melee34, Tank = CodeBlock, Utility = wave < 5 ? CodeSlow : Scout45,
                Board = wave < 5 ? null : wave < 7 ? Board45 : Board47, Extra = wave == 10 ? Team410 : null };
        }
        public static int Waves(int stage) => stage == 1 ? 5 : stage == 2 ? 7 : stage == 3 ? 7 : 10;'''),
])
patch('Tests/Defense/GameDataCheck.cs', [
('''                foreach (var (role, code) in new[] { (RobotRole.Ranged, plan.Ranged), (RobotRole.Melee, plan.Melee), (RobotRole.Tank, plan.Tank), (RobotRole.Utility, plan.Utility) })
                {
                    if (code == null) continue;
                    Require(sim.RobotAvailable(role) > 0, $"{stage}-{wave}: no {role} robot in stock for its code");
                    foreach (var kind in DefenseProgression.Used(PythonTreeParser.Parse(code)))
                    { used.Add(kind); Require(sim.Available(kind) > 0, $"{stage}-{wave}: {role}'s code uses {DefenseProgression.Label(kind)}, which is still locked"); }
                }''',
 '''                // The board's names, shared by every robot's code; each code reads back as the Python it was written as.
                PythonTreeCompiler.Shared shared = null;
                if (plan.Board != null) Require(PythonTreeCompiler.CompileBoard(PythonTreeParser.Parse(plan.Board), out shared) == plan.Board + "\\n", $"{stage}-{wave}: the board's code does not read back");
                foreach (var (role, code) in new (RobotRole?, string)[] { (RobotRole.Ranged, plan.Ranged), (RobotRole.Melee, plan.Melee), (RobotRole.Tank, plan.Tank), (RobotRole.Utility, plan.Utility), (null, plan.Board), (RobotRole.Utility, plan.Extra) })
                {
                    if (code == null) continue;
                    if (role != null) Require(sim.RobotAvailable(role.Value) > 0, $"{stage}-{wave}: no {role} robot in stock for its code");
                    var blocks = PythonTreeParser.Parse(code);
                    if (role != null) Require(PythonTreeCompiler.Compile("robot", blocks, shared) == "def robot():\\n" + string.Concat(code.Split('\\n').Select(l => "    " + l + "\\n")), $"{stage}-{wave}: {role}'s code does not read back as written");
                    foreach (var kind in DefenseProgression.Used(blocks))
                    { used.Add(kind); Require(sim.Available(kind) > 0, $"{stage}-{wave}: {(role?.ToString() ?? "the board")}'s code uses {DefenseProgression.Label(kind)}, which is still locked"); }
                }'''),
])
patch('Assets/!_Project/Editor/Defense/BeginnerLessonChecks.cs', [
('''        static void RunStage(int stage)
        {''',
 '''        [MenuItem("Tools/Develop/Verify Stage 4 Lessons 4-1 to 4-10")]
        public static void RunStageFour() => RunStage(4);
        public static void RunStageFourNaive() { RunStage(4); SessionState.SetBool(Naive, true); }
        static void RunStage(int stage)
        {'''),
('''        public static void RecordStageThreeForCheck() { RunStageThree(); SessionState.SetBool(Record, true); }''',
 '''        public static void RecordStageThreeForCheck() { RunStageThree(); SessionState.SetBool(Record, true); }
        public static void RecordStageFourForCheck() { RunStageFour(); SessionState.SetBool(Record, true); }'''),
('''        static readonly string[] ShooterLessons = { "2-1", "2-5", "3-1", "3-3", "3-5" };''',
 '''        static readonly string[] ShooterLessons = { "2-1", "2-5", "3-1", "3-3", "3-5", "4-1", "4-3", "4-5", "4-7", "4-9" };'''),
('''                if (block.VariableName != "enemy" || !block.OptionRect.gameObject.activeSelf)
                { block.SetText("enemy."); return; }''',
 '''                // The name with its dot opens the picker (enemy. unless the step before named the block: jobs., node.).
                if (!block.OptionRect.gameObject.activeSelf)
                { block.SetText((string.IsNullOrEmpty(block.VariableName) || block.VariableName == "variable" ? "enemy" : block.VariableName) + "."); return; }'''),
('''            [nameof(BlockKind.Left)] = "left", [nameof(BlockKind.Right)] = "right", [nameof(BlockKind.WeakPoint)] = "weak_point()" };''',
 '''            [nameof(BlockKind.Left)] = "left", [nameof(BlockKind.Right)] = "right", [nameof(BlockKind.WeakPoint)] = "weak_point()", [nameof(BlockKind.Pop)] = "pop(0)" };'''),
('''            var robotButton = step.targetKeys.FirstOrDefault(k => k.StartsWith(TutorialKeys.RobotButtonPrefix, StringComparison.Ordinal));''',
 '''            // The team board's 편집 (4-5, 4-7): the button itself, as the player presses it.
            if (step.targetKeys.Contains(TutorialKeys.TeamBoard))
            {
                Require(director.EditorBridge.TryGetArea(TutorialKeys.TeamBoard, out _), "The team board's 편집 is not offered at " + key);
                Field<Button>(UnityEngine.Object.FindFirstObjectByType<DefenseTeamBoardView>(), "edit").onClick.Invoke();
                Require(editor.EditingBoard, "편집 did not open the team board at " + key);
                return;
            }
            var robotButton = step.targetKeys.FirstOrDefault(k => k.StartsWith(TutorialKeys.RobotButtonPrefix, StringComparison.Ordinal));'''),
('''            if (plan.Board != null) sim.ApplyBoard(PythonTreeParser.Parse(plan.Board));''',
 '''            // 4-5 and 4-7 leave the board and the utility robot's code as their lessons built them.
            if (!naive && (wave == "4-5" || wave == "4-7"))
                Require(sim.Board.Source.Trim() == plan.Board && (wave != "4-5" || TutorialWatcher.Matches(TutorialWatcher.Robot(sim, TutorialKeys.FirstOf(RobotRole.Utility))?.Program, plan.Utility)),
                    wave + "'s lesson did not leave the team board or the utility robot as taught: " + sim.Board.Source);
            if (plan.Board != null) sim.ApplyBoard(PythonTreeParser.Parse(plan.Board));'''),
])
print('ok')
