using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;

namespace CodingGame.Defense
{
    /// <summary>Unity 화면과 분리된 전투 규칙입니다. 필요한 설정은 생성 시 전달받습니다.</summary>
    public sealed class DefenseSimulation
    {
        public DefenseTestOptions Options => Setup.TestOptions;
        public const double TickDuration = 1.0 / 60;
        public readonly BattleSetup Setup;
        public readonly List<RobotState> Robots = new List<RobotState>();
        readonly List<RobotState> tickRobots = new List<RobotState>();
        readonly List<ProjectileState> due = new List<ProjectileState>();
        public readonly List<EnemyState> Enemies = new List<EnemyState>();
        public readonly List<ProjectileState> Projectiles = new List<ProjectileState>();
        // 근접 베기: 휘두른 검이 정면을 지날 때(공격 간격의 RobotSpec.strikeShare 뒤) 피해를 줍니다(기획: 이펙트·애니메이션과 같은 순간).
        // The strike hits every enemy inside the ring when it lands (ResolveStrikes).
        readonly List<(double at, RobotState bot, float damage)> strikes = new List<(double, RobotState, float)>();
        readonly List<(double at, RobotState bot, float damage)> dueStrikes = new List<(double, RobotState, float)>();
        public readonly List<CombatEvent> Events = new List<CombatEvent>();
        // The library (the player's 라이브러리; DefenseTeamBoard): the functions every robot calls and the names every robot's code
        // reads and writes (stage 4). Its blocks are held like a robot's (BoardId).
        public readonly DefenseTeamBoard Board = new DefenseTeamBoard();
        public const int BoardId = -1;
        public BattlePhase Phase { get; private set; } = BattlePhase.Ready;
        public double Time { get; private set; }
        public int WaveIndex { get; private set; }
        public int BaseHealth { get; private set; }
        public int Coins { get; private set; }
        public int UpgradeCost => Setup.Progression.upgradeCost;
        // Each level costs more than the last (50, 100, ...), so coins become a choice of which robot to grow.
        public int UpgradeCostFor(RobotState bot) => UpgradeCost * bot.Level;
        public int Kills { get; private set; }
        public int Leaks { get; private set; }
        public int Spawned { get; private set; }
        public int WaveLeaks => Leaks - waveLeaksAtStart;
        // Stage result: DefenseBalanceRules' star thresholds (80%/40% of the core: 12 HP needs 10 and 5). Forgiving on
        // purpose: 1-1 lets one enemy through by design. No rules: the class defaults (tests).
        static readonly DefenseBalanceRules DefaultRules = new DefenseBalanceRules();
        public static int Stars(int core, int max, DefenseBalanceRules rules = null)
        { rules ??= DefaultRules; return core * 100 >= max * rules.threeStarCorePercent ? 3 : core * 100 >= max * rules.twoStarCorePercent ? 2 : 1; }
        public static int CoreForStars(int stars, int max, DefenseBalanceRules rules = null)
        { rules ??= DefaultRules; return stars >= 3 ? (max * rules.threeStarCorePercent + 99) / 100 : stars == 2 ? (max * rules.twoStarCorePercent + 99) / 100 : 1; }
        public int StageStars => Phase == BattlePhase.Victory ? Stars(BaseHealth, Setup.BaseHealth, Setup.RulesConfig) : 0;
        // Read every tick: plain loops, no LINQ (13차 129).
        public int RemainingEnemies
        {
            get
            {
                int left = 0;
                for (int i = 0; i < Enemies.Count; i++) if (Enemies[i].Active) left++;
                for (int i = 0; i < currentWave.Length; i++) left += currentWave[i].Count - groupCounts[i];
                return left;
            }
        }
        // The wave being fought, and how many of one enemy type are left in it (on the field plus not spawned yet), in the unit
        // its groups count: a tree legion is one (its root; the nodes riding it are not), a centipede's segment one (as authored).
        // Read per wave card per frame: plain loops.
        public IReadOnlyList<SpawnGroup> CurrentWave => currentWave;
        public int RemainingOf(int definition)
        {
            int left = 0;
            for (int i = 0; i < Enemies.Count; i++) if (Enemies[i].Active && Enemies[i].DefinitionIndex == definition && !Rides(Enemies[i])) left++;
            for (int i = 0; i < currentWave.Length; i++) if (currentWave[i].DefinitionIndex == definition) left += currentWave[i].Count - groupCounts[i];
            return left;
        }
        public bool ObjectiveFailed { get; private set; }
        SpawnGroup[] currentWave, nextWave;
        public IReadOnlyList<SpawnGroup> UpcomingWave => Phase == BattlePhase.Ready ? currentWave :
            nextWave;
        public bool RouteInUse(int route)
        {
            foreach (var g in currentWave) if (g.RouteIndex == route) return true;
            foreach (var e in Enemies) if (e.Active && e.RouteIndex == route) return true;
            return false;
        }
        public readonly Dictionary<BlockKind, int> Inventory = new Dictionary<BlockKind, int>();
        public readonly Dictionary<RobotRole, int> RobotInventory = new Dictionary<RobotRole, int>();
        public int RobotAvailable(RobotRole role) => !Setup.PlayerFlow || (!Options.inventoryLimit && RobotUnlocked(role)) ? int.MaxValue : RobotInventory.TryGetValue(role, out int count) ? count : 0;
        public bool RobotUnlocked(RobotRole role) => !Setup.PlayerFlow || Options.unlockAll || RobotInventory.ContainsKey(role);
        public bool LoopsUnlocked => Setup.PlayerFlow && (Inventory.ContainsKey(BlockKind.For) || Inventory.ContainsKey(BlockKind.While));
        // The robot's Play button: calls its function during a battle unless it is still running (play feedback 4).
        // Not while the last attack's cooldown runs: a press then would sit on the attack line doing nothing (the button reads 실행 중 until then).
        // A knocked-down robot cools down until it is up (KnockDown).
        public bool CoolingDown(RobotState bot) => Time + .000001 < bot.NextAction || bot.Down(Time);
        public bool CanInvoke(int robotId) => Phase == BattlePhase.Running && FindRobot(robotId) is { Program: DefenseProgram p } bot && !p.IsEmpty && !p.Running && p.Fault == null && !CoolingDown(bot);
        public bool Invoke(int robotId) { if (!CanInvoke(robotId) || !FindRobot(robotId).Program.Invoke()) return false; return true; }
        public long Ticks { get; private set; }
        // The robot's function runs as `for i in range(5): f()` per wave; once loops unlock it runs once, so the player writes the loop.
        public void AddRobots(RobotRole role, int count)
        {
            if (!Enum.IsDefined(typeof(RobotRole), role) || count < 1) throw new ArgumentException("아이템 종류와 양수 수량을 확인하세요.");
            AddStock(RobotInventory, role, count);
            Emit("robot-granted",0,(int)role,Vector2.Zero,count);
        }
        public void AddBlocks(BlockKind kind, int count)
        {
            if (!DefenseProgression.Consumes(kind) || count < 1) throw new ArgumentException("아이템 종류와 양수 수량을 확인하세요.");
            kind = DefenseProgression.Canonical(kind); AddStock(Inventory, kind, count);
            Emit("block-granted",0,(int)kind,Vector2.Zero,count);
        }
        static void AddStock<T>(Dictionary<T, int> stock, T key, int count) { stock.TryGetValue(key, out int old); stock[key] = checked(old + count); }
        // Enum.IsDefined boxes its argument; this runs per robot per tick.
        static readonly bool[] Actions = Enumerable.Range(0, ((RobotAction[])Enum.GetValues(typeof(RobotAction))).Max(a => (int)a) + 1)
            .Select(i => Enum.IsDefined(typeof(RobotAction), i)).ToArray();
        static bool IsAction(RobotAction action) => (int)action >= 0 && (int)action < Actions.Length && Actions[(int)action];
        public RobotState FindRobot(int id) { for (int i = 0; i < Robots.Count; i++) if (Robots[i].Id == id) return Robots[i]; return null; }
        bool AnyEnemyWithin(Vector2 at, float range)
        {
            float r2 = range * range;
            for (int i = 0; i < Enemies.Count; i++) if (Enemies[i].Active && Vector2.DistanceSquared(Enemies[i].Position, at) <= r2) return true;
            return false;
        }
        public int Owned(BlockKind kind) => Inventory.TryGetValue(DefenseProgression.Canonical(kind), out int count) ? count : 0;
        public readonly List<BlockKind> PendingDrops = new List<BlockKind>();
        public readonly List<RobotRole> PendingRobots = new List<RobotRole>();
        public int KillCoins => Lesson != null && Lesson.coinsPerKill >= 0 ? Lesson.coinsPerKill : Setup.Progression.coinsPerKill;
        public bool CanPrepare => Phase == BattlePhase.Ready;
        public WaveLesson Lesson => Setup.Progression.lessons.FirstOrDefault(l => l.stage == Setup.Stage && l.wave == WaveIndex + 1);
        public bool CanAdvanceStage => Phase == BattlePhase.Victory && Setup.Stage > 0 && Setup.Stage < (Setup.CampaignWaves?.Length ?? Setup.Progression.lessons.Select(l => l.stage).DefaultIfEmpty(0).Max());
        public bool CanEdit => !Setup.PlayerFlow ? Phase != BattlePhase.Victory && Phase != BattlePhase.Defeat : CanPrepare;
        // A block, once unlocked (granted at least once), is unlimited: placing it never uses up a count.
        // A retired block (the lists 2026-12-05, the buff ...) is never available, unlockAll too: the palette hides its copy.
        public int Available(BlockKind kind) => DefenseProgression.Retired(kind) ? 0 :
            Setup.PlayerFlow && DefenseProgression.Consumes(kind) && !Options.unlockAll && !Inventory.ContainsKey(DefenseProgression.Canonical(kind)) ? 0 : int.MaxValue;
        int nextId = 1;
        int[] groupCounts;
        Centipede[] groupChains; // a Queue/Stack group is one centipede, made with its first segment
        double accumulated, spawnElapsed;
        int waveLeaksAtStart;

