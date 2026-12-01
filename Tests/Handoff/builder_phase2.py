import io, sys
path = sys.argv[1] + '/Assets/!_Project/Editor/Defense/TutorialSequenceBuilder.cs'
raw = io.open(path, encoding='utf-8', newline='').read()
s = raw.replace('\r\n', '\n')
def rep(old, new, count=1):
    global s
    assert old in s, old[:70]
    s = s.replace(old, new) if count == 0 else s.replace(old, new, count)
def between(start, end, new):
    global s
    a = s.index(start); b = s.index(end, a); s = s[:a] + new + s[b:]

rep('''            Code35 = LessonCodes.Code35, CodeBlock = LessonCodes.CodeBlock, CodeSlow = LessonCodes.CodeSlow;''',
    '''            Code35 = LessonCodes.Code35, CodeBlock = LessonCodes.CodeBlock, CodeSlow = LessonCodes.CodeSlow,
            Code41 = LessonCodes.Code41, Code43 = LessonCodes.Code43, Code44 = LessonCodes.Code44, Code45 = LessonCodes.Code45,
            Code47 = LessonCodes.Code47, Code49 = LessonCodes.Code49, Code410 = LessonCodes.Code410;''')
rep('''// is_dead() in a while condition, 2-7 boss; Stage 3 3-1 break, 3-3 continue and enemy.type, 3-5 for over get_enemies(), 3-7 boss.''',
    '''// is_dead() in a while condition, 2-7 boss; Stage 3 3-1 break, 3-3 continue and enemy.type, 3-5 for over get_enemies(), 3-7 boss;
// Stage 4 (data structures) 4-1 the queue centipede's front(), 4-3 the stack centipede's top(), 4-5 the team board's jobs list
// as a queue, 4-7 the priority dict, 4-9 the tree legion's left and right, 4-10 the last boss.''')
rep('''            public bool DistanceExample, BaselineExample, RestartPreview, PlaceShooter, PlaceWarrior;''',
    '''            public bool DistanceExample, BaselineExample, RestartPreview, PlaceShooter, PlaceWarrior, PlaceUtility;''')
rep('''placeShooter = s.PlaceShooter, placeWarrior = s.PlaceWarrior,''', '''placeShooter = s.PlaceShooter, placeWarrior = s.PlaceWarrior, placeUtility = s.PlaceUtility,''')
rep('''        static List<S> OnShooter(IEnumerable<S> steps)''', '''        static readonly int UtilityIndex = TutorialKeys.FirstOf(RobotRole.Utility);
        static readonly string Utility = TutorialKeys.Unit(UtilityIndex), Board = TutorialKeys.TeamBoard;
        // The robot's click and its 개발 (two script IDs), for the robot at index.
        static S[] Open(string click, string develop, string key, int index) => new[] {
            L(click, Click(key, s => { s.Pointer = key; s.Robot = index; })),
            L(develop, Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; s.Robot = index; })) };
        // A variable block put in the slot and given a name: jobs, priority, or `node.` up to the dot.
        static Action<S> Named(string path, string name) => EnemyIn(path, name);
        // A new line's name field (`enemy = value` renamed jobs, the for's e renamed enemy).
        static Action<S> Rename(string line, string name) => EditSignal(TutorialSignals.DraftValueMatches, line + "|" + name, "Editor.Code.Name." + line, "Editor.Code.Name." + line);
        // A block put at the end of a body (a click on the palette puts it there).
        static Action<S> Into(string line, BlockKind kind, string body) => With(EditSignal(TutorialSignals.CodeLinePlaced, line + ":" + kind, "Editor.Palette." + kind, "Editor.Palette." + kind, "Editor.Code.Body." + body),
            s => s.AutoSlot = "Editor.Code.Body." + body);
        // A block put in a value slot.
        static Action<S> Fill(string slot, BlockKind kind) => With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg." + slot + ":" + kind, "Editor.Palette." + kind, "Editor.Palette." + kind, "Editor.Code.Arg." + slot),
            s => s.AutoSlot = "Editor.Code.Arg." + slot);
        static List<S> OnShooter(IEnumerable<S> steps)''')
