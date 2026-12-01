import io, sys
root = sys.argv[1] + '/Assets/!_Project/'
def patch(rel, pairs):
    path = root + rel
    raw = io.open(path, encoding='utf-8', newline='').read()
    crlf = '\r\n' in raw
    s = raw.replace('\r\n', '\n')
    for old, new in pairs:
        assert old in s, (rel, old[:70])
        s = s.replace(old, new)
    io.open(path, 'w', encoding='utf-8', newline='').write(s.replace('\n', '\r\n') if crlf else s)

patch('Scripts/Defense/Tutorial/TutorialSignals.cs', [
('''        public const string Goal = "Battle.Goal";''',
 '''        public const string Goal = "Battle.Goal";
        // The team board's 편집 button (DefenseTeamBoardView registers it while the board shows): 4-5 and 4-7 open the board with it.
        public const string TeamBoard = "Battle.TeamBoard";'''),
('''key == Route || key == Floor || key == Goal ||''', '''key == Route || key == Floor || key == Goal || key == TeamBoard ||'''),
])
patch('Scripts/Defense/Tutorial/TutorialSequence.cs', [
('''        public bool prepareBaselineExample;''',
 '''        [Tooltip("단계 진입 시 유틸 로봇을 길 옆에 세웁니다(4-5). 이미 서 있으면 그대로 두고, 자리가 꽉 찼으면 가장 나중에 세운 근접 로봇을 재고로 돌려 자리를 만듭니다.")] public bool placeUtility;
        public bool prepareBaselineExample;'''),
('''[Tooltip("단계 진입 시 이 웨이브의 준비 코드를 넣습니다(2-5, 2-6, 2-8). 비우면 넣지 않습니다.")]''', '''[Tooltip("단계 진입 시 이 수업의 준비 코드를 넣습니다(DefenseCodeEditor.ExampleCode의 id: 2-5, 3-1, 4-5s …). 비우면 넣지 않습니다.")]'''),
])
patch('Scripts/Defense/Tutorial/TutorialDirector.cs', [
('''            if (step.placeWarrior) battle.PlaceLessonRobot(RobotRole.Melee, step.robotIndex < 0);''',
 '''            if (step.placeWarrior) battle.PlaceLessonRobot(RobotRole.Melee, step.robotIndex < 0);
            if (step.placeUtility) battle.PlaceLessonRobot(RobotRole.Utility);'''),
])
patch('Scripts/Defense/DefenseBattle.cs', [
('''            if (index < 0 || sim == null || !sim.CanEdit || !another && sim.Robots.Any(r => r.Spec.role == role) || sim.DeploymentError(role) != null) return;''',
 '''            if (index < 0 || sim == null || !sim.CanEdit || !another && sim.Robots.Any(r => r.Spec.role == role)) return;
            // 4-5 needs the utility robot: with the field full and the robot still in stock, the newest warrior (else the
            // newest robot) goes back to the stock to make room.
            if (role == RobotRole.Utility && sim.RobotAvailable(role) > 0 && sim.Robots.Count >= sim.Setup.RobotLimit)
            {
                var spare = sim.Robots.Where(r => r.Spec.role == RobotRole.Melee).OrderBy(r => r.Id).LastOrDefault() ?? sim.Robots.OrderBy(r => r.Id).Last();
                codeEditor.Close(false); if (selected == spare.Id) { selected = 0; rangeRing.Hide(); }
                sim.RemoveRobot(spare.Id); SyncViews(0);
            }
            if (sim.DeploymentError(role) != null) return;'''),
('''        // The prototype is built up to Stage 4 (4-3, 팀 플레이): winning it ends the play-through with a notice.''',
 '''        // The prototype is built up to Stage 4 (4-10, 자료구조): winning it ends the play-through with a notice.'''),
])
patch('Scripts/Defense/DefenseTeamBoardView.cs', [
('''        // The board shows from the stage that hands out its blocks (4), or once anything is on it.
        bool Shown => Sim != null && (battle.Stage >= 4 || !Sim.Board.IsEmpty) &&''',
 '''        // The board shows once its blocks are handed out ([] with 4-4's clear, for 4-5's lesson), or once anything is on it.
        bool Shown => Sim != null && (Sim.Setup.PlayerFlow && Sim.Owned(BlockKind.EmptyList) + Sim.Owned(BlockKind.DictLiteral) > 0 || Sim.Options.unlockAll || !Sim.Board.IsEmpty) &&'''),
('''        void Awake() { if (edit) edit.onClick.AddListener(() => { if (Sim != null && Sim.CanEdit) battle.CodeEditor.OpenBoard(); }); }''',
 '''        void Awake()
        {
            if (edit) edit.onClick.AddListener(() =>
            {
                if (Sim == null || !Sim.CanEdit || !battle.TutorialAllows(TutorialKeys.TeamBoard)) return;
                battle.CodeEditor.OpenBoard();
                if (battle.CodeEditor.EditingBoard) battle.ReportTutorialAction(TutorialKeys.TeamBoard, TutorialSignals.TargetClicked, TutorialSignals.EditorOpened);
            });
        }'''),
('''            edit.interactable = Sim.CanEdit;''',
 '''            edit.interactable = Sim.CanEdit;
            if (battle.Tutorial) battle.Tutorial.RegisterUITarget(TutorialKeys.TeamBoard, (RectTransform)edit.transform);'''),
])
patch('Scripts/Defense/DefenseCodeEditor.cs', [
('''                case "3-5": return "";
                default: return null;
            }
        }
        public void PrepareExample(string id)
        {
            if (!IsOpen || !HasCurrentSession) return;
            string code = ExampleCode(id);
            if (code == null) { Debug.LogWarning("준비 코드가 없는 수업: " + id); return; }
            LoadLesson(PythonTreeParser.Parse(code).ToArray(), id + " 준비 코드");
        }''',
 '''                case "3-5": return "";
                // Stage 4 (the answers themselves are the lesson runner's too: Editor/Defense/LessonCodes.cs, kept in step by
                // Tests/Defense). 4-1: 2-1's three lines; 4-3: 4-1's answer; 4-5s, 4-5r, 4-7r: the scout's and the shooters'
                // code with the line or condition the player builds left out (ExampleHole); 4-5, 4-7, 4-7b, 4-9b: the whole
                // answer, put in once the player has built its new piece; 4-9: three lines with the enemy named node.
                case "4-1": return Find + "    shoot(enemy)\\n";
                case "4-3": return Find + "    shoot(enemy.front())\\n";
                case "4-5s": return "while True:\\n    for enemy in get_enemies():\\n        if enemy.type == Enemy.Healer:\\n            if enemy not in jobs:\\n                jobs.append(enemy)\\n    enemy = get_nearest_enemy()\\n    slow(enemy)\\n";
                case "4-5r": case "4-5": return "while True:\\n    if len(jobs) > 0:\\n        target = jobs.pop(0)\\n        while not target.is_dead():\\n            shoot(target)\\n    else:\\n        enemy = get_nearest_enemy()\\n        shoot(enemy)\\n";
                case "4-7b": return "jobs = []\\npriority = {Enemy.Healer: 0, Enemy.Shielder: 1, Enemy.Normal: 2}\\n";
                case "4-7r": case "4-7": return "while True:\\n    target = get_nearest_enemy()\\n    for enemy in get_enemies():\\n        if priority[enemy.type] < priority[target.type]:\\n            target = enemy\\n    shoot(target)\\n";
                case "4-9": return "while True:\\n    node = get_nearest_enemy()\\n    shoot(node)\\n";
                case "4-9b": return "while True:\\n    node = get_nearest_enemy()\\n    while node.left or node.right:\\n        if node.left:\\n            node = node.left\\n        else:\\n            node = node.right\\n    shoot(node)\\n";
                default: return null;
            }
        }
        // What the player builds in an example, left out of it: the lines of a body ("1/1/1/1" is the innermost if's) or a
        // line's condition ("?1/2/1").
        static string ExampleHole(string id) => id == "4-5s" ? "1/1/1/1" : id == "4-5r" ? "1/1" : id == "4-7r" ? "?1/2/1" : null;
        public static CodeBlock[] ExampleBlocks(string id)
        {
            string code = ExampleCode(id);
            if (code == null) return null;
            var blocks = PythonTreeParser.Parse(code).ToArray();
            string hole = ExampleHole(id);
            if (hole == null) return blocks;
            CodeBlock line = null; IList<CodeBlock> lines = blocks;
            foreach (int number in hole.TrimStart('?').Split('/').Select(int.Parse)) { line = lines[number - 1]; lines = line.Body; }
            if (hole[0] == '?') line.Arguments.Clear(); else line.Body.Clear();
            return blocks;
        }
        public void PrepareExample(string id)
        {
            if (!IsOpen || !HasCurrentSession) return;
            var code = ExampleBlocks(id);
            if (code == null) { Debug.LogWarning("준비 코드가 없는 수업: " + id); return; }
            LoadLesson(code, id + " 준비 코드");
        }'''),
])
patch('Scripts/Defense/UI/PrototypeEndView.cs', [('''its last wave (4-3)''', '''its last wave (4-10)''')])
print('ok')