        public DefenseSimulation(BattleSetup setup)
        {
            setup.Validate(); Setup = setup; BaseHealth = setup.BaseHealth;
            WaveIndex = setup.InitialWave;
            Coins = setup.PlayerFlow ? setup.Progression.initialCoins : 0;
            if (setup.PlayerFlow) foreach (var stock in setup.Progression.initial)
                AddStock(Inventory, DefenseProgression.Canonical(stock.kind), stock.count);
            if (setup.PlayerFlow) foreach (var stock in setup.Progression.robots)
                AddStock(RobotInventory, stock.role, stock.count);
            // Starting mid-stage (dev tests) also carries the earlier waves of this stage. Stage 1's road keeps its warriors and
            // their blocks: the workshop stages start with their own robots (the user, 2026-11-19: 2-1 opened with three
            // warriors and two shooters in the dock); Stage 3 follows on from Stage 2 on the same map. The previous stage's last
            // clear reward always comes along (GameData/Award.md: 1-5's row is what 2-1 starts with), into the later stages too:
            // Stage 3 from the stage map holds what Stage 2 ended with, which began with 1-5's reward (it used to drop it, so
            // 2-1's shooter and warrior and their blocks were missing from a Stage 3 started on the map).
            var lessons = setup.Progression.lessons;
            if (setup.PlayerFlow && setup.PreviousStageRewards) foreach (var lesson in lessons.Where(l => l.stage > 1 && l.stage < setup.Stage || l.stage == setup.Stage && l.wave <= setup.InitialWave ||
                l.stage < setup.Stage && l.wave == lessons.Where(x => x.stage == l.stage).Max(x => x.wave)))
            {
                foreach(var stock in lesson.robots.Concat(lesson.rewardRobots ?? Array.Empty<RobotStock>())) AddRobots(stock.role,stock.count);
                foreach(var stock in lesson.blocks.Concat(lesson.rewards)) AddBlocks(stock.kind,stock.count);
            }
            PrepareWave();
        }
        void PrepareWave()
        {
            currentWave = nextWave ?? ScaledWave(WaveIndex);
            nextWave = WaveIndex + 1 < Setup.Waves.Length ? ScaledWave(WaveIndex + 1) : Array.Empty<SpawnGroup>();
            groupCounts = new int[currentWave.Length]; groupChains = new Centipede[currentWave.Length]; spawnElapsed = 0;
            waveLeaksAtStart = Leaks; ObjectiveFailed = false;
            foreach (var bot in Robots) { bot.ActionsThisWave = bot.KillsThisWave = bot.LoopTurnsThisWave = bot.HeldThisWave = bot.KnockedThisWave = 0; bot.DamageThisWave = 0; bot.SawEnemyThisWave = false; }
            if (Setup.PlayerFlow && Lesson != null && Lesson.startCoins >= 0) Coins = Lesson.startCoins;
            if (Setup.PlayerFlow && Lesson != null) GrantSupply(Lesson);
        }
        void GrantSupply(WaveLesson lesson)
        {
            if (!Options.supply) return;
            foreach (var stock in lesson.blocks) AddBlocks(stock.kind, stock.count);
            foreach (var stock in lesson.robots) AddRobots(stock.role, stock.count);
            Emit("supply",lesson.stage,lesson.wave,Vector2.Zero);
        }
        public void ApplyBalance(BattleSetup incoming, RobotSpec[] robots, EnemySpec[] enemies)
        {
            incoming.Validate();
            foreach(var spec in robots)spec.Validate();foreach(var spec in enemies)spec.Validate();
            if(WaveIndex>=incoming.Waves.Length)throw new ArgumentException("현재 웨이브를 삭제할 수 없습니다.");
            if(Robots.Any(r=>r.DefinitionIndex<0||r.DefinitionIndex>=robots.Length||robots[r.DefinitionIndex].role!=r.Spec.role)||Enemies.Any(e=>e.DefinitionIndex<0||e.DefinitionIndex>=enemies.Length))
                throw new ArgumentException("배치된 로봇·적의 정의 목록과 역할은 유지하세요.");
            int authoredGroups=Setup.Waves[WaveIndex].Length;
            var replacement=incoming.Waves[WaveIndex];
            if(replacement.Length!=authoredGroups||replacement.Where((g,i)=>g.DefinitionIndex!=Setup.Waves[WaveIndex][i].DefinitionIndex||g.RouteIndex!=Setup.Waves[WaveIndex][i].RouteIndex).Any())
                throw new ArgumentException("현재 웨이브의 스폰 항목 추가·삭제·경로 변경은 재시작이 필요합니다.");
            Setup.BaseHealth=incoming.BaseHealth;Setup.RobotLimit=incoming.RobotLimit;Setup.RulesConfig=incoming.RulesConfig;
            Setup.Progression=incoming.Progression;Setup.ActionProfiles=incoming.ActionProfiles;
            Setup.Waves=incoming.Waves;Setup.CampaignWaves=incoming.CampaignWaves;
            BaseHealth=Setup.BaseHealth;Projectiles.Clear();strikes.Clear();
            foreach(var bot in Robots)
            {
                bot.Spec=robots[bot.DefinitionIndex].Copy();bot.LevelCap=Setup.RulesConfig.maxLevel;bot.UpgradeFactor=Setup.RulesConfig.upgradeMultiplier;
                bot.Level=Math.Min(bot.Level,bot.LevelCap);
                bot.Guard=bot.MaxGuard;bot.KnockedUntil=0;bot.DownUntil=0;bot.NextAction=Time;
            }
            foreach(var enemy in Enemies){enemy.Spec=Setup.RulesConfig.Scale(enemies[enemy.DefinitionIndex],Setup.Stage,WaveIndex);enemy.Health=enemy.Spec.health;}
            for(int i=0;i<authoredGroups;i++){currentWave[i].Count=Math.Max(groupCounts[i],replacement[i].Count);currentWave[i].Delay=replacement[i].Delay;currentWave[i].Interval=replacement[i].Interval;}
            foreach(var group in currentWave)group.Enemy=Setup.RulesConfig.Scale(enemies[group.DefinitionIndex],Setup.Stage,WaveIndex);
            nextWave=WaveIndex+1<Setup.Waves.Length?ScaledWave(WaveIndex+1):Array.Empty<SpawnGroup>();
            Emit("balance-applied",0,0,Vector2.Zero);
        }
        // The F2 balance window: a stage-wave's groups (as authored, before the stage's scaling) replaced for this session.
        // The wave takes them now while it is being prepared, and so does any wave after it; one under way takes them for the
        // groups that have not spawned yet (a boss waits for its minions), the rest keep what they began with until the wave
        // starts again; one over keeps them all. True when the battle takes any of them now.
        public bool SetWaveGroups(int stage, int waveIndex, SpawnGroup[] groups)
        {
            if (Setup.CampaignWaves != null) Setup.CampaignWaves[stage - 1][waveIndex] = groups;
            if (stage != Setup.Stage) return false;
            Setup.Waves[waveIndex] = groups;
            if (waveIndex == WaveIndex && Phase == BattlePhase.Ready)
            { currentWave = ScaledWave(waveIndex); groupCounts = new int[currentWave.Length]; groupChains = new Centipede[currentWave.Length]; return true; }
            if (waveIndex == WaveIndex && (Phase == BattlePhase.Running || Phase == BattlePhase.Paused))
            {
                var scaled = ScaledWave(waveIndex); bool now = false;
                for (int i = 0; i < currentWave.Length && i < scaled.Length; i++)
                    if (groupCounts[i] == 0) { now |= Differs(currentWave[i], scaled[i]); currentWave[i] = scaled[i]; }
                return now;
            }
            if (waveIndex == WaveIndex + 1 && nextWave != null) nextWave = ScaledWave(waveIndex);
            return waveIndex > WaveIndex;
        }
        // Only the edited group changes, so an edit to a group already out does not read as taken now.
        static bool Differs(SpawnGroup a, SpawnGroup b) => a.Count != b.Count || a.Delay != b.Delay || a.Interval != b.Interval ||
            a.Enemy.health != b.Enemy.health || a.Enemy.speed != b.Enemy.speed || a.Enemy.leakDamage != b.Enemy.leakDamage;
        public bool AdvanceStage()
        {
            if (!CanAdvanceStage) return false;
            Setup.Stage++; WaveIndex = 0;
            if (Setup.CampaignWaves != null) Setup.Waves = Setup.CampaignWaves[Setup.Stage-1]; BaseHealth = Setup.BaseHealth;
            nextWave = null;
            PrepareWave(); ResetPrograms(); Phase = BattlePhase.Ready; return true;
        }
        void ResetPrograms()
        {
            foreach (var bot in Robots)
            {
                // Ready from battle start, so a slow shooter can fire as soon as an enemy comes in range.
                bot.Guard = bot.MaxGuard; bot.KnockedUntil = 0; bot.DownUntil = 0; bot.HoldUntil = 0; bot.NextAction = Time;
                if (bot.Program != null) bot.Program = Compiled(bot.Id, bot.Program.Name, bot.Program.CopyBlocks()) ?? bot.Program;
            }
            Link();
        }
        // A robot's code against the board as it is now; null when it no longer compiles (a board name it used is gone).
        DefenseProgram Compiled(int id, string name, IReadOnlyList<CodingGame.BlockCoding.CodeBlock> blocks)
        {
            try { return new DefenseProgram(name, blocks, SharedFor(id)); } catch (FormatException) { return null; }
        }
        // Def cards are global, like a module's functions: a robot's code calls the library's (Board) and any other robot's, and
        // the body runs as the caller (private 2026-12-04, global again 2026-12-05). The robots' own functions stay private.
        // Every function name is one only (PythonTreeCompiler.Compile).
        // Live: the attack preview's battle, whose other robots' names (Live Robot, the robot it copies, left out) the preview's
        // robot is checked against as in the battle.
        public DefenseSimulation Live; public int LiveRobot;
        IEnumerable<DefenseProgram> Others(int id) => Robots.Where(r => r.Id != id).Select(r => r.Program)
            .Concat(Live?.Robots.Where(r => r.Id != LiveRobot).Select(r => r.Program) ?? Enumerable.Empty<DefenseProgram>()).Where(p => p != null);
        // The library's names and the other robots' function names, for compiling (and the editor checking) robot id's code;
        // for BoardId, every robot's (the library's functions may take none of them).
        public PythonTreeCompiler.Shared SharedFor(int id) => PythonTreeCompiler.Shared.With(Board.Shared, Others(id).SelectMany(p => p.Functions.Keys), Others(id).Select(p => p.Name));
        // owner's def renamed (its code, or the library for BoardId, already applied under the new name): the other robots' calls follow it.
        public void RenameCalls(int owner, string previous, string current)
        {
            foreach (var bot in Robots) if (bot.Id != owner) bot.Program?.RenameCalls(previous, current, SharedFor(bot.Id));
            Link();
        }
        // Every robot's calls to the library's and the other robots' functions, after code or the library is applied, a robot
        // leaves or a wave is restored.
        void Link()
        {
            foreach (var bot in Robots)
            {
                if (bot.Program == null) continue;
                var others = Others(bot.Id).ToList();
                bot.Program.Link(name =>
                {
                    var def = Board.Functions.TryGetValue(name, out var card) ? card : others.FirstOrDefault(p => p.Functions.ContainsKey(name))?.Functions[name];
                    if (def != null) return (def, null);
                    return (null, others.Any(p => p.Name == name) ? PythonTreeCompiler.OtherMain(name) : PythonTreeCompiler.MissingFunction(name));
                });
            }
        }
        // The library (`jobs = []` and def cards): checked like a robot's code (syntax, names, then unlocks), then every robot's
        // code is compiled again against the new names (one that no longer compiles keeps running and faults on the missing name).
        public void ApplyBoard(IReadOnlyList<CodingGame.BlockCoding.CodeBlock> blocks)
        {
            if (!CanEdit) throw new FormatException("라이브러리는 웨이브 준비 중에만 고칠 수 있어요.");
            PythonTreeCompiler.CompileBoard(blocks, out _, SharedFor(BoardId));
            if (Setup.PlayerFlow) foreach (var kind in DefenseProgression.Used(blocks).Distinct())
                if (Available(kind) < 1) throw new FormatException(DefenseProgression.Label(kind) + " 블록은 아직 해금되지 않았습니다.");
            Board.Apply(blocks);
            foreach (var bot in Robots) if (bot.Program != null) bot.Program = Compiled(bot.Id, bot.Program.Name, bot.Program.CopyBlocks()) ?? bot.Program;
            Link();
        }
        SpawnGroup[] ScaledWave(int waveIndex)
        {
            if (Setup.Stage == 0) return Setup.Waves[waveIndex];
            return Setup.Waves[waveIndex].Select(group =>
            {
                var enemy = Setup.RulesConfig.Scale(group.Enemy, Setup.Stage, waveIndex);
                var scaled = new SpawnGroup { Enemy = enemy, DefinitionIndex = group.DefinitionIndex, RouteIndex = group.RouteIndex,
                    Count = group.Count, Delay = group.Delay, Interval = group.Interval, Boss = group.Boss };
                return scaled;
            }).ToArray();
        }
        public string StartError()
        {
            if (Phase != BattlePhase.Ready) return "준비 단계에서 시작할 수 있습니다.";
            // No robot placed is no error (2026-12-02, '경고 무시하고 하면 그냥 플레이'): 전투 시작 warns of the robots left
            // (DefenseBattle.LeftoverProblems), and the wave runs if the player starts anyway.
            return null;
        }
        // Battle start calls every robot's function once, at once (play feedback 4).
        public void Start()
        {
            if (StartError() != null) return;
            Checkpoint = Capture(); accumulated = 0; Phase = BattlePhase.Running;
            foreach (var bot in Robots) bot.Program?.Invoke();
        }
        // The last wave start; a defeat can go back to it with Restore on a fresh simulation of the same stage and wave.
        public WaveCheckpoint Checkpoint { get; private set; }
        WaveCheckpoint Capture() => new WaveCheckpoint {
            Stage = Setup.Stage, Wave = WaveIndex, Coins = Coins, BaseHealth = BaseHealth, Kills = Kills, Leaks = Leaks,
            RobotStock = new Dictionary<RobotRole, int>(RobotInventory),
            BlockStock = new Dictionary<BlockKind, int>(Inventory),
            Groups = currentWave.Select(CopyGroup).ToArray(), Board = Board.Blocks.Select(DefenseProgram.Clone).ToArray(),
            Robots = Robots.Select(r => new RobotSnapshot { Spec = r.Spec.Copy(), DefinitionIndex = r.DefinitionIndex, Position = r.Position,
                Level = r.Level, UpgradeCostPaid = r.UpgradeCostPaid, Name = r.Program?.Name, Code = r.Program?.CopyBlocks(), Shared = r.Program?.Shared }).ToArray() };
        static SpawnGroup CopyGroup(SpawnGroup g) => new SpawnGroup { Enemy = g.Enemy.Copy(), DefinitionIndex = g.DefinitionIndex, RouteIndex = g.RouteIndex,
            Count = g.Count, Delay = g.Delay, Interval = g.Interval, Boss = g.Boss };
        // The attack preview's enemies: the wave's own (type, this wave's scaled and overridden numbers, damage), one from each
        // group in turn up to `count` (each group at least once when count > 1), 1.4 s apart on the preview's one road. No boss
        // wait: a boss behind enemies that walk past would never come and the demo would never end. A centipede comes whole, up to
        // PreviewTrain segments at its own spacing (2026-12-05, '큐 모델링이 다 안나오네. 머리빼고 다 짤려서': one segment was a head
        // alone), and the next one waits until it is all in.
        const int PreviewTrain = 4; // head, two bodies, tail
        public static SpawnGroup[] PreviewWave(IReadOnlyList<SpawnGroup> wave, int count)
        {
            var groups = wave.OrderBy(g => g.Boss).ThenBy(g => g.Delay).ToArray();
            if (count > 1) count = Math.Max(count, groups.Length);
            var picks = new List<SpawnGroup>();
            for (int round = 0; picks.Count < count && groups.Any(g => g.Count > round); round++)
                foreach (var g in groups) if (g.Count > round && picks.Count < count) picks.Add(g);
            float at = 0;
            return picks.Select(g =>
            {
                var one = CopyGroup(g); bool train = IsCentipede(g.Enemy.type);
                one.Count = train ? Math.Min(g.Count, PreviewTrain) : 1; one.Interval = train ? g.Interval : 1.4f;
                one.Delay = at; at += (one.Count - 1) * one.Interval + 1.4f; one.RouteIndex = 0; one.Boss = false; return one;
            }).ToArray();
        }
        // 2-3's warrior demo (the if lesson). A strike hits the enemies inside the ring both when the swing starts and when it
        // lands (ResolveStrikes). The demo's one enemy (the robot `offset` off the road, the road from x = startX) walks in
        // halfway through one of the loop's air swings, which lands on it and misses ('허공을 베고'), takes the loop's next
        // swing, and is out before the one after lands ('지나가 버렸어'); the if swings as it enters and fells it with two strikes.
        // ponytail: assumes the loop's first swing at the demo's start (the preview calls the function on its first frame).
        public static void TimeMeleeDemo(SpawnGroup demo, float range, float offset, float startX, float interval, float strike, float damage)
        {
            // Entry: after the loop's air swing has landed (it cuts nothing) and before its next swing, midway between them.
            float wait = (interval - strike) / 2, mid = strike + wait;
            float half = (float)Math.Sqrt(range * range - offset * offset);
            // Inside the ring for longer than the guarded swing's second strike (strike + interval after entry) and shorter than
            // the loop's second strike on it (2 interval + strike after the air swing started): midway.
            float crossing = (strike + interval + 2 * interval + strike - mid) / 2;
            demo.Count = 1; demo.Enemy.speed = 2 * half / crossing; demo.Enemy.health = 1.5f * damage;
            float walk = (startX - half) / demo.Enemy.speed, enter = mid;
            while (enter < walk) enter += interval;
            demo.Delay = enter - walk;
        }
        public void Restore(WaveCheckpoint checkpoint)
        {
            if (Phase != BattlePhase.Ready || Robots.Count > 0 || checkpoint.Stage != Setup.Stage || checkpoint.Wave != WaveIndex)
                throw new ArgumentException("웨이브 재도전은 같은 웨이브의 빈 정비 단계에서만 할 수 있습니다.");
            // The stock the wave began with, not the one recomputed from the lessons (drops, developer grants): the robots
            // placed then come back on top of it, so placing them again cannot run short and ends at the checkpoint's stock.
            if (checkpoint.BlockStock != null) { Inventory.Clear(); foreach (var stock in checkpoint.BlockStock) Inventory[stock.Key] = stock.Value; }
            if (checkpoint.RobotStock != null)
            {
                RobotInventory.Clear(); foreach (var stock in checkpoint.RobotStock) RobotInventory[stock.Key] = stock.Value;
                foreach (var saved in checkpoint.Robots) AddStock(RobotInventory, saved.Spec.role, 1);
            }
            if (checkpoint.Board != null) Board.Apply(checkpoint.Board);
            var placed = new List<RobotState>();
            foreach (var saved in checkpoint.Robots)
            {
                var bot = Place(saved.Spec, saved.DefinitionIndex, saved.Position, out var error);
                if (bot == null) throw new ArgumentException("로봇을 다시 놓지 못했습니다: " + error);
                bot.Level = saved.Level; bot.UpgradeCostPaid = saved.UpgradeCostPaid; bot.Guard = bot.MaxGuard;
                placed.Add(bot);
            }
            // The code once every robot is back, each against the others' saved def cards (one may call a later one's), then linked.
            // Code that no longer compiles so (a robot whose def it calls was recalled, a board name gone) kept running in the
            // wave: it compiles again against the names it last compiled with, and a missing call faults as it did there.
            for (int i = 0; i < placed.Count; i++)
                if (checkpoint.Robots[i].Code is IReadOnlyList<CodingGame.BlockCoding.CodeBlock> code)
                {
                    var others = checkpoint.Robots.Where((other, j) => j != i && other.Code != null).ToList();
                    var shared = PythonTreeCompiler.Shared.With(Board.Shared, others.SelectMany(other => other.Code)
                        .Where(b => b.Kind == CodingGame.BlockCoding.BlockKind.Def).Select(b => PythonTreeCompiler.NormalizeIdentifier(b.Value)), others.Select(other => other.Name));
                    try { Install(placed[i].Id, checkpoint.Robots[i].Name, code, shared); }
                    catch (FormatException) when (checkpoint.Robots[i].Shared != null) { Install(placed[i].Id, checkpoint.Robots[i].Name, code, checkpoint.Robots[i].Shared); }
                }
            Link();
            if (checkpoint.RobotStock != null) { RobotInventory.Clear(); foreach (var stock in checkpoint.RobotStock) RobotInventory[stock.Key] = stock.Value; }
            currentWave = checkpoint.Groups.Select(CopyGroup).ToArray(); groupCounts = new int[currentWave.Length]; groupChains = new Centipede[currentWave.Length];
            Coins = checkpoint.Coins; BaseHealth = checkpoint.BaseHealth; Kills = checkpoint.Kills;
            Leaks = waveLeaksAtStart = checkpoint.Leaks;
        }
        public bool ClaimRewards()
        {
            if (Phase != BattlePhase.Reward) return false;
            Emit("rewards",0,WaveIndex+1,Vector2.Zero,PendingDrops.Count);
            foreach (var kind in PendingDrops) AddStock(Inventory, kind, 1);
            foreach (var role in PendingRobots) AddStock(RobotInventory, role, 1);
            PendingDrops.Clear(); PendingRobots.Clear(); accumulated = 0;
            if (WaveIndex + 1 == Setup.Waves.Length) { Phase = BattlePhase.Victory; return true; }
            WaveIndex++; PrepareWave();
            ResetPrograms();
            Phase = BattlePhase.Ready; return true;
        }
        public void SetCoins(int value) { if (value < 0) throw new ArgumentException("코인은 0 이상"); Coins = value; }
        public void StepOnce()
        {
            if (Phase != BattlePhase.Paused) throw new InvalidOperationException("일시정지 상태 필요");
            Phase = BattlePhase.Running; Tick();
            if (Phase == BattlePhase.Running) Phase = BattlePhase.Paused;
        }
        public void GrantAll()
        {
            var roles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().ToArray();
            if (roles.Any(r => RobotInventory.TryGetValue(r,out int n) && n > int.MaxValue-10) ||
                DefenseProgression.ItemKinds.Any(k=>Inventory.TryGetValue(k,out int n) && n > int.MaxValue-50)) throw new OverflowException();
            foreach(var r in roles) AddRobots(r,10);
            foreach(var k in DefenseProgression.ItemKinds) AddBlocks(k,50);
        }
        public void TogglePause()
        {
            if (Phase == BattlePhase.Running) Phase = BattlePhase.Paused;
            else if (Phase == BattlePhase.Paused) Phase = BattlePhase.Running;
            else return;
        }
        public string DeploymentError(RobotRole role)
        {
            if (Phase == BattlePhase.Victory || Phase == BattlePhase.Defeat) return "전투가 종료되었습니다.";
            if (Setup.PlayerFlow && !CanPrepare) return "로봇 배치는 웨이브 준비 중에만 가능합니다.";
            if (Options.deploymentLimit && Robots.Count >= Setup.RobotLimit) return "설치개수 초과 · 기존 로봇을 회수하세요";
            if (RobotAvailable(role) < 1) return "보유 로봇 없음";
            if (Options.deploymentLimit && Robots.Count(bot => bot.Spec.role == role) >= Setup.RulesConfig.roleLimits[(int)role]) return Rules.RoleName(role) + " 설치개수 초과 · 최대 " + Setup.RulesConfig.roleLimits[(int)role] + "대";
            return null;
        }
        public string PlacementError(RobotSpec spec, Vector2 point) => PlacementError(spec, point, null);
        // moving: a placed robot being moved (MoveRobot). It needs no stock or free slot and its own spot does not block it.
        string PlacementError(RobotSpec spec, Vector2 point, RobotState moving)
        {
            string error = moving == null ? DeploymentError(spec.role) : MoveBlocked();
            if (error != null) return error;
            // The whole body, the disc the placement marker shows (2026-11-28, the user: the marker and the placed robot did not
            // match). 9차 102 checked 60% of a .75 body against the map's edge and props and 90% against neighbours, so the 1.5
            // marker hung past them. The bodies are .7 now (Defense/Data, the models' legs ~1.47 across), which keeps the road
            // limit where the lean and the .25 clearance had it: half-width + .7.
            float r = spec.radius;
            if (float.IsNaN(point.X) || float.IsNaN(point.Y) || point.X - r < Setup.Min.X || point.X + r > Setup.Max.X ||
                point.Y - r < Setup.Min.Y || point.Y + r > Setup.Max.Y) return "설치 허용 영역 밖입니다.";
            // The map is not a rectangle: the centre and the body's four edges must all be over a floor or road tile.
            if (Setup.Floor.Length > 0 && new[] { Vector2.Zero, new Vector2(r, 0), new Vector2(-r, 0), new Vector2(0, r), new Vector2(0, -r) }
                .Any(offset => !Setup.Floor.Any(tile => tile.Contains(point + offset)))) return "맵 밖에는 설치할 수 없습니다.";
            if (Robots.Any(bot => bot != moving && Vector2.Distance(bot.Position, point) < bot.Spec.radius + spec.radius)) return "다른 로봇과 겹칩니다.";
            if (Setup.Obstacles.Any(area => area.Overlaps(point, r))) return "장애물 또는 목표 시설과 겹칩니다.";
            // The tank stands on the road, its whole body inside it, and holds it with its body (the pre-e3a5ad61 rule, brought
            // back 2026-12-03); the others stay off the road, which is painted as wide as its walking half-width (WideRoadVerification).
            if (spec.role == RobotRole.Tank)
                return Setup.Routes.Any(route => route.Distance(point) + r <= route.HalfWidth) ? null : "탱커는 몸체가 경로 안에 들어가도록 설치하세요.";
            if (Setup.Routes.Any(route => route.Distance(point) < route.HalfWidth + r)) return "적 경로에는 탱커만 설치할 수 있습니다.";
            return null;
        }
        public RobotState Place(RobotSpec spec, int definitionIndex, Vector2 point, out string error)
        {
            spec.Validate(); error = PlacementError(spec, point);
            if (error != null) {Events.Add(new CombatEvent{Kind="placement-failed",Reason=error,Target=definitionIndex,Position=point});return null;}
            var bot = new RobotState { Id = nextId++, Number = Enumerable.Range(1, Robots.Count + 1).First(n => !Robots.Exists(r => r.Number == n)),
                DefinitionIndex = definitionIndex, Position = point, Spec = spec.Copy(),
                LevelCap = Setup.RulesConfig.maxLevel, UpgradeFactor = Setup.RulesConfig.upgradeMultiplier,
                Action = spec.NativeAction, Guard = spec.guard,
                NextAction = Time };
            if (Setup.PlayerFlow && Options.inventoryLimit) RobotInventory[spec.role]--;
            Robots.Add(bot);
            return bot;
        }
        // Recall opens with 1-2, whose start tells about it (1-1's warrior keeps its code through the first lesson).
        // Keep 1-1 locked, move too (2026-12-04, the user, after c50887e4 opened it: '스테 1에서 로봇 한마리 설치했는데 이동, 회수이 안 되는 게 맞대').
        public bool RecallUnlocked => !Setup.PlayerFlow || Setup.Stage != 1 || WaveIndex >= 1;
        // The library opens with 4-2's clear (its reward), for 4-3's lesson; a library with functions on it stays open.
        public bool LibraryUnlocked => !Setup.PlayerFlow || Options.unlockAll || !Board.IsEmpty || Setup.Stage > 4 || Setup.Stage == 4 && WaveIndex >= 2;
        public bool RemoveRobot(int id)
        {
            if (Setup.PlayerFlow && !CanPrepare || !RecallUnlocked) return false;
            var bot = FindRobot(id);
            if (bot == null) return false;
            if (Setup.PlayerFlow) AddRobots(bot.Spec.role, 1);
            // 인벤토리는 종류별 수량만 보관하므로 강화 비용을 환급하고 Lv.1 로봇으로 돌려줍니다.
            Coins = (int)Math.Min(int.MaxValue, (long)Coins + bot.UpgradeCostPaid);
            Detach(bot);
            Link(); // calls to its functions fault now (or find another robot's)
            return true;
        }
        // Moving follows recall's rules: while preparing, from 1-2. The robot keeps its id, level, code and name; it is up.
        string MoveBlocked() => Setup.PlayerFlow && !CanPrepare ? "로봇 이동은 웨이브 준비 중에만 가능합니다." : !RecallUnlocked ? MoveLocked : null;
        // No stage named: the gate is recall's (RecallUnlocked), wherever that opens.
        public const string MoveLocked = "이동은 회수와 함께 열립니다.";
        public string MoveError(int id, Vector2 point) => FindRobot(id) is RobotState bot ? PlacementError(bot.Spec, point, bot) : "로봇을 선택하세요.";
        public bool MoveRobot(int id, Vector2 point, out string error)
        {
            error = MoveError(id, point);
            if (error != null) return false;
            var bot = FindRobot(id);
            bot.Position = point; bot.DownUntil = 0;
            foreach (var e in Enemies) if (e.BlockedBy == bot.Id) e.BlockedBy = 0;
            return true;
        }
        // Level-up opens from Stage 1 wave 2 in the campaign.
        public bool UpgradeUnlocked => !Setup.PlayerFlow || Setup.Stage != 1 || WaveIndex >= 1;
        public string UpgradeError(int id)
        {
            var bot = FindRobot(id);
            if (bot == null) return "로봇을 선택하세요.";
            if (!UpgradeUnlocked) return "레벨업은 1-2부터 열립니다.";
            if (bot.IsMaxLevel) return "최고레벨";
            if (!CanPrepare) return "정비 중에만 레벨업할 수 있습니다.";
            if (Coins < UpgradeCostFor(bot)) return "코인이 부족합니다.";
            return null;
        }
        public bool UpgradeRobot(int id)
        {
            if (UpgradeError(id) != null) return false;
            var bot = FindRobot(id);
            int cost = UpgradeCostFor(bot);
            Coins -= cost; bot.UpgradeCostPaid += cost; bot.Level++;
            bot.Guard = bot.MaxGuard;
            return true;
        }
        void Detach(RobotState bot)
        {
            Robots.Remove(bot);
            foreach (var e in Enemies) if (e.BlockedBy == bot.Id) e.BlockedBy = 0;
        }
        // A hit a reflector sent back knocks the robot that made it down for KnockdownSeconds (the editor's robotDamage
        // switches it off): it attacks, bashes and holds the road no more until it is up, and its code waits
        // at its next action as in a cooldown (RequestAction, CoolingDown). A wave's end, a retry or a move stands it up.
        public const double KnockdownSeconds = 5;
        public bool KnockDown(int id, int source = 0)
        {
            var bot = FindRobot(id);
            if (bot == null || Phase != BattlePhase.Running || !Options.robotDamage) return false;
            bot.DownUntil = Math.Max(bot.DownUntil, Time + KnockdownSeconds);
            foreach (var e in Enemies) if (e.BlockedBy == bot.Id) { e.BlockedBy = 0; e.Queued = false; } // a tank lets go
            Emit("robot-down", source, id, bot.Position, (float)KnockdownSeconds);
            return true;
        }
        public void ApplyProgram(int id, string name, IReadOnlyList<CodingGame.BlockCoding.CodeBlock> blocks)
        {
            Install(id, name, blocks, SharedFor(id));
            Link();
        }
        void Install(int id, string name, IReadOnlyList<CodingGame.BlockCoding.CodeBlock> blocks, PythonTreeCompiler.Shared shared)
        {
            var bot = FindRobot(id);
            if (bot == null || !CanEdit)
                throw new FormatException("코드를 적용할 로봇이 없거나 전투가 종료되었습니다.");
            var program = new DefenseProgram(name, blocks, shared);
            if (bot.Spec.role != RobotRole.Tank && DefenseProgression.Used(blocks).Contains(BlockKind.Block)) throw new FormatException(Rules.BlockTankOnly);
            // 문법과 해금 검증이 모두 끝난 뒤 교체해야 실패 시 이전 코드가 유지됩니다.
            if (Setup.PlayerFlow) foreach (var kind in DefenseProgression.Used(blocks).Distinct())
                if (Available(kind) < 1) throw new FormatException(DefenseProgression.Label(kind) + " 블록은 아직 해금되지 않았습니다.");
            bot.Program = program; bot.AutoExecute = false;
        }
        public void RestoreAutomatic(int id)
        {
            if (Setup.PlayerFlow) return;
            var bot = FindRobot(id);
            if (bot == null) return;
            bot.Program = null; bot.AutoExecute = true; bot.Action = bot.Spec.NativeAction;
            Link();
        }
        // Every action runs on the robot's own numbers (bot.Damage, bot.Interval; melee and ranged share them but for range).
        // No distance: the shooter's inverse-distance bonus was dropped (design decision 2026-11-18). Another robot's attack still
        // runs, at DefenseBalanceRules.reducedStrength of its damage (and a block()'s stun time).
        public float Strength(RobotState bot, RobotAction action) => Rules.Native(bot.Spec.role, action) ? 1 : Setup.RulesConfig.reducedStrength;
        public ActionResult RequestAction(int robotId, RobotAction action, int targetId = 0)
        {
            var bot = FindRobot(robotId);
            if (bot == null || Phase != BattlePhase.Running || !IsAction(action) || action == RobotAction.Buff || action == RobotAction.Boom || action == RobotAction.Slow || action == RobotAction.BreakShield) return ActionResult.Unavailable;
            // block() is the tank's alone (2026-12-05: a melee robot's slash() and block() in a loop stunned everything in range for good).
            if (action == RobotAction.Block && bot.Spec.role != RobotRole.Tank) return bot.LastResult = ActionResult.Unavailable;
            if (bot.Down(Time) || Time + .000001 < bot.NextAction) return bot.LastResult = ActionResult.CoolingDown;
            var profile = bot.Spec; float strength = Strength(bot, action);
            var targets = Enemies.Where(e => e.Active && Vector2.DistanceSquared(e.Position, bot.Position) <= bot.Range * bot.Range).ToList();
            var target = targetId == 0 ? Rules.Nearest(targets, bot.Position) : targets.FirstOrDefault(e => e.Id == targetId);
            if (target == null && action != RobotAction.Slash && action != RobotAction.Block) return bot.LastResult = ActionResult.NoTarget;
            switch (action)
            {
                // block() holds for Rules.BlockHold (2026-12-05, 'block은 0.1초 적을 붙잡는 코드야'): alone it holds 0.1 s, in a
                // while True each block() carries the hold on to the next (one tick's overlap keeps it whole).
                case RobotAction.Block: bot.HoldUntil = Time + Rules.BlockHold + TickDuration; break;
                case RobotAction.Slash: Slash(bot, strength, target); break;
                default: Shoot(bot, profile, strength, target); break;
            }
            bot.NextAction = Time + (action == RobotAction.Block ? Rules.BlockHold : bot.Interval);
            bot.Executions++;
            bool whiff = action == RobotAction.Slash && !Enemies.Any(e => e.Active && Vector2.DistanceSquared(e.Position, bot.Position) <= bot.Range * bot.Range);
            if (!whiff) bot.ActionsThisWave++;
            return bot.LastResult = ActionResult.Executed;
        }
        // A healer pulses on its own clock on every other active enemy within its radius.
        void Pulse(EnemyState e)
        {
            if (e.Spec.type != EnemyType.Healer || Time + .000001 < e.NextAbility) return;
            e.NextAbility = Time + e.Spec.abilityInterval; e.LastAbility = Time;
            float r2 = e.Spec.abilityRadius * e.Spec.abilityRadius;
            foreach (var other in Enemies)
            {
                if (other == e || !other.Active || Vector2.DistanceSquared(other.Position, e.Position) > r2) continue;
                other.Health = Math.Min(other.Spec.health, other.Health + e.Spec.abilityAmount);
            }
            Emit("heal", e.Id, 0, e.Position, e.Spec.abilityAmount, e.Spec.abilityRadius);
        }
        // How far an enemy still has to walk to the core: get_enemies() lists the nearest to the core (the front) first.
        public float RemainingPath(EnemyState e)
        {
            var path = Setup.Routes[e.RouteIndex].Points; var at = e.Position; float distance = 0;
            for (int i = e.NextPoint; i < path.Length; i++) { distance += Vector2.Distance(at, path[i]); at = path[i]; }
            return distance;
        }
        // Puts an enemy distance further down its road at once, nothing in its way and never onto the core's point (the stage-2
        // boss lands clear of the spawn gate, DefenseBattle.ClearOfGate).
        public void PutAhead(EnemyState e, float distance)
        {
            var path = Setup.Routes[e.RouteIndex].Points;
            while (distance > 0 && e.NextPoint < path.Length)
            {
                var delta = path[e.NextPoint] - e.Position; float remaining = delta.Length();
                if (remaining > distance) { e.Position += delta * (distance / remaining); return; }
                if (e.NextPoint == path.Length - 1) return;
                e.Position = path[e.NextPoint]; e.NextPoint++; distance -= remaining;
            }
        }
        void Slash(RobotState bot, float strength, EnemyState target)
        {
            target = target ?? Rules.Nearest(Enemies.Where(e => e.Active), bot.Position);
            var direction = target == null ? Vector2.UnitY : target.Position - bot.Position;
            if (direction.LengthSquared() < .000001f) direction = Vector2.UnitY;
            direction = Vector2.Normalize(direction);
            double strike = bot.Interval * bot.Spec.strikeShare;
            Events.Add(new CombatEvent { Kind = "slash", Source = bot.Id, Target = target?.Id ?? 0,
                Origin = bot.Position, Position = bot.Position + direction, Radius = bot.Range, Seconds = (float)strike });
            // A spin all the way round; who it hits is decided when the sword gets there (ResolveStrikes). The event still
            // faces the nearest enemy, where the spin starts.
            strikes.Add((Time + strike, bot, bot.Damage * strength));
        }
        // A robot recalled before its sword gets there does not hit. The strike hits every enemy inside the range ring when it
        // lands, where the swing's effect is fullest: requiring it inside when the swing started too (2026-11-20) left enemies
        // that walked in during the swing visibly under the sword and unhurt (the user, 2026-12-05: '사거리 안에서 휘두른거같은데
        // 안맞는것처럼 보이네', '시스템만 맞으면 밸런스는 이후에 조정'). One that walked out of the ring is not hit.
        // A tree's nodes all stand on its root, so a tree in the ring is in it whole: the sword cuts only its open nodes
        // (no living children, full damage), never the inner ones; a node opened by this very swing waits for the next.
        void ResolveStrikes()
        {
            dueStrikes.Clear();
            for (int i = 0; i < strikes.Count; i++) if (Time + 1e-8 >= strikes[i].at) dueStrikes.Add(strikes[i]);
            foreach (var strike in dueStrikes)
            {
                strikes.Remove(strike);
                if (!Robots.Contains(strike.bot) || strike.bot.Down(Time)) continue; // knocked down mid-swing: it does not land
                float range = strike.bot.Range;
                foreach (var enemy in Enemies.Where(e => e.Active && (e.Node == null || e.Node.Open) && Vector2.DistanceSquared(e.Position, strike.bot.Position) <= range * range).ToArray())
                    Hit(enemy, strike.damage, strike.bot.Id, meleeSource: strike.bot);
            }
        }
        // shoot(): 사격형 탄은 날아가서 도착할 때 피해를 줍니다(기획). 도착 시점에 같은 적을 맞힙니다.
        void Shoot(RobotState bot, RobotSpec profile, float strength, EnemyState target)
        {
            double flight = Math.Max(TickDuration, Vector2.Distance(bot.Position, target.Position) / profile.projectileSpeed);
            Projectiles.Add(new ProjectileState { Id = nextId++, Source = bot.Id, Target = target.Id, Origin = bot.Position, Destination = target.Position,
                LaunchedAt = Time, ImpactAt = Time + flight, Damage = bot.Damage * strength, Reflect = target.Reflecting });
            Events.Add(new CombatEvent { Kind = "shot", Source = bot.Id, Target = target.Id, Position = target.Position, Seconds = (float)flight });
        }
        MovementEffect Effect(EnemyState e, int source)
        {
            var effect = e.Effects.Find(f => f.Source == source);
            if (effect == null) { effect = new MovementEffect { Source = source }; e.Effects.Add(effect); }
            return effect;
        }
        void Emit(string kind, int source, int target, Vector2 point, float amount = 0, float radius = 0)
            => Events.Add(new CombatEvent { Kind = kind, Source = source, Target = target, Position = point, Amount = amount, Radius = radius });
        // reflect: a shot's, decided when it was fired; else whether the enemy reflects as the hit lands (slash, block).
        void Hit(EnemyState e, float damage, int source, bool projectile = false, RobotState meleeSource = null, bool? reflect = null)
        {
            if (!e.Active) return;
            // A centipede segment other than its open end (queue: front, stack: top) takes nothing: boom and slash included.
            if (e.Chain != null && e.Chain.Hittable != e) { Emit("blocked", source, e.Id, e.Position, damage); return; }
            // A tree node takes 1 / 2^k of it, k its living descendants: a leaf takes it whole.
            if (e.Node != null) damage *= e.Node.DamageScale;
            // A reflecting reflector takes nothing and knocks the robot that hit it down (KnockDown).
            if (reflect ?? e.Reflecting)
            {
                if (FindRobot(source) is RobotState hitter)
                {
                    Events.Add(new CombatEvent { Kind = "reflect", Source = e.Id, Target = hitter.Id, Origin = e.Position, Position = hitter.Position, Amount = damage });
                    hitter.LastReflected = Time;
                    KnockDown(hitter.Id, e.Id);
                }
                return;
            }
            if (!Options.attackDamage) { Emit("damage-suppressed", source, e.Id, e.Position, damage); damage = 0; }
            float applied = Math.Min(e.Health, damage);
            e.Health = Math.Max(0, e.Health - damage);
            var attacker = FindRobot(source);
            if (attacker != null) { attacker.DamageThisWave += applied; if (e.Health <= 0) attacker.KillsThisWave++; }
            Events.Add(new CombatEvent { Kind = projectile ? "projectile-hit" : "hit", Source = source,
                Target = e.Id, Position = e.Position, Amount = damage, AppliedAmount=applied, Melee = meleeSource != null,
                Origin = meleeSource == null ? default : meleeSource.Position });
            if (e.Health <= 0) Fall(e, source);
        }
        // A tree node falls with its living subtree, so no node is left riding a dead parent (unreachable, or frozen with a dead root).
        void Fall(EnemyState e, int source)
        {
            e.Active = false; e.BlockedBy = 0; e.Chain?.Segments.Remove(e); Kills++; Emit("killed", source, e.Id, e.Position);
            if (Setup.PlayerFlow)
            {
                Coins = (int)Math.Min(int.MaxValue, (long)Coins + KillCoins);
                if (Options.drops && Lesson == null)
                {
                    var drop = NeededDrop();
                    PendingDrops.Add(DefenseProgression.Canonical(drop)); Emit("drop", 0, e.Id, e.Position, (int)drop);
                }
            }
            if (e.Node != null) foreach (var child in new[] { e.Node.Left, e.Node.Right }) if (child != null && child.Active) { child.Health = 0; Fall(child, source); }
        }
        BlockKind NeededDrop()
        {
            var pool = Setup.Progression.drops.Where(d => d.firstWave <= WaveIndex + 1).ToArray();
            int OwnedOrPending(BlockKind kind) => Owned(kind) + PendingDrops.Count(k => DefenseProgression.Canonical(k) == DefenseProgression.Canonical(kind));
            BlockKind ActionBlock(RobotRole role) => DefenseProgression.ActionBlock(Rules.NativeAction(role));
            foreach (var stock in Setup.Progression.robots.OrderBy(r => OwnedOrPending(ActionBlock(r.role)) - r.count))
            {
                var kind = ActionBlock(stock.role);
                if (OwnedOrPending(kind) < stock.count && pool.Any(d => DefenseProgression.Canonical(d.kind) == kind)) return kind;
            }
            return pool.OrderBy(d => OwnedOrPending(d.kind)).ThenByDescending(d => d.weight).First().kind;
        }
        public void Advance(double elapsed)
        {
            if (Phase != BattlePhase.Running || double.IsNaN(elapsed) || double.IsInfinity(elapsed) || elapsed < 0) return;
            accumulated += elapsed;
            // 느린 프레임의 미처리 시간을 남겨 스폰과 이동 계산이 생략되지 않게 합니다.
            int budget = 600;
            while (accumulated + 1e-9 >= TickDuration && Phase == BattlePhase.Running && budget-- > 0)
            { accumulated -= TickDuration; Tick(); }
        }
        void ResolveProjectiles()
        {
            due.Clear();
            for (int i = 0; i < Projectiles.Count; i++) if (Time + 1e-8 >= Projectiles[i].ImpactAt) due.Add(Projectiles[i]);
            foreach (var shot in due)
            {
                Projectiles.Remove(shot);
                var enemy = Enemies.Find(e => e.Id == shot.Target);
                if (enemy != null) Hit(enemy, shot.Damage, shot.Source, true, reflect: shot.Reflect);
            }
        }
        void Tick()
        {
            const float dt = (float)TickDuration;
            Time += TickDuration; Ticks++;
            if (Options.enemySpawn) { spawnElapsed += TickDuration; Spawn(); }
            foreach (var e in Enemies)
            {
                for (int i = e.Effects.Count - 1; i >= 0; i--) if (e.Effects[i].SlowUntil <= Time && e.Effects[i].StunUntil <= Time) e.Effects.RemoveAt(i);
                if (e.BlockedBy != 0 && FindRobot(e.BlockedBy) == null) e.BlockedBy = 0;
                if (e.Active && e.BlockedBy == 0 && !Rides(e) && !InPile(e)) TryBlock(e, e.Position, e.Position, out _);
                if (e.Active && !e.Stunned(Time)) Pulse(e);
                if (e.Spec.type == EnemyType.Reflector && Time + 1e-9 >= e.PhaseEnds)
                {
                    e.Reflecting = !e.Reflecting; e.PhaseEnds += e.Reflecting ? e.Spec.reflectOn : e.Spec.reflectOff;
                    Emit(e.Reflecting ? "reflect-on" : "reflect-off", e.Id, 0, e.Position);
                }
            }
            for (int i = 0, count = Enemies.Count; i < count; i++) Push(Enemies[i]); // appends: not in the foreach
            Queue();
            foreach (var bot in Robots)
                if (!bot.SawEnemyThisWave) bot.SawEnemyThisWave = AnyEnemyWithin(bot.Position, bot.Range);
            // A copy, as before: a robot's code may recall robots. Reused, so no array per tick.
            tickRobots.Clear(); tickRobots.AddRange(Robots);
            if (Options.robotCode) foreach (var bot in tickRobots)
                if (bot.Program != null) bot.Program.Tick(this, bot);
                else if (bot.AutoExecute) RequestAction(bot.Id, bot.Action);
            foreach (var bot in Robots) if (bot.Spec.role == RobotRole.Tank) Guard(bot);
            foreach (var e in Enemies)
            {
                if (!e.Active) continue;
                if (Rides(e)) { e.Position = e.Node.Root.Position; e.NextPoint = e.Node.Root.NextPoint; continue; }
                // A stack's books ride on its bottom book (it moved earlier in this loop: it is older).
                if (InPile(e)) { var bottom = e.Chain.Front; e.Position = bottom.Position; e.RouteIndex = bottom.RouteIndex; e.NextPoint = bottom.NextPoint; continue; }
                if (e.Stunned(Time)) continue;
                if (e.Reflecting) continue; // a reflector stands still while it reflects, then walks on from there
                if (Options.enemyMovement && e.BlockedBy == 0 && !Crowded(e)) Move(e, e.Speed(Time) * dt);
            }
            if (BaseHealth <= 0 || ObjectiveFailed) { Enemies.RemoveAll(e => !e.Active); Projectiles.Clear(); strikes.Clear(); Phase = BattlePhase.Defeat; return; }
            ResolveProjectiles(); ResolveStrikes();
            Enemies.RemoveAll(e => !e.Active);
            // No time limit (the user, 2026-11-19): the wave ends once every enemy of it has been killed or reached the core.
            if (RemainingEnemies == 0) CompleteWave();
        }
        void CompleteWave()
        {
            Projectiles.Clear(); strikes.Clear();
            foreach (var bot in Robots) bot.DownUntil = 0; // no robot stays down after its wave
            Emit("wave-completed", 0, WaveIndex, Vector2.Zero);
            if (Setup.PlayerFlow)
            {
                if (Options.rewards && Lesson != null) foreach (var stock in Lesson.rewards)
                    for (int i = 0; i < stock.count; i++) PendingDrops.Add(DefenseProgression.Canonical(stock.kind));
                if (Options.rewards && Lesson?.rewardRobots != null) foreach (var stock in Lesson.rewardRobots)
                    for (int i = 0; i < stock.count; i++) PendingRobots.Add(stock.role);
                Phase = BattlePhase.Reward; accumulated = 0;
            }
            else if (WaveIndex + 1 == Setup.Waves.Length) Phase = BattlePhase.Victory;
            else { WaveIndex++; PrepareWave(); }
        }
        void Spawn()
        {
            var wave = currentWave;
            for (int i = 0; i < wave.Length; i++)
            {
                var g = wave[i];
                // A boss waits until every ordinary enemy in this wave has been spawned and defeated.
                if (g.Boss && (wave.Select((other, index) => !other.Boss && groupCounts[index] < other.Count).Any(waiting => waiting) ||
                    Enemies.Any(enemy => enemy.Active && !enemy.Boss) || Leaks > waveLeaksAtStart)) continue;
                while (groupCounts[i] < g.Count && spawnElapsed + .000001 >= g.Delay + groupCounts[i] * g.Interval)
                {
                    var spec = g.Enemy.Copy();
                    var e = new EnemyState { Id = nextId++, DefinitionIndex = g.DefinitionIndex, Spec = spec, Health = spec.health, Boss = g.Boss,
                        Position = Setup.Routes[g.RouteIndex].Points[0], RouteIndex = g.RouteIndex,
                        SpawnedAt = Time, PhaseEnds = Time + spec.reflectOff,
                        NextAbility = Time + spec.abilityInterval * (IsCentipede(spec.type) ? 1 : .5) };
                    if (IsCentipede(spec.type)) (e.Chain = groupChains[i] ??= new Centipede { Stack = spec.type == EnemyType.Stack }).Segments.Add(e);
                    Enemies.Add(e);
                    // Seeded by where it spawns, so a retried wave grows the same trees.
                    if (spec.type == EnemyType.Tree) Grow(e, TreeNode.Roll((uint)(Setup.TreeSeed + Setup.Stage * 1000003 + WaveIndex * 7919 + i * 131 + groupCounts[i]), out _));
                    groupCounts[i]++; Spawned++;
                }
            }
        }
        // A tree's nodes below the root: each a copy of the root's stats, standing where the root stands (DefenseActorView
        // lifts them onto its branches), in the shape TreeNode.Roll gave.
        void Grow(EnemyState root, List<(int depth, int slot)> shape)
        {
            root.Node = new TreeNode { Root = root };
            var placed = new Dictionary<(int, int), EnemyState> { [(1, 0)] = root };
            foreach (var (depth, slot) in shape.Skip(1))
            {
                var parent = placed[(depth - 1, slot >> 1)]; var spec = root.Spec.Copy();
                var e = new EnemyState { Id = nextId++, DefinitionIndex = root.DefinitionIndex, Spec = spec, Health = spec.health, Boss = root.Boss,
                    Position = root.Position, RouteIndex = root.RouteIndex };
                e.Node = new TreeNode { Root = root, Parent = parent, Depth = depth, Slot = slot };
                if ((slot & 1) == 0) parent.Node.Left = e; else parent.Node.Right = e;
                placed[(depth, slot)] = e; Enemies.Add(e); Spawned++;
            }
        }
        public static bool Rides(EnemyState e) => e.Node?.Parent != null; // a tree node below the root
        // e.weak_point(): what a hit on this enemy hurts most now. A centipede's open end (queue: front, stack: top), a tree's
        // leftmost living leaf (going left where it can, else right: full damage), any other enemy itself.
        public static EnemyState WeakPoint(EnemyState e)
        {
            if (e.Chain != null) return e.Chain.Hittable ?? e;
            while (e.Node != null)
            {
                var next = e.Node.Left != null && e.Node.Left.Active ? e.Node.Left : e.Node.Right != null && e.Node.Right.Active ? e.Node.Right : null;
                if (next == null) break;
                e = next;
            }
            return e;
        }
        static bool IsCentipede(EnemyType type) => type == EnemyType.Queue || type == EnemyType.Stack;
        // A stack is a pile of books on one spot of the road: the bottom book (first in) walks, the others sit on it.
        static bool InPile(EnemyState e) => e.Chain != null && e.Chain.Stack && e.Chain.Front != e;
        // How far apart a centipede's segments walk: one waits while it is closer than this to the one ahead (a new segment
        // starts on the tail and falls in behind it; a slowed one holds up those behind instead of being passed).
        public const float SegmentGap = .8f;
        bool Crowded(EnemyState e)
        {
            if (e.Chain == null || e.Chain.Stack) return false;
            int at = e.Chain.Segments.IndexOf(e);
            return at > 0 && RemainingPath(e) - RemainingPath(e.Chain.Segments[at - 1]) < SegmentGap;
        }
        // A stack centipede's head pushes a segment onto the tail end every abilityInterval seconds up to segmentCap: the new
        // top, so killing it slowly makes it grow.
        void Push(EnemyState head)
        {
            if (!head.Active || head.Spec.type != EnemyType.Stack || head.Chain.Front != head || Time + .000001 < head.NextAbility) return;
            head.NextAbility = Time + head.Spec.abilityInterval;
            if (head.Chain.Segments.Count >= head.Spec.segmentCap) return;
            var tail = head.Chain.Top; var spec = tail.Spec.Copy();
            var e = new EnemyState { Id = nextId++, DefinitionIndex = tail.DefinitionIndex, Spec = spec, Health = spec.health, Position = tail.Position,
                RouteIndex = tail.RouteIndex, NextPoint = tail.NextPoint, Chain = head.Chain };
            head.Chain.Segments.Add(e); Enemies.Add(e); Spawned++;
            Emit("push", head.Id, e.Id, e.Position, head.Chain.Segments.Count);
        }
        // A tank holds the road round it (2026-11-26): an enemy whose step enters its blockRadius stops there, held, until it
        // falls, the tank is knocked back (Guard) or moves. A boss is not held, only slowed (Guard).
        bool TryBlock(EnemyState e, Vector2 start, Vector2 end, out Vector2 point)
        {
            point = end; RobotState chosen = null; float nearest = float.MaxValue;
            if (e.Boss) return false;
            foreach (var bot in Robots)
            {
                if (!bot.Holding(Time) || bot.Down(Time) || e.PassedBy == bot.Id) continue;
                if (!Rules.CircleEntry(start, end, bot.Position, bot.Spec.blockRadius, out float t) || t >= nearest) continue;
                if (HeldBy(bot.Id) >= bot.HoldLimit) { e.PassedBy = bot.Id; continue; } // full: it walks past
                nearest = t; chosen = bot;
            }
            if (chosen == null) return false;
            e.BlockedBy = chosen.Id; chosen.HeldThisWave++;
            point = Vector2.Lerp(start, end, nearest); Emit("hold", chosen.Id, e.Id, point); return true;
        }
        // The line behind a held enemy: one that walks up to it on the same road waits QueueGap behind and is held by the same
        // tank, so a crowd stacks up behind the shield instead of walking through it.
        public const float QueueGap = .8f;
        readonly List<EnemyState> line = new List<EnemyState>();
        Comparison<EnemyState> byPath;
        void Queue()
        {
            bool held = false;
            foreach (var e in Enemies)
            {
                if (e.Queued) { e.Queued = false; e.BlockedBy = 0; }
                else if (e.Active && e.BlockedBy != 0) held = true;
            }
            if (!held) return;
            byPath ??= (a, b) => RemainingPath(a).CompareTo(RemainingPath(b));
            for (int route = 0; route < Setup.Routes.Length; route++)
            {
                line.Clear();
                foreach (var e in Enemies) if (e.Active && e.RouteIndex == route && !Rides(e) && !InPile(e)) line.Add(e);
                line.Sort(byPath);
                // ahead: the line's last held one; the ones walking past it (PassedBy) do not break the line.
                EnemyState ahead = null;
                foreach (var e in line)
                {
                    if (e.BlockedBy != 0) { ahead = e; continue; }
                    if (ahead == null || e.PassedBy == ahead.BlockedBy) continue;
                    if (!e.Boss && RemainingPath(e) - RemainingPath(ahead) < QueueGap && FindRobot(ahead.BlockedBy) is RobotState tank)
                    {
                        if (HeldBy(tank.Id) >= tank.HoldLimit) { e.PassedBy = tank.Id; continue; } // full: it walks on through the line and past
                        e.BlockedBy = tank.Id; e.Queued = true; ahead = e;
                    }
                    else ahead = null;
                }
            }
        }
        // The tank's guard: it drains GuardWear × the summed weight of the enemies it holds a second (EnemySpec.weight; a
        // stunned one nothing: block() buys time), a boss at its shield is slowed to BossSlow and weighs BossWeight. At 0 the
        // tank falls for Knockback seconds, the ones it held walk on, and the guard fills up again meanwhile; with nobody at
        // the shield (stunned ones count as there) it recovers GuardRecover a second.
        public const float GuardWear = 1, BossWeight = 3, GuardRecover = 2, BossSlow = .5f;
        // Held and queued enemies on this tank (at most its HoldLimit).
        int HeldBy(int tank) { int n = 0; foreach (var e in Enemies) if (e.Active && e.BlockedBy == tank) n++; return n; }
        void Guard(RobotState tank)
        {
            const float dt = (float)TickDuration;
            if (tank.Down(Time)) return; // knocked down: it holds nothing, its guard waits
            if (tank.Knocked(Time)) { tank.Guard = tank.MaxGuard * (float)Math.Max(0, 1 - (tank.KnockedUntil - Time) / tank.Knockback); return; }
            if (!tank.Holding(Time)) { tank.Guard = Math.Min(tank.MaxGuard, tank.Guard + GuardRecover * dt); return; } // no block(): nothing held, nothing worn
            float wear = 0, reach = tank.Spec.blockRadius * tank.Spec.blockRadius; bool pressed = false;
            foreach (var e in Enemies)
            {
                if (!e.Active) continue;
                bool stunned = e.Stunned(Time);
                if (e.BlockedBy == tank.Id) { pressed = true; if (!stunned) wear += e.Spec.weight; }
                else if (e.Boss && Vector2.DistanceSquared(e.Position, tank.Position) <= reach)
                { pressed = true; if (!stunned) wear += BossWeight; var slow = Effect(e, tank.Id); slow.SlowUntil = Time + .1; slow.Multiplier = BossSlow; }
            }
            if (!pressed) { tank.Guard = Math.Min(tank.MaxGuard, tank.Guard + GuardRecover * dt); return; }
            if (!Options.enemyAttack) return;
            tank.Guard -= GuardWear * wear * dt;
            if (tank.Guard > 0) return;
            tank.Guard = 0; tank.KnockedThisWave++; tank.KnockedUntil = Time + tank.Knockback; tank.NextAction = Math.Max(tank.NextAction, tank.KnockedUntil);
            foreach (var e in Enemies) if (e.BlockedBy == tank.Id) { e.BlockedBy = 0; e.Queued = false; }
            Emit("guard-break", tank.Id, 0, tank.Position, 0, tank.Spec.blockRadius);
        }
        void Move(EnemyState e, float distance)
        {
            var path = Setup.Routes[e.RouteIndex].Points;
            while (distance > 0 && e.NextPoint < path.Length)
            {
                var goal = path[e.NextPoint]; var delta = goal - e.Position; float remaining = delta.Length();
                float travel = Math.Min(distance, remaining);
                var end = remaining < .00001f ? goal : e.Position + delta * (travel / remaining);
                if (TryBlock(e, e.Position, end, out var stopped)) { e.Position = stopped; return; }
                e.Position = end; distance -= travel;
                if (remaining <= travel + .00001f) e.NextPoint++; else break;
            }
            // Every centipede segment that gets through is a leak of its own (a stack's whole pile gets through with its bottom),
            // and so is every living node of a tree.
            if (e.NextPoint == path.Length)
            {
                foreach (var through in e.Chain != null && e.Chain.Stack ? e.Chain.Segments.ToArray() : new[] { e }) Leak(through);
                if (e.Node != null) foreach (var other in Enemies) if (other.Active && Rides(other) && other.Node.Root == e) Leak(other);
            }
        }
        void Leak(EnemyState e)
        {
            e.Active = false; e.BlockedBy = 0; e.Chain?.Segments.Remove(e); Leaks++; if (Options.baseDamage) BaseHealth = Math.Max(0, BaseHealth - e.Spec.leakDamage);
            if (Setup.PlayerFlow && !e.Boss && currentWave.Any(g => g.Boss)) ObjectiveFailed = true; // a boss wave with a leaked minion: the boss never comes
            Emit("leaked", e.Id, 0, e.Position, e.Spec.leakDamage);
        }
    }
}