stage4 = r'''        // Stage 4's free waves: 4-2 (queue centipedes among plain enemies, 4-1's code as it is), 4-4 (both centipedes: an if
        // for each kind), 4-6 (more healers, every shooter on the jobs code), 4-8 (the dict's numbers), 4-10 the last boss
        // (weak_point() and get_robots() given).
        static List<S> FourTwo() => Free("4-2", Code41, 4);
        static List<S> FourFour() => Free("4-4", Code44, 4, 1);
        static List<S> FourSix() => Free("4-6", Code45, 4);
        static List<S> FourEight() => Free("4-8", Code47, 4);
        static List<S> FourTen() => Free("4-10", Code410, 4, 1);

        // 4-1 (new): the shooter back on 2-1's three lines; shoot(enemy) becomes shoot(enemy.front()), the queue's first.
        static List<S> FourOne() => OnShooter(new List<S> {
            L("4-1.A01", s => s.Cards = true), L("4-1.A02"), L("4-1.A02a", s => s.PlaceShooter = true) }
            .Concat(Open("4-1.A03", "4-1.A04", Shooter, ShooterIndex)).Concat(new[] {
            L("4-1.B01", With(Ed, s => s.Example = "4-1", Focus("Editor.Code.Line.1/2"))), L("4-1.B02", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("4-1.C01", Named("1/2.0", "enemy.")),
            L("4-1.C02", Member("1/2.0", nameof(BlockKind.Front))),
            L("4-1.C03", With(Ed, Focus("Editor.Code.Line.1/2"))),
        }).Concat(FreeBattle("4-1", Code41)));

        // 4-3 (new): 4-1's answer; the member picker turned from front() to top(), the stack's last.
        static List<S> FourThree() => OnShooter(new List<S> {
            L("4-3.A01", s => s.Cards = true), L("4-3.A02", s => s.PlaceShooter = true) }
            .Concat(Open("4-3.A03", "4-3.A04", Shooter, ShooterIndex)).Concat(new[] {
            L("4-3.B01", With(Ed, s => s.Example = "4-3", Focus("Editor.Code.Line.1/2"))), L("4-3.B02", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("4-3.C01", Member("1/2.0", nameof(BlockKind.Top))),
            L("4-3.C02", With(Ed, Focus("Editor.Code.Line.1/2"))),
        }).Concat(FreeBattle("4-3", Code43)));

        // 4-5 (the old 4-1): one idea, a to-do queue every robot shares, its blocks one at a time. The team board's
        // jobs = [] (built), the utility robot's jobs.append(enemy) (built into prepared code), the shooter's
        // target = jobs.pop(0) (built into prepared code; the lines that shoot it until it falls are 2-5's, put in by the lesson).
        static List<S> FourFive() => OnShooter(new List<S> {
            L("4-5.A01", s => s.Cards = true), L("4-5.A02", s => { s.PlaceShooter = true; s.PlaceUtility = true; }), L("4-5.A02a"),
            L("4-5.B01", Click(Board, s => s.Pointer = Board)),
            L("4-5.B02", EditSignal(TutorialSignals.CodeLinePlaced, "1:DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Code.Start")),
            L("4-5.B03", Rename("1", "jobs")),
            L("4-5.B04", Fill("1.0", BlockKind.EmptyList)),
            L("4-5.B05", With(Ed, Focus("Editor.Code.Line.1"))),
            L("4-5.B06", CloseClick) }
            .Concat(Open("4-5.C01", "4-5.C02", Utility, UtilityIndex)).Concat(new[] {
            L("4-5.C03", With(Ed, s => s.Example = "4-5s", Focus("Editor.Code.Line.1/1/1/1"))),
            L("4-5.C04", Into("1/1/1/1/1", BlockKind.Append, "1/1/1/1")),
            L("4-5.C05", Named("1/1/1/1/1.0", "jobs")),
            L("4-5.C06", Named("1/1/1/1/1.1", "enemy")),
            L("4-5.C07", With(Ed, Focus("Editor.Code.Line.1/1/1/1/1"))),
            L("4-5.C08", CloseClick) }.Select(s => { s.Robot = UtilityIndex; return s; }))
            .Concat(Open("4-5.D01", "4-5.D02", Shooter, ShooterIndex)).Concat(new[] {
            L("4-5.D03", With(Ed, s => s.Example = "4-5r", Focus("Editor.Code.Line.1/1"))),
            L("4-5.D04", Into("1/1/1", BlockKind.DeclareVariable, "1/1")),
            L("4-5.D05", Rename("1/1/1", "target")),
            L("4-5.D06", Named("1/1/1.0", "jobs.")),
            L("4-5.D07", Member("1/1/1.0", nameof(BlockKind.Pop))),
            L("4-5.D08", With(Ed, Focus("Editor.Code.Line.1/1/1"))),
            L("4-5.D09", With(Ed, s => s.Example = "4-5", Focus("Editor.Code.Line.1/1"))),
        }).Concat(FreeBattle("4-5", Code45)));

        // 4-7 (the old 4-2): the priority dict on the team board (its first pair built, the other two filled in), then the
        // shooter's look-up priority[enemy.type] built into the prepared search for the most urgent enemy.
        static List<S> FourSeven() => OnShooter(new List<S> {
            L("4-7.A01", s => s.Cards = true), L("4-7.A02", s => s.PlaceShooter = true), L("4-7.A02a"),
            L("4-7.B01", Click(Board, s => { s.Pointer = Board; s.Example = "4-7b0"; })),
            L("4-7.B02", With(EditSignal(TutorialSignals.CodeLinePlaced, "2:DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Code.After.1"),
                s => { s.AutoSlot = "Editor.Code.After.1"; s.Demo = "Editor.Palette.DeclareVariable>Editor.Code.After.1"; })),
            L("4-7.B03", Rename("2", "priority")),
            L("4-7.B04", Fill("2.0", BlockKind.DictLiteral)),
            L("4-7.B05", With(EditSignal(TutorialSignals.DraftValueMatches, "2.0.0|Healer", "Editor.Code.Option.2.0.0|Editor.Palette.EnemyTypeName", "Editor.Palette.EnemyTypeName", "Editor.Code.Arg.2.0.0"),
                s => { s.AutoSlot = "Editor.Code.Arg.2.0.0"; s.Demo = "Editor.Palette.EnemyTypeName>Editor.Code.Arg.2.0.0"; })),
            L("4-7.B06", Fill("2.0.1", BlockKind.Number)),
            L("4-7.B07", With(Ed, s => s.Example = "4-7b", Focus("Editor.Code.Line.2"))),
            L("4-7.B08", CloseClick) }
            .Concat(Open("4-7.C01", "4-7.C02", Shooter, ShooterIndex)).Concat(new[] {
            L("4-7.C03", With(Ed, s => s.Example = "4-7r", Focus("Editor.Code.Line.1/2"))),
            L("4-7.C04", Fill("1/2/1.0.0", BlockKind.Index)),
            L("4-7.C05", Named("1/2/1.0.0.0", "priority")),
            L("4-7.C06", Named("1/2/1.0.0.1", "enemy.")),
            L("4-7.C07", Member("1/2/1.0.0.1", nameof(BlockKind.EnemyTypeOf))),
            L("4-7.C08", With(Ed, Focus("Editor.Code.Line.1/2/1"))),
        }).Concat(FreeBattle("4-7", Code47)));

        // 4-9 (the old 3-3's tree): the shooter on three lines with the enemy named node; the walk down the left branch built
        // by hand (while node.left: node = node.left), then the general walk (left or right, if/else) put in and read. The
        // one call that does this walk, weak_point(), comes with this wave's clear.
        static List<S> FourNine() => OnShooter(new List<S> {
            L("4-9.A01", s => s.Cards = true), L("4-9.A02", s => s.PlaceShooter = true), L("4-9.A02a") }
            .Concat(Open("4-9.A03", "4-9.A04", Shooter, ShooterIndex)).Concat(new[] {
            L("4-9.B01", With(Ed, s => s.Example = "4-9", Focus("Editor.Code.Line.1/1"))), L("4-9.B02", With(Ed, Focus("Editor.Code.Line.1/1"))),
            L("4-9.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2:WhileCondition", "Editor.Palette.WhileCondition", "Editor.Palette.WhileCondition", "Editor.Code.After.1/1"),
                s => { s.AutoSlot = "Editor.Code.After.1/1"; s.Demo = "Editor.Palette.WhileCondition>Editor.Code.After.1/1"; })),
            L("4-9.C02", Named("1/2.0", "node.")),
            L("4-9.C03", Member("1/2.0", nameof(BlockKind.Left))),
            L("4-9.C04", Into("1/2/1", BlockKind.DeclareVariable, "1/2")),
            L("4-9.C05", Rename("1/2/1", "node")),
            L("4-9.C06", Named("1/2/1.0", "node.")),
            L("4-9.C07", Member("1/2/1.0", nameof(BlockKind.Left))),
            L("4-9.C08", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("4-9.D01", With(Ed, s => s.Example = "4-9b", Focus("Editor.Code.Line.1/2"))),
            L("4-9.D02", With(Ed, Focus("Editor.Code.Line.1/2"))), L("4-9.D03", With(Ed, Focus("Editor.Code.Line.1/3"))),
        }).Concat(FreeBattle("4-9", Code49)));

'''
rep('''        static List<S> OneFour() => new List<S> {''', stage4 + '''        static List<S> OneFour() => new List<S> {''')
between('            // Stage 4 (팀 플레이)', '            void Stock(SerializedProperty list', r'''            // Stage 4 (자료구조): structures seen on an enemy's body, one the player builds, a table, a tree.
            Topic(4, 1, "큐 지네: front()", "큐 지네는 맨 앞 마디만 다쳐요 · shoot(enemy.front())로 맨 앞부터 차례로");
            Topic(4, 2, "자유: 큐 지네와 보통 적", "큐 지네와 보통 적이 섞여 와요 · front() 코드 그대로 모두 막기");
            Topic(4, 3, "스택 지네: top()", "스택 지네는 맨 위 층만 다쳐요 · shoot(enemy.top())으로 층이 더 쌓이기 전에");
            Topic(4, 4, "자유: 큐와 스택", "enemy.type이 Enemy.Queue면 front(), Enemy.Stack이면 top()으로 쏘기");
            Topic(4, 5, "팀 보드: 함께 쓰는 jobs 큐", "팀 보드에 jobs = [] · 유틸 로봇이 힐러를 jobs.append(enemy), 원거리 로봇이 jobs.pop(0)으로 꺼내 처치");
            Topic(4, 6, "자유: 힐러와 jobs", "힐러가 더 많이 와요 · 원거리 로봇 모두가 jobs에서 꺼내 힐러부터 잡기");
            Topic(4, 7, "사전: 우선순위 표", "팀 보드에 priority = {Enemy.Healer: 0, ...} · priority[enemy.type]이 가장 작은 적부터 쏘기");
            Topic(4, 8, "자유: 사전 응용", "힐러와 보호막병이 더 많이 와요 · priority 표의 순서대로 급한 적부터 잡기");
            Topic(4, 9, "군단 트리: left와 right", "대장에서 시작해 node.left·node.right로 잎까지 내려가서 쏘기");
            Topic(4, 10, "마지막 보스: 팀 종합", "weak_point()로 지네·트리의 약점을 한 번에 · 배운 것을 모두 써서 보스 쓰러뜨리기");
''')
rep('''                Write("3-6", 6, ThreeSix(), 3), Write("3-7", 7, ThreeSeven(), 3) };''',
    '''                Write("3-6", 6, ThreeSix(), 3), Write("3-7", 7, ThreeSeven(), 3),
                Write("4-1", 1, FourOne(), 4), Write("4-2", 2, FourTwo(), 4), Write("4-3", 3, FourThree(), 4), Write("4-4", 4, FourFour(), 4), Write("4-5", 5, FourFive(), 4),
                Write("4-6", 6, FourSix(), 4), Write("4-7", 7, FourSeven(), 4), Write("4-8", 8, FourEight(), 4), Write("4-9", 9, FourNine(), 4), Write("4-10", 10, FourTen(), 4) };''')
rep('''".hp", "enemy", "while", "for", "not", "if", "<=", "!=" }''', '''".hp", "enemy", "while", "for", "not", "if", "else", "<=", "!=" }''')
rep('''var pattern = new Regex(@"^\\[(\\d-\\d+\\.[A-Z]\\d\\d[a-z]?)\\]''', '''var pattern = new Regex(@"^\\[(\\d-\\d+\\.[A-Z]\\d\\d[a-z]?)\\]''')
io.open(path, 'w', encoding='utf-8', newline='').write(s.replace('\n', '\r\n'))
print('ok')
